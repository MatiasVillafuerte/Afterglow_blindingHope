using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// E21, revisado el 13 nov: Platicio da un curativo solo si el jugador habla con él (E) con 3 de vida o menos, y una
    /// sola vez por nivel. Alterna entre niveles: Núcleo y luego Fragmento pulido. Lo dice con su línea (N0X.CUR1 o CUR2,
    /// «Ten un … por si te sirve») y el aviso «Conseguiste …» aparece al terminar la conversación (M01Toast).
    /// Se instala sobre el Platicio de la presentación del nivel (punto de historia con regalo o N1A.INTRO).
    /// </summary>
    public sealed class M01PlaticioAid : MonoBehaviour
    {
        public const int PerLevel = 1, Critical = 3;
        public M01Dialogue dialogue; public int level;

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
                // Para poder pedirle ayuda hay que poder hablar con él.
                if (!sp.GetComponent<M01DialoguePoint>()) { var dp = sp.gameObject.AddComponent<M01DialoguePoint>(); dp.dialogue = sp.dialogue; dp.lineIds = new[] { "PLAT.DEFAULT" }; dp.radius = 2.4f; }
            }
        }

        public static int Given(M01Progress data, int level) { int c = 0; foreach (var e in data.events) if (e.StartsWith("PLATICIO.AYUDA.N" + level + ".")) c++; return c; }
        static int GivenTotal(M01Progress data) { int c = 0; foreach (var e in data.events) if (e.StartsWith("PLATICIO.AYUDA.N")) c++; return c; }

        /// <summary>Lo llama su M01DialoguePoint al hablarle. Devuelve true si esta vez entrega un curativo.</summary>
        public bool TryAid(AfterglowPlayer player)
        {
            var data = M01Session.Instance ? M01Session.Instance.data : null;
            if (level <= 0 || data == null || !player || player.Dead || player.Health > Critical || Given(data, level) >= PerLevel) return false;
            bool core = GivenTotal(data) % 2 == 0; // Núcleo primero y después Fragmento, alternando entre niveles
            data.events.Add("PLATICIO.AYUDA.N" + level + ".1");
            dialogue.Begin(new[] { core ? "N0X.CUR1" : "N0X.CUR2" }, () =>
            {
                if (core) data.restorers++; else data.fragments++;
                M01Progress.Announce(core ? "Núcleo" : "Fragmento pulido");
            });
            return true;
        }
    }
}
