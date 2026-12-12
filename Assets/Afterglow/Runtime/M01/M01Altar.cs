using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    public sealed class M01Altar : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public int quotaIndex;
        /// <summary>Altar compartido del refugio: acredita la cuota del nivel de la expedición actual.</summary>
        public bool shared = true;
        public float interactionRadius = 2;
        InputAction interact;
        bool requested, opening;
        void OnEnable() { interact = new InputAction("Offer", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (!dialogue.IsOpen) requested = true; }; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }
        /// <summary>
        /// 1 dic (diseñador): conversación con el Tío.
        /// · Sin ofrendas: avisa de que no hay nada que dar (y, si falta aporte, Platicio recuerda a la lectora de coca).
        /// · Con ofrendas y aporte pendiente: siempre pregunta si entregar (Sí / No), cada vez que se le habla.
        /// · Entregadas y no alcanzan: ALT.13 y Platicio repite la pista de la lectora de coca.
        /// · Aporte completo sin terminar la exploración: solo el mensaje de seguir explorando (ALT.09).
        /// · Aporte completo y exploración terminada: al hablarle se pasa directo a la escena de desbloqueo.
        /// Antes la escena se lanzaba sola en cuanto se cumplían las dos condiciones y la pregunta no siempre volvía.
        /// </summary>
        void Update()
        {
            var data = M01Session.Instance.data;
            if (shared && !opening) quotaIndex = Mathf.Clamp(data.currentLevel - 1, 0, 4);
            if (!requested) return; requested = false;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (opening || !player || player.Dead || dialogue.IsOpen || Vector3.Distance(player.transform.position, transform.position) > interactionRadius) return;
            if (data.worldClosed) { Present(data.Offer(quotaIndex)); return; }
            int missing = Mathf.Max(0, M01Progress.Quotas[quotaIndex] - data.contributions[quotaIndex]);
            if (missing == 0)
            {
                if (data.opened[quotaIndex]) { dialogue.Begin(new[] { "ALT.03" }); return; }
                if (data.investigated[quotaIndex]) { StartCoroutine(Open()); return; }
                dialogue.Begin(new[] { "ALT.09" }); return;
            }
            if (data.offerings.Count == 0) { dialogue.Begin(new[] { "ALT.01" }); StartCoroutine(PlaticioHint()); return; }
            // E04: la confirmación no anticipa cuántas ofrendas tomará el Tío.
            dialogue.BeginChoice("¿Entregar tus ofrendas al Tío?", new[] { "Sí", "No" }, selection =>
            {
                if (selection != 0) return;
                // Commit only after confirmation, before presentation; held input cannot duplicate it.
                Present(data.Offer(quotaIndex));
            }, "Altar del Tío");
        }
        void Present(M01AltarResult result)
        {
            var data = M01Session.Instance.data;
            dialogue.BeginResolved(result.lineId, result.missing);
            if (result.rejected > 0) StartCoroutine(Reprimand());
            if (data.worldClosed) return;
            if (result.missing > 0) { StartCoroutine(PlaticioHint()); return; }
            // Aporte completo: con la exploración terminada, la escena de desbloqueo; si no, el aviso de seguir explorando.
            if (result.canOpen) StartCoroutine(Open());
            else if (!data.investigated[quotaIndex] && !data.opened[quotaIndex]) StartCoroutine(Talk("ALT.09"));
        }
        /// <summary>E04: Platicio sugiere preguntar a la lectora de coca cuando las ofrendas no alcanzan.</summary>
        IEnumerator PlaticioHint()
        {
            yield return null; while (dialogue.IsOpen) yield return null;
            dialogue.Begin(new[] { "ALT.14", "ALT.15" });
        }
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
        static IEnumerator Fade(CanvasGroup fade, float to, float seconds = M01Expedition.FadeHalf)
        {
            if (!fade) yield break; fade.transform.SetAsLastSibling(); float from = fade.alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { fade.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            fade.alpha = to;
        }
        /// <summary>Sprite del minero que aparece en la escena de desbloqueo; si falta, se toma el de un minero de la sala.</summary>
        public Sprite minerSprite;
        /// <summary>Verdadero mientras duran la escena de desbloqueo (E02) y la pantalla de nivel completado (E06).</summary>
        public static bool Unlocking { get; private set; }
        IEnumerator Reprimand()
        {
            var player = FindAnyObjectByType<AfterglowPlayer>();
            var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere); stone.name = "Piedra cómica sin daño";
            Destroy(stone.GetComponent<Collider>()); stone.transform.localScale = Vector3.one * .35f;
            float time = 0;
            while (time < .6f)
            {
                time += Time.unscaledDeltaTime;
                stone.transform.position = player.transform.position + Vector3.up * Mathf.Lerp(3.4f, 1.8f, Mathf.Clamp01(time / .6f));
                yield return null;
            }
            Destroy(stone);
        }
        /// <summary>
        /// E02 y E06: tras el mensaje del altar, corte a negro y aparece el minero del final del nivel (ALT.17); otro corte
        /// y Platicio celebra (ALT.19); después la pantalla de nivel completado queda congelada hasta pulsar E.
        /// </summary>
        IEnumerator Open()
        {
            opening = true; Unlocking = true;
            yield return new WaitForSeconds(.5f);
            while (dialogue.IsOpen || M01KeyItemCelebration.Playing) yield return null;
            if (!M01Session.Instance.data.TryOpen(quotaIndex)) { opening = false; Unlocking = false; yield break; }
            var player = FindAnyObjectByType<AfterglowPlayer>();
            var rules = player ? player.GetComponent<M01PlayerRules>() : null; var fade = rules ? rules.fade : null;
            if (rules) rules.scriptedControl = true;
            // 17 nov (diseñador): un solo corte a negro. El minero aparece junto al jugador y las dos conversaciones (ALT.17
            // y ALT.19 de Platicio) van seguidas en la misma toma; después el aviso de nivel desbloqueado y el minero se va
            // caminando, sin un segundo corte.
            yield return Fade(fade, 1);
            var miner = SpawnMiner(player);
            yield return Fade(fade, 0);
            yield return Talk("ALT.17", "ALT.19");
            if (rules) rules.scriptedControl = false;
            M01KeyItemCelebration.LevelComplete();
            yield return null; while (M01KeyItemCelebration.Playing) yield return null;
            if (miner) StartCoroutine(WalkAway(miner));
            Unlocking = false; opening = false;
        }
        /// <summary>El minero del aviso se aleja caminando y desaparece (sin corte a negro).</summary>
        IEnumerator WalkAway(GameObject miner)
        {
            var rig = miner.GetComponentInChildren<M01CharacterRig>(); if (rig) rig.faceTarget = null;
            for (float t = 0; t < 2.2f && miner; t += Time.deltaTime)
            {
                M01NpcWalk.Step(miner.transform, miner.transform.position + Vector3.right * 3f, 2.2f * Time.deltaTime, 1f);
                if (t > 1.6f) foreach (var r in miner.GetComponentsInChildren<Renderer>()) { if (r is SpriteRenderer sr) { var c = sr.color; c.a = Mathf.Clamp01((2.2f - t) / .6f); sr.color = c; } }
                yield return null;
            }
            if (miner) Destroy(miner);
        }
        /// <summary>11 nov: el minero del aviso es la figura por piezas del Minero veterano, de pie sobre el suelo junto al jugador.</summary>
        GameObject SpawnMiner(AfterglowPlayer player)
        {
            if (!player) return null;
            var at = player.transform.position + Vector3.right * 1.6f;
            if (Physics.Raycast(at + Vector3.up * 2, Vector3.down, out var hit, 6, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
            var prefab = Resources.Load<GameObject>("Personajes/MineroVeterano");
            if (prefab)
            {
                var go = Instantiate(prefab, at, Quaternion.identity); go.name = "Minero del final (escena de desbloqueo)";
                var rig = go.GetComponent<M01CharacterRig>(); if (rig) { rig.displayName = "Minero veterano"; rig.faceTarget = player.transform; }
                return go;
            }
            if (!minerSprite) return null;
            var flat = new GameObject("Minero del final (escena de desbloqueo)"); var sr = flat.AddComponent<SpriteRenderer>(); sr.sprite = minerSprite;
            flat.transform.position = at; return flat;
        }
    }
}
