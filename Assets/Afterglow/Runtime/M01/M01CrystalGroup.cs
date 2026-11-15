using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3): grupo de losas de cristal que solo sostiene mientras está encendido.
    /// Una palanca (<see cref="M01CrystalLever"/>) lo enciende durante <see cref="timer"/> segundos; desde <see cref="blinkFrom"/>
    /// parpadea sin dejar de sostener; al terminar se apaga y queda su contorno tenue. Accionar la palanca otra vez reinicia el tiempo.
    /// No guarda estado: al cargar o volver a la sala empieza apagado. La luz de Lighmet y del casco no lo afectan.
    /// </summary>
    public sealed class M01CrystalGroup : MonoBehaviour
    {
        public static readonly Dictionary<string, M01CrystalGroup> All = new Dictionary<string, M01CrystalGroup>();
        public string groupId;
        public float timer = 5, blinkFrom = 3;
        public Collider[] colliders; public Renderer[] bodies; public Light[] glows;
        float started = -100, until = -100;
        public bool Solid => Time.time < until;
        public float Remaining => Mathf.Max(0, until - Time.time);
        public bool Blinking => Solid && Time.time - started >= blinkFrom;

        void OnEnable() { if (!string.IsNullOrEmpty(groupId)) All[groupId] = this; Apply(); }
        void OnDisable() { if (All.TryGetValue(groupId ?? "", out var g) && g == this) All.Remove(groupId); }

        public void Activate() { started = Time.time; until = Time.time + timer; Apply(); }
        /// <summary>Solo para pruebas: apaga el grupo al instante.</summary>
        public void Extinguish() { until = Time.time - .01f; Apply(); }

        void Update() => Apply();

        void Apply()
        {
            bool solid = Solid;
            bool visible = solid && (!Blinking || ((int)((Time.time - started - blinkFrom) * 8)) % 2 == 0);
            if (colliders != null) foreach (var c in colliders) if (c) c.enabled = solid;
            if (bodies != null) foreach (var r in bodies) if (r) r.enabled = visible;
            if (glows != null) foreach (var l in glows) if (l) l.enabled = visible;
        }
    }
}
