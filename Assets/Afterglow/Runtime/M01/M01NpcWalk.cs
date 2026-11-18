using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): paso de un personaje no jugador que respeta el escenario.
    /// Antes los mineros, el escoltado y Platicio se movían cambiando su posición sin mirar nada: atravesaban paredes,
    /// faroles y plataformas, empujaban al jugador o quedaban flotando. Este paso:
    /// - no entra en ningún collider sólido (paredes, plataformas, faroles, otros personajes ni el jugador);
    /// - si choca de frente, intenta deslizar por un solo eje;
    /// - pisa siempre suelo: sube escalones de hasta <see cref="StepUp"/> y baja como mucho <c>maxDrop</c>.
    /// </summary>
    public static class M01NpcWalk
    {
        public const float StepUp = .45f;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Mueve <paramref name="mover"/> hacia <paramref name="goal"/> como mucho <paramref name="maxStep"/> metros. Devuelve el desplazamiento real.</summary>
        public static Vector3 Step(Transform mover, Vector3 goal, float maxStep, float maxDrop = .45f, float radius = .3f, float height = 1.6f)
        {
            var pos = mover.position; var to = goal - pos; to.y = 0;
            float d = Mathf.Min(maxStep, to.magnitude); if (d < 1e-4f) return Vector3.zero;
            var dir = to / to.magnitude;
            foreach (var tryDir in new[] { dir, new Vector3(dir.x, 0, 0), new Vector3(0, 0, dir.z) })
            {
                if (tryDir.sqrMagnitude < .04f) continue;
                var nd = tryDir.normalized; float dist = d * Vector3.Dot(nd, dir); if (dist < 1e-4f) continue;
                if (Blocked(mover, pos, nd, dist, radius, height)) continue;
                var next = pos + nd * dist;
                if (!Ground(mover, next, pos.y, maxDrop, out float gy)) continue;
                next.y = gy; mover.position = next; return next - pos;
            }
            return Vector3.zero;
        }

        /// <summary>Altura del suelo bajo <paramref name="at"/> (o la actual si no hay suelo a menos de 3 m).</summary>
        public static float GroundY(Transform mover, Vector3 at)
        {
            return Ground(mover, at, at.y, 3f, out float gy) ? gy : at.y;
        }

        public static bool Blocked(Transform mover, Vector3 pos, Vector3 dir, float dist, float radius = .3f, float height = 1.6f)
        {
            var bottom = pos + Vector3.up * (radius + StepUp); var top = pos + Vector3.up * Mathf.Max(radius + StepUp, height - radius);
            int n = Physics.CapsuleCastNonAlloc(bottom, top, radius, dir, hits, dist + .05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider; if (!c || Own(mover, c.transform)) continue;
                if (hits[i].distance <= 0 && hits[i].point == Vector3.zero) continue; // ya solapado al empezar: no bloquea la salida
                return true;
            }
            return false;
        }

        static bool Ground(Transform mover, Vector3 at, float fromY, float maxDrop, out float y)
        {
            y = fromY;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY + StepUp + .4f, at.z), Vector3.down, hits, StepUp + .4f + maxDrop, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider; if (!c || Own(mover, c.transform) || c.GetComponentInParent<AfterglowPlayer>()) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            if (float.IsNegativeInfinity(best)) return false;
            y = best; return true;
        }

        static bool Own(Transform mover, Transform t) => t == mover || t.IsChildOf(mover);
    }
}
