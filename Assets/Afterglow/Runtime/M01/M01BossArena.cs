using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// Batalla contra PerforAudora (GDD 9; N6 v2, 16 nov: arena r 25 y grupos de 5, 7 y 10). Tres grupos de resistencias
    /// montadas (con 3 de vida): bajan solo cuando
    /// el taladro se atasca y conservan su daño entre atascos. Eliminar el tercer grupo vence al taladro. Piedras con aviso
    /// durante toda la pelea (más en los atascos). Platicio lanza ofrendas de arena; el altar de la arena procesa 5:
    /// neutral → mejora del Tío 15 s; con perjuicio → lo elimina; con mejora activa → rechaza sin consumir.
    /// Fases 2 y 3: 40 s jugables sin entrega válida → un único perjuicio. Morir reinicia desde el corredor (N6C).
    /// El guardado queda bloqueado. Los textos de reacción no pausan; las explicaciones N6A.13–15 y N6B.05–06 sí.
    /// </summary>
    public sealed class M01BossArena : MonoBehaviour
    {
        public static bool SkipIntro;
        public M01Dialogue dialogue; public M01BossDrill drill; public Transform altar, sonLedge; public M01Ending ending;
        public GameObject resistancePrefab; public Material warnMaterial, rockMaterial, offeringMaterial, lootMaterial;
        public Vector3 center; public float radius = 24.6f;
        /// <summary>N6 v2 (E32): resistencias por fase.</summary>
        public int[] groupSizes = { 5, 7, 10 };
        /// <summary>Con la arena grande, piedras y ofrendas caen cerca del jugador (no en cualquier punto de la arena).</summary>
        public float nearPlayer = 10f;
        /// <summary>16 nov (diseñador): intervalo entre piedras por fase (sin atasco / con atasco) y piedras por tanda.</summary>
        public Vector2[] rockGap = { new Vector2(2.4f, 3.8f), new Vector2(1.3f, 2.0f), new Vector2(.6f, 1.0f) };
        public Vector2[] rockGapStuck = { new Vector2(.9f, 1.4f), new Vector2(.7f, 1.1f), new Vector2(.45f, .75f) };
        public int[] rocksPerWave = { 1, 1, 2 };
        /// <summary>16 nov (diseñador): Drillys al liberarse el taladro: 0, 2 y 3 por fase, como mucho 6 a la vez.</summary>
        public int[] drillysOnRelease = { 0, 2, 3 }; public int maxDrillys = 6;
        public Sprite drillySprite; public Material moundMaterial;
        readonly List<AfterglowEnemy> drillys = new List<AfterglowEnemy>(); int drillyCount;
        public int DrillysAlive => drillys.Count(d => d && !d.Defeated);
        public int DrillysSpawned => drillyCount;
        public int Phase { get; private set; }
        public int ArenaOfferings { get; private set; }
        public string Effect { get; private set; } = "Neutral";
        public bool Won { get; private set; }
        readonly List<int> group = new List<int>(); readonly List<AfterglowEnemy> exposed = new List<AfterglowEnemy>();
        readonly HashSet<string> said = new HashSet<string>();
        float nextRock, nextThrow, buffUntil, deadline; bool fighting, clockActive, deathMarked; string buffKind;
        InputAction interact; bool requested; AfterglowPlayer player;
        M01Progress Data => M01Session.Instance.data;

        void OnEnable() { interact = new InputAction("Arena altar", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); M01PlayerRules.ResetTemporary(); }

        IEnumerator Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>();
            M01PlayerRules.ResetTemporary();
            if (Data.events.Contains("N6.VICTORIA")) { drill.gameObject.SetActive(false); ending.Resume(); yield break; }
            M01PlayerRules.SaveBlocked = true;
            drill.OnStuck = Dismount; drill.OnFreed = Remount; drill.OnReleased = SpawnDrillys;
            // 1 dic (diseñador, vídeo 00:31): al entrar se veía un instante la arena con las resistencias sobre la PerforAudora.
            // Ahora la escena aparece ya en el primer plano de la presentación, sin resistencias.
            if (!SkipIntro && drill && player)
            {
                var cam0 = Camera.main; var mounted0 = drill.transform.Find("Resistencias montadas"); if (mounted0) mounted0.gameObject.SetActive(false);
                if (cam0)
                {
                    var follow0 = cam0.GetComponent<AfterglowCamera>(); if (follow0) follow0.enabled = false;
                    originalFov = cam0.fieldOfView; var fr0 = new M01BossIntro(drill, player.transform.position).Evaluate(0);
                    cam0.transform.SetPositionAndRotation(fr0.position, fr0.rotation); cam0.fieldOfView = fr0.fov; drill.IntroPose(fr0.spin * 360f, fr0.pitch, Vector3.zero);
                    // Sin HUD desde el primer fotograma (la presentación los devuelve al terminar).
                    foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if (c.enabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject.scene == gameObject.scene) { c.enabled = false; preHidden.Add(c); }
                }
            }
            yield return null; while (M01Expedition.Transitioning) yield return null;
            if (!SkipIntro)
            {
                // 23 nov (diseñador, vídeo aprobado): toma de presentación de la PerforAudora antes de la explicación de Platicio.
                yield return Presentation();
                M01Toast.Message("Taladro aurífero", 3f);
                yield return Talk("N6A.13", "N6A.14", "N6A.15");
            }
            SkipIntro = false;
            StartPhase(1);
        }

        /// <summary>Veces que se ha reproducido la presentación (para pruebas).</summary>
        public static int PresentationsPlayed { get; private set; }

        /// <summary>
        /// Presentación de 6,8 s con el cartel del nombre (<see cref="M01BossIntro"/>): la cámara del juego se aparta, la protagonista no se mueve y la
        /// interfaz de pantalla se oculta; al terminar todo vuelve como estaba y las brocas frenan solas.
        /// </summary>
        float? originalFov; readonly List<Canvas> preHidden = new List<Canvas>();
        IEnumerator Presentation()
        {
            var cam = Camera.main; if (!cam || !drill || !player) yield break;
            PresentationsPlayed++;
            var rules = player.GetComponent<M01PlayerRules>(); if (rules) rules.scriptedControl = true;
            var follow = cam.GetComponent<AfterglowCamera>(); if (follow) follow.enabled = false;
            float fov = originalFov ?? cam.fieldOfView; originalFov = null;
            var hidden = new List<Canvas>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.enabled = false; hidden.Add(c); }
            var intro = new M01BossIntro(drill, player.transform.position);
            // 1 dic: música propia de la presentación (va junto con el cartel del nombre; ambos aprobados por el diseñador el 1 dic).
            if (M01BossIntro.NameCard && Afterglow.UI.AgRoot.Active) { Afterglow.UI.AgMusicDirector.Override = "presentacion_PerforAudora"; Afterglow.UI.AgAudio.Music("presentacion_PerforAudora", false, .05f); }
            for (float t = 0; t < M01BossIntro.Total; t += Time.deltaTime) { intro.Apply(t, cam); yield return null; }
            intro.Apply(M01BossIntro.Total, cam); intro.End();
            Afterglow.UI.AgMusicDirector.Override = null;
            foreach (var c in hidden) if (c) c.enabled = true;
            foreach (var c in preHidden) if (c) c.enabled = true; preHidden.Clear();
            cam.fieldOfView = fov;
            if (follow) { follow.enabled = true; follow.Snap(); }
            if (rules) rules.scriptedControl = false;
        }

        /// <summary>Espera a que no haya otro diálogo abierto (Begin se ignora si lo hay) y reintenta; así una escena no queda colgada.</summary>
        IEnumerator Talk(params string[] lines)
        {
            bool done = false;
            for (int tries = 0; tries < 600 && !done; tries++)
            {
                while (dialogue.IsOpen) yield return null;
                dialogue.Begin(lines, () => done = true);
                if (dialogue.IsOpen || done) break;
                yield return null;
            }
            while (!done) yield return null;
        }
        IEnumerator Timed(float seconds, params string[] lines)
        {
            bool done = false;
            for (int tries = 0; tries < 600 && !done; tries++) { while (dialogue.IsOpen) yield return null; dialogue.BeginTimed(lines, seconds, () => done = true); if (dialogue.IsOpen || done) break; yield return null; }
            while (!done) yield return null;
        }
        void Say(string id) { if (said.Add(id)) M01Toast.Message(dialogue.LookupText(id), 3.2f); }

        void StartPhase(int phase)
        {
            Phase = phase; group.Clear(); for (int i = 0; i < groupSizes[phase - 1]; i++) group.Add(3);
            fighting = true; drill.Begin(phase); RefreshMounted();
            clockActive = phase >= 2; deadline = Time.time + 40;
            nextRock = Time.time + 2; nextThrow = Time.time + 1.5f;
        }

        void Dismount()
        {
            Say("N6B.01");
            // Fase 2 alterna lado de bajada; fase 3 baja por los dos lados.
            var right = drill.transform.right; int side = Phase == 2 ? (Random.value < .5f ? 1 : -1) : 1;
            for (int i = 0; i < group.Count; i++)
            {
                if (group[i] <= 0) continue;
                float s = Phase == 3 ? (i % 2 == 0 ? 1 : -1) : side;
                // A los lados del cuerpo (medio ancho + 1,3 m), repartidas a lo largo del lomo. 16 nov: con el taladro de 7 m,
                // si bajan más de 4 por el mismo lado van en dos filas (la segunda 1,1 m más afuera) para no amontonarse.
                int slot = Phase == 3 ? i / 2 : i, slots = Phase == 3 ? (group.Count + 1) / 2 : group.Count;
                int rows = slots > 4 ? 2 : 1, row = slot % rows, col = slot / rows, cols = (slots + rows - 1) / rows;
                float len = drill.frontReach + drill.backReach;
                float along = Mathf.Lerp(-drill.backReach + .15f * len, drill.frontReach - .3f * len, cols > 1 ? col / (cols - 1f) : .5f);
                var pos = drill.transform.position + right * s * (drill.SideWidth + 1.3f + row * 1.1f) + drill.transform.forward * along; pos.y = center.y + .05f;
                // 16 nov: con la arena de radio 22 el taladro puede atascarse junto al altar; una resistencia dentro del altar
                // o de la pared no se puede golpear y la fase no termina. Probar el otro lado y, si no, sacarla del altar.
                if (!Reachable(pos)) { var other = pos - right * s * 2 * (drill.SideWidth + 1.3f); other.y = pos.y; if (Reachable(other)) pos = other; }
                pos = Placeable(pos);
                var go = Instantiate(resistancePrefab, pos, Quaternion.identity); go.name = "N6.RESISTENCIA." + Phase + "." + i;
                var e = go.GetComponent<AfterglowEnemy>(); e.maxHealth = 3; e.stationary = true; e.hopInPlace = true; e.noReward = true;
                StartCoroutine(SetHealth(e, group[i])); exposed.Add(e);
            }
            // 1 dic (diseñador): al bajar saltan en su sitio. En las fases 2 y 3, un 30 % de las que bajan se comportan como una
            // resistencia normal: persiguen, saltan y atacan.
            if (Phase >= 2 && exposed.Count > 0)
            {
                int wild = Mathf.Max(1, Mathf.RoundToInt(exposed.Count * .3f));
                foreach (var e in exposed.OrderBy(_ => Random.value).Take(wild)) { e.stationary = false; e.hopInPlace = false; }
            }
            RefreshMounted();
        }

        /// <summary>Punto de la arena donde se puede golpear una resistencia: lejos del altar y de la pared.</summary>
        bool Reachable(Vector3 p) => Vector3.Distance(Flat(p), Flat(altar.position)) > 2.6f && Vector3.Distance(Flat(p), Flat(center)) < radius - 1.2f;

        Vector3 Placeable(Vector3 p)
        {
            var off = Flat(p) - Flat(altar.position);
            if (off.magnitude < 2.6f) { if (off.sqrMagnitude < .01f) off = Flat(center) - Flat(altar.position); p = altar.position + off.normalized * 2.8f; }
            var fromCenter = Flat(p) - Flat(center);
            if (fromCenter.magnitude > radius - 1.2f) p = center + fromCenter.normalized * (radius - 1.4f);
            p.y = center.y + .05f; return p;
        }

        IEnumerator SetHealth(AfterglowEnemy e, int hp) { yield return null; int lost = e.maxHealth - hp; if (lost > 0) { var col = e.GetComponent<CharacterController>(); e.RestoreWorldOneState(hp, e.transform.position); } }

        void Remount()
        {
            bool survivors = false;
            for (int i = 0; i < exposed.Count; i++) { var e = exposed[i]; if (!e) continue; int idx = int.Parse(e.name.Split('.').Last()); group[idx] = e.Defeated ? 0 : e.Health; survivors |= !e.Defeated; Destroy(e.gameObject); }
            exposed.Clear();
            if (survivors) Say("N6B.03");
            RefreshMounted();
        }

        void RefreshMounted()
        {
            var mounted = drill.transform.Find("Resistencias montadas");
            if (!mounted) return;
            // 18 nov (diseñador): las resistencias ya no van montadas encima de PerforAudora; solo aparecen cuando el taladro
            // se atasca (bajan a los lados, Dismount).
            for (int i = 0; i < mounted.childCount; i++) mounted.GetChild(i).gameObject.SetActive(false);
        }

        void Update()
        {
            if (!player) return;
            if (player.Dead && !deathMarked) { deathMarked = true; if (!Data.events.Contains("N6.DERROTA")) Data.events.Add("N6.DERROTA"); M01Toast.Message(dialogue.LookupText("N6C.01"), 3f); fighting = false; drill.Halt(); }
            if (!fighting || Time.timeScale == 0) { requested = false; return; }
            // Grupo eliminado durante un atasco.
            if (drill.State == "Atascado" && exposed.Count > 0 && exposed.All(e => !e || e.Defeated))
            {
                for (int i = 0; i < exposed.Count; i++) if (exposed[i]) group[int.Parse(exposed[i].name.Split('.').Last())] = 0;
                if (group.All(h => h <= 0)) { foreach (var e in exposed) if (e) Destroy(e.gameObject, 1f); exposed.Clear(); StartCoroutine(NextGroup()); return; }
            }
            // Piedras: más frecuentes durante el atasco; lejos del altar.
            if (Time.time >= nextRock)
            {
                bool stuck = drill.State == "Atascado"; var gap = (stuck ? rockGapStuck : rockGap)[Phase - 1]; nextRock = Time.time + Random.Range(gap.x, gap.y);
                for (int wave = 0; wave < rocksPerWave[Phase - 1]; wave++)
                    for (int tries = 0; tries < 8; tries++)
                    {
                        var p = NearPlayer(radius - 1.5f);
                        if (Vector3.Distance(Flat(p), Flat(altar.position)) < 2.6f) continue;
                        M01FallingRock.Spawn(new Vector3(p.x, center.y, p.z), Random.value < .3f, warnMaterial, rockMaterial); break;
                    }
            }
            // Ofrendas de arena: cada 2–5 s, máximo 7 en suelo, salvo con mejora activa.
            if (Time.time >= nextThrow)
            {
                nextThrow = Time.time + Random.Range(2f, 5f);
                if (Effect != "Mejora" && FindObjectsByType<M01ArenaOffering>(FindObjectsSortMode.None).Length < 7)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(go.GetComponent<Collider>()); go.name = "Ofrenda de arena"; go.transform.localScale = Vector3.one * .34f;
                    go.GetComponent<MeshRenderer>().sharedMaterial = offeringMaterial;
                    var o = go.AddComponent<M01ArenaOffering>(); o.arena = this; o.from = sonLedge.position; M01Offerings.Dress(go, M01Offerings.RandomKind(), .5f);
                    var target = NearPlayer(radius - 2f); target.y = center.y + .35f; o.to = target;
                }
            }
            // Mejora con duración; plazo del Tío en fases 2 y 3 (no visible en el HUD).
            if (Effect == "Mejora" && Time.time >= buffUntil) { ClearEffect(); }
            if (clockActive && Effect != "Perjuicio" && Time.time >= deadline) ApplyDebuff();
            if (requested) { requested = false; if (Vector3.Distance(Flat(player.transform.position), Flat(altar.position)) < 2.2f) Deliver(); }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>Punto al azar a menos de «nearPlayer» m del jugador, dentro del radio indicado de la arena.</summary>
        Vector3 NearPlayer(float limit)
        {
            var p = Flat(player.transform.position) + Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * Random.Range(1f, nearPlayer);
            var d = p - Flat(center); if (d.magnitude > limit) p = Flat(center) + d.normalized * limit;
            p.y = center.y; return p;
        }

        public void CollectOffering() { ArenaOfferings++; M01Toast.Message("Ofrenda de arena · " + ArenaOfferings, 1.6f); }

        void Deliver()
        {
            if (Effect == "Mejora") { Say("N6B.12"); said.Remove("N6B.12"); return; }
            if (ArenaOfferings < 5) { M01Toast.Message(dialogue.LookupText("N6B.13").Replace("{cantidad}", (5 - ArenaOfferings).ToString()), 2.6f); return; }
            ArenaOfferings -= 5; deadline = Time.time + 40;
            if (Effect == "Perjuicio") { ClearEffect(); M01Toast.Message(dialogue.LookupText("N6B.11"), 3f); M01Toast.Message("Perjuicio eliminado", 2.6f); return; }
            string[] kinds = { "Daño", "Velocidad", "Intervalo" }; buffKind = kinds[Random.Range(0, 3)];
            Effect = "Mejora"; buffUntil = Time.time + 15;
            if (buffKind == "Daño") M01PlayerRules.DamageBonus = 1; else if (buffKind == "Velocidad") M01PlayerRules.SpeedMultiplier = 1.15f; else M01PlayerRules.IntervalMultiplier = .8f;
            M01Toast.Message(dialogue.LookupText("N6B.09"), 3f);
            // 1 dic (diseñador): en pantalla queda claro qué se ganó.
            M01Toast.Message("Ganaste: " + (buffKind == "Daño" ? "+1 de daño" : buffKind == "Velocidad" ? "+15 % de velocidad" : "golpes más seguidos (−20 % de intervalo)") + " · 15 s", 3.4f);
            Afterglow.UI.AgAudio.Sfx("mejora");
        }

        void ApplyDebuff()
        {
            ClearEffect(); Effect = "Perjuicio";
            // El daño actual es 1: el sorteo excluye su reducción (GDD 9.5).
            bool slow = Random.value < .5f; if (slow) M01PlayerRules.SpeedMultiplier = .85f; else M01PlayerRules.IntervalMultiplier = 1.2f;
            M01Toast.Message(dialogue.LookupText("N6B.10"), 3.2f);
            // 1 dic (diseñador): en pantalla queda claro cómo te perjudicó el Tío.
            M01Toast.Message("Perjuicio: " + (slow ? "−15 % de velocidad" : "golpes más lentos (+20 % de intervalo)") + " · entrega 5 ofrendas para quitarlo", 3.6f);
        }

        void ClearEffect() { Effect = "Neutral"; M01PlayerRules.DamageBonus = 0; M01PlayerRules.SpeedMultiplier = M01PlayerRules.IntervalMultiplier = 1; }

        /// <summary>Fases 2 y 3: al liberarse el taladro salen Drillys lejos del taladro y del jugador (máximo 6 a la vez).</summary>
        void SpawnDrillys()
        {
            int want = drillysOnRelease[Phase - 1]; drillys.RemoveAll(d => !d || d.Defeated);
            for (int k = 0; k < want && drillys.Count < maxDrillys; k++)
            {
                Vector3 p = center;
                for (int tries = 0; tries < 20; tries++)
                {
                    p = center + Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * Random.Range(5f, radius - 3f); p.y = center.y + .05f;
                    if (Vector3.Distance(Flat(p), Flat(player.transform.position)) > 5f && !drill.Touches(p, 2f) && Vector3.Distance(Flat(p), Flat(altar.position)) > 3f) break;
                }
                var go = Instantiate(resistancePrefab, p, Quaternion.identity); go.name = "N6.DRILLY." + (drillyCount++);
                var figure = go.GetComponentInChildren<M01EnemySprite>(); var body = figure ? figure.body : null; if (figure) Destroy(figure);
                var e = go.GetComponent<AfterglowEnemy>(); e.maxHealth = 3; e.noReward = true;
                var dr = go.AddComponent<M01Drilly>(); dr.body = body;
                if (body) { body.sprite = drillySprite; body.transform.localScale *= .5f; }
                var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(mound.GetComponent<Collider>()); mound.name = "Montículo"; mound.transform.SetParent(go.transform, false);
                mound.transform.localPosition = new Vector3(0, .05f, 0); mound.transform.localScale = new Vector3(1.1f, .35f, .9f); if (moundMaterial) mound.GetComponent<MeshRenderer>().sharedMaterial = moundMaterial; dr.mound = mound.transform;
                drillys.Add(e);
            }
            if (want > 0) M01Toast.Message("¡Salen Drillys del suelo!", 2f);
        }

        IEnumerator NextGroup()
        {
            fighting = false; drill.Halt();
            foreach (var d in drillys) if (d) Destroy(d.gameObject); drillys.Clear();
            foreach (var r in FindObjectsByType<M01FallingRock>(FindObjectsSortMode.None)) Destroy(r.gameObject);
            if (Phase == 3) { yield return Victory(); yield break; }
            // 1 dic (diseñador): sin los ~3 s muertos; Platicio habla en cuanto cae la última resistencia de la fase.
            M01Toast.Message("Nuevas resistencias suben al taladro", 2.6f);
            if (Phase == 1) yield return Talk("N6B.05", "N6B.06");
            else yield return Timed(2f, "N6B.08"); // Platicio: «Parece débil, ya falta poco. Acaba con él.» (2 s, sin E)
            StartPhase(Phase + 1);
        }

        IEnumerator Victory()
        {
            Won = true; clockActive = false; ClearEffect();
            foreach (var o in FindObjectsByType<M01ArenaOffering>(FindObjectsSortMode.None)) Destroy(o.gameObject);
            ArenaOfferings = 0;
            if (!Data.events.Contains("N6.VICTORIA")) Data.events.Add("N6.VICTORIA");
            var flash = new GameObject("Explosión").AddComponent<Light>(); flash.transform.position = drill.transform.position + Vector3.up * 2; flash.type = LightType.Point; flash.range = 14; flash.color = new Color(1, .75f, .3f);
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { flash.intensity = Mathf.Sin(t / 1.2f * Mathf.PI) * 8; drill.transform.localScale = Vector3.one * (1 + t * .15f); yield return null; }
            Destroy(flash.gameObject); var piecePos = drill.transform.position;
            // 1 dic (diseñador): explota en fragmentos cuadrados, los mismos que al romper una roca con el pico.
            var drillBounds = new Bounds(drill.transform.position + Vector3.up * 1.5f, Vector3.one * 2); Material gold = null;
            foreach (var r in drill.GetComponentsInChildren<MeshRenderer>()) { if (r.name.StartsWith("Aviso")) continue; drillBounds.Encapsulate(r.bounds); if (!gold && r.sharedMaterial) gold = r.sharedMaterial; }
            M01BreakableRock.Burst(drillBounds, gold, 46, 2.1f, 2.4f, 2.8f, 11, rockMaterial ? new[] { rockMaterial } : null);
            M01CameraShake.Shake(.45f, .8f); Afterglow.UI.AgAudio.Sfx("golpe_roca");
            drill.gameObject.SetActive(false);
            M01PlayerRules.SaveBlocked = false;
            ending.Begin(piecePos);
        }
    }
}
