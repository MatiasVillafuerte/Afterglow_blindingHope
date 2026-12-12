using System.IO;
using System.Linq;
using System.Text;
using Afterglow.M01;
using Afterglow.M02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.EditorTools
{
    /// <summary>
    /// 2 dic 2026: crea UNA VEZ la escena nueva del Mundo 2 «M02_LLEGADA» (cueva de llegada tras el viaje). No es un
    /// constructor global: no toca ninguna escena existente. Copia N05S08 (para heredar jugador, cámara, HUD, diálogo, fundido
    /// e iluminación), quita su decorado y su perímetro y monta la cueva con los materiales del Mundo 1. Si la escena ya existe
    /// no hace nada (a partir de ahí se edita a mano, como el resto de escenas).
    /// </summary>
    public static class M02ArrivalSceneBuilder
    {
        const string Plantilla = "Assets/Afterglow/Scenes/M01/Nivel5/N05S08.unity", Destino = "Assets/Afterglow/Scenes/M02/M02_LLEGADA.unity";
        const string Mat = "Assets/Afterglow/Environment/M01Art/Materials/";

        [MenuItem("Afterglow/Mundo 2/Crear la cueva de llegada (solo si no existe)")]
        public static string Crear()
        {
            if (File.Exists(Destino)) return "M02_LLEGADA ya existe: no se toca.";
            var abierta = SceneManager.GetActiveScene(); if (abierta.isDirty) return "La escena abierta tiene cambios sin guardar: no se continúa.";
            string anterior = abierta.path; var log = new StringBuilder();
            Directory.CreateDirectory("Assets/Afterglow/Scenes/M02"); AssetDatabase.Refresh();
            if (!AssetDatabase.CopyAsset(Plantilla, Destino)) return "No se pudo copiar la plantilla.";
            var s = EditorSceneManager.OpenScene(Destino, OpenSceneMode.Single);
            // solo se conservan jugador, cámara, HUD y sala (y luces o volúmenes globales sueltos); el resto del andén se quita,
            // incluidas las instancias de prefab sueltas (rocas, cristales, marcos, vagonetas) y los enemigos de N05S08
            string[] conservar = { "Player(Clone)", "Main Camera(Clone)(Clone)", "HUD(Clone)(Clone)" };
            foreach (var r in s.GetRootGameObjects())
            {
                bool sala = r.GetComponent<M01Expedition>(), global = r.GetComponentsInChildren<Renderer>(true).Length == 0 && (r.GetComponentsInChildren<Light>(true).Length > 0 || r.GetComponentsInChildren<UnityEngine.Rendering.Volume>(true).Length > 0);
                if (System.Array.IndexOf(conservar, r.name) >= 0 || sala || global) continue;
                log.AppendLine("quitado: " + r.name); Object.DestroyImmediate(r);
            }
            var room = Object.FindAnyObjectByType<M01Expedition>();
            if (room) { room.gameObject.name = "Room state M02_LLEGADA"; room.roomId = "M02_LLEGADA"; room.safeArea = true; log.AppendLine("sala: " + string.Join(", ", room.GetComponents<Component>().Select(c => c.GetType().Name))); }

            var raiz = new GameObject("Cueva de llegada · Mundo 2").transform;
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Mat + n + ".mat");
            GameObject Caja(string n, Transform p, Vector3 c, Vector3 t, string mat, bool col = true, bool ver = true, float rotY = 0, float rotZ = 0)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false); g.transform.localPosition = c; g.transform.localScale = t; g.transform.localRotation = Quaternion.Euler(0, rotY, rotZ);
                var mr = g.GetComponent<MeshRenderer>(); if (ver && mat != null) mr.sharedMaterial = M(mat); mr.enabled = ver; if (!col) Object.DestroyImmediate(g.GetComponent<Collider>()); return g;
            }
            var roca = new GameObject("Roca").transform; roca.SetParent(raiz, false);
            Caja("Suelo", roca, new Vector3(3, -.5f, 0), new Vector3(28, 1, 8), "Ground");
            Caja("Pared del fondo", roca, new Vector3(3, 4, 3.6f), new Vector3(28, 9, 1), "DeepRock");
            Caja("Techo", roca, new Vector3(3, 7.4f, 0), new Vector3(28, 1, 8), "DeepRock");
            Caja("Pared de la boca (oeste)", roca, new Vector3(-11, 3.5f, 1.8f), new Vector3(1, 8, 4), "DeepRock");
            Caja("Pared este", roca, new Vector3(16.5f, 3.5f, 0), new Vector3(1, 8, 8), "DeepRock");
            string[] rocas = { "DeepRock", "M01_Stone", "DeepRock" }; var rnd = new System.Random(4);
            for (int i = 0; i < 9; i++) Caja("Roca " + (i + 1), roca, new Vector3(-8 + i * 2.8f, .3f + (float)rnd.NextDouble() * .8f, 2.6f + (float)rnd.NextDouble() * .6f), Vector3.one * (1.2f + (float)rnd.NextDouble() * 1.2f), rocas[i % 3], false, true, (float)rnd.NextDouble() * 60, (float)rnd.NextDouble() * 30);
            var limites = new GameObject("Límites (invisibles)").transform; limites.SetParent(raiz, false);
            Caja("Límite oeste (túnel)", limites, new Vector3(-3.6f, 3, 0), new Vector3(.4f, 8, 8), null, true, false);
            Caja("Límite este", limites, new Vector3(15.6f, 3, 0), new Vector3(.4f, 8, 8), null, true, false);
            Caja("Límite frente", limites, new Vector3(3, 3, -2.2f), new Vector3(28, 8, .4f), null, true, false);
            Caja("Límite fondo", limites, new Vector3(3, 3, 2.2f), new Vector3(28, 8, .4f), null, true, false);
            var via = new GameObject("Vía y tope").transform; via.SetParent(raiz, false);
            Caja("Carril norte", via, new Vector3(-2, .1f, .55f), new Vector3(17, .08f, .08f), "M01_Iron", false); Caja("Carril sur", via, new Vector3(-2, .1f, -.55f), new Vector3(17, .08f, .08f), "M01_Iron", false);
            for (int i = 0; i < 24; i++) Caja("Traviesa", via, new Vector3(-10.3f + i * .7f, .03f, 0), new Vector3(.25f, .06f, 1.5f), "TimberSupport", false);
            Caja("Tope", via, new Vector3(6.6f, .35f, 0), new Vector3(.3f, .7f, 1.6f), "M01_Timber"); Caja("Placa del tope", via, new Vector3(6.45f, .4f, 0), new Vector3(.05f, .3f, .5f), "M01_Iron", false);
            var anden = new GameObject("Andén").transform; anden.SetParent(raiz, false);
            Caja("Tablero del andén", anden, new Vector3(10.5f, .12f, 0), new Vector3(8, .24f, 3.6f), "PlatformTop");
            for (int i = 0; i < 5; i++) Caja("Poste del andén", anden, new Vector3(6.8f + i * 1.85f, .5f, -1.75f), new Vector3(.18f, 1, .18f), "M01_Timber", false);
            Caja("Baranda", anden, new Vector3(10.5f, .95f, -1.75f), new Vector3(7.6f, .1f, .1f), "M01_Timber", false);
            Caja("Poste del farol", anden, new Vector3(12.2f, 1.4f, 1.3f), new Vector3(.2f, 2.8f, .2f), "M01_Timber", false); Caja("Brazo del farol", anden, new Vector3(11.85f, 2.75f, 1.3f), new Vector3(.8f, .12f, .12f), "M01_Timber", false);
            Caja("Farol", anden, new Vector3(11.5f, 2.45f, 1.3f), new Vector3(.3f, .42f, .3f), "Lamp", false);
            var luz = new GameObject("Luz del farol").AddComponent<Light>(); luz.transform.SetParent(anden, false); luz.transform.localPosition = new Vector3(11.5f, 2.4f, .6f); luz.type = LightType.Point; luz.color = new Color(1f, .72f, .38f); luz.range = 10; luz.intensity = 3f;
            var fria = new GameObject("Luz fría de la cueva").AddComponent<Light>(); fria.transform.SetParent(raiz, false); fria.transform.localPosition = new Vector3(0, 5, -1); fria.type = LightType.Point; fria.color = new Color(.55f, .8f, .9f); fria.range = 18; fria.intensity = 1.4f;

            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Afterglow/Environment/M01Art/Models/VagonetaVacia.fbx");
            var vagoneta = new GameObject("Vagoneta (viaje y llegada)").transform; vagoneta.SetParent(raiz, false); vagoneta.localPosition = new Vector3(5.2f, 0, 0);
            if (modelo)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(modelo); m.transform.SetParent(vagoneta, false);
                var b = m.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                m.transform.position += new Vector3(vagoneta.position.x - b.center.x, vagoneta.position.y - b.min.y, vagoneta.position.z - b.center.z);
                log.AppendLine($"vagoneta: {b.size.x:F2} × {b.size.y:F2} × {b.size.z:F2} m");
            }
            Transform Punto(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(raiz, false); t.localPosition = p; return t; }
            var ctl = new GameObject("Llegada al Mundo 2").AddComponent<M02Llegada>();
            ctl.vagoneta = vagoneta; ctl.paradaVagoneta = Punto("Parada de la vagoneta", new Vector3(5.2f, 0, 0)); ctl.origenViaje = Punto("Origen del viaje (cinemática)", new Vector3(-400, 0, 0));
            ctl.puntoJugador = Punto("Punto del jugador en el andén", M02Llegada.Anden); ctl.puntoCompanero = Punto("Punto del acompañante en el andén", new Vector3(7.6f, .25f, 0));
            var player = Object.FindAnyObjectByType<AfterglowPlayer>(); if (player) player.transform.position = M02Llegada.Anden + Vector3.up * .05f;
            var cam = Object.FindAnyObjectByType<AfterglowCamera>(); if (cam) { cam.minX = 1; cam.maxX = 9; cam.followDepth = false; }
            EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s);
            var lista = EditorBuildSettings.scenes.ToList(); if (!lista.Any(x => x.path == Destino)) { lista.Add(new EditorBuildSettingsScene(Destino, true)); EditorBuildSettings.scenes = lista.ToArray(); log.AppendLine("añadida a Build Settings"); }
            if (!string.IsNullOrEmpty(anterior)) EditorSceneManager.OpenScene(anterior, OpenSceneMode.Single);
            return "Creada " + Destino + "\n" + log;
        }

        /// <summary>
        /// 2 dic: retoque de la cueva ya creada. La pared del fondo lleva la roca pintada del interior de la cueva del viaje
        /// (vj_cueva, tramo sin arco ni andén), para que la llegada continúe la imagen de la cinemática; se quitan los cubos de
        /// roca sueltos, que se veían como cajas grises.
        /// </summary>
        [MenuItem("Afterglow/Mundo 2/Retocar la cueva de llegada")]
        public static string Retocar()
        {
            var abierta = SceneManager.GetActiveScene(); if (abierta.isDirty) return "La escena abierta tiene cambios sin guardar."; string anterior = abierta.path;
            var s = EditorSceneManager.OpenScene(Destino, OpenSceneMode.Single); var log = new StringBuilder();
            var raiz = s.GetRootGameObjects().First(r => r.name.StartsWith("Cueva de llegada")).transform;
            var rocas = raiz.Find("Roca"); if (rocas) foreach (Transform t in rocas.Cast<Transform>().ToArray()) if (t.name.StartsWith("Roca ")) { Object.DestroyImmediate(t.gameObject); log.Append("-"); }
            var viejo = raiz.Find("Pared pintada"); if (viejo) Object.DestroyImmediate(viejo.gameObject);
            var tex = Resources.Load<Texture2D>("Parallax/Viaje/vj_cueva");
            if (tex)
            {
                var pared = new GameObject("Pared pintada").transform; pared.SetParent(raiz, false);
                // tramo 760–1760 px del dibujo (interior de roca con techo y suelo); 1080 px = 9,6 m de alto
                var spr = Sprite.Create(tex, new Rect(760, 0, 1000, tex.height), new Vector2(0, 0), tex.height / 9.6f);
                var ruta = "Assets/Afterglow/Environment/M02/Pared_cueva_llegada.asset"; Directory.CreateDirectory("Assets/Afterglow/Environment/M02");
                AssetDatabase.CreateAsset(spr, ruta); spr = AssetDatabase.LoadAssetAtPath<Sprite>(ruta);
                float ancho = 1000 / (tex.height / 9.6f);
                for (int i = 0; i < 4; i++)
                {
                    var r = new GameObject("Tramo " + (i + 1)).AddComponent<SpriteRenderer>(); r.transform.SetParent(pared, false);
                    r.sprite = spr; r.transform.localPosition = new Vector3(-9 + i * ancho, -1.6f, 3.0f); r.sortingOrder = -50;
                }
                log.Append(" pared pintada (" + ancho.ToString("F1") + " m por tramo)");
            }
            EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s);
            if (!string.IsNullOrEmpty(anterior)) EditorSceneManager.OpenScene(anterior, OpenSceneMode.Single);
            return log.ToString();
        }
    }
}