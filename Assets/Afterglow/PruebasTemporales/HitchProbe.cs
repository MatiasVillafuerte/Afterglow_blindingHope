using System.Collections;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// 25 nov: sonda de tirones (vídeo del diseñador en N4). Mide durante «seconds» el tiempo de cada fotograma, la memoria
/// asignada por fotograma y las recolecciones de basura; con «disable» apaga antes todos los componentes de ese tipo para
/// comparar. Resultado en la propiedad estática Report. Solo para pruebas.
/// </summary>
public sealed class HitchProbe : MonoBehaviour
{
    public static string Report = "";
    public static bool Done;
    public float seconds = 6; public string disable;
    public static void Run(float seconds, string disable = null) { Done = false; Report = ""; var g = new GameObject("HitchProbe"); var p = g.AddComponent<HitchProbe>(); p.seconds = seconds; p.disable = disable; }

    IEnumerator Start()
    {
        System.Collections.Generic.List<Behaviour> off = new System.Collections.Generic.List<Behaviour>();
        if (!string.IsNullOrEmpty(disable))
            foreach (var b in FindObjectsByType<Behaviour>()) if (b && b.enabled && b.GetType().Name == disable) { b.enabled = false; off.Add(b); }
        yield return null; yield return null;
        var alloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        var times = new System.Collections.Generic.List<float>(); var allocs = new System.Collections.Generic.List<long>();
        int gc0 = System.GC.CollectionCount(0); float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) { yield return null; times.Add(Time.unscaledDeltaTime * 1000f); allocs.Add(alloc.LastValue); }
        int gcs = System.GC.CollectionCount(0) - gc0;
        foreach (var b in off) if (b) b.enabled = true;
        var sorted = times.OrderBy(x => x).ToList(); float med = sorted[sorted.Count / 2];
        int spikes = times.Count(t => t > med * 2.2f && t > 25);
        var sb = new StringBuilder();
        sb.Append($"apagado={(disable ?? "-")}({off.Count}) fotogramas={times.Count} mediana={med:F1}ms p95={sorted[(int)(sorted.Count * .95f)]:F1} max={sorted.Last():F1} picos={spikes} GC={gcs} alloc/frame mediana={allocs.OrderBy(x => x).ElementAt(allocs.Count / 2) / 1024}KB max={allocs.Max() / 1024}KB");
        alloc.Dispose(); main.Dispose(); Report = sb.ToString(); Done = true; Destroy(gameObject);
    }
}
