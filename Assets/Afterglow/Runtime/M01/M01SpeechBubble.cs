using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 11 nov: el diálogo pasa a ser un bocadillo en la parte superior con una cola que apunta a quien habla, como en un
    /// cómic (referencia: Paper Mario), y la cámara se acerca para encuadrar al hablante junto al jugador. Los textos del
    /// sistema, el teléfono y el inventario no tienen cola ni mueven la cámara. Se instala sobre el M01Dialogue de cada escena.
    /// </summary>
    public sealed class M01SpeechBubble : MonoBehaviour
    {
        M01Dialogue dialogue; RectTransform panel, tail; Image tailImage; Camera cam; AfterglowPlayer player;
        bool placed, framing; string speaker; Transform speakerTarget;
        Vector2 fullSize, fullTextMax; RectTransform text; TMPro.TMP_Text body; (Vector2, Vector2)[] choiceOriginal;
        /// <summary>13 nov: altura del bocadillo para 3 líneas y el botón «Siguiente» (antes 320, tapaba la parte de arriba).</summary>
        public const float CompactHeight = 220, CompactTextTop = 40;
        /// <summary>Hablante encontrado en escena para la línea actual (para pruebas).</summary>
        public static string FocusedSpeaker { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; Attach(); }
        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();
        static void Attach() { foreach (var d in FindObjectsByType<M01Dialogue>()) if (!d.GetComponent<M01SpeechBubble>()) d.gameObject.AddComponent<M01SpeechBubble>(); }

        void Start()
        {
            dialogue = GetComponent<M01Dialogue>();
            panel = dialogue && dialogue.panel ? (RectTransform)dialogue.panel.transform : null;
            if (!panel) return;
            // 13 nov: el menú de inicio conserva su panel centrado abajo; el bocadillo es solo para escenas con jugador.
            if (SceneManager.GetActiveScene().name == "M01_MENU" || !FindAnyObjectByType<AfterglowPlayer>()) return;
            fullSize = panel.sizeDelta; body = dialogue.body; text = body ? body.rectTransform : null; if (text) fullTextMax = text.offsetMax;
            if (body) { body.enableAutoSizing = true; body.fontSizeMax = body.fontSize; body.fontSizeMin = Mathf.Min(20, body.fontSize); }
            // Arriba y centrado, con margen; conserva tamaño y estilo del panel.
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 1); panel.pivot = new Vector2(.5f, 1); panel.anchoredPosition = new Vector2(0, -34);
            var t = new GameObject("Cola del bocadillo", typeof(RectTransform), typeof(Image)); t.transform.SetParent(panel, false);
            tail = (RectTransform)t.transform; tail.anchorMin = tail.anchorMax = new Vector2(.5f, 0); tail.pivot = new Vector2(.5f, 1); tail.sizeDelta = new Vector2(70, 64);
            tailImage = t.GetComponent<Image>(); tailImage.sprite = TailSprite(); tailImage.raycastTarget = false;
            var bg = panel.GetComponent<Image>(); tailImage.color = bg ? bg.color : Color.white;
            placed = true;
        }

        static Sprite tailSprite;
        /// <summary>Triángulo con borde oscuro, apuntando hacia abajo.</summary>
        static Sprite TailSprite()
        {
            if (tailSprite) return tailSprite;
            const int w = 70, h = 64; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float v = (float)y / (h - 1); // 0 abajo (punta), 1 arriba (base)
                    float half = v * (w / 2f - 4) + 1; float d = Mathf.Abs(x - w / 2f);
                    bool inside = d <= half; bool edge = inside && d > half - 4;
                    px[y * w + x] = !inside ? Color.clear : edge ? new Color(.2f, .16f, .12f, 1) : Color.white;
                }
            tex.SetPixels(px); tex.Apply(); tailSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, 1), 100); return tailSprite;
        }

        /// <summary>Busca en escena a quien habla: figura por piezas con ese nombre (la más cercana al jugador) o el altar del Tío.</summary>
        Transform FindSpeaker(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
            var p = player ? player.transform.position : Vector3.zero;
            var rig = M01CharacterRig.SpeakerRig(name, p);
            if (rig) return rig.transform;
            if (name == "Altar del Tío") { var altar = FindObjectsByType<M01Altar>().OrderBy(a => Vector3.Distance(a.transform.position, p)).FirstOrDefault(); if (altar) return altar.transform; }
            return null;
        }

        /// <summary>Puntos repartidos por el cuerpo (dos lados y tres alturas) para saber qué tapa a un personaje.</summary>
        static Vector3[] Body(Camera cam, Vector3 feet, float height)
        {
            var side = cam.transform.right; side.y = 0; side = side.normalized * .32f;
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (float h in new[] { .25f, .55f, .9f }) foreach (float s in new[] { -1f, 0, 1f }) pts.Add(feet + Vector3.up * (height * h) + side * s);
            return pts.ToArray();
        }

        static Vector3 Head(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (rs.Length == 0) return t.position + Vector3.up * 2;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        void LateUpdate()
        {
            if (!placed) return;
            bool open = dialogue.IsOpen && dialogue.panel.alpha > .5f;
            // 30 nov: con la interfaz nueva el bocadillo es el del prototipo, abajo (AgDialogueSkin); aquí solo queda el encuadre.
            bool skin = Afterglow.UI.AgDialogueSkin.Active;
            if (skin)
            {
                if (tail) tail.gameObject.SetActive(false);
                if (open)
                {
                    var pc = new Vector3[4]; panel.GetWorldCorners(pc); var cv = panel.GetComponentInParent<Canvas>();
                    float topY = RectTransformUtility.WorldToScreenPoint(cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null, pc[1]).y / Mathf.Max(1, Screen.height);
                    float bottom = Mathf.Clamp(topY + .03f, .1f, .6f); AfterglowCamera.FreeViewport = new Rect(.07f, bottom, .86f, .95f - bottom);
                }
                goto Framing;
            }
            // Compacto para 3 líneas; con opciones a elegir vuelve a la altura completa para que quepan.
            // 13 nov: con 1–2 opciones (altar del Tío, encargos) el bocadillo también es compacto: botones algo más bajos y juntos.
            // Con 3 o más (teléfono) vuelve a la altura completa para que quepan.
            var choiceRects = panel.Cast<Transform>().Where(c => c.name.StartsWith("Choice")).Select(c => (RectTransform)c).ToArray();
            if (choiceOriginal == null) choiceOriginal = choiceRects.Select(c => (c.anchoredPosition, c.sizeDelta)).ToArray();
            int active = choiceRects.Count(c => c.gameObject.activeSelf); bool full = active > 2;
            for (int i = 0; i < choiceRects.Length && i < choiceOriginal.Length; i++)
            {
                if (full) { choiceRects[i].anchoredPosition = choiceOriginal[i].Item1; choiceRects[i].sizeDelta = choiceOriginal[i].Item2; }
                else { choiceRects[i].anchoredPosition = new Vector2(choiceOriginal[i].Item1.x, -46 - i * 56); choiceRects[i].sizeDelta = new Vector2(choiceOriginal[i].Item2.x, 50); }
            }
            // 17 nov (diseñador): con opciones a la derecha (teléfono, altar), el texto termina antes de los botones y salta
            // de línea; antes pasaba por debajo de ellos.
            float right = fullTextMax.x;
            if (text && active > 0 && text.anchorMax.x > .99f)
            {
                float choiceLeft = float.MaxValue; var corners = new Vector3[4];
                foreach (var c in choiceRects) { if (!c.gameObject.activeSelf) continue; c.GetWorldCorners(corners); choiceLeft = Mathf.Min(choiceLeft, panel.InverseTransformPoint(corners[0]).x); }
                if (choiceLeft < float.MaxValue) right = Mathf.Min(fullTextMax.x, -(panel.rect.xMax - choiceLeft) - 24);
            }
            // 17 nov (diseñador): el bocadillo crece si el texto no cabe (la carta de los padres se cortaba por arriba).
            float height = full ? fullSize.y : CompactHeight;
            if (text && body && !full)
            {
                float width = panel.rect.width + right - text.offsetMin.x;
                float need = body.GetPreferredValues(body.text, Mathf.Max(200, width), 0).y + CompactTextTop + 96;
                height = Mathf.Clamp(need, CompactHeight, 560);
            }
            panel.sizeDelta = new Vector2(fullSize.x, height);
            if (text) text.offsetMax = new Vector2(right, full ? fullTextMax.y : -CompactTextTop);
            // La zona libre para encuadrar personajes termina justo debajo del bocadillo.
            if (open)
            {
                var pc = new Vector3[4]; panel.GetWorldCorners(pc); var cv = panel.GetComponentInParent<Canvas>();
                var bottom = RectTransformUtility.WorldToScreenPoint(cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null, pc[0]).y / Mathf.Max(1, Screen.height);
                float top = Mathf.Clamp(bottom - .05f, .35f, .9f);
                AfterglowCamera.FreeViewport = new Rect(.07f, .05f, .86f, top - .05f);
            }
            Framing:
            string now = open ? dialogue.CurrentSpeaker : null;
            if (now != speaker) { speaker = now; speakerTarget = FindSpeaker(now); FocusedSpeaker = speakerTarget ? now : null; }
            if (!open || !speakerTarget) { if (tail) tail.gameObject.SetActive(false); if (framing) { AfterglowCamera.FocusOverride = null; AfterglowCamera.FramePoints = null; framing = false; } M01Occluders.Clear(); return; }
            if (!cam) cam = Camera.main;
            var head = Head(speakerTarget);
            if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
            var mid = player ? Vector3.Lerp(player.transform.position + Vector3.up * 1.6f, head, .5f) : head;
            AfterglowCamera.FocusOverride = mid;
            // 17 nov (diseñador): encuadre que mete a los dos enteros (pies y cabeza) debajo del bocadillo.
            var feet = new Vector3(head.x, speakerTarget.position.y, head.z);
            AfterglowCamera.FramePoints = player ? new[] { player.transform.position, player.transform.position + Vector3.up * 1.95f, feet, head + Vector3.up * .15f } : new[] { feet, head };
            framing = true;
            // 17 nov (diseñador): lo que tape a los personajes durante el diálogo (marcos de puerta, bloques) se oculta.
            if (cam && player) M01Occluders.Hide(cam, Body(cam, player.transform.position, 1.9f).Concat(Body(cam, feet, Mathf.Max(1.2f, head.y - feet.y))).ToArray());
            // Cola: apunta a la cabeza del hablante en pantalla, dentro del ancho del bocadillo.
            if (cam && !skin)
            {
                var sp = cam.WorldToScreenPoint(head + Vector3.up * .15f);
                var canvas = panel.GetComponentInParent<Canvas>(); var root = (RectTransform)canvas.transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, sp, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
                float halfW = panel.rect.width / 2 - 60;
                tail.anchoredPosition = new Vector2(Mathf.Clamp(local.x, -halfW, halfW), 4);
                tail.gameObject.SetActive(sp.z > 0);
            }
        }

        void OnDisable() { AfterglowCamera.FocusOverride = null; AfterglowCamera.FramePoints = null; M01Occluders.Clear(); }
    }
}
