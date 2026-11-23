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
            // 23 nov (corrección del diseñador): cada broca gira dentro de un pivote vacío colocado sobre su eje real.
            drill.tip = Pivot(tip); drill.tipAxis = Vector3.right;
            drill.armTips = new[] { Pivot(left), Pivot(right) }; drill.armAxes = new[] { Vector3.right, Vector3.right };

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

        /// <summary>
        /// Corrige los pivotes en una escena ya instalada, sin cambiar el modelo ni su colocación: devuelve cada broca a su
        /// postura de reposo y la mete en un pivote sobre su eje real (ver <see cref="Pivot"/>).
        /// </summary>
        public static string FixPivots(string scenePath = "Assets/Afterglow/Scenes/M01/Nivel6/N06S02.unity")
        {
            var scene = EditorSceneManager.OpenScene(scenePath);
            var drill = Object.FindAnyObjectByType<M01BossDrill>(); if (!drill || !drill.model) return "sin taladro";
            Transform Part(string n) => drill.model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            var log = new System.Text.StringBuilder();
            Transform Fix(string n) { var piv = Pivot(Part(n)); log.Append($"{n}: {lastReport} · "); return piv; }
            drill.tip = Fix("Punta"); drill.tipAxis = Vector3.right;
            drill.armTips = new[] { Fix("BrocaIzq"), Fix("BrocaDer") }; drill.armAxes = new[] { Vector3.right, Vector3.right };
            EditorUtility.SetDirty(drill); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return log.ToString();
        }

        static string lastReport, profile; static float silhouette;

        /// <summary>
        /// Pivote de giro de una broca (corrección del diseñador, 23 nov). El modelo trae cada broca con anillos que no son
        /// coaxiales (el collar está inclinado) y su origen fuera del eje, así que al girarla se separaba y orbitaba.
        /// 1. La punta real es el vértice más adelantado (hacia donde mira el taladro).
        /// 2. Se ajusta un cono con vértice en la punta: dirección y apertura que mejor explican los vértices (r = k·t),
        ///    descartando en cada pasada los que no encajan (anillos y collar). Sin suponer X, Y ni Z.
        /// 3. Los triángulos dentro del cono forman la malla que gira; el resto (anillos, collar) queda fijo con el brazo.
        ///    No se mueve ningún vértice: solo se reparten los triángulos en dos mallas.
        /// 4. Un objeto vacío «Pivote de …» en el centro de la base, con su X sobre el eje, lleva la malla que gira.
        /// </summary>
        static Transform Pivot(Transform part)
        {
            // Deshacer una corrección anterior.
            var parent = part.parent;
            if (parent.name.StartsWith("Pivote de ")) { part.SetParent(parent.parent, true); Object.DestroyImmediate(parent.gameObject); parent = part.parent; }
            var oldPivot = parent.Find("Pivote de " + part.name); if (oldPivot) Object.DestroyImmediate(oldPivot.gameObject);
            var original = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().First(m => m.name == part.name);
            var filter = part.GetComponent<MeshFilter>(); filter.sharedMesh = original;
            var forward = parent.InverseTransformDirection(part.GetComponentInParent<M01BossDrill>().transform.forward).normalized;

            var v = original.vertices; var tris = original.triangles;
            var P = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) P[i] = parent.InverseTransformPoint(part.TransformPoint(v[i]));
            Vector3 apex = P[0]; foreach (var q in P) if (Vector3.Dot(q, forward) > Vector3.Dot(apex, forward)) apex = q;
            // Primer ajuste solo con la mitad delantera (el cono): los anillos de la base tienen más vértices y lo desviaban.
            float extent = 0; foreach (var q in P) extent = Mathf.Max(extent, Vector3.Dot(apex - q, forward));
            var inlier = new bool[P.Length]; for (int i = 0; i < P.Length; i++) inlier[i] = Vector3.Dot(apex - P[i], forward) < extent * .5f;
            Vector3 d = -forward; float k = .5f, len = 0, fullLen = 0; bool collar = false;
            float Score(Vector3 dir, out float kk)
            {
                double rt = 0, tt = 0, rr = 0;
                for (int i = 0; i < P.Length; i++) { if (!inlier[i]) continue; var r = P[i] - apex; float t = Vector3.Dot(r, dir); if (t <= 0) continue; float rad = (r - dir * t).magnitude; rt += rad * t; tt += t * t; rr += rad * rad; }
                kk = tt > 0 ? (float)(rt / tt) : 0; return (float)(rr - rt * rt / System.Math.Max(tt, 1e-12));
            }
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 best = d; float bestScore = Score(d, out k);
                foreach (var (range, step) in new[] { (pass == 0 ? 40f : 6f, pass == 0 ? 2f : .5f), (2.5f, .2f), (.25f, .02f) })
                {
                    var center = best; var u = Vector3.Cross(center, Mathf.Abs(center.y) < .9f ? Vector3.up : Vector3.right).normalized; var w = Vector3.Cross(center, u);
                    for (float a = -range; a <= range + 1e-4f; a += step)
                        for (float c = -range; c <= range + 1e-4f; c += step)
                        {
                            var dd = (Quaternion.AngleAxis(a, u) * Quaternion.AngleAxis(c, w) * center).normalized;
                            float sc = Score(dd, out _); if (sc < bestScore) { bestScore = sc; best = dd; }
                        }
                }
                d = best; Score(d, out k);
                // Residuo de cada vértice al cono; se quedan los que encajan (en el último paso se fija el largo del cono).
                var res = new float[P.Length]; var list = new System.Collections.Generic.List<float>();
                for (int i = 0; i < P.Length; i++) { var r = P[i] - apex; float t = Vector3.Dot(r, d); res[i] = t < 0 ? 99 : Mathf.Abs((r - d * t).magnitude - k * t); if (inlier[i]) list.Add(res[i]); }
                list.Sort(); float cut = Mathf.Max(list[(int)(list.Count * .7f)] * 2.5f, .004f);
                for (int i = 0; i < P.Length; i++) inlier[i] = res[i] < cut;
            }
            len = 0; for (int i = 0; i < P.Length; i++) if (inlier[i]) len = Mathf.Max(len, Vector3.Dot(P[i] - apex, d));
            // El cono que gira termina donde empieza el collar: el primer corte (pasado el 30 %) en el que algo sobresale del cono.
            {
                const int nb = 40; var maxR = new float[nb];
                foreach (var q in P) { var r = q - apex; float t = Vector3.Dot(r, d); if (t < 0 || t > len) continue; int b = Mathf.Min(nb - 1, (int)(t / len * nb)); maxR[b] = Mathf.Max(maxR[b], (r - d * t).magnitude); }
                fullLen = len; var prof = new System.Text.StringBuilder(); for (int b = 0; b < nb; b += 4) prof.Append(((maxR[b] - k * (b + 1f) / nb * len) * 1000).ToString("F0") + " ");
                profile = prof.ToString(); float before = len;
                for (int b = (int)(nb * .3f); b < nb; b++) { float tb = (b + 1f) / nb * len; if (maxR[b] > k * tb + .012f) { len = (float)b / nb * len; break; } }
                profile += $"· largo {before:F3} → {len:F3}"; collar = len < before;
            }
            // Reparto de triángulos: dentro del cono (con margen) y no más allá de su base → gira.
            // Sin collar dentro de la pieza (la broca grande), gira la pieza entera.
            float margin = .012f; var spin = new System.Collections.Generic.List<int>(); var fixedTris = new System.Collections.Generic.List<int>();
            // Gira todo lo que está delante del collar y no sobresale del cono (incluidas las caras interiores y las espirales):
            // si quedaran triángulos del cono fijos, al girar se verían huecos.
            // Detrás del inicio del collar, el cono sigue girando hasta su base, pero solo lo que no sobresale de él (el collar no).
            bool Inside(Vector3 q) { var r = q - apex; float t = Vector3.Dot(r, d); float rad = (r - d * t).magnitude; return t >= -.004f && (t <= len + .004f ? rad <= k * Mathf.Max(t, 0) + .03f : t <= fullLen + .004f && rad <= k * t + .005f); }
            for (int i = 0; i < tris.Length; i += 3)
                if (!collar || (Inside(P[tris[i]]) && Inside(P[tris[i + 1]]) && Inside(P[tris[i + 2]]))) spin.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                else fixedTris.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            Mesh Sub(System.Collections.Generic.List<int> ids, string name)
            {
                // Malla compacta: solo los vértices que usan sus triángulos (si no, la caja incluiría los de la otra parte).
                var map = new System.Collections.Generic.Dictionary<int, int>(); var keep = new System.Collections.Generic.List<int>();
                var idx = new int[ids.Count]; for (int i = 0; i < ids.Count; i++) { if (!map.TryGetValue(ids[i], out int ni)) { ni = keep.Count; map[ids[i]] = ni; keep.Add(ids[i]); } idx[i] = ni; }
                T[] Pick<T>(T[] src) => src == null || src.Length != original.vertexCount ? null : keep.Select(i => src[i]).ToArray();
                var m = new Mesh { name = name, indexFormat = keep.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.vertices = Pick(original.vertices); var nn = Pick(original.normals); if (nn != null) m.normals = nn; var tt = Pick(original.tangents); if (tt != null) m.tangents = tt;
                var uv0 = Pick(original.uv); if (uv0 != null) m.uv = uv0; var uv1 = Pick(original.uv2); if (uv1 != null) m.uv2 = uv1; var cc = Pick(original.colors); if (cc != null) m.colors = cc;
                m.SetTriangles(idx, 0); m.RecalculateBounds();
                string dir = "Assets/Afterglow/Environment/Modelado/Nivel6/"; System.IO.Directory.CreateDirectory(dir);
                string path = dir + name + ".asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); return m;
            }
            // Afinado final sin pasar por la punta (su vértice más adelantado está en un lado de la bolita): la recta que une
            // los centros de los cortes de la propia malla que gira, que es un cuerpo de revolución.
            var axisPoint = apex; var coneDir = d;
            {
                // Solo la parte regular del cono (15–85 % del largo): ni la bolita de la punta ni la solapa de la base.
                var sp = new System.Collections.Generic.HashSet<int>(spin); var Q0 = sp.Select(i => P[i]).ToArray();
                float qa = float.MaxValue, qb = float.MinValue; foreach (var q in Q0) { float t = Vector3.Dot(q - apex, d); qa = Mathf.Min(qa, t); qb = Mathf.Max(qb, t); }
                float lim = Mathf.Min(qb, len); var Q = Q0.Where(q => { float t = (Vector3.Dot(q - apex, d) - qa) / (lim - qa); return t > .15f && t < .85f; }).ToArray();
                for (int it = 0; it < 6; it++)
                {
                    var u = Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right).normalized; var w = Vector3.Cross(d, u);
                    float t0 = float.MaxValue, t1 = float.MinValue; foreach (var q in Q) { float t = Vector3.Dot(q - axisPoint, d); t0 = Mathf.Min(t0, t); t1 = Mathf.Max(t1, t); }
                    const int nb = 16; var lo = new Vector2[nb]; var hi = new Vector2[nb]; var n = new int[nb];
                    for (int b2 = 0; b2 < nb; b2++) { lo[b2] = Vector2.one * float.MaxValue; hi[b2] = Vector2.one * float.MinValue; }
                    foreach (var q in Q) { var r = q - axisPoint; float t = Vector3.Dot(r, d); int b2 = Mathf.Clamp((int)((t - t0) / (t1 - t0) * nb), 0, nb - 1); var uv = new Vector2(Vector3.Dot(r, u), Vector3.Dot(r, w)); lo[b2] = Vector2.Min(lo[b2], uv); hi[b2] = Vector2.Max(hi[b2], uv); n[b2]++; }
                    var pts = new System.Collections.Generic.List<Vector3>();
                    for (int b2 = 2; b2 < nb - 1; b2++) if (n[b2] > 40) { var m = (lo[b2] + hi[b2]) / 2; float t = t0 + (b2 + .5f) * (t1 - t0) / nb; pts.Add(axisPoint + d * t + u * m.x + w * m.y); }
                    if (pts.Count < 4) break;
                    var pc = Vector3.zero; foreach (var q in pts) pc += q; pc /= pts.Count;
                    var nd = d; for (int kk = 0; kk < 30; kk++) { var acc = Vector3.zero; foreach (var q in pts) { var r = q - pc; acc += r * Vector3.Dot(r, nd); } if (acc.sqrMagnitude < 1e-14f) break; nd = acc.normalized; }
                    if (Vector3.Dot(nd, d) < 0) nd = -nd; d = nd; axisPoint = pc;
                }
            }
            // Ajuste fino sobre lo que se ve: la silueta lateral de la broca no debe cambiar al girarla 90°, 180° y 270°.
            // Se proyectan los vértices de la malla que gira sobre un plano que contiene el eje y se cuentan las celdas que
            // cambian; se prueban la recta del cono y la de los cortes, y se mejora la mejor por descenso de coordenadas.
            {
                var Q = new System.Collections.Generic.HashSet<int>(spin).Select(i => P[i]).ToArray();
                float size = 0; foreach (var q in Q) size = Mathf.Max(size, (q - apex).magnitude);
                float Change(Vector3 pt, Vector3 dir)
                {
                    var u = Vector3.Cross(dir, Mathf.Abs(dir.y) < .9f ? Vector3.up : Vector3.right).normalized; const int G = 90; float cell = size * 2.2f / G;
                    var grids = new bool[4][];
                    for (int a = 0; a < 4; a++)
                    {
                        var g = new bool[G * G]; var rot = Quaternion.AngleAxis(a * 90, dir);
                        foreach (var q in Q) { var r = rot * (q - pt); int x = (int)(Vector3.Dot(r, dir) / cell + G / 2), y = (int)(Vector3.Dot(r, u) / cell + G / 2); if (x >= 0 && x < G && y >= 0 && y < G) g[x * G + y] = true; }
                        grids[a] = g;
                    }
                    int diff = 0, area = 0; for (int i = 0; i < G * G; i++) { if (grids[0][i]) area++; for (int a = 1; a < 4; a++) if (grids[0][i] != grids[a][i]) diff++; }
                    return diff / (3f * Mathf.Max(1, area));
                }
                var cands = new[] { (apex, coneDir), (axisPoint, d) };
                float bestS = float.MaxValue; foreach (var cnd in cands) { float sc = Change(cnd.Item1, cnd.Item2); if (sc < bestS) { bestS = sc; axisPoint = cnd.Item1; d = cnd.Item2; } }
                foreach (var (ang, off) in new[] { (2f, size * .02f), (.6f, size * .006f), (.2f, size * .002f) })
                    for (int rep = 0; rep < 8; rep++)
                    {
                        bool improved = false; var u = Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right).normalized; var w = Vector3.Cross(d, u);
                        foreach (var cand in new[] { (Quaternion.AngleAxis(ang, u) * d, axisPoint), (Quaternion.AngleAxis(-ang, u) * d, axisPoint), (Quaternion.AngleAxis(ang, w) * d, axisPoint), (Quaternion.AngleAxis(-ang, w) * d, axisPoint), (d, axisPoint + u * off), (d, axisPoint - u * off), (d, axisPoint + w * off), (d, axisPoint - w * off) })
                        { float sc = Change(cand.Item2, cand.Item1.normalized); if (sc < bestS - 1e-4f) { bestS = sc; d = cand.Item1.normalized; axisPoint = cand.Item2; improved = true; } }
                        if (!improved) break;
                    }
                silhouette = bestS;
            }
            float tBase = float.MinValue; foreach (var i in spin) tBase = Mathf.Max(tBase, Vector3.Dot(P[i] - axisPoint, d));
            // Pivote en el centro de la base del cono, con X a lo largo del eje (de la base a la punta).
            var pivot = new GameObject("Pivote de " + part.name).transform; pivot.SetParent(parent, false);
            pivot.localPosition = axisPoint + d * tBase; pivot.localRotation = Quaternion.FromToRotation(Vector3.right, -d); pivot.localScale = Vector3.one;
            pivot.SetSiblingIndex(part.GetSiblingIndex() + 1);
            var spinner = new GameObject(part.name + " (gira)", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            spinner.SetParent(part.parent, false); spinner.localPosition = part.localPosition; spinner.localRotation = part.localRotation; spinner.localScale = part.localScale;
            spinner.GetComponent<MeshFilter>().sharedMesh = Sub(spin, "PerforAudora_V2_" + part.name + "_gira");
            spinner.GetComponent<MeshRenderer>().sharedMaterial = part.GetComponent<MeshRenderer>().sharedMaterial;
            spinner.SetParent(pivot, true);
            if (fixedTris.Count > 0) filter.sharedMesh = Sub(fixedTris, "PerforAudora_V2_" + part.name + "_fija"); else part.gameObject.SetActive(false);
            // Comprobación: al girar el pivote, la broca no se mueve (centro de su caja) y la punta sigue en su sitio.
            var r0 = pivot.localRotation; var spinMesh = spinner.GetComponent<MeshFilter>().sharedMesh; var sv = spinMesh.vertices;
            Vector3 Centroid() { var acc = Vector3.zero; foreach (var q in sv) acc += spinner.TransformPoint(q); return acc / sv.Length; }
            var c0 = Centroid(); float moved = 0;
            var apexW = parent.TransformPoint(apex); float apexMoved = 0;
            for (int s2 = 1; s2 < 8; s2++)
            {
                pivot.localRotation = r0 * Quaternion.AngleAxis(s2 * 45, Vector3.right); moved = Mathf.Max(moved, (Centroid() - c0).magnitude);
                apexMoved = Mathf.Max(apexMoved, (pivot.TransformPoint(Vector3.right * Vector3.Distance(apex, apex + d * len) / 1) - apexW).magnitude);
            }
            pivot.localRotation = r0;
            int nIn = 0; foreach (var b in inlier) if (b) nIn++;
            lastReport = $"eje {(-d).ToString("F3")} · apertura {Mathf.Atan(k) * Mathf.Rad2Deg:F1}° · gira {spin.Count / 3} triángulos, fijos {fixedTris.Count / 3} · la silueta cambia {silhouette * 100:F1} % al girar · el centro se mueve {moved:F3} m";
            return pivot;
        }

        /// <summary>Autovalores y autovectores (columnas) de una matriz simétrica 3×3 (método de Jacobi).</summary>
        static void Jacobi(double[,] a, out double[] vals, out double[,] v)
        {
            v = new double[3, 3]; for (int i = 0; i < 3; i++) v[i, i] = 1;
            var m = (double[,])a.Clone();
            for (int sweep = 0; sweep < 50; sweep++)
                for (int p = 0; p < 2; p++) for (int q = p + 1; q < 3; q++)
                {
                    if (System.Math.Abs(m[p, q]) < 1e-15) continue;
                    double th = .5 * System.Math.Atan2(2 * m[p, q], m[q, q] - m[p, p]), cs = System.Math.Cos(th), sn = System.Math.Sin(th);
                    for (int k = 0; k < 3; k++) { double mkp = m[k, p], mkq = m[k, q]; m[k, p] = cs * mkp - sn * mkq; m[k, q] = sn * mkp + cs * mkq; }
                    for (int k = 0; k < 3; k++) { double mpk = m[p, k], mqk = m[q, k]; m[p, k] = cs * mpk - sn * mqk; m[q, k] = sn * mpk + cs * mqk; }
                    for (int k = 0; k < 3; k++) { double vkp = v[k, p], vkq = v[k, q]; v[k, p] = cs * vkp - sn * vkq; v[k, q] = sn * vkp + cs * vkq; }
                }
            vals = new[] { m[0, 0], m[1, 1], m[2, 2] };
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
