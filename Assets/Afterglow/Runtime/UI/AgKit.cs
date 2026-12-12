using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Afterglow.UI
{
    /// <summary>Recuadro del prototipo: sombra recortada (sin difuminar), borde de tinta, relleno y grano del papel.</summary>
    public sealed class AgCard : MonoBehaviour
    {
        public Image shadow, border, fill; public RawImage grain; public RectTransform content;
        public float radius = 26, borderWidth = 4; public Vector2 shadowOffset = new Vector2(8, 8);
        public void Shape(float r, float b, Vector2 offset)
        {
            radius = r; borderWidth = b; shadowOffset = offset;
            float k = AgShapes.R / Mathf.Max(1f, r), ki = AgShapes.R / Mathf.Max(1f, r - b);
            border.pixelsPerUnitMultiplier = shadow.pixelsPerUnitMultiplier = k; fill.pixelsPerUnitMultiplier = ki;
            var f = fill.rectTransform; f.offsetMin = new Vector2(b, b); f.offsetMax = new Vector2(-b, -b);
            var s = shadow.rectTransform; s.offsetMin = new Vector2(offset.x, -offset.y); s.offsetMax = new Vector2(offset.x, -offset.y);
            border.enabled = b > 0;
        }
        public void Colors(Color fillColor, Color borderColor, Color shadowColor) { fill.color = fillColor; border.color = borderColor; shadow.color = shadowColor; shadow.enabled = shadowColor.a > 0 && shadowOffset != Vector2.zero; }
    }

    /// <summary>Elemento enfocable: el paso del ratón resalta sin mover el foco; el clic enfoca y acepta (como el prototipo).</summary>
    public sealed class AgFocusable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public string key; public Action onActivate; public bool blocked, selected, focused, hovered; public Func<string> blockedReason;
        public Action<AgFocusable> restyle; public bool slider; public Action<int> onSlide;
        public RectTransform Rect => (RectTransform)transform;
        public void Restyle() => restyle?.Invoke(this);
        public void OnPointerEnter(PointerEventData e) { hovered = true; Restyle(); }
        public void OnPointerExit(PointerEventData e) { hovered = false; Restyle(); }
        public void OnPointerClick(PointerEventData e) { AgNav.Focus(this, false); AgNav.Activate(this); }
    }

    /// <summary>
    /// Navegación del prototipo: flechas o WASD mueven el foco al elemento más cercano en esa dirección (puntuación
    /// distancia + 2,2 × desvío), Enter o Espacio aceptan, Esc o Retroceso retroceden. Una pila de capas: solo la de arriba recibe teclas.
    /// </summary>
    public static class AgNav
    {
        public sealed class Layer { public Transform root; public Func<Key, bool> onKey; public Action onBack; public string name; }
        static readonly List<Layer> layers = new List<Layer>();
        public static AgFocusable Current { get; private set; }
        public static Layer Top => layers.Count > 0 ? layers[layers.Count - 1] : null;
        public static bool Any => layers.Count > 0;
        public static Layer Push(Transform root, Action onBack, Func<Key, bool> onKey = null, string name = "")
        { var l = new Layer { root = root, onBack = onBack, onKey = onKey, name = name }; layers.Add(l); return l; }
        public static void Pop(Layer l) { layers.Remove(l); if (Current && (!Current.isActiveAndEnabled || Top == null || !Current.transform.IsChildOf(Top.root))) Current = null; }
        public static void Clear() { layers.Clear(); Current = null; }
        public static IEnumerable<AgFocusable> Focusables(Layer l) => l == null || !l.root ? Enumerable.Empty<AgFocusable>() : l.root.GetComponentsInChildren<AgFocusable>(false).Where(f => f.isActiveAndEnabled);
        public static void Focus(AgFocusable f, bool sound = true)
        {
            if (Current == f) return;
            var old = Current; Current = f; if (old) { old.focused = false; old.Restyle(); }
            if (f) { f.focused = true; f.Restyle(); AgScroll.Reveal(f.Rect); if (sound) AgAudio.Ui("foco"); }
        }
        public static void FocusKey(string key, Layer l = null)
        {
            l ??= Top; var f = Focusables(l).FirstOrDefault(x => x.key == key) ?? Focusables(l).FirstOrDefault(x => x.selected) ?? Focusables(l).FirstOrDefault();
            if (Current && Current.key == key && Current.isActiveAndEnabled) { Current.focused = true; Current.Restyle(); return; }
            Current = null; Focus(f, false);
        }
        public static void Activate(AgFocusable f)
        {
            if (!f) return;
            if (f.blocked) { AgAudio.Sfx("ui_bloqueado"); AgShake.Shake(f.Rect); var why = f.blockedReason?.Invoke(); if (!string.IsNullOrEmpty(why)) AgToastView.Show(why, true); return; }
            f.onActivate?.Invoke();
        }
        public static void Move(Vector2 dir)
        {
            var l = Top; var all = Focusables(l).ToList(); if (all.Count == 0) return;
            if (!Current || !all.Contains(Current)) { Focus(all[0]); return; }
            Vector2 c = Center(Current); AgFocusable best = null; float bs = float.MaxValue;
            foreach (var e in all)
            {
                if (e == Current) continue; var d = Center(e) - c; float main, cross;
                if (dir.y > 0) { if (d.y < 4) continue; main = d.y; cross = Mathf.Abs(d.x); }
                else if (dir.y < 0) { if (d.y > -4) continue; main = -d.y; cross = Mathf.Abs(d.x); }
                else if (dir.x < 0) { if (d.x > -4) continue; main = -d.x; cross = Mathf.Abs(d.y); }
                else { if (d.x < 4) continue; main = d.x; cross = Mathf.Abs(d.y); }
                float score = main + cross * 2.2f; if (score < bs) { bs = score; best = e; }
            }
            if (best) Focus(best);
        }
        static Vector2 Center(AgFocusable f)
        {
            var cs = new Vector3[4]; f.Rect.GetWorldCorners(cs); var canvas = f.GetComponentInParent<Canvas>(); var root = canvas ? canvas.rootCanvas.transform as RectTransform : null;
            Vector3 m = (cs[0] + cs[2]) / 2; return root ? (Vector2)root.InverseTransformPoint(m) : (Vector2)m;
        }
        /// <summary>Llamado cada fotograma por <see cref="AgRoot"/> (también con el juego en pausa).</summary>
        public static void Tick()
        {
            var kb = Keyboard.current; var l = Top; if (kb == null || l == null) return;
            foreach (var k in new[] { Key.Escape, Key.Backspace, Key.Enter, Key.NumpadEnter, Key.Space, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.W, Key.A, Key.S, Key.D, Key.Q, Key.E, Key.I, Key.Tab,
                                      Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.PageUp, Key.PageDown })
            {
                if (!kb[k].wasPressedThisFrame) continue;
                if (Top != l) return;
                // Deslizadores: ← → (o A/D) cambian el valor.
                if (Current && Current.slider && (k == Key.LeftArrow || k == Key.RightArrow || k == Key.A || k == Key.D)) { Current.onSlide?.Invoke(k == Key.LeftArrow || k == Key.A ? -1 : 1); continue; }
                if (l.onKey != null && l.onKey(k)) continue;
                switch (k)
                {
                    case Key.UpArrow: case Key.W: Move(Vector2.up); break;
                    case Key.DownArrow: case Key.S: Move(Vector2.down); break;
                    case Key.LeftArrow: case Key.A: Move(Vector2.left); break;
                    case Key.RightArrow: case Key.D: Move(Vector2.right); break;
                    case Key.Enter: case Key.NumpadEnter: case Key.Space: Activate(Current); break;
                    case Key.Escape: case Key.Backspace: l.onBack?.Invoke(); break;
                }
            }
        }
    }

    /// <summary>Sacudida de «acción bloqueada» (.sacude: ±10 px en 0,32 s).</summary>
    public sealed class AgShake : MonoBehaviour
    {
        float t; Vector2 basePos; RectTransform rt;
        public static void Shake(RectTransform target) { var s = target.GetComponent<AgShake>() ?? target.gameObject.AddComponent<AgShake>(); s.rt = target; if (s.t <= 0) s.basePos = target.anchoredPosition; s.t = .32f; }
        void Update() { if (t <= 0) return; t -= Time.unscaledDeltaTime; float k = 1 - t / .32f; float off = k < .2f || (k > .4f && k < .6f) ? -10 : k < .8f ? 10 : 0; rt.anchoredPosition = basePos + new Vector2(t > 0 ? off : 0, 0); }
    }

    /// <summary>Contenedor desplazable con teclado (el foco hace visible el elemento, como scrollIntoView).</summary>
    public sealed class AgScroll : MonoBehaviour
    {
        public RectTransform viewport, contentRect;
        public static void Reveal(RectTransform target)
        {
            var s = target.GetComponentInParent<AgScroll>(); if (!s) return;
            var corners = new Vector3[4]; target.GetWorldCorners(corners); var v = new Vector3[4]; s.viewport.GetWorldCorners(v);
            float top = s.viewport.InverseTransformPoint(corners[1]).y, bottom = s.viewport.InverseTransformPoint(corners[0]).y;
            float vTop = s.viewport.InverseTransformPoint(v[1]).y, vBottom = s.viewport.InverseTransformPoint(v[0]).y;
            var p = s.contentRect.anchoredPosition;
            if (top > vTop) p.y -= top - vTop; else if (bottom < vBottom) p.y += vBottom - bottom;
            p.y = Mathf.Clamp(p.y, 0, Mathf.Max(0, s.contentRect.rect.height - s.viewport.rect.height)); s.contentRect.anchoredPosition = p;
        }
        public void ScrollBy(float dy) { var p = contentRect.anchoredPosition; p.y = Mathf.Clamp(p.y + dy, 0, Mathf.Max(0, contentRect.rect.height - viewport.rect.height)); contentRect.anchoredPosition = p; }
        void Update()
        {
            var m = Mouse.current; if (m == null) return; float wheel = m.scroll.ReadValue().y; if (Mathf.Abs(wheel) < .01f) return;
            var cam = (Camera)null; var canvas = GetComponentInParent<Canvas>(); if (canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            if (RectTransformUtility.RectangleContainsScreenPoint(viewport, m.position.ReadValue(), cam)) ScrollBy(-Mathf.Sign(wheel) * 80);
        }
    }

    /// <summary>Constructor de elementos en coordenadas del escenario (x, y desde arriba a la izquierda, en píxeles CSS).</summary>
    public static class AgKit
    {
        public static AgPalette P => AgPalette.Current;
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); return rt;
        }
        public static RectTransform Stretch(Transform parent, string name, float inset = 0)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset); return rt;
        }
        public static Image Fill(Transform parent, string name, Color c, Sprite s = null)
        {
            var rt = Stretch(parent, name); var img = rt.gameObject.AddComponent<Image>(); img.color = c; img.raycastTarget = false; if (s) { img.sprite = s; } return img;
        }
        public static Image Img(Transform parent, string name, float x, float y, float w, float h, Sprite s, bool keepAspect = true)
        {
            // Pivote centrado: con «preserveAspect» la imagen se alinea según el pivote; centrada, como object-fit: contain.
            var rt = Box(parent, name, x, y, w, h); rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = new Vector2(x + w / 2, -(y + h / 2));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = s; img.preserveAspect = keepAspect; img.raycastTarget = false; if (!s) img.color = Color.clear; return img;
        }
        public static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool wrap = true)
        {
            var rt = Box(parent, name, x, y, w, h); var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = align; t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.text = text; t.raycastTarget = false;
            t.lineSpacing = LineSpacing(font, size, 1.4f); t.richText = true; t.overflowMode = TextOverflowModes.Overflow; return t;
        }
        /// <summary>Interlineado de CSS (line-height 1,4) para la fuente dada.</summary>
        public static float LineSpacing(TMP_FontAsset f, float size, float css)
        {
            if (!f || f.faceInfo.pointSize <= 0) return 0; float natural = f.faceInfo.lineHeight / f.faceInfo.pointSize; return (css - natural) * 100f / Mathf.Max(.01f, natural);
        }
        public static AgCard Card(Transform parent, string name, float x, float y, float w, float h, float radius = 26, float border = 4, float shadow = 8, bool grain = true)
        {
            var rt = Box(parent, name, x, y, w, h); return MakeCard(rt, radius, border, shadow, grain);
        }
        public static AgCard MakeCard(RectTransform rt, float radius, float border, float shadow, bool grain)
        {
            var card = rt.gameObject.AddComponent<AgCard>();
            card.shadow = Fill(rt, "sombra", P.sombra, AgShapes.Rounded); card.shadow.type = Image.Type.Sliced;
            card.border = Fill(rt, "borde", P.tinta, AgShapes.Rounded); card.border.type = Image.Type.Sliced;
            card.fill = Fill(rt, "relleno", P.papel, AgShapes.Rounded); card.fill.type = Image.Type.Sliced;
            if (grain)
            {
                var mask = card.fill.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = true;
                var g = Stretch(card.fill.transform, "grano").gameObject.AddComponent<RawImage>(); g.texture = AgShapes.Dots; g.raycastTarget = false; card.grain = g;
                var gr = g.rectTransform; gr.offsetMin = Vector2.zero; gr.offsetMax = Vector2.zero;
            }
            card.content = Stretch(rt, "contenido");
            card.Shape(radius, border, new Vector2(shadow, shadow)); card.Colors(P.papel, P.tinta, P.sombra);
            if (card.grain) rt.gameObject.AddComponent<AgGrainSizer>().card = card;
            return card;
        }
        /// <summary>Botón del prototipo (.b): píldora de papel, borde 4 px y sombra 5 px; foco en casco, desplazado y girado.</summary>
        public static AgFocusable Button(Transform parent, string key, float x, float y, float w, float h, string label, Action act, float fontSize = 26, bool primary = false, bool blocked = false, Func<string> why = null, bool center = true)
        {
            var wrap = Box(parent, "b·" + key, x, y, w, h); var cardRt = Stretch(wrap, "pieza"); cardRt.pivot = new Vector2(.5f, .5f);
            var card = MakeCard(cardRt, h / 2, 4, 5, false);
            var t = Text(card.content, "texto", 0, 0, w, h, label, AgFonts.BalooBold, fontSize, P.tinta, center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, false);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(center ? 8 : 26, 0); t.rectTransform.offsetMax = new Vector2(center ? -8 : -26, 0);
            card.fill.raycastTarget = true;
            var f = wrap.gameObject.AddComponent<AgFocusable>(); f.key = key; f.onActivate = act; f.blocked = blocked; f.blockedReason = why;
            var cg = wrap.gameObject.AddComponent<CanvasGroup>();
            f.restyle = x2 =>
            {
                var p = P; Color fill = x2.focused ? p.foco : x2.hovered ? p.hover : primary ? p.primario : p.papel;
                card.Colors(fill, p.tinta, p.sombra); card.Shape(h / 2, 4, x2.focused ? new Vector2(9, 9) : new Vector2(5, 5));
                // transform: translate(-3px, -3px) rotate(-1deg) del foco (en Unity la y crece hacia arriba)
                cardRt.localRotation = Quaternion.Euler(0, 0, x2.focused ? 1 : 0); cardRt.anchoredPosition = x2.focused ? new Vector2(-3, 3) : Vector2.zero;
                cg.alpha = x2.blocked ? .6f : 1; t.color = p.tinta;
            };
            f.Restyle(); return f;
        }
        public static void Lines(TMP_Text t) { t.ForceMeshUpdate(); }
        public static float Height(TMP_Text t, float width) { t.rectTransform.sizeDelta = new Vector2(width, t.rectTransform.sizeDelta.y); var v = t.GetPreferredValues(t.text, width, 0); return v.y; }
        /// <summary>Teclas en las pistas inferiores (kbd).</summary>
        public static string Kbd(string k) => "<mark=#00000000><b>" + k + "</b></mark>";
        public static Color A(Color c, float a) { c.a = a; return c; }
    }
    public sealed class AgBasePos : MonoBehaviour { public Vector2 pos; public bool set; }
    /// <summary>Mantiene el grano del papel a 7 px por punto (repetición según el tamaño).</summary>
    public sealed class AgGrainSizer : MonoBehaviour
    {
        public AgCard card; Vector2 last;
        void LateUpdate() { if (!card || !card.grain) return; var s = card.grain.rectTransform.rect.size; if (s == last) return; last = s; card.grain.uvRect = new Rect(0, 0, s.x / 14f, s.y / 14f); }
    }

    /// <summary>Pistas de teclas al pie («Q E Pestaña · ↑↓←→ Mover · Enter Aceptar · Esc Cerrar»), con teclas dibujadas como kbd.</summary>
    public static class AgHints
    {
        public static RectTransform Build(Transform parent, string name, float y, float h, (string keys, string label)[] items, bool pill)
        {
            var p = AgPalette.Current; var row = AgKit.Box(parent, name, 0, y, 1920, h);
            float x = 0; var built = new List<RectTransform>();
            var holder = AgKit.Box(row, "pistas", 0, 0, 10, h);
            foreach (var (keys, label) in items)
            {
                foreach (var k in keys.Split('+'))
                {
                    var t = AgKit.Text(holder, "kbd", 0, 0, 10, 30, k, AgFonts.NunitoBold, 22 * .82f, pill ? p.tinta : p.kbdTexto, TextAlignmentOptions.Center, false);
                    float w = Mathf.Max(22 * .82f * 1.7f, t.GetPreferredValues(k).x + 22 * .82f * .8f);
                    var c = AgKit.Card(holder, "tecla", x, (h - 30) / 2, w, 30, 22 * .82f * .35f, 2, 0, false);
                    c.Colors(pill ? AgPalette.H("#fff7e6") : p.kbd, pill ? AgPalette.H("#3b2a1e") : p.kbdBorde, Color.clear);
                    t.transform.SetParent(c.content, false); t.rectTransform.anchoredPosition = Vector2.zero; t.rectTransform.sizeDelta = new Vector2(w, 30); t.alignment = TextAlignmentOptions.Center;
                    x += w + 4;
                }
                var lt = AgKit.Text(holder, "etiqueta", x + 4, 0, 400, h, label, AgFonts.Nunito, 22, pill ? Color.white : p.texto, TextAlignmentOptions.Left, false);
                float lw = lt.GetPreferredValues(label).x; lt.rectTransform.sizeDelta = new Vector2(lw + 2, h); lt.alignment = TextAlignmentOptions.MidlineLeft;
                x += 4 + lw + 36;
            }
            x -= 36; holder.sizeDelta = new Vector2(x, h);
            if (pill)
            {
                // .pistas en inicio y Game Over: píldora negra semitransparente
                var bg = AgKit.Box(row, "fondo", (1920 - x - 44) / 2, 0, x + 44, h); var img = bg.gameObject.AddComponent<Image>(); img.sprite = AgShapes.Rounded; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = AgShapes.R / (h / 2); img.color = new Color(0, 0, 0, .667f); img.raycastTarget = false;
                bg.SetAsFirstSibling();
            }
            holder.anchoredPosition = new Vector2((1920 - x) / 2, 0);
            return row;
        }
    }

    /// <summary>Aviso breve (.toast) del prototipo: píldora de papel abajo, 2,6 s.</summary>
    public static class AgToastView
    {
        static RectTransform current; static float until;
        public static void Show(string text, bool warning = false)
        {
            var root = AgRoot.Stage; if (!root) return; if (current) UnityEngine.Object.Destroy(current.gameObject);
            var p = AgPalette.Current; var probe = AgKit.Text(root, "medida", 0, 0, 1300, 60, text, AgFonts.NunitoBold, 26, p.tinta);
            float w = Mathf.Min(1300, probe.GetPreferredValues(text, 1240, 0).x + 60); float h = probe.GetPreferredValues(text, w - 60, 0).y + 32; UnityEngine.Object.Destroy(probe.gameObject);
            var card = AgKit.Card(root, "aviso", (1920 - w) / 2, 1080 - 96 - h, w, h, h / 2, 4, 5, false);
            card.Colors(warning ? (p.dark ? p.papel : p.aviso) : p.papel, p.tinta, p.sombra);
            AgKit.Text(card.content, "texto", 30, 16, w - 60, h - 32, text, AgFonts.NunitoBold, 26, p.tinta, TextAlignmentOptions.Center);
            current = (RectTransform)card.transform; until = Time.unscaledTime + 2.6f; card.gameObject.AddComponent<AgToastLife>().until = until;
        }
    }
    public sealed class AgToastLife : MonoBehaviour { public float until; void Update() { if (Time.unscaledTime > until) Destroy(gameObject); } }
}
