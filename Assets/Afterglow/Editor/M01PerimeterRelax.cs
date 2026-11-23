using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// 18 nov 2026 (diseñador): «si hay piso abajo no es necesario un muro invisible, y en gradas te puedes tirar». Recorre
    /// cada barrera invisible del perímetro cada 0,5 m y la quita donde debajo del borde hay suelo (a cualquier altura); la
    /// barrera solo queda en los tramos donde la caída es al vacío. Se aplica en el sitio, sin reconstruir la escena.
    /// </summary>
    public static class M01PerimeterRelax
    {
        const float Step = .5f, MaxDrop = 40f;

        public static string RelaxLevels()
        {
            var paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Afterglow/Scenes/M01" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(p)).StartsWith("Nivel")).OrderBy(p => p).ToList();
            return string.Join("\n", paths.Select(Relax));
        }

        public static string Relax(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath);
            var key = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Perímetro protegido");
            var walls = root ? root.transform.Find("Barreras invisibles") : null;
            if (!walls) return key + ": sin perímetro";
            Physics.SyncTransforms();
            var barriers = walls.GetComponentsInChildren<BoxCollider>().ToList();
            int before = barriers.Count, removedM = 0; float removedLength = 0, keptLength = 0;
            var created = new List<GameObject>();
            foreach (var box in barriers)
            {
                var b = box.bounds; bool alongX = b.size.x >= b.size.z;
                float edgeTop = b.min.y + .4f; // la barrera empieza 0,4 m bajo la cota del borde
                float from = alongX ? b.min.x : b.min.z, to = alongX ? b.max.x : b.max.z;
                var runs = new List<(float a, float c)>(); float? start = null;
                box.enabled = false; Physics.SyncTransforms();
                for (float t = from + Step / 2; t <= to; t += Step)
                {
                    var p = alongX ? new Vector3(t, edgeTop + .6f, b.center.z) : new Vector3(b.center.x, edgeTop + .6f, t);
                    bool floor = Physics.RaycastAll(p, Vector3.down, MaxDrop, ~0, QueryTriggerInteraction.Ignore)
                        .Any(h => h.normal.y > .7f && !h.collider.transform.IsChildOf(root.transform) && h.point.y < edgeTop - .2f);
                    if (!floor) { if (start == null) start = t - Step / 2; }
                    else if (start != null) { runs.Add((start.Value, t - Step / 2)); start = null; }
                }
                if (start != null) runs.Add((start.Value, to));
                float total = to - from, kept = runs.Sum(r => r.c - r.a);
                keptLength += kept; removedLength += total - kept;
                if (runs.Count == 1 && Mathf.Abs(kept - total) < .01f) { box.enabled = true; continue; }
                foreach (var (a, c) in runs.Where(r => r.c - r.a >= .3f))
                {
                    var go = new GameObject(box.name + " (tramo)"); go.transform.SetParent(walls, false);
                    float mid = (a + c) / 2; go.transform.position = alongX ? new Vector3(mid, b.center.y, b.center.z) : new Vector3(b.center.x, b.center.y, mid);
                    var nb = go.AddComponent<BoxCollider>(); nb.size = alongX ? new Vector3(c - a, b.size.y, b.size.z) : new Vector3(b.size.x, b.size.y, c - a);
                    created.Add(go);
                }
                Object.DestroyImmediate(box.gameObject); removedM++;
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{key}: {before} barreras · {removedM} recortadas o quitadas · {removedLength:F0} m abiertos (hay suelo debajo) · {keptLength:F0} m siguen protegiendo del vacío";
        }
    }
}
