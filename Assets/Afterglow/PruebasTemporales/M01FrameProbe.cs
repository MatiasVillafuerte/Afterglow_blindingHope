using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Afterglow;
using Afterglow.M01;
using UnityEngine;

/// <summary>
/// 25 nov: sonda de tirones para el .exe. Solo se activa con el parámetro de arranque
/// «-sondafps N04S05[,N04S04,...]»; no hace nada en una partida normal. Para cada sala: partida temporal (no guarda),
/// viaje a la sala, la protagonista camina en círculo 12 s y se registra cada fotograma. El informe va a
/// «sonda_fps.txt» junto al guardado (Application.persistentDataPath).
/// </summary>
public sealed class M01FrameProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, "-sondafps");
        if (i < 0 || i + 1 >= args.Length) return;
        if (System.Array.IndexOf(args, "-sondasinvsync") >= 0) QualitySettings.vSyncCount = 0; // comparación: sin sincronía vertical
        int vi = System.Array.IndexOf(args, "-sondavsync"); if (vi >= 0 && vi + 1 < args.Length) QualitySettings.vSyncCount = int.Parse(args[vi + 1]);
        int fi = System.Array.IndexOf(args, "-sondaobjetivo"); if (fi >= 0 && fi + 1 < args.Length) Application.targetFrameRate = int.Parse(args[fi + 1]);
        var go = new GameObject("Sonda de fotogramas"); DontDestroyOnLoad(go); go.AddComponent<M01FrameProbe>().rooms = args[i + 1].Split(',');
    }
    string[] rooms; readonly StringBuilder sb = new StringBuilder();
    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);

    IEnumerator Start()
    {
        string file = Path.Combine(Application.persistentDataPath, "sonda_fps.txt");
        sb.AppendLine($"Sonda de fotogramas {System.DateTime.Now:yyyy-MM-dd HH:mm} · {Application.version} · {SystemInfo.graphicsDeviceName} · {Screen.width}x{Screen.height} · vSync {QualitySettings.vSyncCount} · objetivo {Application.targetFrameRate}");
        File.WriteAllText(file, sb.ToString());
        yield return new WaitForSecondsRealtime(2);
        var d = new M01Progress(); M01Session.Instance.data = d;
        foreach (var e in new[] { "P01.LETTER", "P01.BELL", "P02.CAPTAIN", "M01.WORLD_STARTED", "M01.N01_ENTERED", "N1A.INTRO", "N1C.PHONE", "N1B.PICKAXE" }) d.events.Add(e);
        d.pickaxeOwned = d.phoneOwned = true; for (int k = 0; k < 5; k++) { d.investigated[k] = true; d.opened[k] = true; }
        foreach (var room in rooms)
        {
            M01Expedition.Travel(room, Entry(room), fade: false);
            float end = Time.realtimeSinceStartup + 15; while ((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != room || M01Expedition.Transitioning) && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSecondsRealtime(2);
            var dlg = FindAnyObjectByType<M01Dialogue>();
            // Las conversaciones de entrada pausan el juego: se anotan, la protagonista se queda quieta mientras duran.
            var player = FindAnyObjectByType<AfterglowPlayer>(); if (!player) { sb.AppendLine(room + ": sin jugador"); continue; }
            player.testControl = true;
            var times = new System.Collections.Generic.List<float>(); var notes = new StringBuilder();
            // Marcadores del profiler (solo dan datos en un build de desarrollo): los disponibles de scripts, física, render y memoria.
            sb.AppendLine(room + ": preparando marcadores"); File.WriteAllText(file, sb.ToString());
            var handles = new System.Collections.Generic.List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
            Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
            var wanted = new[] { ".Update()", ".LateUpdate()", ".FixedUpdate()", "GC.", "Physics.", "Shadow", "Gfx.Wait", "Shader.", "Loading.", "Canvas.", "TextMeshPro", "Light", "RenderLoop", "Render" };
            var recs = new System.Collections.Generic.List<(string nm, Unity.Profiling.ProfilerRecorder rec)>();
            foreach (var h in handles)
            {
                var desc = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                if (desc.UnitType != Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds || !wanted.Any(w => desc.Name.Contains(w))) continue;
                recs.Add((desc.Name, new Unity.Profiling.ProfilerRecorder(h, 1, Unity.Profiling.ProfilerRecorderOptions.Default))); if (recs.Count > 400) break;
            }
            foreach (var r in recs) r.rec.Start();
            sb.AppendLine(room + ": " + recs.Count + " marcadores"); File.WriteAllText(file, sb.ToString());
            var worst = new System.Collections.Generic.Dictionary<string, (int n, double ms)>();
            var gpu = new System.Collections.Generic.List<float>(); var cpuMain = new System.Collections.Generic.List<float>();
            int gc0 = System.GC.CollectionCount(0), apply0 = M01NpcBody.ApplyCount; float maxApply = 0; float t0 = Time.realtimeSinceStartup; int prevApply = apply0;
            while (Time.realtimeSinceStartup - t0 < 12)
            {
                float a = (Time.realtimeSinceStartup - t0) * 1.3f; player.testMove = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (dlg && dlg.IsOpen) player.testMove = Vector2.zero;
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f; times.Add(ms);
                FrameTimingManager.CaptureFrameTimings(); var ft = new FrameTiming[1];
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) { gpu.Add((float)ft[0].gpuFrameTime); cpuMain.Add((float)ft[0].cpuMainThreadFrameTime); }
                bool applied = M01NpcBody.ApplyCount != prevApply; prevApply = M01NpcBody.ApplyCount; if (applied) maxApply = Mathf.Max(maxApply, M01NpcBody.LastApplyMs);
                if (ms > 30)
                {
                    var top = recs.Where(r => r.rec.Valid && r.rec.Count > 0).Select(r => (r.nm, v: r.rec.LastValue / 1e6)).Where(r => r.v > 2).OrderByDescending(r => r.v).Take(4).ToList();
                    foreach (var tp in top) { worst.TryGetValue(tp.nm, out var w); worst[tp.nm] = (w.n + 1, w.ms + tp.v); }
                    notes.Append($"{Time.realtimeSinceStartup - t0:F2}s {ms:F0}ms[{string.Join(",", top.Select(x => $"{x.nm} {x.v:F0}"))}]{(applied ? $" (sustitución {M01NpcBody.LastApplyMs:F1}ms)" : "")}; ");
                }
            }
            player.testControl = false; player.testMove = Vector2.zero;
            var s = times.OrderBy(x => x).ToList(); float med = s[s.Count / 2];
            // Irregularidad: fotogramas que se apartan más de un 50 % de la mediana (lo que se ve como tirón).
            int jank = times.Count(x => x > med * 1.5f || x < med * .5f);
            sb.AppendLine($"{room}: irregulares {jank} ({100f * jank / times.Count:F1} %) · fotogramas {times.Count} · mediana {med:F1} ms ({1000 / med:F0} fps) · p95 {s[(int)(s.Count * .95f)]:F1} · máx {s.Last():F1} · >2×mediana {times.Count(x => x > med * 2)} · GC {System.GC.CollectionCount(0) - gc0} · sustituciones {M01NpcBody.ApplyCount - apply0} (máx {maxApply:F1} ms) · Lighmet {FindObjectsByType<M01Lighmet>().Length} · colliders {FindObjectsByType<Collider>().Length} · renderers {FindObjectsByType<Renderer>().Length} · MonoBehaviours {FindObjectsByType<MonoBehaviour>().Length}");
            if (gpu.Count > 0) { var g = gpu.OrderBy(x => x).ToList(); var c = cpuMain.OrderBy(x => x).ToList(); sb.AppendLine($"   GPU: mediana {g[g.Count / 2]:F1} ms · p95 {g[(int)(g.Count * .95f)]:F1} · máx {g.Last():F1} · CPU principal: mediana {c[c.Count / 2]:F1} · p95 {c[(int)(c.Count * .95f)]:F1} · máx {c.Last():F1}"); }
            else sb.AppendLine("   GPU: sin datos (Frame Timing Stats apagado)");
            sb.AppendLine("   marcadores en los picos: " + string.Join(" · ", worst.OrderByDescending(w => w.Value.ms).Take(10).Select(w => $"{w.Key} ×{w.Value.n} ({w.Value.ms / w.Value.n:F0} ms)")));
            sb.AppendLine("   marcadores válidos: " + recs.Count(r => r.rec.Valid) + "/" + recs.Count);
            sb.AppendLine("   picos > 30 ms: " + notes);
            foreach (var r in recs) r.rec.Dispose();
            File.WriteAllText(file, sb.ToString());
        }
        sb.AppendLine("Fin"); File.WriteAllText(file, sb.ToString());
        Application.Quit();
    }
}
