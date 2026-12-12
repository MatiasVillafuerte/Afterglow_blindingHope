using UnityEngine;

namespace Afterglow.M01
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class M01BreakableRock : MonoBehaviour
    {
        const string Broken = "N01.S03.ROCA_ROTA";
        /// <summary>Evento persistente de esta roca. Vacío = automático por escena y posición (ver <see cref="Id"/>).</summary>
        public string eventId = Broken;
        /// <summary>Encargo que cuenta esta roca (Q07). Con perAttempt la roca reaparece en cada expedición voluntaria.</summary>
        public string questId; public bool perAttempt;
        string EventKey => perAttempt ? Id + "." + M01Session.Instance.data.expeditionAttempt : Id;
        string autoId;
        /// <summary>
        /// 25 nov (diseñador): las rocas copiadas a mano o arrastradas desde el prefab heredaban el evento de la original
        /// (N02.S05.ROCA.0): al romper una, desaparecían todas sus copias en cualquier nivel (en el .exe, con la partida
        /// avanzada). Sin eventId, la roca usa uno propio a partir de su escena y su posición (estable entre cargas).
        /// </summary>
        public string Id
        {
            get
            {
                if (!string.IsNullOrEmpty(eventId)) return eventId;
                if (autoId == null) { var p = transform.position; autoId = $"ROCA.{gameObject.scene.name}.{Mathf.RoundToInt(p.x * 10)}_{Mathf.RoundToInt(p.y * 10)}_{Mathf.RoundToInt(p.z * 10)}"; }
                return autoId;
            }
        }
        void Start()
        {
            if (M01Session.Instance.data.events.Contains(EventKey)) gameObject.SetActive(false);
        }

        public void TryStrike(Vector3 origin, Vector3 facing)
        {
            var collision = GetComponent<BoxCollider>();
            if (!Physics.Raycast(origin, facing, out var hit, 1.24f, ~0, QueryTriggerInteraction.Ignore) || hit.collider != collision)
                return;
            Break();
        }

        /// <summary>Lo invoca el volumen del pico (AfterglowHitbox) cuando alcanza el collider de la roca.</summary>
        public void Break()
        {
            if (!gameObject.activeInHierarchy) return;
            var events = M01Session.Instance.data.events;
            if (!events.Contains(EventKey)) events.Add(EventKey);
            // E27 (10 nov): las rocas del encargo cuentan aunque se rompan antes de aceptarlo.
            if (!string.IsNullOrEmpty(questId)) { var q = M01Session.Instance.data.Quest(questId); if (!q.paid) q.count++; }
            Debris();
            gameObject.SetActive(false);
        }

        void Debris()
        {
            var source = GetComponentInChildren<Renderer>();
            Burst(GetComponent<BoxCollider>().bounds, source ? source.sharedMaterial : null, 9, 1f, 1f, 1.4f, 7);
        }

        /// <summary>
        /// Fragmentos cuadrados que saltan y caen (los de romper una roca con el pico). 1 dic (diseñador): también la
        /// explosión de la PerforAudora, con más piezas, más grandes y más rápidas.
        /// </summary>
        public static void Burst(Bounds bounds, Material material, int count, float speed, float size, float life, int seed, Material[] extra = null)
        {
            var random = new System.Random(seed); var player = FindAnyObjectByType<AfterglowPlayer>();
            for (int i = 0; i < count; i++)
            {
                var chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.name = "Fragmento de roca";
                float s = (.18f + (float)random.NextDouble() * .22f) * size;
                chunk.transform.localScale = Vector3.one * s;
                chunk.transform.position = bounds.center + new Vector3((float)(random.NextDouble() - .5) * bounds.size.x * .7f, (float)(random.NextDouble() - .3) * bounds.size.y * .6f, (float)(random.NextDouble() - .5) * bounds.size.z * .5f);
                chunk.transform.rotation = Random.rotation;
                chunk.layer = 2;
                if (player) Physics.IgnoreCollision(chunk.GetComponent<Collider>(), player.GetComponent<CharacterController>());
                var mat = extra != null && extra.Length > 0 && i % 3 == 2 ? extra[i % extra.Length] : material;
                if (mat) chunk.GetComponent<Renderer>().sharedMaterial = mat;
                var body = chunk.AddComponent<Rigidbody>();
                body.linearVelocity = new Vector3((float)(random.NextDouble() - .5) * 5 * speed, (2.5f + (float)random.NextDouble() * 3) * speed, (float)(random.NextDouble() - .5) * 3 * speed);
                body.angularVelocity = Random.insideUnitSphere * 8;
                Destroy(chunk, life);
            }
        }
    }
}
