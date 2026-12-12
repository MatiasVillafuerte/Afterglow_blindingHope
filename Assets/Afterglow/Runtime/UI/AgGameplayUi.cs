using System.Collections.Generic;
using System.Linq;
using Afterglow.M01;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Afterglow.UI
{
    /// <summary>
    /// 30 nov (diseñador): la vida de arriba a la izquierda es la ficha del prototipo (.hud): cara, nombre, barra de vida,
    /// «9 / 12» y «EXP 40 / 100 · Nivel 3», en papel (claro) o piedra con borde ámbar (oscuro). Sustituye a los paneles
    /// «Health panel», «EXP panel» y «Resources panel» del HUD de cada escena (la barra de dinero, gemas y ofrendas se quita).
    /// </summary>
    public sealed class AgHud : MonoBehaviour
    {
        static AgHud instance; RectTransform root; AfterglowPlayer player; Canvas sceneCanvas; M01RouteMap map; bool mapSearched;
        int shownHealth = -1, shownMax = -1, shownExp = -1, shownLevel = -1, shownMember = -1; bool shownDark;
        public static bool Visible => instance && instance.root && instance.root.gameObject.activeSelf;
        public static void Attach(Transform parent)
        {
            if (!instance) { var go = new GameObject("hud", typeof(RectTransform)); go.layer = 5; var rt = (RectTransform)go.transform; rt.SetParent(parent, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; instance = go.AddComponent<AgHud>(); }
            instance.transform.SetSiblingIndex(0);
            instance.Bind();
        }
        void Bind()
        {
            map = null; mapSearched = false; player = FindAnyObjectByType<AfterglowPlayer>(); var hud = FindAnyObjectByType<AfterglowHUD>(); sceneCanvas = hud ? hud.GetComponentInParent<Canvas>() : null;
            if (hud)
                foreach (var name in new[] { "Health panel", "EXP panel", "Resources panel" }) { var t = hud.transform.Find(name); if (t) t.gameObject.SetActive(false); }
            shownHealth = -1; Rebuild();
        }
        void Rebuild()
        {
            if (root) Destroy(root.gameObject); root = null;
            if (!player || !player.GetComponent<M01PlayerRules>()) return;
            var d = M01Session.Instance.data; var p = AgPalette.Current; int i = d.activeMember; var m = d.Active;
            var stage = new GameObject("ficha de vida", typeof(RectTransform)); stage.layer = 5; root = (RectTransform)stage.transform; root.SetParent(transform, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f); root.sizeDelta = new Vector2(1920, 1080);
            string name = i == 1 ? "Platicio" : "La bolivianita";
            // medidas del prototipo: .hud left 40 top 32, padding 14 24 14 14, cara 92, separación 18; datos en rejilla con 4 px
            float nameH = 26 * 1.4f, numH = 26 * 1.4f, smallH = 20 * 1.4f, rows = nameH + 4 + 20 + 4 + numH + 4 + smallH;
            string small = "EXP " + d.experience + " / 100 · Nivel " + d.teamLevel;
            var probe = AgKit.Text(root, "m", 0, 0, 10, 10, small, AgFonts.Nunito, 20, p.tinta, TextAlignmentOptions.Left, false); float dataW = Mathf.Max(200, probe.GetPreferredValues(small).x, probe.GetPreferredValues(name).x * 1.05f); Destroy(probe.gameObject);
            float w = 14 + 92 + 18 + dataW + 24, h = 14 + Mathf.Max(92, rows) + 14;
            var card = AgKit.Card(root, "hud", 40, 32, w, h, 22, 4, 6, !p.dark);
            card.Colors(p.dark ? AgPalette.Veil(AgPalette.H("#221c27ee")) : p.papel, p.dark ? p.casco : p.tinta, p.sombra);
            Color text = p.dark ? p.papel : p.tinta;
            AgKit.Img(card.content, "cara", 14, (h - 92) / 2, 92, 92, AgShapes.Load(i == 1 ? "UI/Imagenes/platicio_cara" : "UI/Imagenes/bolivianita_cabeza"));
            float x = 14 + 92 + 18, y = (h - rows) / 2;
            AgKit.Text(card.content, "nombre", x, y, dataW, nameH, name, AgFonts.NunitoBold, 26, text, TextAlignmentOptions.MidlineLeft, false); y += nameH + 4;
            var bar = AgKit.Card(card.content, "barra", x, y, 200, 20, 9, 3, 0, false); bar.Colors(p.barra, p.tinta, Color.clear);
            float k = Mathf.Clamp01(m.maxHealth > 0 ? player.Health / (float)m.maxHealth : 0);
            var fill = AgKit.Box(bar.fill.transform, "vida", 0, 0, (200 - 6) * k, 14).gameObject.AddComponent<Image>(); fill.color = p.vida; fill.raycastTarget = false; bar.fill.gameObject.AddComponent<Mask>().showMaskGraphic = true; y += 20 + 4;
            AgKit.Text(card.content, "vida", x, y, dataW, numH, player.Health + " / " + m.maxHealth, AgFonts.Nunito, 26, text, TextAlignmentOptions.MidlineLeft, false); y += numH + 4;
            AgKit.Text(card.content, "exp", x, y, dataW, smallH, small, AgFonts.Nunito, 20, text, TextAlignmentOptions.MidlineLeft, false);
            shownHealth = player.Health; shownMax = m.maxHealth; shownExp = d.experience; shownLevel = d.teamLevel; shownMember = i; shownDark = p.dark;
        }
        void LateUpdate()
        {
            if (!player) { if (root) root.gameObject.SetActive(false); return; }
            var d = M01Session.Instance.data;
            if (!map && !mapSearched) { map = FindAnyObjectByType<M01RouteMap>(); mapSearched = true; }
            // 30 nov: el selector de niveles ocupa la pantalla; la ficha de vida no se muestra encima.
            bool show = sceneCanvas && sceneCanvas.enabled && !AgGameOver.Visible && !AgPauseMenu.IsOpen && !(map && map.IsOpen);
            if (player.Health != shownHealth || d.Active.maxHealth != shownMax || d.experience != shownExp || d.teamLevel != shownLevel || d.activeMember != shownMember || AgSettings.Dark != shownDark) Rebuild();
            if (root) root.gameObject.SetActive(show);
        }
    }

    /// <summary>
    /// 30 nov (diseñador): el bocadillo de conversación es el del prototipo (.dialogo de Aventura ilustrada): ficha de papel
    /// de 1 500 px abajo, borde de 5 px, esquinas 40/40/40/8, sombra de 10 px; la cara de quien habla (la bolivianita o
    /// Platicio) a la izquierda, el nombre en verde, el texto a 32 px y «E Siguiente» abajo a la derecha. Los demás
    /// personajes (como el capitán) hablan sin cara. Las opciones son botones de Aventura a la derecha.
    /// Reutiliza los textos y la lógica de M01Dialogue; solo cambia su presentación.
    /// </summary>
    public sealed class AgDialogueSkin : MonoBehaviour
    {
        public static bool Active { get; private set; }
        M01Dialogue dialogue; RectTransform panel, holder; Image face, shadow, border, fill; TMP_Text body, speaker, hint;
        readonly List<(RectTransform rt, Image bg, Image edge, Image drop, TMP_Text label)> choices = new List<(RectTransform, Image, Image, Image, TMP_Text)>();
        const float W = 1500, Bottom = 96, Pad = 30, PadX = 40, FaceS = 150;
        public static void Apply(M01Dialogue d)
        {
            if (!d || !d.panel || d.GetComponent<AgDialogueSkin>()) return;
            d.gameObject.AddComponent<AgDialogueSkin>().dialogue = d;
        }
        void Start()
        {
            panel = (RectTransform)dialogue.panel.transform; Active = true;
            var (full, stage) = AgRoot.NewScreen("conversación"); holder = stage; full.SetSiblingIndex(0);
            panel.SetParent(stage, false); panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0); panel.pivot = new Vector2(.5f, 0); panel.anchoredPosition = new Vector2(0, Bottom); panel.sizeDelta = new Vector2(W, 230); panel.localScale = Vector3.one;
            var own = panel.GetComponent<Image>(); if (own) own.enabled = false;
            foreach (var n in new[] { "Speaker badge", "Continue key" }) { var t = panel.Find(n); var im = t ? t.GetComponent<Image>() : null; if (im) im.enabled = false; }
            var tail = panel.Find("Cola del bocadillo"); if (tail) tail.gameObject.SetActive(false);
            shadow = Layer("sombra", 0); border = Layer("borde", 1); fill = Layer("relleno", 2);
            shadow.sprite = border.sprite = Shape(40, 40, 40, 8); fill.sprite = Shape(35, 35, 35, 3);
            shadow.rectTransform.offsetMin = new Vector2(10, -10); shadow.rectTransform.offsetMax = new Vector2(10, -10);
            fill.rectTransform.offsetMin = new Vector2(5, 5); fill.rectTransform.offsetMax = new Vector2(-5, -5);
            var faceRt = AgKit.Box(panel, "cara", PadX, Pad, FaceS, FaceS); faceRt.SetSiblingIndex(3); face = faceRt.gameObject.AddComponent<Image>(); face.preserveAspect = true; face.raycastTarget = false;
            body = dialogue.body; speaker = dialogue.speakerLabel; hint = dialogue.hint;
            if (body) { body.enableAutoSizing = false; body.font = AgFonts.Nunito; body.fontSize = 32; body.lineSpacing = AgKit.LineSpacing(AgFonts.Nunito, 32, 1.4f); }
            if (speaker) { speaker.font = AgFonts.NunitoBold; speaker.fontSize = 30; speaker.enableAutoSizing = false; }
            if (hint) { hint.font = AgFonts.Nunito; hint.fontSize = 20; hint.alignment = TextAlignmentOptions.BottomRight; hint.enableAutoSizing = false; hint.richText = true; }
            for (int i = 0; dialogue.choiceBackgrounds != null && i < dialogue.choiceBackgrounds.Length; i++)
            {
                var bg = dialogue.choiceBackgrounds[i]; var rt = (RectTransform)bg.transform; int idx = rt.GetSiblingIndex();
                var drop = Plain(panel, "sombra opción", idx); var edge = Plain(panel, "borde opción", idx + 1);
                bg.sprite = AgShapes.Rounded; bg.type = Image.Type.Sliced;
                var label = dialogue.choiceLabels[i]; label.font = AgFonts.BalooBold; label.fontSize = 26; label.enableAutoSizing = false; label.alignment = TextAlignmentOptions.Center;
                var lrt = label.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = new Vector2(12, 0); lrt.offsetMax = new Vector2(-12, 0);
                choices.Add((rt, bg, edge, drop, label));
            }
            Restyle();
        }
        Image Layer(string name, int index) { var im = AgKit.Fill(panel, name, Color.white, null); im.type = Image.Type.Sliced; im.transform.SetSiblingIndex(index); return im; }
        static Image Plain(Transform parent, string name, int index) { var go = new GameObject(name, typeof(RectTransform)); go.layer = 5; var rt = (RectTransform)go.transform; rt.SetParent(parent, false); rt.SetSiblingIndex(index); var im = go.AddComponent<Image>(); im.sprite = AgShapes.Rounded; im.type = Image.Type.Sliced; im.raycastTarget = false; return im; }
        bool dark;
        void Restyle()
        {
            var p = AgPalette.Current; dark = p.dark;
            shadow.color = p.sombra; border.color = p.tinta; fill.color = p.dark ? p.papel : AgPalette.H("#fffdf6");
            if (body) body.color = p.tinta; if (speaker) speaker.color = p.chaleco; if (hint) hint.color = p.tinta;
        }
        static readonly Dictionary<string, Sprite> shapes = new Dictionary<string, Sprite>();
        /// <summary>Rectángulo con un radio por esquina, en 9 cortes (bordes de 40 px).</summary>
        static Sprite Shape(float tl, float tr, float br, float bl)
        {
            string key = tl + "," + tr + "," + br + "," + bl; if (shapes.TryGetValue(key, out var s) && s) return s;
            const int B = 40, S = 2 * B + 2; var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float fx = x + .5f, fy = S - y - .5f; float r = fx < S / 2f ? (fy < S / 2f ? tl : bl) : (fy < S / 2f ? tr : br);
                float cx = Mathf.Clamp(fx, r, S - r), cy = Mathf.Clamp(fy, r, S - r); float dd = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - dd + .5f) * 255));
            }
            t.SetPixels32(px); t.Apply(); s = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(B, B, B, B)); shapes[key] = s; return s;
        }
        /// <summary>Cara de quien habla: la protagonista o Platicio (en el prototipo, el capitán y los mineros hablan sin cara).</summary>
        static Sprite FaceOf(string who)
        {
            if (string.IsNullOrEmpty(who)) return null; var s = who.ToLowerInvariant();
            if (s.Contains("bolivianita")) return AgShapes.Load("UI/Imagenes/bolivianita_cabeza");
            if (s.StartsWith("platicio")) return AgShapes.Load("UI/Imagenes/platicio_cara");
            return null;
        }
        void LateUpdate()
        {
            if (!panel) return;
            if (AgSettings.Dark != dark) Restyle();
            // M01SpeechBubble puede colocar el panel arriba al empezar: aquí manda la posición del prototipo.
            if (panel.parent != holder) panel.SetParent(holder, false);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0); panel.pivot = new Vector2(.5f, 0); panel.anchoredPosition = new Vector2(0, Bottom);
            var tail = panel.Find("Cola del bocadillo"); if (tail && tail.gameObject.activeSelf) tail.gameObject.SetActive(false);
            var p = AgPalette.Current; string who = speaker ? speaker.text : null; var sp = FaceOf(who);
            face.sprite = sp; face.enabled = sp; float left = PadX + (sp ? FaceS + 28 : 0);
            int active = choices.Count(c => c.rt.gameObject.activeSelf); float bh = 26 * 1.4f + 16, cw = 360;
            // 1 dic (diseñador): «Saber cuántas ofrendas faltan» no cabía; la columna se ensancha hasta el texto más largo.
            foreach (var c in choices) if (c.rt.gameObject.activeSelf && c.label) cw = Mathf.Max(cw, c.label.GetPreferredValues(c.label.text, 2000, 0).x + 64);
            cw = Mathf.Min(cw, 620);
            float right = active > 0 ? PadX + cw + 28 : PadX;
            // nombre (30 px, 6 px debajo) y texto (32 px)
            var srt = speaker ? speaker.rectTransform : null;
            if (srt) { var badge = (RectTransform)srt.parent; badge.anchorMin = badge.anchorMax = new Vector2(0, 1); badge.pivot = new Vector2(0, 1); badge.anchoredPosition = new Vector2(left, -Pad); badge.sizeDelta = new Vector2(W - left - right, 30 * 1.4f); srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero; speaker.alignment = TextAlignmentOptions.MidlineLeft; }
            float textTop = Pad + 30 * 1.4f + 6, textW = W - left - right;
            float textH = body ? body.GetPreferredValues(body.text, textW, 0).y : 0; textH = Mathf.Max(textH, 32 * 1.4f * 2);
            float h = Mathf.Max(230, textTop + textH + 16 + 30 + 16, active > 0 ? Pad + active * (bh + 12) + 30 + 16 : 0, sp ? Pad + FaceS + Pad : 0);
            h = Mathf.Min(h, 560); panel.sizeDelta = new Vector2(W, h);
            if (body) { var b = body.rectTransform; b.anchorMin = new Vector2(0, 0); b.anchorMax = new Vector2(1, 1); b.offsetMin = new Vector2(left, 16 + 30 + 8); b.offsetMax = new Vector2(-right, -textTop); }
            if (hint)
            {
                var hrt = (RectTransform)hint.transform.parent; hrt.anchorMin = hrt.anchorMax = new Vector2(1, 0); hrt.pivot = new Vector2(1, 0); hrt.anchoredPosition = new Vector2(-30, 16); hrt.sizeDelta = new Vector2(560, 34);
                var t = hint.rectTransform; t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = t.offsetMax = Vector2.zero;
                string raw = hint.text ?? ""; string label = raw.Contains("Confirmar") ? "Confirmar" : raw.Contains("Completar") ? "Completar" : raw.Contains("Siguiente") ? "Siguiente" : null;
                hint.enabled = false;   // el texto de M01Dialogue se sigue escribiendo; se dibuja como en el prototipo (.dlg-sigue)
                if (label != null) HintRow(label, p, hrt);
            }
            // opciones: columna a la derecha, botones de Aventura (foco en casco/luz)
            int k = 0;
            foreach (var c in choices)
            {
                bool on = c.rt.gameObject.activeSelf; c.edge.enabled = c.drop.enabled = on; if (!on) continue;
                bool selected = dialogue.SelectedSlot == choices.IndexOf(c);
                foreach (var r in new[] { c.rt, c.edge.rectTransform, c.drop.rectTransform }) { r.anchorMin = r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(1, 1); }
                var pos = new Vector2(-PadX - (selected ? 3 : 0), -Pad - k * (bh + 12) + (selected ? 3 : 0));
                c.edge.rectTransform.anchoredPosition = pos; c.edge.rectTransform.sizeDelta = new Vector2(cw, bh);
                c.drop.rectTransform.anchoredPosition = pos + (selected ? new Vector2(9, -9) : new Vector2(5, -5)); c.drop.rectTransform.sizeDelta = new Vector2(cw, bh);
                c.rt.anchoredPosition = pos + new Vector2(-4, -4); c.rt.sizeDelta = new Vector2(cw - 8, bh - 8);
                float rr = bh / 2; c.edge.pixelsPerUnitMultiplier = c.drop.pixelsPerUnitMultiplier = AgShapes.R / rr; c.bg.pixelsPerUnitMultiplier = AgShapes.R / (rr - 4);
                c.edge.color = p.tinta; c.drop.color = p.sombra; c.bg.color = selected ? p.foco : p.papel; c.label.color = p.tinta;
                k++;
            }
        }
        string rowKey; RectTransform row;
        /// <summary>«E Siguiente» abajo a la derecha: tecla oscura con la letra clara y la etiqueta a 20 px.</summary>
        void HintRow(string label, AgPalette p, RectTransform parent)
        {
            string key = label + p.dark; if (key == rowKey && row) return; rowKey = key; if (row) Destroy(row.gameObject);
            row = AgKit.Box(parent, "pista", 0, 0, 10, 34); row.anchorMin = row.anchorMax = new Vector2(1, 0); row.pivot = new Vector2(1, 0); row.anchoredPosition = Vector2.zero;
            var segs = label == "Confirmar" ? new[] { (new[] { "E" }, "Confirmar"), (new[] { "↑", "↓" }, "Elegir") } : new[] { (new[] { "E" }, label) };
            float x = 0;
            foreach (var (keys, text) in segs)
            {
                foreach (var k in keys)
                {
                    var t = AgKit.Text(row, "tecla", 0, 0, 10, 28, k, AgFonts.NunitoBold, 20 * .82f, p.papel, TextAlignmentOptions.Center, false); float w = Mathf.Max(28, t.GetPreferredValues(k).x + 12);
                    var c = AgKit.Card(row, "kbd", x, 3, w, 28, 7, 0, 0, false); c.Colors(p.tinta, p.tinta, Color.clear);
                    t.transform.SetParent(c.content, false); t.rectTransform.anchoredPosition = Vector2.zero; t.rectTransform.sizeDelta = new Vector2(w, 28); x += w + 4;
                }
                var l = AgKit.Text(row, "etiqueta", x + 4, 0, 300, 34, text, AgFonts.Nunito, 20, p.tinta, TextAlignmentOptions.MidlineLeft, false); float lw = l.GetPreferredValues(text).x; l.rectTransform.sizeDelta = new Vector2(lw + 2, 34);
                x += 4 + lw + 22;
            }
            row.sizeDelta = new Vector2(x - 22, 34);
        }
        void OnDestroy() { Active = false; if (panel) Destroy(panel.gameObject); }
    }
}
