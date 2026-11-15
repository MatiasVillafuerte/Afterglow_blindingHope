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
            if (d > catchUp) { transform.position = player.position - to.normalized * distance; return; }
            if (d <= distance) return;
            var step = to.normalized * Mathf.Min(speed * Time.deltaTime, d - distance);
            var p = transform.position + step; p.y = player.position.y > transform.position.y + .5f ? transform.position.y : player.position.y;
            transform.position = p;
            var sr = GetComponent<SpriteRenderer>(); if (sr && Mathf.Abs(step.x) > .001f) sr.flipX = step.x < 0;
        }
    }
}
