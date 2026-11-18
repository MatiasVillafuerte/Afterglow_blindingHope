using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// Monta las escenas de un nivel desde su plano editable (Docs/Diseno/Niveles/N?_Plano.json) y el FBX exportado por
    /// ArtSource/Blender/Modelado_Afterglow/Niveles/build_level.py. Usa N01S03 como plantilla (jugador, cámara aprobada,
    /// HUD, diálogo, menú y teléfono) y rehace todo el contenido de la sala en cada ejecución.
    /// </summary>
    public static class M01LevelBuilder
    {
        static string Template => M01Expedition.ScenePath("N01S03");
        const string Modelado = "Assets/Afterglow/Environment/Modelado/";
        static JObject plan; static string level;

        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);

        public static string Build(string id)
        {
            if (EditorApplication.isPlaying) throw new Exception("Detener Play antes de montar el nivel.");
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty)) throw new Exception("Hay escenas con cambios sin guardar.");
            level = id; plan = JObject.Parse(File.ReadAllText("Docs/Diseno/Niveles/" + id + "_Plano.json"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PrepareEnemySprites();
            string report = "";
            foreach (JObject room in plan["rooms"]) report += BuildRoom(room) + "\n";
            AddToBuildSettings(plan["rooms"].Select(r => M01Expedition.ScenePath((string)r["id"])));
            EditorSceneManager.OpenScene("Assets/Afterglow/Scenes/M01/M01_MENU.unity");
            Directory.CreateDirectory("Docs/Implementacion/Niveles");
            File.WriteAllText("Docs/Implementacion/Niveles/" + id + "_Montaje.md", "# Montaje " + id + "\n\nGenerado por M01LevelBuilder.Build(\"" + id + "\").\n\n" + report.Replace("\n", "\n\n"));
            return report;
        }

        static string BuildRoom(JObject room)
        {
            string id = (string)room["id"]; string path = M01Expedition.ScenePath(id);
            AssetDatabase.DeleteAsset(path); AssetDatabase.CopyAsset(Template, path);
            var scene = EditorSceneManager.OpenScene(path);
            var roots = scene.GetRootGameObjects();
            var player = Object.FindAnyObjectByType<AfterglowPlayer>();
            var dialogue = Object.FindAnyObjectByType<M01Dialogue>();
            var stage = roots.First(g => g.name.StartsWith("Escenario"));
            var offeringProto = Object.FindAnyObjectByType<M01StaticOffering>();
            var font = dialogue.body.font;
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Afterglow/Prefabs/Enemy.prefab");
            var lootMat = Object.FindAnyObjectByType<M01EnemyLoot>()?.material;
            var offerMesh = offeringProto.GetComponent<MeshFilter>().sharedMesh; var offerMat = offeringProto.GetComponent<MeshRenderer>().sharedMaterial;
            // 13 nov: la plantilla N01S03 lleva las puertas de la ampliación de N1 («Ampliación N1»); no pertenecen a otros niveles.
            foreach (var g in roots) if (g.GetComponent<AfterglowEnemy>() || g.name == "Perímetro protegido" || g.name == "Ampliación N1") Object.DestroyImmediate(g);
            foreach (Transform child in stage.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            stage.name = "Escenario · " + id;
            var state = Object.FindAnyObjectByType<M01Expedition>(); state.name = "Room state " + id; state.roomId = id; state.level = (int)plan["level"]; state.safeArea = false;

            // Geometría exportada desde Blender.
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Modelado + "Nivel" + plan["level"] + "/" + id + ".fbx") ?? throw new Exception("Falta FBX " + id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset); model.name = "Montaje " + id; model.transform.SetParent(stage.transform, false);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var axis = model.GetComponentsInChildren<Transform>().First(t => t.name == "AxisWitness");
            if (Vector3.Distance(axis.position, new Vector3(3, 2, 7)) > .03f) throw new Exception("Ejes FBX incorrectos " + id + axis.position);
            foreach (var mr in model.GetComponentsInChildren<MeshRenderer>())
            {
                string mat = mr.sharedMaterial ? mr.sharedMaterial.name : "Dust";
                mr.sharedMaterial = Material(mat.Split(' ')[0]);
            }
            Transform Piece(string prefix) { var parts = model.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Export_" + prefix)).ToArray(); if (parts.Length == 0) return null; var holder = new GameObject(prefix).transform; holder.SetParent(stage.transform, false); foreach (var p in parts) p.SetParent(holder, true); return holder; }

            // Colliders del plano y perímetro protegido.
            string data = Modelado + "Nivel" + plan["level"] + "/";
            var layout = JObject.Parse(File.ReadAllText(data + id + ".json"));
            var colliders = new GameObject("Colisión del plano").transform; colliders.SetParent(stage.transform, false);
            foreach (var box in layout["boxes"]) { var go = new GameObject((string)box["name"]); go.transform.SetParent(colliders, false); go.transform.position = V(box["center"]); go.AddComponent<BoxCollider>().size = V(box["size"]); }
            if (!((bool?)room["ride"] ?? false) && room["arena"] == null) M01PerimeterBuilder.Apply(id, data + id + ".json", data + id + "_huecos.json", "Docs/Diseno/Perimetro_" + level + "/" + id + "_perimetro.svg");

            // Luz principal de la mina (la plantilla la pierde al vaciar el escenario). M01DarkRoom la atenúa en N4.
            var sun = new GameObject("Luz principal").AddComponent<Light>(); sun.transform.SetParent(stage.transform, false);
            sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48, -28, 0); sun.intensity = 1.05f; sun.color = new Color(1f, .9f, .78f); sun.shadows = LightShadows.Soft;
            // Luces cálidas de farol.
            foreach (var l in room["lights"] ?? new JArray())
            {
                var light = new GameObject("Luz de farol").AddComponent<Light>(); light.transform.SetParent(stage.transform, false);
                light.transform.position = new Vector3((float)l[0], (float)l[1], (float)l[2]); light.type = LightType.Point; light.range = 9; light.intensity = (float)l[3]; light.color = new Color(1f, .74f, .45f); light.shadows = LightShadows.None;
            }

            if ((bool?)room["dark"] ?? false)
            {
                var dark = stage.AddComponent<M01DarkRoom>();
                // 14 nov (N4 v3): oscuridad progresiva por sala (ambiente 55 → 5 %, casco 5,3 → 4,1 m de alcance).
                if (room["darkness"] != null) { float a = (float)room["darkness"]["ambient"]; dark.ambient = new Color(.55f, .53f, .62f) * a; dark.sunIntensity = .5f * a; dark.helmetRange = (float)room["darkness"]["helmetRange"]; }
            }
            if (room["daylight"] != null)
            {
                var dl = room["daylight"]; var day = new GameObject("Luz de día por la puerta").AddComponent<Light>(); day.transform.SetParent(stage.transform, false);
                day.transform.position = new Vector3((float)dl[0], (float)dl[1], (float)dl[2]); day.type = LightType.Point; day.range = (float)dl[3] * 2; day.intensity = 3.2f; day.color = new Color(.86f, .94f, 1f); day.shadows = LightShadows.None;
            }
            // Cámara aprobada: solo se ajustan los límites de encuadre a la sala.
            var cam = Object.FindAnyObjectByType<AfterglowCamera>(); var c = room["camera"];
            if ((bool?)c["side"] ?? false) { cam.followDepth = false; cam.minX = (float)c["minX"]; cam.maxX = (float)c["maxX"]; if (c["offset"] != null) cam.offset = V(c["offset"]); }
            else { cam.followDepth = true; if (c["distance"] != null) cam.distance = new Vector2((float)c["distance"][0], (float)c["distance"][1]); if (c["pitch"] != null) cam.pitch = new Vector2((float)c["pitch"][0], (float)c["pitch"][1]); cam.focusX = new Vector2((float)c["focusX"][0], (float)c["focusX"][1]); cam.focusZ = new Vector2((float)c["focusZ"][0], (float)c["focusZ"][1]); cam.depthBlend = new Vector2((float)c["depthBlend"][0], (float)c["depthBlend"][1]); }

            // Jugador y entradas seguras.
            var entry = V(room["entry"]); player.transform.position = entry;
            var rules = player.GetComponent<M01PlayerRules>(); rules.sectionEntrance = entry; rules.levelEntrance = M01Expedition.SectionEntrance(level.Replace("N", "N0") + "S01");
            rules.foundationTestKit = false; rules.hasPickaxe = false;

            TextMeshPro Label(string text, Vector3 p)
            {
                var t = new GameObject(text).AddComponent<TextMeshPro>(); t.transform.SetParent(stage.transform, false); t.transform.position = p;
                t.font = font; t.fontSize = 2.1f; t.alignment = TextAlignmentOptions.Center; t.text = text; t.color = new Color(1f, .93f, .78f);
                t.rectTransform.sizeDelta = new Vector2(8, 1.2f);
                t.gameObject.AddComponent<M01WorldHint>(); return t;
            }

            foreach (var d in room["doors"])
            {
                var door = new GameObject((string)d["name"]).AddComponent<M01RouteDoor>(); door.transform.SetParent(stage.transform, false);
                door.transform.position = V(d["trigger"]); door.destination = (string)d["to"]; door.arrival = V(d["arrival"]);
                door.requiresInteract = !((bool?)d["auto"] ?? false); door.interactionRadius = 1.8f; door.verticalTolerance = .85f; door.fade = true; door.blockedWhenWorldClosed = door.destination == "M01_MAPA";
                door.wrongDoor = (bool?)d["wrong"] ?? false;
                door.requiredOpening = (int?)d["requiredOpening"] ?? -1; // E03: salida del final, abierta tras el aporte
                // 12 nov (N2 v3): montacargas y pasos con condición propia.
                door.requiredEvent = (string)d["requiredEvent"]; door.requiredEvents = d["requiredEvents"]?.Select(x => (string)x).ToArray();
                door.setsEvent = (string)d["setsEvent"]; door.lockedTitle = (string)d["lockedTitle"]; door.lockedMessage = (string)d["lockedMessage"];
                if (door.destination == id && !door.wrongDoor) throw new Exception("Puerta circular sin marcar en " + id);
                Label((string)d["name"] + "  [E]", V(d["trigger"]) + Vector3.up * ((int?)d["lights"] > 0 ? 4.0f : 3.1f));
            }

            foreach (var sg in room["signs"] ?? new JArray()) Label((string)sg[4] + " · " + (int)sg[3] + (((int)sg[3]) == 1 ? " farol" : " faroles"), new Vector3((float)sg[0], (float)sg[1] + 2.6f, (float)sg[2]));
            foreach (var o in room["offerings"] ?? new JArray())
            {
                var go = new GameObject("Ofrenda · Coca", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(stage.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = offerMesh; go.GetComponent<MeshRenderer>().sharedMaterial = offerMat; go.transform.localScale = Vector3.one * .32f;
                go.transform.position = new Vector3((float)o[1], (float)o[2], (float)o[3]); go.AddComponent<M01StaticOffering>().sourceId = (string)o[0];
            }
            // Fase 3 (12 nov): premios únicos (TES.*), vagonetas viejas como obstáculo, derrumbes con aviso e inicios de tramo.
            foreach (var t in room["treasures"] ?? new JArray())
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(go.GetComponent<Collider>()); go.name = "Premio · " + (string)t[1];
                go.transform.SetParent(stage.transform, false); go.transform.position = new Vector3((float)t[3], (float)t[4], (float)t[5]);
                go.transform.localScale = Vector3.one * ((string)t[1] == "Money" || (string)t[1] == "Experience" ? .34f : .3f);
                if (lootMat) go.GetComponent<MeshRenderer>().sharedMaterial = (string)t[1] == "Money" ? Material("Lamp") : (string)t[1] == "Experience" ? Material("Crystal") : lootMat;
                var tr = go.AddComponent<M01Treasure>(); tr.sourceId = (string)t[0]; tr.kind = (M01LootKind)Enum.Parse(typeof(M01LootKind), (string)t[1]); tr.amount = (int)t[2];
            }
            foreach (var oc in room["oldCarts"] ?? new JArray())
            {
                var root = new GameObject("Vagoneta vieja"); root.transform.SetParent(stage.transform, false); root.transform.position = new Vector3((float)oc[0], (float)oc[1], (float)oc[2]);
                root.transform.rotation = Quaternion.Euler(0, (float)oc[3], 0);
                var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0, .6f, 0); box.size = new Vector3(1.4f, 1.2f, 1.05f);
                M01Models.Place((bool)oc[4] ? "VagonetaLlena" : "VagonetaVacia", root.transform, root.transform.position, 1.45f, 0, (float)oc[3]);
            }
            foreach (JObject tp in room["traps"] ?? new JArray())
            {
                var go = new GameObject("Derrumbe con aviso · " + (string)tp["id"]); go.transform.SetParent(stage.transform, false);
                var trap = go.AddComponent<M01RockfallTrap>(); var a = V(tp["min"]); var b = V(tp["max"]);
                trap.zone = new Bounds((a + b) / 2, b - a); trap.interval = (float?)tp["interval"] ?? 1.2f; trap.warnMaterial = Material("Rose"); trap.rockMaterial = Material("Slate");
                if ((bool?)tp["trialOnly"] ?? false) trap.enabled = false; // 13 nov (N3 v4): los activa M01ButtonTrial
            }
            foreach (var cp in room["checkpoints"] ?? new JArray()) { var go = new GameObject("Inicio de tramo"); go.transform.SetParent(stage.transform, false); go.transform.position = V(cp); go.AddComponent<M01Checkpoint>(); }

            foreach (var q in room["questItems"] ?? new JArray())
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(go.GetComponent<Collider>()); go.name = (string)q[1];
                go.transform.SetParent(stage.transform, false); go.transform.position = new Vector3((float)q[2], (float)q[3], (float)q[4]); go.transform.localScale = new Vector3(.6f, .4f, .4f);
                go.GetComponent<MeshRenderer>().sharedMaterial = Material("Trim");
                var item = go.AddComponent<M01QuestObject>(); item.itemId = (string)q[0]; item.displayName = (string)q[1];
                // 11 nov: modelo del diseñador para la caja de herramientas (Q04), con el tamaño del cubo provisional.
                if (item.displayName.ToLower().Contains("caja")) { var b = go.GetComponent<MeshRenderer>().bounds; go.GetComponent<MeshRenderer>().enabled = false; go.transform.localScale = Vector3.one; M01Models.Place("CajaHerramientas", go.transform, new Vector3(b.center.x, b.min.y, b.center.z), .6f); }
            }
            foreach (var b in room["breakables"] ?? new JArray())
            {
                var holder = Piece("Rock_" + (string)b[0]); if (!holder) continue;
                var mesh = holder.GetComponentInChildren<MeshFilter>(); var bounds = mesh.GetComponent<MeshRenderer>().bounds;
                holder.position = Vector3.zero; var col = holder.gameObject.AddComponent<BoxCollider>(); col.center = holder.InverseTransformPoint(bounds.center); col.size = bounds.size;
                var breakable = holder.gameObject.AddComponent<M01BreakableRock>(); breakable.eventId = (string)b[0];
                if (b.Count() > 3) { breakable.questId = (string)b[3]; breakable.perAttempt = true; Label("Roca marcada", bounds.center + Vector3.up * 1.4f); }
            }

            var carts = new Dictionary<string, M01RailCart>(); var plates = new Dictionary<string, M01Plate>(); var hangzzers = new List<GameObject>();
            int Order(JObject m) { var t = (string)m["type"]; return t == "cart" || t == "pathCart" ? 0 : t == "plate" ? 1 : t == "trial" ? 3 : 2; }
            foreach (JObject m in (room["mechanisms"] ?? new JArray()).Cast<JObject>().OrderBy(Order).ToList())
            {
                string type = (string)m["type"];
                if (type == "cart")
                {
                    var holder = Piece("Cart_" + (string)m["id"]); float y = (float?)m["y"] ?? 0;
                    var root = new GameObject("Carro " + (string)m["id"]); root.transform.SetParent(stage.transform, false); root.transform.position = new Vector3((float)m["start"], y, (float)m["z"]);
                    if (holder) holder.SetParent(root.transform, true);
                    var cart = root.AddComponent<M01RailCart>(); cart.cartId = (string)m["id"]; cart.eventId = (string)m["event"];
                    if (m["custom"] != null)
                    {
                        // 13 nov (N3 v4): vagoneta escalonada que sirve de escalera.
                        // 17 nov (diseñador): se ve la vagoneta con piedras que ya teníamos (VagonetaLlena) en vez de la caja
                        // escalonada. La colisión sigue al modelo: el cuerpo llega a lo alto de las piedras y el estribo es un
                        // cajón de madera visible (se sube en dos saltos: cajón y vagoneta).
                        var cu = m["custom"]; float w = (float)cu["size"][0], dz = (float)cu["size"][1];
                        if (holder) M01Models.HideProvisional(holder);
                        var full = M01Models.Place("VagonetaLlena", root.transform, root.transform.position, w);
                        float top = (float)cu["top"];
                        if (full) { var fb = new Bounds(full.transform.position, Vector3.zero); foreach (var fr in full.GetComponentsInChildren<Renderer>()) fb.Encapsulate(fr.bounds); top = fb.max.y - root.transform.position.y; }
                        var body = root.AddComponent<BoxCollider>(); body.center = new Vector3(0, (top + .15f) / 2, 0); body.size = new Vector3(w, top - .15f, dz);
                        var step = cu["parts"].OrderBy(pp => (float)pp[4]).FirstOrDefault();
                        if (step != null)
                        {
                            float a = (float)step[0], b = (float)step[1], e = (float)step[2], f = (float)step[3], t = (float)step[4];
                            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube); crate.name = "Cajón (estribo)"; crate.transform.SetParent(root.transform, false);
                            crate.transform.localPosition = new Vector3((a + e) / 2, t / 2, (b + f) / 2); crate.transform.localScale = new Vector3(e - a, t, f - b);
                            crate.GetComponent<MeshRenderer>().sharedMaterial = Material("Oak");
                        }
                        cart.halfLength = (float?)m["halfLength"] ?? cart.halfLength;
                    }
                    else
                    {
                        var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0, .62f, 0); box.size = new Vector3(1.36f, 1.0f, 1.0f);
                        // 11 nov: vagonetas del diseñador (vacía o llena, solo estético; la del carro con luz, vacía).
                        if (holder) M01Models.HideProvisional(holder);
                        bool full = !((bool?)m["light"] ?? false) && carts.Count % 2 == 0;
                        M01Models.Place(full ? "VagonetaLlena" : "VagonetaVacia", root.transform, root.transform.position, 1.45f);
                    }
                    cart.min = (float)m["min"]; cart.max = (float)m["max"]; cart.start = (float)m["start"]; cart.plate = (float)m["plate"]; cart.marked = (bool?)m["marked"] ?? false;
                    carts[cart.cartId] = cart;
                    if ((bool?)m["light"] ?? false) { var lamp = new GameObject("Luz del carro").AddComponent<Light>(); lamp.transform.SetParent(root.transform, false); lamp.transform.localPosition = new Vector3(0, 1.6f, 0); lamp.type = LightType.Point; lamp.range = 7.5f; lamp.intensity = 3.2f; lamp.color = new Color(1f, .82f, .5f); lamp.shadows = LightShadows.None; }
                    Piece("Plate_" + (string)m["id"]);
                }
                else if (type == "pathCart")
                {
                    // 12 nov (N2 v3): carro de vía con forma y aguja (Cabina de la aguja).
                    Vector3[] Pts(JToken t) => t == null ? null : t.Select(V).ToArray();
                    var trunk = Pts(m["trunk"]); var holder = Piece("Cart_" + (string)m["id"]);
                    var root = new GameObject("Carro " + (string)m["id"]); root.transform.SetParent(stage.transform, false); root.transform.position = trunk[0];
                    if (holder) { holder.SetParent(root.transform, true); M01Models.HideProvisional(holder); }
                    var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0, .62f, 0); box.size = new Vector3(1.36f, 1.0f, 1.0f);
                    var cart = root.AddComponent<M01RailCart>(); cart.cartId = (string)m["id"]; cart.eventId = (string)m["event"]; cart.marked = (bool?)m["marked"] ?? false;
                    cart.trunk = trunk; cart.branchA = Pts(m["branchA"]); cart.branchB = Pts(m["branchB"]); cart.start = (float)m["start"]; cart.min = (float)m["min"];
                    if (m["platePoint"] != null) { cart.platePoint = V(m["platePoint"]); cart.hasPlatePoint = true; }
                    float sStart = cart.start; var p0 = trunk[0]; var dir = (trunk[1] - trunk[0]).normalized; root.transform.position = p0 + dir * sStart;
                    if (holder) holder.position += Vector3.zero;
                    M01Models.Place("VagonetaVacia", root.transform, root.transform.position, 1.45f);
                    carts[cart.cartId] = cart;
                    if ((bool?)m["light"] ?? false) { var lamp = new GameObject("Luz del carro").AddComponent<Light>(); lamp.transform.SetParent(root.transform, false); lamp.transform.localPosition = new Vector3(0, 1.6f, 0); lamp.type = LightType.Point; lamp.range = 7.5f; lamp.intensity = 3.2f; lamp.color = new Color(1f, .82f, .5f); lamp.shadows = LightShadows.None; }
                }
                else if (type == "plate")
                {
                    var surface = Piece("Plate_" + (string)m["id"]);
                    var go = new GameObject("Placa " + (string)m["id"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(m["pos"]);
                    if (surface) surface.SetParent(go.transform, true);
                    if ((bool?)m["decor"] ?? false) continue;
                    var plate = go.AddComponent<M01Plate>(); plate.plateId = (string)m["id"]; plate.surface = surface ? surface.GetComponentInChildren<MeshRenderer>() : null;
                    plates[plate.plateId] = plate;
                    Label((string)m["id"], V(m["pos"]) + Vector3.up * .9f);
                }
                else if (type == "plateGate")
                {
                    // 12 nov (N2 v3): portón abierto mientras se pisa su placa, o reja que se traba con varias placas a la vez.
                    var root = new GameObject((string)m["id"]); root.transform.SetParent(stage.transform, false); root.transform.position = V(m["pos"]);
                    var pg = root.AddComponent<M01PlateGate>(); pg.plates = m["plates"].Select(x => plates[(string)x]).ToArray(); pg.latchEvent = (string)m["latch"];
                    if (m["size"] != null)
                    {
                        var bars = Piece("Gate_" + (string)m["piece"]); if (bars) bars.SetParent(root.transform, true); pg.bars = bars;
                        var size = V(m["size"]); var blocker = new GameObject("Bloqueo").AddComponent<BoxCollider>(); blocker.transform.SetParent(root.transform, false); blocker.transform.position = V(m["pos"]) + Vector3.up * size.y / 2; blocker.size = size + new Vector3(.2f, 0, 0); pg.blocker = blocker;
                    }
                    if ((bool?)m["barrier"] ?? false) { var br = new GameObject("Tope del portón").AddComponent<M01CartBarrier>(); br.transform.SetParent(root.transform, false); br.transform.position = V(m["pos"]); br.gate = pg; }
                    var lamps = new List<Renderer>();
                    foreach (var ip in m["indicators"] ?? new JArray())
                    {
                        var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(lamp.GetComponent<Collider>()); lamp.name = "Lámpara de placa"; lamp.transform.SetParent(root.transform, false);
                        lamp.transform.position = V(ip); lamp.transform.localScale = Vector3.one * .42f; var r = lamp.GetComponent<MeshRenderer>(); r.sharedMaterial = Material("Lamp"); lamps.Add(r);
                    }
                    pg.indicators = lamps.ToArray();
                }
                else if (type == "barrier")
                {
                    var br = new GameObject("Tope de vía").AddComponent<M01CartBarrier>(); br.transform.SetParent(stage.transform, false); br.transform.position = V(m["pos"]); br.openEvent = (string)m["openEvent"];
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(post.GetComponent<Collider>()); post.name = "Tope rojo"; post.transform.SetParent(br.transform, false);
                    post.transform.localPosition = new Vector3(0, .3f, 0); post.transform.localScale = new Vector3(.25f, .6f, 1.1f); post.GetComponent<MeshRenderer>().sharedMaterial = Material("Rose");
                    var vis = post.AddComponent<M01EventVisible>(); vis.eventId = (string)m["openEvent"]; vis.hideWhenEvent = true;
                }
                else if (type == "railSwitch")
                {
                    var go = new GameObject("Aguja " + (string)m["id"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(m["pos"]);
                    var sw = go.AddComponent<M01RailSwitch>(); sw.carts = m["carts"].Select(x => carts[(string)x]).ToArray();
                    sw.allowOffTrunk = (bool?)m["remote"] ?? false; if (m["nameA"] != null) { sw.nameA = (string)m["nameA"]; sw.nameB = (string)m["nameB"]; }
                    foreach (var rc in sw.carts) rc.railSwitch = sw;
                    var arm = Piece("Switch_" + (string)m["id"]); if (arm) { var pivot = new GameObject("Pivote de la aguja").transform; pivot.SetParent(go.transform, false); pivot.position = V(m["pos"]) + Vector3.up * .55f; arm.SetParent(pivot, true); sw.arm = pivot; }
                    sw.label = Label("Aguja: A · depósito  [E]", V(m["pos"]) + Vector3.up * 2.2f);
                }
                else if (type == "eventLever")
                {
                    var go = new GameObject((string)m["label"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(m["pos"]);
                    var lever = go.AddComponent<M01EventLever>(); lever.eventId = (string)m["event"]; lever.message = (string)m["message"] ?? lever.message;
                    var arm = Piece("EventArm_" + (string)m["id"]); if (arm) { var pivot = new GameObject("Pivote de la palanca").transform; pivot.SetParent(go.transform, false); pivot.position = V(m["pos"]) + Vector3.up * .55f; arm.SetParent(pivot, true); lever.arm = pivot; }
                    lever.prompt = Label((string)m["label"] + "  [E]", V(m["pos"]) + Vector3.up * 2.0f).gameObject;
                }
                else if (type == "crystalGroup")
                {
                    // 14 nov (N4 v3): cristal por palanca (S03, S04, ruta a pie de S05).
                    var go = new GameObject("Cristal · " + (string)m["id"]); go.transform.SetParent(stage.transform, false);
                    var g = go.AddComponent<M01CrystalGroup>(); g.groupId = (string)m["id"]; g.timer = (float)m["timer"]; g.blinkFrom = (float)m["blink"];
                    BuildTiles(go.transform, (JArray)m["tiles"], "CrystalOn", out g.colliders, out g.bodies);
                }
                else if (type == "crystalLever")
                {
                    var go = new GameObject((string)m["label"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(m["pos"]);
                    var lever = go.AddComponent<M01CrystalLever>(); lever.groups = m["groups"].Select(x => (string)x).ToArray();
                    var bse = GameObject.CreatePrimitive(PrimitiveType.Cube); bse.name = "Base de la palanca"; bse.transform.SetParent(go.transform, false); bse.transform.localPosition = new Vector3(0, .3f, 0); bse.transform.localScale = new Vector3(.7f, .6f, .7f); bse.GetComponent<MeshRenderer>().sharedMaterial = Material("Iron");
                    var pivot = new GameObject("Pivote").transform; pivot.SetParent(go.transform, false); pivot.localPosition = new Vector3(0, .6f, 0);
                    var arm = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(arm.GetComponent<Collider>()); arm.name = "Brazo"; arm.transform.SetParent(pivot, false); arm.transform.localPosition = new Vector3(0, .4f, 0); arm.transform.localScale = new Vector3(.12f, .8f, .12f); arm.GetComponent<MeshRenderer>().sharedMaterial = Material("CrystalOn");
                    lever.arm = pivot;
                    Label((string)m["label"] + "  [E]", V(m["pos"]) + Vector3.up * 2.0f);
                }
                else if (type == "turntable")
                {
                    var go = new GameObject("Giro · " + (string)m["id"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(m["pivot"]);
                    var tt = go.AddComponent<M01Turntable>(); tt.turnTime = (float)m["turn"]; tt.pauseTime = (float)m["pause"]; tt.clockwise = (bool)m["clockwise"];
                    float hub = (float)m["hub"];
                    void Plank(string n, Vector3 local, Vector3 size, float yaw, string mat)
                    {
                        var piece = GameObject.CreatePrimitive(PrimitiveType.Cube); piece.name = n; piece.transform.SetParent(go.transform, false);
                        piece.transform.localRotation = Quaternion.Euler(0, yaw, 0); piece.transform.localPosition = Quaternion.Euler(0, yaw, 0) * local; piece.transform.localScale = size; piece.GetComponent<MeshRenderer>().sharedMaterial = Material(mat);
                    }
                    Plank("Eje", new Vector3(0, -.3f, 0), new Vector3(hub, .6f, hub), 0, "Slate");
                    foreach (var arm in m["arms"])
                    {
                        float deg = (float)arm[0], len = (float)arm[1], w = (float)arm[2], yaw = -deg + 90; // plano: E = 0, N = 90 → giro de Unity alrededor de Y (Z adelante = N)
                        Plank("Brazo", new Vector3(0, -.2f, hub / 2 + (len - hub / 2) / 2), new Vector3(w, .4f, len - hub / 2), yaw, "Oak");
                    }
                }
                else if (type == "cartCrystal")
                {
                    var go = new GameObject("Riel de cristal · " + (string)m["id"]); go.transform.SetParent(stage.transform, false);
                    var cc = go.AddComponent<M01CartCrystal>(); cc.radius = (float)m["radius"]; cc.cart = carts.TryGetValue((string)m["cart"], out var owner) ? owner : null;
                    BuildTiles(go.transform, (JArray)m["tiles"], "CrystalOn", out cc.colliders, out cc.bodies);
                }
                else if (type == "rhythm")
                {
                    var go = new GameObject("Cristales al ritmo"); go.transform.SetParent(stage.transform, false);
                    var rh = go.AddComponent<M01RhythmCrystals>(); rh.phase = (float)m["phase"]; rh.blinkFrom = (float)m["blink"]; rh.bpm = (float)m["bpm"]; rh.warnAt = m["warn"].Select(x => (float)x).ToArray();
                    var sunGroup = new GameObject("Grupo 1 · Sol").transform; sunGroup.SetParent(go.transform, false); var moonGroup = new GameObject("Grupo 2 · Luna").transform; moonGroup.SetParent(go.transform, false);
                    BuildTiles(sunGroup, (JArray)m["groups"]["S1"], "SunCrystal", out rh.sunColliders, out rh.sunBodies, "1 · SOL");
                    BuildTiles(moonGroup, (JArray)m["groups"]["S2"], "MoonCrystal", out rh.moonColliders, out rh.moonBodies, "2 · LUNA");
                }
                else if (type == "squad") { }
                else if (type == "eventVisible")
                {
                    // 13 nov (N3 v4): piezas que aparecen con un evento (puente colgante de N03S01, faroles del cartel del señalero).
                    var holder = new GameObject("Visible con " + (string)m["event"]).transform; holder.SetParent(stage.transform, false);
                    var piece = Piece((string)m["tag"]); if (piece) piece.SetParent(holder, true);
                    if (m["prefix"] != null) foreach (var col in colliders.GetComponentsInChildren<BoxCollider>().Where(x => x.name.StartsWith((string)m["prefix"])).ToArray()) col.transform.SetParent(holder, true);
                    var ev = holder.gameObject.AddComponent<M01EventVisible>(); ev.eventId = (string)m["event"]; ev.colliders = (bool?)m["colliders"] ?? false;
                }
                else if (type == "trial")
                {
                    // 13 nov (N3 v4): cinco botones bajo el derrumbe (N03S06).
                    var go = new GameObject("Prueba de los cinco botones"); go.transform.SetParent(stage.transform, false);
                    var trial = go.AddComponent<M01ButtonTrial>(); trial.dialogue = dialogue; trial.seconds = (float)m["seconds"]; trial.eventId = (string)m["event"];
                    trial.respawnScene = (string)m["respawnScene"]; trial.respawnPoint = V(m["respawnPoint"]);
                    var list = new List<M01TrialButton>();
                    foreach (var bt in m["buttons"])
                    {
                        var bgo = new GameObject("Botón " + (string)bt["name"]); bgo.transform.SetParent(go.transform, false); bgo.transform.position = V(bt["pos"]);
                        var b = bgo.AddComponent<M01TrialButton>(); b.buttonId = (string)bt["id"]; b.symbol = (string)bt["sym"];
                        var cap = Piece("Button_" + (string)bt["id"]); if (cap) { cap.SetParent(bgo.transform, true); b.cap = cap.GetComponentInChildren<MeshRenderer>(); }
                        b.offMaterial = Material("ButtonOff"); b.litMaterial = Material("ButtonOn");
                        var glow = new GameObject("Luz del botón").AddComponent<Light>(); glow.transform.SetParent(bgo.transform, false); glow.transform.localPosition = new Vector3(0, 1.2f, 0);
                        glow.type = LightType.Point; glow.range = 4; glow.intensity = 2.4f; glow.color = new Color(.45f, 1f, .55f); glow.shadows = LightShadows.None; glow.enabled = false; b.glow = glow;
                        list.Add(b);
                    }
                    trial.buttons = list.ToArray();
                    var rk = (JArray)m["rock"]; var rock = GameObject.CreatePrimitive(PrimitiveType.Cube); rock.name = "Roca que tapa la entrada"; rock.transform.SetParent(go.transform, false);
                    rock.transform.position = new Vector3((float)rk[0], (float)rk[1], (float)rk[2]); rock.transform.localScale = new Vector3((float)rk[3], (float)rk[4], (float)rk[5]); rock.GetComponent<MeshRenderer>().sharedMaterial = Material("Slate");
                    trial.entryRock = rock;
                    trial.entryDoor = stage.GetComponentsInChildren<M01RouteDoor>(true).FirstOrDefault(x => x.name == (string)m["entryDoor"]);
                    trial.traps = stage.GetComponentsInChildren<M01RockfallTrap>(true);
                }
                else if (type == "gate")
                {
                    var bars = Piece(m["piece"] != null ? "Gate_" + (string)m["piece"] : "Gate"); var root = new GameObject((string)m["id"]); root.transform.SetParent(stage.transform, false);
                    var p = V(m["pos"]); var size = V(m["size"]);
                    if (bars) bars.SetParent(root.transform, true);
                    var blocker = new GameObject("Bloqueo de la reja").AddComponent<BoxCollider>(); blocker.transform.SetParent(root.transform, false); blocker.transform.position = p + Vector3.up * size.y / 2; blocker.size = size + new Vector3(.2f, 0, 0);
                    var gate = root.AddComponent<M01Gate>(); gate.eventId = (string)m["event"]; gate.bars = bars; gate.blocker = blocker; gate.lockedMessage = (string)m["locked"];
                    // 16 nov (N5 v3): la reja del andén está del lado de la cámara; al abrirse sube hasta salir del encuadre.
                    if ((bool?)m["unityBars"] ?? false) gate.lift = 7f;
                    if (!bars)
                    {
                        // 14 nov (N4 v3): barrotes de hierro creados aquí si el FBX no los trae.
                        var holder = new GameObject("Barrotes").transform; holder.SetParent(root.transform, false); holder.position = p; gate.bars = holder;
                        bool alongZ = size.z >= size.x; float span = Mathf.Max(size.x, size.z); int n = Mathf.Max(3, Mathf.RoundToInt(span / .35f));
                        for (int k = 0; k <= n; k++) { var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(bar.GetComponent<Collider>()); bar.name = "Barrote"; bar.transform.SetParent(holder, false); float o = -span / 2 + span * k / n; bar.transform.localPosition = alongZ ? new Vector3(0, size.y / 2, o) : new Vector3(o, size.y / 2, 0); bar.transform.localScale = new Vector3(.09f, size.y, .09f); bar.GetComponent<MeshRenderer>().sharedMaterial = Material("Iron"); }
                    }
                    if ((bool?)m["presentation"] ?? false) { var pr = root.AddComponent<M01EventPresentation>(); pr.eventId = gate.eventId; pr.target = p + Vector3.up * 1.5f; }
                }
                else if (type == "signPlate")
                {
                    var board = Piece("SignBoard_" + (string)m["id"]); var p = V(m["pos"]);
                    var pivot = new GameObject("Placa " + (string)m["id"]).transform; pivot.SetParent(stage.transform, false); pivot.position = p + new Vector3(0, 1.45f, -.08f);
                    if (board) board.SetParent(pivot, true);
                    var plate = new GameObject("Interacción " + (string)m["id"]).AddComponent<M01SignPlate>(); plate.transform.SetParent(stage.transform, false); plate.transform.position = p;
                    plate.dialogue = dialogue; plate.eventId = (string)m["id"]; plate.board = pivot;
                    Label("Placa torcida  [E]", p + Vector3.up * 2.3f);
                }
                else if (type == "resetLever")
                {
                    var arm = Piece("ResetArm"); var lever = new GameObject("Palanca de topes").AddComponent<M01CartResetLever>(); lever.transform.SetParent(stage.transform, false); lever.transform.position = V(m["pos"]);
                    if (arm) { var pivot = new GameObject("Pivote palanca de topes").transform; pivot.SetParent(stage.transform, false); pivot.position = V(m["pos"]) + Vector3.up * .55f; arm.SetParent(pivot, true); lever.arm = pivot; }
                    lever.dialogue = dialogue; lever.lineId = (string)m["line"];
                    lever.carts = ((JArray)m["carts"]).Select(x => carts.TryGetValue((string)x, out var cc) ? cc : null).Where(x => x).ToArray();
                    Label("Palanca de topes  [E]", V(m["pos"]) + Vector3.up * 2.2f);
                }
                else if (type == "bridge")
                {
                    var pivot = new GameObject("Puente · pivote").transform; pivot.SetParent(stage.transform, false); pivot.position = V(m["pivot"]);
                    if (m["yaw"] != null) { var turn = new GameObject("Puente · giro").transform; turn.SetParent(stage.transform, false); turn.position = V(m["pivot"]); turn.rotation = Quaternion.Euler(0, (float)m["yaw"], 0); pivot.SetParent(turn, false); pivot.localPosition = Vector3.zero; pivot.localRotation = Quaternion.identity; }
                    var deck = Piece("BridgeDeck"); if (deck) deck.SetParent(pivot, true);
                    var crossing = pivot.gameObject.AddComponent<BoxCollider>(); crossing.center = V(m["deckCenter"]); crossing.size = V(m["deckSize"]);
                    var railList = new List<Collider>(); var dc = V(m["deckCenter"]); var ds = V(m["deckSize"]);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var rail = new GameObject("Baranda").AddComponent<BoxCollider>(); rail.transform.SetParent(pivot, false); rail.center = new Vector3(dc.x + side * (ds.x / 2 + .08f), 1.3f, dc.z); rail.size = new Vector3(.16f, 2.6f, ds.z); railList.Add(rail);
                        for (int k = 0; k <= 4; k++) { var post = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(post.GetComponent<Collider>()); post.name = "Poste de baranda"; post.transform.SetParent(pivot, false); post.transform.localPosition = new Vector3(dc.x + side * (ds.x / 2 + .06f), .45f, dc.z - ds.z / 2 + .3f + k * (ds.z - .6f) / 4); post.transform.localScale = new Vector3(.1f, .9f, .1f); post.GetComponent<MeshRenderer>().sharedMaterial = Material("Oak"); }
                        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(bar.GetComponent<Collider>()); bar.name = "Pasamanos"; bar.transform.SetParent(pivot, false); bar.transform.localPosition = new Vector3(dc.x + side * (ds.x / 2 + .06f), .88f, dc.z); bar.transform.localScale = new Vector3(.08f, .08f, ds.z - .4f); bar.GetComponent<MeshRenderer>().sharedMaterial = Material("Oak");
                    }
                    var leverGo = new GameObject("Palanca del contrapeso"); leverGo.transform.SetParent(stage.transform, false); leverGo.transform.position = V(m["lever"]);
                    var armPivot = new GameObject("Pivote palanca").transform; armPivot.SetParent(stage.transform, false); armPivot.position = V(m["lever"]) + Vector3.up * .55f;
                    var arm = Piece("LeverArm"); if (arm) arm.SetParent(armPivot, true);
                    var weight = Piece("Counterweight");
                    var bridge = leverGo.AddComponent<M01CounterweightBridge>(); bridge.deck = pivot; bridge.crossing = crossing; bridge.leverArm = armPivot; bridge.counterweight = weight; bridge.dialogue = dialogue;
                    bridge.openEvent = (string)m["event"]; bridge.hintEvent = ""; bridge.rails = railList.ToArray();
                    bridge.prompt = Label(((string)m["label"] ?? "Bajar puente") + "  [E]", V(m["lever"]) + new Vector3(-1.4f, 1.9f, -.6f)).gameObject;
                }
                else if (type == "hangzzer")
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab); go.name = (string)m["id"]; go.transform.position = V(m["anchor"]); hangzzers.Add(go);
                    var enemy = go.GetComponent<AfterglowEnemy>(); enemy.maxHealth = 4;
                    var loot = go.AddComponent<M01EnemyLoot>(); loot.material = lootMat; loot.referenceLevel = 2; loot.baseExperience = 6; loot.money = 4;
                    var figure = go.GetComponentInChildren<M01EnemySprite>(); var body = figure ? figure.body : null; if (figure) Object.DestroyImmediate(figure);
                    var h = go.AddComponent<M01Hangzzer>(); h.anchor = V(m["anchor"]); h.ground = V(m["ground"]); h.tunnel = V(m["tunnel"]);
                    h.detect = (float)m["detect"]; h.interval = (float)m["interval"]; h.maxAlive = (int)m["maxAlive"]; h.maxPerCycle = (int)m["maxPerCycle"];
                    h.reinforcementPrefab = enemyPrefab; h.lootMaterial = lootMat; h.body = body;
                    h.hanging = Sprite("Hangzzer_1"); h.whistling = Sprite("Hangzzer_0");
                    // E12 (10 nov): piezas separadas para la animación en cinco pasos; el cable ya no se usa.
                    h.hangBody = Sprite("HangzzerSeparadoColgado_0"); h.hangBrowLeft = Sprite("HangzzerSeparadoColgado_1"); h.hangBrowRight = Sprite("HangzzerSeparadoColgado_2"); h.hangArmRed = Sprite("HangzzerSeparadoColgado_3"); h.hangArmBlack = Sprite("HangzzerSeparadoColgado_4");
                    h.whistleBody = Sprite("HangzzerSeparadoSilbando_0"); h.whistleBrowLeft = Sprite("HangzzerSeparadoSilbando_1"); h.whistleBrowRight = Sprite("HangzzerSeparadoSilbando_2"); h.whistleArmRed = Sprite("HangzzerSeparadoSilbando_3"); h.whistleArmBlack = Sprite("HangzzerSeparadoSilbando_4");
                    if (body) { body.sprite = h.hanging; body.transform.localPosition = Vector3.zero; }
                    // Sin «Cable del Hangzzer»: lo sostiene su brazo rojo (E12).
                }
            }

            foreach (var e in room["enemies"] ?? new JArray())
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab); go.name = (string)e["id"]; go.transform.position = V(e["pos"]);
                var loot = go.AddComponent<M01EnemyLoot>(); loot.material = lootMat; loot.referenceLevel = (int)plan["level"];
                if ((bool?)e["escortOnly"] ?? false) go.AddComponent<M01EscortOnly>(); // 13 nov (N3 v4, E26)
                string kind = (string)e["type"] ?? "Resisworm";
                if (kind != "Resisworm")
                {
                    var figure = go.GetComponentInChildren<M01EnemySprite>(); var body = figure ? figure.body : null; if (figure) Object.DestroyImmediate(figure);
                    var enemy = go.GetComponent<AfterglowEnemy>();
                    if (kind == "Gasplode") { enemy.maxHealth = 1; loot.baseExperience = 2; var g = go.AddComponent<M01Gasplode>(); g.body = body; g.idle = Sprite("Gasplode_0"); g.alert = Sprite("Gasplode_1"); g.blast = Sprite("Gasplode_2"); if (body) body.sprite = g.idle; }
                    else if (kind == "Lighmet") { enemy.maxHealth = 4; enemy.floating = e["hover"] != null; loot.baseExperience = 5; var lm = go.AddComponent<M01Lighmet>(); lm.body = body; lm.idle = Sprite("Lighmet_2"); lm.cast = Sprite("Lighmet_0"); lm.fireball = Sprite("Lighmet_1"); /* E11: arte nuevo; 0 boca abierta, 1 bola, 2 boca cerrada */ if (body) { body.sprite = lm.idle; body.transform.localScale *= .8f; } }
                    else if (kind == "Drilly")
                    {
                        enemy.maxHealth = 3; loot.baseExperience = 4; var dr = go.AddComponent<M01Drilly>(); dr.body = body;
                        if (body) { body.sprite = Sprite("Drilly_0"); body.transform.localScale *= .5f; }
                        var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(mound.GetComponent<Collider>()); mound.name = "Montículo"; mound.transform.SetParent(go.transform, false);
                        mound.transform.localPosition = new Vector3(0, .05f, 0); mound.transform.localScale = new Vector3(1.1f, .35f, .9f); mound.GetComponent<MeshRenderer>().sharedMaterial = Material("Earth"); dr.mound = mound.transform;
                    }
                }
            }

            foreach (JObject m in (room["mechanisms"] ?? new JArray()).Cast<JObject>().Where(m => (string)m["type"] == "squad"))
            {
                var go = new GameObject("Cuadrilla · " + (string)m["event"]); go.transform.SetParent(stage.transform, false);
                var sq = go.AddComponent<M01SquadGate>(); sq.eventId = (string)m["event"];
                var ids = m["enemies"].Select(x => (string)x).ToList();
                sq.squad = Object.FindObjectsByType<AfterglowEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(e => ids.Contains(e.name)).ToArray();
                if (sq.squad.Length != ids.Count) throw new Exception("Cuadrilla incompleta en " + id + ": " + sq.squad.Length + "/" + ids.Count);
            }
            foreach (JObject n in room["npcs"] ?? new JArray())
            {
                string kind = (string)n["kind"];
                var go = new GameObject((string)n["label"]); go.transform.SetParent(stage.transform, false); go.transform.position = V(n["pos"]);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = ((string)n["id"]).StartsWith("PLATICIO") ? Actor("Actor_Hijo") : Actor("Actor_Minero");
                string[] lines = n["lines"]?.Select(x => (string)x).ToArray();
                if (kind == "story")
                {
                    var sp = go.AddComponent<M01StoryPoint>(); sp.dialogue = dialogue; sp.eventId = (string)n["event"]; sp.lineIds = lines; sp.automatic = (bool?)n["automatic"] ?? false; sp.radius = (float?)n["radius"] ?? 2.4f; sp.giftLevel = (string)n["gift"];
                    // E19 (10 nov): las instrucciones de Platicio empiezan al entrar en la sala, sin esperar a que el jugador se acerque.
                    if ((string)n["id"] == "PLATICIO" && sp.automatic) sp.radius = 80;
                    if ((bool?)n["follow"] ?? false) go.AddComponent<M01Follower>(); // N6 v2 (E31): te sigue por el corredor
                    // E25: un punto oculto (marca del equipo) solo habla la primera vez; no se repite con E.
                    if (!((bool?)n["hidden"] ?? false)) { var talk = go.AddComponent<M01DialoguePoint>(); talk.dialogue = dialogue; talk.lineIds = new[] { lines.Last() }; talk.radius = 2.2f; }
                }
                else if (kind == "quest")
                {
                    var q = go.AddComponent<M01QuestNPC>(); q.dialogue = dialogue; q.questId = (string)n["quest"]; q.startLine = (string)n["start"]; q.endLine = (string)n["end"]; q.npcName = (string)n["label"];
                    q.requiredEvents = n["requiredEvents"]?.Select(x => (string)x).ToArray(); q.requiredItem = (string)n["requiredItem"]; q.offeringReward = (int?)n["offerings"] ?? 1; q.moneyReward = (int?)n["money"] ?? 0; q.requiredCount = (int?)n["requiredCount"] ?? 3;
                    q.paidLines = n["paidLines"]?.Select(x => (string)x).ToArray();
                }
                else if (kind == "talk") { var t = go.AddComponent<M01DialoguePoint>(); t.dialogue = dialogue; t.lineIds = lines; t.radius = 2.2f; }
                else if (kind == "escort") { var es = go.AddComponent<M01EscortNPC>(); es.dialogue = dialogue; es.questId = (string)n["quest"]; es.deliverScene = (string)n["deliverScene"]; es.deliverEvent = (string)n["event"]; es.lineIds = lines; es.homeScene = id; }
                else if (kind == "investigation") { var inv = go.AddComponent<M01Investigation>(); inv.dialogue = dialogue; inv.index = (int)n["index"]; inv.lineIds = lines; inv.requiredEvent = (string)n["requiredEvent"]; }
                else if (kind == "cartStart" || kind == "cartArrival")
                {
                    var cm = go.AddComponent<M01CartMiner>(); cm.dialogue = dialogue; cm.arrivalRole = kind == "cartArrival"; cm.threshold = (int?)n["threshold"] ?? 18;
                    // 15 nov (N5 v3): vagoneta colocada en el botón, textos de inicio, de «falta el carro» y de repetir; el recorrido empieza en E1.
                    cm.requiredEvent = (string)n["requiredEvent"];
                    if (lines != null) cm.lines = lines;
                    if (n["lockedLines"] != null) cm.lockedLines = n["lockedLines"].Select(x => (string)x).ToArray();
                    if (n["retryLines"] != null) cm.retryLines = n["retryLines"].Select(x => (string)x).ToArray();
                    var firstRide = plan["rooms"].FirstOrDefault(r => (bool?)r["ride"] ?? false);
                    if (firstRide != null) { cm.rideScene = (string)firstRide["id"]; cm.rideStart = V(firstRide["entry"]); }
                }
                if ((bool?)n["hidden"] ?? false) { sr.enabled = false; continue; }
                var npcLabel = Label((string)n["label"] + (kind == "story" && ((bool?)n["automatic"] ?? false) ? "" : "  [E]"), V(n["pos"]) + Vector3.up * 2.6f);
                if (n["visibleEvent"] != null) { var vis = go.AddComponent<M01EventVisible>(); vis.eventId = (string)n["visibleEvent"]; vis.extra = new[] { npcLabel.gameObject }; vis.colliders = true; }
                // 17 nov (diseñador): personaje que desaparece cuando ocurre un evento (Platicio de N03S01 tras los botones).
                if (n["hideEvent"] != null) { var hid = go.AddComponent<M01EventVisible>(); hid.eventId = (string)n["hideEvent"]; hid.hideWhenEvent = true; hid.extra = new[] { npcLabel.gameObject }; hid.colliders = true; }
                if (kind == "escort") go.GetComponent<M01EscortNPC>().label = npcLabel.gameObject;
            }

            if ((bool?)room["ride"] ?? false) BuildRideLanes(room, stage.transform, player, Piece); // 15 nov (N5 v3): el recorrido de una sola vía se retiró
            if (room["arena"] != null) BuildBoss(room, stage.transform, player, dialogue, enemyPrefab, lootMat, Piece);
            if (room["props"]?["rescueDoor"] != null) { var rd = new GameObject("Puerta de los atrapados").AddComponent<M01RescueDoor>(); rd.transform.SetParent(stage.transform, false); rd.transform.position = V(room["props"]["rescueDoor"]) + new Vector3(0, 0, -.8f); rd.dialogue = dialogue; Label("Puerta de los atrapados  [E]", V(room["props"]["rescueDoor"]) + Vector3.up * 3.2f); }
            if (room["props"]?["rescueDoor"] != null) { var arenaRoom = plan["rooms"].FirstOrDefault(r => r["arena"] != null); var rdoor = Object.FindAnyObjectByType<M01RescueDoor>(); if (arenaRoom != null && rdoor) rdoor.arenaArrival = V(arenaRoom["entry"]); }
            if (room["props"]?["rescueMiners"] != null)
            {
                // N6 v2 (E30): mineros detrás de la puerta (fuera de la vista) que salen al abrirla y huyen; punta del taladro en la pared.
                var rd2 = Object.FindAnyObjectByType<M01RescueDoor>(); var pr = room["props"];
                var ms = new List<Transform>(); var outs = new List<Vector3>();
                foreach (var mm in pr["rescueMiners"]) { var go = new GameObject((string)mm[3]).AddComponent<SpriteRenderer>(); go.transform.SetParent(stage.transform, false); go.transform.position = new Vector3((float)mm[0], (float)mm[1], (float)mm[2]); go.sprite = Actor("Actor_Minero"); ms.Add(go.transform); }
                foreach (var oo in pr["rescueOut"]) outs.Add(V(oo));
                rd2.miners = ms.ToArray(); rd2.minersOut = outs.ToArray(); rd2.breach = V(pr["breach"]);
                var tipHolder = new GameObject("Punta del taladro en la pared").transform; tipHolder.SetParent(stage.transform, false); tipHolder.rotation = Quaternion.LookRotation(Vector3.back);
                var tipModel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Bosses/Mundo 1 - PerforAudora/PerforAudora_Corregido.fbx")); tipModel.transform.SetParent(tipHolder, false);
                PrefabUtility.UnpackPrefabInstance(tipModel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                tipModel.transform.localScale = Vector3.one * 4; tipModel.transform.localRotation = Quaternion.Euler(0, -90, 0); // eje largo X del FBX → +Z del soporte (hacia la cámara)
                var tb = tipModel.GetComponentInChildren<MeshRenderer>().bounds; tipModel.transform.position += tipHolder.position - tb.center;
                var dm = AssetDatabase.LoadAssetAtPath<Material>(Modelado + "PerforAudora.mat"); foreach (var r in tipModel.GetComponentsInChildren<MeshRenderer>()) if (dm) r.sharedMaterial = dm;
                rd2.drillTip = tipHolder;
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return id + ": montado (" + layout["boxes"].Count() + " colliders, " + (room["doors"]?.Count() ?? 0) + " puertas, " + (room["enemies"]?.Count() ?? 0) + " enemigos, " + (room["npcs"]?.Count() ?? 0) + " personajes).";
        }

        /// <summary>N6 v2: separa la malla del taladro en cuerpo y punta (triángulos con los tres vértices en x ≥ corte).</summary>
        static void SplitMesh(Mesh src, float cut, out Mesh body, out Mesh tip)
        {
            var v = src.vertices; var t = src.triangles; var bt = new List<int>(); var tt = new List<int>();
            for (int i = 0; i < t.Length; i += 3) (v[t[i]].x >= cut && v[t[i + 1]].x >= cut && v[t[i + 2]].x >= cut ? tt : bt).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            body = Sub(src, bt, src.name + "_Cuerpo"); tip = Sub(src, tt, src.name + "_Punta");
        }
        static Mesh Sub(Mesh src, List<int> tris, string name)
        {
            var map = new Dictionary<int, int>(); var v = src.vertices; var n = src.normals; var uv = src.uv; var tg = src.tangents; var col = src.colors;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var ntg = new List<Vector4>(); var ncol = new List<Color>(); var nt = new int[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                int o = tris[i];
                if (!map.TryGetValue(o, out int k)) { k = nv.Count; map[o] = k; nv.Add(v[o]); if (n.Length > 0) nn.Add(n[o]); if (uv.Length > 0) nuv.Add(uv[o]); if (tg.Length > 0) ntg.Add(tg[o]); if (col.Length > 0) ncol.Add(col[o]); }
                nt[i] = k;
            }
            var m = new Mesh { name = name, indexFormat = nv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(nv); if (nn.Count > 0) m.SetNormals(nn); if (nuv.Count > 0) m.SetUVs(0, nuv); if (ntg.Count > 0) m.SetTangents(ntg); if (ncol.Count > 0) m.SetColors(ncol);
            m.SetTriangles(nt, 0); m.RecalculateBounds(); return m;
        }

        static void BuildBoss(JObject room, Transform stage, AfterglowPlayer player, M01Dialogue dialogue, GameObject enemyPrefab, Material lootMat, Func<string, Transform> exportPiece)
        {
            var a = room["arena"]; var center = V(a["center"]); float radius = (float)a["radius"];
            TextMeshPro Label(string text, Vector3 p)
            {
                var t = new GameObject(text).AddComponent<TextMeshPro>(); t.transform.SetParent(stage, false); t.transform.position = p;
                t.font = dialogue.body.font; t.fontSize = 2.1f; t.alignment = TextAlignmentOptions.Center; t.text = text; t.color = new Color(1f, .93f, .78f);
                t.rectTransform.sizeDelta = new Vector2(8, 1.2f); t.gameObject.AddComponent<M01WorldHint>(); return t;
            }
            // Suelo y pared circular continua (colliders); el visual viene del FBX de la arena.
            // N6 v2 (16 nov): radio 25; el tramo de pared del pasillo de la vagoneta (este) se retira al abrirlo en el cierre.
            var floor = new GameObject("Suelo de la arena").AddComponent<BoxCollider>(); floor.transform.SetParent(stage, false); floor.transform.position = center + Vector3.down * 1.5f; floor.size = new Vector3(radius * 2 + 4, 3, radius * 2 + 4);
            var pa = a["passage"]; float pz0 = pa != null ? (float)pa["z"][0] : 0, pz1 = pa != null ? (float)pa["z"][1] : 0;
            var passageWall = new List<GameObject>();
            int wallCount = Mathf.Max(40, Mathf.CeilToInt(2 * Mathf.PI * radius / 1.6f));
            for (int i = 0; i < wallCount; i++)
            {
                float ang = i / (float)wallCount * Mathf.PI * 2; var w = new GameObject("Pared " + i).AddComponent<BoxCollider>(); w.transform.SetParent(stage, false);
                w.transform.position = center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (radius + .3f) + Vector3.up * 2; w.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang))); w.size = new Vector3(1.8f, 4.5f, .6f);
                float wz = Mathf.Sin(ang) * radius; if (pa != null && Mathf.Cos(ang) > 0 && wz >= pz0 - .8f && wz <= pz1 + .8f) { w.name = "Pared del pasillo " + i; passageWall.Add(w.gameObject); }
            }
            GameObject passageLights = null;
            if (pa != null)
            {
                float px0 = (float)pa["x"][0], px1 = (float)pa["x"][1];
                var pass = new GameObject("Pasillo de la vagoneta").transform; pass.SetParent(stage, false);
                void Box(string n, Vector3 c, Vector3 s) { var b = new GameObject(n).AddComponent<BoxCollider>(); b.transform.SetParent(pass, false); b.transform.position = c; b.size = s; }
                Box("Suelo del pasillo", new Vector3((px0 - 1.5f + px1) / 2, -1.5f, (pz0 + pz1) / 2), new Vector3(px1 - px0 + 1.5f, 3, pz1 - pz0));
                Box("Pared norte del pasillo", new Vector3((px0 + px1) / 2, 2.2f, pz1 + .5f), new Vector3(px1 - px0 + 2, 4.5f, 1));
                Box("Pared sur del pasillo", new Vector3((px0 + px1) / 2, 2.2f, pz0 - .5f), new Vector3(px1 - px0 + 2, 4.5f, 1));
                Box("Fondo del pasillo", new Vector3(px1 + .6f, 2.2f, (pz0 + pz1) / 2), new Vector3(1.2f, 4.5f, pz1 - pz0 + 2));
                passageLights = new GameObject("Luces del pasillo"); passageLights.transform.SetParent(pass, false);
                foreach (float lx in new[] { px0 + 3, px0 + 8, px1 - 2 })
                { var l = new GameObject("Luz del pasillo").AddComponent<Light>(); l.transform.SetParent(passageLights.transform, false); l.transform.position = new Vector3(lx, 3.2f, (pz0 + pz1) / 2); l.type = LightType.Point; l.range = 9; l.intensity = 2.2f; l.color = new Color(1f, .78f, .5f); }
                var visualWall = exportPiece("PasilloPared"); if (visualWall) passageWall.Add(visualWall.gameObject);
            }
            // PerforAudora (N6 v2): × 12 del FBX corregido (13,9 × 5,1 × 5,4 m), punta separada que gira sobre el eje largo.
            float drillScale = (float?)a["drillScale"] ?? 4f, tipCut = (float?)a["tipCut"] ?? .29f;
            var drillRoot = new GameObject("PerforAudora"); drillRoot.transform.SetParent(stage, false); drillRoot.transform.position = V(a["drill"]);
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Bosses/Mundo 1 - PerforAudora/PerforAudora_Corregido.fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset); model.transform.SetParent(drillRoot.transform, false);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var mf = model.GetComponentInChildren<MeshFilter>(); var verts = mf.sharedMesh.vertices; var b = mf.sharedMesh.bounds;
            // La punta es el extremo del eje largo con menor sección.
            int axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
            float lo = float.MaxValue, hi = float.MinValue; foreach (var v in verts) { lo = Mathf.Min(lo, v[axis]); hi = Mathf.Max(hi, v[axis]); }
            float spreadLo = 0, spreadHi = 0; foreach (var v in verts) { var o = v - b.center; o[axis] = 0; if (v[axis] < lo + (hi - lo) * .08f) spreadLo = Mathf.Max(spreadLo, o.magnitude); if (v[axis] > hi - (hi - lo) * .08f) spreadHi = Mathf.Max(spreadHi, o.magnitude); }
            var tipLocal = Vector3.zero; tipLocal[axis] = spreadLo < spreadHi ? -1 : 1;
            var tipWorld = mf.transform.TransformDirection(tipLocal); tipWorld.y = 0;
            model.transform.localScale = Vector3.one * drillScale;
            model.transform.localRotation = Quaternion.FromToRotation(tipWorld.normalized, Vector3.forward) * model.transform.localRotation;
            // Punta separada: triángulos con los tres vértices más allá del corte (espacio de la malla, eje largo X).
            Transform tipPivot = null;
            if (axis == 0 && tipLocal.x > 0)
            {
                SplitMesh(mf.sharedMesh, tipCut, out var bodyMesh, out var tipMesh);
                string dir = Modelado + "Nivel6/"; Directory.CreateDirectory(dir);
                foreach (var (m, n) in new[] { (bodyMesh, "PerforAudora_Cuerpo"), (tipMesh, "PerforAudora_Punta") }) { AssetDatabase.DeleteAsset(dir + n + ".asset"); AssetDatabase.CreateAsset(m, dir + n + ".asset"); }
                mf.sharedMesh = bodyMesh;
                tipPivot = new GameObject("Punta (gira)").transform; tipPivot.SetParent(mf.transform, false); tipPivot.localPosition = new Vector3(tipCut, b.center.y, b.center.z);
                var tipGo = new GameObject("Malla de la punta", typeof(MeshFilter), typeof(MeshRenderer)); tipGo.transform.SetParent(tipPivot, false); tipGo.transform.localPosition = -tipPivot.localPosition;
                tipGo.GetComponent<MeshFilter>().sharedMesh = tipMesh;
            }
            Bounds All() { var rs = model.GetComponentsInChildren<MeshRenderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); return bb; }
            var bounds = All(); model.transform.position += new Vector3(drillRoot.transform.position.x - bounds.center.x, drillRoot.transform.position.y - bounds.min.y + .1f, drillRoot.transform.position.z - bounds.center.z);
            bounds = All();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Bosses/Mundo 1 - PerforAudora/PerforAudora_Corregido_Color.png");
            var drillMat = AssetDatabase.LoadAssetAtPath<Material>(Modelado + "PerforAudora.mat");
            if (!drillMat) { drillMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); drillMat.SetTexture("_BaseMap", tex); drillMat.SetFloat("_Smoothness", .55f); drillMat.SetFloat("_Metallic", .5f); AssetDatabase.CreateAsset(drillMat, Modelado + "PerforAudora.mat"); }
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = drillMat;
            float front = bounds.max.z - drillRoot.transform.position.z, back = drillRoot.transform.position.z - bounds.min.z, half = bounds.extents.x, top = bounds.max.y - drillRoot.transform.position.y;
            var body = drillRoot.AddComponent<BoxCollider>(); body.center = new Vector3(0, top * .45f, (front - back) / 2); body.size = new Vector3(half * 2 * .92f, top * .9f, (front + back) * .9f);
            var warning = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(warning.GetComponent<Collider>()); warning.name = "Aviso de embestida"; warning.transform.SetParent(drillRoot.transform, false);
            warning.transform.localPosition = new Vector3(0, .03f, front + 3); warning.transform.localScale = new Vector3(half * 2, .02f, 6f); warning.GetComponent<MeshRenderer>().sharedMaterial = Material("Rose");
            // Resistencias montadas apoyadas sobre el lomo: dos filas a lo largo del cuerpo (5, 7 y 10 por fase).
            var mounted = new GameObject("Resistencias montadas").transform; mounted.SetParent(drillRoot.transform, false);
            int maxGroup = a["groups"] != null ? a["groups"].Max(x => (int)x) : 4; float bodyTop = top - .15f;
            for (int i = 0; i < maxGroup; i++)
            {
                var s = new GameObject("Resistencia " + i).AddComponent<SpriteRenderer>(); s.transform.SetParent(mounted, false);
                int col = i / 2, cols = (maxGroup + 1) / 2; float zz = Mathf.Lerp(-back + 1.6f, front - (drillScale >= 8 ? 5.2f : 1.4f), cols > 1 ? col / (float)(cols - 1) : .5f);
                s.transform.localPosition = new Vector3(i % 2 == 0 ? -.8f : .8f, bodyTop, zz); s.sprite = Sprite("Resisworm_1"); s.transform.localScale = Vector3.one * (drillScale >= 8 ? 1.0f : .7f);
            }
            var toEntry = V(room["entry"]) - V(a["drill"]); toEntry.y = 0; drillRoot.transform.rotation = Quaternion.LookRotation(toEntry.normalized, Vector3.up);
            var drill = drillRoot.AddComponent<M01BossDrill>(); drill.model = model.transform; drill.tip = tipPivot; drill.tipAxis = Vector3.right; drill.warning = warning.transform; drill.arenaCenter = center; drill.arenaRadius = radius - .4f;
            drill.frontReach = front; drill.backReach = back; drill.halfWidth = half; drill.hurtLength = (front + back) * .4f; // punta y anillo
            // Altar de batalla, cornisa de Platicio y cierre.
            var altar = new GameObject("Altar de la arena").transform; altar.SetParent(stage, false); altar.position = V(a["altar"]);
            var altarCol = altar.gameObject.AddComponent<BoxCollider>(); altarCol.center = new Vector3(0, .5f, 0); altarCol.size = new Vector3(1.4f, 1f, 1.4f);
            // 11 nov: AltarTio del diseñador, del mismo tamaño que en N1; se recorta el pedestal provisional del modelo de la arena.
            M01Models.CutAround(V(a["altar"]), .95f, V(a["altar"]).y + 2f, "N06S02_Altar");
            if (a["pedestalProvisional"] != null) M01Models.CutAround(V(a["pedestalProvisional"]), .95f, V(a["pedestalProvisional"]).y + 2f, "N06S02_PedestalAntiguo");
            M01Models.Place("AltarTio", altar, V(a["altar"]), 0, M01Models.AltarHeight, 180);
            altarCol.center = new Vector3(0, M01Models.AltarHeight / 2, 0); altarCol.size = new Vector3(1.6f, M01Models.AltarHeight, 1.6f);
            Label("Altar de la arena  [E]", V(a["altar"]) + Vector3.up * (M01Models.AltarHeight + .45f));
            var ledge = new GameObject("Platicio en la cornisa").AddComponent<SpriteRenderer>(); ledge.transform.SetParent(stage, false); ledge.transform.position = V(a["ledge"]); ledge.sprite = Actor("Actor_Hijo");
            Label("Platicio", V(a["ledge"]) + Vector3.up * 2.6f);
            var ending = new GameObject("Cierre del mundo").AddComponent<M01Ending>(); ending.transform.SetParent(stage, false); ending.dialogue = dialogue; ending.sonSprite = Actor("Actor_Hijo");
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(piece.GetComponent<Collider>()); piece.name = "Pieza dorada"; piece.transform.SetParent(stage, false); piece.transform.position = V(a["drill"]) + Vector3.up * .5f; piece.transform.localScale = new Vector3(.8f, .5f, .5f); piece.GetComponent<MeshRenderer>().sharedMaterial = Material("Lamp");
            var glow = new GameObject("Brillo de la pieza").AddComponent<Light>(); glow.transform.SetParent(piece.transform, false); glow.type = LightType.Point; glow.range = 4; glow.intensity = 2.5f; glow.color = new Color(1, .8f, .35f);
            var pieceLabel = Label("Pieza dorada  [E]", V(a["drill"]) + Vector3.up * 1.8f); pieceLabel.transform.SetParent(piece.transform, true); ending.piece = piece;
            var captain = new GameObject("Capitán de minas").AddComponent<SpriteRenderer>(); captain.transform.SetParent(stage, false); captain.transform.position = V(a["captain"]); captain.sprite = Actor("Actor_Minero"); captain.transform.localScale = Vector3.one * 1.1f; ending.captain = captain.gameObject;
            var cart = new GameObject("Vagoneta escondida").transform; cart.SetParent(stage, false); cart.position = V(a["cart"]);
            foreach (var (pos, scale, mat) in new[] { (new Vector3(0, .55f, 0), new Vector3(1.4f, .6f, 1f), "CartBody"), (new Vector3(0, .88f, 0), new Vector3(1.5f, .08f, 1.1f), "Iron") }) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(cart, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.GetComponent<MeshRenderer>().sharedMaterial = Material(mat); }
            M01Models.HideProvisional(cart); M01Models.Place("VagonetaVacia", cart, cart.position, 1.5f);
            var cartLabel = Label("Vagoneta  [E]", V(a["cart"]) + Vector3.up * 2.4f); cartLabel.transform.SetParent(cart, true); ending.cart = cart.gameObject;
            var end = new GameObject("Destino de la vagoneta").transform; end.SetParent(stage, false); end.position = V(a["cartEnd"]); ending.cartPath = end;
            var miner = new GameObject("Minero de la lona").AddComponent<SpriteRenderer>(); miner.transform.SetParent(stage, false); miner.transform.position = V(a["cartMiner"]); miner.sprite = Actor("Actor_Minero");
            var talk = miner.gameObject.AddComponent<M01DialoguePoint>(); talk.dialogue = dialogue; talk.lineIds = new[] { "FIN.17B" }; var minerLabel = Label("Minero  [E]", V(a["cartMiner"]) + Vector3.up * 2.6f); minerLabel.transform.SetParent(miner.transform, true); ending.cartMiner = miner.gameObject;
            // N6 v2: pasillo de la vagoneta, Platicio de la cornisa (baja junto al jugador en el cierre) y grupos 5, 7 y 10.
            ending.passageWall = passageWall.ToArray(); ending.passageLights = passageLights; ending.platicio = ledge.transform;
            var arena = stage.gameObject.AddComponent<M01BossArena>(); arena.dialogue = dialogue; arena.drill = drill; arena.altar = altar; arena.sonLedge = ledge.transform; arena.ending = ending;
            if (a["groups"] != null) arena.groupSizes = a["groups"].Select(x => (int)x).ToArray();
            arena.drillySprite = Sprite("Drilly_0"); arena.moundMaterial = Material("Earth"); // 16 nov: Drillys en las fases 2 y 3
            arena.resistancePrefab = enemyPrefab; arena.warnMaterial = Material("Rose"); arena.rockMaterial = Material("Slate"); arena.offeringMaterial = Material("LeafLight"); arena.lootMaterial = lootMat; arena.center = center; arena.radius = radius - 1;
            player.GetComponent<M01PlayerRules>().sonSprite = Actor("Actor_Hijo");
        }

        /// <summary>
        /// 15 nov (N5 v3): recorrido en tres vías (z +2,2 fondo, 0 centro, −2,2 frente). Los tramos y caballetes vienen del FBX;
        /// los tramos que crujen son piezas «Crumble_k». Aquí se crean la vagoneta, rocas, topes, minerales, paquete, rocas del
        /// techo con su sombra, el frente del derrumbe y los Lighmet en pasada, y se copian los datos a M01MineCartRide.
        /// </summary>
        static void BuildRideLanes(JObject room, Transform stage, AfterglowPlayer player, Func<string, Transform> piece)
        {
            float[] laneZ = M01MineCartRide.LaneZ;
            var segs = room["track"].Select(t => new M01MineCartRide.Seg { lane = (int)t[0], x0 = (float)t[1], x1 = (float)t[2], y0 = (float)t[3], y1 = (float)t[4], crumble = (int)t[5] }).ToList();
            float Rail(int lane, float x) { float? best = null; foreach (var s in segs) if (s.lane == lane && x >= s.x0 && x <= s.x1) { float v = s.y0 + (s.y1 - s.y0) * (x - s.x0) / Mathf.Max(1e-6f, s.x1 - s.x0); if (!best.HasValue || v > best) best = v; } return best ?? 0; }
            var entry = V(room["entry"]);
            var cart = new GameObject("Vagoneta").transform; cart.SetParent(stage, false); cart.position = new Vector3(entry.x, Rail(1, entry.x), 0);
            void Part(PrimitiveType type, Vector3 pos, Vector3 scale, string mat) { var g = GameObject.CreatePrimitive(type); Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(cart, false); g.transform.localPosition = pos; g.transform.localScale = scale; if (type == PrimitiveType.Cylinder) g.transform.localRotation = Quaternion.Euler(90, 0, 0); g.GetComponent<MeshRenderer>().sharedMaterial = Material(mat); }
            Part(PrimitiveType.Cube, new Vector3(0, .55f, 0), new Vector3(1.4f, .6f, 1f), "CartBody"); Part(PrimitiveType.Cube, new Vector3(0, .88f, 0), new Vector3(1.5f, .08f, 1.1f), "Iron");
            foreach (var dx in new[] { -.45f, .45f }) foreach (var dz in new[] { -.5f, .5f }) Part(PrimitiveType.Cylinder, new Vector3(dx, .22f, dz), new Vector3(.42f, .05f, .42f), "Iron");
            M01Models.HideProvisional(cart); M01Models.Place("VagonetaVacia", cart, cart.position, 1.5f);
            var ride = stage.gameObject.AddComponent<M01MineCartRide>(); ride.cart = cart; ride.startX = entry.x; ride.segments = segs;
            var rs = room["rideSettings"]; ride.endX = (float)rs["endX"]; ride.sceneIndex = (int)rs["index"]; ride.nextScene = (string)rs["next"];
            ride.lastScene = rs["arrival"] != null && rs["arrival"].Type != JTokenType.Null;
            if (ride.lastScene) { ride.arrivalScene = ride.nextScene; ride.arrival = V(rs["arrival"]); }
            else ride.nextEntry = V(plan["rooms"].First(r => (string)r["id"] == ride.nextScene)["entry"]);
            GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, string mat)
            { var g = GameObject.CreatePrimitive(type); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = name; g.transform.SetParent(stage, false); g.transform.position = pos; g.transform.localScale = scale; g.GetComponent<MeshRenderer>().sharedMaterial = Material(mat); return g; }
            int k = 0;
            foreach (var c in room["crumble"])
            {
                var cr = new M01MineCartRide.Crumble { lane = (int)c[0], x0 = (float)c[1], x1 = (float)c[2], warnX = (float)c[3], delay = (float)c[4], piece = piece("Crumble_" + k) };
                if (cr.piece) { cr.piece.name = "Tramo que cruje " + k; foreach (var mr in cr.piece.GetComponentsInChildren<MeshRenderer>()) if (mr.sharedMaterial && mr.sharedMaterial.name.StartsWith("Oak")) mr.sharedMaterial = Material("Cracked"); }
                ride.crumbles.Add(cr); k++;
            }
            foreach (var o in room["obstacles"])
            {
                int lane = (int)o[0]; float x = (float)o[1]; bool tope = (string)o[2] == "tope"; float h = (float)o[3]; float y = Rail(lane, x);
                var g = tope ? Prim(PrimitiveType.Cube, "Tope de fin de vía", new Vector3(x, y + h / 2, laneZ[lane]), new Vector3(.5f, h, 1.4f), "Rose")
                             : Prim(PrimitiveType.Cube, "Roca en la vía", new Vector3(x, y + .35f, laneZ[lane]), new Vector3(.8f, .7f, 1.2f), "Slate");
                ride.obstacles.Add(new M01MineCartRide.Obstacle { lane = lane, x = x, h = h, tope = tope, visual = g.transform });
            }
            var crystal = Material("Crystal");
            foreach (var m in room["minerals"])
            {
                var g = Prim(PrimitiveType.Cube, "Mineral suspendido", new Vector3((float)m[1], (float)m[2], laneZ[(int)m[0]]), Vector3.one * .38f, "Crystal");
                g.transform.rotation = Quaternion.Euler(45, 0, 45); g.GetComponent<MeshRenderer>().sharedMaterial = crystal; ride.minerals.Add(new M01MineCartRide.Pickup { lane = (int)m[0], t = g.transform });
            }
            if (room["package"] != null)
            {
                var pk = room["package"]; var g = Prim(PrimitiveType.Cube, "Paquete de la vía", new Vector3((float)pk[1], (float)pk[2], laneZ[(int)pk[0]]), new Vector3(.6f, .45f, .45f), "Trim");
                ride.package = new M01MineCartRide.Pickup { lane = (int)pk[0], t = g.transform };
                var glow = new GameObject("Brillo del paquete").AddComponent<Light>(); glow.transform.SetParent(g.transform, false); glow.type = LightType.Point; glow.range = 3.5f; glow.intensity = 2f; glow.color = new Color(1f, .8f, .4f);
            }
            foreach (var rf in room["rockfall"])
            {
                int lane = (int)rf[0]; float x = (float)rf[1]; float y = Rail(lane, x);
                var rock = Prim(PrimitiveType.Cube, "Roca del techo", new Vector3(x, y + 8, laneZ[lane]), new Vector3(.9f, .9f, 1.1f), "Slate"); rock.transform.rotation = Quaternion.Euler(8, 20, 5); rock.SetActive(false);
                var shadow = Prim(PrimitiveType.Cylinder, "Sombra de la roca", new Vector3(x, y + .04f, laneZ[lane]), new Vector3(.6f, .02f, .5f), "Deep"); shadow.SetActive(false);
                ride.rockfalls.Add(new M01MineCartRide.RockFall { lane = lane, x = x, trigger = (float)rf[2], rock = rock.transform, shadow = shadow.transform });
            }
            foreach (var p in room["lighmet"]) ride.passes.Add(new M01MineCartRide.Pass { xIn = (float)p[0], duration = (float)p[1], every = (float)p[2], warn = (float)p[3] });
            ride.lighmetIdle = Sprite("Lighmet_2"); ride.lighmetCast = Sprite("Lighmet_0"); ride.fireballSprite = Sprite("Lighmet_1"); ride.markerMaterial = Material("Rose");
            foreach (var ch in room["chase"])
            {
                // 16 nov (diseñador): el derrumbe es una roca gigante que rueda detrás de la vagoneta (ocupa las tres vías).
                var front = new GameObject("Roca gigante que persigue").transform; front.SetParent(stage, false);
                float R = M01MineCartRide.BoulderRadius;
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(ball.GetComponent<Collider>()); ball.name = "Roca"; ball.transform.SetParent(front, false);
                ball.transform.localScale = new Vector3(2 * R, 2 * R, 2 * R * 1.05f); ball.GetComponent<MeshRenderer>().sharedMaterial = Material("Slate");
                for (int i = 0; i < 10; i++)
                {
                    // Salientes de piedra para que se note que rueda.
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = "Saliente"; g.transform.SetParent(front, false);
                    float a = i * 36 * Mathf.Deg2Rad; g.transform.localPosition = new Vector3(Mathf.Cos(a) * R * .92f, Mathf.Sin(a) * R * .92f, (i % 3 - 1) * R * .55f);
                    g.transform.localRotation = Quaternion.Euler(0, 0, i * 36 + 20); g.transform.localScale = new Vector3(1.0f, .7f, .9f) * (.8f + .25f * (i % 2));
                    g.GetComponent<MeshRenderer>().sharedMaterial = Material(i % 2 == 0 ? "Deep" : "SlateLight");
                }
                front.gameObject.SetActive(false);
                ride.chases.Add(new M01MineCartRide.Chase { x0 = (float)ch[0], x1 = (float)ch[1], speed = (float)ch[2], lag = (float)ch[3], front = front });
            }
            player.transform.position = cart.position + new Vector3(0, .55f, 0);
        }

        /// <summary>14 nov (N4 v3): losas de cristal [x, y, z, ancho, fondo] con collider (cara superior a la cota y) y un contorno tenue que siempre se ve.</summary>
        static void BuildTiles(Transform parent, JArray tiles, string mat, out Collider[] cols, out Renderer[] bodies, string symbol = null)
        {
            var c = new List<Collider>(); var b = new List<Renderer>();
            foreach (var t in tiles)
            {
                float x = (float)t[0], y = (float)t[1], z = (float)t[2], w = (float)t[3], d = (float)t[4];
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube); tile.name = "Losa de cristal"; tile.transform.SetParent(parent, false);
                tile.transform.position = new Vector3(x, y - .2f, z); tile.transform.localScale = new Vector3(w - .06f, .4f, d - .06f); tile.GetComponent<MeshRenderer>().sharedMaterial = Material(mat);
                c.Add(tile.GetComponent<Collider>()); b.Add(tile.GetComponent<MeshRenderer>());
                foreach (var (ox, oz, sx, sz) in new[] { (0f, -d / 2, w, .08f), (0f, d / 2, w, .08f), (-w / 2, 0f, .08f, d), (w / 2, 0f, .08f, d) })
                {
                    var edge = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(edge.GetComponent<Collider>()); edge.name = "Contorno"; edge.transform.SetParent(parent, false);
                    edge.transform.position = new Vector3(x + ox, y - .02f, z + oz); edge.transform.localScale = new Vector3(sx, .05f, sz); edge.GetComponent<MeshRenderer>().sharedMaterial = Material("CrystalFrame");
                }
                if (symbol != null && w >= 2 && d >= 2)
                {
                    var tx = new GameObject("Símbolo").AddComponent<TextMeshPro>(); tx.transform.SetParent(parent, false); tx.transform.position = new Vector3(x, y + .03f, z); tx.transform.rotation = Quaternion.Euler(90, 0, 0);
                    tx.text = symbol; tx.fontSize = 6; tx.alignment = TextAlignmentOptions.Center; tx.color = new Color(1, 1, 1, .85f); tx.rectTransform.sizeDelta = new Vector2(w, d);
                }
            }
            cols = c.ToArray(); bodies = b.ToArray();
        }

        static Material Material(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Modelado + name + ".mat");
            if (mat) return mat;
            var colors = new Dictionary<string, Color> { { "CrystalOn", new Color(.55f, .92f, 1f) }, { "CrystalFrame", new Color(.12f, .32f, .4f) }, { "SunCrystal", new Color(1f, .78f, .32f) }, { "MoonCrystal", new Color(.7f, .55f, 1f) }, { "BridgeDeck", new Color(.52f, .31f, .12f) }, { "LeverArm", new Color(.78f, .46f, .12f) }, { "Counterweight", new Color(.28f, .25f, .31f) }, { "CartBody", new Color(.36f, .22f, .12f) }, { "CartMark", new Color(.95f, .72f, .18f) }, { "Plate", new Color(.62f, .5f, .2f) }, { "GateIron", new Color(.2f, .22f, .25f) }, { "Cracked", new Color(.62f, .55f, .46f) }, { "Vein", new Color(.62f, .30f, .86f) }, { "ButtonOff", new Color(.34f, .31f, .28f) }, { "ButtonOn", new Color(.36f, .9f, .42f) }, { "RedCloth", new Color(.78f, .12f, .1f) } };
            var reference = AssetDatabase.LoadAssetAtPath<Material>(Modelado + "Oak.mat");
            mat = reference ? new Material(reference) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = colors.TryGetValue(name, out var c) ? c : new Color(.5f, .5f, .5f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mat.color);
            // 14 nov (N3 v4): las vetas y el botón encendido brillan un poco para leerse en la penumbra de la mina.
            if (name == "CrystalOn" || name == "SunCrystal" || name == "MoonCrystal" || name == "CrystalFrame") { mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; mat.SetColor("_EmissionColor", mat.color * (name == "CrystalFrame" ? .5f : .9f)); }
            if (name == "Vein" || name == "ButtonOn") { mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; mat.SetColor("_EmissionColor", mat.color * (name == "Vein" ? .55f : 1.1f)); }
            AssetDatabase.CreateAsset(mat, Modelado + name + ".mat");
            return mat;
        }

        static Sprite Actor(string asset) => AssetDatabase.LoadAllAssetsAtPath(Modelado + asset + ".asset").OfType<Sprite>().FirstOrDefault();
        static Sprite Sprite(string pose) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Afterglow/Character/Enemigos/" + pose + ".png");

        /// <summary>Importa las poses como sprites (pivote en los pies; el Hangzzer colgado, en el cable) y viste el prefab Enemy con Resisworm.</summary>
        public static void PrepareEnemySprites()
        {
            foreach (var file in Directory.GetFiles("Assets/Afterglow/Character/Enemigos", "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                string name = Path.GetFileNameWithoutExtension(file);
                bool top = name == "Hangzzer_1";
                if (importer.textureType == TextureImporterType.Sprite && importer.spritePixelsPerUnit == 520) continue;
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
                importer.spritePixelsPerUnit = 520;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)(top ? SpriteAlignment.TopCenter : SpriteAlignment.BottomCenter); importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            const string prefabPath = "Assets/Afterglow/Prefabs/Enemy.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var enemy = root.GetComponent<AfterglowEnemy>();
            var figure = root.GetComponentInChildren<M01EnemySprite>(true);
            if (!figure)
            {
                foreach (var mr in enemy.visual.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
                var go = new GameObject("Figura 2D"); go.transform.SetParent(enemy.visual, false);
                var scale = enemy.visual.lossyScale; go.transform.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
                go.transform.position = root.transform.position;
                var sr = go.AddComponent<SpriteRenderer>(); figure = go.AddComponent<M01EnemySprite>(); figure.body = sr; figure.enemy = enemy;
            }
            figure.crouch = Sprite("Resisworm_0"); figure.stand = Sprite("Resisworm_1"); figure.hop = Sprite("Resisworm_2"); figure.body.sprite = figure.crouch;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath); PrefabUtility.UnloadPrefabContents(root);
        }

        static void AddToBuildSettings(IEnumerable<string> paths)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (var p in paths) if (!scenes.Any(s => s.path == p)) scenes.Add(new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
