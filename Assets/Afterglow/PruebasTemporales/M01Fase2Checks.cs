using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pruebas de la fase 2 de «Errores a corregir» (10 nov), enemigos: E07 Resisworm con presentación fija, E09 Gasplode,
/// E10 Drilly, E11 Lighmet y E12 Hangzzer por piezas. Captura cada paso de animación. Arrancar desde M01_MAPA.
/// Ayudas declaradas: fixture de niveles previos, viajes directos a las salas y vida fijada al máximo entre pruebas.
/// </summary>
public sealed class M01Fase2Checks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_10nov/Fase2";
    protected override string Title => "Fase 2 · enemigos (10 de noviembre)";
    public static string Main() { var g = new GameObject("Fase 2 checks"); DontDestroyOnLoad(g); g.AddComponent<M01Fase2Checks>(); return "Fase 2 iniciada"; }

    void Heal() { Data.Active.health = Data.Active.maxHealth; Player.SynchronizeWorldOneState(); }
    IEnumerator Go(string room, Vector3 at, int level)
    {
        Data.currentLevel = level; Data.expeditionActive = true; Heal();
        M01Expedition.Travel(room, at, fade: true); yield return Arrival(room);
        yield return Converse();
    }
    IEnumerator Hold(float seconds) { for (float until = Now + seconds; Now < until;) yield return null; }

    protected override IEnumerator Route()
    {
        System.IO.Directory.CreateDirectory(Evidence);
        CompleteBefore(5);
        foreach (var e in new[] { "N2.INTRO", "N3.INTRO", "N4.INTRO", "N5.INTRO" }) if (!Data.events.Contains(e)) Data.events.Add(e);

        // E14–E17: figuras por piezas en N02S01 (Platicio habla al entrar y gesticula; los mineros por tipo).
        Data.events.Remove("N2.INTRO");
        Data.currentLevel = 2; Data.expeditionActive = true; Heal();
        M01Expedition.Travel("N02S01", M01LevelEntrances.Entries["N02S01"], fade: true); yield return Arrival("N02S01");
        for (float until = Now + 3; !(Dialogue && Dialogue.IsOpen) && Now < until;) yield return null;
        var rigs = FindObjectsByType<M01CharacterRig>();
        var plat = rigs.FirstOrDefault(r => r.displayName == "Platicio");
        Check($"Figuras por piezas en la sala: {string.Join(", ", rigs.Select(r => r.displayName))}", plat && rigs.Length >= 2);
        yield return WaitTyped(); yield return new WaitForSecondsRealtime(.4f);
        Check($"Platicio gesticula mientras habla ({Dialogue.CurrentSpeaker}): {plat?.State}", plat && plat.State == "Talk");
        // 11 nov: bocadillo arriba con cola hacia quien habla y cámara que lo encuadra.
        var panelRect = (RectTransform)Dialogue.panel.transform; var tailT = panelRect.Find("Cola del bocadillo");
        Check($"Bocadillo arriba con cola hacia {M01SpeechBubble.FocusedSpeaker}", panelRect.anchorMin.y > .9f && tailT && tailT.gameObject.activeSelf && M01SpeechBubble.FocusedSpeaker == "Platicio");
        Check("La cámara encuadra a quien habla", AfterglowCamera.FocusOverride.HasValue);
        yield return Capture("00_Platicio_habla");
        yield return Converse();
        Check("Al terminar vuelve a reposo", plat && plat.State != "Talk");
        Check("Ningún minero conserva un nombre propio (E17)", rigs.Where(r => r.displayName.StartsWith("Minero")).All(r => r.displayName == "Minero cansado" || r.displayName == "Minero veterano" || r.displayName == "Minero principiante"));
        var pacer = rigs.Where(r => r.pace).OrderByDescending(r => Vector3.Distance(r.transform.position, Player.transform.position)).FirstOrDefault();
        if (pacer && Vector3.Distance(pacer.transform.position, Player.transform.position) < 5) { yield return Walk(Player.transform.position.x + (pacer.transform.position.x > Player.transform.position.x ? -3 : 3), Player.transform.position.z, false, 4); }
        if (pacer)
        {
            var a = pacer.transform.position; float far = 0; bool walked = false;
            int facingOk = 0, facingBad = 0; var last = pacer.transform.parent.position;
            for (float until = Now + 6; Now < until;)
            {
                far = Mathf.Max(far, Vector3.Distance(a, pacer.transform.position)); walked |= pacer.State == "Walk";
                var now = pacer.transform.parent.position; float dx = now.x - last.x; last = now;
                if (pacer.State == "Walk" && Mathf.Abs(dx) > .002f) { var vis = pacer.transform.Find("VisualFacing"); if (vis && Mathf.Sign(vis.localScale.x) == Mathf.Sign(dx)) facingOk++; else facingBad++; }
                yield return null;
            }
            Check($"{pacer.displayName} se pasea con la animación de caminar: hasta {far:F2} m", far > .3f && walked);
            Check($"Mira hacia donde camina (E11 nov): {facingOk} bien, {facingBad} de espaldas", facingBad == 0);
        }
        // E16: Platicio jugable con su figura y las animaciones de la bolivianita.
        Data.members[1].unlocked = true; Data.activeMember = 1; Player.GetComponent<M01PlayerRules>().ApplyMember();
        yield return Walk(-6, -3.5f, false, 4);
        var son = Player.visual.Find("Figura de Platicio (piezas)");
        Check($"Platicio jugable usa su figura por piezas y camina con «{Player.AnimationState}»", son && son.gameObject.activeSelf && Player.animator && Player.animator.transform.IsChildOf(son));
        yield return Capture("00b_Platicio_jugable");
        Data.activeMember = 0; Player.GetComponent<M01PlayerRules>().ApplyMember();
        Check("Vuelve la bolivianita", son && !son.gameObject.activeSelf && !Player.animator.transform.IsChildOf(son));

        var offerings = FindObjectsByType<M01StaticOffering>().Where(o => o.gameObject.activeInHierarchy).ToArray();
        if (offerings.Length > 0) Check($"Ofrendas del nivel con su dibujo ({string.Join(", ", offerings.Select(o => o.kind))})", offerings.All(o => o.transform.Find("Dibujo de ofrenda")));

        // E12 Hangzzer (N02S03): colgado de su mano, estira el brazo, silba en el suelo y sube.
        yield return Go("N02S03", M01LevelEntrances.Entries["N02S03"], 2); if (SceneId != "N02S03") yield break;
        var h = FindAnyObjectByType<M01Hangzzer>();
        Check("Hangzzer sin cable del techo (E12)", h && !GameObject.Find("Cable del Hangzzer"));
        var red = h ? h.transform.Find("Figura por piezas/Brazo rojo")?.GetComponent<SpriteRenderer>() : null;
        Check("Hangzzer armado por piezas (cuerpo, cejas y brazos)", red && h.transform.Find("Figura por piezas/Cuerpo") && h.transform.Find("Figura por piezas/Ceja izquierda"));
        yield return Hold(.5f);
        float bar = h.anchor.y + h.barAboveAnchor;
        Check($"Colgado: la mano del brazo rojo en el travesaño ({red.bounds.max.y:F2} ≈ {bar:F2}) y la cara bajo él", Mathf.Abs(red.bounds.max.y - bar) < .2f && h.transform.Find("Figura por piezas/Ceja izquierda").GetComponent<SpriteRenderer>().bounds.max.y < bar - .05f);
        yield return Capture("01_Hangzzer_colgado");
        float hangArm = h.ArmLength;
        yield return Walk(h.ground.x - 2.5f, h.ground.z - 1.2f, false, 8);
        for (float until = Now + 6; h.State != "Bajando" && Now < until;) yield return null;
        yield return Hold(.45f); yield return Capture("02_Hangzzer_estira_brazo");
        for (float until = Now + 4; h.State != "Silbando" && Now < until;) yield return null;
        float groundAt = Time.time;
        Check($"Al tocar el suelo silba con el brazo estirado del todo: {hangArm:F2} → {h.ArmLength:F2} m", h.State == "Silbando" && h.ArmLength > hangArm + 1.5f && Mathf.Abs(h.transform.position.y - h.ground.y) < .15f);
        yield return Hold(.3f); ScreenCapture.CaptureScreenshot(Evidence + "/03_Hangzzer_silbando.png");
        for (float until = Now + 5; h.State != "Subiendo" && Now < until;) yield return null;
        float onGround = h.LastGroundTime;
        Check($"Tras {onGround:F1} s en el suelo vuelve a la pose colgada y sube", h.State == "Subiendo" && onGround > 1.8f && onGround < 2.3f);
        yield return Hold(.4f); yield return Capture("04_Hangzzer_sube");
        for (float until = Now + 4; h.State != "Colgado" && Now < until;) yield return null;
        Check("Vuelve a colgar con el brazo recogido", h.State == "Colgado" && Mathf.Abs(h.ArmLength - hangArm) < .05f);
        ScreenCapture.CaptureScreenshot(Evidence + "/01b_Hangzzer_colgado_cerca.png");

        // E07 Resisworm: cada ejemplar conserva una presentación; los refuerzos también.
        var worms = FindObjectsByType<M01EnemySprite>().Where(s => s.Variant >= 0).ToArray();
        if (worms.Length > 0)
        {
            var first = worms.ToDictionary(w => w, w => w.body.sprite);
            yield return Hold(1.5f);
            Check($"Resisworm: {worms.Length} con presentación fija mientras brincan (variantes {string.Join(",", worms.Select(w => w.Variant))})", worms.All(w => !w || w.body.sprite == first[w]));
        }

        // E09 Gasplode (N03S06): negro/rojo cuatro veces en 0,5 s, área en el suelo y onda 3D.
        yield return Go("N03S06", M01LevelEntrances.Entries["N03S06"], 3); if (SceneId != "N03S06") yield break;
        var gas = FindObjectsByType<M01Gasplode>().OrderBy(g => g.transform.position.x).First();
        yield return Walk(gas.transform.position.x - 2.7f, gas.transform.position.z, false, 8);
        for (float until = Now + 3; gas.State != "Alarma" && Now < until;) { Keys(Key.RightArrow); yield return null; }
        Keys(); float armed = Time.time; bool areaSeen = GameObject.Find("Área de la explosión");
        ScreenCapture.CaptureScreenshot(Evidence + "/05_Gasplode_aviso.png");
        for (float until = Now + 2; gas.State == "Alarma" && Now < until;) { areaSeen |= GameObject.Find("Área de la explosión"); yield return null; }
        float fuseTime = Time.time - armed; bool waveSeen = GameObject.Find("Onda de la explosión");
        Check("Aviso con el área de la explosión en el suelo", areaSeen || gas.AreaShown);
        Check($"Estalla a los {fuseTime:F2} s tras {gas.Flashes} cambios negro/rojo", gas.State == "Explotó" && gas.Flashes == 4 && fuseTime < .6f);
        yield return null; waveSeen |= GameObject.Find("Onda de la explosión");
        ScreenCapture.CaptureScreenshot(Evidence + "/06_Gasplode_onda.png");
        Check("Onda 3D de la explosión", waveSeen || gas.WaveShown);

        // E10 Drilly (N03S04): sale vertical, horizontal 1,5 s y vuelve vertical hacia abajo.
        yield return Go("N03S04", M01LevelEntrances.Entries["N03S04"], 3); if (SceneId != "N03S04") yield break;
        var dr = FindAnyObjectByType<M01Drilly>();
        Keys(); for (float until = Now + 8; dr.State != "Fuera" && Now < until;) yield return null;
        var seen = new System.Collections.Generic.List<string>(); float outAt = Now, horizontalFrom = -1, horizontalTo = -1;
        for (float until = Now + 4; dr.State == "Fuera" && Now < until;)
        {
            if (seen.Count == 0 || seen[seen.Count - 1] != dr.Pose)
            {
                seen.Add(dr.Pose);
                if (dr.Pose == "Horizontal") { horizontalFrom = Time.time; ScreenCapture.CaptureScreenshot(Evidence + "/08_Drilly_horizontal.png"); }
                if (dr.Pose == "Abajo") { horizontalTo = Time.time; ScreenCapture.CaptureScreenshot(Evidence + "/09_Drilly_entierra.png"); }
                if (dr.Pose == "Arriba" && seen.Count == 1) ScreenCapture.CaptureScreenshot(Evidence + "/07_Drilly_sale.png");
            }
            yield return null;
        }
        Check($"Drilly: {string.Join(" → ", seen)} · horizontal {horizontalTo - horizontalFrom:F2} s", seen.SequenceEqual(new[] { "Arriba", "Horizontal", "Abajo" }) && horizontalTo - horizontalFrom > 1.3f && horizontalTo - horizontalFrom < 1.8f);

        // E11 Lighmet (N04S03): la bola sale con la boca abierta.
        Heal();
        yield return Go("N04S03", M01LevelEntrances.Entries["N04S03"], 4); if (SceneId != "N04S03") yield break;
        yield return Walk(-5, -3.8f, false, 10);
        var lm = FindObjectsByType<M01Lighmet>().OrderBy(l => Vector3.Distance(l.transform.position, Player.transform.position)).First();
        int shots = lm.Shots;
        for (float until = Now + 8; lm.Shots == shots && Now < until;) yield return null;
        yield return Capture("10_Lighmet_disparo");
        var ball = FindAnyObjectByType<M01Fireball>();
        Check($"Lighmet dispara con la boca abierta en el mismo instante ({lm.Shots - shots} disparos)", lm.Shots > shots && lm.MouthOpenAtLastShot);
        var lb = lm.LastShotBounds; var o = lm.LastShotOrigin;
        Check($"La bola nace en la boca: dentro de la figura y en su mitad baja ({o:F2})", o.x >= lb.min.x && o.x <= lb.max.x && o.y >= lb.min.y && o.y <= lb.center.y);
        Heal();
    }
}
