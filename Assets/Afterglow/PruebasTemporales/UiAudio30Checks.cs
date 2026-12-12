using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Afterglow.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 30 nov: interfaz, audio y cambios de juego aprobados por el diseñador, en Play Mode. Guarda en un archivo de prueba
/// (M01Save.PathOverride), restaura los ajustes del diseñador (PlayerPrefs) y comprueba que su partida no cambia.
/// </summary>
public sealed class UiAudio30Checks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_11_30";
    protected override string Title => "Interfaz, audio y cambios de juego del 30 nov en Play Mode";
    protected override string ReportFile => "Pruebas_interfaz_audio.md";
    public static string Main() { var g = new GameObject("Pruebas 30 nov"); DontDestroyOnLoad(g); g.AddComponent<UiAudio30Checks>(); return "Pruebas del 30 nov iniciadas"; }
    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
    IEnumerator Go(string room) { M01Expedition.Travel(room, Entry(room), fade: false); yield return Arrival(room); yield return Wait(1.2f); yield return Speak(); }
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    void Teleport(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; Physics.SyncTransforms(); }
    static string Focus => AgNav.Current ? AgNav.Current.key : "(ninguno)";
    IEnumerator Shot(string name) { yield return Capture(name); }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-30nov.json");
        if (File.Exists(testSave)) File.Delete(testSave); M01Save.PathOverride = testSave;
        bool dark0 = AgSettings.Dark, mur0 = AgSettings.Murmurs; int sp0 = AgSettings.TextSpeed; float mv0 = AgSettings.Volume("music");
        try
        {
            AgSettings.Dark = false;
            CompleteBefore(2); var d = Data; d.money = 23; d.fragments = 2; d.restorers = 1; d.teamLevel = 3; d.experience = 40; d.members[0].gems = 7;
            d.members[0].skills = new System.Collections.Generic.List<string> { "ENLAZADOS:1", "VITALIDAD:1" }; M01SkillTree.Apply(); d.members[0].health = 9;

            // ---------------- exploración: música por nivel, menú y pestañas
            yield return Go("N02S01");
            yield return Wait(.6f);
            Check($"Música de N2: Pico y farol completa ({AgAudio.MusicId})", AgAudio.MusicId == "base_A_completa");
            yield return Tap(Key.Escape); yield return Wait(.5f);
            Check("Esc abre el menú en Resumen", AgPauseMenu.IsOpen && AgPauseMenu.Current.tab == "resumen");
            Check("Resumen: «Volver a la pantalla de inicio» y foco inicial en Continuar", AgNav.Focusables(AgNav.Top).Any(f => f.key == "r-ini") && Focus == "r-cont");
            yield return Shot("01_claro_resumen");
            yield return Tap(Key.E); yield return Wait(.3f); Check("E pasa a Inventario", AgPauseMenu.Current.tab == "inventario"); yield return Shot("02_claro_inventario");
            yield return Tap(Key.Q); yield return Wait(.3f); Check("Q vuelve a Resumen", AgPauseMenu.Current.tab == "resumen");
            yield return Tap(Key.Digit3); yield return Wait(.3f); Check("3 salta a Objetos clave", AgPauseMenu.Current.tab == "clave"); yield return Shot("03_claro_objetos_clave");
            yield return Tap(Key.Digit4); yield return Wait(.3f); yield return Shot("04_claro_encargos");
            yield return Tap(Key.Digit5); yield return Wait(.3f); Check("5 abre Habilidades", AgPauseMenu.Current.tab == "habilidades"); yield return Shot("05_claro_habilidades");
            Check("Árbol: sin Platicio unido solo aparece el retrato de la bolivianita", AgNav.Focusables(AgNav.Top).Count(f => f.key.StartsWith("h-ret-")) == 1);
            yield return Tap(Key.Digit6); yield return Wait(.3f); Check("Equipo: sin Platicio, una sola tarjeta", AgNav.Focusables(AgNav.Top).Count(f => f.key.StartsWith("eq-jugar-")) == 1); yield return Shot("06_claro_equipo");
            yield return Tap(Key.Digit7); yield return Wait(.3f); yield return Shot("07_claro_ajustes");
            // inventario: usar un Fragmento
            yield return Tap(Key.Digit2); yield return Wait(.3f);
            AgNav.FocusKey("c-fragments"); yield return Tap(Key.Enter); yield return Wait(.3f); AgNav.FocusKey("inv-usar"); int h0 = d.Active.health, f0 = d.fragments; yield return Tap(Key.Enter); yield return Wait(.3f);
            Check($"Inventario: el Fragmento cura 2 y gasta 1 ({h0}→{d.Active.health})", d.Active.health == Mathf.Min(d.Active.maxHealth, h0 + 2) && d.fragments == f0 - 1);
            // habilidades: comprar Barrido frontal con confirmación
            yield return Tap(Key.Digit5); yield return Wait(.3f); AgNav.FocusKey("n-BARRIDO"); yield return Tap(Key.Enter); yield return Wait(.3f); AgNav.FocusKey("nd-comprar"); yield return Tap(Key.Enter); yield return Wait(.4f);
            Check("La compra pide confirmación", AgNav.Top != null && AgNav.Top.name == "diálogo"); yield return Shot("08_claro_compra");
            int g0 = d.members[0].gems; yield return Tap(Key.Enter); yield return Wait(.4f);
            Check($"Barrido frontal comprado ({g0}→{d.members[0].gems} gemas)", M01SkillTree.Rank(d.members[0], "BARRIDO") == 1 && d.members[0].gems == g0 - 4);
            // Platicio unido: se examina su árbol y se compra con SUS gemas mientras se juega con la bolivianita
            d.UnlockSon(); d.members[1].gems = 6; AgPauseMenu.Current.Render(); yield return Wait(.3f);
            AgNav.FocusKey("h-ret-1"); yield return Tap(Key.Enter); yield return Wait(.3f);
            Check("Con Platicio unido aparecen los dos retratos y se examina su árbol", AgNav.Focusables(AgNav.Top).Count(f => f.key.StartsWith("h-ret-")) == 2 && AgPauseMenu.Current.inspect == 1 && d.activeMember == 0);
            AgNav.FocusKey("n-VITALIDAD"); yield return Tap(Key.Enter); yield return Wait(.3f); AgNav.FocusKey("nd-comprar"); yield return Tap(Key.Enter); yield return Wait(.3f); yield return Tap(Key.Enter); yield return Wait(.3f);
            Check($"Se compra con las gemas del personaje examinado (Platicio {d.members[1].gems}, bolivianita {d.members[0].gems})", M01SkillTree.Rank(d.members[1], "VITALIDAD") == 1 && d.members[1].gems == 4);
            yield return Shot("09_claro_habilidades_platicio");
            yield return Tap(Key.Digit6); yield return Wait(.3f); Check("Equipo con Platicio: dos tarjetas", AgNav.Focusables(AgNav.Top).Count(f => f.key.StartsWith("eq-jugar-")) == 2); yield return Shot("10_claro_equipo_dos");
            // modo oscuro desde Ajustes
            yield return Tap(Key.Digit7); yield return Wait(.3f); AgNav.FocusKey("aj-modo-oscuro"); yield return Tap(Key.Enter); yield return Wait(.4f);
            Check("Ajustes cambia al modo oscuro y se guarda", AgSettings.Dark && PlayerPrefs.GetInt("ag.modo.oscuro") == 1); yield return Shot("11_oscuro_ajustes");
            foreach (var (k, n) in new[] { (Key.Digit1, "12_oscuro_resumen"), (Key.Digit2, "13_oscuro_inventario"), (Key.Digit3, "14_oscuro_objetos_clave"), (Key.Digit4, "15_oscuro_encargos"), (Key.Digit5, "16_oscuro_habilidades"), (Key.Digit6, "17_oscuro_equipo") }) { yield return Tap(k); yield return Wait(.35f); yield return Shot(n); }
            // créditos dentro del juego
            yield return Tap(Key.Digit7); yield return Wait(.3f); AgNav.FocusKey("aj-cred"); yield return Tap(Key.Enter); yield return Wait(.4f);
            Check("Créditos: un cuadro por listado", AgNav.Top != null && AgNav.Top.name == "créditos"); yield return Shot("18_oscuro_creditos");
            yield return Tap(Key.Escape); yield return Wait(.3f); Check("Esc vuelve de los créditos al menú", AgPauseMenu.IsOpen && AgNav.Top.name == "menú");
            yield return Tap(Key.Escape); yield return Wait(.3f); Check("Esc cierra el menú y el juego sigue", !AgPauseMenu.IsOpen && Time.timeScale > 0);
            yield return Tap(Key.I); yield return Wait(.3f); Check("I abre el menú en Inventario", AgPauseMenu.IsOpen && AgPauseMenu.Current.tab == "inventario"); yield return Tap(Key.I); yield return Wait(.3f); Check("I lo vuelve a cerrar", !AgPauseMenu.IsOpen);

            // ---------------- murmullos al hablar
            int v0 = AgAudio.VoiceCount; var npc = FindObjectsByType<M01QuestNPC>().FirstOrDefault(q => q.questId == "Q04");
            if (npc) { Teleport(npc.transform.position + Vector3.right * 1.2f); yield return Wait(.4f); yield return Tap(Key.E); yield return Wait(2.5f); }
            Check($"Murmullos mientras aparece el texto ({AgAudio.VoiceCount - v0} sílabas)", AgAudio.VoiceCount - v0 >= 3);
            yield return Speak(); yield return Wait(.3f);
            // recordatorio del encargo al volver a hablar
            if (npc && !d.Quest("Q04").active) { Teleport(npc.transform.position + Vector3.right * 1.2f); yield return Tap(Key.E); yield return Wait(.6f); for (int i = 0; i < 6 && Dialogue.IsOpen; i++) { yield return Tap(Key.E); yield return Wait(.25f); } }
            d.Quest("Q04").active = true; yield return Wait(.3f);
            if (npc) { Teleport(npc.transform.position + Vector3.right * 1.2f); yield return Wait(.3f); yield return Tap(Key.E); yield return Wait(.5f); }
            Check($"Al volver a hablar, el minero recuerda el encargo (REC.Q04; línea {Dialogue.CurrentId})", Dialogue.IsOpen && Dialogue.CurrentId == "REC.Q04");
            yield return Shot("19_recordatorio_encargo"); yield return Speak();

            // ---------------- conteo oculto de bajas (Q01)
            var q1 = d.Quest("Q01"); q1.active = false; q1.paid = false; q1.count = 0;
            for (int i = 0; i < 3; i++) M01QuestNPC.RecordKill("N01.PRUEBA." + i);
            Check($"Q01: las bajas cuentan aunque no se haya aceptado (conteo {q1.count})", q1.count == 3 && !q1.active);

            // ---------------- muerte → negro → Game Over; guardado automático; reiniciar sin perder nada
            int money = d.money, coca0 = d.offerings.Count; d.money += 5; money = d.money;
            yield return Go("N02S03"); yield return Wait(.5f);
            for (int i = 0; i < 20 && !Player.Dead; i++) { Player.TakeDamage(999); yield return Wait(.2f); }
            yield return Wait(.3f); Check("Al morir no aparece el Game Over antes de la transición a negro", !AgGameOver.Visible);
            float end = Now + 6; while (!AgGameOver.Visible && Now < end) yield return null; yield return Wait(1f);
            Check("Tras el negro aparece el Game Over con sus dos botones", AgGameOver.Visible && AgNav.Focusables(AgNav.Top).Select(f => f.key).OrderBy(x => x).SequenceEqual(new[] { "go-ini", "go-rei" }));
            Check($"Música de Game Over ({AgAudio.MusicId})", AgAudio.MusicId == "gameover_A");
            yield return Shot("20_oscuro_gameover");
            bool saved = M01Save.ReadFile(testSave, out var auto, out string why);
            Check($"Guardado automático en la primera escena del nivel ({(saved ? Path.GetFileNameWithoutExtension(auto.scene) : why)})", saved && auto.scene.EndsWith("N02S01.unity") && auto.progress.money == money);
            AgNav.FocusKey("go-rei"); yield return Tap(Key.Enter);
            yield return Arrival("N02S01"); yield return Wait(1f);
            Check($"Reiniciar nivel: N02S01, vida al máximo y sin perder nada (dinero {d.money})", SceneId == "N02S01" && d.Active.health == d.Active.maxHealth && d.money == money && d.offerings.Count == coca0);
            // volver a la pantalla de inicio desde el Game Over (modo claro)
            AgSettings.Dark = false;
            for (int i = 0; i < 20 && !Player.Dead; i++) { Player.TakeDamage(999); yield return Wait(.2f); }
            end = Now + 6; while (!AgGameOver.Visible && Now < end) yield return null; yield return Wait(1.2f); yield return Shot("21_claro_gameover");
            AgNav.FocusKey("go-ini"); yield return Tap(Key.Enter);
            end = Now + 10; while (SceneId != "M01_MENU" && Now < end) yield return null; yield return Wait(1.5f);
            Check("«Volver a la pantalla de inicio» lleva al título", SceneId == "M01_MENU" && AgNav.Top != null && AgNav.Top.name == "inicio");
            Check("El título ofrece Continuar (la partida se guardó al morir)", AgNav.Focusables(AgNav.Top).Any(f => f.key == "ini-cont") && Focus == "ini-cont");
            Check($"Música de inicio ({AgAudio.MusicId})", AgAudio.MusicId == "inicio_A");
            Check("Fondo del inicio: mapa del mundo de la partida (Mundo 1); un Mundo 2 sin mapa usa el del Mundo 1", AgTitle.ShownWorld == 1 && AgTitle.WorldOf("Assets/Afterglow/Scenes/M02/Nivel1/N01S01.unity") == 2 && AgTitle.MapOf(2) == AgTitle.MapOf(1));
            yield return Shot("22_claro_inicio");
            AgSettings.Dark = true; foreach (Transform c in AgRoot.Screen) Destroy(c.gameObject); AgNav.Clear(); AgTitle.Show(); yield return Wait(1f); yield return Shot("23_oscuro_inicio");
            AgNav.FocusKey("ini-cred"); yield return Tap(Key.Enter); yield return Wait(.5f); yield return Shot("24_oscuro_creditos_inicio"); yield return Tap(Key.Escape); yield return Wait(.3f);
            // Continuar carga el guardado automático
            AgNav.FocusKey("ini-cont"); yield return Tap(Key.Enter); yield return Arrival("N02S01");
            Check($"Continuar retoma en N02S01 con lo conseguido (dinero {Data.money})", SceneId == "N02S01" && Data.money == money);
            Check($"Música de N2 al continuar ({AgAudio.MusicId})", AgAudio.MusicId == "base_A_completa" || AgAudio.MusicId == null);

            // ---------------- jefe: choques por fase
            yield return BossChecks();
        }
        finally
        {
            AgSettings.Dark = dark0; AgSettings.Murmurs = mur0; AgSettings.TextSpeed = sp0; AgSettings.SetVolume("music", mv0);
            M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave);
        }
    }

    IEnumerator BossChecks()
    {
        var d = Data; CompleteBefore(6); M01BossArena.SkipIntro = true;
        M01Expedition.Travel("N06S02", Entry("N06S02"), fade: false); yield return Arrival("N06S02"); yield return Wait(2f); yield return Speak();
        var arena = FindAnyObjectByType<M01BossArena>(); var drill = arena ? arena.drill : null;
        if (!drill) { Check("Arena del jefe encontrada", false); yield break; }
        Check($"Música del jefe ({AgAudio.MusicId})", AgAudio.MusicId == "jefe_A_completa");
        Player.GrantInvulnerability(600);
        foreach (var phase in new[] { 2, 3 })
        {
            drill.Begin(phase); var seen = new System.Collections.Generic.List<string>(); string last = null; float until = Now + 70;
            while (Now < until)
            {
                // el jugador se aparta de la trayectoria para que el taladro llegue a la pared
                var side = Vector3.Cross(Vector3.up, drill.Heading).normalized; var target = drill.transform.position + side * 9; target.y = Player.transform.position.y;
                if (drill.State == "Aviso" && drill.StateTime < .1f) Teleport(target);
                if (drill.State != last) { seen.Add(drill.State); last = drill.State; }
                if (drill.State == "Atascado") break; yield return null;
            }
            string seq = string.Join(" → ", seen.Where(s => s == "Embistiendo" || s == "Volviendo" || s == "Analizando" || s == "Atascado"));
            Note($"Fase {phase}: {seq}");
            if (phase == 2) Check($"Fase 2: el primer choque no lo atasca, vuelve al centro y se atasca en el segundo ({seq})", seq.StartsWith("Embistiendo → Volviendo → Embistiendo → Atascado"));
            else Check($"Fase 3: tres embestidas seguidas con 1 s de análisis junto a la pared y se atasca en la tercera ({seq})", seq.StartsWith("Embistiendo → Analizando → Embistiendo → Analizando → Embistiendo → Atascado"));
            Check($"Fase {phase}: se desatasca antes ({drill.stuckTimes[phase - 1]} s)", drill.stuckTimes[phase - 1] < (phase == 2 ? 7 : 8));
            if (phase == 3) yield return Shot("25_jefe_fase3_atascado");
            drill.Halt(); yield return Wait(.5f);
        }
        Player.GrantInvulnerability(0);
    }
}
