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
        /// <summary>18 nov: inclinación y distancia de la cámara en el recorrido en vagoneta.</summary>
        public float ridePitch = 24f, rideDistance = 17.1f;
        /// <summary>Fracción de la distancia normal cuando se encuadra un diálogo.</summary>
        public float dialogueZoom = .78f;
        /// <summary>
        /// 17 nov (diseñador): puntos que deben verse durante un diálogo (pies y cabeza del jugador y de quien habla). Antes se
        /// apuntaba al punto medio con un acercamiento fijo y, si uno estaba más cerca de la cámara o lejos del otro, quedaba
        /// cortado o fuera de cuadro (Platicio en N2, la bolivianita en otros diálogos). Ahora la cámara busca la distancia
        /// más corta en la que todos caben debajo del bocadillo.
        /// </summary>
        public static Vector3[] FramePoints;
        /// <summary>Zona de pantalla libre para los personajes (el bocadillo ocupa la parte de arriba).</summary>
        public static Rect FreeViewport = new Rect(.07f, .05f, .86f, .56f);
        /// <summary>17 nov: inclinación extra durante una presentación de evento (ver la reja de N04S04 por encima de los bloques).</summary>
        public static float PitchBoost;
        /// <summary>1 dic (diseñador, roca gigante de N5): toma especial mezclada con la cámara normal según ShotWeight (0..1).</summary>
        public static Vector3 ShotPosition; public static Quaternion ShotRotation = Quaternion.identity; public static float ShotWeight;
        Vector3 basePos; Quaternion baseRot; bool shotBlend;
        Camera cam;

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
                rotation = Quaternion.Euler(5, 0, 0);
                if (RideRailHeight.HasValue)
                {
                    // 18 nov (diseñador): en todo el recorrido en vagoneta la cámara mira más desde arriba para ver bien las
                    // tres vías, con el mismo acercamiento (misma distancia) que antes: apunta a la vía del medio.
                    rotation = Quaternion.Euler(ridePitch, 0, 0);
                    var rideFocus = new Vector3(position.x, RideRailHeight.Value + .5f, 0);
                    position = rideFocus - rotation * Vector3.forward * rideDistance;
                }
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

        /// <summary>Posición de cámara (con rotación r) más cercana en la que todos los FramePoints quedan dentro de FreeViewport.</summary>
        bool Frame(Quaternion r, float baseDist, out Vector3 pos)
        {
            pos = transform.position;
            if (!cam) cam = GetComponent<Camera>(); if (!cam || FramePoints.Length == 0) return false;
            Vector3 right = r * Vector3.right, up = r * Vector3.up, fwd = r * Vector3.forward, c = Vector3.zero;
            foreach (var p in FramePoints) c += p; c /= FramePoints.Length;
            float tanV = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
            var band = FreeViewport;
            for (float d = baseDist * dialogueZoom; d <= baseDist * 2.6f; d += baseDist * .08f)
            {
                var p0 = c - fwd * d; float minX = 9, maxX = -9, minY = 9, maxY = -9; bool behind = false;
                foreach (var pt in FramePoints)
                {
                    var l = pt - p0; float z = Vector3.Dot(l, fwd); if (z < 1f) { behind = true; break; }
                    float vx = Vector3.Dot(l, right) / (z * tanH) * .5f + .5f, vy = Vector3.Dot(l, up) / (z * tanV) * .5f + .5f;
                    minX = Mathf.Min(minX, vx); maxX = Mathf.Max(maxX, vx); minY = Mathf.Min(minY, vy); maxY = Mathf.Max(maxY, vy);
                }
                if (behind || maxX - minX > band.width || maxY - minY > band.height) continue;
                // Centrar el grupo en la zona libre moviendo la cámara de lado y en altura (a la profundidad media del grupo).
                float sx = band.center.x - (minX + maxX) * .5f, sy = band.center.y - (minY + maxY) * .5f, zc = Mathf.Max(1f, Vector3.Dot(c - p0, fwd));
                pos = p0 - right * (sx * 2 * zc * tanH) - up * (sy * 2 * zc * tanV);
                return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if (!player) return;
            // Durante el diálogo el tiempo está pausado: la cámara se mueve con tiempo real hacia el encuadre del hablante.
            if ((FocusOverride.HasValue || FramePoints != null) && followDepth)
            {
                Target(out var _, out var r);
                if (PitchBoost != 0) r = Quaternion.Euler(r.eulerAngles.x + PitchBoost, r.eulerAngles.y, 0);
                float baseDist = Mathf.Lerp(distance.x, distance.y, .5f);
                Vector3 goal;
                if (FramePoints == null || !Frame(r, baseDist, out goal))
                    goal = (FocusOverride ?? transform.position) - r * Vector3.forward * (baseDist * dialogueZoom);
                float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4);
                transform.position = Vector3.Lerp(transform.position, goal, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, r, k);
                velocity = Vector3.zero; return;
            }
            if (Time.deltaTime <= 0) return;
            Target(out var position, out var rotation);
            if (ShotWeight > .001f)
            {
                if (!shotBlend) { basePos = transform.position; baseRot = transform.rotation; shotBlend = true; }
                basePos = Vector3.SmoothDamp(basePos, position, ref velocity, smoothing);
                baseRot = Quaternion.Slerp(baseRot, rotation, 1 - Mathf.Exp(-Time.deltaTime * 6));
                transform.SetPositionAndRotation(Vector3.Lerp(basePos, ShotPosition, ShotWeight), Quaternion.Slerp(baseRot, ShotRotation, ShotWeight));
                return;
            }
            if (shotBlend) { shotBlend = false; transform.SetPositionAndRotation(basePos, baseRot); }
            transform.position = Vector3.SmoothDamp(transform.position, position, ref velocity, smoothing);
            if (followDepth || RideRailHeight.HasValue)
                transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-Time.deltaTime * 6));
        }
    }
}
