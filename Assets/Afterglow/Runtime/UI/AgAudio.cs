using System.Collections.Generic;
using Afterglow.M01;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.UI
{
    /// <summary>
    /// Audio del juego, como el motor del prototipo (js/audio.js): buses de música (con atenuación al hablar), efectos y
    /// murmullos; nunca dos músicas a la vez (fundido); efectos con tomas que no repiten la anterior; sílabas con ±3 % de velocidad.
    /// Archivos: Resources/Audio/Musica, Efectos y Voces (generados en ArtSource/Audio).
    /// </summary>
    public sealed class AgAudio : MonoBehaviour
    {
        static AgAudio instance;
        public static AgAudio Instance { get { if (!instance) { var go = new GameObject("Afterglow · audio"); DontDestroyOnLoad(go); instance = go.AddComponent<AgAudio>(); } return instance; } }
        AudioSource musicA, musicB, current; float duck = 1, duckTarget = 1, zone = 1; readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<string, AudioClip[]> sfx = new Dictionary<string, AudioClip[]>(); readonly Dictionary<string, int> last = new Dictionary<string, int>();
        public string Playing { get; private set; }
        public static string MusicId => instance ? instance.Playing : null;
        void Awake()
        {
            musicA = gameObject.AddComponent<AudioSource>(); musicB = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { musicA, musicB }) { s.playOnAwake = false; s.spatialBlend = 0; s.ignoreListenerPause = true; s.volume = 0; }
            AgSettings.Changed += Apply;
        }
        void OnDestroy() { AgSettings.Changed -= Apply; }
        void Apply() { }
        float MusicGain => AgSettings.Gain("music") * duck * zone;
        void Update()
        {
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * 2.5f);
            foreach (var s in new[] { musicA, musicB })
            {
                if (!s.isPlaying) continue;
                float target = s == current ? 1 : 0; float k = s == current ? fadeIn : fadeOut;
                fades[s] = Mathf.MoveTowards(fades.TryGetValue(s, out var v) ? v : 0, target, k > 0 ? Time.unscaledDeltaTime / k : 1);
                s.volume = fades[s] * MusicGain;
                if (s != current && fades[s] <= 0) s.Stop();
            }
        }
        readonly Dictionary<AudioSource, float> fades = new Dictionary<AudioSource, float>(); float fadeIn = .6f, fadeOut = .6f;
        /// <summary>Cambia de música con fundido; si ya suena, la deja seguir.</summary>
        public static void Music(string id, bool loop = true, float fade = .6f)
        {
            var a = Instance; if (a.Playing == id && a.current && a.current.isPlaying) return;
            var clip = string.IsNullOrEmpty(id) ? null : Resources.Load<AudioClip>("Audio/Musica/" + id);
            a.fadeIn = a.fadeOut = fade; a.Playing = clip ? id : null;
            var next = a.current == a.musicA ? a.musicB : a.musicA;
            if (clip) { next.clip = clip; next.loop = loop; next.time = 0; next.Play(); a.fades[next] = 0; a.current = next; }
            else a.current = null;
        }
        public static void StopMusic(float fade = .8f) { var a = Instance; a.fadeOut = fade; a.current = null; a.Playing = null; }
        /// <summary>Atenuación al hablar: música a 0,45 (−7 dB), como el prototipo.</summary>
        public static void Duck(bool on) { Instance.duckTarget = on ? .45f : 1; }
        /// <summary>Atenuación de zona: N4S06 lleva la música a −8 dB para oír los cristales.</summary>
        public static void Zone(float gain) { Instance.zone = gain; }
        AudioClip[] Clips(string id)
        {
            if (sfx.TryGetValue(id, out var c)) return c;
            var list = new List<AudioClip>(); var one = Resources.Load<AudioClip>("Audio/Efectos/" + id);
            if (one) list.Add(one);
            else for (int k = 1; k <= 6; k++) { var v = Resources.Load<AudioClip>("Audio/Efectos/" + id + "_" + k); if (!v) break; list.Add(v); }
            c = list.ToArray(); sfx[id] = c; return c;
        }
        AudioSource Free() { foreach (var s in pool) if (!s.isPlaying) return s; var n = gameObject.AddComponent<AudioSource>(); n.playOnAwake = false; n.spatialBlend = 0; n.ignoreListenerPause = true; pool.Add(n); return n; }
        /// <summary>Efecto del banco. Con varias tomas elige una al azar sin repetir la anterior (o la indicada en «variant»).</summary>
        public static void Sfx(string id, int variant = -1, float gain = 1, float pitch = 1)
        {
            var a = Instance; var clips = a.Clips(id); if (clips.Length == 0) return;
            int k = variant >= 0 && variant < clips.Length ? variant : clips.Length == 1 ? 0 : Pick(a, id, clips.Length);
            var s = a.Free(); s.pitch = pitch; s.volume = AgSettings.Gain("sfx") * gain; s.PlayOneShot(clips[k]);
        }
        static int Pick(AgAudio a, string id, int n) { int prev = a.last.TryGetValue(id, out var p) ? p : -1; int k = Random.Range(0, n); if (k == prev) k = (k + 1 + Random.Range(0, n - 1)) % n; a.last[id] = k; return k; }
        public static void Ui(string kind) => Sfx("ui_aventura_" + kind);
        /// <summary>Sílaba de murmullo de una voz (8 tomas), velocidad ±3 %.</summary>
        /// <summary>Sílabas reproducidas (pruebas).</summary>
        public static int VoiceCount;
        public static void Voice(string voice)
        {
            if (string.IsNullOrEmpty(voice) || !AgSettings.Murmurs) return; VoiceCount++; var a = Instance; string key = "voz·" + voice;
            if (!a.sfx.TryGetValue(key, out var clips)) { var l = new List<AudioClip>(); for (int k = 1; k <= 8; k++) { var c = Resources.Load<AudioClip>("Audio/Voces/" + voice + "_" + k); if (c) l.Add(c); } clips = l.ToArray(); a.sfx[key] = clips; }
            if (clips.Length == 0) return; int i = Pick(a, key, clips.Length); var s = a.Free(); s.pitch = 1 + Random.Range(-.03f, .03f); s.volume = AgSettings.Gain("voice"); s.PlayOneShot(clips[i]);
        }
        /// <summary>Bucle de efecto (rodar del carro, giro del Drilly). Devuelve la fuente para pararla.</summary>
        public static AudioSource Loop(string id, Transform follow = null, float gain = 1)
        {
            var clips = Instance.Clips(id); if (clips.Length == 0) return null;
            var go = new GameObject("bucle·" + id); if (follow) { go.transform.SetParent(follow, false); } else DontDestroyOnLoad(go);
            var s = go.AddComponent<AudioSource>(); s.clip = clips[0]; s.loop = true; s.spatialBlend = follow ? .6f : 0; s.minDistance = 3; s.maxDistance = 25; s.volume = AgSettings.Gain("sfx") * gain; s.Play(); return s;
        }
        /// <summary>Voz de cada hablante (prototipo: protagonista, Platicio, capitán y los tres tipos de minero). Sistema, carteles y altar no murmuran.</summary>
        public static string VoiceFor(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return null; var s = speaker.ToLowerInvariant();
            if (s.Contains("bolivianita")) return "protagonista";
            if (s.StartsWith("platicio") || s.Contains("hijo del capit")) return "platicio";
            if (s.Contains("capitán") || s.Contains("capitan")) return "capitan";
            if (s.Contains("cansado")) return "minero_cansado";
            if (s.Contains("principiante")) return "minero_principiante";
            if (s.StartsWith("sistema") || s.StartsWith("teléfono") || s.StartsWith("telefono") || s.StartsWith("carta") || s.StartsWith("altar") || s.StartsWith("encargo") || s.StartsWith("pausa") || s.StartsWith("interacción") || s.StartsWith("habilidades") || s.StartsWith("reembolso") || s.StartsWith("consumibles") || s.StartsWith("guardar") || s.StartsWith("salir") || s.StartsWith("inventario") || s.StartsWith("afterglow")) return null;
            return "minero_veterano";
        }
    }

    /// <summary>Marca vacía (compatibilidad).</summary>
    public sealed class AgFade : MonoBehaviour { }

    /// <summary>
    /// Música elegida por el diseñador (C29-17, C29-18, 30 nov): inicio «Lámpara al amanecer»; prólogo y casa «Casa tibia»;
    /// niveles 1, 3 y 6 «La veta en tres»; 2 y 5 «Pico y farol»; 4 «Pico y farol» en la oscuridad; vagoneta «Rieles al rojo»;
    /// PerforAudora «Taladro en la roca»; reto de los botones de N3 «Contrarreloj» (1 dic); Game Over «Lámpara que se apaga». Pueblo y acceso: «Casa tibia»; selector: la del inicio.
    /// </summary>
    public static class AgMusicDirector
    {
        public static readonly Dictionary<int, string> Levels = new Dictionary<int, string> { { 1, "base_B_completa" }, { 2, "base_A_completa" }, { 3, "base_B_completa" }, { 4, "base_A_N4_completa" }, { 5, "base_A_completa" }, { 6, "base_B_completa" } };
        public static bool GameOver;
        /// <summary>1 dic: pieza fija mientras dura una escena (presentación del jefe); sin bucle si empieza por «presentacion».</summary>
        public static string Override;
        static float next; static M01Dialogue dialogue; static string sceneName;
        public static string Choose()
        {
            if (GameOver) return "gameover_A";
            if (!string.IsNullOrEmpty(Override)) return Override;
            string n = SceneManager.GetActiveScene().name;
            if (n == "M01_MENU" || n == "M01_MAPA") return "inicio_A";
            if (n.StartsWith("PRO_") || n == "M01_PUEBLO" || n == "M01_ACCESO") return "prologo_A";
            if (n.Length >= 3 && n[0] == 'N' && char.IsDigit(n[1]) && char.IsDigit(n[2]))
            {
                int level = (n[1] - '0') * 10 + (n[2] - '0');
                // 1 dic (diseñador eligió la opción A): «Contrarreloj» mientras corre el reloj del reto de los cinco botones.
                if (level == 3) { var trial = Object.FindAnyObjectByType<M01ButtonTrial>(); if (trial && (trial.Current == M01ButtonTrial.State.Running || trial.Current == M01ButtonTrial.State.Escaping)) return "botones_A"; }
                if (level == 5) { var ride = Object.FindAnyObjectByType<M01MineCartRide>(); if (ride && ride.isActiveAndEnabled && !ride.Finished) return "vagoneta_A_completa"; }
                if (level == 6) { var arena = Object.FindAnyObjectByType<M01BossArena>(); if (arena && arena.isActiveAndEnabled && !arena.Won && !M01Session.Instance.data.events.Contains("N6.VICTORIA") && arena.Phase > 0) return "jefe_A_completa"; }
                return Levels.TryGetValue(level, out var id) ? id : "base_A_completa";
            }
            return null;
        }
        public static void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .25f;
            var a = AgAudio.Instance; string want = Choose();
            if (want != null) AgAudio.Music(want, want != "gameover_A" && !want.StartsWith("presentacion"));
            if (!dialogue || sceneName != SceneManager.GetActiveScene().name) { dialogue = Object.FindAnyObjectByType<M01Dialogue>(); sceneName = SceneManager.GetActiveScene().name; }
            AgAudio.Duck(dialogue && dialogue.CurrentSpeaker != null && dialogue.InConversation);
            AgAudio.Zone(sceneName == "N04S06" ? .4f : 1);
        }
    }
}
