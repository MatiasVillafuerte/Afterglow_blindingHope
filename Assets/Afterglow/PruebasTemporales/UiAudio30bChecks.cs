using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Afterglow.UI;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>30 nov, segunda tanda: ficha de vida del prototipo, sin barra de recursos, bocadillo del prototipo y figuras centradas.</summary>
public sealed class UiAudio30bChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_11_30";
    protected override string Title => "Interfaz del 30 nov, segunda tanda (HUD, bocadillo y figuras)";
    protected override string ReportFile => "Pruebas_interfaz_segunda_tanda.md";
    public static string Main() { var g = new GameObject("Pruebas 30 nov b"); DontDestroyOnLoad(g); g.AddComponent<UiAudio30bChecks>(); return "Pruebas del 30 nov (b) iniciadas"; }
    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    static float CenterX(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return (c[0].x + c[2].x) / 2; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-30nov-b.json"); M01Save.PathOverride = testSave;
        bool dark0 = AgSettings.Dark;
        try
        {
            CompleteBefore(2); var d = Data; d.teamLevel = 3; d.experience = 40; d.members[0].health = 9; d.members[0].skills = new System.Collections.Generic.List<string> { "VITALIDAD:1" }; M01SkillTree.Apply(); d.members[0].health = 9;
            foreach (var dark in new[] { false, true })
            {
                AgSettings.Dark = dark; string m = dark ? "oscuro" : "claro";
                M01Expedition.Travel("N02S01", Entry("N02S01"), fade: false); yield return Arrival("N02S01"); yield return Wait(1.2f); yield return Speak();
                var oldHud = FindAnyObjectByType<AfterglowHUD>();
                Check($"[{m}] Ficha de vida del prototipo visible", AgHud.Visible);
                Check($"[{m}] Sin la barra de dinero, gemas y ofrendas ni la vida antigua", oldHud && !oldHud.transform.Find("Resources panel").gameObject.activeSelf && !oldHud.transform.Find("Health panel").gameObject.activeSelf);
                yield return Capture($"30_{m}_hud");
                Dialogue.Begin(new[] { "N1A.02" }); yield return Wait(2.5f);
                Check($"[{m}] Bocadillo del prototipo abajo (Platicio con cara)", AgDialogueSkin.Active && Dialogue.IsOpen);
                yield return Capture($"31_{m}_bocadillo_platicio"); yield return Speak();
                Dialogue.Begin(new[] { "N1A.01" }); yield return Wait(2.5f); yield return Capture($"32_{m}_bocadillo_capitan"); yield return Speak();
                Dialogue.BeginChoice("¿Aceptar el encargo Q04?", new[] { "Aceptar", "Ahora no" }, _ => { }, "Encargo Q04"); yield return Wait(1.2f); yield return Capture($"33_{m}_bocadillo_opciones"); yield return Speak();
                d.UnlockSon();
                yield return Tap(Key.Escape); yield return Wait(.4f); yield return Tap(Key.Digit5); yield return Wait(.4f);
                var face = AgNav.Focusables(AgNav.Top).First(f => f.key == "h-ret-0").transform.Find("cara") as RectTransform; var ring = AgNav.Focusables(AgNav.Top).First(f => f.key == "h-ret-0").transform.Find("círculo") as RectTransform;
                Check($"[{m}] Cara centrada en su círculo", Mathf.Abs(CenterX(face) - CenterX(ring)) < 1.5f);
                yield return Capture($"34_{m}_arbol"); yield return Tap(Key.Digit6); yield return Wait(.4f); yield return Capture($"35_{m}_equipo");
                yield return Tap(Key.Escape); yield return Wait(.4f);
                d.members[1].unlocked = false;
            }
        }
        finally { AgSettings.Dark = dark0; M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
}
