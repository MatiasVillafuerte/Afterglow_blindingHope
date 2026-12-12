using System.Collections;
using System.Linq;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 25 nov (tercera revisión del diseñador): en N04S05, tras dejar el carro A en la placa y morir, la palanca «Tope A» lo
/// devuelve a su inicio y se puede volver a llevar a la placa; Lighmet con más alcance y persecución. No guarda la partida.
/// </summary>
public sealed class Correcciones2511cChecks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_2026_11_25";
    protected override string Title => "Correcciones del 25 nov (tercera revisión) en Play Mode";
    protected override string ReportFile => "Pruebas_tercera_revision.md";
    public static string Main() { var g = new GameObject("Correcciones 25 nov c"); DontDestroyOnLoad(g); g.AddComponent<Correcciones2511cChecks>(); return "Pruebas del 25 nov (c) iniciadas"; }

    static Vector3 Entry(string room) => M01LevelEntrances.Entries.TryGetValue(room, out var e) ? e : M01Expedition.SectionEntrance(room);
    IEnumerator Go(string room) { M01Expedition.Travel(room, Entry(room), fade: false); yield return Arrival(room); yield return Settle(1.2f); yield return Speak(); }
    IEnumerator Settle(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }
    void Teleport(Vector3 p) { var cc = Player.GetComponent<CharacterController>(); cc.enabled = false; Player.transform.position = p; cc.enabled = true; Physics.SyncTransforms(); }
    static M01RailCart CartA => FindObjectsByType<M01RailCart>().FirstOrDefault(c => c.cartId == "A");
    static readonly System.Reflection.MethodInfo SetS = typeof(M01RailCart).GetMethod("SetS", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    IEnumerator PushOntoPlate()
    {
        var cart = CartA; var sw = FindAnyObjectByType<M01RailSwitch>(); sw.branchB = true; cart.BuildPath(true);
        SetS.Invoke(cart, new object[] { cart.max - 1.6f }); Physics.SyncTransforms();
        var back = cart.transform.position + (cart.transform.position - cart.platePoint).normalized * 1.15f; back.y = cart.transform.position.y + .05f;
        Teleport(back); yield return Settle(.5f);
        var to = cart.platePoint - cart.transform.position; to.y = 0;
        Key k = Mathf.Abs(to.x) > Mathf.Abs(to.z) ? (to.x > 0 ? Key.RightArrow : Key.LeftArrow) : (to.z > 0 ? Key.UpArrow : Key.DownArrow);
        Keys(k); float end = Now + 4; while (!cart.Latched && Now < end) yield return null; yield return Settle(.3f); Keys();
    }

    protected override IEnumerator Route()
    {
        CompleteBefore(4);
        var d = Data;
        foreach (var e in new[] { "ROCA.N04S05.0", "ROCA.N04S05.1", "ROCA.N04S05.2" }) if (!d.events.Contains(e)) d.events.Add(e);
        d.events.Remove("N4.S05.PLACA"); d.carts?.RemoveAll(c => c.id.StartsWith("N04S05/"));

        // ---------------- Carro A en la placa, como en la partida del diseñador
        yield return Go("N04S05");
        yield return PushOntoPlate();
        Check("N04S05: el carro A queda enganchado en la placa y registra N4.S05.PLACA", CartA.Latched && d.events.Contains("N4.S05.PLACA"));

        // ---------------- Muerte y vuelta a la sala
        yield return Settle(1.3f); for (int i = 0; i < 20 && !Player.Dead; i++) { Player.TakeDamage(999); yield return Settle(.3f); }
        float end = Now + 20; while ((SceneId == "N04S05" || M01Expedition.Transitioning) && Now < end) { yield return Tap(Key.E); yield return Settle(.4f); }
        yield return Settle(1.5f); yield return Speak();
        Check($"Muerte: vuelve a la entrada del nivel ({SceneId})", SceneId == "N04S01");
        yield return Go("N04S05");
        Check("Al volver tras morir, el carro A sigue en la placa (enganchado)", CartA.Latched && CartA.OnPlate);
        var cage = FindObjectsByType<M01Gate>().FirstOrDefault(g => g.eventId == "N4.S05.PLACA");
        Check("La reja del carro B sigue abierta", cage && cage.Open);

        // ---------------- Palanca «Tope A»
        var lever = FindObjectsByType<M01CartResetLever>().First(l => l.carts.Any(c => c && c.cartId == "A"));
        Teleport(lever.transform.position + Vector3.right * .8f + Vector3.up * .05f); yield return Settle(.5f);
        yield return Tap(Key.E); yield return Settle(.8f);
        Check($"La palanca devuelve el carro A a su inicio aunque estuviera en la placa (s = {CartA.S:F2})", !CartA.Latched && CartA.S <= CartA.min + .05f);
        yield return Capture("13_N04S05_carro_A_devuelto");

        // ---------------- Cambiar de sala y volver: el carro sigue en el inicio
        yield return Go("N04S04"); yield return Go("N04S05");
        Check($"Al volver a la sala el carro sigue en su inicio, no en la placa (s = {CartA.S:F2})", !CartA.Latched && CartA.S <= CartA.min + .05f);

        // ---------------- Otra vez a la placa
        yield return PushOntoPlate();
        cage = FindObjectsByType<M01Gate>().FirstOrDefault(g => g.eventId == "N4.S05.PLACA");
        Check($"Se vuelve a dejar en la placa: enganchado (s = {CartA.S:F2} de {CartA.max:F2}) y con la reja abierta", CartA.Latched && d.events.Contains("N4.S05.PLACA") && cage && cage.Open);
        yield return Capture("14_N04S05_carro_A_otra_vez_en_la_placa");

        // ---------------- Lighmet: alcance de 11 m y persecución
        yield return Go("N04S03");
        // En la isla de inicio, a ≈ 9 m del Lighmet 0 (que flota sobre el vacío al norte).
        Teleport(new Vector3(-33.5f, .05f, -7f)); yield return Settle(.3f);
        var lm = FindObjectsByType<M01Lighmet>().OrderBy(l => Vector3.Distance(l.transform.position, Player.transform.position)).First();
        Check($"Lighmet: alcance {lm.detect} m (antes 7)", lm.detect >= 10.9f);
        var flatDir = Player.transform.position - lm.transform.position; flatDir.y = 0;
        float startDist = flatDir.magnitude; int shots = lm.Shots; var startPos = lm.transform.position;
        float maxSpeed = 0; var prev = lm.transform.position; float minDist = 99;
        end = Now + 8;
        while (Now < end && !Player.Dead)
        {
            yield return null;
            var f = Player.transform.position - lm.transform.position; f.y = 0; minDist = Mathf.Min(minDist, f.magnitude);
            if (Time.deltaTime > 0) maxSpeed = Mathf.Max(maxSpeed, Vector3.Distance(prev, lm.transform.position) / Time.deltaTime); prev = lm.transform.position;
        }
        Note($"- Lighmet {lm.name}: distancia inicial {startDist:F1} m, mínima {minDist:F1} m, se movió {Vector3.Distance(startPos, lm.transform.position):F1} m, velocidad máx. {maxSpeed:F2} m/s, disparos {lm.Shots - shots}");
        Check("Lighmet: persigue a la protagonista cuando la ve (se acerca)", minDist < startDist - .5f || startDist <= lm.keepDistance + .3f);
        Check("Lighmet: dispara dentro de su alcance", lm.Shots > shots);
        Check("Lighmet: no se pega a la protagonista (≥ 2,5 m)", minDist >= 2.5f);
        yield return Capture("15_N04S03_lighmet_persigue");
    }
}
