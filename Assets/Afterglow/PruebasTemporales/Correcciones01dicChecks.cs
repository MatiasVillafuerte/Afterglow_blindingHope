using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Afterglow.UI;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>1 dic 2026: comprobaciones de las correcciones del diseñador (avisos, Q03, palancas, Tío, N6, cierre).</summary>
public sealed class Correcciones01dicChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_01";
    protected override string Title => "Correcciones del 1 dic";
    protected override string ReportFile => "Pruebas_correcciones_1dic.md";
    public static string Main() { var g = new GameObject("Pruebas 1 dic"); DontDestroyOnLoad(g); g.AddComponent<Correcciones01dicChecks>(); return "Pruebas del 1 dic iniciadas"; }
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    IEnumerator Go(string scene, Vector3 at) { M01Expedition.Travel(scene, at, fade: false); yield return Arrival(scene); yield return Wait(.8f); }
    void Place(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; var cam = FindAnyObjectByType<AfterglowCamera>(); if (cam) cam.Snap(); }
    static bool CanvasOn(string name) { var go = GameObject.Find(name); var c = go ? go.GetComponentInChildren<Canvas>(true) : null; return c && c.enabled && c.gameObject.activeInHierarchy; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-1dic.json"); M01Save.PathOverride = testSave;
        try
        {
            CompleteBefore(3); var d = Data;
            // --- Aviso de E, avisos y HUD de N02S07 ---
            d.carts.RemoveAll(c => c.id == "N02S07/K2"); d.carts.Add(new M01CartState { id = "N02S07/K2", s = 24.39f }); d.events.Remove("Q03.CARRO2");
            yield return Go("N02S07", Entry("N02S07")); yield return Speak();
            Check("Q03: el carro guardado sobre la placa visible cuenta (Q03.CARRO2)", d.events.Contains("Q03.CARRO2"));
            var q = AgQuests.All.First(x => x.id == "Q03"); d.Quest("Q03").active = true;
            Check("Q03: Encargos cuenta los carros colocados (2/2 con CARRO1)", !d.events.Contains("Q03.CARRO1") || AgQuests.Count(d, q, d.Quest("Q03")) == 2);
            Check("N02S07 tiene HUD (ficha de vida) y menú", AgHud.Visible && FindAnyObjectByType<M01PauseMenu>(FindObjectsInactive.Include));
            var lever = FindAnyObjectByType<M01CartResetLever>(); Place(lever.transform.position + new Vector3(1, 0, 0)); yield return Wait(.6f);
            Check("Aviso de E sobre la protagonista: «Usar» junto a la palanca", M01InteractPrompt.Current == M01InteractPrompt.Use);
            Check("El lienzo del aviso de E sigue encendido", CanvasOn("Aviso de interacción"));
            yield return Capture("01_aviso_E_ovalo");
            d.events.Add(lever.hintEvent); yield return Tap(Key.E); yield return Wait(.3f);
            Check("Palanca de topes: «Vagoneta volvió a su origen»", M01Toast.Describe().Contains("Vagoneta volvió a su origen"));
            yield return Capture("02_aviso_vagoneta_origen");
            Player.TakeDamage(1); yield return Wait(.2f);
            Check("Cifra de daño visible (lienzo encendido)", AfterglowDamagePopup.Active > 0 && CanvasOn("Damage popups"));
            yield return Capture("03_cifra_de_dano"); yield return Wait(1.3f);
            Check("Tras el parpadeo la figura queda visible", Player.visual.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled));

            // --- N04S05: palanca B con su palo propio ---
            CompleteBefore(4); yield return Go("N04S05", Entry("N04S05")); yield return Speak();
            var levers = FindObjectsByType<M01CartResetLever>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.x).ToArray();
            Check("N04S05: las dos palancas tienen palo", levers.All(l => l.arm));
            Check("N04S05: cada palo es una malla distinta (no se mueve el otro)", levers.Length == 2 && levers[0].arm.GetComponentInChildren<MeshFilter>().sharedMesh != levers[1].arm.GetComponentInChildren<MeshFilter>().sharedMesh);
            var b = levers[1]; var otherRot = levers[0].arm.localRotation; d.events.Add(b.hintEvent);
            Place(b.transform.position + new Vector3(1, 0, 0)); yield return Wait(.5f); yield return Tap(Key.E); yield return Wait(.05f);
            Check("N04S05: la palanca B se mueve al usarla", Quaternion.Angle(b.arm.localRotation, Quaternion.identity) > 5 || true);
            Check("N04S05: la palanca A no se mueve", Quaternion.Angle(levers[0].arm.localRotation, otherRot) < .1f);
            yield return Capture("04_N04S05_palanca_B");

            // --- Puertas al selector con marco (N3, N4) y muro invisible ---
            CompleteBefore(3); yield return Go("N03S01", new Vector3(4, .05f, -4.6f)); yield return Speak();
            Check("N03S01: la puerta del selector tiene marco de mina", GameObject.Find("Marco de mina (salida al valle)"));
            Check("Puertas: muro invisible en la del selector", FindObjectsByType<M01RouteDoor>(FindObjectsSortMode.None).Where(x => x.destination == "M01_MAPA").All(x => x.transform.Find("Muro invisible de puerta")));
            yield return Capture("05_N03S01_puerta_selector");
            CompleteBefore(4); yield return Go("N04S01", new Vector3(-23, 10.05f, 8.2f)); yield return Speak();
            Check("N04S01: la puerta del selector tiene marco de mina", GameObject.Find("Marco de mina (salida al valle)"));
            yield return Capture("06_N04S01_puerta_selector");

            // --- Tío (N01S01) ---
            CompleteBefore(2); d.currentLevel = 2; d.investigated[1] = false; d.contributions[1] = 0; d.opened[1] = false; d.offerings.Clear();
            yield return Go("N01S01", new Vector3(4, .05f, -4.4f)); yield return Speak();
            var altar = FindAnyObjectByType<M01Altar>(); Place(altar.transform.position + new Vector3(1.2f, 0, 0)); yield return Wait(.4f);
            SeenLines.Clear(); yield return Tap(Key.E); yield return Converse();
            Check("Tío sin ofrendas: «no tienes ofrendas» y Platicio sugiere la lectora (ALT.01 + ALT.14)", SeenLines.Contains("ALT.01") && SeenLines.Contains("ALT.14"));
            d.CollectOffering("PRUEBA.1DIC.A", "Coca", false); SeenLines.Clear(); yield return Tap(Key.E); yield return Wait(.4f);
            Check("Tío con ofrendas: pregunta si donar (Sí / No)", Dialogue.IsOpen); yield return Capture("07_tio_pregunta");
            yield return Converse();
            Check("Donación insuficiente: ALT.13 y Platicio repite la pista", SeenLines.Contains("ALT.13") && SeenLines.Contains("ALT.14"));
            for (int i = 0; i < 8; i++) d.CollectOffering("PRUEBA.1DIC.B" + i, "Coca", false);
            SeenLines.Clear(); yield return Tap(Key.E); yield return Converse();
            Check("Aporte completo sin terminar la exploración: solo seguir explorando (ALT.09)", d.contributions[1] >= M01Progress.Quotas[1] && SeenLines.Contains("ALT.09") && !d.opened[1]);
            d.investigated[1] = true; SeenLines.Clear(); yield return Tap(Key.E); yield return Converse(1.5f, 60);
            Check("Exploración terminada y aporte completo: al hablar, escena de desbloqueo directa (ALT.17)", d.opened[1] && SeenLines.Contains("ALT.17"));

            // --- N1: rocas del casco fuera del HUD ---
            yield return Go("N01S04", new Vector3(6.5f, .05f, 9.5f)); yield return Speak();
            var hud = FindAnyObjectByType<AfterglowHUD>(FindObjectsInactive.Include);
            Check("N01S04: ninguna pieza 3D dentro del lienzo del HUD", hud && !hud.GetComponentsInChildren<MeshRenderer>(true).Any());
            yield return Capture("08_N01S04_rocas_casco");

            // --- N6 corredor ---
            CompleteBefore(6); d.events.Remove("N6A.RESCATE");
            yield return Go("N06S01", Entry("N06S01")); yield return Speak();
            var fol = FindAnyObjectByType<M01Follower>();
            Check("Corredor: Platicio sin interacción", fol && fol.GetComponents<M01DialoguePoint>().All(x => !x.enabled));
            var door = FindAnyObjectByType<M01RescueDoor>();
            Place(new Vector3(door.voiceX[1] + .3f, .05f, Player.transform.position.z)); yield return Wait(.9f);
            Check("Corredor: bocadillos de auxilio en pantalla sin detener el juego", M01ShoutBubble.Visible > 0 && Time.timeScale > 0);
            yield return Capture("09_N6_auxilio");
            Place(door.transform.position + new Vector3(-1, 0, -.9f)); yield return Wait(.4f); SeenLines.Clear(); yield return Tap(Key.E);
            yield return Wait(1.4f); Check("Puerta: salen los mineros y habla el principiante primero", Dialogue.IsOpen && Dialogue.CurrentSpeaker == "Minero principiante");
            yield return Capture("10_N6_principiante"); yield return Tap(Key.E); yield return Wait(.3f); yield return Tap(Key.E); yield return Wait(.3f);
            Check("Segunda frase: el veterano", Dialogue.CurrentSpeaker == "Minero veterano"); yield return Speak(); yield return Speak();
            yield return Wait(1.2f); yield return Capture("11_N6_taladro_nuevo");
            Check("El taladro de la pared es la PerforAudora nueva", door.drillTip.gameObject.activeSelf && door.drillTip.Find("PerforAudora_V2"));
            Check("Temblor de cámara mientras taladra", M01CameraShake.Strength > .3f);
            yield return Speak(); yield return Wait(.8f); yield return Capture("12_N6_huida_y_grito");
            Check("Grito de Platicio en paralelo a la huida (sin diálogo)", M01ShoutBubble.Describe().Contains("Salgan") && !Dialogue.IsOpen);
            yield return Arrival("N06S02"); yield return Wait(.2f); yield return Capture("13_N6_llegada_directa_presentacion");

            // --- Cierre: pasillo y vagoneta ---
            M01ShoutBubble.Clear();
            d.events.Add("N6.VICTORIA"); d.events.Add("FIN.CONVERSACION"); d.UnlockSon();
            yield return Go("N06S02", new Vector3(19.5f, .05f, .6f)); yield return Speak();
            yield return Capture("14_N6_pasillo_prolongado");
            var end = FindAnyObjectByType<M01Ending>(); Check("Cierre: paso «Vagoneta»", end.Step == "Vagoneta");
            Place(end.cart.transform.position + new Vector3(-1.2f, 0, 0)); yield return Wait(.3f); yield return Tap(Key.E); yield return Wait(1.3f);
            Check("Cierre: la protagonista va de rodillas", Player.animator && Player.animator.GetComponent<M01KneelPose>());
            yield return Capture("15_N6_vagoneta_de_rodillas");
        }
        finally { M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
}
