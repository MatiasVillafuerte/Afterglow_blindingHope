using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>Reja que sube cuando existe su evento (placa del carro). Queda abierta: nunca encierra al jugador.</summary>
    public sealed class M01Gate : MonoBehaviour
    {
        public string eventId;
        public Transform bars;
        public Collider blocker;
        public float lift = 2.9f, duration = .8f;
        /// <summary>13 nov: aviso al tocar la reja cerrada (p. ej. «Derrótalos a todos para avanzar»), para no dejar al jugador sin pista.</summary>
        public string lockedMessage;
        /// <summary>25 nov (diseñador): aviso único al terminar de subir. Si la abre una palanca (M01EventLever), toma su texto
        /// y la palanca ya no avisa por su cuenta (N04S04 mostraba «La reja se abrió» dos veces).</summary>
        public string openedMessage = "La reja se abrió";
        float t; Vector3 closed; float warnedAt = -10; AfterglowPlayer player;
        /// <summary>17 nov (diseñador): evento cuya reja espera a que la cámara llegue para subir (N04S04).</summary>
        public static string Waiting;
        public bool Open => t >= 1;

        void Start()
        {
            closed = bars ? bars.localPosition : Vector3.zero;
            if (M01Session.Instance.data.events.Contains(eventId)) { t = 1; Apply(); }
        }

        void Update()
        {
            if (t < 1 && !string.IsNullOrEmpty(lockedMessage) && blocker && blocker.enabled && Time.timeScale > 0)
            {
                if (!player) player = FindAnyObjectByType<AfterglowPlayer>();
                if (player && !player.Dead)
                {
                    var p = player.transform.position; var c = blocker.ClosestPoint(p); c.y = p.y;
                    if (Vector3.Distance(c, p) < .75f && Time.time - warnedAt > 4) { warnedAt = Time.time; M01Toast.Message(lockedMessage, 2.6f); }
                }
            }
            if (t >= 1 || !M01Session.Instance.data.events.Contains(eventId) || Waiting == eventId) return;
            if (t <= 0) Afterglow.UI.AgAudio.Sfx("reja");
            t = Mathf.Min(1, t + Time.deltaTime / duration);
            Apply();
            if (t >= 1 && !string.IsNullOrEmpty(openedMessage)) M01Toast.Message(openedMessage, 2.2f);
        }

        void Apply()
        {
            if (bars) bars.localPosition = closed + Vector3.up * lift * Mathf.SmoothStep(0, 1, t);
            if (blocker) blocker.enabled = t < .5f;
        }
    }
}
