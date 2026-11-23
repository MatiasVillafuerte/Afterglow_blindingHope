using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// 17 nov 2026 (correcciones del diseñador): decoración de mina (rocas, cristales como el de N01S01, puntales de madera,
    /// cajas, rieles sueltos y alguna vagoneta) colocada como objetos sueltos que se pueden mover uno por uno. Va pegada a
    /// las paredes del fondo, lejos de puertas, personajes, enemigos, palancas, ofrendas y vías, y solo donde queda al menos
    /// 2,5 m de suelo libre delante, para no estorbar el camino. Todo cuelga de «Decoración» en la raíz de la escena.
    /// </summary>
    public static class M01Decorator
    {
        const string Models = "Assets/Afterglow/Environment/M01Art/Models/", DecorDir = "Assets/Afterglow/Environment/Modelado/Decoracion/";

        public static string DecorateLevels()
        {
            var paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Afterglow/Scenes/M01" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileName(Path.GetDirectoryName(p)).StartsWith("Nivel")).OrderBy(p => p)
                .Where(p => { var n = Path.GetFileNameWithoutExtension(p); return !(n.StartsWith("N05S0") && "234567".Contains(n[5])) && n != "N06S02"; }) // recorrido en vagoneta y arena: no
                .ToList();
            return string.Join("\n", paths.Select(Decorate));
        }

        /// <summary>Plantilla del cristal: una pieza «Cristal» de N01S01 (ya separada) guardada como prefab.</summary>
        public static GameObject CrystalTemplate()
        {
            Directory.CreateDirectory(DecorDir); string path = DecorDir + "Cristal.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (existing) return existing;
            var scene = EditorSceneManager.OpenScene("Assets/Afterglow/Scenes/M01/Nivel1/N01S01.unity", OpenSceneMode.Additive);
            GameObject src = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Cristal") && t.GetComponentInChildren<MeshRenderer>() && (src == null || Size(t) > Size(src.transform))) src = t.gameObject;
            GameObject prefab = null;
            if (src) { var copy = Object.Instantiate(src); copy.name = "Cristal"; copy.transform.position = Vector3.zero; prefab = PrefabUtility.SaveAsPrefabAsset(copy, path); Object.DestroyImmediate(copy); }
            EditorSceneManager.CloseScene(scene, true);
            return prefab;
        }
        static float Size(Transform t) { var r = t.GetComponentsInChildren<Renderer>(); if (r.Length == 0) return 0; var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b.size.magnitude; }

        public static string Decorate(string scenePath)
        {
            var crystal = CrystalTemplate();
            var scene = EditorSceneManager.OpenScene(scenePath);
            string key = Path.GetFileNameWithoutExtension(scenePath);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Decoración")) Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            var colliders = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c => !c.isTrigger && c.enabled).ToArray();
            if (colliders.Length == 0) return key + ": sin suelo";
            var world = colliders[0].bounds; foreach (var c in colliders) world.Encapsulate(c.bounds);

            var avoid = Avoid();

            // Candidatos: suelo con una pared justo detrás (+z) y 2,5 m de suelo libre delante.
            var rng = new System.Random(key.GetHashCode()); var placed = new List<Vector3>(); var root = new GameObject("Decoración");
            int count = 0; var kinds = new Dictionary<string, int>();
            for (float x = world.min.x + .8f; x <= world.max.x - .8f; x += .5f)
                for (float z = world.max.z - .5f; z >= world.min.z + 2.5f; z -= .5f)
                {
                    if (!Physics.Raycast(new Vector3(x, world.max.y + 1, z), Vector3.down, out var hit, world.size.y + 3, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < .9f) continue;
                    var p = hit.point;
                    // Pared detrás (+z) o, si no hay pared, borde de fondo de una plataforma (N4: detrás solo hay vacío).
                    bool hasWall = Physics.Raycast(p + Vector3.up * .6f, Vector3.forward, out var wall, .9f, ~0, QueryTriggerInteraction.Ignore) && wall.normal.z <= -.7f;
                    bool backEdge = !hasWall && !Physics.Raycast(p + Vector3.up * .5f + Vector3.forward * .9f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
                    if (!hasWall && !backEdge) continue;
                    if (!hasWall) wall.point = p + Vector3.forward * .55f;
                    if (!Physics.Raycast(p + Vector3.up * .5f + Vector3.back * 2.5f, Vector3.down, out var front, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(front.point.y - p.y) > .1f) continue;
                    if (Physics.Raycast(p + Vector3.up * .5f, Vector3.back, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (avoid.Any(a => Vector3.Distance(Flat(a.p), Flat(p)) < a.r && Mathf.Abs(a.p.y - p.y) < 2.5f)) continue;
                    if (placed.Any(q => Vector3.Distance(q, p) < 2.4f)) continue;
                    float wallHeight = WallHeight(p, wall.point.z);
                    // Suelo libre delante (hacia la cámara) hasta 8 m: en salas estrechas (pasillos) nada grande ni sólido.
                    float free = 0; for (float d = .5f; d <= 8f; d += .5f) { if (!Physics.Raycast(p + Vector3.up * .5f + Vector3.back * d, Vector3.down, out var fl, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(fl.point.y - p.y) > .1f || Physics.Raycast(p + Vector3.up * .5f, Vector3.back, d, ~0, QueryTriggerInteraction.Ignore)) break; free = d; }
                    if (hasWall && wallHeight < 2f) continue; // contra bordes bajos o escalones no: estorbarían el paso
                    if (!hasWall) wallHeight = 0; // en el borde: solo rocas, cristales y cajas
                    var go = Place(rng, p, wall.point.z, wallHeight, free, crystal, root.transform, out string kind);
                    if (!go) continue;
                    placed.Add(p); count++; kinds.TryGetValue(kind, out int k); kinds[kind] = k + 1;
                    break; // una decoración por columna x (la más al fondo)
                }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return key + ": " + count + " decoraciones (" + string.Join(", ", kinds.Select(kv => kv.Key + " " + kv.Value)) + ")";
        }

        /// <summary>Puntos a evitar: puertas, personajes, enemigos, mecanismos, ofrendas y vías.</summary>
        static List<(Vector3 p, float r)> Avoid()
        {
            var avoid = new List<(Vector3 p, float r)>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (!mb) continue; var n = mb.GetType().Name;
                if (n.Contains("Door") || n.Contains("Lever") || n.Contains("Button") || n.Contains("Gate") || n.Contains("Cart") || n.Contains("Altar") || n.Contains("Checkpoint") || n.Contains("Switch") || n.Contains("Turntable") || n.Contains("Bridge") || n.Contains("Trap") || n.Contains("Plate"))
                    avoid.Add((mb.transform.position, 2.6f));
                else if (n.Contains("Enemy") || n.Contains("NPC") || n.Contains("StoryPoint") || n.Contains("DialoguePoint") || n.Contains("Investigation") || n.Contains("Rig") || n.Contains("Hangzzer") || n.Contains("Gasplode") || n.Contains("Lighmet") || n.Contains("Drilly"))
                    avoid.Add((mb.transform.position, 2.4f));
                else if (n.Contains("Offering") || n.Contains("Loot") || n.Contains("Treasure") || n.Contains("Pickup") || n.Contains("Crystal") || n.Contains("Breakable") || n.Contains("Rockfall") || n.Contains("Sign"))
                    avoid.Add((mb.transform.position, 2f));
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name.StartsWith("Riel") || t.name.StartsWith("Rail") || t.name.StartsWith("Vía") || t.name.Contains("Track")) { var r = t.GetComponentsInChildren<Renderer>(); if (r.Length == 0) continue; var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); for (float x = b.min.x; x <= b.max.x; x += 1f) for (float z = b.min.z; z <= b.max.z; z += 1f) avoid.Add((new Vector3(x, b.center.y, z), 1.4f)); }

            return avoid;
        }

        /// <summary>
        /// 18 nov (diseñador, N04S01): decoración extra en suelos abiertos, contra paredes laterales, barandas y bordes en
        /// cualquier dirección (no solo al fondo). Solo piezas pequeñas (rocas, cristales y cajas), sin colisión, y con 2,5 m
        /// de paso libre del otro lado. Se suma a la decoración que ya hay.
        /// </summary>
        public static string DecorateExtra(string scenePath, float spacing = 2.6f)
        {
            var crystal = CrystalTemplate();
            var scene = EditorSceneManager.OpenScene(scenePath); string key = Path.GetFileNameWithoutExtension(scenePath);
            Physics.SyncTransforms();
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Decoración") ?? new GameObject("Decoración");
            var colliders = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c => !c.isTrigger && c.enabled).ToArray();
            var world = colliders[0].bounds; foreach (var c in colliders) world.Encapsulate(c.bounds);
            var avoid = Avoid(); var placed = root.GetComponentsInChildren<Transform>().Where(t => t.parent == root.transform).Select(t => t.position).ToList();
            var rng = new System.Random(key.GetHashCode() ^ 0x5eed); int count = 0;
            var dirs = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
            for (float x = world.min.x + .8f; x <= world.max.x - .8f; x += .5f)
                for (float z = world.min.z + .8f; z <= world.max.z - .8f; z += .5f)
                {
                    if (!Physics.Raycast(new Vector3(x, world.max.y + 1, z), Vector3.down, out var hit, world.size.y + 3, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .9f) continue;
                    var p = hit.point;
                    if (avoid.Any(a => Vector3.Distance(Flat(a.p), Flat(p)) < a.r && Mathf.Abs(a.p.y - p.y) < 2.5f)) continue;
                    if (placed.Any(q => Vector3.Distance(q, p) < spacing)) continue;
                    foreach (var d in dirs)
                    {
                        bool blocked = Physics.Raycast(p + Vector3.up * .4f, d, .7f, ~0, QueryTriggerInteraction.Ignore);
                        bool edge = !blocked && !Physics.Raycast(p + Vector3.up * .5f + d * .7f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                        if (!blocked && !edge) continue;
                        // Paso libre del otro lado (2,5 m de suelo a la misma altura).
                        bool clear = true; for (float k = .5f; k <= 2.5f && clear; k += .5f) clear = Physics.Raycast(p + Vector3.up * .5f - d * k, Vector3.down, out var fl, 1.2f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(fl.point.y - p.y) < .1f && !Physics.Raycast(p + Vector3.up * .5f, -d, k, ~0, QueryTriggerInteraction.Ignore);
                        if (!clear) continue;
                        double roll = rng.NextDouble(); GameObject go; string kind;
                        var at = p + d * .25f;
                        if (roll < .5) { kind = "Roca"; go = Model("Rock_" + "ABC"[rng.Next(3)], at, .4f + (float)rng.NextDouble() * .5f, rng.Next(360)); var st = AssetDatabase.LoadAssetAtPath<Material>("Assets/Afterglow/Environment/Modelado/" + (rng.Next(2) == 0 ? "Slate" : "SlateLight") + ".mat"); if (go && st) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => st).ToArray(); }
                        else if (roll < .8 && crystal) { kind = "Cristal"; go = (GameObject)PrefabUtility.InstantiatePrefab(crystal); go.transform.position = at; go.transform.rotation = Quaternion.Euler(0, rng.Next(360), 0); go.transform.localScale = Vector3.one * (.5f + (float)rng.NextDouble() * .4f); }
                        else { kind = "Caja"; go = Model("CajaHerramientas", at, .7f, rng.Next(360)); }
                        if (!go) break;
                        go.name = kind; go.transform.SetParent(root.transform, true); placed.Add(p); count++;
                        break;
                    }
                }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return key + ": " + count + " decoraciones más";
        }

        static float WallHeight(Vector3 p, float wallZ)
        {
            float h = 0; for (float y = .5f; y < 8; y += .5f) { if (Physics.Raycast(new Vector3(p.x, p.y + y, wallZ - .3f), Vector3.forward, .8f, ~0, QueryTriggerInteraction.Ignore)) h = y; else break; }
            return h;
        }

        static GameObject Place(System.Random rng, Vector3 p, float wallZ, float wallHeight, float free, GameObject crystal, Transform root, out string kind)
        {
            double roll = rng.NextDouble(); GameObject go = null; kind = "";
            var basePos = new Vector3(p.x, p.y, Mathf.Min(p.z, wallZ - .45f));
            if (roll < .34)
            {
                kind = "Roca"; go = Model("Rock_" + "ABC"[rng.Next(3)], basePos, .5f + (float)rng.NextDouble() * .7f, rng.Next(360));
                // Las rocas sueltas no traen textura propia: usan la piedra de la mina.
                var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Afterglow/Environment/Modelado/" + (rng.Next(2) == 0 ? "Slate" : "SlateLight") + ".mat");
                if (go && stone) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => stone).ToArray();
            }
            else if (roll < .58 && crystal) { kind = "Cristal"; go = (GameObject)PrefabUtility.InstantiatePrefab(crystal); go.transform.position = basePos; go.transform.rotation = Quaternion.Euler(0, rng.Next(-25, 25), 0); float s = .6f + (float)rng.NextDouble() * .5f; go.transform.localScale = Vector3.one * s; }
            else if (roll < .72 && wallHeight >= 3) { kind = "Puntal"; go = Model("TimberSupport", new Vector3(p.x, p.y, wallZ - .35f), 0, 0, Mathf.Min(3.2f, wallHeight)); }
            else if (wallHeight <= 0 && roll < .95) { kind = "Roca"; go = Model("Rock_" + "ABC"[rng.Next(3)], basePos, .45f + (float)rng.NextDouble() * .5f, rng.Next(360)); var st = AssetDatabase.LoadAssetAtPath<Material>("Assets/Afterglow/Environment/Modelado/Slate.mat"); if (go && st) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => st).ToArray(); }
            else if (roll < .85) { kind = "Caja"; go = Model("CajaHerramientas", basePos, .8f, rng.Next(-20, 20)); }
            else if (roll < .95 && free >= 4) { kind = "Rieles sueltos"; go = Model("RailModule", basePos, 1.6f, 90 + rng.Next(-12, 12)); }
            else if (wallHeight > 0 && free >= 4) { kind = "Vagoneta"; go = Model("VagonetaVacia", basePos, 1.45f, rng.Next(-10, 10)); }
            else { kind = "Caja"; go = Model("CajaHerramientas", basePos, .8f, rng.Next(-20, 20)); }
            if (!go) { kind = ""; return null; }
            // Modelos sin textura propia (salían blancos): puntal de roble y rieles de hierro, como los de los niveles.
            string own = kind == "Puntal" ? "Oak" : kind == "Rieles sueltos" ? "Iron" : null;
            if (own != null) { var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Afterglow/Environment/Modelado/" + own + ".mat"); if (m) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => m).ToArray(); }
            go.name = kind; go.transform.SetParent(root, true);
            { var gbx = Bounds(go); if (wallHeight > 0) go.transform.position += Vector3.forward * (wallZ - .05f - gbx.max.z); }
            // En el borde de fondo de una plataforma (sin pared) no llevan colisión: podría estar el salto a la siguiente.
            // 18 nov: la decoración no lleva colisión (es solo ambientación; nunca debe cortar un camino ni un salto).
            if (false)
            {
                var b = Bounds(go); var box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center); var ls = go.transform.lossyScale; box.size = new Vector3(b.size.x / Mathf.Abs(ls.x), b.size.y / Mathf.Abs(ls.y), b.size.z / Mathf.Abs(ls.z));
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Model(string name, Vector3 at, float width, float yaw, float height = 0)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx"); if (!src) return null;
            return M01Models.Place(name, null, at, width, height, yaw);
        }

        static Bounds Bounds(GameObject go) { var r = go.GetComponentsInChildren<Renderer>(); var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b; }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
