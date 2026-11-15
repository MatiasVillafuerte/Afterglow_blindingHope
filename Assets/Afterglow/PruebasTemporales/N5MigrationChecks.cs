using System.IO;
using System.Linq;
using Afterglow.M01;
using UnityEngine;

/// <summary>
/// N5 v3 (15 nov 2026): migración de guardado al esquema 7 por significado. Un guardado en el andén anterior (N05S03, que ahora
/// es E2 del recorrido) vuelve a la entrada del andén nuevo (N05S08); en la estación conserva la sala. Aportes, ofrendas, Q07,
/// Q08 y su paquete, N5.PREMIO, investigación y aperturas se conservan. No toca la partida personal.
/// </summary>
public static class N5MigrationChecks
{
    public static string Main()
    {
        const string folder = "Tools/PM/TestData/N5v3"; Directory.CreateDirectory(folder);
        int failures = 0; string report = "# N5 v3 · migración de guardado (esquema 7)\n\nPruebas aisladas en el editor; no se escribe la partida personal.\n\n";
        void Check(string label, bool ok) { if (!ok) failures++; report += $"- {(ok ? "PASS" : "FAIL")} {label}\n"; }
        foreach (var (section, expect) in new[] { ("N05S03", "N05S08"), ("N05S01", "N05S01"), ("N04S02", "N04S02") })
        {
            var d = new M01Progress(); d.contributions[4] = 7; d.investigated[4] = true; d.opened[3] = true; d.currentLevel = 5; d.lastMapNode = 5;
            d.events.Add("N5.PREMIO"); d.events.Add("ROCA.N05S01.0A"); d.questItems.Add("Q08.PAQUETE"); d.Quest("Q07").paid = true; d.Quest("Q08").active = true;
            d.offerings.Add(new M01Offering { kind = "Coca", sourceId = "EXP.N05S03.0" }); d.collectedStaticIds.Add("EXP.N05S01.1");
            var room = new M01RoomState { id = section }; d.rooms.Add(room);
            var save = new M01SaveFile { schema = 6, scene = M01Expedition.ScenePath(section), position = new Vector3(9, 9, 9), facing = Vector3.right, progress = d };
            string path = folder + "/" + section + ".json"; File.WriteAllText(path, JsonUtility.ToJson(save)); string before = File.ReadAllText(path);
            bool ok = M01Save.ReadFile(path, out var loaded, out var error);
            Check($"{section}: guardado del esquema 6 legible ({error})", ok); if (!ok) continue;
            string scene = Path.GetFileNameWithoutExtension(loaded.scene);
            Check($"{section}: queda en {expect} (quedó en {scene}) con esquema {loaded.schema}", scene == expect && loaded.schema == 7);
            bool n5 = section.StartsWith("N05");
            Check($"{section}: posición {(n5 ? "en la entrada de la sección" : "sin cambiar")} ({loaded.position})", n5 ? loaded.position == M01Expedition.SectionEntrance(expect) : loaded.position == new Vector3(9, 9, 9));
            var a = loaded.progress;
            Check($"{section}: aportes, investigación, aperturas y premio conservados", a.contributions[4] == 7 && a.investigated[4] && a.opened[3] && a.events.Contains("N5.PREMIO") && a.events.Contains("ROCA.N05S01.0A"));
            Check($"{section}: Q07 pagada, Q08 activa y paquete en el inventario", a.Quest("Q07").paid && a.Quest("Q08").active && a.questItems.Contains("Q08.PAQUETE"));
            Check($"{section}: ofrendas y fuentes recogidas intactas", a.offerings.Count == 1 && a.offerings[0].sourceId == "EXP.N05S03.0" && a.collectedStaticIds.Contains("EXP.N05S01.1"));
            Check($"{section}: la lectura no sobrescribe el archivo", File.ReadAllText(path) == before);
            Check($"{section}: marca N5V3.MIGRATED", a.events.Contains("N5V3.MIGRATED"));
        }
        report += $"\nFinalizado. Fallos: {failures}\n";
        Directory.CreateDirectory("Docs/Implementacion/Niveles/N5_Evidencias");
        File.WriteAllText("Docs/Implementacion/Niveles/N5_Evidencias/Migracion.md", report);
        return report;
    }
}
