using System.Collections;
using Afterglow;
using Afterglow.M01;
using UnityEngine;

/// <summary>12 nov (N2 v3): captura cada cámara al llegar, sin resolver nada (revisión visual del montaje).</summary>
public sealed class N2Inspect : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N2_Evidencias/v3_inspeccion";
    protected override string Title => "N2 v3 · inspección visual";
    public static string Main() { var g = new GameObject("N2 inspect"); DontDestroyOnLoad(g); g.AddComponent<N2Inspect>(); return "Inspección N2 iniciada"; }
    protected override IEnumerator Route()
    {
        CompleteBefore(2); Data.currentLevel = 2; Data.expeditionActive = true;
        foreach (var id in new[] { "N02S01", "N02S04", "N02S02", "N02S03", "N02S07", "N02S06", "N02S05" })
        {
            M01Expedition.Travel(id, M01LevelEntrances.Entries[id], false, false, true); yield return Arrival(id);
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { if (Dialogue && Dialogue.IsOpen) yield return Speak(); yield return null; }
            yield return Capture(id);
        }
    }
}
