using UnityEngine;
namespace Afterglow.M01
{
    /// <summary>
    /// Fase 3 (12 nov): derrumbe con aviso. Mientras el jugador está dentro de la zona caen piedras pequeñas donde pisa,
    /// con el mismo círculo rojo del jefe (M01FallingRock, 1,3 s de aviso). Se cruza sin daño si no se detiene.
    /// </summary>
    public sealed class M01RockfallTrap : MonoBehaviour
    {
        public Bounds zone; public float interval = 1.2f; public Material warnMaterial, rockMaterial;
        float next; public int Spawned { get; private set; }
        void Update()
        {
            if (Time.timeScale == 0) return;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (!player || player.Dead || !zone.Contains(player.transform.position)) { next = Mathf.Max(next, Time.time + .35f); return; }
            if (Time.time < next) return;
            next = Time.time + interval;
            var ground = player.transform.position;
            if (Physics.Raycast(ground + Vector3.up * .5f, Vector3.down, out var hit, 3, ~0, QueryTriggerInteraction.Ignore)) ground.y = hit.point.y;
            M01FallingRock.Spawn(ground, false, warnMaterial, rockMaterial).transform.SetParent(transform, true);
            Spawned++;
        }
    }
}
