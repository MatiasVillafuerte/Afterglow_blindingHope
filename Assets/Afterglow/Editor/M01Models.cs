using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// 11 nov: modelos 3D del diseñador (Assets/Afterglow/Environment/M01Art/Models): AltarTio, VagonetaVacia, VagonetaLlena,
    /// CajaHerramientas y CascoPerdido. Usa la malla del FBX con las texturas que trae su GLB (Tools/Art/Extraer_Texturas_GLB.py)
    /// en un material URP Lit, y los coloca con el tamaño de los objetos provisionales (el altar, una cabeza más alto que el jugador).
    /// M01LevelBuilder lo usa al montar N2–N6; PatchScenes ajusta N1 y la arena sin reconstruir las escenas aprobadas.
    /// </summary>
    public static class M01Models
    {
        const string Models = "Assets/Afterglow/Environment/M01Art/Models/";
        const string Textures = "Assets/Afterglow/Environment/M01Art/Textures/";
        const string Materials = "Assets/Afterglow/Environment/M01Art/Materials/";
        /// <summary>Altura del altar: el jugador mide 1,9 m; una cabeza más ≈ 2,25 m (N1 y arena).</summary>
        public const float AltarHeight = 2.25f;

        static Texture2D Tex(string path, bool normal, bool linear)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); if (!imp) return null;
            bool change = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; change = true; }
            if (linear && imp.sRGBTexture) { imp.sRGBTexture = false; change = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; change = true; }
            if (change) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Material MaterialFor(string name)
        {
            Directory.CreateDirectory(Materials);
            string path = Materials + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var b = Tex(Textures + name + "_Base.png", false, false); var n = Tex(Textures + name + "_Normal.png", true, true); var ms = Tex(Textures + name + "_MetalSuavidad.png", false, true);
            if (b) { m.SetTexture("_BaseMap", b); m.SetTexture("_MainTex", b); }
            m.SetColor("_BaseColor", Color.white);
            // Algunos FBX traen la malla espejada (caras invertidas): se dibujan las dos caras para que siempre se vean.
            m.SetFloat("_Cull", 0); m.doubleSidedGI = true;
            if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            if (ms) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1); }
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>
        /// Instancia el modelo bajo «parent», con la base en «basePos» (mundo) y escala uniforme: ancho horizontal mayor =
        /// «width», o altura = «height» si se indica. Devuelve la raíz del modelo.
        /// </summary>
        public static GameObject Place(string name, Transform parent, Vector3 basePos, float width, float height = 0, float yaw = 0)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx"); if (!src) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src); go.name = "Modelo " + name;
            if (parent) go.transform.SetParent(parent, true);
            var mat = MaterialFor(name);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
            go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one;
            var b = Bounds(go);
            float k = height > 0 ? height / Mathf.Max(.01f, b.size.y) : width / Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.z));
            go.transform.localScale = Vector3.one * k / Mathf.Max(.0001f, parent ? parent.lossyScale.x : 1);
            b = Bounds(go);
            go.transform.position += basePos - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        /// <summary>Oculta las figuras provisionales (primitivas) de un objeto sin quitar sus componentes.</summary>
        public static void HideProvisional(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) if (!r.GetComponentInParent<LODGroup>() && !r.transform.name.StartsWith("Modelo ")) r.enabled = false;
        }

        /// <summary>
        /// Quita de las mallas del escenario los triángulos del pedestal provisional del altar (cilindro de «radius» alrededor
        /// de «center», hasta «maxY»). Guarda copias recortadas en Environment/Modelado/Recortes; el FBX original no cambia.
        /// </summary>
        public static int CutAround(Vector3 center, float radius, float maxY, string tag)
        {
            int removed = 0; Directory.CreateDirectory("Assets/Afterglow/Environment/Modelado/Recortes");
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf.sharedMesh || mf.name.StartsWith("Modelo ") || mf.GetComponentInParent<M01CharacterRig>()) continue;
                var r = mf.GetComponent<MeshRenderer>(); if (!r) continue;
                var wb = r.bounds; if (wb.max.y < center.y - .2f || wb.min.y > maxY) continue;
                var c2 = new Vector2(center.x, center.z); var closest = new Vector2(Mathf.Clamp(c2.x, wb.min.x, wb.max.x), Mathf.Clamp(c2.y, wb.min.z, wb.max.z));
                if (Vector2.Distance(c2, closest) > radius) continue;
                var mesh = mf.sharedMesh; var v = mesh.vertices; var tr = mf.transform;
                var copy = Object.Instantiate(mesh); int cut = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s); var keep = new List<int>(tris.Length);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        var p = (tr.TransformPoint(v[tris[i]]) + tr.TransformPoint(v[tris[i + 1]]) + tr.TransformPoint(v[tris[i + 2]])) / 3;
                        bool inside = Vector2.Distance(new Vector2(p.x, p.z), c2) < radius && p.y < maxY && p.y > center.y - .25f;
                        if (inside) { cut++; continue; }
                        keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                    }
                    copy.SetTriangles(keep, s);
                }
                if (cut == 0) { Object.DestroyImmediate(copy); continue; }
                string path = $"Assets/Afterglow/Environment/Modelado/Recortes/{tag}_{mf.name}.asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(copy, path);
                mf.sharedMesh = copy; var col = mf.GetComponent<MeshCollider>(); if (col && col.sharedMesh == mesh) col.sharedMesh = copy;
                EditorUtility.SetDirty(mf); removed += cut;
            }
            return removed;
        }

        /// <summary>N1 (altar y casco) y la arena de N6 (altar), sin reconstruir sus escenas.</summary>
        public static string PatchScenes()
        {
            string r = "";
            // Altar del Tío en N01S01.
            var scene = EditorSceneManager.OpenScene("Assets/Afterglow/Scenes/M01/N01S01.unity");
            var altar = Object.FindAnyObjectByType<M01Altar>();
            if (altar)
            {
                foreach (var old in altar.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Modelo ")).ToArray()) Object.DestroyImmediate(old.gameObject);
                // El suelo bajo el altar, sin chocar con su propia colisión.
                var own = altar.GetComponent<Collider>(); if (own) own.enabled = false;
                var floor = altar.transform.position; if (Physics.Raycast(floor + Vector3.up * .5f, Vector3.down, out var hit, 5, ~0, QueryTriggerInteraction.Ignore)) floor.y = hit.point.y; else floor.y = 0;
                if (own) own.enabled = true;
                r += "N1 recorte " + CutAround(floor, .95f, floor.y + 2.0f, "N01S01_Altar") + " triángulos; ";
                Place("AltarTio", altar.transform, floor, 0, AltarHeight, 180); // de frente a la cámara
                var box = altar.GetComponent<BoxCollider>(); if (box) { box.center = altar.transform.InverseTransformPoint(floor + Vector3.up * AltarHeight / 2); box.size = new Vector3(1.6f, AltarHeight, 1.6f); }
                foreach (var t in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None)) if (t.text.StartsWith("Altar del Tío")) t.transform.position = new Vector3(t.transform.position.x, floor.y + AltarHeight + .45f, t.transform.position.z);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            // Casco perdido (Q02) en N01S04.
            scene = EditorSceneManager.OpenScene("Assets/Afterglow/Scenes/M01/N01S04.unity");
            var helmet = Object.FindObjectsByType<M01QuestObject>(FindObjectsSortMode.None).FirstOrDefault(q => q.name.Contains("Casco"));
            if (helmet)
            {
                foreach (var old in helmet.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Modelo ")).ToArray()) Object.DestroyImmediate(old.gameObject);
                var rend = helmet.GetComponent<Renderer>(); var b = rend.bounds; rend.enabled = false; helmet.transform.localScale = Vector3.one; // sin escala no uniforme: el modelo no se deforma
                Place("CascoPerdido", helmet.transform, new Vector3(b.center.x, b.min.y, b.center.z), .57f);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); r += "casco ok; ";
            }
            EditorSceneManager.OpenScene("Assets/Afterglow/Scenes/M01/M01_MENU.unity");
            return r;
        }
    }
}
