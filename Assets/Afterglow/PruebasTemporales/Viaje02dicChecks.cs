using System.Collections;
using System.IO;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using Afterglow.M02;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2 dic 2026: viaje entre mundos y llegada jugable al Mundo 2 (sustituye a «Continuará»). Cierre real de N06S02 (subir a la
/// vagoneta con E) → viaje completo con capturas → llegada, diálogo, control; omitir con Espacio; carga de una partida antigua
/// con FIN.VIAJE (migración) y de una guardada en la cueva; sin recompensas duplicadas. Archivo de prueba (M01Save.PathOverride).
/// </summary>
public sealed class Viaje02dicChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_12_02";
    protected override string Title => "Viaje a las cataratas y llegada al Mundo 2";
    protected override string ReportFile => "Pruebas_viaje.md";
    public static string Main() { Directory.CreateDirectory("Docs/Implementacion/Correcciones_2026_12_02"); var g = new GameObject("Pruebas del viaje"); DontDestroyOnLoad(g); g.AddComponent<Viaje02dicChecks>(); return "Pruebas del viaje iniciadas"; }
    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    void Place(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; var cam = FindAnyObjectByType<AfterglowCamera>(); if (cam) cam.Snap(); }
    M02Llegada Llegada => FindAnyObjectByType<M02Llegada>();
    string Huella(M01Progress d) => $"EXP {d.experience} · nivel de equipo {d.teamLevel} · dinero {d.money} · gemas {d.historicGems} · eventos {d.events.Count(e => !e.StartsWith("M02.") && e != "FIN.VIAJE")} · pieza {d.events.Contains("KEY.PIEZA")}";
    IEnumerator HastaEstado(string estado, float max) { float end = Now + max; while (Now < end && (!Llegada || Llegada.Estado != estado)) yield return null; }

    protected override IEnumerator Route()
    {
        string testSave = Path.Combine(Application.temporaryCachePath, "afterglow-prueba-viaje.json"); M01Save.PathOverride = testSave;
        try
        {
            CompleteBefore(6); var d = Data; d.events.Add("N6.VICTORIA"); d.events.Add("FIN.CONVERSACION"); d.UnlockSon(); if (!d.events.Contains("KEY.PIEZA")) d.events.Add("KEY.PIEZA");
            d.events.RemoveAll(e => e == "FIN.VIAJE" || e.StartsWith("M02."));
            // --- 1. Cierre real: subir a la vagoneta en N06S02 ---
            M01Expedition.Travel("N06S02", new Vector3(19.5f, .05f, .6f), fade: false); yield return Arrival("N06S02"); yield return Speak();
            var end = FindAnyObjectByType<M01Ending>(); Check("N06S02: el cierre está en el paso «Vagoneta»", end.Step == "Vagoneta");
            string antes = Huella(d);
            Place(end.cart.transform.position + new Vector3(-1.2f, 0, 0)); yield return Wait(.3f); yield return Tap(Key.E);
            float tEnd = Now + 15; while (SceneId != M02Llegada.Escena && Now < tEnd) yield return null;
            Check("Subir a la vagoneta lleva al Mundo 2 (M02_LLEGADA), no a «Continuará»", SceneId == M02Llegada.Escena && !GameObject.Find("Continuará"));
            yield return Wait(.3f);
            Check("Empieza el viaje (sin control)", Llegada && Llegada.Estado == "Viaje" && Player.GetComponent<M01PlayerRules>().scriptedControl);
            var capas = FindAnyObjectByType<M02CapasViaje>(); Check($"Capas del viaje unidas a la cámara ({(capas ? capas.Piezas : 0)} piezas)", capas && capas.transform.parent == Camera.main.transform && capas.Piezas > 50);
            Check("Bolivianita y Platicio van de rodillas en la vagoneta", Player.animator && Player.animator.GetComponent<M01KneelPose>() && Llegada.Companero && Llegada.Companero.GetComponentInChildren<M01KneelPose>());
            float[] fotos = { 3, 9, 13.5f, 17, 23, 29, 33.5f, 37 }; int f = 0; float t0 = Now;
            while (Llegada.Estado == "Viaje" && Now - t0 < 60) { if (f < fotos.Length && Llegada.T >= fotos[f]) { StartCoroutine(Capture($"Viaje_{fotos[f]:0.#}s".Replace(',', '_'))); f++; } yield return null; }
            float dur = Now - t0; Check($"El recorrido dura entre 30 y 45 s ({dur:F1} s hasta la llegada)", dur >= 30 && dur <= 46);
            Check("Al llegar se quitan las capas del viaje", !FindAnyObjectByType<M02CapasViaje>());
            yield return HastaEstado("Diálogo", 10); yield return Wait(.5f);
            Check("Llegada: la vagoneta parada junto al tope", Llegada.vagoneta && Mathf.Abs(Llegada.vagoneta.position.x - Llegada.paradaVagoneta.position.x) < .01f);
            Check("Llegada: diálogo VIA.01 de Platicio", Dialogue && Dialogue.IsOpen && Dialogue.CurrentId == "VIA.01");
            yield return Capture("Llegada_dialogo");
            yield return Speak(); yield return HastaEstado("Exploración", 5); yield return Wait(.4f);
            Check("Tras el diálogo vuelve el control (cámara de exploración)", Llegada.Estado == "Exploración" && !Player.GetComponent<M01PlayerRules>().scriptedControl && FindAnyObjectByType<AfterglowCamera>().enabled);
            Check("Eventos: FIN.VIAJE, M02.LLEGADA y M02.LLEGADA_DIALOGO", d.events.Contains("FIN.VIAJE") && d.events.Contains(M02Llegada.EventoLlegada) && d.events.Contains(M02Llegada.EventoDialogo));
            Check($"Sin recompensas duplicadas ({Huella(d)})", Huella(d) == antes);
            float x0 = Player.transform.position.x; Keys(Key.RightArrow); yield return Wait(1f); Keys(); yield return Wait(.3f);
            Check($"El jugador camina por el andén ({x0:F1} → {Player.transform.position.x:F1})", Player.transform.position.x > x0 + .8f && Player.transform.position.y > -.2f);
            yield return Capture("Llegada_control_devuelto");
            Keys(Key.LeftArrow); yield return Wait(4f); Keys(); yield return Wait(.3f);
            Check($"El túnel de entrada tiene límite (x {Player.transform.position.x:F1} ≥ -3,4)", Player.transform.position.x > -3.4f);

            // --- 2. Guardar en la cueva y cargar: exploración directa, sin repetir viaje ni diálogo ---
            var save = new M01SaveFile { scene = M01Expedition.ScenePath(M02Llegada.Escena), position = Player.transform.position, facing = Vector3.right, progress = d };
            Check("Guardar en la cueva", M01Save.WriteFile(save, testSave, out var err)); if (err != null) Note("  · error: " + err);
            Check("Título: «Mundo 2 · Cueva de llegada» y mundo 2", Afterglow.UI.AgTitle.PlaceOf(save.scene) == "Mundo 2 · Cueva de llegada" && Afterglow.UI.AgTitle.WorldOf(save.scene) == 2);
            M01Save.Continue(out err, testSave); yield return Wait(1.5f); yield return Arrival(M02Llegada.Escena); yield return Wait(.5f);
            Check("Cargar en la cueva: exploración directa, sin viaje ni diálogo", Llegada.Estado == "Exploración" && !(Dialogue && Dialogue.IsOpen) && !FindAnyObjectByType<M02CapasViaje>());

            // --- 3. Migración: partida antigua guardada en N06S02 con FIN.VIAJE (antes mostraba «Continuará») ---
            d.events.RemoveAll(e => e.StartsWith("M02."));
            var vieja = new M01SaveFile { scene = M01Expedition.ScenePath("N06S02"), position = new Vector3(19.5f, .05f, .6f), facing = Vector3.right, progress = d };
            M01Save.WriteFile(vieja, testSave, out err); string antes2 = Huella(d);
            M01Save.Continue(out err, testSave); tEnd = Now + 10; while (SceneId != "N06S02" && Now < tEnd) yield return null; Check("Migración: la partida antigua abre N06S02", SceneId == "N06S02");
            tEnd = Now + 15; while (SceneId != M02Llegada.Escena && Now < tEnd) yield return null; yield return Wait(.3f);
            Check("Migración: la partida antigua con FIN.VIAJE continúa en la llegada (sin «Continuará» ni viaje)", SceneId == M02Llegada.Escena && Llegada && Llegada.Estado != "Viaje" && !GameObject.Find("Continuará"));
            yield return HastaEstado("Diálogo", 8); yield return Speak(); yield return HastaEstado("Exploración", 5);
            Check($"Migración: sin recompensas duplicadas ({Huella(Data)})", Huella(Data) == antes2);

            // --- 4. Omitir el viaje con Espacio ---
            Data.events.RemoveAll(e => e.StartsWith("M02.")); M02Llegada.DesdeViaje = true;
            M01Expedition.Travel(M02Llegada.Escena, M02Llegada.Anden, fade: false); yield return Arrival(M02Llegada.Escena);
            yield return Wait(2.5f); Check("Viaje en curso antes de omitir", Llegada.Estado == "Viaje");
            yield return Tap(Key.Space); yield return HastaEstado("Diálogo", 6);
            Check("Espacio omite el viaje y desembarca igual (diálogo de llegada)", Llegada.Omitido && Llegada.Estado == "Diálogo" && Data.events.Contains(M02Llegada.EventoLlegada));
            yield return Speak(); yield return HastaEstado("Exploración", 5);
            Check("Tras omitir, control devuelto en el andén", Llegada.Estado == "Exploración" && Mathf.Abs(Player.transform.position.x - M02Llegada.Anden.x) < 2.5f);
        }
        finally { M01Save.PathOverride = null; if (File.Exists(testSave)) File.Delete(testSave); }
    }
}
