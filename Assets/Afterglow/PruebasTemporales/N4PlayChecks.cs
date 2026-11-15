using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 14 nov (N4 v3): pruebas de N4 en Play Mode sobre las 7 cámaras construidas desde N4_v3_Datos.json.
/// Coordenadas en metros del diseño (como en las láminas); <see cref="C"/> las pasa a la sala centrada.
/// Mezcla recorridos a pie con teclado simulado y pruebas de mecanismo con colocación directa (se indica en cada caso).
/// </summary>
public sealed class N4PlayChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N4_Evidencias";
    protected override string Title => "N4 v3 en Play Mode";
    public static string Main() { var g = new GameObject("N4 route checks"); DontDestroyOnLoad(g); g.AddComponent<N4PlayChecks>(); return "Recorrido N4 iniciado"; }

    static readonly Dictionary<string, Vector2> C = new Dictionary<string, Vector2> {
        { "N04S01", new Vector2(31, 11.5f) }, { "N04S02", new Vector2(39, 23) }, { "N04S03", new Vector2(36.5f, 27) }, { "N04S04", new Vector2(34, 23.5f) },
        { "N04S05", new Vector2(35, 46) }, { "N04S06", new Vector2(32, 18) }, { "N04S07", new Vector2(16, 10.5f) } };
    Vector3 P(float x, float y, float z) { var c = C[SceneId]; return new Vector3(x - c.x, y, z - c.y); }
    Vector2 D(Vector3 w) { var c = C[SceneId]; return new Vector2(w.x + c.x, w.z + c.y); }
    IEnumerator Go(float x, float z, bool jump = false, float timeout = 12) { var c = C[SceneId]; yield return Walk(x - c.x, z - c.y, jump, timeout); }
    IEnumerator Place(float x, float y, float z)
    {
        var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = P(x, y + .05f, z); cc.enabled = true;
        yield return new WaitForSecondsRealtime(.35f);
    }
    IEnumerator Travel(string room) { var e = M01LevelEntrances.Entries[room]; M01Expedition.Travel(room, e, fade: true); yield return Arrival(room); }
    IEnumerator Settle(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }
    float Y => Player.transform.position.y;
    string Pos => $"({D(Player.transform.position).x:F1}, {Y:F2}, {D(Player.transform.position).y:F1})";

    IEnumerator Talk(float x, float z) { yield return Go(x, z); yield return WaitNpcSettled(); yield return Tap(Key.E); yield return Converse(); }

    protected override IEnumerator Route()
    {
        CompleteBefore(4);
        yield return EnterFromMap(4); if (SceneId != "N04S01") yield break;
        // ---------------- S01
        var dark = FindAnyObjectByType<M01DarkRoom>();
        Check("S01 oscura: ambiente 55 % y casco 5,3 m", dark && Mathf.Abs(dark.helmetRange - 5.3f) < .05f && Player.GetComponentsInChildren<Light>().Any(l => l.name == "Lámpara del casco"));
        Check($"S01 entrada en la meseta (10 m): {Pos}", Y > 9.8f);
        yield return Capture("01_S01_meseta");
        yield return Speak();
        yield return Go(14, 15.8f); yield return Go(21.6f, 15.8f); yield return Go(24.5f, 15.8f);
        Check($"S01 baja al bloque «×4» (8,6): {Pos}", Mathf.Abs(Y - 8.6f) < .2f);
        yield return Go(28.9f, 15.8f); Check($"S01 baja al «×1,5» (7,3): {Pos}", Mathf.Abs(Y - 7.3f) < .2f);
        yield return Go(31.4f, 15.8f); Check($"S01 baja a la intermedia (6,0): {Pos}", Mathf.Abs(Y - 6f) < .2f);
        // Regreso por los mismos bloques (subidas de 1,3–1,4 m).
        yield return Go(30.6f, 15.8f); yield return Go(29.0f, 15.8f, true); Check($"S01 regreso: sube al «×1,5»: {Pos}", Mathf.Abs(Y - 7.3f) < .2f);
        yield return Go(27.9f, 15.8f); yield return Go(25.5f, 15.8f, true); Check($"S01 regreso: sube al «×4»: {Pos}", Mathf.Abs(Y - 8.6f) < .2f);
        yield return Go(22.2f, 15.8f); yield return Go(19.5f, 15.8f, true); Check($"S01 regreso: sube a la meseta: {Pos}", Y > 9.8f);
        yield return Capture("02_S01_regreso");
        yield return Go(24.5f, 15.8f); yield return Go(28.9f, 15.8f); yield return Go(31.4f, 15.8f); yield return Go(40, 11, false, 25); yield return Go(45, 11); yield return Go(57.5f, 11, false, 15);
        Check($"S01 escalera hasta el suelo: {Pos}", Y < .3f);
        yield return Go(58, 22.2f); yield return Go(46.4f, 22.4f, false, 15);
        Check("S01 curativo al fondo, detrás de la escalera", Data.collectedStaticIds.Any(s => s.Contains("N04S01.HEALING")) || !FindObjectsByType<M01Treasure>(FindObjectsSortMode.None).Any(t => t.sourceId.Contains("N04S01.HEALING")));
        yield return Go(56, 11); yield return Go(60.6f, 11); yield return Door("N04S02"); if (!Check("Puerta S01 → S02", SceneId == "N04S02")) yield break;
        // ---------------- S02
        yield return Capture("03_S02_entrada");
        yield return Talk(5, 37.2f); Check("Q09 aceptado al inicio de S02", Data.Quest("Q09").active || Data.Quest("Q09").paid);
        yield return Go(14.6f, 38.5f); yield return Go(22.9f, 38.5f); yield return Go(27, 38.5f, true);
        Check($"S02 salto de 1,8 m del puente a la isla central: {Pos}", D(Player.transform.position).x > 25 && Y > -.3f);
        yield return Go(33, 31.5f); yield return Go(33, 23);
        var tt = FindAnyObjectByType<M01Turntable>(); tt.SetClock(.05f);
        yield return Go(33, 20.4f); var before = D(Player.transform.position);
        yield return Settle(3.2f);
        var after = D(Player.transform.position);
        Check($"S02 el giro transporta: brazo norte → este ({before.x:F1}, {before.y:F1}) → ({after.x:F1}, {after.y:F1})", after.x > 37 && Mathf.Abs(after.y - 15) < 2.5f && Y > -.3f);
        yield return Go(42, 15); Check($"S02 bajada del brazo a la isla de salida: {Pos}", D(Player.transform.position).x > 40.4f && Y > -.3f);
        yield return Capture("04_S02_giro");
        // Q09: vagoneta con luz al refugio (colocación directa en el ramal).
        yield return Place(21.2f, 0, 9);
        var cart = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).First(c => c.cartId == "CARRO_LUZ");
        float end = Now + 14; while (!Data.events.Contains("Q09.CARRO_LUZ") && Now < end) { Keys(Key.LeftArrow); yield return null; }
        Keys(); Check("Q09: la vagoneta llega al refugio", Data.events.Contains("Q09.CARRO_LUZ"));
        yield return Go(D(cart.transform.position).x + 1.2f, 9); yield return Go(D(cart.transform.position).x - .2f, 9, true); yield return Go(3, 9, true);
        Check($"S02 refugio (2,4 m) alcanzado desde el techo de la vagoneta: {Pos}", Y > 2.2f);
        yield return Place(6, 0, 37.6f); yield return Tap(Key.E); yield return Converse();
        Check("Q09 entregado", Data.Quest("Q09").paid);
        // ---------------- S03
        yield return Travel("N04S03"); if (SceneId != "N04S03") yield break;
        yield return Talk(3.2f, 13.6f); Check("Q10 aceptado al inicio de S03", Data.Quest("Q10").active || Data.Quest("Q10").paid);
        yield return Go(12.3f, 20.4f); float pulled = Now; yield return Tap(Key.E);
        Check("S03 palanca 1 enciende C1", M01CrystalGroup.All["N04S03.C1"].Solid);
        yield return Go(11, 23); yield return Go(11, 28.4f); yield return Go(11, 32.2f, true); yield return Go(11, 37.6f);
        Check($"S03 cruza C1 (con su salto) antes de 5 s: {Now - pulled:F1} s, {Pos}", D(Player.transform.position).y > 36.9f && Y > -.3f);
        yield return Capture("05_S03_C1");
        M01CrystalGroup.All["N04S03.C1"].Extinguish(); int hp = Player.Health;
        yield return Place(11, 0, 33.5f); yield return Settle(2.5f);
        Check($"S03 cristal apagado no sostiene: caída −2 ({hp} → {Player.Health})", Player.Health == hp - 2);
        // Cruce de Q10 (colocación directa) y bajada por C4 con 10 s.
        yield return Place(42, 0, 10);
        foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => e.name.StartsWith("N04.S03.RESISWORM.") && D(e.transform.position).y < 15.5f && D(e.transform.position).x > 36).ToArray()) yield return Fight(e, 25);
        Check($"Q10: cuatro bajas en el cruce ({Data.Quest("Q10").count})", Data.Quest("Q10").count >= 4);
        foreach (var rk in FindObjectsByType<M01BreakableRock>(FindObjectsSortMode.None)) rk.Break();
        yield return Place(38.6f, 0, 22.2f); pulled = Now; yield return Tap(Key.E);
        Check("S03 palanca 3 enciende C3 (5 s) y C4 (10 s)", M01CrystalGroup.All["N04S03.C3"].Solid && M01CrystalGroup.All["N04S03.C4"].Solid && Mathf.Abs(M01CrystalGroup.All["N04S03.C4"].Remaining - 10) < .6f);
        yield return Go(41.5f, 21); yield return Go(41.5f, 15.6f); yield return Go(42, 10); yield return Go(47.2f, 4.2f); yield return Go(53.2f, 4.2f); yield return Go(57, 4.2f, true);
        Check($"S03 cruce → salida por C4 antes de 10 s: {Now - pulled:F1} s, {Pos}", D(Player.transform.position).x > 55 && Y > -.3f);
        yield return Talk(58.6f, 5.4f); Check("Q10 entregado en la isla de salida", Data.Quest("Q10").paid);
        yield return Capture("06_S03_salida");
        // ---------------- S04
        yield return Travel("N04S04"); if (SceneId != "N04S04") yield break;
        Check($"S04 entrada en la naranja (2,4): {Pos}", Y > 2.2f);
        yield return Place(4.6f, 2.4f, 2.4f); yield return Tap(Key.E);
        var pres = FindAnyObjectByType<M01EventPresentation>(); yield return null; yield return null;
        var rules = Player.GetComponent<M01PlayerRules>(); hp = Player.Health;
        bool hurt = Player.TakeDamage(1);
        Check("S04 presentación de la reja: sin control y sin daño", pres && pres.Running && rules.BlocksControl && !hurt && Player.Health == hp);
        yield return Capture("07_S04_reja");
        end = Now + 6; while (pres.Running && Now < end) yield return null;
        var gate = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).First(g => g.eventId == "N4.S04.REJA");
        Check("S04 la reja queda abierta y vuelve el control", Data.events.Contains("N4.S04.REJA") && !gate.blocker.enabled && !rules.BlocksControl);
        yield return Place(15.0f, 0, 8.2f); pulled = Now; yield return Tap(Key.E);
        Check("S04 palanca 1 enciende el campo (8 s)", M01CrystalGroup.All["N04S04.C1"].Solid);
        yield return Go(15.8f, 6.5f); yield return Go(19.6f, 6.5f, true); yield return Go(21.2f, 5); yield return Go(25.5f, 5, true); yield return Go(28, 5);
        yield return Go(31.5f, 6.5f, true); yield return Go(33.4f, 7.5f); yield return Go(37, 8.5f, true); yield return Go(39.4f, 8); yield return Go(43, 6, true);
        yield return Go(45, 6); yield return Go(48.6f, 6, true);
        Check($"S04 campo de cristal entero en 8 s: {Now - pulled:F1} s, {Pos}", D(Player.transform.position).x > 47 && Y > -.3f);
        yield return Capture("08_S04_campo");
        // ---------------- S05 (mecanismos con colocación directa)
        yield return Travel("N04S05"); if (SceneId != "N04S05") yield break;
        var carts = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).ToDictionary(c => c.cartId);
        var setS = typeof(M01RailCart).GetMethod("SetS", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var crystals = FindObjectsByType<M01CartCrystal>(FindObjectsSortMode.None);
        var rE = crystals.First(c => c.name.Contains("rE"));
        setS.Invoke(carts["A"], new object[] { 12f }); yield return Settle(.3f);
        var under = rE.colliders.OrderBy(c => Vector3.Distance(c.bounds.center, carts["A"].transform.position)).First();
        var far = rE.colliders.OrderBy(c => -Vector3.Distance(c.bounds.center, carts["A"].transform.position)).First();
        Check("S05 la luz del carro A sostiene el riel cercano y no el lejano", under.enabled && !far.enabled);
        var tile = D(under.bounds.center); yield return Place(tile.x, 0, tile.y); yield return Settle(1);
        Check($"S05 se puede estar sobre el riel iluminado: {Pos}", Y > -.3f);
        setS.Invoke(carts["A"], new object[] { 1f }); hp = Player.Health; yield return Settle(2.5f);
        Check($"S05 al alejarse el carro el cristal deja de sostener (vida {hp} → {Player.Health})", Player.Health == hp - 2);
        var sw = FindAnyObjectByType<M01RailSwitch>(); setS.Invoke(carts["A"], new object[] { 25f });
        yield return Place(59.8f, 3.6f, 79.6f); yield return Tap(Key.E);
        Check("S05 la aguja remota cambia con A fuera del tronco", sw.branchB);
        Data.events.Add("N4.S05.PLACA"); var p5 = FindObjectsByType<M01EventPresentation>(FindObjectsSortMode.None).First(); yield return null; yield return null;
        Check("S05 placa (evento forzado): presentación de la reja del carro B", p5.Running);
        end = Now + 6; while (p5.Running && Now < end) yield return null;
        var cage = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).First(g => g.eventId == "N4.S05.PLACA");
        Check("S05 la reja del carro B queda abierta", !cage.blocker.enabled);
        yield return Capture("09_S05_vagonetas");
        // ---------------- S06
        yield return Travel("N04S06"); if (SceneId != "N04S06") yield break;
        var rh = FindAnyObjectByType<M01RhythmCrystals>();
        yield return Place(46.0f, 0, 32); rh.SetClock(2.25f); yield return null;
        var c = C[SceneId]; float t0 = rh.Clock;
        yield return Walk(41 - c.x, 32 - c.y, true, 3);
        yield return Settle(Mathf.Max(0, 3.5f - rh.Clock));
        Check($"S06 salto Sol → Luna en el compás (despega {t0:F2} s, a los {rh.Clock:F2} s está en {Pos})", D(Player.transform.position).x < 44 && Y > -.3f && !rh.SunActive);
        hp = Player.Health; yield return Settle(Mathf.Max(0, 6.6f - rh.Clock) + 1.5f);
        Check($"S06 quedarse en Luna al cambiar el grupo: caída ({hp} → {Player.Health}; −2 de la caída y, si alcanza, −1 de un Lighmet)", Player.Health <= hp - 2 && !Player.Dead);
        yield return Capture("10_S06_ritmo");
        // ---------------- S07
        yield return Travel("N04S07"); if (SceneId != "N04S07") yield break;
        Check($"S07 entrada a nivel del suelo: {Pos}", Y < .3f);
        yield return Place(24.2f, 2.4f, 16.0f); yield return Tap(Key.E); yield return Converse();
        Check("S07 investigación de N4 registrada (N4D.01)", Data.investigated[3]);
        yield return Go(27, 18.2f); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(1.2f);
        Check("S07 la puerta final sigue cerrada sin el aporte", SceneId == "N04S07");
        yield return Capture("11_S07_puerta");
        yield return Speak(); // cierra el aviso de la puerta cerrada antes de llamar por teléfono
        Note($"\nPruebas N4 v3: {Now - started:F1} s.");
        // Fixture: esta prueba coloca a la protagonista y no recoge todas las ofrendas; se añaden las que falten para la cuota 14.
        for (int k = Data.offerings.Count(o => !o.stolen); k < 14; k++) Data.CollectOffering("FIX.N4.CUOTA." + k, M01Offerings.RandomKind(), false);
        Note("Fixture: ofrendas completadas hasta 14 para probar la entrega y la apertura de N5.");
        yield return PayAndOpen(3, 14);
    }
}
