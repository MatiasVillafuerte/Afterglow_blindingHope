using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// Escolta (Q05): con el encargo activo, hablar con el minero perdido hace que siga al jugador por las puertas.
    /// Se entrega al llegar caminando a la escena de destino. T queda bloqueado durante la escolta (M01InventoryPhone).
    /// Morir o abandonar la expedición la cancela: el minero vuelve a su sitio y hay que retomarla desde él.
    /// </summary>
    public sealed class M01EscortNPC : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public string questId = "Q05", deliverScene = "N03S01", deliverEvent = "Q05.ENTREGADO", homeScene;
        public string[] lineIds;
        public GameObject label;
        public static M01EscortNPC Follower { get; private set; }
        InputAction interact; bool requested; AfterglowPlayer player; float pace, stuckFor;
        /// <summary>Distancia a la que se queda del jugador y velocidades (17 nov: antes iba pegado a 1,3 m y empujaba).</summary>
        public float keep = 1.7f, walkSpeed = 2.6f, runSpeed = 5.2f;

        /// <summary>
        /// 17 nov (correcciones del diseñador): sigue caminando por el suelo con aceleración suave, sin atravesar paredes ni
        /// plataformas (<see cref="M01NpcWalk"/>) y sin empujar al jugador (se detiene a <see cref="keep"/> m). Si se queda
        /// atascado (por ejemplo, el jugador subió de un salto a una plataforma) o muy lejos, aparece detrás del jugador.
        /// </summary>
        void Follow()
        {
            var p = player.transform.position; var to = p - transform.position; to.y = 0; float dist = to.magnitude;
            bool far = dist > 9f || Mathf.Abs(p.y - transform.position.y) > 3.5f;
            if (far || (stuckFor > 1.6f && dist > 3.5f)) { Reappear(p); return; }
            float want = Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(keep + .5f, 5f, dist));
            if (dist <= keep) want = 0;
            pace = Mathf.MoveTowards(pace, want, (want > pace ? 6f : 12f) * Time.deltaTime);
            if (pace < .01f) { stuckFor = 0; return; }
            var goal = p - to.normalized * keep;
            var moved = M01NpcWalk.Step(transform, goal, pace * Time.deltaTime, 3f);
            stuckFor = moved.sqrMagnitude < 1e-8f ? stuckFor + Time.deltaTime : 0;
        }

        void Reappear(Vector3 p)
        {
            stuckFor = 0; pace = 0;
            foreach (var off in new[] { -player.Facing * 1.6f, Vector3.left * 1.6f, Vector3.right * 1.6f, Vector3.back * 1.4f, Vector3.forward * 1.4f })
            {
                var at = p + off; at.y = M01NpcWalk.GroundY(transform, at + Vector3.up * .5f);
                if (Mathf.Abs(at.y - p.y) > 1.2f) continue;
                if (Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * 1.4f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                transform.position = at; return;
            }
        }
        M01Progress Data => M01Session.Instance.data;

        void OnEnable() { interact = new InputAction("Escort", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); SceneManager.sceneLoaded += Arrived; }
        void OnDisable() { interact?.Dispose(); SceneManager.sceneLoaded -= Arrived; }

        void Start()
        {
            if (string.IsNullOrEmpty(homeScene)) homeScene = gameObject.scene.name;
            if (Follower != this && (Data.events.Contains(deliverEvent) || (Data.escortActive && Follower))) { gameObject.SetActive(false); return; }
            player = FindAnyObjectByType<AfterglowPlayer>();
        }

        void Arrived(Scene scene, LoadSceneMode mode)
        {
            if (Follower != this) return;
            player = FindAnyObjectByType<AfterglowPlayer>(); dialogue = FindAnyObjectByType<M01Dialogue>();
            if (!Data.escortActive) { Destroy(gameObject); Follower = null; return; }
            if (scene.name == deliverScene)
            {
                Data.escortActive = false; if (!Data.events.Contains(deliverEvent)) Data.events.Add(deliverEvent);
                M01Toast.Message("El minero perdido llegó a la entrada", 2.6f);
                Destroy(gameObject); Follower = null;
            }
        }

        void Update()
        {
            if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
            if (Follower == this)
            {
                if (!Data.escortActive || (player && player.Dead)) { Data.escortActive = false; Follower = null; Destroy(gameObject); return; }
                if (player && !M01Expedition.Transitioning && Time.timeScale > 0) Follow();
                return;
            }
            if (!requested) return; requested = false;
            if (!player || player.Dead || dialogue.IsOpen || Vector3.Distance(player.transform.position, transform.position) > 2.2f) return;
            var quest = Data.Quest(questId);
            if (quest.paid) return;
            // SEC.09: el propio minero pide que lo guíes; aceptar activa Q05 y la escolta.
            dialogue.Begin(lineIds, () => dialogue.BeginChoice("¿Guiarlo hasta la entrada de las galerías?", new[] { "Aceptar", "Ahora no" }, choice =>
            {
                if (choice != 0) return;
                quest.active = true; quest.attempt = Data.expeditionAttempt;
                Data.escortActive = true; Follower = this; if (label) label.SetActive(false); transform.SetParent(null); DontDestroyOnLoad(gameObject);
                M01Toast.Message("El minero perdido te sigue", 2.2f);
            }, "Encargo " + questId));
        }
    }
}
