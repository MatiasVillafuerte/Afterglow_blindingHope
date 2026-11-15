using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3, S05): riel sobre cristal. Cada losa es sólida mientras su centro está a menos de <see cref="radius"/> m
    /// (en planta) de su vagoneta, cuya luz la sostiene. Las losas del borde de la luz tiemblan como aviso.
    /// </summary>
    public sealed class M01CartCrystal : MonoBehaviour
    {
        public M01RailCart cart; public float radius = 4.5f, warnBand = 1f;
        public Collider[] colliders; public Renderer[] bodies;
        public int SolidCount { get; private set; }

        void Update()
        {
            if (!cart || colliders == null) return;
            var c = cart.transform.position; SolidCount = 0;
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i]; if (!col) continue;
                var p = col.bounds.center; float d = new Vector2(p.x - c.x, p.z - c.z).magnitude;
                bool solid = d <= radius; col.enabled = solid; if (solid) SolidCount++;
                if (bodies != null && i < bodies.Length && bodies[i]) bodies[i].enabled = solid && (d < radius - warnBand || ((int)(Time.time * 8)) % 2 == 0);
            }
        }
    }
}
