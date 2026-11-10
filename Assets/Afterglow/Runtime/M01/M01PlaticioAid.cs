using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// E21 (10 nov): en la primera sala de cada nivel, si el jugador tiene 3 de vida o menos y está cerca, Platicio
    /// le da un curativo: primero un Núcleo, luego un Fragmento pulido, alternando. Dos veces por nivel como máximo.
    /// Se instala solo sobre el Platicio de la presentación del nivel (punto de historia con regalo o N1A.INTRO).
    /// </summary>
    public sealed class M01PlaticioAid : MonoBehaviour
    {
        public const int PerLevel = 2, Critical = 3; public const float Reach = 6;
        public M01Dialogue dialogue; public int level;
        float cooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; Attach(); }
        static void OnLoaded(Scene scene, LoadSceneMode mode) => Attach();
        static void Attach()
        {
            foreach (var sp in FindObjectsByType<M01StoryPoint>())
            {
                bool intro = !string.IsNullOrEmpty(sp.giftLevel) || sp.eventId == "N1A.INTRO";
                if (!intro || sp.GetComponent<M01PlaticioAid>()) continue;
                var aid = sp.gameObject.AddComponent<M01PlaticioAid>(); aid.dialogue = sp.dialogue;
                aid.level = sp.eventId == "N1A.INTRO" ? 1 : int.TryParse(sp.giftLevel.TrimStart('N'), out var n) ? n : 0;
            }
        }

        public static int Given(M01Progress data, int level) { int c = 0; foreach (var e in data.events) if (e.StartsWith("PLATICIO.AYUDA.N" + level + ".")) c++; return c; }

        void Update()
        {
            if (level <= 0 || !dialogue || dialogue.IsOpen || Time.timeScale == 0 || M01Expedition.Transitioning) return;
            if ((cooldown -= Time.deltaTime) > 0) return;
            var player = FindAnyObjectByType<AfterglowPlayer>(); var data = M01Session.Instance ? M01Session.Instance.data : null;
            if (!player || player.Dead || data == null || player.Health > Critical) return;
            if (Vector3.Distance(player.transform.position, transform.position) > Reach) return;
            int given = Given(data, level); if (given >= PerLevel) return;
            bool core = given % 2 == 0; // Núcleo primero y después Fragmento (E21)
            data.events.Add("PLATICIO.AYUDA.N" + level + "." + (given + 1));
            cooldown = 4;
            dialogue.Begin(new[] { given == 0 ? "N0X.CUR1" : "N0X.CUR2" }, () =>
            {
                if (core) data.restorers++; else data.fragments++;
                M01Progress.Announce(core ? "Núcleo" : "Fragmento pulido");
            });
        }
    }
}
