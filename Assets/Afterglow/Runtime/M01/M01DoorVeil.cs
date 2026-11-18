using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): las puertas del borde de delante (de frente a la cámara) no tenían hueco
    /// oscuro y se veía el suelo a través del marco («agujero de la puerta vacío»). Este velo oscuro llena el hueco y se
    /// oculta solo cuando el jugador está cerca (a menos de <see cref="clearDistance"/>) o detrás de él, para no taparlo.
    /// </summary>
    public sealed class M01DoorVeil : MonoBehaviour
    {
        public Renderer veil; public float clearDistance = 3f;
        Transform player;

        void Update()
        {
            if (!veil) return;
            if (!player) { var p = FindAnyObjectByType<AfterglowPlayer>(); if (p) player = p.transform; else return; }
            var d = player.position - veil.transform.position; d.y = 0;
            bool behind = d.z > -.3f && Mathf.Abs(d.x) < 2.2f && d.z < 4f;
            bool show = d.magnitude > clearDistance && !behind;
            if (veil.enabled != show) veil.enabled = show;
        }
    }
}
