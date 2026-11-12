using UnityEngine;
namespace Afterglow.M01
{
    /// <summary>
    /// Fase 3 (12 nov): inicio de tramo. Al pisarlo, una caída devuelve aquí en vez de a la entrada de la sala
    /// (túnel de ventilación de N1, con dos fosos de 2 m).
    /// </summary>
    public sealed class M01Checkpoint : MonoBehaviour
    {
        public float radius = 1.4f;
        void Update()
        {
            var player = FindAnyObjectByType<AfterglowPlayer>(); if (!player || player.Dead) return;
            var rules = player.GetComponent<M01PlayerRules>(); if (!rules || rules.Recovering) return;
            var d = player.transform.position - transform.position;
            if (Mathf.Abs(d.y) > .6f) return; d.y = 0;
            if (d.magnitude <= radius) rules.sectionEntrance = transform.position;
        }
    }
}
