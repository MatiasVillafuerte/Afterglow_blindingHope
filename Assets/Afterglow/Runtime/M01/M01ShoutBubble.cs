using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 1 dic 2026 (diseñador, corredor de N6; referencia Origami King 00:41:25–00:41:31): bocadillos pequeños que no
    /// detienen el juego. Salen con un rebote junto a un punto del mundo (la pared de los atrapados, o quien grita), con la
    /// pata apuntando a ese punto, y se desvanecen solos. Mismo papel y tinta que el resto de la interfaz.
    /// </summary>
    public sealed class M01ShoutBubble : MonoBehaviour
    {
        const float PopIn = .18f, FadeOut = .35f;
        static RectTransform canvasRoot;
        static readonly List<M01ShoutBubble> live = new List<M01ShoutBubble>();
        public static int Visible { get { live.RemoveAll(b => !b); return live.Count; } }
        public static string Describe() { live.RemoveAll(b => !b); return string.Join(" | ", live.ConvertAll(b => b.label.text)); }

        Vector3 source; Transform follow; Vector2 offset; float born, life; RectTransform rect, tail; CanvasGroup group; TMP_Text label;

        /// <summary>Muestra «text» a «offset» píxeles (1920×1080) del punto «world»; la pata apunta al punto.</summary>
        public static M01ShoutBubble Show(Vector3 world, string text, Vector2 offset, float seconds = 2.2f, float size = 30, Transform follow = null)
        {
            Ensure();
            var go = new GameObject("Bocadillo corto", typeof(RectTransform), typeof(CanvasGroup)); go.transform.SetParent(canvasRoot, false);
            var b = go.AddComponent<M01ShoutBubble>(); b.source = world; b.follow = follow; b.offset = offset; b.born = Time.unscaledTime; b.life = seconds;
            b.rect = (RectTransform)go.transform; b.rect.anchorMin = b.rect.anchorMax = new Vector2(.5f, .5f); b.group = go.GetComponent<CanvasGroup>(); b.group.alpha = 0;
            var p = Afterglow.UI.AgPalette.Current;
            // Pata: un rombo de papel con borde, detrás del cuerpo.
            var t = new GameObject("pata", typeof(RectTransform), typeof(Image)); t.transform.SetParent(go.transform, false);
            b.tail = (RectTransform)t.transform; b.tail.sizeDelta = new Vector2(22, 22); var ti = t.GetComponent<Image>(); ti.color = p.papel; ti.raycastTarget = false;
            t.AddComponent<Outline>().effectColor = p.tinta;
            var body = new GameObject("cuerpo", typeof(RectTransform), typeof(Image)); body.transform.SetParent(go.transform, false);
            var bi = body.GetComponent<Image>(); bi.sprite = Afterglow.UI.AgShapes.Rounded; bi.type = Image.Type.Sliced; bi.color = p.papel; bi.raycastTarget = false;
            var ol = body.AddComponent<Outline>(); ol.effectColor = p.tinta; ol.effectDistance = new Vector2(2.5f, -2.5f);
            body.AddComponent<Shadow>().effectColor = p.sombra;
            var lt = new GameObject("texto", typeof(RectTransform), typeof(TextMeshProUGUI)); lt.transform.SetParent(body.transform, false);
            var label = lt.GetComponent<TextMeshProUGUI>(); label.font = Afterglow.UI.AgFonts.NunitoBold; label.fontSize = size; label.color = p.tinta; label.text = text;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; b.label = label;
            var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            float w = label.GetPreferredValues(text).x + size * 1.3f, h = size * 1.75f;
            var br = (RectTransform)body.transform; br.sizeDelta = new Vector2(w, h); bi.pixelsPerUnitMultiplier = Afterglow.UI.AgShapes.R / (h / 2);
            b.rect.sizeDelta = new Vector2(w, h);
            live.Add(b); b.Place(); return b;
        }

        static void Ensure()
        {
            if (canvasRoot) return;
            var go = new GameObject("Bocadillos cortos", typeof(Canvas), typeof(CanvasScaler)); DontDestroyOnLoad(go);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 360;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = .5f;
            canvasRoot = (RectTransform)go.transform;
        }

        /// <summary>Borra todos (cambio de escena).</summary>
        public static void Clear() { foreach (var b in live) if (b) Destroy(b.gameObject); live.Clear(); }

        void LateUpdate() { if (Time.unscaledTime - born >= life) { live.Remove(this); Destroy(gameObject); return; } Place(); }

        void Place()
        {
            var cam = Camera.main; if (!cam) { group.alpha = 0; return; }
            if (follow) source = follow.position;
            var sp = cam.WorldToScreenPoint(source); if (sp.z < 0) { group.alpha = 0; return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, sp, null, out var anchor);
            float t = Time.unscaledTime - born;
            float pop = Mathf.Clamp01(t / PopIn); float scale = pop < 1 ? Mathf.Lerp(.4f, 1.12f, pop) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((t - PopIn) / .12f));
            group.alpha = Mathf.Min(pop * 1.5f, Mathf.Clamp01((life - t) / FadeOut));
            rect.anchoredPosition = anchor + offset + Vector2.up * (t * 6f); rect.localScale = Vector3.one * scale;
            // La pata sale del borde del bocadillo hacia el punto de origen.
            var dir = (anchor - rect.anchoredPosition); var half = rect.sizeDelta * .5f;
            float k = Mathf.Min(Mathf.Abs(dir.x) > .01f ? half.x / Mathf.Abs(dir.x) : 99, Mathf.Abs(dir.y) > .01f ? half.y / Mathf.Abs(dir.y) : 99);
            tail.anchoredPosition = dir * Mathf.Min(k * .92f, 1); tail.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 45);
        }
    }
}
