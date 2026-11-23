using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// 23 nov 2026 (diseñador): PerforAudora nueva, con dos brazos y una broca pequeña en cada uno.
    /// El FBX sale de <c>PerforAudoraNueva.glb</c> preparado en Blender: broca principal hacia +X, y cuatro piezas
    /// (Cuerpo, Punta, BrocaIzq, BrocaDer) con el pivote de cada broca en el centro de su base.
    /// Se cambia el modelo en el sitio dentro de N06S02 (sin reconstruir la escena): largo 7 m (respuesta del diseñador),
    /// las tres brocas giran como la punta y las tres hacen daño.
    /// </summary>
    public static class M01PerforAudoraV2
    {
        public const string Folder = "Assets/Bosses/Mundo 1 - PerforAudora/V2/";
        public const string Fbx = Folder + "PerforAudora_V2.fbx";
        public const string MaterialPath = "Assets/Afterglow/Environment/Modelado/PerforAudora_V2.mat";
        public const float Length = 7f;

        public static string Install(string scenePath = "Assets/Afterglow/Scenes/M01/Nivel6/N06S02.unity")
        {
            Configure();
            var mat = Material();
            var scene = EditorSceneManager.OpenScene(scenePath);
            var drill = Object.FindAnyObjectByType<M01BossDrill>();
            if (!drill) return "sin M01BossDrill";
            var root = drill.transform;
            // Quitar el modelo anterior (queda en el historial de git) y los colisionadores de brazos de una instalación previa.
            if (drill.model) Object.DestroyImmediate(drill.model.gameObject);
            foreach (var t in root.Cast<Transform>().ToList()) if (t.name.StartsWith("Colisión broca") || t.name == "PerforAudora_V2") Object.DestroyImmediate(t.gameObject);

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "PerforAudora_V2"; model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            Transform Part(string n) => model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            var body = Part("Cuerpo"); var tip = Part("Punta"); var left = Part("BrocaIzq"); var right = Part("BrocaDer");
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = mat;

            // Orientación: la broca principal mira hacia delante del taladro (+Z de la raíz) y los brazos quedan a los lados.
            var c0 = Center(model);
            var fwd = Apex(tip) - c0; fwd.y = 0;
            model.transform.rotation = Quaternion.FromToRotation(fwd.normalized, root.forward) * model.transform.rotation;
            // Escala: largo total 7 m a lo largo del eje del taladro.
            var b = LocalBounds(root, model); float scale = Length / b.size.z; model.transform.localScale = Vector3.one * scale;
            b = LocalBounds(root, model);
            model.transform.localPosition += new Vector3(-b.center.x, -b.min.y + .05f, -b.center.z);
            b = LocalBounds(root, model);

            // Zonas de juego en metros desde el pivote (espacio de la raíz: z a lo largo, x de lado).
            var bb = LocalBounds(root, body.gameObject, false); var bt = LocalBounds(root, tip.gameObject, false);
            var bl = LocalBounds(root, left.gameObject, false); var br = LocalBounds(root, right.gameObject, false);
            drill.frontReach = b.max.z; drill.backReach = -b.min.z;
            // Medio ancho del cuerpo: el anillo de la broca principal, el diámetro mayor del cilindro (los tubos de los brazos no cuentan).
            drill.halfWidth = Mathf.Max(Mathf.Abs(bt.min.x), Mathf.Abs(bt.max.x));
            drill.hurtLength = b.max.z - bt.min.z + .3f; // la punta entera y su anillo
            drill.armBack = Mathf.Min(bl.min.z, br.min.z); drill.armFront = Mathf.Max(bl.max.z, br.max.z);
            drill.armInner = Mathf.Min(Mathf.Min(Mathf.Abs(bl.min.x), Mathf.Abs(bl.max.x)), Mathf.Min(Mathf.Abs(br.min.x), Mathf.Abs(br.max.x)));
            drill.armOuter = Mathf.Max(Mathf.Max(Mathf.Abs(bl.min.x), Mathf.Abs(bl.max.x)), Mathf.Max(Mathf.Abs(br.min.x), Mathf.Abs(br.max.x)));

            drill.model = model.transform;
            drill.tip = tip; drill.tipAxis = Axis(tip);
            drill.armTips = new[] { left, right }; drill.armAxes = new[] { Axis(left), Axis(right) };

            // Colisiones: el cuerpo (caja de la raíz) y una caja por broca de brazo, fuera de las piezas que giran.
            var box = root.GetComponent<BoxCollider>() ?? root.gameObject.AddComponent<BoxCollider>();
            var core = bb; core.Encapsulate(bt);
            box.center = new Vector3(0, core.center.y, core.center.z); box.size = new Vector3(drill.halfWidth * 2 * .92f, core.size.y * .9f, core.size.z * .95f);
            foreach (var (part, n) in new[] { (bl, "Colisión broca izquierda"), (br, "Colisión broca derecha") })
            {
                var go = new GameObject(n); go.transform.SetParent(root, false);
                var c = go.AddComponent<BoxCollider>(); c.center = part.center; c.size = part.size * .9f;
            }
            // Aviso y resistencias montadas (ocultas desde el 18 nov) al ancho y alto nuevos.
            if (drill.warning) { var w = drill.warning.localScale; w.x = drill.SideWidth * 2; drill.warning.localScale = w; }
            var mounted = root.Find("Resistencias montadas");
            if (mounted) foreach (Transform t in mounted) { var p = t.localPosition; p.y = bb.max.y - .15f; t.localPosition = p; }

            EditorUtility.SetDirty(drill); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"escala {scale:F2} · caja {b.size} · delante {drill.frontReach:F2} detrás {drill.backReach:F2} medio ancho {drill.halfWidth:F2} daño {drill.hurtLength:F2} · brazos z {drill.armBack:F2}..{drill.armFront:F2} x {drill.armInner:F2}..{drill.armOuter:F2} · ejes {drill.tipAxis} {drill.armAxes[0]} {drill.armAxes[1]}";
        }

        static void Configure()
        {
            AssetDatabase.Refresh();
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            bool dirty = false;
            if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();
            var normal = (TextureImporter)AssetImporter.GetAtPath(Folder + "PerforAudora_V2_Normal.png");
            if (normal.textureType != TextureImporterType.NormalMap) { normal.textureType = TextureImporterType.NormalMap; normal.SaveAndReimport(); }
            var ms = (TextureImporter)AssetImporter.GetAtPath(Folder + "PerforAudora_V2_MetalSuavidad.png");
            if (ms.sRGBTexture) { ms.sRGBTexture = false; ms.SaveAndReimport(); }
        }

        static Material Material()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, MaterialPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "PerforAudora_V2_Color.png")); mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "PerforAudora_V2_MetalSuavidad.png")); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "PerforAudora_V2_Normal.png")); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_Smoothness", .8f); mat.SetFloat("_SmoothnessTextureChannel", 0);
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>Eje de giro local de una broca: hacia su vértice más lejano del pivote (la punta).</summary>
        static Vector3 Axis(Transform part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh; Vector3 best = Vector3.right; float d = 0;
            foreach (var v in mesh.vertices) if (v.sqrMagnitude > d) { d = v.sqrMagnitude; best = v; }
            return best.normalized;
        }

        static Vector3 Apex(Transform part) => part.TransformPoint(Axis(part) * part.GetComponent<MeshFilter>().sharedMesh.vertices.Max(v => v.magnitude));

        static Vector3 Center(GameObject go) { var rs = go.GetComponentsInChildren<MeshRenderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); return bb.center; }

        /// <summary>Caja de los vértices de una pieza (y sus hijas, si se pide) en el espacio de «space».</summary>
        static Bounds LocalBounds(Transform space, GameObject go, bool children = true)
        {
            var filters = children ? go.GetComponentsInChildren<MeshFilter>(true) : go.GetComponents<MeshFilter>();
            bool any = false; var bounds = new Bounds();
            foreach (var f in filters)
                foreach (var v in f.sharedMesh.vertices)
                {
                    var p = space.InverseTransformPoint(f.transform.TransformPoint(v));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            return bounds;
        }
    }
}
