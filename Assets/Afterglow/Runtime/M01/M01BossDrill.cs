using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// PerforAudora (GDD 9.2; N6 v2, 16 nov 2026). Apunta, anuncia la embestida y avanza. Fase 1: recta a 6 m/s, atasco 7 s.
    /// Fase 2: 7 m/s, giro hasta 15 °/s, atasco 7 s. Fase 3: 8 m/s, giro hasta 25 °/s, atasco 8 s; en las fases 2 y 3 solo
    /// corrige el rumbo los primeros 2 s de la embestida y después va recta. Durante el aviso (1,5 s) ya no vuelve a apuntar: la franja roja marca su camino.
    /// Se atasca cuando la PUNTA toca la pared circular; entonces sus resistencias bajan y solo así reciben daño.
    /// Si su parte delantera (punta y anillo) alcanza al jugador: 2 de daño, retrocede y vuelve a apuntar; el resto del
    /// cuerpo (13,9 × 4,6 m a × 12 del FBX) solo bloquea.
    /// La punta gira sobre su eje: quieta al apuntar, acelera en el aviso, 6 vueltas/s en la embestida y se frena al atascarse.
    /// El giro fijo y el centrado del modelo se guardan al empezar: temblores y sacudidas se aplican encima (antes los borraban
    /// y el taladro quedaba de lado). No recibe daño directo del pico.
    /// </summary>
    public sealed class M01BossDrill : MonoBehaviour
    {
        public Vector3 arenaCenter; public float arenaRadius = 24.6f;
        /// <summary>Distancias desde el pivote (centro del modelo) a la punta y a la cola, y medio ancho del cuerpo.</summary>
        public float frontReach = 6.95f, backReach = 6.95f, halfWidth = 2.55f;
        public Transform model; public Transform tip; public Transform warning; public int phase = 1;
        /// <summary>Eje de giro de la punta en su espacio local (el eje largo del FBX es X).</summary>
        public Vector3 tipAxis = Vector3.right;
        public string State { get; private set; } = "Quieto";
        public float StateTime => Time.time - stateAt;
        public float TipSpeed { get; private set; }
        public System.Action OnStuck, OnFreed;
        static readonly float[] Speeds = { 6, 7, 8 }, Turn = { 0, 15, 25 };
        /// <summary>Atasco 7, 7 y 8 s (el diseñador, 16 nov: se mantienen los del GDD).</summary>
        public float[] stuckTimes = { 7, 7, 8 };
        /// <summary>16 nov: al liberarse vuelve rodando al centro de la arena y desde ahí apunta (cada embestida empieza en el centro).</summary>
        public float returnSpeed = 5f;
        /// <summary>Aviso de la arena: se llama cuando el taladro se libera de un atasco (para los Drillys de las fases 2 y 3).</summary>
        public System.Action OnReleased;
        public float aimTime = .8f, telegraph = 1.5f, warnSpin = 2.5f, chargeSpin = 6f;
        /// <summary>N6 v2: en la arena grande la embestida dura 4,5–6 s; solo corrige el rumbo los primeros «steerTime» s y luego va recta.
        /// Solo hace daño la parte delantera (punta y anillo, «hurtLength» m desde la punta); los lados del cuerpo solo bloquean.</summary>
        public float steerTime = 2f, hurtLength = 5.5f;
        Transform player; float stateAt, chargeStart; Vector3 heading = Vector3.forward; bool active;
        Vector3 modelPos; Quaternion modelRot, tipRot; float tipAngle;
        public bool Exposed => State == "Atascado";
        public Vector3 Heading => heading;
        public Vector3 TipPosition => transform.position + heading * frontReach;

        public void Begin(int newPhase) { phase = Mathf.Clamp(newPhase, 1, 3); active = true; Set("Apuntando"); }
        public void Halt() { active = false; Set("Quieto"); if (warning) warning.gameObject.SetActive(false); }
        void Awake() { if (model) { modelPos = model.localPosition; modelRot = model.localRotation; } if (tip) tipRot = tip.localRotation; heading = transform.forward; }
        void Start() { player = FindAnyObjectByType<AfterglowPlayer>()?.transform; if (warning) warning.gameObject.SetActive(false); }
        void Set(string s) { State = s; stateAt = Time.time; }

        Vector3 ToPlayer() { var d = player.position - transform.position; d.y = 0; return d.sqrMagnitude > .01f ? d.normalized : heading; }
        /// <summary>Temblor y balanceo encima de la postura guardada del modelo.</summary>
        void Pose(Vector3 shake, float roll) { if (!model) return; model.localPosition = modelPos + shake; model.localRotation = Quaternion.Euler(0, 0, roll) * modelRot; }

        void Update()
        {
            if (Time.timeScale == 0) return;
            SpinTip();
            if (!active || !player) return;
            int i = phase - 1;
            switch (State)
            {
                case "Apuntando":
                    heading = Vector3.RotateTowards(heading, ToPlayer(), 4f * Time.deltaTime, 0);
                    Face(); Pose(Vector3.zero, 0);
                    if (StateTime > aimTime) { Set("Aviso"); ShowWarning(true); }
                    break;
                case "Aviso":
                    // N6 v2: dirección fija durante el aviso (antes reapuntaba desde la fase 2 y causaba derrotas injustas).
                    Face(); Pose(new Vector3(Mathf.Sin(Time.time * 60) * .08f, 0, 0), 0);
                    if (StateTime > telegraph) { Set("Embistiendo"); chargeStart = Time.time; ShowWarning(false); Pose(Vector3.zero, 0); }
                    break;
                case "Embistiendo":
                    // Corrección limitada en fases 2 y 3, salvo en los últimos 0,5 s (dirección fija para poder esquivar).
                    float elapsed = Time.time - chargeStart;
                    if (Turn[i] > 0 && elapsed < steerTime) heading = Vector3.RotateTowards(heading, ToPlayer(), Turn[i] * Mathf.Deg2Rad * Time.deltaTime, 0);
                    Face();
                    var next = transform.position + heading * Speeds[i] * Time.deltaTime;
                    var tipFlat = next + heading * frontReach - arenaCenter; tipFlat.y = 0;
                    if (tipFlat.magnitude > arenaRadius) { Set("Atascado"); OnStuck?.Invoke(); M01Toast.Message("¡El taladro se atascó!", 2f); break; }
                    transform.position = next;
                    if (Hurts(player.position, .45f)) { var p = player.GetComponent<AfterglowPlayer>(); if (p.TakeDamage(2)) Set("Retrocediendo"); }
                    break;
                case "Retrocediendo":
                    if (StateTime < .5f) transform.position -= heading * 2.5f * Time.deltaTime;
                    Pose(Vector3.zero, Mathf.Sin(Time.time * 40) * 4);
                    if (StateTime > 1f) { Pose(Vector3.zero, 0); Set("Apuntando"); }
                    break;
                case "Atascado":
                    Pose(new Vector3(Mathf.Sin(Time.time * 35) * .06f, 0, 0), 0);
                    if (StateTime > stuckTimes[i]) { Pose(Vector3.zero, 0); OnFreed?.Invoke(); transform.position -= heading * 1.5f; OnReleased?.Invoke(); Set("Volviendo"); }
                    break;
                case "Volviendo":
                    // Gira hacia el centro y rueda hasta él; después vuelve a apuntar al jugador.
                    var toCenter = arenaCenter - transform.position; toCenter.y = 0;
                    if (toCenter.magnitude < .8f || StateTime > 12) { Set("Apuntando"); break; }
                    heading = Vector3.RotateTowards(heading, toCenter.normalized, 2.5f * Time.deltaTime, 0); Face();
                    if (Vector3.Angle(heading, toCenter) < 35) transform.position += heading * Mathf.Min(returnSpeed * Time.deltaTime, toCenter.magnitude);
                    // Al volver no hace daño: solo bloquea con su cuerpo.
                    break;
            }
        }

        /// <summary>¿Un punto toca el cuerpo (rectángulo de largo frontReach + backReach y ancho 2·halfWidth) más un margen?</summary>
        public bool Touches(Vector3 point, float margin)
        {
            var d = point - transform.position; d.y = 0; var side = new Vector3(-heading.z, 0, heading.x);
            float along = Vector3.Dot(d, heading), lateral = Mathf.Abs(Vector3.Dot(d, side));
            return along > -backReach - margin && along < frontReach + margin && lateral < halfWidth + margin;
        }

        /// <summary>¿El punto está en la parte delantera que hace daño (punta y anillo) más un margen?</summary>
        public bool Hurts(Vector3 point, float margin)
        {
            var d = point - transform.position; d.y = 0; var side = new Vector3(-heading.z, 0, heading.x);
            float along = Vector3.Dot(d, heading), lateral = Mathf.Abs(Vector3.Dot(d, side));
            return along > frontReach - hurtLength && along < frontReach + margin && lateral < halfWidth + margin;
        }

        void SpinTip()
        {
            float target = State == "Aviso" ? warnSpin * Mathf.Clamp01(StateTime / telegraph) : State == "Embistiendo" ? chargeSpin : State == "Volviendo" ? 1f : 0;
            float rate = target > TipSpeed ? 3f : 2.5f; // vueltas/s por segundo
            TipSpeed = Mathf.MoveTowards(TipSpeed, target, rate * Time.deltaTime);
            if (!tip) return;
            tipAngle = (tipAngle + TipSpeed * 360f * Time.deltaTime) % 360f;
            tip.localRotation = tipRot * Quaternion.AngleAxis(tipAngle, tipAxis);
        }

        void ShowWarning(bool on)
        {
            if (!warning) return;
            warning.gameObject.SetActive(on);
            if (!on) return;
            // Franja del ancho del taladro desde la punta hasta la pared, en la dirección fija del aviso.
            var start = transform.position + heading * frontReach - arenaCenter; start.y = 0;
            float b = Vector3.Dot(start, heading), c = start.sqrMagnitude - arenaRadius * arenaRadius;
            float len = Mathf.Max(1f, -b + Mathf.Sqrt(Mathf.Max(0, b * b - c)));
            warning.localPosition = new Vector3(0, .03f, frontReach + len / 2); warning.localScale = new Vector3(halfWidth * 2, .02f, len);
        }

        void Face() { transform.rotation = Quaternion.LookRotation(heading, Vector3.up); }
    }
}
