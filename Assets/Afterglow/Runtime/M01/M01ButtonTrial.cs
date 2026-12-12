using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Afterglow.M01
{
    /// <summary>
    /// 13 nov (N3 v4): «Cinco botones bajo el derrumbe» (N03S06).
    /// Primera entrada: temblor, Platicio dice N3.11 y una roca tapa la puerta R; el cronómetro empieza al cerrar la burbuja.
    /// Los botones tienen un orden fijo: un acierto queda encendido; un error apaga la secuencia y el reloj sigue (sin daño).
    /// Tiempo agotado: sacudida fuerte, más piedras, fundido y reaparición en N03S10 junto a la puerta de S06 con N3.12.
    /// Éxito: se registra N3.BOTONES (permanente y guardado): reja abierta, sin roca, sin escena y paso en ambos sentidos.
    /// </summary>
    public sealed class M01ButtonTrial : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public M01TrialButton[] buttons;            // en el orden correcto
        public GameObject entryRock; public M01RouteDoor entryDoor;
        public M01RockfallTrap[] traps;
        public float seconds = 60;
        public string eventId = "N3.BOTONES", introLine = "N3.11", failLine = "N3.12";
        public string respawnScene = "N03S10"; public Vector3 respawnPoint;
        public enum State { Idle, Intro, Running, Escaping, Failing, Done }
        /// <summary>17 nov (diseñador): tras los cinco botones el reloj sigue y caen más piedras hasta cruzar la puerta.</summary>
        public float escapeInterval = .6f;
        public State Current { get; private set; }
        public float Remaining { get; private set; }
        public int Progress { get; private set; }
        public static string PendingSystemLine;
        /// <summary>Solo para pruebas: acorta el tiempo restante (N3PlayChecks fuerza el fallo sin esperar 60 s).</summary>
        public void ForceRemaining(float s) => Remaining = s;
        TMP_Text hud; Vector3 rockRest;

        void Start()
        {
            foreach (var b in buttons) b.trial = this;
            if (entryRock) rockRest = entryRock.transform.position;
            if (M01Session.Instance.data.events.Contains(eventId)) { Finish(true); return; }
            SetTraps(false, 1.2f);
            if (entryRock) entryRock.SetActive(false);
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            Current = State.Intro; Remaining = seconds; Progress = 0;
            foreach (var b in buttons) b.SetLit(false);
            // 14 nov: esperar a que termine la llegada (fundido con el tiempo detenido); si el diálogo se abre antes, al cerrarse
            // devolvería la escala 0 de la transición y el jugador quedaría congelado.
            if (entryRock) { entryRock.SetActive(true); entryRock.transform.position = rockRest + Vector3.up * 6; }
            if (entryDoor) entryDoor.enabled = false;
            for (float guard = 0; (M01Expedition.Transitioning || Time.timeScale == 0) && guard < 10; guard += Time.unscaledDeltaTime) yield return null;
            yield return null;
            M01CameraShake.Shake(.22f, 2.6f);
            if (entryRock)
            {
                entryRock.SetActive(true); if (entryDoor) entryDoor.enabled = false;
                for (float t = 0; t < .55f; t += Time.unscaledDeltaTime) { entryRock.transform.position = rockRest + Vector3.up * Mathf.Lerp(6, 0, t / .55f); yield return null; }
                entryRock.transform.position = rockRest;
            }
            bool closed = false;
            if (dialogue) dialogue.Begin(new[] { introLine }, () => closed = true); else closed = true;
            while (!closed) yield return null;
            Current = State.Running; SetTraps(true, 1.2f); ShowHud(true);
        }

        void Update()
        {
            if (Current != State.Running && Current != State.Escaping) return;
            if (Time.timeScale == 0) return;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (player && player.Dead) { ShowHud(false); if (Current == State.Escaping) Unlock(); Current = State.Idle; return; }
            Remaining -= Time.deltaTime;
            if (hud) { int s = Mathf.Max(0, Mathf.CeilToInt(Remaining)); hud.text = (Current == State.Escaping ? "¡Sal por la puerta! " : "Tiempo ") + s / 60 + ":" + (s % 60).ToString("00"); hud.color = s <= 10 ? new Color(1f, .45f, .4f) : new Color(1f, .86f, .45f); }
            if (Remaining <= 0) StartCoroutine(Fail());
        }

        public void Press(M01TrialButton b)
        {
            if (Current != State.Running || b.Lit) return;
            if (b == buttons[Progress])
            {
                b.SetLit(true); Progress++;
                M01Toast.Message(Progress + " de " + buttons.Length, 1.1f); // 1 dic (diseñador): «x de 5»
                if (Progress == buttons.Length) Escape();
            }
            else
            {
                foreach (var x in buttons) x.SetLit(false);
                Progress = 0; M01CameraShake.Shake(.12f, .35f);
                M01Toast.Message("Secuencia apagada", 1.4f);
            }
        }

        /// <summary>
        /// 17 nov (diseñador): con los cinco botones se abre la reja, pero el reloj de 1 min sigue corriendo y caen más piedras
        /// hasta que el jugador cruza la puerta (al salir de la escena el reto queda superado). Si el tiempo se acaba antes,
        /// falla como siempre y los botones vuelven a apagarse.
        /// </summary>
        void Escape()
        {
            Current = State.Escaping;
            var data = M01Session.Instance.data; if (!data.events.Contains(eventId)) data.events.Add(eventId);
            if (entryRock) entryRock.SetActive(false); if (entryDoor) entryDoor.enabled = true;
            SetTraps(true, escapeInterval); M01CameraShake.Shake(.18f, 1.2f);
            // 25 nov: un solo aviso; la reja de este evento no repite «La reja se abrió».
            foreach (var g in FindObjectsByType<M01Gate>()) if (g.eventId == eventId) g.openedMessage = null;
            M01Toast.Message("¡La reja se abrió! Sal antes de que se acabe el tiempo", 2.4f);
        }

        void Unlock() { M01Session.Instance.data.events.Remove(eventId); }

        IEnumerator Fail()
        {
            if (Current == State.Escaping) Unlock();
            Current = State.Failing; ShowHud(false);
            M01CameraShake.Shake(.6f, 2.2f); SetTraps(true, .3f, true); // más piedras, sin daño: el castigo es repetir
            if (traps != null) foreach (var t in traps) if (t) foreach (var r in t.GetComponentsInChildren<M01FallingRock>()) r.damage = 0;
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) yield return null;
            PendingSystemLine = failLine;
            M01Expedition.Travel(respawnScene, respawnPoint, false, false, true);
        }

        void Finish(bool restored)
        {
            Current = State.Done; ShowHud(false); SetTraps(false, 1.2f);
            foreach (var b in buttons) b.SetLit(true);
            var data = M01Session.Instance.data; if (!data.events.Contains(eventId)) data.events.Add(eventId);
            if (entryRock) entryRock.SetActive(false); if (entryDoor) entryDoor.enabled = true;
            if (!restored) M01CameraShake.Stop(); // el aviso «La reja se abrió» lo da la propia reja
        }

        void SetTraps(bool on, float interval, bool harmless = false) { if (traps == null) return; foreach (var t in traps) if (t) { t.enabled = on; t.interval = interval; t.harmless = harmless; } }

        void ShowHud(bool on)
        {
            if (on && !hud)
            {
                var go = new GameObject("Cronómetro del derrumbe", typeof(Canvas), typeof(CanvasScaler));
                var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 340;
                var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
                var t = new GameObject("Tiempo", typeof(RectTransform)).AddComponent<TextMeshProUGUI>(); t.transform.SetParent(go.transform, false);
                var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 1); r.anchoredPosition = new Vector2(-40, -36); r.sizeDelta = new Vector2(420, 70);
                t.fontSize = 46; t.alignment = TextAlignmentOptions.TopRight; t.fontStyle = FontStyles.Bold; t.raycastTarget = false; hud = t;
            }
            if (hud) hud.transform.parent.gameObject.SetActive(on);
        }

        void OnDestroy() { if (hud) Destroy(hud.transform.parent.gameObject); if (Current == State.Escaping) Current = State.Done; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (string.IsNullOrEmpty(PendingSystemLine)) return;
            var go = new GameObject("Aviso del derrumbe"); go.AddComponent<PendingLine>();
        }

        sealed class PendingLine : MonoBehaviour
        {
            IEnumerator Start()
            {
                for (float t = 0; t < .9f; t += Time.unscaledDeltaTime) yield return null;
                // 14 nov: igual que la entrada de S06; si el aviso se abre durante el fundido (tiempo detenido),
                // al cerrarlo el diálogo devolvería la escala 0 y el jugador quedaría congelado en S10.
                for (float guard = 0; (M01Expedition.Transitioning || Time.timeScale == 0) && guard < 10; guard += Time.unscaledDeltaTime) yield return null;
                var d = FindAnyObjectByType<M01Dialogue>(); string id = PendingSystemLine; PendingSystemLine = null;
                if (d && !string.IsNullOrEmpty(id)) d.BeginText("Sistema", d.LookupText(id));
                Destroy(gameObject);
            }
        }
    }
}
