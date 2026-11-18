using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): separa las mallas agrupadas por material (Export_Oak, Export_Lamp…) en piezas
    /// sueltas que se pueden mover una por una. Cada isla de malla es una pieza; las piezas pequeñas que se tocan (poste,
    /// cabeza y cristal de un farol) forman un solo objeto con nombre legible; las cajas de colisión del plano pasan a colgar
    /// de la pieza que cubren, para que se muevan juntas. Las mallas nuevas se guardan en Environment/Modelado/Piezas/&lt;escena&gt;.asset.
    /// Después de separar, las escenas se corrigen en el sitio (no se reconstruyen desde el plano) para no pisar lo movido a mano.
    /// </summary>
    public static class M01SceneSeparator
    {
        const string PiecesDir = "Assets/Afterglow/Environment/Modelado/Piezas/";
        const float SmallSize = 4.5f, Touch = .035f, MaxGroupWidth = 2.6f;

        static readonly Dictionary<string, string> MaterialNames = new Dictionary<string, string>
        {
            { "Oak", "Madera" }, { "DarkOak", "Madera oscura" }, { "Iron", "Hierro" }, { "GateIron", "Reja" }, { "Lamp", "Farol" }, { "Crystal", "Cristal" },
            { "Slate", "Roca" }, { "SlateLight", "Roca clara" }, { "Dust", "Suelo" }, { "Path", "Sendero" }, { "Clay", "Arcilla" }, { "Deep", "Fondo" },
            { "Tunnel", "Túnel" }, { "Earth", "Tierra" }, { "Rose", "Marca" }, { "Canvas", "Lona" }, { "CartBody", "Vagoneta" },
        };

        public static string SeparateAll()
        {
            var report = new List<string>();
            foreach (var path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Afterglow/Scenes/M01" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
                report.Add(Separate(path));
            return string.Join("\n", report);
        }

        public static string Separate(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath);
            string key = Path.GetFileNameWithoutExtension(scenePath);
            var referenced = Referenced();
            var targets = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)
                .Where(r => r.name.StartsWith("Export_") && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
                .Where(r => !referenced.Contains(r.gameObject) && !referenced.Contains(r.transform.parent ? r.transform.parent.gameObject : null))
                .Where(r => r.transform.parent && (r.transform.parent.name.StartsWith("Montaje") || r.transform.parent.name.StartsWith("Nivel") || r.transform.parent.name.StartsWith("Escenario") || r.transform.parent.name == key))
                .ToList();
            if (targets.Count == 0) return key + ": sin mallas agrupadas";

            Directory.CreateDirectory(PiecesDir);
            string assetPath = PiecesDir + key + ".asset";
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            var holderAsset = new Mesh { name = key + " (piezas)" }; AssetDatabase.CreateAsset(holderAsset, assetPath);

            // 1. Islas de cada malla agrupada.
            var islands = new List<Island>();
            foreach (var r in targets) islands.AddRange(Split(r));
            // 2. Grupos: piezas pequeñas que se tocan.
            var parent = Enumerable.Range(0, islands.Count).ToArray(); var gb = islands.Select(x => x.bounds).ToArray();
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            // Solo se unen piezas que se tocan y si el grupo resultante no pasa de ~2,6 m de ancho (un farol, una caja):
            // así una fila de estacas o una baranda no arrastra al farol que la toca.
            for (int i = 0; i < islands.Count; i++)
            {
                if (!islands[i].Small) continue;
                var bi = islands[i].bounds; bi.Expand(Touch * 2);
                for (int j = i + 1; j < islands.Count; j++)
                {
                    if (!islands[j].Small || !bi.Intersects(islands[j].bounds)) continue;
                    int a = Find(i), b = Find(j); if (a == b) continue;
                    var merged = gb[a]; merged.Encapsulate(gb[b]);
                    if (Mathf.Max(merged.size.x, merged.size.z) > MaxGroupWidth) continue;
                    parent[b] = a; gb[a] = merged;
                }
            }
            var groups = islands.Select((isl, i) => (isl, root: Find(i))).GroupBy(x => x.root).Select(g => g.Select(x => x.isl).ToList()).ToList();

            // 3. Cajas de colisión del plano que cubre cada grupo.
            var boxes = Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include).Where(b => b.transform.parent && b.transform.parent.name == "Colisión del plano").ToList();
            var counters = new Dictionary<string, int>(); int created = 0, movedColliders = 0;
            foreach (var g in groups.OrderBy(g => g[0].sourceName).ThenBy(g => g[0].bounds.center.x))
            {
                var b = g[0].bounds; foreach (var isl in g) b.Encapsulate(isl.bounds);
                var host = g[0].host;
                var box = boxes.Where(c => c && Match(c.bounds, b)).OrderByDescending(c => Overlap(c.bounds, b)).FirstOrDefault();
                string name = box ? box.name : NameFor(g);
                counters.TryGetValue(name, out int n); counters[name] = n + 1;
                var go = new GameObject(n == 0 ? name : name + " " + (n + 1)); go.transform.SetParent(host.parent, false);
                go.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(host.gameObject)); go.layer = host.gameObject.layer;
                foreach (var isl in g)
                {
                    var part = new GameObject(MaterialNames.TryGetValue(isl.material, out var mn) ? mn : isl.material);
                    part.transform.SetParent(go.transform, false); part.transform.position = isl.pivot; part.transform.rotation = Quaternion.identity; part.transform.localScale = Vector3.one;
                    var mesh = isl.Build(host); mesh.name = key + " · " + go.name + " · " + part.name; AssetDatabase.AddObjectToAsset(mesh, assetPath);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = part.AddComponent<MeshRenderer>(); var src = isl.renderer;
                    mr.sharedMaterial = src.sharedMaterial; mr.shadowCastingMode = src.shadowCastingMode; mr.receiveShadows = src.receiveShadows;
                    GameObjectUtility.SetStaticEditorFlags(part, GameObjectUtility.GetStaticEditorFlags(src.gameObject)); part.layer = src.gameObject.layer;
                    created++;
                }
                // Las cajas de colisión que caen dentro del grupo se mueven con él.
                foreach (var c in boxes.Where(c => c && c.transform.parent && c.transform.parent.name == "Colisión del plano" && Inside(c.bounds, b)).ToList())
                { c.transform.SetParent(go.transform, true); movedColliders++; }
            }
            foreach (var r in targets) Object.DestroyImmediate(r.gameObject);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{key}: {targets.Count} mallas agrupadas → {groups.Count} objetos ({created} piezas), {movedColliders} colisiones movidas con su pieza";
        }

        /// <summary>Objetos a los que apunta algún componente (puertas que se abren, piezas animadas): no se tocan.</summary>
        static HashSet<GameObject> Referenced()
        {
            var set = new HashSet<GameObject>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (!mb) continue; var so = new SerializedObject(mb); var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || !it.objectReferenceValue) continue;
                    var o = it.objectReferenceValue;
                    if (o is GameObject go) set.Add(go); else if (o is Component c) set.Add(c.gameObject);
                }
            }
            return set;
        }

        static bool Match(Bounds a, Bounds b) => Overlap(a, b) > .55f;
        static float Overlap(Bounds a, Bounds b)
        {
            var min = Vector3.Max(a.min, b.min); var max = Vector3.Min(a.max, b.max); var d = max - min;
            if (d.x <= 0 || d.y <= 0 || d.z <= 0) return 0;
            float inter = d.x * d.y * d.z, va = a.size.x * a.size.y * a.size.z, vb = b.size.x * b.size.y * b.size.z;
            return inter / Mathf.Max(1e-5f, Mathf.Max(va, vb));
        }
        static bool Inside(Bounds inner, Bounds outer) { outer.Expand(.08f); return outer.Contains(inner.min) && outer.Contains(inner.max); }

        static string NameFor(List<Island> g)
        {
            var mats = new HashSet<string>(g.Select(i => i.material));
            var size = g[0].bounds; foreach (var i in g) size.Encapsulate(i.bounds);
            float big = Mathf.Max(size.size.x, Mathf.Max(size.size.y, size.size.z));
            if (mats.Contains("Lamp")) return "Farol";
            if (mats.Contains("Crystal")) return "Cristal";
            if (mats.Contains("GateIron")) return "Reja";
            if (mats.All(m => m == "Iron")) return big > 3 ? "Riel" : "Pieza de hierro";
            if (mats.All(m => m == "Oak" || m == "DarkOak")) return size.size.y > size.size.x && size.size.y > size.size.z ? (size.size.y > 1.6f ? "Poste" : "Estaca") : (big > 3 ? "Tablón" : "Madera");
            if (mats.Any(m => m == "Dust" || m == "Path" || m == "Clay" || m == "Earth")) return big > SmallSize ? "Suelo" : "Terreno";
            if (mats.Any(m => m == "Slate" || m == "SlateLight" || m == "Deep")) return big > SmallSize ? "Bloque de roca" : "Roca";
            return MaterialNames.TryGetValue(g[0].material, out var n) ? n : g[0].material;
        }

        sealed class Island
        {
            public MeshRenderer renderer; public Transform host; public string material, sourceName;
            public List<int> tris = new List<int>(); public Bounds bounds; public Vector3 pivot; public bool Small;
            Mesh src;
            public static Island Make(MeshRenderer r, Mesh mesh, List<int> tris)
            {
                var isl = new Island { renderer = r, host = r.transform, src = mesh, tris = tris, sourceName = r.name };
                var mat = r.sharedMaterial ? r.sharedMaterial.name.Split(' ')[0] : r.name.Replace("Export_", "");
                isl.material = mat;
                var v = mesh.vertices; var t = r.transform;
                var b = new Bounds(t.TransformPoint(v[tris[0]]), Vector3.zero); foreach (var i in tris) b.Encapsulate(t.TransformPoint(v[i]));
                isl.bounds = b; isl.pivot = new Vector3(b.center.x, b.min.y, b.center.z);
                isl.Small = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) <= SmallSize;
                return isl;
            }
            public Mesh Build(Transform host)
            {
                var map = new Dictionary<int, int>(); var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>();
                var sv = src.vertices; var sn = src.normals; var su = src.uv; var sc = src.colors;
                // En espacio del mundo (la pieza nueva no tiene giro ni escala); si el original estaba reflejado, se invierte el orden.
                var ls = host.lossyScale; bool mirrored = ls.x * ls.y * ls.z < 0; var newTris = new List<int>();
                foreach (var i in tris)
                {
                    if (!map.TryGetValue(i, out int k))
                    {
                        k = verts.Count; map[i] = k;
                        verts.Add(host.TransformPoint(sv[i]) - pivot);
                        if (sn.Length == sv.Length) norms.Add(host.TransformDirection(sn[i]).normalized); if (su.Length == sv.Length) uvs.Add(su[i]); if (sc.Length == sv.Length) cols.Add(sc[i]);
                    }
                    newTris.Add(k);
                }
                if (mirrored) for (int q = 0; q < newTris.Count; q += 3) { int tmp = newTris[q + 1]; newTris[q + 1] = newTris[q + 2]; newTris[q + 2] = tmp; }
                var m = new Mesh(); m.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                m.SetVertices(verts); if (norms.Count == verts.Count) m.SetNormals(norms); if (uvs.Count == verts.Count) m.SetUVs(0, uvs); if (cols.Count == verts.Count) m.SetColors(cols);
                m.SetTriangles(newTris, 0); if (norms.Count != verts.Count) m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        /// <summary>Islas de una malla: triángulos unidos por vértices compartidos (o en la misma posición).</summary>
        static List<Island> Split(MeshRenderer r)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices; var t = mesh.triangles;
            var parent = Enumerable.Range(0, v.Length).ToArray();
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }
            // Vértices duplicados en la misma posición (bordes con normales separadas) pertenecen a la misma pieza.
            var byPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 2000); if (byPos.TryGetValue(k, out int j)) Union(j, i); else byPos[k] = i; }
            for (int i = 0; i < t.Length; i += 3) { Union(t[i], t[i + 1]); Union(t[i], t[i + 2]); }
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < t.Length; i += 3) { int root = Find(t[i]); if (!groups.TryGetValue(root, out var list)) groups[root] = list = new List<int>(); list.Add(t[i]); list.Add(t[i + 1]); list.Add(t[i + 2]); }
            return groups.Values.Select(g => Island.Make(r, mesh, g)).ToList();
        }
    }
}
