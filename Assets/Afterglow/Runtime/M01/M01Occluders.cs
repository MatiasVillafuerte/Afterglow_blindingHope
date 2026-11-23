using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): durante un diálogo, las piezas del escenario que quedan entre la cámara y
    /// los personajes que hablan (marcos de puerta, bloques, postes) se dejan de dibujar; siguen proyectando su sombra y
    /// vuelven al cerrar el diálogo. Solo piezas de tamaño de objeto (hasta 7 m): nunca suelos enteros ni mallas agrupadas.
    /// </summary>
    public static class M01Occluders
    {
        const float MaxSize = 7f;
        static readonly Dictionary<Renderer, ShadowCastingMode> hidden = new Dictionary<Renderer, ShadowCastingMode>();
        static readonly HashSet<Renderer> keep = new HashSet<Renderer>();
        static MeshRenderer[] cache; static Scene cacheScene; static float cacheAt;

        public static int Hidden => hidden.Count;

        public static void Hide(Camera cam, Vector3[] targets)
        {
            var scene = SceneManager.GetActiveScene();
            if (cache == null || cacheScene != scene || Time.unscaledTime - cacheAt > 2f) { cache = Object.FindObjectsByType<MeshRenderer>(); cacheScene = scene; cacheAt = Time.unscaledTime; }
            keep.Clear();
            var eye = cam.transform.position;
            foreach (var r in cache)
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds; var size = b.size;
                // 23 nov: el taladro con brazos mide 7,75 m; es un objeto, no suelo, así que también se aparta si tapa a quien habla.
                bool boss = r.GetComponentInParent<M01BossDrill>();
                if ((!boss && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > MaxSize) || b.Contains(eye)) continue;
                if (r.GetComponentInParent<AfterglowPlayer>() || r.GetComponentInParent<M01CharacterRig>() || r.GetComponentInParent<Canvas>()) continue;
                foreach (var t in targets)
                {
                    var to = t - eye; float dist = to.magnitude; if (dist < .1f) continue;
                    var ray = new Ray(eye, to / dist);
                    if (b.IntersectRay(ray, out float hit) && hit < dist - .6f && !b.Contains(t)) { keep.Add(r); break; }
                }
            }
            foreach (var r in keep) if (!hidden.ContainsKey(r)) { hidden[r] = r.shadowCastingMode; r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; }
            var restore = new List<Renderer>();
            foreach (var kv in hidden) if (!keep.Contains(kv.Key)) restore.Add(kv.Key);
            foreach (var r in restore) { if (r) r.shadowCastingMode = hidden[r]; hidden.Remove(r); }
        }

        public static void Clear()
        {
            if (hidden.Count == 0) return;
            foreach (var kv in hidden) if (kv.Key) kv.Key.shadowCastingMode = kv.Value;
            hidden.Clear();
        }
    }
}
