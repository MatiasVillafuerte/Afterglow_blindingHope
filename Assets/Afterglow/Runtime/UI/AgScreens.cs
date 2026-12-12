using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Afterglow.M01;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Afterglow.UI
{
    /// <summary>
    /// Raíz de la interfaz: lienzo de 1920×1080 escalado de forma uniforme (como el escenario del prototipo), sistema de
    /// eventos, navegación, música y apertura del menú (Esc → Resumen, I → Inventario).
    /// </summary>
    public sealed class AgRoot : MonoBehaviour
    {
        public static AgRoot Instance { get; private set; }
        public static RectTransform Screen { get; private set; }
        public static RectTransform Stage { get; private set; }
        public static bool Active => Instance;
        Canvas canvas;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance) return; var go = new GameObject("Afterglow · interfaz"); DontDestroyOnLoad(go); Instance = go.AddComponent<AgRoot>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Instance = null; AgNav.Clear(); AgMusicDirector.GameOver = false; AgMusicDirector.Override = null; }
        void Awake()
        {
            gameObject.layer = 5; canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            Screen = AgKit.Stretch(transform, "pantallas");
            var stage = new GameObject("escenario 1920×1080", typeof(RectTransform)); stage.layer = 5; Stage = (RectTransform)stage.transform; Stage.SetParent(transform, false);
            Stage.anchorMin = Stage.anchorMax = Stage.pivot = new Vector2(.5f, .5f); Stage.sizeDelta = new Vector2(1920, 1080);
            SceneManager.sceneLoaded += OnScene; OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            M01Progress.Acquired += (name, count, key) => { if (!key && (name == "Hoja de coca" || name == "Alcohol" || name == "Cigarro")) AgAudio.Sfx("recoger_ofrenda"); };
        }
        void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }
        void EnsureEventSystem()
        {
            var es = EventSystem.current ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (!es) { var go = new GameObject("EventSystem (interfaz)"); DontDestroyOnLoad(go); es = go.AddComponent<EventSystem>(); }
            if (!es.GetComponent<BaseInputModule>()) es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        void OnScene(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            AgNav.Clear(); foreach (Transform c in Screen) Destroy(c.gameObject); AgMusicDirector.GameOver = false; AgGameOver.Visible = false;
            EnsureEventSystem();
            if (scene.name == "M01_MENU") StartCoroutine(Title());
            var pause = FindAnyObjectByType<M01PauseMenu>(); if (pause) pause.enabled = false;   // la pausa la lleva AgPauseMenu
            if (scene.name != "M01_MENU") StartCoroutine(Gameplay());
        }
        /// <summary>30 nov: en las escenas con jugador, la ficha de vida y el bocadillo del prototipo.</summary>
        IEnumerator Gameplay()
        {
            yield return null;
            if (!FindAnyObjectByType<AfterglowPlayer>()) yield break;
            AgHud.Attach(transform);
            var d = FindAnyObjectByType<M01Dialogue>(); if (d) AgDialogueSkin.Apply(d);
        }
        IEnumerator Title()
        {
            yield return null; var main = FindAnyObjectByType<M01MainMenu>(); if (main) { main.StopAllCoroutines(); main.enabled = false; }
            var dlg = FindAnyObjectByType<M01Dialogue>(); if (dlg && dlg.panel) dlg.panel.alpha = 0;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c != canvas && c.isRootCanvas && c.gameObject.scene == SceneManager.GetActiveScene()) c.enabled = false; // 1 dic: solo los del menú; los persistentes (aviso E, daño, avisos) siguen
            AgTitle.Show();
        }
        void Update()
        {
            AgNav.Tick(); AgMusicDirector.Tick();
            if (AgNav.Any || AgGameOver.Visible) return;
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) AgPauseMenu.TryOpen("resumen");
            else if (kb.iKey.wasPressedThisFrame) AgPauseMenu.TryOpen("inventario");
        }
        /// <summary>Nueva pantalla a pantalla completa (fondo) con su escenario de 1920×1080 centrado.</summary>
        public static (RectTransform full, RectTransform stage) NewScreen(string name)
        {
            var full = AgKit.Stretch(Screen, name); var st = new GameObject("escenario", typeof(RectTransform)); st.layer = 5; var rt = (RectTransform)st.transform; rt.SetParent(full, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f); rt.sizeDelta = new Vector2(1920, 1080); st.AddComponent<AgKeepLast>(); Stage.SetAsLastSibling(); return (full, rt);
        }
        /// <summary>Degradado vertical de varias paradas (para los velos del inicio).</summary>
        public static Texture2D Gradient(params (float at, Color c)[] stops)
        {
            var t = new Texture2D(1, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 256; y++)
            {
                float k = 1 - y / 255f; Color c = stops[0].c;
                for (int i = 0; i < stops.Length - 1; i++) if (k >= stops[i].at && k <= stops[i + 1].at) c = Color.Lerp(stops[i].c, stops[i + 1].c, (k - stops[i].at) / Mathf.Max(.0001f, stops[i + 1].at - stops[i].at));
                if (k > stops[stops.Length - 1].at) c = stops[stops.Length - 1].c; t.SetPixel(0, y, c);
            }
            t.Apply(); return t;
        }
        /// <summary>Degradado radial: color en el centro que se desvanece (o pasa a «outer») hasta el radio dado (en proporción).</summary>
        public static Texture2D Radial(int w, int h, Vector2 center, Vector2 radius, Color inner, Color outer, float innerStop = 0)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float dx = (x / (float)w - center.x) / radius.x, dy = ((1 - y / (float)h) - center.y) / radius.y; float d = Mathf.Sqrt(dx * dx + dy * dy); px[y * w + x] = Color.Lerp(inner, outer, Mathf.InverseLerp(innerStop, 1, d)); }
            t.SetPixels(px); t.Apply(); return t;
        }
        /// <summary>Copia desaturada y oscurecida de un sprite (filter: saturate() brightness() del Game Over).</summary>
        public static Sprite Desaturate(Sprite s, float sat, float bright)
        {
            if (!s) return null; Texture2D src = s.texture; Texture2D read = src;
            if (!src.isReadable) { var rtex = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, rtex); var prev = RenderTexture.active; RenderTexture.active = rtex; read = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false); read.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); read.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rtex); }
            var px = read.GetPixels(); for (int i = 0; i < px.Length; i++) { var c = px[i]; float l = .2126f * c.r + .7152f * c.g + .0722f * c.b; px[i] = new Color(Mathf.Lerp(l, c.r, sat) * bright, Mathf.Lerp(l, c.g, sat) * bright, Mathf.Lerp(l, c.b, sat) * bright, c.a); }
            var t = new Texture2D(read.width, read.height, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
        }
    }

    /// <summary>El escenario de una pantalla se dibuja encima de sus fondos (que se añaden después).</summary>
    public sealed class AgKeepLast : MonoBehaviour { void Start() { transform.SetAsLastSibling(); } }

    /// <summary>Animaciones de fondo (.bgfx): motas del inicio, brasas del Game Over, lámina que respira y logo que flota.</summary>
    public sealed class AgAnim : MonoBehaviour
    {
        public Func<float, (Vector2 pos, float rot, float scale, float alpha)> f; public float start; RectTransform rt; Vector2 basePos; Graphic g; float baseAlpha;
        void Awake() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; g = GetComponent<Graphic>(); if (g) baseAlpha = g.color.a; start = Time.unscaledTime; }
        void Update() { if (f == null) return; var (p, r, s, a) = f(Time.unscaledTime - start); rt.anchoredPosition = basePos + p; rt.localRotation = Quaternion.Euler(0, 0, r); rt.localScale = Vector3.one * s; if (g) { var c = g.color; c.a = baseAlpha * a; g.color = c; } }
        public static float PingPong(float t, float period) { float k = Mathf.PingPong(t / period, 1); return k * k * (3 - 2 * k); }
    }

    /// <summary>Diálogo de confirmación del prototipo (.dlg): velo, ficha de papel de 980 px, título, texto y botones.</summary>
    public static class AgDialog
    {
        public sealed class Option { public string label; public bool primary, cancel; public Action run; }
        public static void Show(string title, string text, params Option[] options)
        {
            var p = AgPalette.Current; var (full, stage) = AgRoot.NewScreen("diálogo · " + title);
            var velo = AgKit.Fill(full, "velo", AgPalette.Veil(p.velo)); velo.raycastTarget = true;
            float w = 980, pad = 56; var probeT = AgKit.Text(stage, "m", 0, 0, w - 2 * pad, 10, title, AgFonts.BalooBold, 39, p.tinta); float th = probeT.GetPreferredValues(title, w - 2 * pad, 0).y; UnityEngine.Object.Destroy(probeT.gameObject);
            var probeX = AgKit.Text(stage, "m", 0, 0, w - 2 * pad, 10, text, AgFonts.Nunito, 26, p.tinta); float xh = probeX.GetPreferredValues(text, w - 2 * pad, 0).y; UnityEngine.Object.Destroy(probeX.gameObject);
            float bh = 26 * 1.4f + 28; float h = 44 + th + 12 + xh + 26 + bh + 44;
            var card = AgKit.Card(stage, "dlg", (1920 - w) / 2, (1080 - h) / 2, w, h); card.Colors(p.papel, p.tinta, p.sombra);
            AgKit.Text(card.content, "título", pad, 44, w - 2 * pad, th, title, AgFonts.BalooBold, 39, p.tinta);
            AgKit.Text(card.content, "texto", pad, 44 + th + 12, w - 2 * pad, xh, text, AgFonts.Nunito, 26, p.tinta);
            AgNav.Layer layer = null; float x = pad; Action cancel = null;
            for (int i = 0; i < options.Length; i++)
            {
                var o = options[i]; var probe = AgKit.Text(stage, "m", 0, 0, 10, 10, o.label, AgFonts.BalooBold, 26, p.tinta, TextAlignmentOptions.Left, false); float bw = probe.GetPreferredValues(o.label).x + 60; UnityEngine.Object.Destroy(probe.gameObject);
                AgKit.Button(card.content, "dlg-" + i, x, h - 44 - bh, bw, bh, o.label, () => { AgAudio.Ui(o.cancel ? "atras" : "confirmar"); Close(full, layer); o.run?.Invoke(); }, 26, o.primary);
                x += bw + 18; if (o.cancel) cancel = () => { AgAudio.Ui("atras"); Close(full, layer); o.run?.Invoke(); };
            }
            card.gameObject.AddComponent<AgPop>();
            layer = AgNav.Push(full, () => cancel?.Invoke(), null, "diálogo"); AgNav.FocusKey("dlg-0", layer);
        }
        static void Close(RectTransform full, AgNav.Layer layer) { AgNav.Pop(layer); if (full) UnityEngine.Object.Destroy(full.gameObject); var top = AgNav.Top; if (top != null && AgNav.Current == null) AgNav.FocusKey(null, top); }
    }
    /// <summary>Entrada con rebote corto (dlgPop / pop de Aventura: escala 0,8 → 1 con muelle).</summary>
    public sealed class AgPop : MonoBehaviour
    {
        float t; public float from = .8f, time = .25f;
        void OnEnable() { t = 0; transform.localScale = Vector3.one * from; }
        void Update() { if (t >= time) return; t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / time); float e = 1 + 2.7f * Mathf.Pow(k - 1, 3) + 1.7f * Mathf.Pow(k - 1, 2); transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1, e); }
    }

    /// <summary>Pantalla de inicio de Aventura ilustrada. El fondo es el mapa del mundo de la partida guardada (30 nov).</summary>
    public static class AgTitle
    {
        /// <summary>Mundo de una partida por la ruta de su escena: …/Scenes/M01/… → 1, …/M02/… → 2.</summary>
        public static int WorldOf(string scenePath) { var m = Regex.Match(scenePath ?? "", @"/M0?(\d+)/"); return m.Success ? int.Parse(m.Groups[1].Value) : 1; }
        /// <summary>Mapa de un mundo (Resources/UI/Mapa_MundoN); si aún no existe, el del Mundo 1.</summary>
        public static Sprite MapOf(int world) => AgShapes.Load("UI/Mapa_Mundo" + world) ?? AgShapes.Load("UI/Mapa_Mundo1");
        public static int ShownWorld { get; private set; }
        public static string PlaceOf(string scenePath)
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(scenePath ?? "");
            if (n.Length >= 3 && n[0] == 'N' && char.IsDigit(n[1]) && char.IsDigit(n[2])) { int lv = (n[1] - '0') * 10 + (n[2] - '0'); return "N" + lv + " · " + (lv >= 1 && lv <= M01RouteMap.Names.Length ? M01RouteMap.Names[lv - 1] : n); }
            if (n == "M02_LLEGADA") return "Mundo 2 · Cueva de llegada";
            return n.StartsWith("PRO_") ? "Prólogo · casa" : n == "M01_PUEBLO" ? "Pueblo" : n == "M01_ACCESO" ? "Acceso a la mina" : n == "M01_MAPA" ? "Selector de niveles" : n;
        }
        public static void Show()
        {
            var p = AgPalette.Current; var (full, stage) = AgRoot.NewScreen("inicio");
            bool valid = M01Save.ReadFile(M01Save.Path, out var save, out string error);
            int world = valid ? WorldOf(save.scene) : 1; ShownWorld = world;
            // fondo: lámina del mapa que respira (30 s) bajo un velo de papel (claro) o de piedra (oscuro)
            var bg = AgKit.Stretch(full, "fondo", -40); var map = bg.gameObject.AddComponent<Image>(); map.sprite = MapOf(world); map.preserveAspect = false; map.raycastTarget = false;
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = map.sprite ? map.sprite.rect.width / map.sprite.rect.height : 16 / 9f;
            bg.gameObject.AddComponent<AgAnim>().f = t => { float k = AgAnim.PingPong(t, 30); return (new Vector2(-20 * k, 10 * k), 0, 1 + .06f * k, 1); };
            var veil = AgKit.Stretch(full, "velo").gameObject.AddComponent<RawImage>(); veil.raycastTarget = false;
            veil.texture = AgRoot.Gradient((0, AgPalette.Veil(p.inicioVelo1)), (.4f, AgPalette.Veil(p.inicioVelo2)), (1, AgPalette.Veil(p.inicioVelo3)));
            // motas de polvo (claro) o de luz (oscuro)
            var fx = AgKit.Stretch(full, "motas");
            for (int i = 0; i < 22; i++)
            {
                int k = i; float dur = 9 + .4f * k, delay = -.9f * k; var m = AgKit.Img(fx, "mota", 0, 0, 10, 10, AgShapes.Circle, false); m.color = p.mota;
                var rt = m.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(k * .046f, 0); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = Vector2.zero;
                m.gameObject.AddComponent<AgAnim>().f = t => { float u = Mathf.Repeat((t - delay) / dur, 1); return (new Vector2(40 * u, 1200 * u), 0, 1, 1 - u); };
            }
            // logo, acciones y partida guardada (columna centrada, separación 30 px)
            var logoS = AgShapes.Load("UI/Imagenes/logo_sin_fondo"); float logoW = 980, logoH = logoS ? logoW * logoS.rect.height / logoS.rect.width : 300;
            var labels = valid ? new[] { "Continuar", "Nueva partida", "Salir" } : new[] { "Nueva partida", "Salir" };
            float bh = 40 * 1.4f + 32, gap = 22, actionsH = labels.Length * bh + (labels.Length - 1) * gap;
            string saved = valid ? "Partida guardada · " + PlaceOf(save.scene) + " · nivel de equipo " + save.progress.teamLevel : "No hay partida guardada";
            float gh = 22 * 1.4f + 12 + 6, total = logoH + 30 + actionsH + 30 + gh, y = (1080 - total) / 2;
            var logo = AgKit.Img(stage, "logo", (1920 - logoW) / 2, y, logoW, logoH, logoS); 
            logo.gameObject.AddComponent<AgAnim>().f = t => { float k = AgAnim.PingPong(t, 5); return (new Vector2(0, 12 * k), 2 - k, 1, 1); };
            y += logoH + 30;
            for (int i = 0; i < labels.Length; i++)
            {
                string lb = labels[i]; Action act = lb == "Continuar" ? Continue : lb == "Nueva partida" ? (Action)(() => NewGame(valid)) : Quit;
                var b = AgKit.Button(stage, lb == "Continuar" ? "ini-cont" : lb == "Nueva partida" ? "ini-nueva" : "ini-salir", (1920 - 520) / 2, y, 520, bh, lb, act, 40);
                float baseRot = i == 0 ? 0 : i == 1 ? -1 : 1;   // nth-child(2) rotate(1deg), nth-child(3) rotate(-1deg)
                var piece = (RectTransform)b.transform.GetChild(0); var old = b.restyle; b.restyle = x => { old(x); piece.localRotation = Quaternion.Euler(0, 0, x.focused ? 1.5f : baseRot); piece.localScale = Vector3.one * (x.focused ? 1.06f : 1); }; b.Restyle();
                y += bh + gap;
            }
            y += 30 - gap;
            var probe = AgKit.Text(stage, "m", 0, 0, 10, 10, saved, AgFonts.Nunito, 22, p.tinta, TextAlignmentOptions.Left, false); float gw = probe.GetPreferredValues(saved).x + 36; UnityEngine.Object.Destroy(probe.gameObject);
            var pill = AgKit.Card(stage, "guardado", (1920 - gw) / 2, y, gw, gh, 14, 3, 0, false); pill.Colors(p.dark ? p.kbd : p.papel, p.dark ? p.kbdBorde : p.tinta, Color.clear);
            AgKit.Text(pill.content, "texto", 18, 6, gw - 36, gh - 12, saved, AgFonts.Nunito, 22, p.dark ? p.kbdTexto : p.tinta, TextAlignmentOptions.Center, false);
            // pie: créditos y pistas
            AgKit.Button(stage, "ini-cred", 56, 1080 - 14 - (22 * 1.4f + 12), 130, 22 * 1.4f + 12, "<u>Créditos</u>", () => { AgAudio.Ui("confirmar"); AgCredits.Show(null); }, 22);
            AgHints.Build(stage, "pistas", 1080 - 10 - 42, 42, new[] { ("↑+↓", "Elegir"), ("Enter", "Aceptar") }, true);
            var layer = AgNav.Push(full, null, null, "inicio"); AgNav.FocusKey(valid ? "ini-cont" : "ini-nueva", layer);
        }
        static void Continue()
        {
            AgAudio.Ui("confirmar");
            if (!M01Save.Continue(out string reason)) AgDialog.Show("Continuar", reason, new AgDialog.Option { label = "Aceptar", primary = true, cancel = true });
        }
        static void NewGame(bool hasSave)
        {
            AgAudio.Ui("confirmar");
            Action go = () => { M01Session.Instance.data = new M01Progress(); SceneManager.LoadScene(M01Expedition.ScenePath("PRO_CASA")); };
            if (hasSave) AgDialog.Show("Nueva partida", "Ya tienes una partida guardada. Si empiezas otra, se sustituirá la guardada cuando guardes.",
                new AgDialog.Option { label = "Empezar de nuevo", primary = true, run = go }, new AgDialog.Option { label = "Cancelar", cancel = true });
            else go();
        }
        static void Quit()
        {
            AgAudio.Ui("confirmar");
            AgDialog.Show("Salir", "¿Cerrar Afterglow?", new AgDialog.Option { label = "Salir", primary = true, run = M01PauseMenu.Quit }, new AgDialog.Option { label = "Cancelar", cancel = true });
        }
    }

    /// <summary>
    /// Game Over (30 nov, C29-16 y C30-01): tras la transición a negro de siempre aparece esta pantalla. No se pierde nada.
    /// «Reiniciar nivel»: primera cámara del nivel con la vida al máximo. «Volver a la pantalla de inicio»: título; la
    /// partida ya se guardó al morir, en la primera escena del nivel.
    /// </summary>
    public static class AgGameOver
    {
        public static bool Visible;
        static RectTransform root; static AgNav.Layer layer;
        public static void Show(Action restart, Action title)
        {
            var p = AgPalette.Current; Visible = true; AgMusicDirector.GameOver = true; AgAudio.Music("gameover_A", false, .4f);
            var (full, stage) = AgRoot.NewScreen("gameover"); root = full;
            var bg = AgKit.Stretch(full, "fondo").gameObject.AddComponent<RawImage>(); bg.raycastTarget = true;
            // claro: #2a1f17 liso; oscuro: radial-gradient(60% 60% at 30% 60%, #2a2131, #0b080d 75%)
            bg.texture = p.dark ? AgRoot.Radial(192, 108, new Vector2(.3f, .6f), new Vector2(.45f, .45f), p.goFondo2, p.goFondo, 0) : AgRoot.Radial(4, 4, new Vector2(.5f, .5f), Vector2.one, p.goFondo, p.goFondo, 0);
            // radial-gradient(circle at 32% 55%, brillo, transparent 30%): 30 % de la distancia a la esquina lejana ≈ 430 px
            var glow = AgKit.Stretch(full, "brillo").gameObject.AddComponent<RawImage>(); glow.raycastTarget = false;
            glow.texture = AgRoot.Radial(192, 108, new Vector2(.32f, .55f), new Vector2(430 / 1920f, 430 / 1080f), p.goBrillo, AgKit.A(p.goBrillo, 0));
            var sprite = AgShapes.Load(M01Session.Instance.data.activeMember == 1 ? "UI/Imagenes/platicio_cuerpo" : "UI/Imagenes/bolivianita_cuerpo");
            var fig = AgKit.Img(stage, "figura", 110, 50, 560, 1080 - 64 - 100, AgRoot.Desaturate(sprite, p.dark ? .4f : .35f, p.dark ? .8f : .85f));
            fig.rectTransform.localRotation = Quaternion.Euler(0, 0, 4); fig.rectTransform.anchoredPosition += new Vector2(0, -20);   // rotate(-4deg) translateY(20px)
            // brasas que suben desde la figura
            var fx = AgKit.Stretch(full, "brasas");
            for (int i = 0; i < 14; i++)
            {
                // .bgfx i de Aventura: 6 px, left 30 % + i·1 %, top 50 %, «brasa» 4 s ease-in, retraso −0,3·i s, translate(i·6 − 40, −400)
                int k = i; var e = AgKit.Img(fx, "brasa", 0, 0, 6, 6, AgShapes.Circle, false); e.color = p.brasa; var rt = e.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(.30f + k * .01f, .5f); rt.anchoredPosition = Vector2.zero;
                float dur = 4f, delay = -.3f * k;
                e.gameObject.AddComponent<AgAnim>().f = t => { float u = Mathf.Repeat((t - delay) / dur, 1); float ease = u * u; return (new Vector2((k * 6 - 40) * ease, 400 * ease), 0, 1, 1 - ease); };
            }
            // título y botones (columna derecha, centrada en vertical)
            float colX = 110 + 560 + 50, colW = 1920 - 110 - colX, th = 84 * 1.05f + 10, bh = 32 * 1.4f + 32, blockH = th + 26 + bh, y0 = (1080 - 64 - blockH) / 2;
            var titleText = AgKit.Text(stage, "título", colX, y0, colW, th, "El farol se apagó", AgFonts.BalooBold, 84, p.goTitulo, TextAlignmentOptions.Left, false);
            titleText.rectTransform.localRotation = Quaternion.Euler(0, 0, 2);
            var sh = titleText.gameObject.AddComponent<Shadow>(); sh.effectColor = Color.black; sh.effectDistance = new Vector2(6, -6);
            float bx = colX; string[] labels = { "Reiniciar nivel", "Volver a la pantalla de inicio" };
            for (int i = 0; i < 2; i++)
            {
                var probe = AgKit.Text(stage, "m", 0, 0, 10, 10, labels[i], AgFonts.BalooBold, 32, p.tinta, TextAlignmentOptions.Left, false); float bw = probe.GetPreferredValues(labels[i]).x + 68; UnityEngine.Object.Destroy(probe.gameObject);
                int k = i; AgKit.Button(stage, i == 0 ? "go-rei" : "go-ini", bx, y0 + th + 26, bw, bh, labels[i], () => { AgAudio.Ui("confirmar"); Hide(); (k == 0 ? restart : title)?.Invoke(); }, 32);
                bx += bw + 20;
            }
            AgHints.Build(stage, "pistas", 1080 - 10 - 42, 42, new[] { ("←+→", "Elegir"), ("Enter", "Aceptar") }, true);
            // telón: se descubre de arriba abajo (0,9 s), solo en Aventura clara
            if (!p.dark) full.gameObject.AddComponent<AgCurtain>();
            layer = AgNav.Push(full, null, null, "gameover"); AgNav.FocusKey("go-rei", layer);
        }
        public static void Hide() { Visible = false; AgMusicDirector.GameOver = false; if (layer != null) AgNav.Pop(layer); layer = null; if (root) UnityEngine.Object.Destroy(root.gameObject); }
    }
    /// <summary>Animación «telon» (clip-path desde arriba) con una máscara que crece.</summary>
    public sealed class AgCurtain : MonoBehaviour
    {
        float t; RectMask2D mask;
        void Awake() { mask = gameObject.AddComponent<RectMask2D>(); }
        void Update() { t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / .9f); float e = 1 - Mathf.Pow(1 - k, 3); var h = ((RectTransform)transform).rect.height; mask.padding = new Vector4(0, h * (1 - e), 0, 0); if (k >= 1) { Destroy(mask); Destroy(this); } }
    }

    /// <summary>Créditos y licencias: cabecera fija (título + Volver) y un cuadro por listado que se desplaza debajo.</summary>
    public static class AgCredits
    {
        public static readonly (string title, string note, string[] items)[] Groups =
        {
            ("Afterglow: Blinding Hope", "Recursos del propio proyecto usados en el prototipo.", new[]
            {
                "Logo «Afterglow · Blinding Hope» (archivo del diseñador). Derivado para el prototipo: copia sin el fondo gris; las letras no se alteran.",
                "Ilustraciones de la bolivianita, Platicio y sus piezas; teléfono de minas, pico, ofrendas, PerforAudora y mapa del Mundo 1 (arte del proyecto).",
                "Capturas de salas del juego (Docs/Arte/Acabado_2026_11_05) como fondo de la exploración simulada."
            }),
            ("Música, efectos y murmullos originales", "Creados para Afterglow el 29 nov 2026 a partir de fuentes editables propias (ArtSource/Audio). Ninguna melodía, grabación ni efecto procede de las referencias estudiadas.", new[]
            {
                "Música elegida (inicio, casa, los dos temas del Mundo 1 y el arreglo de oscuridad de N4, vagoneta, PerforAudora y Game Over): composición original escrita en ArtSource/Audio/Musica/composiciones.py e interpretada con el banco GeneralUser GS.",
                "Banco de efectos y murmullos: síntesis original (ArtSource/Audio/Efectos/sfx.py); algunos acentos usan notas del banco GeneralUser GS."
            }),
            ("Recursos de terceros incluidos", null, new[]
            {
                "GeneralUser GS v2.0.3 — S. Christian Collins. Fuente: <u>github.com/mrbumpy409/GeneralUser-GS</u> · <u>schristiancollins.com</u>. Licencia: GeneralUser GS License v2.0 (uso libre para crear música, privada o comercial; ver ArtSource/Audio/Recursos/GeneralUser_GS/LICENSE.txt). Cambios: ninguno en el banco; se usa para interpretar los MIDI.",
                "Baloo 2 — The Baloo 2 Project Authors (Ek Type). SIL Open Font License 1.1.",
                "Nunito — The Nunito Project Authors. SIL Open Font License 1.1.",
                "Cinzel — The Cinzel Project Authors (Natanael Gama). SIL Open Font License 1.1.",
                "Alegreya Sans — The Alegreya Sans Project Authors (Huerta Tipográfica). SIL Open Font License 1.1.",
                "Caveat — The Caveat Project Authors (Impallari Type). SIL Open Font License 1.1.",
                "Courier Prime — The Courier Prime Project Authors (Quote-Unquote Apps). SIL Open Font License 1.1.",
                "DejaVu Sans — Bitstream Vera y DejaVu (licencia libre de Bitstream Vera; cambios de DejaVu en dominio público) y STIX General — STI Pub Companies (SIL Open Font License 1.1): símbolos de la interfaz (★ ▶ ✧ y los iconos del árbol).",
                "Textos de las licencias de fuentes: Tools/Prototipos/UI_Audio/fuentes/OFL_*.txt y Assets/Afterglow/Resources/UI/Fuentes. Licencia OFL: <u>openfontlicense.org</u>."
            }),
            ("Herramientas (no se distribuyen con el juego)", null, new[]
            {
                "FluidSynth 2.6.3 (LGPL 2.1) para renderizar MIDI.",
                "FFmpeg a través de imageio-ffmpeg 0.8.2 (envoltorio BSD-2; binario FFmpeg) para codificar OGG.",
                "Python 3.11 con numpy, scipy, mido (MIT), soundfile (BSD-3), pyloudnorm, librosa 0.11 (ISC, solo análisis de referencias) y Pillow.",
                "Skills de agente consultadas: game-ui-ux, audio-design y game-feel (gamedev-skills, Apache 2.0); frontend-design (Anthropic)."
            }),
            ("Referencias estudiadas (no incluidas)", "Se analizaron para orientar el diseño. No se extrajo música, efectos ni imágenes para usarlos.", new[]
            {
                "Super Paper Mario, capítulo 5-3 (vídeo local M01-REF-01).",
                "Donkey Kong Country Returns, 1-6 «Crazy Cart» (vídeo local M01-REF-02).",
                "Donkey Kong Country, «Mine Cart Madness» (vídeo local M01-REF-04).",
                "Mario Kart Wii, «Wario’s Gold Mine» (solo fuentes escritas: Super Mario Wiki y Hooktheory; no se pudo escuchar).",
                "Paper Mario: The Thousand-Year Door (Switch) y Paper Mario: The Origami King (vídeos locales: menús, tienda y diálogos).",
                "Mario + Rabbids Sparks of Hope (fuentes escritas sobre la organización del árbol)."
            })
        };
        public static void Show(Action onClose)
        {
            var p = AgPalette.Current; var (full, stage) = AgRoot.NewScreen("créditos");
            var bg = AgKit.Fill(full, "fondo", p.fondo); bg.raycastTarget = true;
            float x0 = 160, w = 1920 - 320, y = 50;
            var head = AgKit.Text(stage, "título", x0, y, 1000, 62, "Créditos y licencias", AgFonts.BalooBold, 44, p.dark ? p.titulos : p.tinta, TextAlignmentOptions.MidlineLeft, false);
            AgNav.Layer layer = null; Action close = () => { AgAudio.Ui("atras"); AgNav.Pop(layer); UnityEngine.Object.Destroy(full.gameObject); onClose?.Invoke(); };
            float bh = 23 * 1.4f + 28; AgKit.Button(stage, "cred-cerrar", x0 + w - 150, y + (62 - bh) / 2, 150, bh, "Volver", close, 23, true);
            y += 62 + 20;
            float listH = 1080 - y - 70; var view = AgKit.Box(stage, "lista", x0, y, w + 18, listH); view.gameObject.AddComponent<RectMask2D>();
            var content = AgKit.Box(view, "contenido", 0, 0, w, 10); var scroll = view.gameObject.AddComponent<AgScroll>(); scroll.viewport = view; scroll.contentRect = content;
            float cy = 4;
            foreach (var g in Groups)
            {
                float inner = w - 60 - 8; var parts = new List<(TMP_Text t, float h)>();
                var h3 = AgKit.Text(content, "h3", 0, 0, inner, 10, g.title, AgFonts.BalooBold, 27, p.tinta); parts.Add((h3, h3.GetPreferredValues(g.title, inner, 0).y + 8));
                if (g.note != null) { var n = AgKit.Text(content, "nota", 0, 0, inner, 10, g.note, AgFonts.Nunito, 23 * .8f, AgKit.A(p.tinta, .85f)); parts.Add((n, n.GetPreferredValues(g.note, inner, 0).y + 10)); }
                foreach (var it in g.items)
                {
                    string txt = it; var li = AgKit.Text(content, "li", 0, 0, inner - 26, 10, txt, AgFonts.Nunito, 23, p.tinta); parts.Add((li, li.GetPreferredValues(txt, inner - 26, 0).y + 6));
                    var bullet = AgKit.Text(li.transform, "•", -24, 0, 20, 30, "•", AgFonts.Nunito, 23, p.tinta, TextAlignmentOptions.TopLeft, false);
                }
                float ch = 22 + parts.Sum(x => x.h) + 12;
                var card = AgKit.Card(content, "cuadro · " + g.title, 4, cy, w - 8, ch); card.Colors(p.papel, p.tinta, p.sombra);
                float py = 22; foreach (var (t, h) in parts) { t.transform.SetParent(card.content, false); bool li = t.name == "li"; t.rectTransform.anchoredPosition = new Vector2(30 + (li ? 26 : 0), -py); t.rectTransform.sizeDelta = new Vector2(inner - (li ? 26 : 0), h); py += h; }
                cy += ch + 26;
            }
            content.sizeDelta = new Vector2(w, cy + 20);
            AgHints.Build(stage, "pistas", 1080 - 64, 64, new[] { ("↑+↓", "Desplazar"), ("Esc", "Volver") }, false);
            layer = AgNav.Push(full, close, k => { if (k == Key.UpArrow || k == Key.W) { scroll.ScrollBy(-160); return true; } if (k == Key.DownArrow || k == Key.S) { scroll.ScrollBy(160); return true; } return false; }, "créditos");
            AgNav.FocusKey("cred-cerrar", layer);
        }
    }
}
