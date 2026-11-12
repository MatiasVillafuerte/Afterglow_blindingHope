using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fase 3 (12 nov): salas nuevas de N1 (N01S05–N01S07), sus puertas en las salas aprobadas y el atajo de rocas.
/// Se abre en N01S02 con el pico (fixture: prólogo e inicio de N1 hechos). Recorre:
/// cantera → galería de vagonetas (minero, rocas, Fragmento, derrumbe con aviso, Núcleo) → vuelta a la cantera →
/// taller (atajo cerrado, salida norte) → túnel (fosos, inicio de tramo tras caer, dinero, minero) → garganta (rocas del
/// atajo, vuelta al taller y regreso) → mirador (minero veterano, ofrendas, pared agrietada, EXP) → garganta.
/// </summary>
public sealed class N1ExpansionChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Nivel1/Ampliacion_2026_11_12";
    protected override string Title => "Ampliación de N1 (fase 3) en Play Mode";
    public static string Main() { var g = new GameObject("N1 expansion checks"); DontDestroyOnLoad(g); g.AddComponent<N1ExpansionChecks>(); return "Ampliación N1 iniciada"; }

    M01PlayerRules Rules => Player.GetComponent<M01PlayerRules>();
    IEnumerator Strike(Key direction) { Keys(direction); yield return new WaitForSecondsRealtime(.08f); Keys(direction, Key.X); yield return new WaitForSecondsRealtime(.08f); Keys(); yield return new WaitForSecondsRealtime(.55f); }
    IEnumerator TalkTo(string label, params string[] lines) => TalkFrom(label, -1.3f, lines);
    IEnumerator TalkFrom(string label, float dz, params string[] lines)
    {
        var npc = FindObjectsByType<M01DialoguePoint>(FindObjectsSortMode.None).FirstOrDefault(d => d.name == label);
        if (!Check("Minero de conversación presente: " + label, npc)) yield break;
        var rig = npc.GetComponentInChildren<M01CharacterRig>();
        Check($"{label} usa su figura ({(rig ? rig.name : "sin figura")})", rig && rig.name.Replace(" ", "").ToLower().Contains(label.Replace(" ", "").ToLower()));
        yield return WaitNpcSettled();
        var p = npc.transform.position; yield return Walk(p.x, p.z + dz, false, 10); yield return WaitNpcSettled();
        SeenLines.Clear();
        for (int attempt = 0; attempt < 3 && !(Dialogue && Dialogue.IsOpen); attempt++) { yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.25f); }
        yield return Converse();
        Check($"{label} dice {string.Join(", ", lines)} (visto: {string.Join(" ", SeenLines)})", lines.All(SeenLines.Contains));
    }
    IEnumerator FightAll() { foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated).OrderBy(e => Vector3.Distance(e.transform.position, Player.transform.position)).ToArray()) yield return Fight(e); }
    IEnumerator TravelTo(string scene, Vector3 at) { M01Expedition.Travel(scene, at, false, false, true); yield return Arrival(scene); }

    protected override IEnumerator Route()
    {
        CompleteBefore(1);
        var d = Data; d.currentLevel = 1; d.expeditionActive = true; d.expeditionAttempt = Mathf.Max(1, d.expeditionAttempt);
        yield return new WaitForSecondsRealtime(.5f);
        Rules.hasPickaxe = true; Player.SynchronizeWorldOneState();
        started = Now;

        // ---------- N01S02 → N01S05 ----------
        var west = FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).FirstOrDefault(x => x.destination == "N01S05");
        if (!Check("N01S02 tiene la puerta oeste a la galería de vagonetas", west)) yield break;
        yield return TravelTo("N01S02", new Vector3(-8, .05f, -4.5f));
        yield return Walk(-9.4f, -3f); yield return Capture("01_N01S02_puerta_oeste");
        yield return Door("N01S05"); if (SceneId != "N01S05") yield break;
        yield return Capture("02_N01S05_entrada");
        Check("Galería: 2 vagonetas viejas, 2 premios, derrumbe y 2 Resisworm",
            FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "Vagoneta vieja") == 2 && FindObjectsByType<M01Treasure>(FindObjectsSortMode.None).Length == 2
            && FindAnyObjectByType<M01RockfallTrap>() && FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Length == 2);
        yield return TalkTo("Minero cansado", "CH1.04");
        yield return FightAll();
        int frag = d.fragments, cores = d.restorers, offers = d.offerings.Count;
        foreach (float z in new[] { -2.5f, -3.5f, -1.5f }) { yield return Walk(8.2f, z); yield return Strike(Key.RightArrow); }
        Check("Rocas agrietadas del nicho rotas", d.events.Contains("N01.S05.ROCA.1"));
        yield return Walk(11.8f, -3f); yield return Walk(11.8f, -1.8f);
        yield return Capture("03_N01S05_nicho");
        Check($"Nicho: Fragmento y ofrenda (fragmentos {frag} → {d.fragments}, ofrendas {offers} → {d.offerings.Count})", d.collectedStaticIds.Contains("TES.N01S05.FRAGMENTO") && d.fragments == frag + 1 && d.collectedStaticIds.Contains("EXP.N01S05.0"));
        yield return Walk(8f, -2.5f); yield return Walk(2.5f, 2.8f); yield return Walk(2.5f, 4.9f, true); yield return Walk(4.8f, 5.2f, true);
        int hp = Player.Health; var trap = FindAnyObjectByType<M01RockfallTrap>();
        yield return Walk(7.5f, 5.2f); yield return Capture("04_N01S05_derrumbe_aviso");
        yield return Walk(10.3f, 5.3f);
        Check($"Derrumbe con aviso en la repisa: {trap.Spawned} piedras, vida {hp} → {Player.Health}", trap.Spawned > 0);
        Check($"Núcleo de la repisa (núcleos {cores} → {d.restorers})", d.collectedStaticIds.Contains("TES.N01S05.NUCLEO") && d.restorers == cores + 1);
        yield return Walk(4.8f, 5.2f); yield return Walk(2.5f, 2.5f); yield return Walk(-10.6f, -4.9f);
        yield return Door("N01S02"); if (SceneId != "N01S02") yield break;
        Check($"Vuelta a la cantera junto a la puerta oeste ({Player.transform.position})", Vector3.Distance(Player.transform.position, new Vector3(-9, .05f, -3.6f)) < 1.2f);

        // ---------- N01S03: atajo cerrado y salida norte ----------
        yield return TravelTo("N01S03", new Vector3(-4.4f, .05f, -3.2f));
        var back = FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).FirstOrDefault(x => x.destination == "N01S04");
        Check("El taller ya no tiene paso directo a la garganta salvo el atajo", back && back.requiredEvent == "N01.S04.ATAJO" && FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).Count(x => x.destination == "N01S04") == 1);
        yield return Walk(-4.6f, -3.2f); yield return Tap(Key.E); yield return WaitTyped();
        Check("Atajo cerrado desde el taller: «" + (Dialogue && Dialogue.IsOpen ? Dialogue.body.text : "") + "»", Dialogue && Dialogue.IsOpen && Dialogue.body.text.Contains("Desde aquí no se pueden romper") && SceneId == "N01S03");
        yield return Speak();
        yield return FightAll();
        // La roca agrietada del cuello cierra la salida norte (ruta principal, como en N1PlayChecks): se rompe con el pico.
        yield return Walk(-6f, 7.5f);
        for (int attempt = 0; attempt < 4 && !Data.events.Contains("N01.S03.ROCA_ROTA"); attempt++)
        { Keys(Key.UpArrow); yield return new WaitForSecondsRealtime(.12f + attempt * .08f); Keys(); yield return Tap(Key.X); yield return new WaitForSecondsRealtime(.4f); }
        Check("Roca del cuello rota hacia el túnel", Data.events.Contains("N01.S03.ROCA_ROTA"));
        yield return Walk(-6f, 10.65f); yield return Capture("05_N01S03_salida_tunel");
        yield return Door("N01S06"); if (SceneId != "N01S06") yield break;

        // ---------- N01S06: túnel ----------
        yield return Capture("06_N01S06_entrada");
        yield return Fight(Enemy("N01.S06.RESISTANCE.0"));
        yield return Walk(-7.4f, 0); yield return Walk(-4f, 0, true);
        Check($"Primer foso de 2 m saltado; inicio de tramo {Rules.sectionEntrance}", Player.transform.position.y > -.2f && Vector3.Distance(Rules.sectionEntrance, new Vector3(-4, .05f, 0)) < .1f);
        yield return Fight(Enemy("N01.S06.RESISTANCE.1"));
        // Caída a propósito al segundo foso: daño de caída y vuelta al inicio del tramo, no a la entrada de la sala.
        hp = Player.Health; yield return Walk(-4f, 0);
        for (float end = Now + 4; Now < end && Player.transform.position.y > -1;) { Keys(Key.RightArrow); yield return null; }
        Keys(); for (float end = Now + 6; Now < end && !Rules.Recovering;) yield return null; for (float end = Now + 6; Now < end && Rules.Recovering;) yield return null;
        yield return new WaitForSecondsRealtime(.3f);
        Check($"Caer al foso devuelve al inicio del tramo ({Player.transform.position}) con daño ({hp} → {Player.Health})", Vector3.Distance(Player.transform.position, new Vector3(-4, .05f, 0)) < 1f && Player.Health < hp);
        yield return HealIfLow();
        int money = d.money;
        yield return Walk(-2f, 2.6f); yield return Walk(-2f, 4.8f, true);
        Check($"Nicho alto: dinero {money} → {d.money}", d.collectedStaticIds.Contains("TES.N01S06.DINERO") && d.money == money + 10);
        yield return Walk(-2f, 2f); yield return Walk(0.6f, 0); yield return Walk(4f, 0, true);
        Check($"Segundo foso saltado; inicio de tramo {Rules.sectionEntrance}", Player.transform.position.y > -.2f && Vector3.Distance(Rules.sectionEntrance, new Vector3(4, .05f, 0)) < .1f);
        yield return Fight(Enemy("N01.S06.RESISTANCE.2"));
        yield return TalkFrom("Minero principiante", 1.3f, "CH1.03");
        yield return Capture("07_N01S06_descanso");
        yield return Walk(10.5f, 0); yield return Walk(13f, 3.5f);
        yield return Door("N01S04"); if (SceneId != "N01S04") yield break;
        Check($"Llegada a la garganta por el sur ({Player.transform.position})", Vector3.Distance(Player.transform.position, new Vector3(5, .05f, -5.8f)) < 1.2f);
        Check("La entrada sur de la garganta vuelve al túnel", FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).Any(x => x.destination == "N01S06"));

        // ---------- N01S04: atajo ----------
        yield return Walk(-1.1f, -4.2f); yield return Capture("08_N01S04_atajo_rocas");
        yield return Tap(Key.E); yield return WaitTyped();
        Check("Atajo tapado por rocas: «" + (Dialogue && Dialogue.IsOpen ? Dialogue.body.text : "") + "»", Dialogue && Dialogue.IsOpen && Dialogue.body.text.Contains("Rómpelas") && SceneId == "N01S04");
        yield return Speak();
        yield return Strike(Key.LeftArrow);
        Check("Rocas del atajo rotas con el pico", d.events.Contains("N01.S04.ATAJO"));
        yield return Walk(-2.1f, -4.2f);
        yield return Door("N01S03"); if (SceneId != "N01S03") yield break;
        Check($"Atajo devuelve al taller ({Player.transform.position})", Vector3.Distance(Player.transform.position, new Vector3(-4.4f, .05f, -3.2f)) < 1.2f);
        yield return Walk(-4.7f, -3.2f); yield return Door("N01S04"); if (SceneId != "N01S04") yield break;
        Check("Con las rocas rotas el atajo funciona en los dos sentidos", Vector3.Distance(Player.transform.position, new Vector3(-1.3f, .05f, -4.2f)) < 1.2f);

        // ---------- N01S04 → N01S07 ----------
        yield return TravelTo("N01S04", new Vector3(4, .05f, 8.2f));
        yield return Walk(4, 8.7f); yield return Capture("09_N01S04_puerta_mirador");
        yield return Door("N01S07"); if (SceneId != "N01S07") yield break;
        yield return Capture("10_N01S07_entrada");
        yield return FightAll();
        offers = d.offerings.Count;
        yield return Walk(0.4f, 0); yield return Walk(2f, 0, true); yield return Walk(4f, 0.5f, true);
        yield return Walk(6f, 0); yield return Walk(4f, -1.2f);
        Check($"Ofrendas del mirador ({offers} → {d.offerings.Count})", d.collectedStaticIds.Contains("EXP.N01S07.0") && d.collectedStaticIds.Contains("EXP.N01S07.1"));
        yield return TalkTo("Minero veterano", "CH1.01", "CH1.02");
        yield return Capture("11_N01S07_mirador");
        yield return Walk(2f, 0); yield return Walk(-1f, 0); yield return Walk(-5.3f, 3.4f);
        yield return Strike(Key.UpArrow);
        Check("Pared agrietada rota", d.events.Contains("N01.S07.ROCA.1"));
        frag = d.fragments; int exp = (d.teamLevel * 100 + d.experience);
        yield return Walk(-5.5f, 5.4f); yield return Walk(-4.5f, 2.2f);
        Check($"Fragmento tras la pared y EXP del suelo (fragmentos {frag} → {d.fragments}, EXP {exp} → {(d.teamLevel * 100 + d.experience)})", d.collectedStaticIds.Contains("TES.N01S07.FRAGMENTO") && d.collectedStaticIds.Contains("TES.N01S07.EXP") && d.fragments == frag + 1);
        yield return Walk(-5.5f, -3.3f);
        yield return Door("N01S04"); if (SceneId != "N01S04") yield break;
        Check($"Vuelta a la orilla norte de la garganta ({Player.transform.position})", Vector3.Distance(Player.transform.position, new Vector3(4, .05f, 8.2f)) < 1.2f);

        // Premios únicos: volver a la galería no los repone.
        yield return TravelTo("N01S05", M01Expedition.SectionEntrance("N01S05"));
        Check("Los premios TES no reaparecen al volver", FindObjectsByType<M01Treasure>(FindObjectsSortMode.None).Length == 0);
        Note($"\nRecorrido automatizado de las salas nuevas: {Now - started:F1} s (incluye diálogos, combates y capturas).");
    }
}
