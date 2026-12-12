using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 1 dic 2026 (diseñador): cartel con el nombre del jefe durante la presentación, como el de los novatos de Smash Bros.
    /// Ultimate (0:05–0:09): destello blanco que barre la pantalla, pincelada oscura que entra desde la derecha y el nombre
    /// muy grande, inclinado, plateado y con borde oscuro, que entra con un golpe y luego deriva despacio. Determinista
    /// (solo depende del tiempo): sirve para el juego y para el vídeo de aprobación.
    /// </summary>
    public sealed class M01NameCard
    {
        readonly GameObject root; readonly RectTransform brush, nameRect, shadowRect, streak; readonly Image flash, brushImage, streakImage; readonly TMP_Text label, shadow; readonly CanvasGroup group;
        static Sprite brushSprite, streakSprite;

        public M01NameCard(string name)
        {
            root = new GameObject("Cartel del jefe · " + name, typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 620;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            group = root.GetComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            brush = Box("pincelada", new Vector2(1500, 300), new Vector2(150, -250), out brushImage); brushImage.sprite = BrushSprite(); brushImage.color = new Color(.04f, .03f, .03f, .86f); brush.localRotation = Quaternion.Euler(0, 0, 6); brush.pivot = new Vector2(1, .5f); brush.anchoredPosition += new Vector2(750, 0);
            shadow = Text("sombra", name, new Color(0, 0, 0, .55f)); shadowRect = shadow.rectTransform;
            label = Text("nombre", name, Color.white); nameRect = label.rectTransform;
            label.enableVertexGradient = true; label.colorGradient = new VertexGradient(Color.white, Color.white, new Color(.72f, .76f, .86f), new Color(.66f, .7f, .8f));
            label.outlineWidth = .2f; label.outlineColor = new Color32(26, 18, 14, 255);
            streak = Box("estela", new Vector2(2600, 120), Vector2.zero, out streakImage); streakImage.sprite = StreakSprite(); streakImage.color = new Color(1, 1, 1, 0); streak.localRotation = Quaternion.Euler(0, 0, 6);
            var f = Box("destello", new Vector2(1920, 1080), Vector2.zero, out flash); f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.sizeDelta = Vector2.zero; flash.color = new Color(1, 1, 1, 0);
            group.alpha = 0;
        }

        RectTransform Box(string n, Vector2 size, Vector2 pos, out Image img)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Image)); go.transform.SetParent(root.transform, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = size; r.anchoredPosition = pos;
            img = go.GetComponent<Image>(); img.raycastTarget = false; return r;
        }

        TMP_Text Text(string n, string value, Color color)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(root.transform, false);
            var t = go.GetComponent<TextMeshProUGUI>(); t.text = value; t.font = Afterglow.UI.AgFonts.BalooBold; t.fontSize = 185; t.fontStyle = FontStyles.Italic | FontStyles.Bold;
            t.color = color; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false; t.characterSpacing = -2;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(1700, 300); r.localRotation = Quaternion.Euler(0, 0, 6);
            return t;
        }

        static float OutBack(float x) { const float c1 = 1.9f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2); }

        /// <summary>«t» en segundos desde que empieza el cartel; fuera de [0, length] no se ve.</summary>
        public void Show(float t, float length)
        {
            if (!root) return;
            bool on = t >= 0 && t <= length; root.SetActive(on); if (!on) return;
            group.alpha = 1;
            // Destello: blanco total en el corte y se apaga en 0,2 s; vuelve un instante al salir.
            float flashA = Mathf.Clamp01(1 - t / .2f) * .95f + Mathf.Clamp01((t - (length - .12f)) / .12f) * .8f;
            flash.color = new Color(1, 1, 1, flashA);
            // Estela de luz que cruza la pantalla de derecha a izquierda al entrar el nombre.
            float sw = Mathf.Clamp01((t - .05f) / .35f); streak.anchoredPosition = new Vector2(Mathf.Lerp(1900, -1900, sw), -250); streakImage.color = new Color(1, .97f, .85f, Mathf.Sin(sw * Mathf.PI) * .9f);
            // Pincelada: se despliega desde la derecha en 0,22 s.
            float bw = Mathf.Clamp01((t - .04f) / .22f); brush.localScale = new Vector3(Mathf.SmoothStep(0, 1, bw), 1 + (1 - bw) * .25f, 1);
            // Nombre: entra desde la derecha, grande, con golpe (out-back), y después deriva despacio a la izquierda.
            float e = Mathf.Clamp01((t - .08f) / .2f), ease = OutBack(e), hold = Mathf.Clamp01((t - .28f) / (length - .28f));
            var pos = new Vector2(Mathf.LerpUnclamped(1250, 110, ease) - 40 * hold, -240 + Mathf.LerpUnclamped(30, 0, ease));
            float scale = Mathf.LerpUnclamped(1.5f, 1f, ease) * (1 + .04f * hold);
            float exit = Mathf.Clamp01((t - (length - .15f)) / .15f); scale *= 1 + exit * .25f;
            nameRect.anchoredPosition = pos; nameRect.localScale = Vector3.one * scale;
            shadowRect.anchoredPosition = pos + new Vector2(10, -12); shadowRect.localScale = Vector3.one * scale;
            label.alpha = Mathf.Clamp01(e * 4) * (1 - exit); shadow.alpha = label.alpha * .55f;
            brushImage.color = new Color(.04f, .03f, .03f, .86f * (1 - exit));
        }

        public void Destroy() { if (root) Object.Destroy(root); }

        /// <summary>Pincelada procedural: banda con bordes irregulares y cola deshilachada a la izquierda.</summary>
        static Sprite BrushSprite()
        {
            if (brushSprite) return brushSprite;
            const int w = 512, h = 128; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rnd = new System.Random(5); var top = new float[w]; var bottom = new float[w];
            float a = 0, b = 0; for (int x = 0; x < w; x++) { a += ((float)rnd.NextDouble() - .5f) * 3; b += ((float)rnd.NextDouble() - .5f) * 3; a *= .93f; b *= .93f; top[x] = a; bottom[x] = b; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, thin = Mathf.Lerp(.18f, 0, Mathf.Clamp01(u * 3)), lo = h * (.12f + thin) + bottom[x], hi = h * (.88f - thin) + top[x];
                float edge = Mathf.Min(y - lo, hi - y); float alpha = Mathf.Clamp01(edge / 3f) * Mathf.Clamp01(u * 6f);
                if (u < .3f && (y * 7 + x / 9) % 11 < 3) alpha *= .35f; // fibras de la cola
                tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            tex.Apply(); return brushSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }

        static Sprite StreakSprite()
        {
            if (streakSprite) return streakSprite;
            const int w = 256, h = 32; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float v = 1 - Mathf.Abs(y - h / 2f) / (h / 2f), u = x / (float)w;
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(v, 2.2f) * Mathf.Sin(u * Mathf.PI)));
            }
            tex.Apply(); return streakSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }
    }
}
