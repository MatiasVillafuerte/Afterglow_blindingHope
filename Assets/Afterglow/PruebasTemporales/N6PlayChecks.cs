using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Recorrido de N6 v2 (16 nov 2026): corredor narrativo con Platicio que sigue, rescate con mineros que huyen y punta del
/// taladro, batalla contra PerforAudora × 12 (punta que gira, grupos 5/7/10, arena r 25), cierre con el capitán a tu lado,
/// el minero de la vagoneta, «¡Mundo completado!», el pasillo que se abre y «Continuará».
/// </summary>
public sealed class N6PlayChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N6_Evidencias";
    protected override string Title => ArenaMode ? "Altar de la arena (C44) en Play Mode" : "Recorrido N6 en Play Mode";
    protected override string ReportFile => ArenaMode ? "Pruebas_Altar_Arena.md" : "Pruebas_N6_v2.md";
    public static string Main() { ArenaMode = false; var g = new GameObject("N6 route checks"); DontDestroyOnLoad(g); g.AddComponent<N6PlayChecks>(); return "Recorrido N6 iniciado"; }
    /// <summary>C44: contador de arena, entrega de exactamente 5, rechazo con mejora activa, lanzamientos detenidos y perjuicio.</summary>
    public static string MainArena() { ArenaMode = true; var g = new GameObject("N6 arena altar checks"); DontDestroyOnLoad(g); g.AddComponent<N6PlayChecks>(); return "Prueba del altar de la arena iniciada"; }
    static bool ArenaMode;
    bool holdForDebuff, debuffDelivery, shotTip;

    IEnumerator CollectArenaOfferings(M01BossArena arena, int goal, float seconds)
    {
        float end = Now + seconds;
        while (arena.ArenaOfferings < goal && Now < end && !Player.Dead)
        {
            if (Dialogue.IsOpen) { Keys(); yield return Speak(); continue; }
            if (Player.Health <= 4) { Keys(); yield return HealIfLow(); }
            var p = Player.transform.position;
            var o = FindObjectsByType<M01ArenaOffering>(FindObjectsSortMode.None).OrderBy(x => Vector3.Distance(x.to, p)).FirstOrDefault();
            if (o) MoveTowards(o.to); else MoveTowards(arena.center);
            yield return null;
        }
        Keys();
    }

    IEnumerator GoToAltar(M01BossArena arena)
    {
        var a = arena.altar.position + new Vector3(1.4f, 0, 0);
        for (float end = Now + 8; Now < end;)
        {
            var p = Player.transform.position;
            if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(a.x, 0, a.z)) <= .4f) break;
            MoveTowards(a); yield return null;
        }
        Keys(); yield return new WaitForSecondsRealtime(.2f);
    }

    HashSet<M01ArenaOffering> OfferingIds() => new HashSet<M01ArenaOffering>(FindObjectsByType<M01ArenaOffering>(FindObjectsSortMode.None));

    IEnumerator AltarChecks()
    {
        var arena = FindAnyObjectByType<M01BossArena>(); var drill = arena.drill;
        if (!Chained && Data.offerings.Count == 0)
        {
            for (int i = 0; i < 3; i++) Data.CollectOffering("PRUEBA.C44." + i, "Coca", false);
            Note("Fixture de prueba: 3 ofrendas de exploración (Coca) en el inventario para comprobar que el altar de la arena no las consume.");
        }
        int explore = Data.offerings.Count;
        Check("Altar de la arena independiente del altar de exploración (sin M01Altar en N06S02)", arena.altar && !FindAnyObjectByType<M01Altar>());
        drill.Halt();
        Note("Ayuda de prueba: taladro detenido con `Halt()` en la fase 1 mientras se ejercita el altar; piedras y lanzamientos de Platicio siguen activos. Después se reanuda con `Begin(1)` y la pelea sigue sin ayudas.");
        // Menos de 5: no consume.
        yield return GoToAltar(arena);
        yield return Capture("C44_01_Altar_arena");
        int before = arena.ArenaOfferings; yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
        Check($"Con {before} ofrendas de arena el altar no entrega ni consume", arena.ArenaOfferings == before && arena.Effect == "Neutral");
        yield return CollectArenaOfferings(arena, 10, 150);
        Check($"Contador de arena independiente: {arena.ArenaOfferings} de arena; ofrendas de exploración {explore} → {Data.offerings.Count}", arena.ArenaOfferings >= 10 && Data.offerings.Count == explore);
        yield return GoToAltar(arena);
        before = arena.ArenaOfferings; yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
        int after = arena.ArenaOfferings;
        Check($"Entrega exactamente 5 y conserva sobrantes: {before} → {after} · efecto {arena.Effect} · exploración {Data.offerings.Count}", after == before - 5 && arena.Effect == "Mejora" && Data.offerings.Count == explore);
        float buffStart = Now;
        yield return Capture("C44_02_Mejora_del_Tio");
        yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f);
        Check($"Con mejora activa el altar rechaza sin consumir: {after} → {arena.ArenaOfferings}", arena.ArenaOfferings == after && arena.Effect == "Mejora");
        var ids = OfferingIds(); float watch = Now + 6; bool newThrow = false;
        while (Now < watch) { newThrow |= OfferingIds().Except(ids).Any(); yield return null; }
        Check("Con mejora activa Platicio no lanza ofrendas (6 s observados)", !newThrow && arena.Effect == "Mejora");
        while (arena.Effect == "Mejora" && Now < buffStart + 20) yield return null;
        float lasted = Now - buffStart;
        Check($"La mejora termina sola: {lasted:F1} s", arena.Effect == "Neutral" && lasted > 13.5f && lasted < 17f);
        ids = OfferingIds(); watch = Now + 7; newThrow = false;
        while (Now < watch && !newThrow) { newThrow |= OfferingIds().Except(ids).Any(); yield return null; }
        Check("Los lanzamientos se reanudan tras la mejora", newThrow);
        if (arena.ArenaOfferings < 5) yield return CollectArenaOfferings(arena, 5, 60);
        Note($"Ofrendas de arena guardadas para la prueba del perjuicio: {arena.ArenaOfferings}");
        holdForDebuff = true;
        drill.Begin(1);
    }

    // Orientación y giro de la punta durante la pelea: el modelo debe mirar hacia la marcha y la punta girar al embestir.
    float maxTipSpeed, worstFacing = 1; int facingSamples, maxDrillysSeen, returnsSeen, resistInAltar;
    string prevDrillState = "";
    IEnumerator WatchDrill(M01BossDrill dr)
    {
        Vector3 last = dr.transform.position;
        while (dr && dr.gameObject.activeInHierarchy)
        {
            if (dr.State == "Embistiendo") maxTipSpeed = Mathf.Max(maxTipSpeed, dr.TipSpeed);
            var ar = FindAnyObjectByType<M01BossArena>(); if (ar) maxDrillysSeen = Mathf.Max(maxDrillysSeen, ar.DrillysAlive);
            if (ar && ar.altar) foreach (var e in FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None))
                if (e && !e.Defeated && e.name.StartsWith("N6.RESISTENCIA") && e.transform.parent == null && Vector3.Distance(Flat(e.transform.position), Flat(ar.altar.position)) < 2.4f) resistInAltar++;
            if (dr.State == "Volviendo" && prevDrillState != "Volviendo") returnsSeen++; prevDrillState = dr.State;
            var move = dr.transform.position - last; move.y = 0; last = dr.transform.position;
            if (dr.State == "Embistiendo" && move.magnitude > .02f && dr.tip)
            {
                // Dirección real de la punta (eje largo del modelo, desde el pivote hacia la punta) frente al movimiento.
                var tipDir = dr.tip.position - dr.transform.position; tipDir.y = 0;
                worstFacing = Mathf.Min(worstFacing, Vector3.Dot(tipDir.normalized, move.normalized)); facingSamples++;
            }
            yield return null;
        }
    }

    IEnumerator Battle(float seconds)
    {
        var arena = FindAnyObjectByType<M01BossArena>(); var drill = arena.drill; float end = Now + seconds;
        bool sawStuck = false, sawDelivery = false; float phaseTwoAt = -1; int startPhase = arena.Phase; string prevState = ""; int prevHp = Player.Health; int logged = 0; Vector3 dodge = Vector3.zero;
        while (!arena.Won && !Player.Dead && Now < end && SceneId == "N06S02")
        {
            if ((drill.State != prevState || Player.Health != prevHp) && logged++ < 400)
            {
                var rel = Player.transform.position - drill.transform.position; rel.y = 0;
                Note($"  · {Now:F1} s {drill.State} vida {Player.Health} · jugador {Player.transform.position:F1} · taladro {drill.transform.position:F1} · delante {Vector3.Dot(rel, drill.transform.forward):F1} · lateral {Vector3.Dot(rel, drill.transform.right):F1} · bloqueo {Player.GetComponent<M01PlayerRules>().BlocksControl}");
                prevState = drill.State; prevHp = Player.Health;
            }
            if (Dialogue.IsOpen) { Keys(); yield return Speak(); continue; }
            var p = Player.transform.position;
            if (holdForDebuff && arena.Phase >= 2 && phaseTwoAt < 0) { phaseTwoAt = Now; Note($"  · {Now:F1} s fase 2: se retienen la entrega y el ataque a las resistencias hasta el perjuicio"); }
            if (holdForDebuff && arena.Effect == "Perjuicio")
            {
                holdForDebuff = false; float waited = Now - phaseTwoAt;
                Check($"Sin entrega válida en 40 s llega el perjuicio del Tío ({waited:F1} s desde la fase 2)", waited > 38f && waited < 44f);
                debuffDelivery = true;
            }
            bool holding = holdForDebuff && arena.Phase >= 2;
            // 16 nov: con más piedras en las fases 2 y 3, salir de los círculos rojos (salvo durante la embestida).
            if (drill.State != "Embistiendo" && drill.State != "Aviso")
            {
                var rock = FindObjectsByType<M01FallingRock>(FindObjectsSortMode.None).Where(k => k && k.transform.Find("Aviso") && Vector3.Distance(Flat(k.transform.position), Flat(p)) < k.radius + .8f)
                    .OrderBy(k => Vector3.Distance(Flat(k.transform.position), Flat(p))).FirstOrDefault();
                if (rock)
                {
                    var away = Flat(p) - Flat(rock.transform.position); if (away.sqrMagnitude < .01f) away = Flat(arena.center) - Flat(p);
                    MoveTowards(p + away.normalized * 2.5f); yield return null; continue;
                }
            }
            if (drill.State == "Atascado" && !holding)
            {
                sawStuck = true;
                var target = FindObjectsByType<AfterglowEnemy>(FindObjectsSortMode.None).Where(e => !e.Defeated && e.name.StartsWith("N6.RESISTENCIA")).OrderBy(e => Vector3.Distance(e.transform.position, p)).FirstOrDefault();
                if (target)
                {
                    // 16 nov: si la resistencia está al otro lado del cuerpo del taladro, rodearlo por detrás (antes el bot
                    // empujaba contra el cuerpo todo el atasco). Primero a la cola, después al lado de la resistencia.
                    var f = drill.transform.forward; f.y = 0; f.Normalize(); var r = drill.transform.right; r.y = 0; r.Normalize();
                    var dp = Flat(p) - Flat(drill.transform.position); var dt = Flat(target.transform.position) - Flat(drill.transform.position);
                    float lp = Vector3.Dot(dp, r), lt = Vector3.Dot(dt, r), ap = Vector3.Dot(dp, f);
                    if (Mathf.Sign(lp) != Mathf.Sign(lt) && Mathf.Abs(lt) > drill.SideWidth)
                    {
                        var tail = drill.transform.position - f * (drill.backReach + 1.4f) + r * Mathf.Sign(lp) * (drill.SideWidth + 1f);
                        var tailOther = drill.transform.position - f * (drill.backReach + 1.4f) + r * Mathf.Sign(lt) * (drill.SideWidth + 1f);
                        var go = ap > -drill.backReach - .6f ? tail : tailOther;
                        MoveTowards(go); yield return null; continue;
                    }
                    yield return Fight(target, 1.3f, false); yield return null; continue;
                }
            }
            // Entregar 5 ofrendas de arena en el altar cuando no hay mejora activa.
            if (!holdForDebuff && arena.ArenaOfferings >= 5 && arena.Effect != "Mejora" && drill.State != "Embistiendo" && drill.State != "Aviso")
            {
                var a = arena.altar.position + new Vector3(1.4f, 0, 0);
                if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(a.x, 0, a.z)) > .4f) { MoveTowards(a); yield return null; continue; }
                int had = arena.ArenaOfferings; string effect = arena.Effect;
                Keys(); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.2f);
                sawDelivery |= arena.ArenaOfferings < had;
                if (debuffDelivery && effect == "Perjuicio" && arena.ArenaOfferings < had)
                {
                    debuffDelivery = false;
                    Check($"Entregar 5 con perjuicio lo elimina: {had} → {arena.ArenaOfferings} · efecto {arena.Effect}", arena.ArenaOfferings == had - 5 && arena.Effect == "Neutral" && M01PlayerRules.SpeedMultiplier == 1 && M01PlayerRules.IntervalMultiplier == 1);
                    yield return Capture("C44_03_Perjuicio_eliminado");
                }
                continue;
            }
            // Esquivar la embestida: salir lateralmente de la trayectoria del taladro, hacia el centro.
            var toPlayer = p - drill.transform.position; toPlayer.y = 0; var fwd = drill.transform.forward;
            float along = Vector3.Dot(toPlayer, fwd); float lateral = Vector3.Dot(toPlayer, drill.transform.right);
            // Desde la fase 2 el taladro sigue al jugador durante el aviso: moverse de lado entonces no sirve. Mientras
            // apunta o avisa, el jugador se aleja hacia el lado opuesto de la arena para que la embestida empiece lejos.
            if (Player.Health <= 4 && drill.State != "Embistiendo" && drill.State != "Aviso") { Keys(); yield return HealIfLow(); }
            // 16 nov: Drillys de las fases 2 y 3. Si uno avisa bajo el jugador, apartarse; si está fuera cerca, golpearlo.
            if (drill.State != "Embistiendo" && drill.State != "Aviso")
            {
                var drs = FindObjectsByType<M01Drilly>(FindObjectsSortMode.None).Where(x => x && !x.GetComponent<AfterglowEnemy>().Defeated).ToList();
                var warnD = drs.FirstOrDefault(x => x.State == "Aviso" && Vector3.Distance(Flat(x.transform.position), Flat(p)) < 2.2f);
                if (warnD) { var away = Flat(p) - Flat(warnD.transform.position); if (away.sqrMagnitude < .01f) away = Vector3.right; MoveTowards(p + away.normalized * 3f); yield return null; continue; }
                var outD = drs.Where(x => x.State == "Fuera" && Vector3.Distance(Flat(x.transform.position), Flat(p)) < 4f).OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault();
                if (outD) { yield return Fight(outD.GetComponent<AfterglowEnemy>(), 1.6f, false); yield return null; continue; }
            }
            // N6 v2: durante el aviso la dirección queda fija (franja roja): basta con salir de lado de la franja.
            if (drill.State == "Aviso")
            {
                if (along > -drill.backReach && Mathf.Abs(lateral) < drill.SideWidth + Margin(arena))
                {
                    var perp = drill.transform.right; var toCenter = arena.center - p; toCenter.y = 0;
                    var side = Mathf.Abs(lateral) > .5f ? perp * Mathf.Sign(lateral) : (Vector3.Dot(perp, toCenter) >= 0 ? perp : -perp);
                    side = AwayFromAltar(arena, p, side, lateral, drill.SideWidth);
                    MoveTowards(p + side * 3f); yield return null; continue;
                }
                Keys(); yield return null; continue;
            }
            if (drill.State == "Apuntando" || drill.State == "Retrocediendo")
            {
                dodge = Vector3.zero;
                var away = toPlayer.sqrMagnitude > .01f ? toPlayer.normalized : (p - arena.center).normalized;
                var spot = drill.transform.position + away * 60; var fromCenter = spot - arena.center; fromCenter.y = 0;
                spot = arena.center + Vector3.ClampMagnitude(fromCenter, arena.radius - 2.2f);
                // El altar de la arena es un obstáculo: no elegir como refugio un punto pegado a él.
                var altarFlat = new Vector3(arena.altar.position.x, spot.y, arena.altar.position.z);
                if (Vector3.Distance(spot, altarFlat) < 3.4f) spot = arena.center + Quaternion.Euler(0, 80, 0) * (spot - arena.center);
                // 16 nov: con la arena de radio 22 el refugio quedaba detrás del altar y el bot se trababa contra él: si el
                // altar está en el camino, girar el refugio hacia el lado del que queda más lejos.
                {
                    var pf = Flat(p); var seg = Flat(spot) - pf; float len = seg.magnitude; var cf = Flat(arena.altar.position);
                    float k = len > .01f ? Mathf.Clamp01(Vector3.Dot(cf - pf, seg) / (len * len)) : 0;
                    if (k > 0 && k < 1 && Vector3.Distance(pf + seg * k, cf) < 3.2f)
                    {
                        var a1 = arena.center + Quaternion.Euler(0, 55, 0) * (spot - arena.center); var a2 = arena.center + Quaternion.Euler(0, -55, 0) * (spot - arena.center);
                        spot = Vector3.Distance(Flat(a1), cf) > Vector3.Distance(Flat(a2), cf) ? a1 : a2;
                    }
                }
                if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(spot.x, 0, spot.z)) > .5f) { MoveTowards(spot); yield return null; continue; }
                Keys(); yield return null; continue;
            }
            bool threat = drill.State == "Embistiendo";
            if (!threat) dodge = Vector3.zero;
            if (threat && (dodge != Vector3.zero || (along > -drill.backReach && Mathf.Abs(lateral) < drill.SideWidth + Margin(arena) - .5f)))
            {
                // Una sola dirección por embestida: perpendicular al taladro y hacia el centro de la arena.
                if (dodge == Vector3.zero) { var perp = drill.transform.right; var toCenter = arena.center - p; toCenter.y = 0; dodge = Mathf.Abs(lateral) > .5f ? perp * Mathf.Sign(lateral) : (Vector3.Dot(perp, toCenter) >= 0 ? perp : -perp); dodge = AwayFromAltar(arena, p, dodge, lateral, drill.SideWidth); }
                // Seguir apartándose mientras el taladro aún puede corregir el rumbo (primeros 2 s) o esté cerca.
                if (Mathf.Abs(lateral) < drill.SideWidth + Margin(arena) || (drill.StateTime < 2.2f && along > 0)) { MoveTowards(p + dodge * 2f); yield return null; continue; }
                Keys(); yield return null; continue;
            }
            // Durante la embestida no se recoge nada: quedarse fuera de su camino.
            if (threat) { Keys(); yield return null; continue; }
            // Recoger ofrendas de arena cercanas.
            var offering = FindObjectsByType<M01ArenaOffering>(FindObjectsSortMode.None).OrderBy(o => Vector3.Distance(o.transform.position, p)).FirstOrDefault();
            if (offering && Vector3.Distance(offering.to, p) < 8) { MoveTowards(offering.to); yield return null; continue; }
            Keys(); yield return null;
        }
        Keys();
        Check("El taladro se atascó y bajaron resistencias", sawStuck);
        Note("Entrega en el altar de la arena observada: " + sawDelivery + " · fase alcanzada: " + arena.Phase + " · efecto: " + arena.Effect);
    }


    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    /// <summary>Distancia lateral de seguridad al esquivar: 5 m en la arena grande, menos en la de radio 11.</summary>
    static float Margin(M01BossArena arena) => Mathf.Min(5f, arena.radius * .28f);

    /// <summary>16 nov: si el altar está a menos de 4,5 m y el lado elegido va hacia él, esquivar por el otro lado
    /// (salvo que ya esté casi fuera de la franja por ese lado). Antes el bot quedaba atrapado entre el altar y la franja.</summary>
    static Vector3 AwayFromAltar(M01BossArena arena, Vector3 p, Vector3 side, float lateral, float halfWidth)
    {
        if (!arena.altar) return side;
        var toAltar = Flat(arena.altar.position) - Flat(p);
        if (toAltar.magnitude > 4.5f || Vector3.Dot(side, toAltar) <= 0) return side;
        if (Mathf.Abs(lateral) > halfWidth + 1f) return side;
        return -side;
    }

    void MoveTowards(Vector3 target)
    {
        // 11 nov: el altar de la arena es grande (2,25 m); si el jugador está pegado a él, primero se aparta.
        var arena = FindAnyObjectByType<M01BossArena>();
        if (arena && arena.altar)
        {
            var p = Player.transform.position; var c = arena.altar.position; p.y = c.y = 0; var t = target; t.y = 0;
            var off = p - c;
            // Solo se aparta del altar si el destino queda hacia el altar; si no, va directo (antes se quedaba trabado al lado).
            if (off.magnitude < 2.4f && Vector3.Dot(t - p, c - p) > 0)
            {
                var tan = Vector3.Cross(Vector3.up, off.normalized); if (Vector3.Dot(tan, t - p) < 0) tan = -tan;
                target = Player.transform.position + tan * 1.5f + off.normalized * .4f;
            }
            else
            {
                // Si el altar queda en medio del camino, se rodea por el lado más cercano al destino.
                var seg = t - p; float len = seg.magnitude;
                if (len > .01f)
                {
                    float k = Mathf.Clamp01(Vector3.Dot(c - p, seg) / (len * len)); var near = p + seg * k;
                    if (Vector3.Distance(near, c) < 2.7f && k > 0 && k < 1)
                    {
                        var perp = Vector3.Cross(Vector3.up, seg.normalized); if (Vector3.Dot(perp, t - c) < 0) perp = -perp;
                        target = c + perp * 3.2f + seg.normalized * .5f;
                    }
                }
            }
        }
        var d = target - Player.transform.position;
        Keys(Mathf.Abs(d.x) < .2f ? Key.None : d.x > 0 ? Key.RightArrow : Key.LeftArrow, Mathf.Abs(d.z) < .2f ? Key.None : d.z > 0 ? Key.UpArrow : Key.DownArrow);
    }

    protected override IEnumerator Route()
    {
        CompleteBefore(6);
        yield return EnterFromMap(6); if (SceneId != "N06S01") yield break;
        yield return Converse();
        var follower = FindAnyObjectByType<M01Follower>();
        Check("Platicio está en la entrada del corredor y dio su instrucción (N6A.00)", follower && Data.events.Contains("N6.INTRO"));
        yield return Capture("01_Corredor");
        yield return Walk(10.6f, -1.2f, false, 16);
        Check("Voces de los atrapados como subtítulos sin detener al jugador", !Dialogue.IsOpen);
        float gap = follower ? Vector3.Distance(follower.transform.position, Player.transform.position) : 99;
        Check($"Platicio te sigue por el corredor (a {gap:F1} m al llegar a la puerta)", gap < 3.2f);
        var door = FindAnyObjectByType<M01RescueDoor>();
        Check("Tres mineros esperan detrás de la puerta, fuera de la vista", door && door.miners.Length == 3 && door.miners.All(m => m.position.z > 1.2f));
        yield return Tap(Key.E);
        bool minersOut = false, tipSeen = false, minersGone = false; float rescueEnd = Now + 60;
        while (SceneId == "N06S01" && Now < rescueEnd)
        {
            if (door) { minersOut |= door.miners.All(m => !m || m.position.z < 0); tipSeen |= door.drillTip && door.drillTip.gameObject.activeSelf; minersGone |= door.miners.All(m => !m || !m.gameObject.activeSelf); }
            if (tipSeen && !shotTip) { shotTip = true; StartCoroutine(Capture("01b_Irrupcion")); }
            if (Dialogue && Dialogue.IsOpen) yield return Tap(Key.E); else yield return null;
        }
        Check("Rescate: los mineros salen de la puerta (E30)", minersOut);
        Check("La punta del taladro atraviesa la pared del corredor", tipSeen);
        Check("Los mineros huyen y desaparecen al salir de cuadro (E30)", minersGone);
        yield return Arrival("N06S02"); if (SceneId != "N06S02") yield break;
        // 23 nov: antes de la explicación hay una presentación de 4,8 s; se espera a que se abra el diálogo.
        int shown = M01BossArena.PresentationsPlayed;
        for (float wait = Now + 12; !Dialogue.IsOpen && FindAnyObjectByType<M01BossArena>().Phase == 0 && Now < wait;) yield return null;
        Check($"Presentación de la PerforAudora antes de la explicación (reproducciones: {M01BossArena.PresentationsPlayed})", M01BossArena.PresentationsPlayed >= 1);
        yield return Speak();
        Check("Presentación y explicaciones N6A.13–15", !Dialogue.IsOpen && FindAnyObjectByType<M01BossArena>().Phase == 1);
        Check("Guardado bloqueado durante el jefe", !M01Save.Allowed);
        yield return Capture("02_Arena_fase1");
        {
            var ar = FindAnyObjectByType<M01BossArena>(); var dr = ar.drill;
            Check($"Arena de 22 m de diámetro (radio 11) y grupos 5, 7 y 10 (radio de juego {ar.radius:F1}; grupos {string.Join(", ", ar.groupSizes)})", ar.radius > 9.8f && ar.radius <= 11 && ar.groupSizes.SequenceEqual(new[] { 5, 7, 10 }));
            Check($"PerforAudora de 7 m: {dr.frontReach + dr.backReach:F1} m de largo y {dr.halfWidth * 2:F1} m de ancho de cuerpo y {dr.SideWidth * 2:F1} m con los brazos", Mathf.Abs(dr.frontReach + dr.backReach - 7) < .3f);
            Check("La punta del taladro es una pieza propia que puede girar", dr.tip);
            Check("El pasillo de la vagoneta está cerrado durante la pelea", !FindAnyObjectByType<M01Ending>().PassageOpen && !FindAnyObjectByType<M01Ending>().cart.activeSelf);
            StartCoroutine(WatchDrill(dr));
        }
        if (ArenaMode) yield return AltarChecks();
        yield return Battle(420);
        if (ArenaMode) Check("Perjuicio observado y eliminado con una entrega", !holdForDebuff && !debuffDelivery);
        var arena = FindAnyObjectByType<M01BossArena>();
        if (Player.Dead || SceneId != "N06S02" || !arena || !arena.Won)
        {
            Check("Victoria contra PerforAudora", false);
            yield return Arrival("N06S01");
            Check("Derrota: vuelta al corredor con vida máxima y opción F", Data.events.Contains("N6.DERROTA") && Player.Health == Player.maxHealth);
            yield break;
        }
        Check("Victoria contra PerforAudora tras tres grupos", arena.Won && Data.events.Contains("N6.VICTORIA"));
        Check($"Drillys en las fases 2 y 3 al liberarse el taladro (salieron {arena.DrillysSpawned}; nunca más de {arena.maxDrillys} a la vez: máximo visto {maxDrillysSeen})", arena.DrillysSpawned >= 2 && maxDrillysSeen <= arena.maxDrillys);
        Check($"El taladro vuelve al centro tras liberarse (visto {returnsSeen} veces)", returnsSeen > 0);
        Check($"Ninguna resistencia baja dentro del altar (muestras dentro: {resistInAltar})", resistInAltar == 0);
        Check($"La punta gira al embestir (máximo {maxTipSpeed:F1} vueltas/s)", maxTipSpeed > 5f);
        Check($"El modelo mira hacia donde avanza durante toda la pelea, también tras golpes y atascos (peor coseno {worstFacing:F2} en {facingSamples} muestras)", facingSamples > 50 && worstFacing > .95f);
        yield return Capture("03_Victoria");
        // Won se marca al inicio de la explosión; la pieza se coloca 1,2 s después (M01Ending.Begin). Esperar a que exista.
        var ending = FindAnyObjectByType<M01Ending>();
        for (float pieceWait = Now + 5; ending.Step != "Pieza" && Now < pieceWait;) yield return null;
        yield return Speak();
        yield return Walk(ending.piece.transform.position.x, ending.piece.transform.position.z - 1.2f);
        yield return Tap(Key.E); yield return Speak(); yield return Speak();
        Check("Pieza dorada registrada como objeto clave una sola vez", Data.events.Contains("KEY.PIEZA"));
        float t = Now + 60; bool sawWorld = false; float captainGap = 99;
        while (ending.Step != "Vagoneta" && Now < t)
        {
            if (ending.captain.activeSelf && captainGap > 50) captainGap = Vector3.Distance(ending.captain.transform.position, Player.transform.position);
            if (M01KeyItemCelebration.Playing) { sawWorld |= Data.events.Contains("FIN.CONVERSACION"); yield return new WaitForSecondsRealtime(1.2f); yield return Tap(Key.E); continue; }
            if (Dialogue.IsOpen) { yield return Tap(Key.E); continue; }
            yield return null;
        }
        Check($"Tras el corte a negro el capitán aparece al lado del jugador (a {captainGap:F1} m)", captainGap < 3f);
        Check("Platicio se une al equipo tras el minero de la vagoneta (FIN.17B)", Data.members[1].unlocked && Data.events.Contains("FIN.CONVERSACION"));
        Check("Celebración «¡Mundo completado!»", sawWorld);
        Check("Se abre el pasillo de la vagoneta: pared retirada, luces y vagoneta visible", ending.PassageOpen && ending.cart.activeSelf && ending.passageWall.All(w => !w || !w.activeSelf) && Data.events.Contains("N6.PASILLO"));
        yield return Capture("04_Cierre_capitan");
        yield return Tap(Key.Escape); yield return new WaitForSecondsRealtime(.3f);
        for (int i = 0; i < 3; i++) yield return Tap(Key.DownArrow);
        yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.5f);
        Check("Cambiar personaje desde el menú: Platicio activo", Data.activeMember == 1);
        yield return Walk(ending.cart.transform.position.x - 13, ending.cart.transform.position.z);
        yield return Walk(ending.cart.transform.position.x - 1.4f, ending.cart.transform.position.z);
        yield return Capture("04b_Pasillo_vagoneta");
        yield return Tap(Key.E);
        t = Now + 12; while (ending.Step != "Continúa" && Now < t) yield return null;
        Check("Viaje en vagoneta y pantalla Continuará", ending.Step == "Continúa" && Data.worldClosed);
        yield return Capture("05_Continuara");
        yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.3f); yield return Tap(Key.DownArrow); yield return Tap(Key.E);
        yield return Arrival("M01_MENU");
        Note($"\nRecorrido N6 hasta Continuará: {Now - started:F1} s.");
    }
}
