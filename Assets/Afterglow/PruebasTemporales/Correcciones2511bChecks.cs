using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 25 nov (segunda revisión del diseñador): cabina de N02S07 solo con el carro, sin balanceo de la protagonista en el
/// prólogo, Platicio mirando al Capitán en N01S01 y Lighmet de N4 dos metros más abajo. No guarda la partida.
/// </summary>
public sealed class Correcciones2511bChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_11_25";
    protected override string Title => "Correcciones del 25 nov (segunda revisión) en Play Mode";
    protected override string ReportFile => "Pruebas_segunda_revision.md";
    public static string Main() { var g = new GameObject("Correcciones 25 nov b"); DontDestroyOnLoad(g); g.AddComponent<Correcciones2511bChecks>(); return "Pruebas del 25 nov (b) iniciadas"; }

    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
    IEnumerator Go(string room) { M01Expedition.Travel(room, Entry(room), fade: false); yield return Arrival(room); yield return Settle(1.2f); yield return Speak(); }
    IEnumerator Settle(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    void Teleport(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; Physics.SyncTransforms(); }

    /// <summary>Mantiene una dirección y salta cada vez que toca suelo durante «seconds»; devuelve la altura máxima de los pies.</summary>
    float maxY;
    IEnumerator JumpToward(Key dir, float seconds, Key dir2 = Key.None)
    {
        maxY = Player.transform.position.y; float end = Now + seconds; bool up = false;
        while (Now < end && !Player.Dead)
        {
            if (Player.Grounded && !up) { Keys(dir, dir2, Key.Space); up = true; } else { Keys(dir, dir2); up = false; }
            maxY = Mathf.Max(maxY, Player.transform.position.y);
            yield return new WaitForSecondsRealtime(.05f);
        }
        Keys();
    }

    protected override IEnumerator Route()
    {
        // ---------------- Prólogo: sin balanceo durante P02.04 y P02.07
        M01Session.Instance.data = new M01Progress();
        foreach (var e in new[] { "P01.LETTER", "P01.BELL" }) Data.events.Add(e);
        SceneManager.LoadScene(M01Expedition.ScenePath("PRO_PATIO"));
        float end = Now + 10; while (SceneId != "PRO_PATIO" && Now < end) yield return null; yield return Settle(1.5f);
        var cap = FindObjectsByType<M01StoryPoint>().FirstOrDefault(s => s.eventId == "P02.CAPTAIN");
        if (Check("Prólogo: conversación del Capitán en el patio", cap))
        {
            Teleport(cap.transform.position + Vector3.left * 1.2f + Vector3.up * .05f); yield return Settle(.4f);
            if (!Dialogue.IsOpen) yield return Tap(Key.E);
            float maxAngle = 0; bool saw4 = false, saw7 = false; end = Now + 40;
            while (Dialogue.IsOpen && Now < end)
            {
                for (float t = 0; t < .6f; t += Time.unscaledDeltaTime) { if (Dialogue.CurrentId == "P02.04") saw4 = true; if (Dialogue.CurrentId == "P02.07") saw7 = true; maxAngle = Mathf.Max(maxAngle, Quaternion.Angle(Player.visual.localRotation, Quaternion.identity)); yield return null; }
                yield return Tap(Key.E);
            }
            Check($"Prólogo: la protagonista no se balancea en P02.04 y P02.07 (giro máximo {maxAngle:F1}°)", saw4 && saw7 && maxAngle < .5f);
        }

        // La conversación del Capitán termina llevando al mapa: se espera a que acabe ese viaje.
        end = Now + 10; while ((M01Expedition.Transitioning || SceneId == "PRO_PATIO") && Now < end) yield return null;
        yield return Settle(1.5f);
        // ---------------- N01S01: Platicio mira al Capitán desde el principio
        var d = Data;
        foreach (var e in new[] { "P02.CAPTAIN", "M01.WORLD_STARTED", "M01.N01_ENTERED" }) if (!d.events.Contains(e)) d.events.Add(e);
        M01Expedition.Travel("N01S01", Entry("N01S01"), fade: false); yield return Arrival("N01S01");
        end = Now + 10; while (!(Dialogue.IsOpen && Dialogue.CurrentId == "N1A.01") && Now < end) yield return null;
        yield return Settle(.5f);
        var plat = M01CharacterRig.SpeakerRig("Platicio", Player.transform.position); var capt = M01CharacterRig.SpeakerRig("Capitán Plata", Player.transform.position);
        if (Check("N01S01: Platicio y el Capitán en escena", plat && capt))
        {
            float facing = Mathf.Sign(plat.visual.localScale.x), toCaptain = Mathf.Sign(capt.transform.position.x - plat.transform.position.x);
            Check($"N01S01: mientras habla el Capitán (N1A.01), Platicio lo mira (mira {(facing > 0 ? "derecha" : "izquierda")}, el Capitán está a la {(toCaptain > 0 ? "derecha" : "izquierda")})", facing == toCaptain);
            yield return Capture("10_N01S01_Platicio_mira_al_Capitan");
        }
        yield return Speak();

        // ---------------- N02S07: la cabina solo con el carro
        foreach (var e in new[] { "N1A.INTRO", "N1C.PHONE", "N1B.PICKAXE" }) if (!d.events.Contains(e)) d.events.Add(e);
        d.events.Remove("N02.S07.PORTON");
        yield return Go("N02S07");
        var cabin = GameObject.Find("Cabina")?.GetComponent<BoxCollider>();
        float top = cabin ? cabin.bounds.max.y : 0;
        Check($"N02S07: la cabina está a {top:F2} m", Mathf.Abs(top - 3f) < .05f);
        // Desde el suelo, contra la cara oeste.
        Teleport(new Vector3(8.4f, .05f, -2.5f)); yield return Settle(.4f);
        yield return JumpToward(Key.RightArrow, 3f);
        Check($"N02S07: sin el carro no se sube saltando desde el suelo (altura máx. {maxY:F2})", maxY < top - .3f);
        // Desde el carro al final del ramal B.
        var cart = FindObjectsByType<M01RailCart>().First(); var sw = FindAnyObjectByType<M01RailSwitch>();
        if (sw) sw.branchB = true; cart.BuildPath(true);
        typeof(M01RailCart).GetMethod("SetS", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(cart, new object[] { cart.max });
        Physics.SyncTransforms();
        var ctop = cart.GetComponent<BoxCollider>().bounds; Teleport(new Vector3(ctop.center.x - .3f, ctop.max.y + .05f, ctop.center.z)); yield return Settle(.4f);
        yield return JumpToward(Key.RightArrow, 2f); yield return Settle(.4f);
        Check($"N02S07: con el carro como escalón se sube a la cabina (pies a {Player.transform.position.y:F2})", Player.transform.position.y > top - .1f);
        yield return Capture("11_N02S07_cabina_con_carro");
        // Por la roca tumbada delante de la cabina (puesta a mano el 23 nov).
        Teleport(new Vector3(12.3f, .3f, -6.6f)); yield return Settle(.4f);
        yield return JumpToward(Key.LeftArrow, 5f, Key.UpArrow);
        float rockMax = maxY; bool onCabin = Player.transform.position.y > top - .1f && cabin.bounds.Contains(new Vector3(Player.transform.position.x, top - .05f, Player.transform.position.z));
        Note($"- Roca: altura máx. al trepar por ella {rockMax:F2} m; sobre la cabina: {onCabin}");
        var rock = FindObjectsByType<CapsuleCollider>(FindObjectsInactive.Include).FirstOrDefault(c => c.name == "Roca (1)" && c.transform.parent && c.transform.parent.name == "Bloque de roca 10");
        Check($"N02S07: la roca tumbada no tiene colisión y no sirve de rampa (altura máx. {rockMax:F2})", rock && !rock.enabled && !onCabin && rockMax < top - .3f);

        // ---------------- N4: Lighmet a 1,4 m
        CompleteBefore(4);
        yield return Go("N04S03");
        foreach (var l in FindObjectsByType<M01Lighmet>())
        {
            float h = l.body.bounds.center.y - FloorOf(l);
            Check($"N04S03 {l.name}: centro del dibujo a {h:F2} m (objetivo {l.drawingHeight:F1})", Mathf.Abs(h - l.drawingHeight) < .25f);
        }
        yield return Capture("12_N04S03_lighmet_1_4m");
    }

    static float FloorOf(M01Lighmet l)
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
