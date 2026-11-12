using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterglow.M01;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Afterglow.M01.EditorTools
{
    /// <summary>
    /// E14–E17 (10 nov): arma Platicio, los tres mineros y el Capitán Plata sobre el esqueleto por piezas de la bolivianita,
    /// para que compartan sus animaciones (Idle, Walk, Jump, Falling, Attack) y añade Talk (gesto de brazos al hablar).
    ///
    /// Cada pieza del diseñador (Tools/Documentacion/Separar_Piezas_Personajes.py) se importa con la escala y el pivote que la
    /// hacen ocupar el mismo hueco que la pieza equivalente de la bolivianita en reposo. El Capitán Plata solo trae cabeza,
    /// cuerpo entero y brazos: su cuerpo ocupa torso y piernas, y su brazo ocupa brazo y antebrazo.
    /// Salida: Assets/Afterglow/Resources/Personajes/&lt;Nombre&gt;.prefab y animaciones en Character/Animations.
    /// </summary>
    public static class M01CharacterRigBuilder
    {
        const string Pieces = "Assets/Afterglow/Character/Characters/World 1/Piezas/";
        const string Anim = "Assets/Afterglow/Character/Animations/";
        const string Out = "Assets/Afterglow/Resources/Personajes/";
        public static readonly string[] Characters = { "Platicio", "MineroCansado", "MineroVeterano", "MineroPrincipiante", "CapitanPlata" };
        public static readonly Dictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { "Platicio", "Platicio" }, { "MineroCansado", "Minero cansado" }, { "MineroVeterano", "Minero veterano" },
            { "MineroPrincipiante", "Minero principiante" }, { "CapitanPlata", "Capitán Plata" }
        };

        public static string BuildAll()
        {
            if (EditorApplication.isPlaying) throw new System.Exception("Detener Play antes de armar personajes.");
            Directory.CreateDirectory(Out);
            var template = PrefabUtility.LoadPrefabContents("Assets/Afterglow/Prefabs/Player.prefab");
            var player = template.GetComponent<AfterglowPlayer>();
            var body = player.animator.gameObject;
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Anim + "M01_Idle.anim");
            idle.SampleAnimation(body, 0);
            var talk = BuildTalk(body, false);
            var npcController = BuildNpcController(idle, talk, "M01_NPC");
            // 11 nov: el Capitán Plata habla solo con los hombros; brazo y mano se mueven juntos como una pieza.
            var captainController = BuildNpcController(idle, BuildTalk(body, true), "M01_NPC_Capitan");
            var manifest = JObject.Parse(File.ReadAllText(Pieces + "Piezas.json"));
            string report = "";
            foreach (var who in Characters)
            {
                var pieces = (JObject)manifest[who]["pieces"];
                bool captain = who == "CapitanPlata";
                // Importa cada pieza encajada en el hueco de su equivalente de la bolivianita.
                foreach (var prop in pieces.Properties())
                {
                    string part = prop.Name; var target = Renderer(body, part);
                    if (!target) continue;
                    var box = LocalBounds(target, captain ? Extra(body, part) : null);
                    Import(Pieces + (string)prop.Value["file"], box);
                }
                AssetDatabase.Refresh();
                var root = new GameObject(who);
                var visual = new GameObject("VisualFacing").transform; visual.SetParent(root.transform, false);
                visual.localScale = player.visual.localScale;
                var offset = new GameObject("RigOffset").transform; offset.SetParent(visual, false);
                offset.localPosition = player.visual.GetChild(0).localPosition;
                var clone = Object.Instantiate(body, offset, false); clone.name = body.name;
                clone.transform.localPosition = body.transform.localPosition; clone.transform.localRotation = body.transform.localRotation; clone.transform.localScale = body.transform.localScale;
                int placed = 0;
                foreach (var r in clone.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r.name == "Pickaxe grip") { if (who != "Platicio") Object.DestroyImmediate(r.gameObject); continue; }
                    string part = r.name.Replace("Player_", "");
                    var token = pieces[part];
                    if (token == null) { r.enabled = false; continue; }
                    r.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Pieces + (string)token["file"]); r.enabled = true; placed++;
                }
                foreach (var v in clone.GetComponentsInChildren<M01PickaxeVisual>(true)) v.player = null;
                var animator = clone.GetComponent<Animator>();
                animator.runtimeAnimatorController = who == "Platicio" ? player.animator.runtimeAnimatorController : captain ? captainController : npcController;
                var rig = root.AddComponent<M01CharacterRig>(); rig.displayName = DisplayNames[who]; rig.animator = animator; rig.visual = visual;
                if (who == "Platicio")
                {
                    // Variante como NPC con Talk; el jugable reutiliza el controlador de la bolivianita (Idle, Walk, Jump, Falling, Attack).
                    var npc = Object.Instantiate(root); npc.name = who + "_NPC";
                    npc.GetComponentInChildren<Animator>().runtimeAnimatorController = npcController;
                    foreach (var t in npc.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Pickaxe grip").ToArray()) Object.DestroyImmediate(t.gameObject);
                    PrefabUtility.SaveAsPrefabAsset(npc, Out + who + "_NPC.prefab"); Object.DestroyImmediate(npc);
                }
                PrefabUtility.SaveAsPrefabAsset(root, Out + who + ".prefab"); Object.DestroyImmediate(root);
                report += $"{who}: {placed} piezas\n";
            }
            PrefabUtility.UnloadPrefabContents(template);
            AssetDatabase.SaveAssets();
            return report;
        }

        static SpriteRenderer Renderer(GameObject body, string part) => body.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "Player_" + part);

        /// <summary>Capitán: el cuerpo ocupa también las piernas y el brazo también el antebrazo.</summary>
        static SpriteRenderer[] Extra(GameObject body, string part)
        {
            if (part == "Chest") return new[] { "RightLegA", "RightLegB", "RightLegC", "LeftLegA", "LeftLegB", "LeftLegC" }.Select(p => Renderer(body, p)).ToArray();
            if (part == "RightArmA") return new[] { Renderer(body, "RightArmB") };
            if (part == "LeftArmA") return new[] { Renderer(body, "LeftArmB") };
            return null;
        }

        /// <summary>Caja de la pieza en el espacio local de su renderer (y de las piezas extra, si las hay).</summary>
        static Bounds LocalBounds(SpriteRenderer r, SpriteRenderer[] extra)
        {
            var b = r.sprite.bounds;
            if (extra != null)
                foreach (var e in extra.Where(x => x && x.sprite))
                {
                    var eb = e.sprite.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? eb.min.x : eb.max.x, (i & 2) == 0 ? eb.min.y : eb.max.y, 0);
                        b.Encapsulate(r.transform.InverseTransformPoint(e.transform.TransformPoint(corner)));
                    }
                }
            return b;
        }

        /// <summary>Escala (píxeles por unidad) y pivote para que la imagen ocupe la caja con su misma altura y centro.</summary>
        static void Import(string path, Bounds box)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(path));
            float w = tex.width, h = tex.height; Object.DestroyImmediate(tex);
            float ppu = h / Mathf.Max(.0001f, box.size.y);
            var pivot = new Vector2(.5f - box.center.x * ppu / w, .5f - box.center.y * ppu / h);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = ppu;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom; settings.spritePivot = pivot; settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
        }

        static void Curve(AnimationClip clip, string path, string property, params float[] values)
        {
            var keys = new List<Keyframe>(); for (int i = 0; i < values.Length; i += 2) keys.Add(new Keyframe(values[i], values[i + 1]));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), new AnimationCurve(keys.ToArray()));
        }

        /// <summary>
        /// Talk (E14): gesto de hablar con los brazos, según el boceto de tres poses del diseñador: un brazo se levanta
        /// doblado mientras el otro cruza delante, ambos al frente y después el otro brazo arriba. Bucle de 1,6 s.
        /// </summary>
        static AnimationClip BuildTalk(GameObject body, bool shoulderOnly)
        {
            var clip = new AnimationClip { name = shoulderOnly ? "M01_TalkShoulder" : "M01_Talk", frameRate = 30 };
            const float T = 1.6f;
            foreach (var t in body.GetComponentsInChildren<Transform>())
            {
                string path = AnimationUtility.CalculateTransformPath(t, body.transform); float z = t.localEulerAngles.z;
                switch (t.name)
                {
                    case "Player_RightArmA": Curve(clip, path, "localEulerAnglesRaw.z", 0, z, .27f, z + 55, .8f, z + 25, 1.33f, z + 8, T, z); break;
                    case "Player_RightArmB": if (shoulderOnly) Curve(clip, path, "localEulerAnglesRaw.z", 0, z, T, z); else Curve(clip, path, "localEulerAnglesRaw.z", 0, z, .27f, z + 70, .8f, z + 45, 1.33f, z + 10, T, z); break;
                    case "Player_LeftArmA": Curve(clip, path, "localEulerAnglesRaw.z", 0, z, .27f, z - 10, .8f, z - 30, 1.33f, z - 55, T, z); break;
                    case "Player_LeftArmB": if (shoulderOnly) Curve(clip, path, "localEulerAnglesRaw.z", 0, z, T, z); else Curve(clip, path, "localEulerAnglesRaw.z", 0, z, .27f, z - 35, .8f, z - 45, 1.33f, z - 70, T, z); break;
                    case "Player_RightArmC": case "Player_LeftArmC": if (shoulderOnly) Curve(clip, path, "localEulerAnglesRaw.z", 0, z, T, z); break;
                    case "Player_Head": Curve(clip, path, "localEulerAnglesRaw.z", 0, z, .4f, z + 3, .8f, z, 1.2f, z - 3, T, z); break;
                }
            }
            var p = body.transform.localPosition; float rise = .03f / body.transform.parent.lossyScale.y;
            Curve(clip, "", "m_LocalPosition.y", 0, p.y, .4f, p.y + rise, .8f, p.y, 1.2f, p.y + rise, T, p.y);
            // Si un clip anima un solo eje de la posición, Unity pone los otros a 0: se fijan x y z en reposo.
            Curve(clip, "", "m_LocalPosition.x", 0, p.x, T, p.x); Curve(clip, "", "m_LocalPosition.z", 0, p.z, T, p.z);
            var s = AnimationUtility.GetAnimationClipSettings(clip); s.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, s);
            var path2 = Anim + clip.name + ".anim"; var asset = AssetDatabase.LoadAssetAtPath<AnimationClip>(path2);
            if (!asset) { AssetDatabase.CreateAsset(clip, path2); return clip; }
            EditorUtility.CopySerialized(clip, asset); Object.DestroyImmediate(clip); return asset;
        }

        /// <summary>Controlador de los personajes no jugables: Idle, Walk y Talk (los cambia M01CharacterRig con CrossFade).</summary>
        static RuntimeAnimatorController BuildNpcController(AnimationClip idle, AnimationClip talk, string name)
        {
            string path = Anim + name + ".controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = c.layers[0].stateMachine;
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Anim + "Walk.anim");
            var s1 = sm.AddState("Idle"); s1.motion = idle; sm.defaultState = s1;
            sm.AddState("Walk").motion = walk;
            sm.AddState("Talk").motion = talk;
            return c;
        }
    }
}
