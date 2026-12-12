using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 25 nov: pruebas en Play Mode de las correcciones pedidas por el diseñador ese día (carta, corte a negro de N1A, puerta de
/// N02S05, rocas rompibles con evento propio, minero fantasma de N03S03, Lighmet de N4, aviso de la reja de N04S04, placa de
/// N04S05 y botín de los prefabs de enemigos). Arranca desde cualquier escena con jugador. No guarda la partida.
/// </summary>
public sealed class Correcciones2511Checks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_11_25";
    protected override string Title => "Correcciones del 25 nov en Play Mode";
    public static string Main() { var g = new GameObject("Correcciones 25 nov"); DontDestroyOnLoad(g); g.AddComponent<Correcciones2511Checks>(); return "Pruebas del 25 nov iniciadas"; }

    IEnumerator Go(string room)
    {
        M01Expedition.Travel(room, Entry(room), fade: false);
        yield return Arrival(room);
        // Platicio habla al entrar (E19): se cierra la conversación para que no tape las comprobaciones.
        for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) yield return null;
        yield return Speak();
    }
    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
    IEnumerator Settle(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    void Teleport(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; Physics.SyncTransforms(); }

    protected override IEnumerator Route()
    {
        // ---------------- Carta del prólogo (partida nueva)
        M01Session.Instance.data = new M01Progress();
        SceneManager.LoadScene(M01Expedition.ScenePath("PRO_CASA"));
        float end = Now + 12; while ((SceneId != "PRO_CASA" || !Dialogue || !Dialogue.IsOpen) && Now < end) yield return null;
        yield return Settle(1.2f);
        var dlg = Dialogue; Check("Carta: se abre al empezar (P01.02)", dlg && dlg.IsOpen && dlg.CurrentId == "P01.02");
        if (dlg)
        {
            var rect = (RectTransform)dlg.panel.transform; var c = new Vector3[4]; rect.GetWorldCorners(c);
            var canvas = rect.GetComponentInParent<Canvas>(); var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float top = RectTransformUtility.WorldToScreenPoint(cam, c[1]).y, bottom = RectTransformUtility.WorldToScreenPoint(cam, c[0]).y;
            Check($"Carta: el panel cabe en pantalla (arriba {top:F0} ≤ {Screen.height}, abajo {bottom:F0} ≥ 0)", top <= Screen.height + 1 && bottom >= -1);
            dlg.body.ForceMeshUpdate();
            Check($"Carta: el texto cabe entero en su página ({dlg.body.textInfo.pageCount} página)", dlg.body.textInfo.pageCount <= 1 && !dlg.body.isTextOverflowing);
            yield return Tap(Key.E); yield return Settle(.3f);
            yield return Capture("01_Carta_prologo");
        }
        yield return Speak();

        // ---------------- N1A: corte a negro tras N1A.03 y el Capitán se va
        var d = Data;
        foreach (var e in new[] { "P01.LETTER", "P01.BELL", "P02.CAPTAIN", "M01.WORLD_STARTED", "M01.N01_ENTERED" }) if (!d.events.Contains(e)) d.events.Add(e);
        d.events.Remove("N1A.INTRO");
        M01Expedition.Travel("N01S01", Entry("N01S01"), fade: false); yield return Arrival("N01S01");
        end = Now + 10; while (!(Dialogue && Dialogue.IsOpen && Dialogue.CurrentId != null && Dialogue.CurrentId.StartsWith("N1A")) && Now < end) yield return null;
        var captain = FindObjectsByType<M01EventVisible>().FirstOrDefault(v => v.eventId == "N1A.INTRO" && v.hideWhenEvent);
        Check("N1A: empieza con el Capitán en escena", Dialogue.CurrentId == "N1A.01" && captain && captain.gameObject.activeInHierarchy);
        var fade = Player.GetComponent<M01PlayerRules>().fade; float maxFade = 0; bool sawCaptainGoneWhileBlack = false; string afterCut = null; bool sawGap = false;
        end = Now + 40;
        while (Now < end)
        {
            if (Dialogue.IsOpen && Dialogue.CurrentId == "N1A.03") { yield return Tap(Key.E); yield return Tap(Key.E); break; }
            yield return Tap(Key.E);
        }
        end = Now + 6;
        while (Now < end)
        {
            if (fade) { maxFade = Mathf.Max(maxFade, fade.alpha); if (fade.alpha > .95f && (!captain || !captain.gameObject.activeInHierarchy)) sawCaptainGoneWhileBlack = true; if (fade.alpha > .95f && !sawGap) { sawGap = true; yield return Capture("02_N1A_corte_negro"); } }
            if (Dialogue.IsOpen && Dialogue.CurrentId != "N1A.03" && fade && fade.alpha < .05f) { afterCut = Dialogue.CurrentId; break; }
            yield return null;
        }
        Check($"N1A: corte a negro completo tras N1A.03 (opacidad máx. {maxFade:F2})", maxFade > .95f);
        Check("N1A: el Capitán ya no está al volver la imagen (desapareció durante el negro)", sawCaptainGoneWhileBlack || (afterCut == "N1A.05" && captain && !captain.gameObject.activeInHierarchy));
        Check($"N1A: Platicio sigue con N1A.05 al volver la imagen ({afterCut})", afterCut == "N1A.05");
        yield return Settle(.4f); yield return Capture("03_N1A_tras_el_corte");
        yield return Speak();
        Check("N1A: la conversación termina y registra N1A.INTRO una vez", d.events.Count(x => x == "N1A.INTRO") == 1 && (!captain || !captain.gameObject.activeInHierarchy));

        // ---------------- Rocas rompibles con evento propio (partida con N02S05 ya rota, como la del .exe)
        foreach (var e in new[] { "N02.S05.ROCA.0", "N02.S05.ROCA.1", "N02.S05.ROCA.2", "N02.S05.ROCA.3", "ROCA.N04S05.0", "ROCA.N04S05.1" }) if (!d.events.Contains(e)) d.events.Add(e);
        CompleteBefore(4);
        yield return Go("N01S04");
        var rocks = FindObjectsByType<M01BreakableRock>(FindObjectsInactive.Include).Where(r => r.name.StartsWith("Rock_N02.S05.ROCA.0")).ToArray();
        Check($"N01S04: las 3 rocas copiadas aparecen aunque N02.S05.ROCA.0 esté rota ({rocks.Count(r => r.gameObject.activeInHierarchy)}/{rocks.Length})", rocks.Length == 3 && rocks.All(r => r.gameObject.activeInHierarchy));
        yield return Capture("04_N01S04_rocas");
        var one = rocks.FirstOrDefault(); if (one) { one.Break(); }
        Check("N01S04: romper una copia no rompe las otras", rocks.Count(r => r.gameObject.activeInHierarchy) == 2 && d.events.Contains(one.Id));

        // ---------------- N02S05: la puerta del atajo no exige las 4 rocas
        yield return Go("N02S05");
        var shortcut = FindObjectsByType<M01RouteDoor>().FirstOrDefault(r => r.destination == "N02S01");
        var rocks5 = FindObjectsByType<M01BreakableRock>().Count(r => r.Id.StartsWith("N02.S05.ROCA"));
        Check("N02S05: la puerta del atajo no pide rocas", shortcut && (shortcut.requiredEvents == null || shortcut.requiredEvents.Length == 0) && string.IsNullOrEmpty(shortcut.requiredEvent));
        // Con las rocas en pie (partida en la que no se rompieron).
        foreach (var e in new[] { "N02.S05.ROCA.0", "N02.S05.ROCA.1", "N02.S05.ROCA.2", "N02.S05.ROCA.3" }) d.events.Remove(e);
        yield return Go("N02S05");
        shortcut = FindObjectsByType<M01RouteDoor>().FirstOrDefault(r => r.destination == "N02S01");
        rocks5 = FindObjectsByType<M01BreakableRock>().Count(r => r.Id.StartsWith("N02.S05.ROCA"));
        Check($"N02S05: las 4 rocas siguen en su sitio ({rocks5})", rocks5 == 4);
        if (shortcut)
        {
            var p = shortcut.transform.position; Teleport(p + (Player.transform.position - p).normalized * 1.2f + Vector3.up * .05f); yield return Settle(.5f);
            Teleport(new Vector3(p.x - 1.0f, p.y + .05f, p.z)); yield return Settle(.4f);
            yield return Tap(Key.E); end = Now + 6; while (SceneId == "N02S05" && Now < end) yield return null;
            Check($"N02S05: se cruza la puerta del atajo sin romper las rocas (escena {SceneId})", SceneId == "N02S01");
            yield return Settle(1);
        }

        // ---------------- N03S03: sin minero fantasma en la marca del equipo
        yield return Go("N03S03"); yield return Settle(1.6f);
        var mark = GameObject.Find("Marca del equipo");
        Check("N03S03: la marca del equipo no se convierte en un minero", mark && !mark.GetComponentInChildren<M01CharacterRig>());
        yield return Capture("05_N03S03_marca");

        // ---------------- N04S03: rocas copiadas y altura de los Lighmet
        yield return Go("N04S03"); yield return Settle(.6f);
        var rr = FindObjectsByType<M01BreakableRock>(FindObjectsInactive.Include).Where(r => r.name.StartsWith("Roca_Rompible")).ToArray();
        Check($"N04S03: las rocas rompibles colocadas a mano aparecen ({rr.Count(r => r.gameObject.activeInHierarchy)}/{rr.Length})", rr.Length >= 6 && rr.All(r => r.gameObject.activeInHierarchy));
        foreach (var l in FindObjectsByType<M01Lighmet>())
        {
            float floor = NearestFloor(l);
            float h = l.body.bounds.center.y - floor;
            Check($"N04S03 {l.name}: centro del dibujo a {h:F2} m sobre el suelo (objetivo {l.drawingHeight:F1})", Mathf.Abs(h - l.drawingHeight) < .25f);
        }
        yield return Capture("06_N04S03_lighmet");

        // ---------------- Prefabs de enemigos: botín del Mundo 1 y piezas propias
#if UNITY_EDITOR
        var spot = Player.transform.position + Vector3.right * 2.5f;
        foreach (var n in new[] { "Enemy", "Resisworm", "Drilly", "Gasplode", "Lighmet", "Hangzzer" })
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Afterglow/Prefabs/" + n + ".prefab");
            if (!Check($"Prefab {n} existe", prefab)) continue;
            var pos = n == "Hangzzer" ? spot + new Vector3(3, 3.65f, 3) : spot;
            var go = Instantiate(prefab, pos, Quaternion.identity); go.name = "PRUEBA." + n;
            yield return Settle(.8f);
            var enemy = go.GetComponent<AfterglowEnemy>();
            if (n == "Drilly") Check("Prefab Drilly: lleva su montículo", go.transform.Find("Montículo"));
            if (n == "Hangzzer") Check("Prefab Hangzzer: lleva su farol y su luz", go.transform.Find("Farol") && go.transform.Find("Luz de farol"));
            if (n == "Lighmet") { var l = go.GetComponent<M01Lighmet>(); float hh = l.body.bounds.center.y - NearestFloor(l); Check($"Prefab Lighmet: se coloca a {hh:F2} m sobre el suelo", Mathf.Abs(hh - l.drawingHeight) < .3f); }
            var seen = new System.Collections.Generic.HashSet<M01Loot>(FindObjectsByType<M01Loot>()); int old = FindObjectsByType<AfterglowPickup>().Length;
            enemy.TakeDamage(99);
            var mine = FindObjectsByType<M01Loot>().Where(x => !seen.Contains(x)).ToArray(); yield return Settle(.8f);
            var drops = mine.Length;
            Check($"Prefab {n}: suelta botín del Mundo 1 ({drops} objetos) y no discos del prototipo", drops >= 2 && FindObjectsByType<AfterglowPickup>().Length == old);
        }
        yield return Capture("07_Botin_prefabs");
        foreach (var l in FindObjectsByType<M01Loot>()) Destroy(l.gameObject);
#endif

        // ---------------- N04S04: un solo «La reja se abrió»
        d.events.Remove("N4.S04.REJA");
        yield return Go("N04S04");
        var lever = FindObjectsByType<M01EventLever>().FirstOrDefault(x => x.eventId == "N4.S04.REJA");
        if (Check("N04S04: palanca de la reja", lever))
        {
            Teleport(lever.transform.position + Vector3.up * .05f + Vector3.back * .4f); yield return Settle(.5f);
            yield return Tap(Key.E);
            int appear = 0, prev = 0; end = Now + 10;
            while (Now < end) { int nowCount = CountReja(); if (nowCount > prev) appear += nowCount - prev; prev = nowCount; yield return null; }
            Check($"N04S04: «La reja se abrió» aparece una sola vez ({appear})", appear == 1 && d.events.Contains("N4.S04.REJA"));
        }

        // ---------------- N04S05: la vagoneta sobre la placa abre la reja (bloqueo del diseñador)
        d.events.Remove("N4.S05.PLACA");
        d.carts?.RemoveAll(c => c.id.StartsWith("N04S05/"));
        yield return Go("N04S05");
        var sw = FindAnyObjectByType<M01RailSwitch>(); var cart = FindObjectsByType<M01RailCart>().First(c => c.cartId == "A");
        sw.branchB = true; cart.BuildPath(true);
        var setS = typeof(M01RailCart).GetMethod("SetS", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        setS.Invoke(cart, new object[] { cart.max - 1.6f }); Physics.SyncTransforms();
        // Detrás del carro (lado de la vía ya recorrida) y empujando hacia la placa.
        cart.Project(cart.transform.position, out _);
        var back = cart.transform.position + (cart.transform.position - cart.platePoint).normalized * 1.15f; back.y = cart.transform.position.y + .05f;
        Teleport(back); yield return Settle(.5f);
        var toPlate = cart.platePoint - cart.transform.position; toPlate.y = 0; toPlate.Normalize();
        Key k = Mathf.Abs(toPlate.x) > Mathf.Abs(toPlate.z) ? (toPlate.x > 0 ? Key.RightArrow : Key.LeftArrow) : (toPlate.z > 0 ? Key.UpArrow : Key.DownArrow);
        Keys(k); end = Now + 4; while (!d.events.Contains("N4.S05.PLACA") && Now < end) yield return null; yield return Settle(.4f); Keys();
        var plate = FindAnyObjectByType<M01Plate>();
        Check($"N04S05: el carro A llega al final del ramal B ({cart.S:F2} de {cart.max:F2})", cart.S >= cart.max - .05f);
        Check("N04S05: la placa detecta el carro y registra N4.S05.PLACA", d.events.Contains("N4.S05.PLACA") && cart.Latched);
        Check("N04S05: la placa se ilumina", plate && plate.Occupied);
        yield return Capture("08_N04S05_placa");
        end = Now + 8; var cage = FindObjectsByType<M01Gate>().FirstOrDefault(g => g.eventId == "N4.S05.PLACA"); while (cage && !cage.Open && Now < end) yield return null;
        Check("N04S05: la reja del carro B se abre", cage && cage.Open);
        yield return Capture("09_N04S05_reja_abierta");
    }

    static int CountReja() { var s = M01Toast.Describe(); int n = 0, i = 0; while ((i = s.IndexOf("La reja se abri", i, System.StringComparison.Ordinal)) >= 0) { n++; i++; } return n; }

    /// <summary>Suelo transitable más cercano en horizontal bajo el Lighmet (mismo criterio que M01Lighmet).</summary>
    static float NearestFloor(M01Lighmet l)
    {
        var p = l.transform.position;
        foreach (var hit in Physics.RaycastAll(p + Vector3.up * .2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            if (!hit.collider.transform.IsChildOf(l.transform) && !hit.collider.GetComponentInParent<AfterglowPlayer>() && !hit.collider.GetComponentInParent<AfterglowEnemy>()) return hit.point.y;
        float best = float.MaxValue, y = 0;
        foreach (var c in Physics.OverlapBox(new Vector3(p.x, p.y - 6, p.z), new Vector3(10, 9, 10), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.isTrigger || c.transform.IsChildOf(l.transform) || c.GetComponentInParent<AfterglowPlayer>() || c.GetComponentInParent<AfterglowEnemy>()) continue;
            var b = c.bounds; if (b.size.x < 1.2f || b.size.z < 1.2f || b.max.y > p.y + 1) continue;
            var q = c.ClosestPoint(new Vector3(p.x, b.max.y, p.z)); float dd = new Vector2(q.x - p.x, q.z - p.z).magnitude; if (dd < best) { best = dd; y = b.max.y; }
        }
        return y;
    }
}
