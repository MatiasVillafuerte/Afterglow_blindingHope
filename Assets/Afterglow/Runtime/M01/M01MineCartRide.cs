using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// Minijuego de vagoneta (N5 v3, aprobado el 15 nov 2026). Seis escenas automáticas (N05S02–N05S07): la vagoneta avanza
    /// sola a 7 m/s y no hay freno; [Espacio] salta; [Arriba]/[Abajo] cambian a la vía del fondo/frente (tres vías a 2,2 m,
    /// 0,3 s por cambio). Caer o chocar reinicia la escena actual sin perder minerales (16 nov); una bola de Lighmet quita 1 de
    /// vida (con la última, reinicia la escena con la vida llena). Al final de cada escena se pasa sola a la siguiente; la
    /// última lleva al andén (N05S08), donde el minero cuenta el total del recorrido.
    /// Todo lo que pasa depende de la x de la vagoneta (tramos que crujen, rocas del techo, disparos, derrumbe), con las mismas
    /// reglas y el mismo orden que Tools/Documentacion/N5_v3_Simulador.py: a 60 fotogramas/s exactos ambos recorren la misma
    /// rejilla y las rutas del simulador se reproducen igual en las pruebas.
    /// </summary>
    public sealed class M01MineCartRide : MonoBehaviour
    {
        [Serializable] public struct Seg { public int lane; public float x0, x1, y0, y1; public int crumble; }
        [Serializable] public class Crumble { public int lane; public float x0, x1, warnX, delay; public Transform piece; [NonSerialized] public Vector3 home; [NonSerialized] public float fallVel; }
        [Serializable] public class Obstacle { public int lane; public float x, h; public bool tope; public Transform visual; }
        [Serializable] public class RockFall { public int lane; public float x, trigger; public Transform rock, shadow; }
        [Serializable] public class Pass { public float xIn, duration, every, warn; }
        [Serializable] public class Chase { public float x0, x1, speed, lag; public Transform front; }
        [Serializable] public class Pickup { public int lane; public Transform t; }
        class Shot { public int pass, who; public float sx, ix; public int lane = -1; public Transform ball, marker; public Vector3 from; }
        /// <summary>23 nov (diseñador): tres Lighmet por zona; los disparos se reparten entre ellos.</summary>
        public const int LighmetsPerPass = 3; const float Windup = .35f, MouthOpen = .4f;
        /// <summary>1 dic (diseñador): en las pasadas de Lighmet del minijuego, la mitad de tiempo entre disparos.</summary>
        public const float EveryFactor = .5f;
        static readonly Vector3[] LighmetOffset = { new Vector3(4.4f, 1.9f, -.6f), new Vector3(6.8f, 2.6f, -1.6f), new Vector3(9.2f, 2.1f, -2.6f) };
        float[] spitAt;

        public const float Snap = .6f, RockHeight = .9f, RockFallTime = 1f, BoulderRadius = 2.6f;
        /// <summary>1 dic: la roca gigante cae durante ChaseDrop s y su borde se queda a ChaseMinGap m de la vagoneta al final.</summary>
        public const float ChaseDrop = .9f, ChaseMinGap = 1.7f;
        readonly System.Collections.Generic.HashSet<Chase> landed = new System.Collections.Generic.HashSet<Chase>(); bool chaseCamera;
        public static readonly float[] LaneZ = { 2.2f, 0f, -2.2f };
        public float speed = 7f, jumpHeight = 1.6f, gravity = 25f, laneChangeTime = .3f, startX = 2f, endX = 168f;
        public Transform cart;
        public List<Seg> segments = new List<Seg>();
        public List<Crumble> crumbles = new List<Crumble>();
        public List<Obstacle> obstacles = new List<Obstacle>();
        public List<RockFall> rockfalls = new List<RockFall>();
        public List<Pass> passes = new List<Pass>();
        public List<Chase> chases = new List<Chase>();
        public List<Pickup> minerals = new List<Pickup>();
        public Pickup package; public string packageItem = "Q08.PAQUETE";
        public Sprite lighmetIdle, lighmetCast, fireballSprite; public Material markerMaterial;
        public int sceneIndex; public string nextScene = "N05S03"; public Vector3 nextEntry = new Vector3(2, .6f, 0);
        public bool lastScene; public string arrivalScene = "N05S08"; public Vector3 arrival;

        /// <summary>Minerales de las escenas ya terminadas en este recorrido (se pone a 0 al empezar desde E1).</summary>
        public static int RunMinerals;
        /// <summary>Total del recorrido que recibe el minero del andén (−1 si no viene de un recorrido).</summary>
        public static int LastAttemptMinerals = -1;
        public int Collected { get; private set; }
        /// <summary>
        /// Total que muestra el contador. 1 dic (diseñador, n.º 16): al terminar la escena, `Finish` ya suma `Collected` a
        /// `RunMinerals`; antes el contador volvía a sumarlo durante el fundido (subía) y bajaba al entrar en la siguiente escena.
        /// </summary>
        public int RunTotal => finished ? RunMinerals : RunMinerals + Collected;
        public int Attempts { get; private set; }
        public int Hits { get; private set; }
        public string LastFail { get; private set; }
        public float X => x; public float Y => y; public int Lane => pr >= Half ? laneTo : laneFrom; public bool Grounded => grounded; public bool Finished => finished;
        public bool PackageTaken => package != null && package.t && !package.t.gameObject.activeSelf;
        float Change => speed * laneChangeTime; float Half => Change / 2; float V0 => Mathf.Sqrt(2 * gravity * jumpHeight);

        AfterglowPlayer player; M01PlayerRules rules; TMP_Text counter;
        /// <summary>De pie la bota queda a la altura del borde; de rodillas las rodillas apoyan en el fondo de la vagoneta.</summary>
        Vector3 seat => kneel ? new Vector3(0, -.27f, 0) : new Vector3(0, .55f, 0);
        float x, y, vy, baseY, pr, killY; int laneFrom = 1, laneTo = 1; bool grounded, finished;
        bool[] fallen; float[] fallX; readonly List<Shot> shots = new List<Shot>(); readonly List<(int shot, int lane)> pending = new List<(int, int)>();
        readonly HashSet<Transform> taken = new HashSet<Transform>();
        InputAction jump, up, down; bool jumpRequested; int laneRequested;
        SpriteRenderer[] lighmets; AudioSource sound; AudioClip creak, boom;
        [HideInInspector] public bool testControl;

        public void TestJump() => jumpRequested = true;
        public void TestLane(int dir) => laneRequested = dir;

        void OnEnable()
        {
            jump = new InputAction("Cart jump", InputActionType.Button, "<Keyboard>/space"); jump.performed += _ => { if (!testControl) jumpRequested = true; }; jump.Enable();
            up = new InputAction("Cart up", InputActionType.Button, "<Keyboard>/upArrow"); up.AddBinding("<Keyboard>/w"); up.performed += _ => { if (!testControl) laneRequested = -1; }; up.Enable();
            down = new InputAction("Cart down", InputActionType.Button, "<Keyboard>/downArrow"); down.AddBinding("<Keyboard>/s"); down.performed += _ => { if (!testControl) laneRequested = 1; }; down.Enable();
        }
        void OnDisable() { jump?.Dispose(); up?.Dispose(); down?.Dispose(); if (rules) rules.scriptedControl = false; ShowLegs(); AfterglowCamera.RideRailHeight = null; AfterglowCamera.ShotWeight = 0; }

        /// <summary>Media de las vías que existen 5 m por delante (si no hay ninguna, la última conocida).</summary>
        float railFocus = float.NaN;
        void UpdateCameraHeight()
        {
            float sum = 0; int n = 0;
            for (int l = 0; l < 3; l++) { var r = Rail(l, x + 5f) ?? Rail(l, x); if (r.HasValue) { sum += r.Value; n++; } }
            if (n > 0) railFocus = sum / n; else if (float.IsNaN(railFocus)) railFocus = y;
            AfterglowCamera.RideRailHeight = railFocus;
        }

        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>(); rules = player.GetComponent<M01PlayerRules>();
            if (sceneIndex == 0) RunMinerals = 0;
            M01Parallax.Attach(sceneIndex);   // 2 dic (diseñador): parallax de la opción A aprobada, con el hito de esta sección
            var canvas = new GameObject("Contador de minerales", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; canvas.GetComponent<Canvas>().sortingOrder = 320;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            counter = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); counter.transform.SetParent(canvas.transform, false);
            var r = (RectTransform)counter.transform; r.anchorMin = r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(1, 1); r.anchoredPosition = new Vector2(-40, -200); r.sizeDelta = new Vector2(620, 60);
            counter.fontSize = 38; counter.alignment = TextAlignmentOptions.MidlineRight; counter.color = new Color(1f, .93f, .75f); counter.fontStyle = FontStyles.Bold;
            if (package != null && package.t && M01Session.Instance.data.questItems.Contains(packageItem)) package.t.gameObject.SetActive(false);
            // 1 dic (diseñador): el paquete es el dibujo de referencia (Objetos/paquete.png), no un bloque.
            var packageArt = Resources.Load<Sprite>("UI/Imagenes/paquete");
            if (package != null && package.t && packageArt && !package.t.Find("Dibujo del paquete"))
            {
                foreach (var mr in package.t.GetComponents<MeshRenderer>()) mr.enabled = false;
                var art = new GameObject("Dibujo del paquete").AddComponent<SpriteRenderer>(); art.sprite = packageArt; art.transform.SetParent(package.t, false);
                var ls = package.t.lossyScale; float k = 1.05f / Mathf.Max(.01f, packageArt.bounds.size.x);
                art.transform.localScale = new Vector3(k / Mathf.Max(.01f, ls.x), k / Mathf.Max(.01f, ls.y), k / Mathf.Max(.01f, ls.z));
                art.transform.localPosition = new Vector3(0, .1f / Mathf.Max(.01f, ls.y), 0); art.transform.rotation = Quaternion.identity;
            }
            // 1 dic (diseñador): la sombra que avisa de la roca que cae, en rojo.
            var red = new MaterialPropertyBlock(); red.SetColor("_BaseColor", new Color(.85f, .07f, .05f)); red.SetColor("_Color", new Color(.85f, .07f, .05f)); red.SetColor("_EmissionColor", new Color(.5f, .02f, .01f));
            foreach (var rf in rockfalls) if (rf.shadow) foreach (var sr in rf.shadow.GetComponentsInChildren<Renderer>(true)) sr.SetPropertyBlock(red);
            fallen = new bool[crumbles.Count]; fallX = new float[crumbles.Count];
            for (int i = 0; i < crumbles.Count; i++) { fallX[i] = crumbles[i].warnX + speed * crumbles[i].delay; if (crumbles[i].piece) crumbles[i].home = crumbles[i].piece.position; }
            killY = float.MaxValue; foreach (var s in segments) killY = Mathf.Min(killY, Mathf.Min(s.y0, s.y1)); killY -= 4;
            for (int p = 0; p < passes.Count; p++)
                for (int k = 1; passes[p].every * EveryFactor * k <= passes[p].duration + 1e-4f; k++) { float sx = passes[p].xIn + speed * passes[p].every * EveryFactor * k; shots.Add(new Shot { pass = p, who = (k - 1) % LighmetsPerPass, sx = sx, ix = sx + speed * passes[p].warn }); }
            lighmets = new SpriteRenderer[passes.Count * LighmetsPerPass]; spitAt = new float[lighmets.Length];
            for (int p = 0; p < lighmets.Length; p++)
            {
                spitAt[p] = -9;
                var g = new GameObject("Lighmet " + (p % LighmetsPerPass + 1) + " en pasada " + (p / LighmetsPerPass + 1)).AddComponent<SpriteRenderer>(); g.transform.SetParent(transform, false); g.sprite = lighmetIdle; g.transform.localScale = Vector3.one * .9f; g.gameObject.SetActive(false); lighmets[p] = g;
                var glow = new GameObject("Luz del Lighmet").AddComponent<Light>(); glow.transform.SetParent(g.transform, false); glow.type = LightType.Point; glow.range = 9; glow.intensity = 3f; glow.color = new Color(1f, .62f, .3f);
            }
            sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = 0; sound.volume = .55f;
            creak = Noise("Crujido", .6f, 90f, 7); boom = Noise("Golpe", .45f, 45f, 3);
            Restart(null);
        }

        static AudioClip Noise(string name, float seconds, float pitch, int seed)
        {
            int n = (int)(22050 * seconds); var data = new float[n]; var rnd = new System.Random(seed); float lp = 0;
            for (int i = 0; i < n; i++) { float t = i / 22050f; lp += ((float)rnd.NextDouble() * 2 - 1 - lp) * .18f; data[i] = (lp * .8f + .3f * Mathf.Sin(t * pitch * Mathf.PI * 2) * Mathf.Exp(-t * 6)) * Mathf.Clamp01((seconds - t) * 8); }
            var clip = AudioClip.Create(name, n, 1, 22050, false); clip.SetData(data, 0); return clip;
        }

        /// <summary>Vuelve al principio de la escena actual. «reason» nulo = primer arranque.</summary>
        void Restart(string reason)
        {
            if (reason != null) { Attempts++; LastFail = reason + " (x " + x.ToString("F1") + ", vía " + Lane + ", y " + y.ToString("F2") + ")"; M01Toast.Message(reason + ". La escena vuelve a empezar", 2.4f); if (Afterglow.UI.AgRoot.Active) Afterglow.UI.AgAudio.Sfx("carro_tope"); else if (sound && boom) sound.PlayOneShot(boom); }
            // 16 nov (diseñador): caer o chocar vuelve al principio de la misma escena SIN perder los minerales recogidos;
            // los ya recogidos no reaparecen. Solo el primer arranque de la escena los muestra todos.
            if (reason == null) { Collected = 0; taken.Clear(); foreach (var m in minerals) if (m.t) m.t.gameObject.SetActive(true); }
            landed.Clear(); AfterglowCamera.ShotWeight = 0; chaseCamera = false;
            x = startX; y = Rail(1, startX) ?? 0; vy = 0; baseY = y; grounded = true; laneFrom = laneTo = 1; pr = Change; finished = false; pending.Clear();
            for (int i = 0; i < crumbles.Count; i++) { fallen[i] = false; var c = crumbles[i]; if (c.piece) { c.piece.gameObject.SetActive(true); c.piece.position = c.home; } c.fallVel = 0; }
            foreach (var rf in rockfalls) { if (rf.rock) rf.rock.gameObject.SetActive(false); if (rf.shadow) rf.shadow.gameObject.SetActive(false); }
            foreach (var s in shots) { if (s.ball) Destroy(s.ball.gameObject); if (s.marker) Destroy(s.marker.gameObject); s.ball = s.marker = null; s.lane = -1; }
            foreach (var l in lighmets) if (l) l.gameObject.SetActive(false);
            foreach (var ch in chases) if (ch.front) ch.front.gameObject.SetActive(false);
            Seat(); Place(); UpdateCameraHeight();
            var cam = FindAnyObjectByType<AfterglowCamera>(); if (cam) cam.Snap();
        }

        void Seat()
        {
            rules.scriptedControl = true;
            var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
            player.RestoreWorldOneFacing(Vector3.right);
        }

        float CartZ => LaneZ[laneFrom] + (LaneZ[laneTo] - LaneZ[laneFrom]) * Mathf.Min(1f, pr / Change);
        void Place() { cart.position = new Vector3(x, y, CartZ); player.transform.position = cart.position + seat; }

        /// <summary>Cota del riel de una vía en x (los tramos caídos no cuentan); null si no hay riel.</summary>
        public float? Ground(int lane, float at, bool[] gone)
        {
            float? best = null;
            foreach (var s in segments)
            {
                if (s.lane != lane || at < s.x0 || at > s.x1 || (s.crumble >= 0 && gone != null && gone[s.crumble])) continue;
                float v = s.y0 + (s.y1 - s.y0) * (at - s.x0) / Mathf.Max(1e-6f, s.x1 - s.x0);
                if (!best.HasValue || v > best.Value) best = v;
            }
            return best;
        }
        public float? Rail(int lane, float at) => Ground(lane, at, null);

        AudioSource rideLoop;
        void Update()
        {
            // 30 nov (S3): rumor del carro durante el recorrido.
            if (Afterglow.UI.AgRoot.Active) { bool on = !finished && Time.timeScale > 0; if (on && !rideLoop) rideLoop = Afterglow.UI.AgAudio.Loop("carro_rodar", transform, .6f); if (!on && rideLoop) { Destroy(rideLoop.gameObject); rideLoop = null; } }
            counter.text = "Minerales: " + RunTotal;
            if (finished || Time.timeScale == 0) { jumpRequested = false; laneRequested = 0; return; }
            float dt = Time.deltaTime; if (dt <= 0) return; float dx = speed * dt;
            var fallenNext = (bool[])fallen.Clone();
            // 1 entradas
            if (jumpRequested && grounded) { grounded = false; vy = V0; baseY = y; }
            if (laneRequested != 0 && pr >= Change)
            {
                int tgt = laneTo + laneRequested;
                if (tgt >= 0 && tgt <= 2)
                {
                    float? g = grounded ? Ground(tgt, x, fallenNext) : null;
                    if (!(grounded && g.HasValue && g.Value > y + Snap)) { laneFrom = laneTo; laneTo = tgt; pr = 0; }
                }
            }
            jumpRequested = false; laneRequested = 0;
            // 2 avance
            float prevX = x; x += dx; if (pr < Change) pr = Mathf.Min(Change, pr + dx);
            // 3 tramos que crujen y rocas del techo
            for (int i = 0; i < crumbles.Count; i++)
            {
                var c = crumbles[i];
                if (prevX < c.warnX && x >= c.warnX) { if (Afterglow.UI.AgRoot.Active) Afterglow.UI.AgAudio.Sfx("carro_tope", -1, .5f); else if (sound && creak) sound.PlayOneShot(creak); }
                fallen[i] = x >= fallX[i];
                if (!c.piece) continue;
                if (fallen[i]) { c.fallVel += gravity * dt; c.piece.position += Vector3.down * c.fallVel * dt; if (c.piece.position.y < c.home.y - 14) c.piece.gameObject.SetActive(false); }
                else if (x >= c.warnX) c.piece.position = c.home + new Vector3(UnityEngine.Random.Range(-.05f, .05f), UnityEngine.Random.Range(-.04f, .02f), 0);
            }
            foreach (var rf in rockfalls)
            {
                float land = rf.trigger + speed * RockFallTime; if (x < rf.trigger) continue;
                float rail = Rail(rf.lane, rf.x) ?? 0; float t = Mathf.Clamp01((x - rf.trigger) / (land - rf.trigger));
                if (rf.shadow) { rf.shadow.gameObject.SetActive(true); rf.shadow.localScale = new Vector3(.6f + 1.1f * t, .02f, .5f + .8f * t); }
                if (rf.rock) { rf.rock.gameObject.SetActive(true); rf.rock.position = new Vector3(rf.x, rail + RockHeight / 2 + 8f * (1 - t * t), LaneZ[rf.lane]); }
                if (prevX < land && x >= land) { if (Afterglow.UI.AgRoot.Active) Afterglow.UI.AgAudio.Sfx("aterrizaje"); else if (sound && boom) sound.PlayOneShot(boom); }
            }
            int lane = Lane;
            // 4 vertical
            if (!grounded)
            {
                vy -= gravity * dt; y += vy * dt;
                float? g = Ground(lane, x, fallen);
                if (vy <= 0 && g.HasValue && y >= g.Value - Snap && y <= g.Value) { y = g.Value; vy = 0; grounded = true; baseY = y; }
            }
            else
            {
                float? g = Ground(lane, x, fallen);
                if (!g.HasValue) { grounded = false; vy = 0; baseY = y; }
                else if (g.Value > y + Snap) { Restart("Chocaste con el borde de la vía"); return; }
                else { y = g.Value; baseY = y; }
            }
            // 5 Lighmet: disparo a la vía actual e impacto 0,9 s después
            for (int i = 0; i < shots.Count; i++)
            {
                var s = shots[i];
                if (prevX < s.sx && x >= s.sx) { pending.Add((i, lane)); s.lane = lane; SpawnShot(s); }
                if (prevX < s.ix && x >= s.ix)
                {
                    foreach (var pd in pending) if (pd.shot == i && pd.lane == lane && y - baseY < 1f) { if (Hurt()) return; }
                    pending.RemoveAll(pd => pd.shot == i);
                    if (s.ball) Destroy(s.ball.gameObject); if (s.marker) Destroy(s.marker.gameObject);
                }
            }
            // 6 choques y caída
            foreach (var o in obstacles)
                if (o.lane == lane && Mathf.Abs(x - o.x) < .7f && y < (Rail(o.lane, o.x) ?? 0) + o.h) { Restart(o.tope ? "Fin de la vía" : "Chocaste con una roca"); return; }
            foreach (var rf in rockfalls)
                if (x >= rf.trigger + speed * RockFallTime && rf.lane == lane && Mathf.Abs(x - rf.x) < .7f && y < (Rail(rf.lane, rf.x) ?? 0) + RockHeight) { Restart("Te alcanzó una roca del techo"); return; }
            if (y < killY) { Restart("Caíste"); return; }
            Place();
            // 7 recogidas
            var c3 = new Vector3(x, y + 1f, CartZ);
            foreach (var m in minerals)
                if (m.t && m.t.gameObject.activeSelf && !taken.Contains(m.t) && Mathf.Abs(m.t.position.x - x) < 1.2f && Vector3.Distance(m.t.position, c3) < 1.1f) { taken.Add(m.t); m.t.gameObject.SetActive(false); Collected++; Afterglow.UI.AgAudio.Sfx("gema"); }
            if (package != null && package.t && package.t.gameObject.activeSelf && Vector3.Distance(package.t.position, c3) < 1.2f)
            {
                package.t.gameObject.SetActive(false); var data = M01Session.Instance.data;
                if (!data.questItems.Contains(packageItem)) { data.questItems.Add(packageItem); M01Progress.Announce("Paquete de la vía"); }
            }
            Visuals(dt); UpdateCameraHeight();
            // 8 fin de la escena
            if (x >= endX) Finish();
        }

        /// <summary>Impacto de una bola de Lighmet: −1 de vida; con la última, la escena se reinicia con la vida llena.</summary>
        bool Hurt()
        {
            Hits++;
            if (player.Health <= 1) { player.ResetWorldOneBody(true); Restart("Te quedaste sin vida"); return true; }
            // Durante la conducción el control está bloqueado y TakeDamage no aplica golpes: se descuenta directamente.
            player.ApplyWorldOneFallDamage(1); AfterglowDamagePopup.Spawn(player.transform, 1); M01Toast.Message("¡Bola de fuego! −1 de vida", 1.6f); return false;
        }

        void SpawnShot(Shot s)
        {
            int who = s.pass * LighmetsPerPass + s.who; var lm = lighmets[who];
            var target = new Vector3(s.ix, (Rail(s.lane, s.ix) ?? y) + .5f, LaneZ[s.lane]);
            var mk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(mk.GetComponent<Collider>()); mk.name = "Marca del disparo"; mk.transform.SetParent(transform, false);
            mk.transform.position = target + Vector3.down * .45f; mk.transform.localScale = new Vector3(1.4f, .03f, 1.2f); if (markerMaterial) mk.GetComponent<MeshRenderer>().sharedMaterial = markerMaterial; s.marker = mk.transform;
            var ball = new GameObject("Bola de fuego").AddComponent<SpriteRenderer>(); ball.transform.SetParent(transform, false); ball.sprite = fireballSprite; ball.transform.localScale = Vector3.one * .6f;
            // La bola nace en la boca (lado que mira a la vagoneta) en el fotograma en que la abre.
            if (lm && lighmetCast) lm.sprite = lighmetCast;
            if (lm) { var b = lm.bounds; s.from = new Vector3(b.center.x + (lm.flipX ? -.38f : .38f) * b.size.x, b.center.y - .12f * b.size.y, b.center.z - .05f); }
            else s.from = target + new Vector3(4, 4, 0);
            ball.transform.position = s.from; s.ball = ball.transform; spitAt[who] = Time.time;
        }

        void Visuals(float dt)
        {
            for (int i = 0; i < lighmets.Length; i++)
            {
                int p = i / LighmetsPerPass, k = i % LighmetsPerPass;
                var pass = passes[p]; var lm = lighmets[i]; float xe = pass.xIn + speed * pass.duration;
                bool on = x >= pass.xIn - 6 && x < xe + 12; if (lm.gameObject.activeSelf != on) lm.gameObject.SetActive(on);
                if (!on) continue;
                // Entran y salen escalonados para que se lean como un grupo.
                float enter = Mathf.Clamp01((x - (pass.xIn - 6 + k * 1.5f)) / 6f), leave = Mathf.Clamp01((x - xe - k * 1.5f) / 12f);
                var o = LighmetOffset[k]; float ph = k * 2.1f;
                var hover = new Vector3(x + o.x + Mathf.Sin(Time.time * 2.3f + ph) * .4f, y + o.y + Mathf.Sin(Time.time * 3.1f + ph) * .25f + 9f * leave * leave + 6f * (1 - enter), CartZ * .4f + o.z);
                // Carga: tiembla y se hincha antes de escupir; al escupir abre la boca, se estira y retrocede.
                float charge = 0;
                foreach (var sh in shots) if (sh.pass == p && sh.who == k && x < sh.sx && x >= sh.sx - speed * Windup) charge = Mathf.Max(charge, 1 - (sh.sx - x) / (speed * Windup));
                float since = Time.time - spitAt[i]; bool open = since < MouthOpen;
                float recoil = open ? Mathf.Sin(Mathf.Clamp01(since / MouthOpen) * Mathf.PI) : 0;
                hover += new Vector3(Mathf.Sin(Time.time * 70) * .05f * charge + recoil * .45f, recoil * .15f, 0);
                lm.transform.position = hover;
                lm.flipX = player ? player.transform.position.x < hover.x : x < hover.x; // mira a la protagonista
                lm.transform.localScale = 1.05f * new Vector3(1 + .12f * charge + .22f * recoil, 1 + .12f * charge - .14f * recoil, 1);
                var want = open || charge > .55f ? lighmetCast : lighmetIdle; if (want && lm.sprite != want) lm.sprite = want;
                var glow = lm.GetComponentInChildren<Light>(); if (glow) glow.intensity = 3f + 3f * charge + 2f * recoil;
            }
            foreach (var s in shots)
            {
                if (!s.ball) continue;
                float t = Mathf.Clamp01((x - s.sx) / Mathf.Max(.01f, s.ix - s.sx)); var target = s.marker ? s.marker.position + Vector3.up * .45f : s.from;
                s.ball.position = Vector3.Lerp(s.from, target, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
                if (s.marker) s.marker.localScale = new Vector3(1.4f, .03f, 1.2f) * (.7f + .3f * Mathf.Sin(Time.time * 18));
            }
            foreach (var ch in chases)
            {
                if (!ch.front) continue;
                bool on = x >= ch.x0 && x <= ch.x1 + 6; if (ch.front.gameObject.activeSelf != on) ch.front.gameObject.SetActive(on);
                if (!on) continue;
                // 16 nov (diseñador): el derrumbe es una roca gigante que rueda detrás de la vagoneta por las tres vías.
                // 1 dic (diseñador): cae del techo y después rueda, acelerando sin parar: la distancia se cierra hasta casi
                // tocar la vagoneta (ChaseMinGap) pero nunca la alcanza.
                float cx = Mathf.Min(x, ch.x1), u = Mathf.InverseLerp(ch.x0, ch.x1, cx), since = (x - ch.x0) / Mathf.Max(.1f, speed);
                float gap = Mathf.Lerp(ch.lag, ChaseMinGap, 1 - (1 - u) * (1 - u));
                float front = cx - gap;
                float ground = Rail(1, front) ?? Rail(0, front) ?? Rail(2, front) ?? y;
                float drop = since < ChaseDrop ? 11f * (1 - since / ChaseDrop) * (1 - since / ChaseDrop) : 0;
                if (since >= ChaseDrop && !landed.Contains(ch)) { landed.Add(ch); M01CameraShake.Shake(.35f, .5f); Afterglow.UI.AgAudio.Sfx("carro_tope"); }
                ch.front.position = new Vector3(front - BoulderRadius, ground + BoulderRadius - .3f + drop + (drop > 0 ? 0 : Mathf.Abs(Mathf.Sin(front * .9f)) * .12f), 0);
                if (drop <= 0) ch.front.rotation = Quaternion.Euler(0, 0, -front / BoulderRadius * Mathf.Rad2Deg);
                // Cámara como en la persecución de la roca de Origami King: tras el impacto gira a una toma baja detrás de la
                // roca, mirando por la vía hacia la vagoneta; al final de la persecución vuelve a la vista lateral.
                float w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ChaseDrop, ChaseDrop + 1.3f, since)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.86f, 1f, u)));
                if (x > ch.x1) w = 0;
                var c = ch.front.position; var look = new Vector3(cx + 3.5f, ground + 1.1f, 0);
                var camPos = new Vector3(c.x - 3.2f, ground + 3.6f, -7.6f);
                AfterglowCamera.ShotPosition = camPos; AfterglowCamera.ShotRotation = Quaternion.LookRotation(look - camPos); AfterglowCamera.ShotWeight = w; chaseCamera = true;
            }
            if (chaseCamera && !chases.Exists(ch => ch.front && ch.front.gameObject.activeSelf)) { AfterglowCamera.ShotWeight = 0; chaseCamera = false; }
        }

        /// <summary>
        /// 16 nov (diseñador): el personaje es grande para la vagoneta; mientras conduce va de rodillas, con las manos juntas
        /// como rogando. Se aplica después del Animator (LateUpdate) sobre los huesos de la bolivianita (vista de perfil).
        /// </summary>
        public bool kneel = true;
        Transform chest, head, armRA, armRB, armRC, armLA, armLB, armLC, legRA, legRB, legRC, legLA, legLB, legLC; bool bonesFound;
        void FindBones()
        {
            bonesFound = true; var body = player ? player.animator : null; if (!body) return;
            Transform B(string n) => body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith("_" + n));
            chest = B("Chest"); head = B("Head"); armRA = B("RightArmA"); armRB = B("RightArmB"); armRC = B("RightArmC"); armLA = B("LeftArmA"); armLB = B("LeftArmB"); armLC = B("LeftArmC");
            legRA = B("RightLegA"); legRB = B("RightLegB"); legRC = B("RightLegC"); legLA = B("LeftLegA"); legLB = B("LeftLegB"); legLC = B("LeftLegC");
        }
        static void Z(Transform t, float z) { if (t) t.localRotation = Quaternion.Euler(0, 0, z); }
        void LateUpdate()
        {
            if (!kneel || !player || finished) return;
            if (!bonesFound) FindBones();
            if (!chest) return;
            // El dibujo es de frente: de rodillas no se ven espinillas ni botas (quedan detrás de los muslos, dentro de la vagoneta).
            Z(legRA, 0); Z(legLA, 0); Hide(legRB); Hide(legRC); Hide(legLB); Hide(legLC);
            // Manos juntas delante de la cara, como rogando.
            Z(armRA, 25); Z(armRB, 98); Z(armRC, 15); Z(armLA, -25); Z(armLB, -98); Z(armLC, -15);
            Z(head, Mathf.Sin(Time.time * 2.2f) * 3);
        }
        static void Hide(Transform t) { if (t && t.TryGetComponent<SpriteRenderer>(out var r)) r.enabled = false; }
        void ShowLegs() { foreach (var t in new[] { legRB, legRC, legLB, legLC }) if (t && t.TryGetComponent<SpriteRenderer>(out var r)) r.enabled = true; }

        void Finish()
        {
            ShowLegs(); finished = true; if (lastScene) AfterglowCamera.RideRailHeight = null; RunMinerals += Collected;
            if (lastScene)
            {
                LastAttemptMinerals = RunMinerals; rules.scriptedControl = false; player.GetComponent<CharacterController>().enabled = true;
                M01Expedition.Travel(arrivalScene, arrival, fade: true);
            }
            else M01Expedition.Travel(nextScene, nextEntry, fade: true);
        }
    }
}
