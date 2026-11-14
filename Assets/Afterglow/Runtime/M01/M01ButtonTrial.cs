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
        public enum State { Idle, Intro, Running, Failing, Done }
        public State Current { get; private set; }
        public float Remaining { get; private set; }
        public int Progress { get; private set; }
        public static string PendingSystemLine;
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
            if (Current != State.Running) return;
            if (Time.timeScale == 0) return;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (player && player.Dead) { ShowHud(false); Current = State.Idle; return; }
            Remaining -= Time.deltaTime;
            if (hud) { int s = Mathf.Max(0, Mathf.CeilToInt(Remaining)); hud.text = "Tiempo " + s / 60 + ":" + (s % 60).ToString("00"); hud.color = s <= 10 ? new Color(1f, .45f, .4f) : new Color(1f, .86f, .45f); }
            if (Remaining <= 0) StartCoroutine(Fail());
        }

        public void Press(M01TrialButton b)
        {
            if (Current != State.Running || b.Lit) return;
            if (b == buttons[Progress])
            {
                b.SetLit(true); Progress++;
                M01Toast.Message("Botón " + Progress + " de " + buttons.Length, 1.1f);
                if (Progress == buttons.Length) Finish(false);
            }
            else
            {
                foreach (var x in buttons) x.SetLit(false);
                Progress = 0; M01CameraShake.Shake(.12f, .35f);
                M01Toast.Message("Secuencia apagada", 1.4f);
            }
        }

        IEnumerator Fail()
        {
            Current = State.Failing; ShowHud(false);
            M01CameraShake.Shake(.6f, 2.2f); SetTraps(true, .3f);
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
            if (!restored) { M01CameraShake.Stop(); M01Toast.Message("La reja se abre", 2f); }
        }

        void SetTraps(bool on, float interval) { if (traps == null) return; foreach (var t in traps) if (t) { t.enabled = on; t.interval = interval; } }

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

        void OnDestroy() { if (hud) Destroy(hud.transform.parent.gameObject); }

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
                var d = FindAnyObjectByType<M01Dialogue>(); string id = PendingSystemLine; PendingSystemLine = null;
                if (d && !string.IsNullOrEmpty(id)) d.BeginText("Sistema", d.LookupText(id));
                Destroy(gameObject);
            }
        }
    }
}
