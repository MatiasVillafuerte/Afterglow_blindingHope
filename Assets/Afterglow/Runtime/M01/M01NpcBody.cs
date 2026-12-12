using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// E18 (10 nov): Platicio, los mineros y demás personajes con los que se habla tienen cuerpo sólido (caja y
    /// Rigidbody cinemático), así el jugador ya no los atraviesa. Se instala al cargar cada escena sobre todo personaje
    /// visible con un componente de conversación, sin tener que reconstruir las escenas.
    /// </summary>
    public static class M01NpcBody
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; Apply();
            // 17 nov (diseñador): personajes que se activan a mitad de escena (minero rescatado, Platicio tras los botones)
            // salían con el dibujo 2D antiguo porque la sustitución solo se hacía al cargar. Ahora se repite cada 0,75 s.
            if (!Object.FindAnyObjectByType<M01NpcRefresher>()) { var go = new GameObject("Personajes por piezas"); go.hideFlags = HideFlags.HideInHierarchy; Object.DontDestroyOnLoad(go); go.AddComponent<M01NpcRefresher>(); }
        }
        static void OnLoaded(Scene scene, LoadSceneMode mode) => Apply();

        public static int Applied { get; private set; }

        /// <summary>Duración de la última sustitución (ms) y número de veces; para la sonda de tirones (25 nov).</summary>
        public static float LastApplyMs; public static int ApplyCount;
        public static void Apply()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew(); ApplyCount++;
            ApplyInner();
            LastApplyMs = (float)watch.Elapsed.TotalMilliseconds;
        }
        static void ApplyInner()
        {
            M01CharacterRig.Swap(); // primero las figuras por piezas (E14–E17), después su cuerpo sólido
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
                if (mb is M01StoryPoint || mb is M01QuestNPC || mb is M01DialoguePoint || mb is M01Investigation || mb is M01ServiceNPC || mb is M01EscortNPC || mb is M01CartMiner)
                    Solidify(mb.gameObject);
        }

        public static void Solidify(GameObject go)
        {
            if (!go || go.GetComponent<AfterglowPlayer>() || go.GetComponent<Collider>()) return;
            // La figura puede ser la plana antigua o la nueva por piezas (hijos): se usa la caja de todo lo visible.
            var renderers = go.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.sprite && !r.name.StartsWith("Pickaxe")).ToArray();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.y < .5f) return;
            // Caja de paredes verticales: el CharacterController no puede subirse a ella como haría con la base redonda de una cápsula.
            var box = go.AddComponent<BoxCollider>();
            var scale = go.transform.lossyScale; float sy = Mathf.Max(.01f, Mathf.Abs(scale.y)), sx = Mathf.Max(.01f, Mathf.Abs(scale.x)), sz = Mathf.Max(.01f, Mathf.Abs(scale.z));
            float height = Mathf.Min(b.size.y, 2.4f), width = Mathf.Clamp(b.size.x * .55f, .5f, .8f);
            box.size = new Vector3(width / sx, height / sy, .6f / sz);
            var bottom = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            box.center = new Vector3(0, bottom.y + box.size.y / 2, 0);
            var body = go.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
            Applied++;
        }
    }

    /// <summary>Repite la sustitución de figuras y el cuerpo sólido para personajes que aparecen después de cargar.</summary>
    public sealed class M01NpcRefresher : MonoBehaviour
    {
        float next;
        void Update() { if (Time.unscaledTime < next) return; next = Time.unscaledTime + .75f; M01NpcBody.Apply(); }
    }
}
