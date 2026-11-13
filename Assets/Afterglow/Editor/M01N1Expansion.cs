using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// Fase 3 (12 nov): ampliación aprobada de N1 (Docs/Diseno/Niveles/N1_Plano_v2.md).
    /// Las salas nuevas N01S05–N01S07 se montan con M01LevelBuilder.Build("N1") desde N1_Plano.json.
    /// PatchApprovedRooms conecta las salas aprobadas sin reconstruirlas, y se puede repetir sin duplicar nada:
    /// N01S02 → puerta oeste a la galería de vagonetas;
    /// N01S03 → la salida norte lleva al túnel de ventilación, y el atajo a la garganta se abre solo desde N01S04;
    /// N01S04 → la entrada sur vuelve al túnel, la orilla norte lleva al mirador y las rocas del atajo devuelven al taller.
    /// </summary>
    public static class M01N1Expansion
    {
        public const string ShortcutEvent = "N01.S04.ATAJO";
        const string Modelado = "Assets/Afterglow/Environment/Modelado/";
        const string Owned = "Ampliación N1";

        public static string Build()
        {
            string r = M01LevelBuilder.Build("N1");
            return r + PatchApprovedRooms();
        }

        public static string PatchApprovedRooms()
        {
            if (EditorApplication.isPlaying) throw new Exception("Detener Play antes de parchear N1.");
            string r = "";
            // N01S02 · Cantera escalonada
            // N01S01 · Refugio: marcos de las puertas que solo tenían cartel (13 nov), pegados al borde protegido.
            var scene = Open("N01S01", out var root, out var font);
            Portal(root, new Vector3(-1, 0, -7.65f), 180); Portal(root, new Vector3(-10.7f, 0, -3.8f), -90);
            Save(scene); r += "N01S01: marcos de «Sendero al mapa» y «Sendero al pueblo». ";

            scene = Open("N01S02", out root, out font);
            Door(root, font, "Galería de vagonetas", new Vector3(-10.3f, 0, -3), "N01S05", M01Expedition.SectionEntrance("N01S05"), -90);
            Portal(root, new Vector3(-8, 0, -7.65f), 180);
            Save(scene); r += "N01S02: puerta a N01S05 y marco de «Entrada de la mina». ";

            // N01S03 · Taller
            scene = Open("N01S03", out root, out font);
            Retarget("Ramal del derrumbe", "Túnel de ventilación", "N01S06", M01Expedition.SectionEntrance("N01S06"));
            // 13 nov: sin atajo de vuelta al contrapeso (N1 es corto).
            Portal(root, new Vector3(6, 0, -8.85f), 180);
            Save(scene); r += "N01S03: salida norte → N01S06; marco de la entrada. ";

            // N01S04 · Garganta del contrapeso
            scene = Open("N01S04", out root, out font);
            Retarget("Cámara de trabajo", "Túnel de ventilación", "N01S06", new Vector3(13, .05f, 2.4f));
            Door(root, font, "Mirador del derrumbe", new Vector3(4, 0, 9.3f), "N01S07", M01Expedition.SectionEntrance("N01S07"), 0);
            Portal(root, new Vector3(5, 0, -7.65f), 180);
            Save(scene); r += "N01S04: entrada sur → N01S06 (con marco); puerta al mirador N01S07.";

            EditorSceneManager.OpenScene(M01Expedition.ScenePath("M01_MENU"));
            return r;
        }

        static Scene Open(string id, out Transform root, out TMP_FontAsset font)
        {
            var scene = EditorSceneManager.OpenScene(M01Expedition.ScenePath(id));
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == Owned); if (old) Object.DestroyImmediate(old);
            root = new GameObject(Owned).transform;
            font = Object.FindAnyObjectByType<M01Dialogue>().body.font;
            return scene;
        }

        static void Save(Scene scene) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }

        /// <summary>Cambia el destino de una puerta aprobada y su cartel, sin moverla.</summary>
        static void Retarget(string oldName, string newName, string destination, Vector3 arrival)
        {
            var door = Object.FindObjectsByType<M01RouteDoor>(FindObjectsInactive.Include).FirstOrDefault(d => d.name == oldName || d.name == newName) ?? throw new Exception("Falta la puerta " + oldName);
            door.name = newName; door.destination = destination; door.arrival = arrival;
            foreach (var t in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include))
                if (t.text.StartsWith(oldName + "  [E]") || t.text.StartsWith(newName + "  [E]")) { var d = t.transform.position - door.transform.position; d.y = 0; if (d.magnitude < 1.5f) { t.text = newName + "  [E]"; t.name = newName + "  [E]"; } }
        }

        static M01RouteDoor Door(Transform root, TMP_FontAsset font, string label, Vector3 pos, string destination, Vector3 arrival, float yaw)
        {
            var go = new GameObject(label); go.transform.SetParent(root, false); go.transform.position = pos;
            var door = go.AddComponent<M01RouteDoor>();
            door.requiresInteract = true; door.interactionRadius = 1.7f; door.verticalTolerance = .85f; door.destination = destination; door.arrival = arrival; door.fade = true;
            Portal(root, pos, yaw);
            var text = new GameObject(label + "  [E]").AddComponent<TextMeshPro>(); text.transform.SetParent(root, false); text.transform.position = pos + Vector3.up * 3.24f;
            text.font = font; text.text = label + "  [E]"; text.alignment = TextAlignmentOptions.Center; text.fontSize = 2.6f; text.color = new Color(1, .9f, .69f); text.rectTransform.sizeDelta = new Vector2(9, 1);
            text.gameObject.AddComponent<M01WorldHint>();
            return door;
        }

        /// <summary>Marco de mina como el «portal» de build_level.py: hueco oscuro, dos jambas y dintel. yaw 0: hueco al fondo (+Z); -90: hueco al oeste.</summary>
        static void Portal(Transform root, Vector3 pos, float yaw)
        {
            var frame = new GameObject("Marco de mina").transform; frame.SetParent(root, false); frame.position = pos; frame.rotation = Quaternion.Euler(0, yaw, 0);
            // El hueco queda detrás del punto de la puerta (hacia +Z local).
            // 13 nov: en las puertas del frente (yaw 180) no hay hueco oscuro: taparía la sala y al jugador ante la cámara.
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, 180)) > 1) Box(frame, "Hueco", new Vector3(0, 1.35f, .45f), new Vector3(2.4f, 2.7f, .1f), "Tunnel");
            foreach (var s in new[] { -1f, 1f })
            {
                Box(frame, "Jamba", new Vector3(s * 1.36f, 1.55f, .3f), new Vector3(.37f, 3.1f, .55f), "DarkOak");
                Box(frame, "Collar", new Vector3(s * 1.36f, 2.55f, .28f), new Vector3(.46f, .22f, .63f), "Iron");
                Box(frame, "Zapata", new Vector3(s * 1.36f, .21f, .3f), new Vector3(.57f, .42f, .75f), "SlateLight");
            }
            Box(frame, "Dintel", new Vector3(0, 2.9f, .3f), new Vector3(3.22f, .42f, .61f), "Oak");
            Box(frame, "Umbral", new Vector3(0, .02f, -.2f), new Vector3(2.4f, .035f, 1.1f), "Path");
        }

        static void Box(Transform parent, string name, Vector3 local, Vector3 size, string mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = local; g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Modelado + mat + ".mat");
        }

        /// <summary>Rocas agrietadas del atajo, con la malla de la roca rompible aprobada de N01S03.</summary>
        static void ShortcutRock(Transform root, Vector3 floor)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Modelado + "N01S03.fbx").OfType<Mesh>().FirstOrDefault(m => m.name.Contains("BreakableBoulder"))
                ?? AssetDatabase.LoadAllAssetsAtPath(Modelado + "Nivel1/N01S03.fbx").OfType<Mesh>().FirstOrDefault(m => m.name.Contains("BreakableBoulder"))
                ?? throw new Exception("Falta la malla Export_BreakableBoulder de N01S03");
            var go = new GameObject("Rocas del atajo", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Modelado + "Cracked.mat");
            var b = mesh.bounds; float s = 1.1f / Mathf.Max(.01f, b.size.x);
            go.transform.localScale = new Vector3(s, s * 1.2f, 2.4f / Mathf.Max(.01f, b.size.z)); // más ancha en Z: tapa el marco del atajo
            go.transform.position = floor - Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), go.transform.localScale);
            var col = go.AddComponent<BoxCollider>(); col.center = b.center; col.size = b.size;
            go.AddComponent<M01BreakableRock>().eventId = ShortcutEvent;
        }
    }
}
