using System.Collections;
using System.IO;
using Afterglow.M01;
using UnityEngine;

/// <summary>
/// 1 dic 2026: graba cuadro a cuadro (30 fps) la presentación de la PerforAudora con el cartel del nombre, para que el
/// diseñador la apruebe. El cartel solo se activa durante la grabación (M01BossIntro.NameCard vuelve a false).
/// </summary>
public sealed class PresentacionNombreVideo : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_01";
    protected override string Title => "Vídeo de la presentación con el nombre de la PerforAudora";
    protected override string ReportFile => "Presentacion_nombre_grabacion.md";
    public static string Folder;
    public static string Main(string folder) { Folder = folder; var g = new GameObject("Grabación presentación"); DontDestroyOnLoad(g); g.AddComponent<PresentacionNombreVideo>(); return "Grabación iniciada en " + folder; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-presentacion.json"); M01Save.PathOverride = testSave;
        bool card = M01BossIntro.NameCard;
        try
        {
            CompleteBefore(6); if (!Data.events.Contains("N6A.RESCATE")) Data.events.Add("N6A.RESCATE");
            M01BossIntro.NameCard = true; M01BossArena.SkipIntro = false;
            Directory.CreateDirectory(Folder); foreach (var f in Directory.GetFiles(Folder, "f_*.png")) File.Delete(f);
            int before = M01BossArena.PresentationsPlayed;
            M01Expedition.Travel("N06S02", new Vector3(0, .05f, -16.5f), fade: false);
            Time.captureFramerate = 30; int frame = 0, startFrame = -1;
            float limit = 0;
            while (limit < 900)
            {
                yield return new WaitForEndOfFrame();
                if (SceneId == "N06S02")
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"f_{frame:0000}.png")); frame++;
                    if (startFrame < 0 && M01BossArena.PresentationsPlayed > before) startFrame = frame - 1;
                    if (startFrame >= 0 && frame - startFrame > (M01BossIntro.Total + 1.2f) * 30) break;
                }
                limit += 1;
            }
            Time.captureFramerate = 0;
            Note($"Cuadros: {frame}; la presentación empieza en el cuadro {startFrame} (30 fps); duración con cartel {M01BossIntro.Total:F1} s.");
            File.WriteAllText(Path.Combine(Folder, "inicio.txt"), startFrame.ToString());
            Check("Presentación grabada", startFrame >= 0 && frame > startFrame + M01BossIntro.Total * 30);
        }
        finally { Time.captureFramerate = 0; M01BossIntro.NameCard = card; M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
}
