using UnityEngine;

namespace Afterglow
{
    public class AfterglowCamera : MonoBehaviour
    {
        public AfterglowPlayer player;
        public Vector3 offset = new Vector3(0, 3.8f, -17);
        public float anticipation = 1.5f, smoothing = .25f, minX = 10, maxX = 34;

        [Header("Framing for rooms with depth")]
        public bool followDepth;
        public Vector2 focusX = new Vector2(-12, 12), focusZ = new Vector2(-10, 14);
        public Vector2 depthBlend = new Vector2(-5, 10);
        public Vector2 pitch = new Vector2(16, 22), yaw = new Vector2(0, -10);
        public Vector2 distance = new Vector2(11, 13);
        public float focusHeight = 1.25f;
        Vector3 velocity;
        /// <summary>11 nov: punto que encuadra a quien habla durante un diálogo (lo fija M01SpeechBubble); null = seguir al jugador.</summary>
        public static Vector3? FocusOverride;
        /// <summary>
        /// 16 nov (N5 v3): en el recorrido en vagoneta la altura de la cámara la marca la vía (media de las tres vías un poco
        /// por delante), no el personaje: sube y baja con la vía y las tres vías quedan centradas; los saltos no la mueven.
        /// </summary>
        public static float? RideRailHeight;
        public float rideLift = 1.7f;
        /// <summary>Fracción de la distancia normal cuando se encuadra un diálogo.</summary>
        public float dialogueZoom = .78f;

        void Start() => Snap();

        public void Snap()
        {
            if (!player) return;
            Target(out var position, out var rotation);
            transform.SetPositionAndRotation(position, rotation);
            velocity = Vector3.zero;
        }

        void Target(out Vector3 position, out Quaternion rotation)
        {
            var actor = player.transform.position;
            var lead = player.Facing * anticipation;
            if (!followDepth)
            {
                position = new Vector3(Mathf.Clamp(actor.x + lead.x, minX, maxX), Mathf.Max(0, actor.y - 1) * .65f, 0) + offset;
                if (RideRailHeight.HasValue) position.y = RideRailHeight.Value + rideLift;
                rotation = Quaternion.Euler(5, 0, 0);
                return;
            }

            float depth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(depthBlend.x, depthBlend.y, actor.z));
            float elevation = Mathf.InverseLerp(0, 3, actor.y);
            var focus = new Vector3(Mathf.Clamp(actor.x + lead.x, focusX.x, focusX.y),
                actor.y + focusHeight, Mathf.Clamp(actor.z + lead.z, focusZ.x, focusZ.y));
            rotation = Quaternion.Euler(Mathf.Lerp(pitch.x, pitch.y, depth) + elevation * 3,
                Mathf.Lerp(yaw.x, yaw.y, depth), 0);
            position = focus - rotation * Vector3.forward * (Mathf.Lerp(distance.x, distance.y, depth) + elevation * .7f);
        }

        void LateUpdate()
        {
            if (!player) return;
            // Durante el diálogo el tiempo está pausado: la cámara se mueve con tiempo real hacia el encuadre del hablante.
            if (FocusOverride.HasValue && followDepth)
            {
                Target(out var _, out var r);
                var goal = FocusOverride.Value - r * Vector3.forward * (Mathf.Lerp(distance.x, distance.y, .5f) * dialogueZoom);
                float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4);
                transform.position = Vector3.Lerp(transform.position, goal, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, r, k);
                velocity = Vector3.zero; return;
            }
            if (Time.deltaTime <= 0) return;
            Target(out var position, out var rotation);
            transform.position = Vector3.SmoothDamp(transform.position, position, ref velocity, smoothing);
            if (followDepth)
                transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-Time.deltaTime * 6));
        }
    }
}
