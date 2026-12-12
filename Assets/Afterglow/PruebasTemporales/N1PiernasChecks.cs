using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>1 dic 2026 (n.º 39): conversación inicial de N1 (Capitán y Platicio); no debe verse ninguna parte de la bolivianita fuera de lugar.</summary>
public sealed class N1PiernasChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_01";
    protected override string Title => "N1: piernas de la bolivianita en la conversación inicial";
    protected override string ReportFile => "Pruebas_N1_piernas.md";
    public static string Main() { var g = new GameObject("Pruebas piernas N1"); DontDestroyOnLoad(g); g.AddComponent<N1PiernasChecks>(); return "Pruebas de piernas iniciadas"; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-piernas.json"); M01Save.PathOverride = testSave;
        try
        {
            CompleteBefore(1); Data.events.Remove("N1A.INTRO"); Data.events.Remove("N1C.PHONE"); Data.events.Remove("N1B.PICKAXE"); Data.pickaxeOwned = Data.phoneOwned = false;
            M01Expedition.Travel("N01S01", M01Expedition.MineEntrance, fade: false); yield return Arrival("N01S01");
            int shot = 0; bool captainClean = true;
            for (float end = Now + 40; Now < end && shot < 8;)
            {
                if (Dialogue && Dialogue.IsOpen)
                {
                    string id = Dialogue.CurrentId; yield return new WaitForSecondsRealtime(.8f);
                    var rends = Player.visual.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).Select(r => r.name).ToArray();
                    var borrowed = FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sprite && r.sprite.name.StartsWith("Player_") && r.GetComponentInParent<M01CharacterRig>() && !r.GetComponentInParent<AfterglowPlayer>()).Select(r => r.transform.root.name + "/" + r.name).ToArray();
                    if (borrowed.Length > 0) { captainClean = false; Note("Piezas de la bolivianita visibles en otra figura: " + string.Join(", ", borrowed)); }
                    Note($"{id}: jugador en {Player.transform.position}; sprites visibles {rends.Length}: {string.Join(", ", rends)}");
                    yield return Capture($"19_N1_conversacion_{shot++:00}_{id}");
                    yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
                }
                else yield return null;
            }
            Check("Conversación inicial recorrida", shot > 0);
            Check("Ninguna figura (Capitán Plata) muestra piezas de la bolivianita", captainClean);

            // --- N.º 16: el contador de minerales del minijuego de N5 no cambia al pasar de escena ---
            CompleteBefore(5); M01MineCartRide.RunMinerals = 0;
            M01Expedition.Travel("N05S02", new Vector3(2, .6f, 0), fade: false); yield return Arrival("N05S02");
            var ride = FindAnyObjectByType<M01MineCartRide>(); ride.testControl = true;
            typeof(M01MineCartRide).GetProperty("Collected").SetValue(ride, 7);
            var fx = typeof(M01MineCartRide).GetField("x", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var endX = (float)typeof(M01MineCartRide).GetField("endX").GetValue(ride);
            while (Dialogue && Dialogue.IsOpen) yield return Speak();
            fx.SetValue(ride, endX - .05f); yield return null; yield return null;
            var counter = GameObject.Find("Contador de minerales").GetComponentInChildren<TMPro.TMP_Text>();
            var shown = new System.Collections.Generic.HashSet<string>();
            for (float end = Now + 10; SceneId == "N05S02" && Now < end;) { if (counter) shown.Add(counter.text); yield return null; }
            yield return Arrival("N05S03"); yield return new WaitForSecondsRealtime(.3f);
            var counter2 = GameObject.Find("Contador de minerales").GetComponentInChildren<TMPro.TMP_Text>();
            Note("Textos del contador al terminar N05S02: " + string.Join(" · ", shown) + "; en N05S03: " + counter2.text);
            Check("N5: el contador muestra 7 al terminar la escena y sigue en 7 en la siguiente (sin saltos)", shown.All(t => t == "Minerales: 7") && counter2.text == "Minerales: 7" && M01MineCartRide.RunMinerals == 7);
            yield return Capture("20_N5_contador_tras_cambio_de_escena");
        }
        finally { M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
}
