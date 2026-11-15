using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// N5 v3 (15 nov 2026) en Play Mode: estación S00 (minero sin carro, Q08, rocas del riel, empujar la vagoneta al botón,
/// «Todavía no» y «Subir»), repetición desde el andén con los minerales a 0, una caída a propósito en E1, las seis escenas con
/// las rutas del simulador (Tools/Documentacion/N5_v3_Simulador.py) a 60 fotogramas/s exactos, recuento y premio en S08,
/// entrega de Q08, vagoneta al botón para abrir la reja, investigación y aporte.
/// </summary>
public sealed class N5PlayChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N5_Evidencias";
    protected override string Title => "Recorrido N5 v3 en Play Mode";
    public static string Main() { var g = new GameObject("N5 route checks"); DontDestroyOnLoad(g); g.AddComponent<N5PlayChecks>(); return "Recorrido N5 iniciado"; }
    /// <summary>Solo el recorrido E1–E6 y el recuento en S08 (para iterar rápido); informe en Recorrido.md.</summary>
    public static bool RideOnly;
    public static string Ride() { RideOnly = true; return Main(); }
    protected override string ReportFile => RideOnly ? "Recorrido.md" : "Pruebas.md";
    static readonly float DX = 7f / 60f;
    JObject plan; JObject Room(string id) => (JObject)plan["rooms"].First(r => (string)r["id"] == id);
    string Pos => $"({Player.transform.position.x:F1}, {Player.transform.position.y:F2}, {Player.transform.position.z:F1})";
    Transform Npc(string label) => FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(s => s.gameObject.name == label).Select(s => s.transform).FirstOrDefault();

    IEnumerator TalkTo(Transform npc, float side = -1.4f)
    {
        if (!npc) { Note("  · personaje no encontrado en " + SceneId); yield break; }
        var at = npc.position; string scene = SceneId;
        yield return Walk(at.x + side, at.z - .6f, false, 14, false);
        if (SceneId != scene) yield break;
        yield return Walk(at.x + side * .9f, at.z, false, 6, false);
        if (SceneId != scene) yield break;
        yield return Tap(Key.E);
    }

    /// <summary>S00: de la entrada (+2,4) bajan dos gradas, el pasillo bajo (0), salto a la piedra elevada (+1,2) y a la sala de los rieles (+2,4).</summary>
    IEnumerator GoToRails()
    {
        foreach (var (x, z, jump) in new[] { (-19.4f, 5.6f, false), (-16.6f, 5.5f, false), (-9.4f, 5.0f, false), (-5.1f, 4.0f, false), (-5.1f, 2.0f, false), (-5.1f, -3.8f, false), (1.0f, -5.2f, false), (4.0f, -4.8f, true), (7.6f, -4.8f, true) })
            yield return Walk(x, z, jump, 14, false);
        Check($"S00: gradas, pasillo bajo, piedra elevada y sala de los rieles a pie {Pos}", Player.transform.position.y > 2.2f && Player.transform.position.x > 5.8f);
    }

    bool OnFloor(Vector3 p, float h) => Room(SceneId)["slabs"].Any(sl => Mathf.Abs((float)sl[5] - h) < .05f && Mathf.Abs(p.x - (float)sl[1]) < (float)sl[3] / 2 - .45f && Mathf.Abs(p.z - (float)sl[2]) < (float)sl[4] / 2 - .45f);

    /// <summary>Rompe una roca del riel acercándose por un lado que sea suelo de la sala y no tenga otra roca; si el jugador cae, vuelve a subir.</summary>
    IEnumerator BreakRock(M01BreakableRock rock)
    {
        var others = FindObjectsByType<M01BreakableRock>(FindObjectsSortMode.None);
        for (int attempt = 0; attempt < 6 && rock && rock.gameObject.activeSelf; attempt++)
        {
            if (Player.transform.position.y < 2f || Player.transform.position.x < 5.6f) yield return GoToRails();
            var c = rock.GetComponent<BoxCollider>().bounds.center; var p = Player.transform.position;
            var dirs = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward }.Select(d => d * (attempt < 3 ? 1.35f : 1.15f))
                .Where(o => OnFloor(c + o, 2.4f) && !others.Any(r => r && r != rock && r.gameObject.activeSelf && Vector3.Distance(r.GetComponent<BoxCollider>().bounds.center, c + o) < 1.1f))
                .OrderBy(o => Vector3.Distance(c + o, p)).ToList();
            if (dirs.Count == 0) { Note($"  · sin lado libre para la roca {rock.eventId}"); yield break; }
            var off = dirs[attempt % dirs.Count];
            yield return Walk(c.x + off.x, c.z + off.z, false, 10, false);
            yield return Face(off.x < -.1f ? Key.RightArrow : off.x > .1f ? Key.LeftArrow : off.z < 0 ? Key.UpArrow : Key.DownArrow);
            yield return Tap(Key.X); yield return new WaitForSecondsRealtime(.7f);
        }
    }

    /// <summary>Empuja una vagoneta de vía con forma desde detrás, rodeándola si hace falta, hasta su botón.</summary>
    IEnumerator PushCart(M01RailCart cart, string eventId, float timeout = 90)
    {
        float end = Now + timeout, nextLog = 0; yield return HealIfLow();
        while (!Data.events.Contains(eventId) && Now < end && !Player.Dead)
        {
            if (Dialogue && Dialogue.IsOpen) { Keys(); yield return Speak(); continue; }
            var near = FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated && !e.stationary && Mathf.Abs(e.transform.position.y - Player.transform.position.y) < .8f && Vector3.Distance(e.transform.position, Player.transform.position) < 2.2f).FirstOrDefault();
            if (near) { Keys(); yield return Fight(near, 8, false); continue; }
            if (SceneId == "N05S01" && Player.transform.position.y < 2f) { Keys(); yield return GoToRails(); continue; }
            var tan = cart.transform.right; tan.y = 0; tan.Normalize(); var n = new Vector3(-tan.z, 0, tan.x);
            var rel = Player.transform.position - cart.transform.position; rel.y = 0;
            float along = Vector3.Dot(rel, tan), lateral = Vector3.Dot(rel, n), fy = cart.transform.position.y;
            Vector3 goal; bool push = false;
            // Rodeo por el lado que es suelo de la sala (en S00 un lado da al hueco interior de la «C»).
            float side = lateral >= 0 ? 1 : -1; if (!OnFloor(cart.transform.position + n * side * 1.7f, fy)) side = -side;
            if (along > -cart.halfLength - .1f) goal = cart.transform.position + n * side * 1.7f - tan * (along > cart.halfLength ? 0f : cart.halfLength + 1.0f);
            else if (Mathf.Abs(lateral) > .35f) goal = cart.transform.position - tan * (cart.halfLength + .6f);
            else { goal = cart.transform.position + tan * 3f; push = true; }
            if (Now >= nextLog) { nextLog = Now + 4; Note($"  · empuje: jugador {Pos} carro {cart.transform.position} s {cart.S:F1} a lo largo {along:F2} lateral {lateral:F2} meta {goal} empujar {push}"); }
            if (!push) { Keys(); yield return Walk(goal.x, goal.z, false, 6, false); continue; }
            var d = goal - Player.transform.position; d.y = 0;
            Key h = Mathf.Abs(d.x) < (push ? .3f : .12f) * d.magnitude ? Key.None : d.x > 0 ? Key.RightArrow : Key.LeftArrow;
            Key v = Mathf.Abs(d.z) < (push ? .3f : .12f) * d.magnitude ? Key.None : d.z > 0 ? Key.UpArrow : Key.DownArrow;
            Keys(h, v); yield return null;
        }
        Keys(); yield return new WaitForSecondsRealtime(.3f);
    }

    /// <summary>Reproduce la ruta del simulador en una escena del recorrido (acción en el primer fotograma con x ≥ x_acción).</summary>
    IEnumerator RideScene(string id, bool fallFirst)
    {
        yield return Arrival(id); if (SceneId != id) yield break;
        var ride = FindAnyObjectByType<M01MineCartRide>(); ride.testControl = true;
        var route = (JArray)Room(id)["rideSettings"]["route"]; int i = 0, attempts = ride.Attempts; bool fell = false;
        if (fallFirst)
        {
            float t0 = Now; int before = 0; while (ride.Attempts == attempts && Now - t0 < 20) { before = ride.Collected; yield return null; }
            fell = ride.Attempts == attempts + 1;
            Check($"{id}: sin saltar el primer hueco se cae y la escena vuelve a empezar conservando los {before} minerales recogidos ({ride.LastFail})", fell && before > 0 && ride.Collected == before && ride.X < 10);
            attempts = ride.Attempts;
        }
        if (id == "N05S02") yield return Capture("05_E1_inicio");
        var shotsAt = RideOnly ? new[] { 35f, 95f, 155f, 205f } : new[] { 60f }; int nextShot = id == "N05S02" && !RideOnly ? shotsAt.Length : 0; float end = Now + 120;
        while (SceneId == id && !ride.Finished && Now < end)
        {
            if (ride.Attempts != attempts) { Note($"  · {id}: caída inesperada en x {ride.X:F1} ({ride.LastFail}); acciones enviadas {i}"); attempts = ride.Attempts; i = 0; }
            if (i < route.Count && ride.X >= (float)route[i][0] - DX / 2) { var a = (string)route[i][1]; if (ride.X > (float)route[i][0] + DX) Note($"  · {id}: acción {i} ({a}) tarde: x {ride.X:F2} en vez de {(float)route[i][0]:F2}"); if (a == "jump") ride.TestJump(); else ride.TestLane(a == "up" ? -1 : 1); i++; }
            if (nextShot < shotsAt.Length && ride.X > shotsAt[nextShot]) { StartCoroutine(Capture(RideOnly ? $"Camara_{id}_{shotsAt[nextShot]:0}" : "06_" + id + "_recorrido")); nextShot++; } // en paralelo: la ruta no se detiene
            yield return null;
        }
        int expected = (int)Room(id)["rideSettings"]["routeMinerals"];
        Check($"{id} ({(string)Room(id)["name"]}): la ruta llega sin caídas · {ride.Collected} minerales (simulador {expected}) · {ride.Hits} impactos de Lighmet · vida {Player.Health}", ride.Finished && ride.Attempts == attempts);
        Note($"  · {id}: total del recorrido {M01MineCartRide.RunMinerals}");
    }

    protected override IEnumerator Route()
    {
        plan = JObject.Parse(File.ReadAllText("Docs/Diseno/Niveles/N5_Plano.json")); int threshold = (int)plan["threshold"];
        CompleteBefore(5);
        if (RideOnly)
        {
            M01MineCartRide.RunMinerals = 0; Time.captureFramerate = 60; M01Expedition.Travel("N05S02", M01LevelEntrances.Entries["N05S02"], fade: true);
            string[] only = { "N05S02", "N05S03", "N05S04", "N05S05", "N05S06", "N05S07" };
            for (int k = 0; k < only.Length; k++) yield return RideScene(only[k], k == 0);
            yield return Arrival("N05S08"); Time.captureFramerate = 0; float w = Now + 5; while (!Dialogue.IsOpen && Now < w) yield return null;
            Note($"Total del recorrido: {M01MineCartRide.RunMinerals}; diálogo {Dialogue.CurrentId}"); yield return Speak();
            Check($"S08: {M01MineCartRide.RunMinerals} ≥ {threshold}: premio N5.04", Data.events.Contains("N5.PREMIO"));
            yield break;
        }
        yield return EnterFromMap(5); if (SceneId != "N05S01") yield break;
        yield return Converse();
        yield return Capture("01_S00_Estacion");
        // Minero de la estación sin la vagoneta en el botón: «hace falta un carro».
        var station = Npc("Minero de la estación");
        yield return GoToRails();
        yield return TalkTo(station);
        Check("S00: sin la vagoneta en el botón, el minero pide el carro (N5.09)", Dialogue.IsOpen && Dialogue.CurrentId == "N5.09");
        yield return Speak(); Check("S00: sigue en la estación", SceneId == "N05S01");
        // Rocas del riel (se rompen sin misión: Q07 retirada).
        foreach (var rock in FindObjectsByType<M01BreakableRock>(FindObjectsSortMode.None).OrderBy(r => r.eventId)) yield return BreakRock(rock);
        Check("S00: las 8 rocas del riel rotas", Enumerable.Range(0, 4).All(k => Data.events.Contains($"ROCA.N05S01.{k}A") && Data.events.Contains($"ROCA.N05S01.{k}B")));
        // Q08: el minero del paquete.
        if (Player.transform.position.y < 2f) yield return GoToRails();
        yield return TalkTo(Npc("Despachador Rojas")); yield return Converse();
        Check("Q08 aceptado en la estación", Data.Quest("Q08").active);
        var cart = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).First();
        yield return PushCart(cart, "N5.CARRO_ESTACION");
        Check($"S00: vagoneta empujada por el riel en C hasta el botón (s {cart.S:F1} de {cart.Length:F1})", Data.events.Contains("N5.CARRO_ESTACION"));
        yield return Capture("02_S00_vagoneta_en_el_boton");
        // Como un jugador prudente antes del recorrido (las bolas de Lighmet quitan vida): Núcleos si le faltan 3 o más.
        for (int guard = 0; guard < 3 && Player.Health <= Player.maxHealth - 3 && Data.restorers > 0; guard++) yield return UseConsumable(true);
        // «Todavía no» y después «Subir».
        yield return TalkTo(station);
        Check("S00: con la vagoneta colocada explica el recorrido (N5.02B)", Dialogue.IsOpen && Dialogue.CurrentId == "N5.02B");
        while (Dialogue.IsOpen && Dialogue.CurrentId == "N5.02B") { yield return WaitTyped(); yield return Tap(Key.E); }
        yield return WaitTyped(); yield return Tap(Key.DownArrow); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(1.5f);
        Check("S00: «Todavía no» cierra el diálogo y no inicia el viaje", SceneId == "N05S01" && !M01Expedition.Transitioning && !Dialogue.IsOpen);
        for (int attempt = 0; attempt < 3 && SceneId == "N05S01" && !M01Expedition.Transitioning; attempt++)
        {
            yield return TalkTo(station); while (Dialogue && Dialogue.IsOpen && Dialogue.CurrentId == "N5.02B") { yield return WaitTyped(); yield return Tap(Key.E); }
            yield return WaitTyped(); yield return Tap(Key.E); float wait = Now + 10; while (SceneId == "N05S01" && Now < wait) yield return null;
        }
        yield return Arrival("N05S02");
        Check("«Subir» lleva a E1 con el contador del recorrido a 0", SceneId == "N05S02" && M01MineCartRide.RunMinerals == 0);
        // Repetición desde el andén: un recorrido con pocos minerales (fixture) → el minero ofrece volver a empezar desde E1.
        Time.captureFramerate = 0; M01MineCartRide.RunMinerals = 40; M01MineCartRide.LastAttemptMinerals = 40;
        M01Expedition.Travel("N05S08", M01LevelEntrances.Entries["N05S08"], fade: true);
        yield return Arrival("N05S08");
        float until = Now + 4; while (!(Dialogue.IsOpen && Dialogue.CurrentId == "N5.10") && Now < until) yield return null;
        Check($"S08: con 40 de {threshold} minerales el minero ofrece repetir (N5.10)", Dialogue.IsOpen && Dialogue.CurrentId == "N5.10");
        yield return Capture("03_S08_faltan_minerales");
        while (Dialogue.IsOpen && Dialogue.CurrentId == "N5.10") { yield return WaitTyped(); yield return Tap(Key.E); }
        Time.captureFramerate = 60;
        for (int attempt = 0; attempt < 4 && Dialogue.IsOpen && !M01Expedition.Transitioning; attempt++) { yield return WaitTyped(); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.4f); }
        Note($"Vida al empezar el recorrido: {Player.Health}");
        yield return Arrival("N05S02");
        Check("«Volver a empezar» lleva al principio de E1 con los minerales a 0 y sin premio", SceneId == "N05S02" && M01MineCartRide.RunMinerals == 0 && !Data.events.Contains("N5.PREMIO"));
        // Recorrido completo: caída a propósito en E1 y después las seis escenas con sus rutas.
        // 60 fotogramas/s exactos desde que empieza E1 hasta el andén: la x de la vagoneta recorre la rejilla del simulador.
        string[] rides = { "N05S02", "N05S03", "N05S04", "N05S05", "N05S06", "N05S07" };
        for (int k = 0; k < rides.Length; k++) { yield return RideScene(rides[k], k == 0); if (SceneId != rides[k] && !M01Expedition.Transitioning && SceneId != (k + 1 < rides.Length ? rides[k + 1] : "N05S08")) break; }
        yield return Arrival("N05S08"); Time.captureFramerate = 0; if (SceneId != "N05S08") yield break;
        Check("El paquete de Q08 (E6) quedó en el inventario", Data.questItems.Contains("Q08.PAQUETE"));
        until = Now + 5; while (!Dialogue.IsOpen && Now < until) yield return null;
        yield return Capture("04_S08_recuento");
        yield return Speak();
        Check($"S08: {M01MineCartRide.RunMinerals} minerales ≥ {threshold}: el minero entrega las ofrendas una sola vez (N5.04)", Data.events.Contains("N5.PREMIO"));
        // Q08 y reja.
        yield return TalkTo(Npc("Dueña del paquete")); yield return Converse();
        Check("Q08 entregado en el andén", Data.Quest("Q08").paid);
        var cart8 = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).First();
        yield return PushCart(cart8, "N5.REJA_ANDEN");
        Check("S08: la vagoneta en el botón abre la reja", Data.events.Contains("N5.REJA_ANDEN"));
        yield return new WaitForSecondsRealtime(3.5f); // presentación de la reja
        yield return Capture("07_S08_reja_abierta");
        var gate = FindAnyObjectByType<M01Gate>(); var g = gate.transform.position;
        yield return Walk(g.x, g.z + 1.2f); yield return Walk(g.x, g.z - 2.5f);
        Check($"S08: se pasa la reja hacia la sala de abajo {Pos}", Player.transform.position.z < g.z - 1.5f);
        // Piedra elevada (+1,2) y sala del bloqueo (+2,4): saltos.
        var block = Npc("Minero del bloqueo"); var s08 = Room("N05S08");
        var blue = s08["slabs"].First(s => ((string)s[0]).Contains("azul")); var orange = s08["slabs"].First(s => ((string)s[0]).Contains("naranja"));
        yield return Walk((float)blue[1] - (float)blue[3] / 2 - .8f, (float)blue[2]);
        yield return Walk((float)blue[1], (float)blue[2], true);
        Check($"S08: subida a la piedra elevada {Pos}", Player.transform.position.y > 1.0f);
        yield return Walk((float)orange[1] - (float)orange[3] / 2 + 1.2f, (float)blue[2], true);
        Check($"S08: subida a la sala del bloqueo {Pos}", Player.transform.position.y > 2.2f);
        yield return TalkTo(block); yield return Converse();
        Check("Investigación de N5 registrada tras el éxito", Data.investigated[4]);
        yield return Capture("08_S08_bloqueo");
        Note($"\nRuta N5 v3 automatizada hasta investigar: {Now - started:F1} s.");
        yield return PayAndOpen(4, M01Progress.Quotas[4]);
    }
}
