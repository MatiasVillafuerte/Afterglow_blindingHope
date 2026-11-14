using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using Afterglow;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pruebas de la fase 1 de «Errores a corregir» (10 nov): E01 teléfono, E03 salida del final, E04 aporte oculto y
/// lectora de coca, E18 cuerpos sólidos, E19 Platicio al entrar, E20 curativos de la tienda, E21 ayuda de Platicio,
/// E27 encargos sin repetición y rocas previas, E34 sin línea guía. Arrancar en Play Mode desde M01_MAPA.
/// Ayudas declaradas: fixture de N1 completado, vida fijada a 3 y viajes directos a la sala final y al pueblo.
/// </summary>
public sealed class M01Fase1Checks : M01RouteRunner
{
    protected override string Evidence => "Docs/Implementacion/Correcciones_10nov";
    protected override string Title => "Fase 1 de las correcciones del 10 de noviembre";
    public static string Main() { var g = new GameObject("Fase 1 checks"); DontDestroyOnLoad(g); g.AddComponent<M01Fase1Checks>(); return "Fase 1 iniciada"; }

    void SetHealth(int hp) { Data.Active.health = hp; Player.SynchronizeWorldOneState(); }
    static readonly Regex Ratio = new Regex(@"\d+\s*/\s*\d+");

    protected override IEnumerator Route()
    {
        System.IO.Directory.CreateDirectory(Evidence);
        CompleteBefore(2);
        Note("Ayudas: fixture con N1 completado; vida fijada con `Active.health`; `M01Expedition.Travel` a N02S05 y al pueblo para aislar la salida del final y la lectora.");

        // E34 y E04 en el selector.
        var presentation = FindAnyObjectByType<M01MapPresentation>();
        yield return new WaitForSecondsRealtime(.6f);
        var map = FindAnyObjectByType<M01RouteMap>(); if (map && !map.IsOpen) map.Open();
        yield return new WaitForSecondsRealtime(.5f);
        presentation = FindAnyObjectByType<M01MapPresentation>();
        var lines = presentation ? presentation.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(i => i.name.StartsWith("Tramo ")).ToArray() : new UnityEngine.UI.Image[0];
        Check($"Selector sin línea guía visible (E34): {lines.Count(i => i.enabled)} de {lines.Length} tramos visibles", lines.All(i => !i.enabled));
        var texts = FindObjectsByType<TMPro.TMP_Text>().Where(t => t.isActiveAndEnabled).Select(t => t.text).ToArray();
        Check("Selector sin cantidades de aporte (E04)", !texts.Any(t => t.Contains("Aporte") && Ratio.IsMatch(t)));
        yield return Capture("01_Selector_sin_linea");

        // E19: Platicio habla al entrar en N02S01 sin que el jugador se mueva.
        yield return EnterFromMap(2); if (SceneId != "N02S01") yield break;
        float waited = 0; while (!(Dialogue && Dialogue.IsOpen) && waited < 3) { waited += Time.unscaledDeltaTime; yield return null; }
        Check($"Platicio da las instrucciones al entrar, sin moverse (E19): {Dialogue.CurrentId} a {waited:F1} s", Dialogue.IsOpen && Dialogue.CurrentId == "N2.01");
        yield return Capture("02_Platicio_al_entrar");
        yield return Converse();
        Check("La barra de datos no muestra el aporte (E04)", !FindObjectsByType<TMPro.TMP_Text>().Any(t => t.isActiveAndEnabled && t.text.Contains("Aporte")));

        // E18: cuerpo sólido.
        var platicio = FindObjectsByType<M01StoryPoint>().FirstOrDefault(s => !string.IsNullOrEmpty(s.giftLevel));
        Check("Platicio tiene cuerpo sólido y Rigidbody cinemático (E18)", platicio && platicio.GetComponent<BoxCollider>() && platicio.GetComponent<Rigidbody>() && platicio.GetComponent<Rigidbody>().isKinematic);
        if (platicio)
        {
            var target = platicio.transform.position; yield return Walk(target.x - 1.6f, target.z, false, 5);
            // Empuja contra Platicio: la cápsula del jugador (0,33) y la suya no deben solaparse; rodearlo es válido.
            float closest = 99; Keys(Key.RightArrow);
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime) { var d = Player.transform.position - target; d.y = 0; closest = Mathf.Min(closest, d.magnitude); yield return null; }
            Keys();
            float limit = Player.GetComponent<CharacterController>().radius + platicio.GetComponent<BoxCollider>().size.x * .5f - .08f;
            Check($"El jugador no atraviesa ni se sube a Platicio: distancia mínima {closest:F2} m (límite {limit:F2}), altura {Player.transform.position.y:F2}", closest >= limit && Player.transform.position.y < .2f);
        }

        // E21 (revisado el 13 nov): con 3 de vida o menos, Platicio da un curativo solo al hablarle, una vez por nivel,
        // con su línea («Ten un Núcleo por si te sirve») y el aviso «Conseguiste» al terminar la conversación.
        int cores = Data.restorers, frags = Data.fragments;
        SetHealth(3); SeenLines.Clear();
        for (float until = Now + 2.5f; Now < until && !(Dialogue && Dialogue.IsOpen);) yield return null;
        Check("Sin hablarle, Platicio no da nada aunque la vida sea baja", !(Dialogue && Dialogue.IsOpen) && Data.restorers == cores && M01PlaticioAid.Given(Data, 2) == 0);
        if (platicio) { var pp = platicio.transform.position; yield return Walk(pp.x - 1.3f, pp.z, false, 5); }
        yield return Tap(Key.E); yield return WaitTyped();
        bool toastDuring = M01Toast.Describe().Contains("Conseguiste");
        yield return Converse(); yield return new WaitForSecondsRealtime(.3f);
        // 14 nov: el aviso sale cuando el panel del diálogo termina de desvanecerse; esperar hasta 1,5 s en vez de mirar en un instante fijo.
        for (float until = Now + 1.5f; Now < until && !M01Toast.Describe().Contains("Núcleo");) yield return null;
        Check($"Al hablarle: Núcleo {cores} → {Data.restorers} con N0X.CUR1 · aviso tras la conversación ({M01Toast.Describe()}) · pendientes {M01Toast.Pending} · diálogo {(Dialogue && Dialogue.IsOpen ? Dialogue.CurrentId : "-")} · celebración {M01KeyItemCelebration.Playing} · antes {(toastDuring ? "sí" : "no")} · vistas {string.Join(",", SeenLines)}", Data.restorers == cores + 1 && SeenLines.Contains("N0X.CUR1") && !toastDuring && M01Toast.Describe().Contains("Núcleo"));
        SeenLines.Clear(); yield return Tap(Key.E); yield return WaitTyped(); yield return Converse();
        Check($"Una sola ayuda por nivel: la segunda vez dice su frase normal (visto: {string.Join(" ", SeenLines)})", Data.restorers == cores + 1 && Data.fragments == frags && M01PlaticioAid.Given(Data, 2) == 1 && !SeenLines.Contains("N0X.CUR2"));
        SetHealth(Data.Active.maxHealth);

        // E20: un curativo del suelo va al inventario y no cura al instante.
        frags = Data.fragments; int hp = Player.Health;
        var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(drop.GetComponent<Collider>()); drop.transform.position = Player.transform.position + Vector3.up * .35f;
        var loot = drop.AddComponent<M01Loot>(); loot.kind = M01LootKind.Fragment; loot.persistent = true;
        for (float until = Now + 1.5f; drop && Now < until;) yield return null; // el botín se recoge tras 0,6 s (11 nov)
        Check($"Fragmento recogido al inventario: {frags} → {Data.fragments}, vida sin cambio", Data.fragments == frags + 1 && Player.Health == hp && !drop);

        // E01: el teléfono vuelve al inicio del nivel actual.
        yield return Walk(-4, -1, false, 6);
        yield return Tap(Key.T); yield return Speak();
        yield return Arrival("N02S01");
        var entry = M01LevelEntrances.Entries["N02S01"];
        Check($"Teléfono: inicio de N2 en {Player.transform.position:F1}", SceneId == "N02S01" && Vector3.Distance(Player.transform.position, entry) < 1.2f);

        // E03: salida del final cerrada sin aporte; el minero dice N0X.FIN tras el pago y la puerta lleva al selector.
                M01Expedition.Travel("N02S05", new Vector3(0f, 2f, 7.8f), fade: true); /* 12 nov: cornisa final de N2 v3 */ yield return Arrival("N02S05"); if (SceneId != "N02S05") yield break;
        var door = FindObjectsByType<M01RouteDoor>().FirstOrDefault(d => d.requiredOpening == 1);
        Check("Salida del final de N2 presente", door);
        var nearDoor = door.transform.position; yield return Walk(nearDoor.x - .2f, nearDoor.z - .5f, false, 5);
        yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.4f);
        Check("Sin aporte, la salida está cerrada", SceneId == "N02S05" && Dialogue.IsOpen);
        yield return Converse();
        var miner = FindAnyObjectByType<M01Investigation>();
        Data.investigated[1] = true; Data.contributions[1] = M01Progress.Quotas[1]; Data.opened[1] = true;
        Note("Fixture: aporte de N2 marcado como pagado para probar la salida.");
        yield return Walk(-3.6f, 7.6f, false, 5); // 13 nov: minero sobre las gradas, lejos de X2
        SeenLines.Clear(); yield return Tap(Key.E); yield return Converse();
        Check("El minero del final dice que ya se desbloqueó (N0X.FIN)", SeenLines.Contains("N0X.FIN"));
        yield return Capture("03_Salida_del_final");
        yield return Walk(door.transform.position.x, door.transform.position.z - .3f, false, 5);
        yield return Tap(Key.E); yield return Arrival("M01_MAPA");
        Check("La puerta del final lleva al selector", SceneId == "M01_MAPA");

        // E04: la lectora de coca revela la cuota del tramo actual.
        Data.currentLevel = 3; Data.contributions[2] = 2; Data.money = 25;
        map = FindAnyObjectByType<M01RouteMap>(); if (map && map.IsOpen) map.Close();
        M01Expedition.Travel("M01_PUEBLO", new Vector3(19, .05f, -.3f), fade: true); yield return Arrival("M01_PUEBLO"); if (SceneId != "M01_PUEBLO") yield break;
        var reader = FindObjectsByType<M01ServiceNPC>().FirstOrDefault(n => n.service == M01Service.Reader);
        yield return Walk(reader.transform.position.x, reader.transform.position.z - 1.3f, false, 6);
        yield return Tap(Key.E); yield return WaitTyped(); yield return Tap(Key.E); yield return WaitTyped();
        yield return Tap(Key.DownArrow); yield return Tap(Key.DownArrow); yield return Tap(Key.E); yield return WaitTyped();
        yield return Tap(Key.DownArrow); yield return Tap(Key.E); yield return WaitTyped();
        string reading = Dialogue.IsOpen ? Dialogue.body.text : "";
        Check($"Lectora: «{reading}» · dinero {Data.money}", reading.Contains("pide " + M01Progress.Quotas[2]) && reading.Contains("diste 2") && reading.Contains("faltan " + (M01Progress.Quotas[2] - 2)) && Data.money == 15);
        yield return Capture("04_Lectora_de_coca");
        yield return Converse();

        // E25: la marca del equipo (N03S03) habla solo la primera vez y no se repite con E.
        Data.currentLevel = 3; Data.events.Remove("N3.CONFIRM1"); Data.expeditionActive = true;
        M01Expedition.Travel("N03S03", new Vector3(3.6f, 1.35f, 4.4f), fade: true); yield return Arrival("N03S03"); // N3 v4: junto a la marca de la terraza
        if (SceneId == "N03S03")
        {
            var mark = FindObjectsByType<M01StoryPoint>().FirstOrDefault(sp => sp.eventId == "N3.CONFIRM1");
            Check("La marca oculta no tiene punto de conversación repetible", mark && !mark.GetComponent<M01DialoguePoint>());
            SeenLines.Clear(); for (float until = Now + 4; !(Dialogue && Dialogue.IsOpen) && Now < until;) yield return null;
            yield return Converse();
            Check("Primera vez: la marca dice N3.07", SeenLines.Contains("N3.07") && Data.events.Contains("N3.CONFIRM1"));
            SeenLines.Clear(); yield return Tap(Key.E); yield return new WaitForSecondsRealtime(.5f); yield return Converse();
            for (float until = Now + 2; Now < until;) yield return null;
            Check("Después la marca queda solo como algo visual (sin N3.07 al pulsar E ni al quedarse cerca)", !SeenLines.Contains("N3.07"));
        }

        // E27: rocas del encargo cuentan antes de aceptarlo; un encargo pagado no se reinicia.
        var q7 = Data.Quest("Q07"); q7.active = false; q7.paid = false; q7.count = 0;
        var rockGo = new GameObject("Roca de prueba Q07", typeof(BoxCollider)); var rock = rockGo.AddComponent<M01BreakableRock>(); rock.questId = "Q07"; rock.eventId = "PRUEBA.Q07.ROCA";
        rock.Break();
        Check("Roca de Q07 rota antes de aceptar cuenta para el encargo", q7.count == 1 && !q7.active);
        var q1 = Data.Quest("Q01"); q1.paid = true; q1.active = false; q1.attempt = -5; Data.expeditionActive = false;
        M01Expedition.Travel("N01S01", M01Expedition.PhoneReturn, enter: true, fade: true); yield return Arrival("N01S01");
        Check("Un encargo pagado (Q01) no se reinicia al empezar otra expedición", q1.paid);
        Data.events.Remove("PRUEBA.Q07.ROCA");
    }
}
