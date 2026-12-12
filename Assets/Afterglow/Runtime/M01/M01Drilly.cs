using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Drilly (GDD 7.2, N3): 3 de vida. Taladro que detecta y sigue al jugador bajo tierra (montículo de tierra que se mueve),
    /// tras un intervalo emerge con aviso (el montículo tiembla) e inflige daño si el jugador sigue encima.
    /// Queda fuera un momento, vulnerable al pico, y vuelve a enterrarse. Intervalos expuestos como parámetros de prueba.
    ///
    /// E10 (10 nov): al salir del suelo aparece en vertical (punta arriba), pasa directamente a horizontal durante 1,5 s
    /// y vuelve a vertical con la punta hacia abajo, hundiéndose como si se enterrara.
    /// </summary>
    [RequireComponent(typeof(AfterglowEnemy))]
    public sealed class M01Drilly : MonoBehaviour
    {
        public float detect = 7, chaseSpeed = 2.2f, followTime = 2.4f, warn = .6f, rise = .25f, exposed = 1.5f, sink = .45f, hitRadius = 1.25f; public int damage = 1;
        public SpriteRenderer body; public Transform mound;
        public string State { get; private set; } = "Enterrado";
        /// <summary>Orientación visible para pruebas: «Arriba», «Horizontal», «Abajo» u oculto.</summary>
        public string Pose { get; private set; } = "Oculto";
        AfterglowEnemy enemy; Transform player; CharacterController controller; float stateAt; Vector3 bodyRest, bodyScale; bool facingLeft;
        /// <summary>13 nov: altura de su propio suelo. Solo persigue y se mueve sobre ese suelo; un desnivel o un hueco lo detienen.</summary>
        float groundY; bool hasGround;
        void Awake() { enemy = GetComponent<AfterglowEnemy>(); enemy.stationary = true; controller = GetComponent<CharacterController>(); }
        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform;
            if (body) { bodyRest = body.transform.localPosition; bodyScale = body.transform.localScale; }
            hasGround = Ground(transform.position, out groundY); if (!hasGround) groundY = transform.position.y;
            Bury();
        }

        /// <summary>Altura del suelo bajo un punto (sin contar jugador, enemigos ni volúmenes).</summary>
        static bool Ground(Vector3 p, out float y)
        {
            y = 0; float best = -1e9f; bool found = false;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<AfterglowPlayer>() || h.collider.GetComponentInParent<AfterglowEnemy>()) continue;
                if (h.point.y > best) { best = h.point.y; found = true; }
            }
            y = best; return found;
        }
        bool PlayerOnMyFloor => player && Mathf.Abs(player.position.y - groundY) < .6f;
        bool CanStand(Vector3 p) => Ground(p, out float y) && Mathf.Abs(y - groundY) < .3f;
        void Bury() { State = "Enterrado"; Pose = "Oculto"; stateAt = Time.time; if (body) body.enabled = false; if (mound) mound.gameObject.SetActive(true); if (controller) controller.enabled = false; }

        /// <summary>
        /// El sprite original es horizontal con la punta a la izquierda. Ángulo 0 = horizontal; -90 = punta arriba;
        /// 90 = punta abajo. «depth» hunde la figura bajo el suelo (0 = fuera, 1 = enterrada).
        /// </summary>
        void Orient(float angle, float depth, string pose)
        {
            if (!body) return; Pose = pose;
            body.enabled = depth < .98f;
            body.flipX = !facingLeft; // el original apunta a la izquierda
            float h = body.sprite ? body.sprite.bounds.size.x * bodyScale.x : 1;
            bool vertical = Mathf.Abs(angle) > 45;
            // En vertical el pivote (pies) queda en el centro del sprite girado: se levanta medio largo para apoyarlo en el suelo.
            var lift = vertical ? Vector3.up * (h * .5f) : Vector3.zero;
            // Con flipX la punta mira a la derecha: el giro cambia de signo para seguir apuntando arriba o abajo.
            body.transform.localRotation = Quaternion.Euler(0, 0, facingLeft ? angle : -angle);
            body.transform.localPosition = bodyRest + lift - Vector3.up * depth * h;
        }

        void Update()
        {
            if (Time.timeScale == 0 || !player || enemy.Defeated) { if (enemy.Defeated && mound) mound.gameObject.SetActive(false); return; }
            var d = player.position - transform.position; d.y = 0;
            switch (State)
            {
                case "Enterrado":
                    if (d.magnitude < detect && PlayerOnMyFloor) { State = "Siguiendo"; stateAt = Time.time; }
                    break;
                case "Siguiendo":
                    if (d.magnitude > .2f && PlayerOnMyFloor)
                    {
                        // Avanza solo si el paso sigue sobre su suelo; ante un desnivel o un hueco se queda en el borde.
                        var next = transform.position + d.normalized * Mathf.Min(chaseSpeed * Time.deltaTime, d.magnitude);
                        if (CanStand(next)) transform.position = next;
                    }
                    if (Time.time - stateAt > followTime) { State = "Aviso"; stateAt = Time.time; }
                    break;
                case "Aviso":
                    if (mound) mound.localScale = new Vector3(1, 1 + Mathf.Abs(Mathf.Sin((Time.time - stateAt) * 40)) * .5f, 1);
                    if (Time.time - stateAt > warn) Emerge(d.magnitude);
                    break;
                case "Fuera":
                {
                    float t = Time.time - stateAt;
                    if (t < rise) Orient(-90, 1 - t / rise, "Arriba");                 // sale en vertical, punta arriba
                    else if (t < rise + exposed) Orient(0, 0, "Horizontal");           // directamente horizontal 1,5 s
                    else if (t < rise + exposed + sink) Orient(90, (t - rise - exposed) / sink, "Abajo"); // punta abajo, se entierra
                    else Bury();
                    break;
                }
            }
        }
        void Emerge(float distance)
        {
            Afterglow.UI.AgAudio.Sfx("drilly");
            State = "Fuera"; stateAt = Time.time;
            facingLeft = player.position.x < transform.position.x;
            if (mound) { mound.localScale = Vector3.one; mound.gameObject.SetActive(false); }
            if (body) { body.enabled = true; Orient(-90, 1, "Arriba"); }
            if (controller) controller.enabled = true;
            Physics.SyncTransforms();
            if (distance <= hitRadius && PlayerOnMyFloor) player.GetComponent<AfterglowPlayer>()?.TakeDamage(damage);
        }
    }
}
