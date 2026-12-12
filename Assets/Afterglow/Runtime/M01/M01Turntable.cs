using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3): plataforma giratoria. Queda quieta <see cref="pauseTime"/> s y gira 90° en <see cref="turnTime"/> s, en ciclo.
    /// Mientras gira transporta a la protagonista si está de pie sobre un brazo (sus colliders son hijos de este objeto).
    /// El giro empieza en pausa al cargar la sala; la posición depende solo del tiempo desde que se cargó.
    /// </summary>
    public sealed class M01Turntable : MonoBehaviour
    {
        public float turnTime = 2, pauseTime = 2; public bool clockwise = true;
        Quaternion baseRotation; float clock; AfterglowPlayer player; CharacterController controller;
        public int Step => Mathf.FloorToInt(clock / (turnTime + pauseTime));
        public bool Turning => clock - Step * (turnTime + pauseTime) >= pauseTime;
        public float Angle { get; private set; }
        public bool Carrying { get; private set; }

        void Start() { baseRotation = transform.rotation; }

        float AngleAt(float t)
        {
            float cycle = turnTime + pauseTime; int k = Mathf.FloorToInt(t / cycle); float ph = t - k * cycle;
            float a = k * 90 + (ph < pauseTime ? 0 : 90 * Mathf.SmoothStep(0, 1, (ph - pauseTime) / turnTime));
            return (clockwise ? 1 : -1) * (a % 360);
        }

        void Update()
        {
            if (Time.timeScale == 0) return;
            if (!player) { player = FindAnyObjectByType<AfterglowPlayer>(); if (player) controller = player.GetComponent<CharacterController>(); }
            float before = Angle; clock += Time.deltaTime; Angle = AngleAt(clock);
            float delta = Mathf.DeltaAngle(before, Angle);
            Carrying = false;
            if (player && controller && !player.Dead && Mathf.Abs(delta) > 1e-4f && StandingOnMe())
            {
                var pivot = transform.position; var p = player.transform.position;
                var moved = pivot + Quaternion.Euler(0, delta, 0) * (p - pivot);
                controller.Move(new Vector3(moved.x - p.x, -.04f, moved.z - p.z)); Carrying = true; // 1 dic: con un toque hacia abajo sigue «en el suelo» y Espacio salta
            }
            transform.rotation = baseRotation * Quaternion.Euler(0, Angle, 0);
        }

        bool StandingOnMe()
        {
            if (!controller.isGrounded) return false;
            var origin = player.transform.position + Vector3.up * .3f;
            return Physics.SphereCast(origin, .25f, Vector3.down, out var hit, .6f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(transform);
        }

        /// <summary>Solo para pruebas: lleva el reloj a un instante concreto del ciclo.</summary>
        public void SetClock(float t) { clock = t; Angle = AngleAt(t); transform.rotation = (baseRotation == default ? transform.rotation : baseRotation) * Quaternion.Euler(0, Angle, 0); }
    }
}
