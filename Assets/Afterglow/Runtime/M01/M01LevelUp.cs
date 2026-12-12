using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): aviso de subir de nivel. Cuando el nivel del equipo aumenta aparece, sin
    /// pausar el juego, el cartel «¡Subiste de nivel! · Nivel N» (unos 2 s) y un destello dorado alrededor de la protagonista
    /// (anillo que se expande y una luz). Vigila <c>teamLevel</c>, así que cubre cualquier fuente de experiencia.
    /// </summary>
    public sealed class M01LevelUp : MonoBehaviour
    {
        public static int Shown { get; private set; }
        public static int LastLevel { get; private set; }
        int known = -1; M01Progress seen; static Sprite ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<M01LevelUp>()) return;
            var go = new GameObject("Aviso de subir de nivel"); go.hideFlags = HideFlags.HideInHierarchy; DontDestroyOnLoad(go); go.AddComponent<M01LevelUp>();
        }

        void Update()
        {
            var session = M01Session.Instance; if (session == null || session.data == null) return;
            int level = session.data.teamLevel;
            // Primera lectura, partida nueva o cargada (otro objeto de datos): sin aviso.
            if (known < 0 || level < known || seen != session.data) { known = level; seen = session.data; return; }
            if (level > known) { known = level; LastLevel = level; Shown++; StartCoroutine(Show(level)); }
        }

        IEnumerator Show(int level)
        {
            Afterglow.UI.AgAudio.Sfx("subir_nivel");
            var player = FindAnyObjectByType<AfterglowPlayer>();
            var banner = Banner(level); var group = banner.GetComponent<CanvasGroup>(); var panel = (RectTransform)banner.transform.GetChild(0);
            Transform halo = null; Light light = null;
            if (player)
            {
                var h = new GameObject("Destello de nivel"); h.transform.SetParent(player.transform, false); h.transform.localPosition = Vector3.up * 1f;
                var sr = h.AddComponent<SpriteRenderer>(); sr.sprite = Ring(); sr.color = new Color(1f, .82f, .3f, .9f); sr.sortingOrder = 50; halo = h.transform;
                light = h.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, .8f, .35f); light.range = 5; light.shadows = LightShadows.None;
            }
            for (float t = 0; t < 2.4f; t += Time.unscaledDeltaTime)
            {
                float a = t < .25f ? t / .25f : t > 1.9f ? 1 - (t - 1.9f) / .5f : 1;
                if (!group || !panel) yield break;   // 30 nov: el aviso desaparece si cambia la escena a mitad
                group.alpha = a; panel.localScale = Vector3.one * Mathf.Lerp(.8f, 1f, Mathf.Clamp01(t / .25f));
                if (halo)
                {
                    var cam = Camera.main; if (cam) halo.rotation = cam.transform.rotation;
                    float k = Mathf.Clamp01(t / 1.1f); halo.localScale = Vector3.one * Mathf.Lerp(.6f, 3.2f, k);
                    var sr = halo.GetComponent<SpriteRenderer>(); var c = sr.color; c.a = (1 - k) * .9f; sr.color = c;
                    if (light) light.intensity = (1 - k) * 4f;
                }
                yield return null;
            }
            if (halo) Destroy(halo.gameObject);
            Destroy(banner);
        }

        static GameObject Banner(int level)
        {
            var root = new GameObject("Cartel de nivel", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 410;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(root.transform, false);
            var rect = (RectTransform)panel.transform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.pivot = new Vector2(.5f, 1); rect.anchoredPosition = new Vector2(0, -250);
            panel.GetComponent<Image>().color = new Color(.08f, .09f, .13f, .9f);
            var underline = new GameObject("Subrayado", typeof(RectTransform), typeof(Image)); underline.transform.SetParent(panel.transform, false);
            var u = (RectTransform)underline.transform; u.anchorMin = new Vector2(0, 0); u.anchorMax = new Vector2(1, 0); u.pivot = new Vector2(.5f, 0); u.sizeDelta = new Vector2(0, 6);
            underline.GetComponent<Image>().color = new Color(1f, .79f, .32f);
            var label = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)); label.transform.SetParent(panel.transform, false);
            var text = label.GetComponent<TextMeshProUGUI>(); text.alignment = TextAlignmentOptions.Center; text.fontSize = 46; text.raycastTarget = false;
            text.text = "<color=#FFC94F><b>¡Subiste de nivel!</b></color>  <size=80%>Nivel " + level + "</size>"; text.textWrappingMode = TextWrappingModes.NoWrap;
            var l = (RectTransform)label.transform; l.anchorMin = Vector2.zero; l.anchorMax = Vector2.one; l.offsetMin = l.offsetMax = Vector2.zero;
            text.ForceMeshUpdate(); rect.sizeDelta = new Vector2(text.preferredWidth + 90, 92);
            root.GetComponent<CanvasGroup>().alpha = 0;
            return root;
        }

        static Sprite Ring()
        {
            if (ring) return ring;
            const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1 - Mathf.Abs(d - .82f) / .14f) + Mathf.Clamp01(1 - d) * .18f;
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply(); ring = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n / 1.6f); return ring;
        }
    }
}
