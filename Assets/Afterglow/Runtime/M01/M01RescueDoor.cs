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
        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>(); if (drillTip) drillTip.gameObject.SetActive(false);
            // 1 dic (diseñador): en el corredor Platicio no habla; sin su E, al pulsar junto a la puerta salen directamente los mineros.
            foreach (var f in FindObjectsByType<M01Follower>(FindObjectsSortMode.None))
            {
                foreach (var dp in f.GetComponents<M01DialoguePoint>()) dp.enabled = false;
                foreach (var sp in f.GetComponents<M01StoryPoint>()) if (!sp.automatic) sp.enabled = false;
            }
        }
        /// <summary>1 dic (diseñador): gritos cortos de auxilio que salen de la pared, poco a poco, sin detener al jugador.</summary>
        public string[] shouts = { "¡Auxilio!", "¡Ayuda!", "¡Estamos aquí!", "¡Aquí!", "¡Auxilio!" };
        float nextShout; int shoutIndex;
        void Shout(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int k = shoutIndex++; string id = voiceLines.Length > 0 ? voiceLines[k % voiceLines.Length] : null;
                string text = dialogue && id != null && dialogue.HasLine(id) ? dialogue.LookupText(id) : shouts[k % shouts.Length];
                // La voz sale de la pared del fondo un poco por delante de la protagonista (siempre en cuadro), nunca más allá de la puerta.
                float x = Mathf.Min(transform.position.x, player.transform.position.x + Random.Range(1.2f, 4.2f));
                var wall = new Vector3(x, transform.position.y + 2.2f, transform.position.z + 1.2f);
                Vector2[] spots = { new Vector2(-170, 90), new Vector2(40, 160), new Vector2(230, 85), new Vector2(-40, 60), new Vector2(150, 190) };
                var off = spots[k % spots.Length] + new Vector2(Random.Range(-20f, 20f), Random.Range(-10f, 10f));
                StartCoroutine(ShoutLater(i * .55f, wall, text, off));
            }
        }
        System.Collections.IEnumerator ShoutLater(float delay, Vector3 at, string text, Vector2 off) { for (float t = 0; t < delay; t += Time.deltaTime) yield return null; if (!running) M01ShoutBubble.Show(at, text, off, 2.1f); }
        string SpeakerFor(int index, string fallback)
        {
            string[] wanted = { "Minero principiante", "Minero veterano", "Minero cansado" };
            foreach (var m in miners) if (m) { var rig = m.GetComponentInChildren<M01CharacterRig>(true); if (rig && rig.displayName == wanted[index]) return wanted[index]; }
            return wanted.Length > index ? wanted[index] : fallback;
        }
        IEnumerator Say(string speaker, string lineId)
        {
            bool done = false; string text = dialogue.LookupText(lineId);
            for (int t = 0; t < 600 && !done; t++) { while (dialogue.IsOpen) yield return null; dialogue.BeginText(speaker, text, () => done = true); if (dialogue.IsOpen || done) break; yield return null; }
            while (!done) yield return null;
        }

        void Update()
        {
            if (!player || running) return;
            if (voice < voiceX.Length && player.transform.position.x >= voiceX[voice]) { Shout(voice + 1); voice++; nextShout = Time.time + 3.2f; }
            else if (voice >= voiceX.Length && Time.time >= nextShout) { Shout(1); nextShout = Time.time + 3.2f; }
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
            // 1 dic (diseñador): cada minero dice su frase: principiante, veterano y, al final, el cansado.
            M01ShoutBubble.Clear();
            yield return Say(SpeakerFor(0, "Minero"), "N6A.06"); yield return Say(SpeakerFor(1, "Minero"), "N6A.07"); yield return Talk("N6A.08");
            // Irrupción: temblor, polvo y la punta del taladro atraviesa la pared girando.
            var cam = FindAnyObjectByType<AfterglowCamera>();
            // 1 dic (diseñador): la PerforAudora nueva y más grande; al taladrar la cámara tiembla como al perder el minijuego de
            // los botones, y sigue temblando hasta que acaba la escena.
            var drillEnd = breach + Vector3.back * .3f + Vector3.up * 1.4f; var drillStart = drillTip ? drillEnd - drillTip.forward * 4.8f : drillEnd;
            if (drillTip) { drillTip.gameObject.SetActive(true); drillTip.position = drillStart; }
            M01CameraShake.Shake(.6f, 60f); Afterglow.UI.AgAudio.Sfx("jefe_golpe");
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                if (drillTip) drillTip.position = Vector3.Lerp(drillStart, drillEnd, Mathf.SmoothStep(0, 1, t / 1.6f));
                yield return null;
            }
            yield return Say(SpeakerFor(2, "Minero"), "N6A.10");
            // E30: los mineros corren hacia la salida y desaparecen al salir de cuadro.
            var camera = Camera.main;
            // 1 dic (diseñador): Platicio grita «¡Atrás! ¡Salgan de la cámara!» a la vez que corren (sin detener la escena).
            var platicio = FindAnyObjectByType<M01Follower>();
            M01ShoutBubble.Show((platicio ? platicio.transform.position : player.transform.position) + Vector3.up * 2.2f, dialogue.LookupText("N6A.11"), new Vector2(60, 110), 3.2f, 32, null);
            foreach (var m in miners) if (m) foreach (var rig in m.GetComponentsInChildren<M01CharacterRig>(true)) { rig.fixedFacing = false; rig.faceTarget = null; }
            for (float t = 0; t < 5f; t += Time.deltaTime)
            {
                bool any = false;
                foreach (var m in miners)
                {
                    if (!m || !m.gameObject.activeSelf) continue;
                    m.position += Vector3.left * 6.5f * Time.deltaTime; any = true;
                    var vp = camera ? camera.WorldToViewportPoint(m.position + Vector3.up) : new Vector3(.5f, .5f, 1);
                    if (vp.x < -.05f || m.position.x < exitX) m.gameObject.SetActive(false);
                }
                if (!any) break;
                yield return null;
            }
            for (float t = 0; t < .8f; t += Time.deltaTime) yield return null;
            if (!Data.events.Contains("N6A.RESCATE")) Data.events.Add("N6A.RESCATE");
            if (rules) rules.scriptedControl = false;
            M01Expedition.Travel(arenaScene, arenaArrival, fade: true);
            for (float t = 0; t < 2f && this; t += Time.unscaledDeltaTime) yield return null;
            M01CameraShake.Stop();
        }
        void OnDestroy() { M01CameraShake.Stop(); M01ShoutBubble.Clear(); }
    }
}
