using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// N6 v2 (E31, 16 nov 2026): Platicio sigue al jugador por el corredor, a unos 1,6 m por detrás. Camina sobre el suelo
    /// (no salta), se detiene durante los diálogos y escenas y, si se queda muy lejos (más de 9 m), aparece cerca del jugador.
    /// </summary>
    public sealed class M01Follower : MonoBehaviour
    {
        public float distance = 1.6f, speed = 5.2f, catchUp = 9f;
        public bool following = true;
        Transform player; M01Dialogue dialogue;

        void Start() { player = FindAnyObjectByType<AfterglowPlayer>()?.transform; dialogue = FindAnyObjectByType<M01Dialogue>(); }

        void Update()
        {
            if (!following || !player || Time.timeScale == 0 || (dialogue && dialogue.IsOpen)) return;
            var to = player.position - transform.position; to.y = 0; float d = to.magnitude;
            if (d > catchUp) { var at = player.position - to.normalized * distance; at.y = M01NpcWalk.GroundY(transform, at + Vector3.up * .5f); transform.position = at; return; }
            // 17 nov (diseñador): antes copiaba la altura del jugador y, si este saltaba, Platicio se quedaba en el aire.
            // Ahora camina siempre sobre el suelo y respeta paredes y personajes.
            if (d <= distance)
            {
                var gy = M01NpcWalk.GroundY(transform, transform.position + Vector3.up * .3f);
                if (Mathf.Abs(gy - transform.position.y) > .01f) { var q = transform.position; q.y = gy; transform.position = q; }
                return;
            }
            var moved = M01NpcWalk.Step(transform, player.position - to.normalized * distance, Mathf.Min(speed * Time.deltaTime, d - distance), 3f);
            var sr = GetComponent<SpriteRenderer>(); if (sr && Mathf.Abs(moved.x) > .001f) sr.flipX = moved.x < 0;
        }
    }
}
