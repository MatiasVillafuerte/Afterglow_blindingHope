using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// Corredor de N6 (N6A; N6 v2, 16 nov 2026): voces de los atrapados como subtítulos al avanzar (no detienen al jugador).
    /// E en la puerta: salen los tres mineros (N6A.06–08), tiembla la cámara y la punta del taladro atraviesa la pared del fondo
    /// (N6A.10), los mineros corren hacia la salida y desaparecen al salir de cuadro (E30), Platicio grita (N6A.11) y se pasa a
    /// la arena. Tras perder contra el jefe, mantener F 1 s junto a la puerta omite rescate y presentación (N6C.03–04).
    /// </summary>
    public sealed class M01RescueDoor : MonoBehaviour
    {
        public M01Dialogue dialogue; public string arenaScene = "N06S02"; public Vector3 arenaArrival = new Vector3(0, .05f, -16.5f);
        public float[] voiceX = { -6, -2, 3 }; public string[] voiceLines = { "N6A.02", "N6A.03", "N6A.04" };
        public Transform[] miners; public Vector3[] minersOut; public Transform drillTip; public Vector3 breach; public float exitX = -14f;
        InputAction interact, skip; bool requested, running; int voice; float skipHeld; AfterglowPlayer player; GameObject skipHint;
        M01Progress Data => M01Session.Instance.data;
        public bool Running => running;

        void OnEnable() { interact = new InputAction("Rescue", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); skip = new InputAction("Skip", InputActionType.Button, "<Keyboard>/f"); skip.Enable(); }
        void OnDisable() { interact?.Dispose(); skip?.Dispose(); }
        void Start() { player = FindAnyObjectByType<AfterglowPlayer>(); if (drillTip) drillTip.gameObject.SetActive(false); }

        void Update()
        {
            if (!player || running) return;
            if (voice < voiceX.Length && player.transform.position.x >= voiceX[voice]) { M01Toast.Message(dialogue.LookupText(voiceLines[voice]), 2.8f); voice++; }
            bool near = Vector3.Distance(player.transform.position, transform.position) < 2.2f;
            if (near && Data.events.Contains("N6.DERROTA") && skip.IsPressed()) { skipHeld += Time.deltaTime; if (skipHeld > 1f) { running = true; M01BossArena.SkipIntro = true; M01Expedition.Travel(arenaScene, arenaArrival, fade: true); } }
            else skipHeld = 0;
            if (requested) { requested = false; if (near && !dialogue.IsOpen) StartCoroutine(Rescue()); }
        }

        IEnumerator Talk(params string[] lines) { bool done = false; for (int t = 0; t < 600 && !done; t++) { while (dialogue.IsOpen) yield return null; dialogue.Begin(lines, () => done = true); if (dialogue.IsOpen || done) break; yield return null; } while (!done) yield return null; }

        IEnumerator Rescue()
        {
            running = true;
            var rules = player.GetComponent<M01PlayerRules>(); if (rules) rules.scriptedControl = true;
            // 17 nov (diseñador): los mineros volvían a la puerta porque su paseo los devolvía a su sitio. Durante el rescate
            // y la huida no pasean: corren por el pasillo hacia la puerta de inicio (izquierda) y desaparecen al salir de cuadro.
            foreach (var m in miners) if (m) foreach (var rig in m.GetComponentsInChildren<M01CharacterRig>(true)) rig.pace = false;
            // Salen los mineros de detrás de la puerta.
            for (float t = 0; t < 1f; t += Time.deltaTime)
            {
                for (int i = 0; i < miners.Length; i++) if (miners[i]) miners[i].position = Vector3.Lerp(miners[i].position, minersOut[i], 6 * Time.deltaTime);
                yield return null;
            }
            yield return Talk("N6A.06", "N6A.07", "N6A.08");
            // Irrupción: temblor, polvo y la punta del taladro atraviesa la pared girando.
            var cam = FindAnyObjectByType<AfterglowCamera>();
            if (drillTip) { drillTip.gameObject.SetActive(true); drillTip.position = breach + Vector3.forward * 2.2f + Vector3.up * 1.4f; }
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                if (cam) cam.transform.position += Random.insideUnitSphere * .07f;
                if (drillTip) { drillTip.position = Vector3.Lerp(breach + Vector3.forward * 2.2f, breach + Vector3.back * .3f, Mathf.SmoothStep(0, 1, t / 1.6f)) + Vector3.up * 1.4f; drillTip.Rotate(0, 0, 720 * Time.deltaTime, Space.Self); }
                yield return null;
            }
            yield return Talk("N6A.10");
            // E30: los mineros corren hacia la salida y desaparecen al salir de cuadro.
            var camera = Camera.main;
            for (float t = 0; t < 5f; t += Time.deltaTime)
            {
                bool any = false;
                foreach (var m in miners)
                {
                    if (!m || !m.gameObject.activeSelf) continue;
                    m.position += Vector3.left * 6.5f * Time.deltaTime; any = true;
                    foreach (var sr in m.GetComponentsInChildren<SpriteRenderer>()) sr.flipX = true;
                    var vp = camera ? camera.WorldToViewportPoint(m.position + Vector3.up) : new Vector3(.5f, .5f, 1);
                    if (vp.x < -.05f || m.position.x < exitX) m.gameObject.SetActive(false);
                }
                if (drillTip) drillTip.Rotate(0, 0, 720 * Time.deltaTime, Space.Self);
                if (!any) break;
                yield return null;
            }
            yield return Talk("N6A.11");
            if (!Data.events.Contains("N6A.RESCATE")) Data.events.Add("N6A.RESCATE");
            if (rules) rules.scriptedControl = false;
            M01Expedition.Travel(arenaScene, arenaArrival, fade: true);
        }
    }
}
