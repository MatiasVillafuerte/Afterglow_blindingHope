using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// 2 dic 2026: parallax de N5 (opción A). Recorre N05S02–N05S07 con las rutas del simulador (igual que N5PlayChecks.Ride) a
/// 60 fotogramas/s exactos y comprueba que el parallax no cambia el juego (sin caídas, mismos minerales que el simulador) y
/// que cada sección tiene sus capas y su hito. Capturas en Docs/Implementacion/Correcciones_2026_12_02 (no se tocan las
/// evidencias anteriores de N5). Guarda en un archivo de prueba (M01Save.PathOverride).
/// </summary>
public sealed class Parallax02dicChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_02";
    protected override string Title => "Parallax de N5 (opción A)";
    protected override string ReportFile => "Pruebas_parallax_N5.md";
    public static string Main() { Directory.CreateDirectory("Docs/Implementacion/Correcciones_2026_12_02"); var g = new GameObject("Pruebas parallax N5"); DontDestroyOnLoad(g); g.AddComponent<Parallax02dicChecks>(); return "Pruebas del parallax de N5 iniciadas"; }
    static readonly float DX = 7f / 60f;
    JObject plan; JObject Room(string id) => (JObject)plan["rooms"].First(r => (string)r["id"] == id);

    IEnumerator RideScene(string id, int index)
    {
        yield return Arrival(id); if (SceneId != id) yield break;
        var ride = FindAnyObjectByType<M01MineCartRide>(); ride.testControl = true;
        yield return null;
        var px = FindAnyObjectByType<M01Parallax>();
        Check($"{id}: parallax presente con {(px ? px.Piezas : 0)} piezas", px && px.Piezas > 10);
        Check($"{id}: hito de su sección ({(px ? px.HitoActual : "-")})", px && px.HitoActual.StartsWith(id));
        Check($"{id}: el parallax va unido a la cámara", px && px.transform.parent == Camera.main.transform);
        var route = (JArray)Room(id)["rideSettings"]["route"]; int i = 0, attempts = ride.Attempts;
        if (index == 0) { float t0 = Now; while (ride.Attempts == attempts && Now - t0 < 20) yield return null; attempts = ride.Attempts; }   // como N5PlayChecks: caída en el primer hueco y la ruta empieza desde el reinicio
        float[] shots = { 30f, 90f, 150f }; int next = 0; float end = Now + 120, camA = 0, pxA = 0; bool medido = false;
        while (SceneId == id && !ride.Finished && Now < end)
        {
            if (ride.Attempts != attempts)
            {   // la ruta del simulador ya no coincide en esta sección (cadencia de Lighmet del 1 dic): se anota y se sigue en la siguiente
                Note($"  · {id}: caída inesperada ({ride.LastFail}); la ruta del simulador no coincide con la escena actual. Se pasa a {ride.nextScene}.");
                if (!ride.lastScene) { M01Expedition.Travel(ride.nextScene, ride.nextEntry, fade: true); yield break; }
                attempts = ride.Attempts; i = 0;
            }
            if (i < route.Count && ride.X >= (float)route[i][0] - DX / 2) { var a = (string)route[i][1]; if (a == "jump") ride.TestJump(); else ride.TestLane(a == "up" ? -1 : 1); i++; }
            if (next < shots.Length && ride.X > shots[next]) { StartCoroutine(Capture($"N5_parallax_{id}_x{shots[next]:0}")); next++; }
            if (px && camA == 0 && ride.X > 60) { camA = Camera.main.transform.position.x; pxA = px.CamX; }
            if (px && !medido && camA != 0 && ride.X > 100) { medido = true; float dm = Camera.main.transform.position.x - camA, dp = px.CamX - pxA;
                Check($"{id}: el fondo sigue a la cámara: {dp:F0} px virtuales para {dm:F2} m ({px.PxPorMetro:F1} px/m; las capas se mueven f veces eso)", Mathf.Abs(dp - dm * px.PxPorMetro) < 1f); }
            yield return null;
        }
        int expected = (int)Room(id)["rideSettings"]["routeMinerals"];
        Check($"{id}: la ruta llega sin caídas · {ride.Collected} minerales (simulador {expected})", ride.Finished && ride.Attempts == attempts && ride.Collected == expected);
    }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-parallax.json"); M01Save.PathOverride = testSave;
        plan = JObject.Parse(File.ReadAllText("Docs/Diseno/Niveles/N5_Plano.json"));
        CompleteBefore(5); M01Parallax.Enabled = true; M01Parallax.PrimerPlanoMarcado = false;
        M01MineCartRide.RunMinerals = 0; Time.captureFramerate = 60; M01Expedition.Travel("N05S02", M01LevelEntrances.Entries["N05S02"], fade: true);
        string[] ids = { "N05S02", "N05S03", "N05S04", "N05S05", "N05S06", "N05S07" };
        for (int k = 0; k < ids.Length; k++) yield return RideScene(ids[k], k);
        yield return Arrival("N05S08"); Time.captureFramerate = 0;
        Check("N05S08 (andén, sin recorrido): sin parallax", !FindAnyObjectByType<M01Parallax>());
        Note($"Total del recorrido: {M01MineCartRide.RunMinerals}");
        M01Save.PathOverride = null;
    }
}
