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
        bool placed; string speaker; Transform speakerTarget;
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
            var rig = FindObjectsByType<M01CharacterRig>().Where(r => r.isActiveAndEnabled && r.displayName == name && (!player || !r.transform.IsChildOf(player.transform)))
                .OrderBy(r => Vector3.Distance(r.transform.position, p)).FirstOrDefault();
            if (rig) return rig.transform;
            if (name == "Altar del Tío") { var altar = FindObjectsByType<M01Altar>().OrderBy(a => Vector3.Distance(a.transform.position, p)).FirstOrDefault(); if (altar) return altar.transform; }
            return null;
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
            // Compacto para 3 líneas; con opciones a elegir vuelve a la altura completa para que quepan.
            // 13 nov: con 1–2 opciones (altar del Tío, encargos) el bocadillo también es compacto: botones algo más bajos y juntos.
            // Con 3 o más (teléfono) vuelve a la altura completa para que quepan.
            var choiceRects = panel.Cast<Transform>().Where(c => c.name.StartsWith("Choice")).Select(c => (RectTransform)c).ToArray();
            if (choiceOriginal == null) choiceOriginal = choiceRects.Select(c => (c.anchoredPosition, c.sizeDelta)).ToArray();
            int active = choiceRects.Count(c => c.gameObject.activeSelf); bool full = active > 2;
            panel.sizeDelta = new Vector2(fullSize.x, full ? fullSize.y : CompactHeight);
            if (text) text.offsetMax = new Vector2(fullTextMax.x, full ? fullTextMax.y : -CompactTextTop);
            for (int i = 0; i < choiceRects.Length && i < choiceOriginal.Length; i++)
            {
                if (full) { choiceRects[i].anchoredPosition = choiceOriginal[i].Item1; choiceRects[i].sizeDelta = choiceOriginal[i].Item2; }
                else { choiceRects[i].anchoredPosition = new Vector2(choiceOriginal[i].Item1.x, -46 - i * 56); choiceRects[i].sizeDelta = new Vector2(choiceOriginal[i].Item2.x, 50); }
            }
            string now = open ? dialogue.CurrentSpeaker : null;
            if (now != speaker) { speaker = now; speakerTarget = FindSpeaker(now); FocusedSpeaker = speakerTarget ? now : null; }
            if (!open || !speakerTarget) { tail.gameObject.SetActive(false); AfterglowCamera.FocusOverride = null; return; }
            if (!cam) cam = Camera.main;
            var head = Head(speakerTarget);
            // Cámara: punto medio entre el jugador y quien habla, a la altura de las cabezas.
            if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
            var mid = player ? Vector3.Lerp(player.transform.position + Vector3.up * 1.6f, head, .5f) : head;
            AfterglowCamera.FocusOverride = mid;
            // Cola: apunta a la cabeza del hablante en pantalla, dentro del ancho del bocadillo.
            if (cam)
            {
                var sp = cam.WorldToScreenPoint(head + Vector3.up * .15f);
                var canvas = panel.GetComponentInParent<Canvas>(); var root = (RectTransform)canvas.transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, sp, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
                float halfW = panel.rect.width / 2 - 60;
                tail.anchoredPosition = new Vector2(Mathf.Clamp(local.x, -halfW, halfW), 4);
                tail.gameObject.SetActive(sp.z > 0);
            }
        }

        void OnDisable() { AfterglowCamera.FocusOverride = null; }
    }
}
