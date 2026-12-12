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
        /// <summary>23 nov (diseñador, modelo nuevo): brocas de los brazos, que giran igual que la punta, cada una sobre su eje local.</summary>
        public Transform[] armTips; public Vector3[] armAxes;
        /// <summary>Zona de las brocas de los brazos (metros desde el pivote): a lo largo entre armBack y armFront, de lado entre armInner y armOuter.
        /// También hacen daño (diseñador: «las tres dañan»). armOuter = 0 si el modelo no tiene brazos.</summary>
        public float armBack, armFront, armInner, armOuter;
        /// <summary>Medio ancho total, con brazos: para la franja de aviso y para dejar sitio a los lados.</summary>
        public float SideWidth => Mathf.Max(halfWidth, armOuter);
        /// <summary>Vuelta al centro de un salto (diseñador, 23 nov): agachada, salto y caída con sacudida.</summary>
        public float jumpCrouch = .35f, jumpTime = 1.1f, jumpHeight = 4.5f, jumpLand = .45f;
        public string State { get; private set; } = "Quieto";
        public float StateTime => Time.time - stateAt;
        public float TipSpeed { get; private set; }
        /// <summary>23 nov (diseñador): cada broca gira por su cuenta; las de los brazos, a esta proporción de la punta.</summary>
        public float[] armSpeedScale = { 1.35f, 1.2f };
        public System.Action OnStuck, OnFreed;
        static readonly float[] Speeds = { 6, 7, 8 }, Turn = { 0, 15, 25 };
        /// <summary>Atasco por fase. 30 nov (diseñador): en las fases 2 y 3 se desatasca antes (antes 7, 7 y 8 s).</summary>
        public float[] stuckTimes = { 7, 5, 6 };
        /// <summary>30 nov (diseñador): choques contra la pared hasta atascarse. Fase 1: el primero. Fase 2: el primero no lo
        /// atasca, vuelve al centro de un salto y embiste otra vez; se atasca en el segundo. Fase 3: tres embestidas seguidas;
        /// tras el primer y el segundo choque se queda junto a la pared, sigue al jugador «analyzeTime» s y vuelve a embestir
        /// desde ahí; se atasca en el tercero.</summary>
        public int[] chargesToStick = { 1, 2, 3 };
        public float analyzeTime = 1f;
        int wallHits;
        /// <summary>Choques contra la pared desde el último atasco (pruebas).</summary>
        public int WallHits => wallHits;
        /// <summary>Al liberarse vuelve al centro de la arena (23 nov: de un salto) y desde ahí apunta (cada embestida empieza en el centro).</summary>
        public float returnSpeed = 5f;
        /// <summary>Aviso de la arena: se llama cuando el taladro se libera de un atasco (para los Drillys de las fases 2 y 3).</summary>
        public System.Action OnReleased;
        public float aimTime = .8f, telegraph = 1.5f, warnSpin = 2.5f, chargeSpin = 6f;
        /// <summary>N6 v2: en la arena grande la embestida dura 4,5–6 s; solo corrige el rumbo los primeros «steerTime» s y luego va recta.
        /// Solo hace daño la parte delantera (punta y anillo, «hurtLength» m desde la punta); los lados del cuerpo solo bloquean.</summary>
        public float steerTime = 2f, hurtLength = 5.5f;
        Transform player; float stateAt, chargeStart; Vector3 heading = Vector3.forward; bool active;
        Vector3 modelPos, modelScale = Vector3.one; Quaternion modelRot, tipRot; float tipAngle; Quaternion[] armRot; float[] armAngle; Vector3 jumpFrom, jumpTo; float groundY;
        public bool Exposed => State == "Atascado";
        /// <summary>Giro de las brocas (vueltas/s) en la presentación, con el taladro aún quieto.</summary>
        [System.NonSerialized] public float intro;
        public Vector3 Heading => heading;
        public Vector3 TipPosition => transform.position + heading * frontReach;

        public void Begin(int newPhase) { phase = Mathf.Clamp(newPhase, 1, 3); active = true; wallHits = 0; Set("Apuntando"); }
        public void Halt() { active = false; Set("Quieto"); if (warning) warning.gameObject.SetActive(false); }
        void Awake() { Capture(); }
        bool captured;
        void Capture()
        {
            if (captured) return; captured = true;
            if (model) { modelPos = model.localPosition; modelRot = model.localRotation; modelScale = model.localScale; }
            if (tip) tipRot = tip.localRotation; heading = transform.forward; groundY = transform.position.y;
            armRot = new Quaternion[armTips != null ? armTips.Length : 0]; armAngle = new float[armRot.Length];
            for (int k = 0; k < armRot.Length; k++) if (armTips[k]) armRot[k] = armTips[k].localRotation;
        }
        /// <summary>Presentación (<see cref="M01BossIntro"/>): brocas giradas «spinDeg», morro alzado «pitch» grados sobre la cola
        /// apoyada en el suelo y temblor. Con todo a cero deja la postura de reposo.</summary>
        public void IntroPose(float spinDeg, float pitch, Vector3 shake)
        {
            Capture();
            tipAngle = spinDeg % 360f;
            for (int k = 0; k < armAngle.Length; k++) armAngle[k] = spinDeg * ArmScale(k) % 360f;
            ApplySpin();
            if (!model) return;
            var hinge = new Vector3(0, .05f, -backReach); var turn = Quaternion.Euler(-pitch, 0, 0);
            model.localPosition = hinge + turn * (modelPos - hinge) + shake; model.localRotation = turn * modelRot; model.localScale = modelScale;
        }
        /// <summary>Verdadero mientras está en el aire durante la vuelta al centro.</summary>
        public bool Airborne => State == "Volviendo" && StateTime > jumpCrouch && StateTime < jumpCrouch + jumpTime;
        void Start() { player = FindAnyObjectByType<AfterglowPlayer>()?.transform; if (warning) warning.gameObject.SetActive(false); }
        void Set(string s) { State = s; stateAt = Time.time; landed = false; }
        bool landed;

        Vector3 ToPlayer() { var d = player.position - transform.position; d.y = 0; return d.sqrMagnitude > .01f ? d.normalized : heading; }
        /// <summary>Temblor y balanceo encima de la postura guardada del modelo.</summary>
        void Pose(Vector3 shake, float roll, float pitch = 0, float squash = 1)
        {
            if (!model) return; model.localPosition = modelPos + shake; model.localRotation = Quaternion.Euler(-pitch, 0, roll) * modelRot;
            // 23 nov (diseñador): la escala no cambia nunca (las brocas no deben deformarse); «squash» ya no se usa.
            model.localScale = modelScale;
        }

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
                    if (StateTime > aimTime) { Set("Aviso"); ShowWarning(true); Afterglow.UI.AgAudio.Sfx("jefe_aviso"); }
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
                    if (tipFlat.magnitude > arenaRadius) { HitWall(i); break; }
                    transform.position = next;
                    if (Hurts(player.position, .45f)) { var p = player.GetComponent<AfterglowPlayer>(); if (p.TakeDamage(2)) Set("Retrocediendo"); }
                    break;
                case "Analizando":
                    // Fase 3: junto a la pared, sigue al jugador y la franja roja muestra hacia dónde irá; después embiste.
                    heading = Vector3.RotateTowards(heading, ToPlayer(), 4f * Time.deltaTime, 0);
                    Face(); Pose(new Vector3(Mathf.Sin(Time.time * 45) * .05f, 0, 0), 0); ShowWarning(true);
                    if (StateTime > analyzeTime) { Set("Embistiendo"); chargeStart = Time.time; ShowWarning(false); Pose(Vector3.zero, 0); }
                    break;
                case "Retrocediendo":
                    if (StateTime < .5f) transform.position -= heading * 2.5f * Time.deltaTime;
                    Pose(Vector3.zero, Mathf.Sin(Time.time * 40) * 4);
                    if (StateTime > 1f) { Pose(Vector3.zero, 0); Set("Apuntando"); }
                    break;
                case "Atascado":
                    Pose(new Vector3(Mathf.Sin(Time.time * 35) * .06f, 0, 0), 0);
                    if (StateTime > stuckTimes[i]) { Pose(Vector3.zero, 0); OnFreed?.Invoke(); transform.position -= heading * 1.5f; OnReleased?.Invoke(); jumpFrom = transform.position; jumpTo = new Vector3(arenaCenter.x, groundY, arenaCenter.z); Set("Volviendo"); }
                    break;
                case "Volviendo":
                    // 23 nov (diseñador): vuelve al centro de un salto, no rodando. Se agacha, salta en arco girando hacia el
                    // jugador y cae con una sacudida. No hace daño; si el jugador queda debajo, lo aparta al caer.
                    float tj = StateTime;
                    if (tj < jumpCrouch) { float k = tj / jumpCrouch; Pose(new Vector3(Mathf.Sin(Time.time * 50) * .05f, 0, 0), 0, -4 * k, 1 - .18f * k); break; }
                    tj -= jumpCrouch;
                    if (tj < jumpTime)
                    {
                        float k = tj / jumpTime, e = Mathf.SmoothStep(0, 1, k);
                        var at = Vector3.Lerp(jumpFrom, jumpTo, e); at.y += 4 * jumpHeight * k * (1 - k);
                        transform.position = at;
                        heading = Vector3.RotateTowards(heading, ToPlayer(), 3.5f * Time.deltaTime, 0); Face();
                        Pose(Vector3.zero, 0, 14 * Mathf.Cos(k * Mathf.PI), 1 + .12f * Mathf.Sin(k * Mathf.PI));
                        break;
                    }
                    tj -= jumpTime;
                    if (!landed) { landed = true; Afterglow.UI.AgAudio.Sfx("jefe_golpe"); transform.position = jumpTo; Landed?.Invoke(); PushPlayerOut(); }
                    { float k = Mathf.Clamp01(tj / jumpLand); Pose(new Vector3(0, -.15f * (1 - k), 0), 0, 0, 1 - .2f * (1 - k)); }
                    if (tj > jumpLand) { Pose(Vector3.zero, 0); Set("Apuntando"); }
                    break;
            }
        }

        /// <summary>La punta llega a la pared: se atasca solo en el choque que toca según la fase (30 nov).</summary>
        void HitWall(int i)
        {
            wallHits++;
            M01CameraShake.Shake(.25f, .2f); Afterglow.UI.AgAudio.Sfx("jefe_golpe");
            if (wallHits >= chargesToStick[i]) { wallHits = 0; Set("Atascado"); OnStuck?.Invoke(); M01Toast.Message("¡El taladro se atascó!", 2f); return; }
            transform.position -= heading * 1.2f;
            if (phase >= 3) { Set("Analizando"); return; }
            jumpFrom = transform.position; jumpTo = new Vector3(arenaCenter.x, groundY, arenaCenter.z); Set("Volviendo");
        }

        /// <summary>¿Un punto toca el cuerpo (rectángulo de largo frontReach + backReach y ancho 2·halfWidth) más un margen?</summary>
        public bool Touches(Vector3 point, float margin)
        {
            var d = point - transform.position; d.y = 0; var side = new Vector3(-heading.z, 0, heading.x);
            float along = Vector3.Dot(d, heading), lateral = Mathf.Abs(Vector3.Dot(d, side));
            return (along > -backReach - margin && along < frontReach + margin && lateral < halfWidth + margin) || InArms(along, lateral, margin);
        }
        /// <summary>Broca del brazo como cono: ancho completo en la base (anillos, primer 40 %) y se afina hasta la punta.</summary>
        bool InArms(float along, float lateral, float margin)
        {
            if (armOuter <= 0 || along < armBack - margin || along > armFront + margin) return false;
            float mid = (armInner + armOuter) / 2, half = (armOuter - armInner) / 2;
            float k = Mathf.Clamp01((armFront - along) / Mathf.Max(.01f, (armFront - armBack) * .6f));
            return Mathf.Abs(lateral - mid) < half * k + margin;
        }
        /// <summary>Se llama al caer del salto de vuelta al centro.</summary>
        public System.Action Landed;
        void PushPlayerOut()
        {
            if (!player || !Touches(player.position, .3f)) return;
            var d = player.position - transform.position; d.y = 0; var side = new Vector3(-heading.z, 0, heading.x);
            float lat = Vector3.Dot(d, side); if (lat == 0) lat = 1;
            var goal = transform.position + side * (Mathf.Sign(lat) * (SideWidth + .9f)) + heading * Vector3.Dot(d, heading); goal.y = player.position.y;
            var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = false; player.position = goal; if (cc) cc.enabled = true;
        }

        /// <summary>¿El punto está en la parte delantera que hace daño (punta y anillo) más un margen?</summary>
        public bool Hurts(Vector3 point, float margin)
        {
            var d = point - transform.position; d.y = 0; var side = new Vector3(-heading.z, 0, heading.x);
            float along = Vector3.Dot(d, heading), lateral = Mathf.Abs(Vector3.Dot(d, side));
            return (along > frontReach - hurtLength && along < frontReach + margin && lateral < halfWidth + margin) || InArms(along, lateral, margin);
        }

        void SpinTip()
        {
            float target = State == "Aviso" ? warnSpin * Mathf.Clamp01(StateTime / telegraph) : State == "Embistiendo" ? chargeSpin : State == "Volviendo" ? 1f : intro;
            float rate = target > TipSpeed ? 3f : 2.5f; // vueltas/s por segundo
            TipSpeed = Mathf.MoveTowards(TipSpeed, target, rate * Time.deltaTime);
            tipAngle = (tipAngle + TipSpeed * 360f * Time.deltaTime) % 360f;
            for (int k = 0; armAngle != null && k < armAngle.Length; k++) armAngle[k] = (armAngle[k] + TipSpeed * ArmScale(k) * 360f * Time.deltaTime) % 360f;
            ApplySpin();
        }
        float ArmScale(int k) => armSpeedScale != null && k < armSpeedScale.Length ? armSpeedScale[k] : 1f;
        /// <summary>Gira cada pivote solo sobre su eje (X del pivote): sin tocar posición ni escala.</summary>
        void ApplySpin()
        {
            if (tip) tip.localRotation = tipRot * Quaternion.AngleAxis(tipAngle, tipAxis);
            if (armTips != null && armRot != null && armAngle != null)
                for (int k = 0; k < armTips.Length && k < armRot.Length; k++)
                    if (armTips[k]) armTips[k].localRotation = armRot[k] * Quaternion.AngleAxis(armAngle[k], armAxes != null && k < armAxes.Length ? armAxes[k] : Vector3.right);
        }
        /// <summary>Al terminar la presentación, las brocas siguen a esta velocidad y frenan poco a poco.</summary>
        public void HandOffSpin(float turnsPerSecond) { TipSpeed = turnsPerSecond; }

        void ShowWarning(bool on)
        {
            if (!warning) return;
            warning.gameObject.SetActive(on);
            if (!on) return;
            // Franja del ancho del taladro desde la punta hasta la pared, en la dirección fija del aviso.
            var start = transform.position + heading * frontReach - arenaCenter; start.y = 0;
            float b = Vector3.Dot(start, heading), c = start.sqrMagnitude - arenaRadius * arenaRadius;
            float len = Mathf.Max(1f, -b + Mathf.Sqrt(Mathf.Max(0, b * b - c)));
            warning.localPosition = new Vector3(0, .03f, frontReach + len / 2); warning.localScale = new Vector3(SideWidth * 2, .02f, len);
        }

        void Face() { transform.rotation = Quaternion.LookRotation(heading, Vector3.up); }
    }
}
