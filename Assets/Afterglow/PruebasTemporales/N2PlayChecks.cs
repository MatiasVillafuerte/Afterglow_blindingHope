using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Recorrido de N2 v3 «Rieles cruzados» en Play Mode (12 nov 2026; diseño aprobado en Docs/Diseno/Niveles/N2_v3/).
/// Teclado simulado por el Input System. Fixture: N1 completado (o estado heredado en el recorrido encadenado).
/// Selector → andén (Platicio, Q03, Q04, montacargas cerrado) → desvío alto (Hangzzer, hueco, rocas, caja, EXP) →
/// cruce (puzle 1: el depósito) → patio (reja de la cuadrilla) → cabina de la aguja (puzle 3) → garganta (puzle 2) →
/// galería (investigación, rocas del montacargas) → montacargas al andén → Q03 → teléfono, altar y N3 abierto.
/// </summary>
public sealed class N2PlayChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N2_Evidencias";
    protected override string Title => "Recorrido N2 v3 en Play Mode";
    public static string Main() { var g = new GameObject("N2 route checks"); DontDestroyOnLoad(g); g.AddComponent<N2PlayChecks>(); return "Recorrido N2 iniciado"; }

    M01RailCart Cart(string id) => FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).FirstOrDefault(c => c.cartId == id);
    IEnumerator Strike(Key direction) { Keys(direction); yield return new WaitForSecondsRealtime(.08f); Keys(direction, Key.X); yield return new WaitForSecondsRealtime(.08f); Keys(); yield return new WaitForSecondsRealtime(.55f); }

    IEnumerator FightId(string id) { var e = Enemy(id); if (e && !e.Defeated) yield return Fight(e); }
    IEnumerator TalkQuest(string quest, float dz) => TalkTo(null, dz, quest);
    IEnumerator TalkTo(string label, float dz, params string[] lines)
    {
        string quest = label == null ? lines[0] : null; if (quest != null) lines = new string[0];
        var npc = quest != null ? (MonoBehaviour)FindObjectsByType<M01QuestNPC>(FindObjectsSortMode.None).FirstOrDefault(q => q.questId == quest)
            : FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.name == label && (m is M01DialoguePoint || m is M01QuestNPC)).OrderBy(m => Vector3.Distance(m.transform.position, Player.transform.position)).FirstOrDefault();
        label ??= "encargo " + quest;
        if (!Check("Personaje presente: " + label, npc)) yield break;
        yield return WaitNpcSettled(); var p = npc.transform.position; yield return Walk(p.x, p.z + dz, false, 10, false); yield return WaitNpcSettled();
        SeenLines.Clear();
        for (int attempt = 0; attempt < 3 && !(Dialogue && Dialogue.IsOpen); attempt++) { yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.25f); }
        yield return Converse();
        if (lines.Length > 0) Check($"{label} dice {string.Join(", ", lines)} (visto: {string.Join(" ", SeenLines)})", lines.All(SeenLines.Contains));
    }

    /// <summary>Como en la prueba anterior: se acerca al suelo bajo el farol y golpea al Hangzzer cuando baja; antes, a los refuerzos cercanos.</summary>
    IEnumerator FightHangzzer(M01Hangzzer hang, float seconds = 60)
    {
        if (!hang) yield break; var enemy = hang.GetComponent<AfterglowEnemy>(); float until = Now + seconds; bool saw = false;
        while (enemy && !enemy.Defeated && !Player.Dead && Now < until)
        {
            saw |= hang.State == "Bajando" || hang.State == "Silbando";
            var worm = FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated && e != enemy && Vector3.Distance(e.transform.position, Player.transform.position) < 3.5f).OrderBy(e => Vector3.Distance(e.transform.position, Player.transform.position)).FirstOrDefault();
            if (worm) { yield return Fight(worm, 6, false); continue; }
            if (hang.State == "Silbando" || hang.State == "Expuesto") { yield return Fight(enemy, 3, false); continue; }
            var p = Player.transform.position; var target = new Vector2(hang.ground.x - 1.1f - p.x, hang.ground.z - p.z);
            Keys(target.magnitude < .3f ? Key.None : Mathf.Abs(target.x) < .15f ? Key.None : target.x > 0 ? Key.RightArrow : Key.LeftArrow, Mathf.Abs(target.y) < .2f ? Key.None : target.y > 0 ? Key.UpArrow : Key.DownArrow);
            yield return null;
        }
        Keys(); yield return HealIfLow();
        Check($"Hangzzer {hang.name} vencido (bajó a silbar: {saw})", enemy && enemy.Defeated);
    }

    IEnumerator FightRoom()
    {
        foreach (var h in FindObjectsByType<M01Hangzzer>(FindObjectsSortMode.None).OrderBy(h => Vector3.Distance(h.ground, Player.transform.position)).ToArray())
        {
            foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated && !e.GetComponent<M01Hangzzer>() && Vector3.Distance(e.transform.position, h.ground) > 4f && Vector3.Distance(e.transform.position, Player.transform.position) < Vector3.Distance(h.ground, Player.transform.position)).OrderBy(e => Vector3.Distance(e.transform.position, Player.transform.position)).ToArray())
                if (e && !e.Defeated) yield return Fight(e);
            yield return FightHangzzer(h);
        }
        foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated).OrderBy(e => Vector3.Distance(e.transform.position, Player.transform.position)).ToArray())
            if (e && !e.Defeated) yield return Fight(e);
    }

    /// <summary>Empuja un carro de vía recta hasta x (de un lado o del otro, según dónde esté el jugador).</summary>
    IEnumerator PushTo(M01RailCart cart, float x, float seconds = 18)
    {
        float end = Now + seconds; bool right = x > cart.transform.position.x;
        while (cart && Now < end && !cart.Latched && (right ? cart.transform.position.x < x - .04f : cart.transform.position.x > x + .04f))
        {
            if (Dialogue && Dialogue.IsOpen) { Keys(); yield return Speak(); end = Now + seconds; }
            var d = cart.transform.position.z - Player.transform.position.z;
            Keys(right ? Key.RightArrow : Key.LeftArrow, Mathf.Abs(d) < .15f ? Key.None : d > 0 ? Key.UpArrow : Key.DownArrow); yield return null;
        }
        Keys(); yield return new WaitForSecondsRealtime(.25f);
    }

    static Key[] Arrows(Vector3 v) => new[] { Mathf.Abs(v.x) < .3f ? Key.None : v.x > 0 ? Key.RightArrow : Key.LeftArrow, Mathf.Abs(v.z) < .3f ? Key.None : v.z > 0 ? Key.UpArrow : Key.DownArrow };

    /// <summary>
    /// Empuja el carro de vía con forma a lo largo de su vía (forward: en el sentido del tronco al ramal) hasta que s llega a
    /// «targetS» o deja de avanzar. El jugador se coloca detrás del carro según la tangente local y empuja con las flechas.
    /// </summary>
    IEnumerator PushAlong(M01RailCart cart, bool forward, float targetS, float seconds = 25)
    {
        float end = Now + seconds, lastS = cart.S, lastMove = Now; float sign = forward ? 1 : -1;
        while (cart && !cart.Latched && Now < end && (forward ? cart.S < targetS - .05f : cart.S > targetS + .05f))
        {
            if (Dialogue && Dialogue.IsOpen) { Keys(); yield return Speak(); end = Now + seconds; }
            var tan = cart.transform.right; tan.y = 0; tan.Normalize();
            var behind = cart.transform.position - tan * sign * 1.08f; var p = Player.transform.position; var gap = behind - p; gap.y = 0;
            if (gap.magnitude > .3f) Keys(Arrows(gap.normalized + tan * sign * .2f)); else Keys(Arrows(tan * sign));
            if (Mathf.Abs(cart.S - lastS) > .02f) { lastS = cart.S; lastMove = Now; }
            if (Now - lastMove > 1.6f && gap.magnitude < .5f) break;
            yield return null;
        }
        Keys(); yield return new WaitForSecondsRealtime(.25f);
    }

    /// <summary>Rodea un carro por su lado libre hasta quedar delante (along &gt; 0) o detrás (along &lt; 0) de él.</summary>
    IEnumerator Around(M01RailCart cart, bool front, float side)
    {
        var tan = cart.transform.right; tan.y = 0; tan.Normalize(); var n = new Vector3(-tan.z, 0, tan.x) * side; var c = cart.transform.position;
        foreach (var w in new[] { c + n * 1.4f - tan * (front ? -1 : 1) * .2f, c + n * 1.4f + tan * (front ? 1.4f : -1.4f), c + tan * (front ? 1.12f : -1.12f) })
            yield return Walk(w.x, w.z, false, 8);
    }

    protected override IEnumerator Route()
    {
        CompleteBefore(2);
        var d = Data;
        // Fixture: compras previstas en la tienda del pueblo antes de N2 (4 Núcleos y 2 Fragmentos), como el recorrido encadenado.
        if (!Chained) { d.restorers = Mathf.Max(d.restorers, 4); d.fragments = Mathf.Max(d.fragments, 2); }
        yield return EnterFromMap(2); if (SceneId != "N02S01") yield break;
        Check("Nivel actual 2 y expedición activa", d.currentLevel == 2 && d.expeditionActive);
        yield return Converse();
        Check("Platicio orienta al entrar (E19) y evalúa el regalo", d.events.Contains("N2.INTRO"));
        yield return Capture("01_Anden");

        // Andén: montacargas cerrado, Q03 junto a A1 y Q04.
        yield return Walk(8, 3.0f); yield return Tap(Key.E); yield return WaitTyped();
        Check("Atajo G1 atrancado antes de cruzarlo desde la galería: «" + (Dialogue && Dialogue.IsOpen ? Dialogue.body.text : "") + "»", Dialogue && Dialogue.IsOpen && SceneId == "N02S01");
        yield return Speak();
        yield return TalkQuest("Q03", 1.3f);
        Check("Q03 aceptado junto a A1 (dos cargas)", d.Quest("Q03").active);
        yield return TalkQuest("Q04", 1.3f);
        Check("Q04 aceptado", d.Quest("Q04").active);

        // Ramal B: cajas a la repisa y desvío alto.
        yield return Walk(-6, 0.8f); yield return Walk(-6, 2.0f, true); yield return Walk(-6, 3.3f, true);
        yield return Walk(-11, 5.2f);
        Check("Ofrenda de la repisa del andén", d.collectedStaticIds.Contains("EXP.N02S01.0"));
        yield return Walk(-13.6f, 5); yield return Door("N02S04"); if (SceneId != "N02S04") yield break;
        yield return Capture("02_Desvio_alto");
        yield return Walk(-5.6f, -3.5f); yield return Walk(-3.8f, -3.5f, true);
        yield return FightId("N02.S04.RESISWORM.1");
        yield return Walk(-1.6f, -3.25f); yield return Walk(0.2f, -2.2f, true); // 23 nov: «Roca (1)», que añadió el diseñador, tapa el punto anterior (-1,5; -2,4)
        yield return FightHangzzer(FindAnyObjectByType<M01Hangzzer>());
        yield return Walk(1, -0.8f);
        Check("Premio de EXP en la terraza 2", d.collectedStaticIds.Contains("TES.N02S04.EXPERIENCE"));
        yield return Walk(2.3f, -1.6f); yield return Walk(5.6f, -1.6f, true);
        Check("Salto del hueco de 1,5 m hasta la cornisa lejana", Player.transform.position.y > 1.2f && Player.transform.position.x > 4.5f);
        // Si el salto aterriza sobre el Resisworm que patrulla la cornisa, se baja de él antes de pelear.
        if (Player.transform.position.y > 2f) { yield return Walk(6.6f, -3.3f, false, 6, false); yield return Walk(6.6f, -0.6f, false, 6, false); }
        yield return FightId("N02.S04.RESISWORM.0");
        foreach (var x in new[] { 6.3f, 7.5f, 8.7f }) { yield return Walk(x, 1.1f); yield return Strike(Key.UpArrow); }
        Check("Tres rocas agrietadas rotas", d.events.Contains("N02.S04.ROCA.0") && d.events.Contains("N02.S04.ROCA.1") && d.events.Contains("N02.S04.ROCA.2"));
        yield return Walk(6.4f, 3.3f); yield return Walk(8.3f, 3.3f);
        Check("Caja de Q04 y ofrenda del nicho", d.questItems.Contains("Q04.CAJA") && d.collectedStaticIds.Contains("EXP.N02S04.0"));
        yield return Walk(5.2f, -1.6f); yield return Walk(2.2f, -1.6f, true); yield return Walk(-2.8f, -3.5f); yield return Walk(-7.5f, -3.6f);
        yield return Walk(-8.5f, -3.3f); yield return Door("N02S01"); if (SceneId != "N02S01") yield break;
        Check("Vuelta del desvío a la repisa del andén", Player.transform.position.y > 1.2f);
        yield return Walk(-6, 3.3f); yield return Walk(-6, 1.0f); yield return Walk(-3, -2);
        yield return TalkQuest("Q04", 1.3f);
        Check("Q04 entregado", d.Quest("Q04").paid && !d.questItems.Contains("Q04.CAJA"));

        // Puzle 1: el depósito.
        yield return Walk(13.6f, -3); yield return Door("N02S02"); if (SceneId != "N02S02") yield break;
        yield return Capture("03_Cruce_estado_inicial");
        yield return TalkTo("Minero cansado", 1.3f, "CH2.01");
        yield return FightRoom();
        var c1 = Cart("C1"); var c2 = Cart("C2"); var porton = FindObjectsByType<M01PlateGate>(FindObjectsSortMode.None).First(g => g.name.StartsWith("Portón"));
        Check("Estado inicial: portón cerrado y C2 dentro del depósito", !porton.Open && c2.transform.position.x < -8.6f);
        yield return Walk(-8, -5); yield return Walk(-7.4f, -3.5f);
        yield return PushTo(c1, 1);
        for (float w = Now + 1.5f; Now < w && !porton.Open;) yield return null;
        Check($"C1 en P1 abre el portón (C1 x={c1.transform.position.x:F2})", porton.Open);
        yield return Walk(-3, -0.4f); yield return Walk(-6.5f, 3.0f); yield return Walk(-13.2f, 3.0f); yield return Walk(-14, 4.3f);
        Check("Dinero escondido en el depósito", d.collectedStaticIds.Contains("TES.N02S02.MONEY"));
        yield return Walk(-13.6f, 2);
        yield return Capture("04_Cruce_dentro_del_deposito");
        yield return PushTo(c2, 8);
        Check($"C2 fuera del depósito y sobre P3 (x={c2.transform.position.x:F2})", c2.transform.position.x > 7.6f);
        yield return Walk(4, -1); yield return Walk(-0.6f, -1); yield return Walk(-0.6f, -3.5f);
        yield return PushTo(c1, 8);
        var reja = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).First(g => g.name == "Reja este");
        for (float w = Now + 3; Now < w && reja.blocker.enabled;) yield return null;
        Check("P2 y P3 a la vez traban abierta la reja este", d.events.Contains("N02.S02.REJA_ABIERTA") && !reja.blocker.enabled);
        Check("Al quitar C1 de P1 el portón se cerró, con C2 ya fuera", !porton.Open);
        yield return Capture("05_Cruce_reja_abierta");
        yield return Walk(11.5f, 4.3f);
        Check("Ofrenda del patio de vías", d.collectedStaticIds.Contains("EXP.N02S02.0"));
        yield return Walk(12, -1.5f); yield return Walk(13.8f, -1.5f); yield return Door("N02S03"); if (SceneId != "N02S03") yield break;

        // Patio del farol: reja de la cuadrilla.
        yield return Capture("06_Patio_cuadrilla");
        var cuadrilla = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).First(g => g.name == "Reja de la cuadrilla");
        Check("Reja de la cuadrilla cerrada al llegar", cuadrilla.blocker.enabled);
        yield return FightRoom();
        for (float w = Now + 3; Now < w && cuadrilla.blocker.enabled;) yield return null;
        Check("Vencida la cuadrilla (Hangzzer, Drilly, 2 Resisworm), la reja se abre", d.events.Contains("N02.S03.CUADRILLA") && !cuadrilla.blocker.enabled);
        yield return Walk(9, -6); yield return Walk(10, -6, true); yield return Walk(11.5f, -6, true);
        Check("Ofrenda de la torre de cajas", d.collectedStaticIds.Contains("EXP.N02S03.0"));
        yield return Walk(9, -4); yield return Walk(-9, -1); yield return Walk(-9, 1.8f, true);
        yield return TalkTo("Minero principiante", 1.3f, "CH2.02");
        yield return Walk(-6, 3.4f); yield return Door("N02S07"); if (SceneId != "N02S07") yield break;

        // Puzle 3: la carga como escalón.
        yield return Capture("07_Cabina_estado_inicial");
        yield return FightRoom();
        yield return TalkTo("Minero principiante", 1.3f, "N2A.01", "N2A.02");
        var k2 = Cart("K2"); var aguja = FindAnyObjectByType<M01RailSwitch>();
        Check("Aguja inicial en A (depósito)", !aguja.branchB);
        yield return Walk(-10.5f, -4); yield return Walk(-10.4f, -2.5f);
        yield return PushAlong(k2, true, 999);
        Check($"Por A el carro se detiene ante el portón cerrado (s={k2.S:F2}, x={k2.transform.position.x:F2})", !k2.OnTrunk && k2.transform.position.x < 5 && !k2.OnPlate);
        yield return Around(k2, true, -1);
        yield return PushAlong(k2, false, k2.TrunkLength - 1.6f);
        Check("Carro devuelto al tronco empujando desde delante", k2.OnTrunk);
        yield return Walk(0.8f, -4.2f); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
        Check("Aguja en B (cabina)", aguja.branchB);
        yield return Walk(k2.transform.position.x - 1.2f, -4.0f); yield return Walk(k2.transform.position.x - 1.12f, -2.5f);
        yield return PushAlong(k2, true, 999);
        Check($"Por B el carro llega bajo la cabina (x={k2.transform.position.x:F2})", k2.transform.position.x > 6.4f && Mathf.Abs(k2.transform.position.z + 2.5f) < .2f);
        yield return Walk(5.6f, -2.5f); yield return Walk(6.8f, -2.5f, true);
        Check($"Sobre el carro (altura {Player.transform.position.y:F2})", Player.transform.position.y > .9f);
        yield return Walk(9.7f, -2.2f, true);
        Check($"En la cabina, a +2,2 (altura {Player.transform.position.y:F2})", Player.transform.position.y > 2f);
        yield return Capture("08_Cabina_desde_el_carro");
        yield return Walk(10.5f, -1.6f); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.5f);
        Check("La palanca de la cabina abre el portón", d.events.Contains("N02.S07.PORTON"));
        yield return Walk(11.2f, -3.2f); yield return Walk(12.2f, -1.6f);
        Check("Núcleo y ofrenda de la cabina", d.collectedStaticIds.Contains("TES.N02S07.CORE") && d.collectedStaticIds.Contains("EXP.N02S07.0"));
        yield return Walk(9.6f, -2.5f); yield return Walk(8.3f, -2.5f);
        Check("Bajada al hueco entre el carro y la cabina", Player.transform.position.y < .5f);
        yield return PushAlong(k2, false, k2.TrunkLength - 1.6f);
        Check("Carro de vuelta en el tronco", k2.OnTrunk);
        yield return Walk(0.8f, -4.2f); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
        Check("Aguja de vuelta en A", !aguja.branchB);
        yield return Walk(k2.transform.position.x - 1.2f, -4.0f); yield return Walk(k2.transform.position.x - 1.12f, -2.5f);
        yield return PushAlong(k2, true, 999, 30);
        Check($"La carga entra en el depósito y se engancha (Q03 2/2) · x={k2.transform.position.x:F2}", d.events.Contains("Q03.CARRO2") && k2.Latched);
        yield return Capture("09_Cabina_carga_en_deposito");
        yield return Walk(5, 3.6f); yield return Walk(0, -0.6f); yield return Walk(-11.6f, -4.5f); yield return Door("N02S03"); if (SceneId != "N02S03") yield break;
        yield return Walk(10, -2); yield return Walk(13.4f, -2); yield return Door("N02S06"); if (SceneId != "N02S06") yield break;

        // Puzle 2: la garganta.
        yield return Capture("10_Garganta_estado_inicial");
        foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated && e.transform.position.x < -4).ToArray()) yield return Fight(e);
        yield return TalkTo("Minero veterano", -1.3f, "N2G.01", "N2G.02");
        yield return Walk(-14, 2.5f);
        Check("Ofrenda de la orilla oeste", d.collectedStaticIds.Contains("EXP.N02S06.0"));
        var k1 = Cart("K1");
        yield return Walk(-11, 2.6f); yield return Walk(-9, 5.2f, true); yield return Walk(-7, 5.2f, true); yield return Walk(-5, 5.4f, true);
        yield return Walk(-1.1f, 5.4f); yield return Walk(1.6f, 5.4f, true); yield return Walk(2.2f, 5.4f);
        Check("Pasarela cruzada con el salto de 1,5 m y Fragmento recogido", Player.transform.position.x > 1 && Player.transform.position.y > 1.6f && d.collectedStaticIds.Contains("TES.N02S06.FRAGMENT"));
        yield return Walk(4, 5.2f); yield return Walk(6, 5.2f); yield return Walk(8, 5.2f); yield return Walk(8, 3);
        yield return FightRoom();
        yield return Walk(6, 2.4f); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(1.6f);
        Check("La polea baja el puente", d.events.Contains("N02.S06.PUENTE"));
        yield return Capture("11_Garganta_puente_bajado");
        yield return Walk(4, -1.9f); yield return Walk(-4, -1.9f); yield return Walk(-10, -1.9f); yield return Walk(-13.5f, -1.9f); yield return Walk(-13.5f, -3);
        yield return PushTo(k1, 12, 25);
        var estacion = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).First(g => g.name == "Reja de la estación");
        for (float w = Now + 3; Now < w && estacion.blocker.enabled;) yield return null;
        Check($"La carga cruza el puente y se engancha en la estación (Q03 1/2) · x={k1.transform.position.x:F2}", d.events.Contains("Q03.CARRO1") && k1.Latched && !estacion.blocker.enabled);
        yield return Walk(13, -2); yield return Walk(15, -3); yield return Door("N02S05"); if (SceneId != "N02S05") yield break;

        // Galería del derrumbe: investigación y rocas del montacargas.
        yield return Capture("12_Galeria");
        yield return FightRoom();
        yield return Walk(7, -6.5f);
        Check("Ofrenda de la galería", d.collectedStaticIds.Contains("EXP.N02S05.0"));
        yield return Walk(-4.5f, 2.2f); yield return Walk(-4.5f, 4, true); yield return Walk(-4.5f, 6, true); yield return Walk(-3.6f, 7.6f, true);
        yield return Tap(Key.E); yield return Converse(); // 13 nov: el minero está sobre las gradas (−5; 8)
        Check("Investigación de N2 registrada", d.investigated[1]);
        Note($"\nRuta N2 automatizada hasta investigar: {Now - started:F1} s (incluye diálogos, capturas y combates).");
        yield return Walk(-4, 7.3f); yield return Walk(-4.5f, 5.8f); yield return Walk(-4.5f, 3.8f); yield return Walk(-4.5f, 1.5f); yield return Walk(5.4f, -1);
        yield return Walk(9, -0.8f, false, 6, false);
        Check($"Las rocas tapan la puerta G2: no se llega sin romperlas (x={Player.transform.position.x:F2})", Player.transform.position.x < 6.9f && !d.events.Contains("N02.ATAJO"));
        yield return Walk(5.9f, -1.5f); yield return Strike(Key.RightArrow); yield return Walk(5.9f, -0.1f); yield return Strike(Key.RightArrow);
        yield return Walk(7.2f, -1.5f); yield return Strike(Key.RightArrow); yield return Walk(7.2f, -0.1f); yield return Strike(Key.RightArrow);
        Check("Cuatro rocas del atajo rotas con el pico", Enumerable.Range(0, 4).All(k => d.events.Contains("N02.S05.ROCA." + k)));
        yield return Walk(9, -0.8f); yield return Door("N02S01"); if (SceneId != "N02S01") yield break;
        Check($"El atajo G lleva al andén y G1 queda abierta ({Player.transform.position})", d.events.Contains("N02.ATAJO") && Vector3.Distance(Player.transform.position, new Vector3(8, .05f, 2.7f)) < 1.5f);

        // Entrega de Q03 y apertura de N3.
        yield return TalkQuest("Q03", 1.3f);
        Check("Q03 entregado con las dos cargas", d.Quest("Q03").paid);
        yield return PayAndOpen(1, M01Progress.Quotas[1]);
    }
}
