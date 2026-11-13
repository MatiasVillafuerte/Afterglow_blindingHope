using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;

/// <summary>12–13 nov (N2 v3): capturas de cada cámara y de los puntos corregidos (puertas, rejas, rocas, minero, bocadillo).</summary>
public sealed class N2Inspect : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Niveles/N2_Evidencias/v3_inspeccion";
    protected override string Title => "N2 v3 · inspección visual";
    public static string Main() { var g = new GameObject("N2 inspect"); DontDestroyOnLoad(g); g.AddComponent<N2Inspect>(); return "Inspección N2 iniciada"; }
    IEnumerator At(string id, Vector3 p, string name)
    {
        M01Expedition.Travel(id, p, false, false, true); yield return Arrival(id);
        for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { if (Dialogue && Dialogue.IsOpen) yield return Speak(); yield return null; }
        yield return Capture(name);
    }
    protected override IEnumerator Route()
    {
        CompleteBefore(2); Data.currentLevel = 2; Data.expeditionActive = true; Data.events.Add("N2.INTRO");
        yield return At("N02S01", new Vector3(3, .05f, 2.5f), "01_N02S01_puertas_de_fondo_X1_G1");
        yield return At("N02S01", new Vector3(-12.5f, 1.35f, 4.6f), "02_N02S01_puerta_lateral_B1");
        yield return At("N02S04", M01LevelEntrances.Entries["N02S04"], "03_N02S04_puerta_de_fondo_B2");
        yield return At("N02S02", new Vector3(-10, .05f, -2.5f), "04_N02S02_deposito_con_reja");
        yield return At("N02S03", new Vector3(-6, .7f, 2.4f), "05_N02S03_puerta_E1_sin_pared_falsa");
        yield return At("N02S07", new Vector3(6, .05f, -1.5f), "06_N02S07_deposito_con_reja");
        yield return At("N02S05", new Vector3(4.5f, .05f, -1), "07_N02S05_cuatro_rocas_G2");
        yield return At("N02S05", new Vector3(-3, .05f, 1.5f), "08_N02S05_minero_y_X2");
        // 13 nov: N1 con marcos en las puertas del frente, puerta de N01S06 adelantada, bocadillo del altar y sin carteles.
        yield return At("N01S01", new Vector3(-1, .05f, -5.4f), "11_N01S01_sendero_al_mapa");
        Check($"Sin carteles flotantes ({M01WorldLabels.Hidden} ocultos)", FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None).All(t => !t.enabled || t.GetComponentInParent<Canvas>()));
        yield return At("N01S02", new Vector3(-7, .05f, -5.6f), "12_N01S02_entrada_de_la_mina");
        yield return At("N01S06", new Vector3(11.5f, .05f, 1.5f), "13_N01S06_puerta_adelantada");
        yield return At("N01S01", new Vector3(2.8f, .05f, -4.4f), "14_N01S01_altar");
        yield return Tap(UnityEngine.InputSystem.Key.E); yield return new WaitForSecondsRealtime(1.2f); yield return Capture("14_N01S01_altar");
        for (int i = 0; i < 6 && Dialogue && Dialogue.IsOpen; i++) { yield return Tap(UnityEngine.InputSystem.Key.DownArrow); yield return Tap(UnityEngine.InputSystem.Key.E); }
        // Bocadillo compacto de 3 líneas.
        yield return At("N02S03", new Vector3(-11.5f, .7f, 1.7f), "09_N02S03_bocadillo");
        Dialogue.Begin(new[] { "CH2.02" }); yield return new WaitForSecondsRealtime(1.5f); yield return Capture("09_N02S03_bocadillo"); yield return Speak();
    }
}
