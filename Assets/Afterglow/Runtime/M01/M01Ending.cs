using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// Cierre de Mundo 1 (GDD 10; N6 v2, 16 nov 2026). Pieza dorada (objeto clave, una vez) → Platicio: «¿Qué es eso?» /
    /// «Seguramente mi papá debe saber» (FIN.03A–B) → corte a negro → el Capitán Plata aparece a tu lado → conversación
    /// (FIN.06–FIN.11) → un minero se acerca y habla de la vagoneta abandonada (FIN.17B) → Platicio se une (FIN.13–FIN.16)
    /// → «¡Mundo completado!» → se abre el pasillo del este y se ve la vagoneta → subir [E] → «Continuará». En esa pantalla, E
    /// pide volver al menú principal con Guardar y volver / Volver sin guardar / Cancelar; no guarda solo.
    /// Cargar un cierre ya viajado muestra Continuará; uno con la conversación hecha vuelve con el pasillo abierto.
    /// </summary>
    public sealed class M01Ending : MonoBehaviour
    {
        public M01Dialogue dialogue; public GameObject piece, captain, cart, cartMiner; public Transform cartPath;
        public Sprite sonSprite;
        /// <summary>N6 v2: tramo de pared que cierra el pasillo (visual y colisión), luces del pasillo y Platicio de la cornisa.</summary>
        public GameObject[] passageWall; public GameObject passageLights; public Transform platicio; public Transform minerTarget;
        InputAction interact; bool requested; string step = "Inactivo"; AfterglowPlayer player; GameObject continua;
        M01Progress Data => M01Session.Instance.data;
        public string Step => step;

        void OnEnable() { interact = new InputAction("Ending", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }
        void Awake() { if (piece) piece.SetActive(false); if (captain) captain.SetActive(false); if (cart) cart.SetActive(false); if (cartMiner) cartMiner.SetActive(false); if (passageLights) passageLights.SetActive(false); }

        public void Begin(Vector3 piecePosition)
        {
            player = FindAnyObjectByType<AfterglowPlayer>();
            piece.transform.position = new Vector3(piecePosition.x, piece.transform.position.y, piecePosition.z); piece.SetActive(true);
            step = "Pieza"; dialogue.Begin(new[] { "FIN.02" });
        }

        /// <summary>Al cargar una partida posterior a la victoria.</summary>
        public void Resume()
        {
            player = FindAnyObjectByType<AfterglowPlayer>();
            if (Data.events.Contains("FIN.VIAJE")) { ShowContinua(); step = "Continúa"; return; }
            if (Data.events.Contains("FIN.CONVERSACION")) { captain.SetActive(true); cartMiner.SetActive(true); Figures(); OpenPassage(false); step = "Vagoneta"; return; }
            piece.SetActive(true); step = "Pieza";
        }

        void Update()
        {
            if (piece && piece.activeSelf) piece.transform.Rotate(0, 60 * Time.deltaTime, 0);
            if (!requested) return; requested = false;
            if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
            if (step == "Continúa") { AskMenu(); return; }
            if (!player || player.Dead || dialogue.IsOpen) return;
            if (step == "Pieza" && Near(piece, 2.2f))
            {
                Data.GrantKeyItem("PIEZA");
                StartCoroutine(Conversation());
            }
            // 16 nov: al subir a la vagoneta, corte a «Continuará» (sin pregunta).
            else if (step == "Vagoneta" && Near(cart, 2.6f)) StartCoroutine(Travel());
        }

        bool Near(GameObject target, float r) => target && target.activeSelf && Vector3.Distance(player.transform.position, target.transform.position) < r;

        /// <summary>Espera a que no haya otro diálogo abierto (Begin se ignora si lo hay) y reintenta; así una escena no queda colgada.</summary>
        IEnumerator Talk(params string[] lines)
        {
            bool done = false;
            for (int tries = 0; tries < 600 && !done; tries++)
            {
                while (dialogue.IsOpen) yield return null;
                dialogue.Begin(lines, () => done = true);
                if (dialogue.IsOpen || done) break;
                yield return null;
            }
            while (!done) yield return null;
        }

        CanvasGroup black;
        IEnumerator Fade(float to, float seconds)
        {
            if (!black)
            {
                var go = new GameObject("Corte a negro", typeof(Canvas), typeof(CanvasGroup)); go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; go.GetComponent<Canvas>().sortingOrder = 450;
                var img = new GameObject("Negro", typeof(RectTransform), typeof(Image)); img.transform.SetParent(go.transform, false);
                var r = (RectTransform)img.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero; img.GetComponent<Image>().color = Color.black;
                black = go.GetComponent<CanvasGroup>(); black.alpha = 0; black.blocksRaycasts = false;
            }
            float from = black.alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { black.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            black.alpha = to;
        }

        IEnumerator Conversation()
        {
            step = "Conversación";
            var rules = player.GetComponent<M01PlayerRules>();
            while (M01KeyItemCelebration.Playing || dialogue.IsOpen) yield return null;
            // E33: Platicio pregunta por la pieza.
            yield return Talk("FIN.03A", "FIN.03B");
            piece.SetActive(false);
            // Corte a negro; al volver, el capitán está al lado del jugador y Platicio ha bajado de la cornisa.
            if (rules) rules.scriptedControl = true;
            yield return Fade(1, .5f);
            var right = Vector3.right; var at = player.transform.position;
            captain.transform.position = new Vector3(at.x + 1.8f, captain.transform.position.y, at.z + .3f); captain.SetActive(true); Figures();
            if (platicio) platicio.position = new Vector3(at.x - 1.8f, at.y, at.z + .3f);
            yield return new WaitForSecondsRealtime(.6f);
            yield return Fade(0, .5f);
            yield return Talk("FIN.06", "FIN.08", "FIN.09", "FIN.10", "FIN.11");
            // 16 nov: un minero se acerca y habla de la vagoneta abandonada.
            cartMiner.SetActive(true); Figures();
            var goal = new Vector3(at.x + .2f, cartMiner.transform.position.y, at.z - 2.4f);
            while (Vector3.Distance(cartMiner.transform.position, goal) > .1f) { cartMiner.transform.position = Vector3.MoveTowards(cartMiner.transform.position, goal, 3.2f * Time.deltaTime); yield return null; }
            yield return Talk("FIN.17B");
            // Platicio se une al equipo.
            yield return Talk("FIN.13", "FIN.14", "FIN.15");
            Data.UnlockSon(); if (!Data.events.Contains("FIN.CONVERSACION")) Data.events.Add("FIN.CONVERSACION");
            yield return Talk("FIN.16");
            // «¡Mundo completado!» y se abre el pasillo de la vagoneta.
            M01KeyItemCelebration.WorldComplete();
            yield return null; while (M01KeyItemCelebration.Playing) yield return null;
            OpenPassage(true);
            if (rules) rules.scriptedControl = false;
            step = "Vagoneta";
        }

        /// <summary>El capitán y el minero aparecen ocultos al empezar la escena: al mostrarlos reciben su figura por piezas (E14–E17); el minero no pasea.</summary>
        void Figures()
        {
            M01CharacterRig.Swap();
            if (cartMiner) { var rig = cartMiner.GetComponentInChildren<M01CharacterRig>(); if (rig) rig.pace = false; }
        }

        public bool PassageOpen { get; private set; }
        void OpenPassage(bool announce)
        {
            PassageOpen = true;
            if (passageWall != null) foreach (var w in passageWall) if (w) w.SetActive(false);
            if (passageLights) passageLights.SetActive(true);
            cart.SetActive(true);
            if (!Data.events.Contains("N6.PASILLO")) Data.events.Add("N6.PASILLO");
            if (announce) M01Toast.Message("Se abrió el pasillo de la vagoneta", 2.6f);
        }

        IEnumerator Travel()
        {
            step = "Viaje"; var rules = player.GetComponent<M01PlayerRules>(); rules.scriptedControl = true;
            Data.worldClosed = true; if (!Data.events.Contains("FIN.VIAJE")) Data.events.Add("FIN.VIAJE");
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            var son = new GameObject("Platicio en la vagoneta").AddComponent<SpriteRenderer>(); son.sprite = sonSprite;
            if (platicio) platicio.gameObject.SetActive(false);
            Vector3 a = cart.transform.position, b = cartPath ? cartPath.position : a + Vector3.right * 3;
            for (float t = 0; t < 2.2f; t += Time.deltaTime)
            {
                var p = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t / 2.2f));
                cart.transform.position = p; player.transform.position = p + new Vector3(-.35f, .55f, 0); son.transform.position = p + new Vector3(.45f, .55f, 0);
                yield return null;
            }
            ShowContinua(); step = "Continúa";
        }

        void ShowContinua()
        {
            if (continua) return;
            var rules = player ? player.GetComponent<M01PlayerRules>() : null; if (rules) rules.scriptedControl = true;
            continua = new GameObject("Continuará", typeof(Canvas), typeof(CanvasScaler));
            var canvas = continua.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = continua.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            var bg = new GameObject("Fondo", typeof(RectTransform), typeof(Image)); bg.transform.SetParent(continua.transform, false);
            var r = (RectTransform)bg.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero; bg.GetComponent<Image>().color = new Color(.06f, .04f, .03f, .96f);
            Text("Continuará", 120, new Vector2(0, 40), new Color(1f, .82f, .45f));
            Text("[E] Volver al menú principal", 38, new Vector2(0, -120), new Color(.95f, .9f, .82f));
        }

        void Text(string s, float size, Vector2 pos, Color color)
        {
            var t = new GameObject(s, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); t.transform.SetParent(continua.transform, false);
            ((RectTransform)t.transform).anchoredPosition = pos; ((RectTransform)t.transform).sizeDelta = new Vector2(1600, 200);
            t.text = s; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold;
        }

        void AskMenu()
        {
            if (dialogue.IsOpen) return;
            continua.GetComponent<Canvas>().sortingOrder = 100; // el diálogo de confirmación queda encima
            dialogue.BeginChoice("¿Volver al menú principal?", new[] { "Guardar y volver", "Volver sin guardar", "Cancelar" }, choice =>
            {
                continua.GetComponent<Canvas>().sortingOrder = 500;
                if (choice == 2) return;
                if (choice == 0)
                {
                    var save = new M01SaveFile { scene = SceneManager.GetActiveScene().path, position = player.transform.position, facing = Vector3.right, progress = Data };
                    if (!M01Save.WriteFile(save, M01Save.Path, out var error)) { Debug.LogWarning("M01 save: " + error); dialogue.Begin(new[] { "SYS.02" }); return; }
                }
                M01PlayerRules.ResetTemporary();
                SceneManager.LoadScene(M01Expedition.ScenePath("M01_MENU"));
            }, "Continuará");
        }
    }
}
