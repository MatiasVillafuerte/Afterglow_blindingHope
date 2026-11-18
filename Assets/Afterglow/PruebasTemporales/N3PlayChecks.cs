using System.Collections;
using System.IO;
using System.Linq;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Recorrido de N3 v4 (Galerías de las señales, 13 nov 2026) caminando con teclado simulado por las rutas de
/// Docs/Diseno/Niveles/N3_v4/N3_v4_Datos.json: puertas equivocadas con −1 de vida, cartel del señalero, escolta de Q05 con
/// enemigos extra y pista del muro, vetas, derrumbe de cinco botones (fallo por tiempo, reintento y éxito), puente colgante,
/// vagoneta escalonada y pared atravesable, muerte por puerta falsa con 1 de vida, revisita, guardado y altar.
/// </summary>
public sealed class N3PlayChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N3_Evidencias";
    protected override string Title => "Recorrido N3 v4 en Play Mode";
    public static string Main() { var g = new GameObject("N3 route checks"); DontDestroyOnLoad(g); g.AddComponent<N3PlayChecks>(); return "Recorrido N3 iniciado"; }

    M01ButtonTrial Trial => FindAnyObjectByType<M01ButtonTrial>();
    void SetHealth(int v) { int d = Player.Health - v; if (d > 0) Player.ApplyWorldOneFallDamage(d); }

    IEnumerator Arrive(string id) { yield return Arrival(id); if (Dialogue && Dialogue.IsOpen) yield return Speak(); }

    /// <summary>Atajo de prueba declarado: recoge las ofrendas de la sala acercando al jugador (las cotas se comprueban en las láminas).</summary>
    IEnumerator GatherOfferings()
    {
        var player = Player; var cc = player.GetComponent<CharacterController>(); var back = player.transform.position;
        foreach (var o in FindObjectsByType<M01StaticOffering>(FindObjectsSortMode.None).Where(o => o.isActiveAndEnabled))
        {
            cc.enabled = false; player.transform.position = o.transform.position - Vector3.up * .3f; cc.enabled = true;
            yield return new WaitForSecondsRealtime(.15f);
        }
        cc.enabled = false; player.transform.position = back; cc.enabled = true; yield return new WaitForSecondsRealtime(.2f);
    }

    protected override IEnumerator Route()
    {
        CompleteBefore(3);
        yield return EnterFromMap(3); if (SceneId != "N03S01") yield break;
        yield return Capture("01_Bocamina"); yield return Speak();
        yield return Walk(1f, -2.5f); yield return Speak();
        Check("Platicio presenta el laberinto (N3.01–02)", Data.events.Contains("N3.INTRO"));
        Check("El puente colgante está recogido al empezar (no se sube al balcón)", !Data.events.Contains("N3.PUENTE") && FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(c => c.name.StartsWith("Puente colgante")).All(c => !c.enabled));
        yield return GatherOfferings();
        yield return Walk(-2f, 5.4f); yield return Walk(-2f, 6.8f); yield return Door("N03S02"); if (SceneId != "N03S02") yield break;

        // ---------------------------------------------------------------- S02 · el puesto del señalero
        yield return new WaitForSecondsRealtime(.4f); if (Dialogue && Dialogue.IsOpen) { Check("Aviso de Platicio antes de la primera elección (N3.10)", Dialogue.CurrentId == "N3.10"); yield return Speak(); }
        else Check("Aviso de Platicio antes de la primera elección (N3.10)", Data.events.Contains("N3.AVISO"));
        yield return Capture("02_Puesto_senalero_apagado");
        SetHealth(5);
        yield return Walk(-5.6f, 3f); yield return Door("N03S02"); yield return new WaitForSecondsRealtime(.4f);
        Check("Puerta equivocada: −1 de vida (5 → 4), misma cámara y reacción de Platicio (N3.03)", SceneId == "N03S02" && Player.Health == 4 && Dialogue.IsOpen && Dialogue.CurrentId == "N3.03" && Dialogue.CurrentSpeaker == "Platicio");
        yield return Speak();
        yield return Walk(-4.5f, -2f); yield return Walk(-3.4f, 0.2f, true); yield return Walk(2.4f, 0.4f); yield return Walk(3f, 3.2f, true); yield return Walk(2.2f, 5f); yield return Walk(0f, 5f, true); yield return Walk(0.1f, 5.2f);
        yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.4f); yield return Speak();
        Check("La cuerda del señalero enciende el cartel (N3.SENALERO)", Data.events.Contains("N3.SENALERO"));
        yield return Capture("02_Puesto_senalero_encendido");
        yield return GatherOfferings();
        yield return Walk(0.4f, 5f); yield return Walk(2.2f, 5f); yield return Walk(4.6f, 5f); yield return Walk(6f, 5f); yield return Walk(6.6f, 5f);
        yield return Door("N03S03"); if (SceneId != "N03S03") yield break;

        // ---------------------------------------------------------------- S03 y ramal del taller (Q05)
        yield return Walk(-4.6f, -1f); yield return Walk(-2.4f, -1f, true); yield return Walk(0.4f, -0.5f); yield return Walk(2.6f, 0f, true); yield return Walk(4.4f, 4.6f); yield return Speak();
        Check("Marca del equipo (N3.07)", Data.events.Contains("N3.CONFIRM1"));
        yield return GatherOfferings();
        yield return Walk(8f, -2f); yield return Walk(11.6f, -2f); yield return Door("N03S05"); if (SceneId != "N03S05") yield break;
        yield return Capture("05_Taller");
        yield return Walk(-4f, 1.5f); yield return Walk(-5f, 3.8f, true); yield return Walk(-6f, 4.0f);
        yield return Tap(Key.E); yield return Speak();
        Check("Escolta Q05 aceptada", Data.escortActive && Data.Quest("Q05").active);
        yield return GatherOfferings();
        yield return Walk(-4f, 2f); yield return Walk(-8.4f, -2f); yield return Door("N03S03"); if (SceneId != "N03S03") yield break;
        Check("E26: con la escolta aparecen los enemigos extra de S03", FindObjectsByType<M01EscortOnly>(FindObjectsSortMode.None).Length > 0);
        yield return Walk(10.6f, -2f); yield return Walk(2.6f, -1f); yield return Walk(0.4f, -1f); yield return Walk(-2.4f, -1f); yield return Walk(-4.6f, -1f); yield return Walk(-11.4f, -2f);
        yield return Door("N03S02"); if (SceneId != "N03S02") yield break;
        yield return Walk(5.8f, -2f); yield return Walk(-5f, -3f); yield return Walk(-4f, -6.5f); yield return Door("N03S01");
        yield return new WaitForSecondsRealtime(.8f);
        Check("Q05: el minero llega caminando a la bocamina", Data.events.Contains("Q05.ENTREGADO") && !Data.escortActive);
        yield return Walk(2f, -2f); yield return Walk(6.5f, -4.0f); yield return Tap(Key.E);
        SeenLines.Clear(); yield return Converse();
        Check("Q05 entregado y pista del muro (SEC.10~4)", Data.Quest("Q05").paid && SeenLines.Contains("SEC.10~4"));
        yield return Tap(Key.E); SeenLines.Clear(); yield return Converse();
        Check("Al volver a hablarle repite la pista sin pagar de nuevo", SeenLines.Contains("SEC.10~4"));
        // De nuevo al frente.
        yield return Walk(-2f, 5.4f); yield return Walk(-2f, 6.8f); yield return Door("N03S02");
        yield return Walk(5.8f, -2f); yield return Walk(5.6f, 5f); yield return Door("N03S03");
        yield return Walk(-4.6f, -1f); yield return Walk(-2.4f, -1f, true); yield return Walk(0.4f, -0.5f); yield return Walk(2.6f, 0f, true); yield return Walk(7f, 4.8f); yield return Walk(7f, 5.8f);
        yield return Door("N03S04"); if (SceneId != "N03S04") yield break;

        // ---------------------------------------------------------------- S04 · la señal partida
        yield return Capture("04_Senal_partida");
        yield return Walk(-9f, 1.2f); yield return Walk(-6f, -2.5f); yield return Walk(4f, -2.5f); yield return Walk(5.5f, 0f); yield return Walk(6.5f, 2.2f); yield return Walk(9f, 2.2f, true); yield return Walk(10f, 4.6f, true); yield return Walk(10f, 7f, true);
        yield return Walk(3f, 7f); yield return Walk(-1.5f, 6.6f); yield return Walk(-6.5f, 5.6f); yield return Capture("04_Galeria");
        yield return GatherOfferings();
        yield return Walk(-1f, 6.4f); yield return Walk(5f, 6.8f); yield return Walk(5f, 7.4f); yield return Door("N03S08"); if (SceneId != "N03S08") yield break;

        // ---------------------------------------------------------------- S08 · descanso
        yield return Walk(0f, -1f); yield return Walk(-5.4f, -0.5f); yield return Walk(-7f, -0.5f, true); yield return Walk(-8f, 2f, true); yield return Walk(-8f, 4.5f, true);
        yield return GatherOfferings();
        yield return Walk(-9.4f, 4.8f); yield return Door("N03S09"); if (SceneId != "N03S09") yield break;

        // ---------------------------------------------------------------- S09 · vetas entrecruzadas
        yield return new WaitForSecondsRealtime(.4f); yield return Speak();
        Check("Platicio explica las vetas (N3.14)", Data.events.Contains("N3.VETAS"));
        yield return Capture("09_Vetas_entrecruzadas");
        yield return GatherOfferings();
        yield return Walk(10f, 1.5f); yield return Walk(5f, -1f); yield return Walk(0f, -4.5f); yield return Walk(-4f, -1f); yield return Walk(-9f, -2.2f); yield return Walk(-12.6f, -4f);
        yield return Door("N03S10"); if (SceneId != "N03S10") yield break;

        // ---------------------------------------------------------------- S10 · vetas en varios pisos
        yield return new WaitForSecondsRealtime(.4f); yield return Speak();
        yield return Capture("10_Vetas_cornisa");
        yield return GatherOfferings();
        yield return Walk(6f, 3.4f); yield return Walk(4.8f, 2.6f); yield return Walk(12.6f, 2.6f); yield return Walk(12.6f, 1f); yield return Walk(12.8f, -1.5f); yield return Walk(10.2f, -2f); yield return Walk(7.8f, -1.5f); yield return Walk(7.8f, 0.8f);
        yield return Walk(1.5f, 0.4f); yield return Capture("10_Vetas_bajo_el_puente"); yield return Walk(-0.6f, 3.5f); yield return Walk(-1.2f, 5.8f); yield return Walk(-1.6f, 6.8f, true); yield return Walk(-2f, 7.4f);
        yield return Door("N03S06"); if (SceneId != "N03S06") yield break;

        // ---------------------------------------------------------------- S06 · derrumbe: fallo por tiempo
        yield return new WaitForSecondsRealtime(1.2f);
        var trial = Trial;
        Check("Primera entrada: Platicio avisa del derrumbe (N3.11), la roca tapa la entrada y la puerta R no responde", Dialogue.IsOpen && Dialogue.CurrentId == "N3.11" && trial.entryRock.activeSelf && !trial.entryDoor.enabled);
        yield return Capture("06_Derrumbe_entrada"); yield return Speak();
        Check("El cronómetro arranca al cerrar la burbuja (60 s)", trial.Current == M01ButtonTrial.State.Running && trial.Remaining > 58);
        yield return Walk(13f, -4f, false, 20); // ☼ fuera de orden
        Check("Botón fuera de orden: la secuencia queda apagada y el reloj sigue", trial.Progress == 0 && trial.Current == M01ButtonTrial.State.Running && trial.Remaining < 58);
        trial.ForceRemaining(1.5f); // acelera el fallo: no hace falta esperar 60 s
        float h = Player.Health;
        for (float end = Now + 10; SceneId == "N03S06" && Now < end;) yield return null;
        yield return Arrival("N03S10"); yield return new WaitForSecondsRealtime(1.2f);
        for (float end = Now + 4; !Dialogue.IsOpen && Now < end;) yield return null; // el aviso espera a que termine el fundido
        Note($"  · tras el fallo: posición {Player.transform.position}, vida {Player.Health} (antes {h})");
        Check("Tiempo agotado: reaparece vivo en S10 junto a la puerta de S06 (las piedras de la sacudida final no dañan)", SceneId == "N03S10" && Vector3.Distance(Player.transform.position, new Vector3(.5f, 0, -1.5f)) < 1.5f && !Player.Dead && Player.Health >= h - 1);
        Check("Mensaje del sistema N3.12, tal cual", Dialogue.IsOpen && Dialogue.CurrentSpeaker == "Sistema" && Dialogue.body.text.Contains("Se más veloz está vez, es una prueba de prueba de error"));
        yield return Capture("10_Reaparicion"); yield return Speak();
        yield return new WaitForSecondsRealtime(.3f);
        Check("Tras cerrar el aviso el juego sigue corriendo (no queda la escala 0 del fundido)", Time.timeScale > 0 && !Dialogue.IsOpen);
        yield return Walk(-0.6f, 3.5f); yield return Walk(-1.2f, 5.8f); yield return Walk(-1.6f, 6.8f, true); yield return Walk(-2f, 7.4f); yield return Door("N03S06");
        yield return new WaitForSecondsRealtime(1.2f); trial = Trial;
        Check("Reintento: se repite la escena completa y la roca vuelve a tapar la entrada", Dialogue.IsOpen && Dialogue.CurrentId == "N3.11" && trial.entryRock.activeSelf);
        yield return Speak();
        // ---------------------------------------------------------------- S06 · éxito con el orden conocido
        float t0 = Now;
        yield return Walk(-9.4f, 1.8f); yield return Walk(-8f, 1.8f, true); yield return Walk(-6.5f, 2.2f, true); yield return Walk(-3f, 4f);
        Check("⚒ encendido (1 de 5)", trial.Progress == 1);
        yield return Walk(0f, 0.8f); yield return Walk(1.8f, -0.3f); yield return Walk(3f, -1.6f); yield return Walk(13f, -4f);
        Check("☼ encendido (2 de 5)", trial.Progress == 2);
        yield return Walk(-9.5f, -2f); yield return Walk(-9.5f, 1.8f); yield return Walk(-8f, 1.8f, true); yield return Walk(-6.5f, 3.2f, true); yield return Walk(-7.6f, 4.6f, true); yield return Walk(-9.4f, 4.7f, true); yield return Walk(-11.4f, 4.6f); yield return Walk(-14f, 4.5f);
        Check("⚙ encendido (3 de 5)", trial.Progress == 3);
        yield return Walk(-11f, 4.7f); yield return Walk(-9.2f, 4.7f); yield return Walk(-8.2f, 4.6f); yield return Walk(-6f, 3f); yield return Walk(0.5f, 2.2f); yield return Walk(1.8f, 2.2f, true); yield return Walk(2f, 4.2f, true); yield return Walk(6f, 4.3f);
        Check("★ encendido (4 de 5)", trial.Progress == 4);
        yield return Walk(6f, 3.6f); yield return Walk(6f, 2.6f); yield return Walk(6f, 1.5f);
        Note($"  · recorrido de los cinco botones con el orden conocido: {Now - t0:F1} s (cronómetro {trial.seconds:F0} s, quedaban {trial.Remaining:F1} s)");
        Check("Éxito: cinco botones, N3.BOTONES registrado, reja abierta y el reloj sigue hasta cruzar la puerta (17 nov)", Data.events.Contains("N3.BOTONES") && trial.Current == M01ButtonTrial.State.Escaping);
        yield return Capture("06_Derrumbe_superado");
        yield return GatherOfferings();
        yield return Walk(10f, 0f); yield return Walk(11.8f, 0f, true); yield return Walk(13.5f, 0f, true); yield return Walk(15f, 0f, true); yield return Walk(15f, 2f, true); yield return Walk(15.2f, 4f);
        yield return Door("N03S01"); if (SceneId != "N03S01") yield break;

        // ---------------------------------------------------------------- S01 · balcón y puente colgante
        yield return new WaitForSecondsRealtime(.6f);
        Check("Al llegar al balcón se baja el puente colgante (N3.PUENTE)", Data.events.Contains("N3.PUENTE") && FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(c => c.name.StartsWith("Puente colgante")).All(c => c.enabled));
        yield return Walk(-1f, 6f); yield return Speak();
        Check("Platicio en el balcón (N3.13)", Data.events.Contains("N3.BALCON"));
        yield return Capture("01_Balcon");
        yield return GatherOfferings();
        yield return Walk(9.6f, 6f); yield return Walk(10f, 5.8f); yield return Walk(10f, 4f); yield return Walk(10f, 2.2f); yield return Walk(10f, 0.8f); yield return Walk(10f, -0.8f); yield return Walk(10f, -2.2f); yield return Walk(10f, -4f);
        Check("Se baja por el puente colgante hasta el suelo", Player.transform.position.y < .3f);
        yield return Walk(10f, -2.2f, true); yield return Walk(10f, -0.8f, true); yield return Walk(10f, 0.8f, true); yield return Walk(10f, 2.2f, true); yield return Walk(10f, 4f, true); yield return Walk(10f, 5.8f);
        Check("Y se vuelve a subir recorriéndolo", Player.transform.position.y > 3f);
        yield return Walk(11.6f, 6f); yield return Door("N03S11"); if (SceneId != "N03S11") yield break;

        // ---------------------------------------------------------------- S11 · la puerta detrás del muro
        yield return Capture("11_Entrada");
        var cart = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).First();
        yield return Walk(-15f, -8f); yield return Walk(8f, -5.8f); yield return Walk(12.6f, -4f); yield return Walk(-8.6f, -4f, false, 14, false); // se empuja hasta que la vagoneta toca el tope
        Check("La vagoneta se empuja hasta el final de la vía", Mathf.Abs(cart.transform.position.x - cart.min) < .2f);
        yield return Walk(-8.7f, -4f, true); yield return Walk(-10f, -4f, true); yield return Walk(-11.3f, -4f, true); yield return Walk(-12.6f, -3.6f, true);
        Check("Desde la vagoneta se sube al bloque de la entrada (+2,60)", Player.transform.position.y > 2.4f);
        yield return Capture("11_Junto_al_pico");
        // 17 nov (diseñador): la pared atravesable está en la cara este de la plataforma gigante, a ras de suelo; detrás un
        // pasadizo recorre el bloque y al final se entra solo a S07.
        yield return Walk(-11.0f, -2.0f); yield return Walk(0.6f, -2.0f); yield return Walk(0.6f, 4.2f);
        Check("Delante de la pared atravesable está el pico con el trapo rojo", Player.transform.position.y < .5f);
        for (float end = Now + 10; SceneId == "N03S11" && !M01Expedition.Transitioning && Now < end;) { Keys(Key.LeftArrow); yield return null; }
        Keys(); yield return Arrive("N03S07");
        Check("La pared atravesable de la cara este lleva por el pasadizo a S07 sin pulsar nada (paso seguro, sin daño)", SceneId == "N03S07");

        // ---------------------------------------------------------------- muerte por puerta falsa con 1 de vida
        var back = FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).First(d => d.destination == "N03S11");
        yield return Walk(back.transform.position.x - .4f, back.transform.position.z); yield return Door("N03S11"); if (SceneId != "N03S11") yield break;
        yield return Walk(-15f, -4f); yield return Walk(-15f, -7.4f); SetHealth(1);
        yield return Walk(-16f, -7.4f); yield return Tap(Key.E);
        for (float end = Now + 14; SceneId != "N03S01" && Now < end;) { if (Dialogue && Dialogue.IsOpen) yield return Speak(); else yield return null; }
        yield return Arrive("N03S01");
        Check("Con 1 de vida, una puerta falsa mata: flujo de muerte a N03S01 con la vida llena", SceneId == "N03S01" && Player.Health == Player.maxHealth);
        Check("La prueba de botones sigue superada tras morir", Data.events.Contains("N3.BOTONES"));
        // Guardado y carga tras el éxito.
        string file = "Tools/PM/TestData/n3_botones.json";
        bool wrote = M01Save.TryWrite(out var err, file); bool read = M01Save.ReadFile(file, out var save, out _);
        Check("Una partida guardada después del éxito conserva N3.BOTONES y N3.PUENTE", wrote && read && save.progress.events.Contains("N3.BOTONES") && save.progress.events.Contains("N3.PUENTE"));
        if (File.Exists(file)) File.Delete(file);
        // Revisita de S06: sin escena, reja abierta, entrada libre.
        M01Expedition.Travel("N03S06", new Vector3(-14.6f, .05f, 1f)); yield return Arrival("N03S06"); yield return new WaitForSecondsRealtime(1.2f);
        trial = Trial;
        Check("Revisita: sin cinemática ni reloj, roca ausente, puerta R activa y botones encendidos", !(Dialogue && Dialogue.IsOpen) && trial.Current == M01ButtonTrial.State.Done && !trial.entryRock.activeSelf && trial.entryDoor.enabled && trial.buttons.All(b => b.Lit));
        yield return Capture("06_Revisita");
        // Final: investigación y altar.
        M01Expedition.Travel("N03S07", new Vector3(6.6f, .05f, -1f)); yield return Arrival("N03S07");
        yield return GatherOfferings();
        yield return Walk(-1.6f, 1.5f); yield return Walk(-2.6f, 3.8f, true); yield return Tap(Key.E); yield return Speak(); // 17 nov: minero en x −3,1 (lo movió el diseñador)
        Check("Investigación de N3 registrada", Data.investigated[2]);
        Note($"\nRuta N3 v4 automatizada hasta investigar: {Now - started:F1} s (incluye el fallo por tiempo, la escolta y la muerte de prueba).");
        yield return PayAndOpen(2, M01Progress.Quotas[2]);
    }
}
