using System.Collections;
using System.IO;
using System.Linq;
using Afterglow.M01;
using Afterglow.UI;
using UnityEngine;

/// <summary>1 dic 2026: lo aprobado por el diseñador — cartel del nombre de la PerforAudora con su música y «Contrarreloj» en el reto de los botones de N3.</summary>
public sealed class Aprobaciones01dicChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_01";
    protected override string Title => "Aprobaciones del 1 dic (cartel y música de N3)";
    protected override string ReportFile => "Pruebas_aprobaciones_1dic.md";
    public static string Main() { var g = new GameObject("Pruebas aprobaciones 1 dic"); DontDestroyOnLoad(g); g.AddComponent<Aprobaciones01dicChecks>(); return "Pruebas de aprobaciones iniciadas"; }
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-aprob-1dic.json"); M01Save.PathOverride = testSave;
        try
        {
            Note("AgRoot activo: " + AgRoot.Active);
            // --- N3: reto de los cinco botones ---
            CompleteBefore(3); Data.events.Remove("N3.BOTONES");
            M01Expedition.Travel("N03S06", new Vector3(-14.6f, .05f, 1f), fade: false); yield return Arrival("N03S06");
            var trial = FindAnyObjectByType<M01ButtonTrial>();
            for (float end = Now + 12; trial.Current != M01ButtonTrial.State.Running && Now < end;) { if (Dialogue && Dialogue.IsOpen) yield return Speak(); else yield return null; }
            yield return Wait(1f);
            Check("Reto de botones en marcha", trial.Current == M01ButtonTrial.State.Running);
            Check("Con el reloj corriendo suena «Contrarreloj» (botones_A)", AgMusicDirector.Choose() == "botones_A" && AgAudio.MusicId == "botones_A");
            Note("Música en el reto: " + AgAudio.MusicId);
            yield return Capture("16_N3_reto_botones_musica");
            Data.events.Add("N3.BOTONES");
            M01Expedition.Travel("N03S06", new Vector3(-14.6f, .05f, 1f), fade: false); yield return Arrival("N03S06"); yield return Wait(1f);
            Check("Con el reto superado vuelve la música del nivel", AgAudio.MusicId == AgMusicDirector.Levels[3]);
            Note("Música tras el reto: " + AgAudio.MusicId);

            // --- N6: presentación con cartel ---
            CompleteBefore(6); if (!Data.events.Contains("N6A.RESCATE")) Data.events.Add("N6A.RESCATE"); M01BossArena.SkipIntro = false;
            int before = M01BossArena.PresentationsPlayed;
            M01Expedition.Travel("N06S02", new Vector3(0, .05f, -16.5f), fade: false); yield return Arrival("N06S02");
            for (float end = Now + 6; M01BossArena.PresentationsPlayed == before && Now < end;) yield return null;
            float started = Now;
            Check("Cartel activado por defecto (presentación de 6,8 s)", M01BossIntro.NameCard && Mathf.Approximately(M01BossIntro.Total, 6.8f));
            yield return Wait(.5f);
            Note($"Música a los 0,5 s: {AgAudio.MusicId}; Override {AgMusicDirector.Override}; elegida {AgMusicDirector.Choose()}; AgRoot {AgRoot.Active}.");
            Check("Suena la música de la presentación", AgAudio.MusicId == "presentacion_PerforAudora");
            for (float end = started + 8; !GameObject.Find("Cartel del jefe · PerforAudora") && Now < end;) yield return null;
            Check("Se ve el cartel «PerforAudora» tras el contrapicado", GameObject.Find("Cartel del jefe · PerforAudora"));
            Note($"El cartel aparece a los {Now - started:F2} s (previsto {M01BossIntro.CardStart} s).");
            for (float until = Now + .8f; Now < until;) yield return null;
            yield return Capture("17_N6_cartel_en_juego");
            var arena = FindAnyObjectByType<M01BossArena>();
            // Tras la presentación Platicio explica el combate (N6A.13–15) y empieza la fase 1.
            for (float end = started + 30; arena.Phase == 0 && Now < end;) { if (Dialogue && Dialogue.IsOpen) yield return Speak(); else yield return null; }
            yield return Wait(1f);
            Check("Tras la presentación: cartel retirado, fase 1 y música del jefe", !GameObject.Find("Cartel del jefe · PerforAudora") && arena.Phase >= 1 && AgAudio.MusicId == "jefe_A_completa");
            Note($"Fase {arena.Phase}; música {AgAudio.MusicId}; presentación de {Now - started:F1} s hasta la fase 1 + 1 s.");
            yield return Capture("18_N6_tras_presentacion");
        }
        finally { M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
}
