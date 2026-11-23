using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 23 nov 2026 (diseñador, referencia «A Open» de Paper Mario): bocadillo blanco sobre la cabeza de la protagonista con
    /// la tecla E y la acción que haría: «Interactuar» con un personaje, «Entrar» en una puerta y «Usar» en palancas, agujas,
    /// altares y otros mecanismos. Sigue el mismo criterio que la E de cada objeto: alcance, gana el más cercano, y no sale
    /// durante diálogos, transiciones, pausa ni cuando la acción ya está hecha.
    /// </summary>
    public sealed class M01InteractPrompt : MonoBehaviour
    {
        public const string Talk = "Interactuar", Enter = "Entrar", Use = "Usar";
        /// <summary>Texto mostrado ahora (vacío si no hay aviso). Para pruebas.</summary>
        public static string Current { get; private set; } = "";

        RectTransform bubble; TextMeshProUGUI label; CanvasGroup group; float alpha, nextScan; string shown = "";
        static Sprite round, dot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<M01InteractPrompt>()) return;
            var go = new GameObject("Aviso de interacción"); go.hideFlags = HideFlags.HideInHierarchy; DontDestroyOnLoad(go); go.AddComponent<M01InteractPrompt>();
        }

        void Awake() { Build(); }

        void LateUpdate()
        {
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .1f;
                string action = player ? Find(player, out _) : null;
                Current = action ?? "";
                if (!string.IsNullOrEmpty(action) && action != shown) { shown = action; label.text = action; Resize(); }
            }
            alpha = Mathf.MoveTowards(alpha, Current.Length > 0 ? 1 : 0, Time.unscaledDeltaTime * 8);
            group.alpha = alpha;
            var cam = Camera.main;
            if (alpha <= 0 || !player || !cam) return;
            var screen = cam.WorldToScreenPoint(player.transform.position + Vector3.up * 2.35f);
            if (screen.z < 0) { group.alpha = 0; return; }
            var canvas = (RectTransform)bubble.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var local);
            bubble.anchoredPosition = local + Vector2.up * (24 + 6 * (1 - alpha));
            bubble.localScale = Vector3.one * Mathf.Lerp(.85f, 1, alpha);
        }

        // Caché de objetos con E: se rehace cada 1,5 s o al cambiar de escena (buscar en toda la escena cada 0,1 s era caro).
        static readonly System.Collections.Generic.List<MonoBehaviour> candidates = new System.Collections.Generic.List<MonoBehaviour>();
        static M01Dialogue[] dialogues = new M01Dialogue[0];
        static float cachedAt = -99; static string cachedScene = "";
        static void Refresh()
        {
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); string scene = active.path; // al recargar la misma escena, los objetos destruidos se saltan (comprobación !mb) hasta el siguiente refresco
            if (scene == cachedScene && Time.unscaledTime - cachedAt < 1.5f) return;
            cachedScene = scene; cachedAt = Time.unscaledTime; candidates.Clear();
            dialogues = FindObjectsByType<M01Dialogue>(FindObjectsSortMode.None);
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is M01RouteDoor || mb is M01QuestNPC || mb is M01ServiceNPC || mb is M01Investigation || mb is M01DialoguePoint || mb is M01CartMiner
                    || mb is M01EscortNPC || mb is M01RescueDoor || mb is M01StoryPoint || mb is M01Altar || mb is M01CartResetLever || mb is M01CounterweightBridge
                    || mb is M01CrystalLever || mb is M01EventLever || mb is M01RailSwitch || mb is M01SignPlate) candidates.Add(mb);
        }

        /// <summary>Acción con E al alcance de la protagonista (la más cercana) o null.</summary>
        public static string Find(AfterglowPlayer player, out Component target)
        {
            target = null;
            if (player.Dead || Time.timeScale == 0 || M01Expedition.Transitioning) return null;
            var rules = player.GetComponent<M01PlayerRules>(); if (rules && rules.BlocksControl) return null;
            Refresh();
            foreach (var d in dialogues) if (d && d.IsOpen) return null;
            if (M01KeyItemCelebration.Playing) return null;
            var data = M01Session.Instance != null ? M01Session.Instance.data : null;
            Vector3 p = player.transform.position; string best = null; float bestD = float.MaxValue; Component found = null;
            void Offer(MonoBehaviour mb, float reach, string action, bool flat = false, float vertical = 0)
            {
                if (!mb || !mb.isActiveAndEnabled) return;
                var d = mb.transform.position - p; if (vertical > 0 && Mathf.Abs(d.y) > vertical) return; if (flat) d.y = 0;
                float m = d.magnitude; if (m > reach || m >= bestD) return;
                bestD = m; best = action; found = mb;
            }
            foreach (var mb in candidates)
            {
                switch (mb)
                {
                    case M01RouteDoor door when door.requiresInteract:
                        if (data != null && door.blockedWhenWorldClosed && data.worldClosed) break;
                        Offer(door, door.interactionRadius, Enter, true, door.verticalTolerance); break;
                    case M01QuestNPC q: Offer(q, 2.4f, Talk); break;
                    case M01ServiceNPC s: Offer(s, 2.4f, Talk); break;
                    case M01Investigation i: Offer(i, 2f, Talk); break;
                    case M01DialoguePoint dp: Offer(dp, dp.radius, Talk); break;
                    case M01CartMiner cm: Offer(cm, 2.4f, Talk); break;
                    case M01EscortNPC en: Offer(en, 2.2f, Talk); break;
                    case M01RescueDoor rd: Offer(rd, 2.2f, Talk); break;
                    case M01StoryPoint sp when !sp.automatic:
                        if (data == null || (!string.IsNullOrEmpty(sp.eventId) && data.events.Contains(sp.eventId))) break;
                        if (!string.IsNullOrEmpty(sp.prerequisiteEvent) && !data.events.Contains(sp.prerequisiteEvent)) break;
                        Offer(sp, sp.radius, Talk); break;
                    case M01Altar a: Offer(a, a.interactionRadius, Use); break;
                    case M01CartResetLever cr: Offer(cr, cr.radius, Use); break;
                    case M01CounterweightBridge cb: Offer(cb, 1.8f, Use); break;
                    case M01CrystalLever cl: Offer(cl, cl.radius, Use, true, cl.verticalTolerance); break;
                    case M01EventLever el:
                        if (data != null && data.events.Contains(el.eventId)) break;
                        Offer(el, el.radius, Use, true, el.verticalTolerance); break;
                    case M01RailSwitch rs: Offer(rs, rs.radius, Use, true, .9f); break;
                    case M01SignPlate pl:
                        if (data != null && data.events.Contains(pl.eventId)) break;
                        Offer(pl, pl.radius, Use); break;
                }
            }
            target = found;
            return best;
        }

        void Build()
        {
            var root = new GameObject("Lienzo", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)); root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 380;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            group = root.GetComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = false; group.interactable = false;
            var b = new GameObject("Bocadillo", typeof(RectTransform), typeof(Image)); b.transform.SetParent(root.transform, false);
            bubble = (RectTransform)b.transform; bubble.anchorMin = bubble.anchorMax = new Vector2(.5f, .5f); bubble.pivot = new Vector2(.5f, 0);
            var img = b.GetComponent<Image>(); img.sprite = Round(); img.type = Image.Type.Sliced; img.color = Color.white; img.raycastTarget = false;
            b.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            // Pico del bocadillo, hacia la cabeza.
            var tail = new GameObject("Pico", typeof(RectTransform), typeof(Image)); tail.transform.SetParent(bubble, false);
            var tr = (RectTransform)tail.transform; tr.anchorMin = tr.anchorMax = new Vector2(.5f, 0); tr.sizeDelta = new Vector2(22, 22); tr.anchoredPosition = new Vector2(0, 2); tr.localRotation = Quaternion.Euler(0, 0, 45);
            tail.GetComponent<Image>().raycastTarget = false; tail.transform.SetAsFirstSibling();
            // Tecla E: círculo oscuro con la letra blanca.
            var key = new GameObject("Tecla", typeof(RectTransform), typeof(Image)); key.transform.SetParent(bubble, false);
            var kr = (RectTransform)key.transform; kr.anchorMin = kr.anchorMax = new Vector2(0, .5f); kr.pivot = new Vector2(0, .5f); kr.sizeDelta = new Vector2(46, 46); kr.anchoredPosition = new Vector2(12, 0);
            var ki = key.GetComponent<Image>(); ki.sprite = Dot(); ki.color = new Color(.16f, .55f, .3f); ki.raycastTarget = false;
            var e = Text(key.transform, "E", 32, Color.white); e.fontStyle = FontStyles.Bold;
            label = Text(bubble, "", 34, new Color(.12f, .12f, .14f));
            var lr = label.rectTransform; lr.anchorMin = new Vector2(0, 0); lr.anchorMax = new Vector2(1, 1); lr.offsetMin = new Vector2(68, 0); lr.offsetMax = new Vector2(-18, 0);
            label.alignment = TextAlignmentOptions.MidlineLeft;
        }

        static TextMeshProUGUI Text(Transform parent, string value, float size, Color color)
        {
            var go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>(); t.text = value; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return t;
        }

        void Resize() { label.ForceMeshUpdate(); bubble.sizeDelta = new Vector2(label.preferredWidth + 92, 62); }

        static Sprite Round()
        {
            if (round) return round;
            const int s = 64, r = 28; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float cx = Mathf.Clamp(x + .5f, r, s - r), cy = Mathf.Clamp(y + .5f, r, s - r);
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + .5f)));
            }
            tex.Apply();
            return round = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        static Sprite Dot()
        {
            if (dot) return dot;
            const int s = 64; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s / 2f, s / 2f));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(s / 2f - d)));
            }
            tex.Apply();
            return dot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f));
        }
    }
}
