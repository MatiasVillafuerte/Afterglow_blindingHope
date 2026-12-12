using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3, S06): dos grupos de cristal que se alternan solos al compás.
    /// Fase de <see cref="phase"/> s: el grupo activo sostiene toda la fase y parpadea desde <see cref="blinkFrom"/>.
    /// El grupo 1 («Sol») empieza activo al cargar la sala. Pulso audible cada 60/<see cref="bpm"/> s,
    /// avisos agudos en los pulsos de <see cref="warnAt"/> y un acorde distinto en cada cambio.
    /// </summary>
    public sealed class M01RhythmCrystals : MonoBehaviour
    {
        public float phase = 3, blinkFrom = 2, bpm = 120; public float[] warnAt = { 2f, 2.5f };
        public Collider[] sunColliders, moonColliders; public Renderer[] sunBodies, moonBodies;
        public AudioSource audioSource;
        float clock; int lastBeat = -1; AudioClip tick, warn, change;
        public bool SunActive => ((int)(clock / phase)) % 2 == 0;
        public float PhaseTime => clock % phase;
        public float Clock => clock;

        void Start()
        {
            if (!audioSource) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0; audioSource.volume = .55f; }
            tick = Tone("Pulso", 660, .05f, .25f); warn = Tone("Aviso", 1320, .09f, .5f); change = Tone("Cambio", 880, .16f, .55f, 1320);
            Apply();
        }

        static AudioClip Tone(string name, float f, float len, float vol, float f2 = 0)
        {
            int rate = 44100, n = (int)(rate * len); var data = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)rate, env = Mathf.Exp(-t * 18) * vol; data[i] = env * (Mathf.Sin(2 * Mathf.PI * f * t) + (f2 > 0 ? .7f * Mathf.Sin(2 * Mathf.PI * f2 * t) : 0)); }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }

        void Update()
        {
            if (Time.timeScale == 0) return;
            clock += Time.deltaTime;
            float beatLen = 60f / bpm; int beat = Mathf.FloorToInt(clock / beatLen);
            if (beat != lastBeat)
            {
                lastBeat = beat; float t = (beat * beatLen) % phase;
                bool isChange = t < 1e-3f || phase - t < 1e-3f, isWarn = false;
                foreach (var w in warnAt) if (Mathf.Abs(t - w) < 1e-3f) isWarn = true;
                if (Afterglow.UI.AgRoot.Active) Afterglow.UI.AgAudio.Sfx(isChange ? "cristal_cambio" : isWarn ? "cristal_aviso" : "cristal_pulso");   // 30 nov (S3)
                else if (audioSource) audioSource.PlayOneShot(isChange ? change : isWarn ? warn : tick);
            }
            Apply();
        }

        void Apply()
        {
            bool sun = SunActive; bool blink = PhaseTime >= blinkFrom; bool on = !blink || ((int)((PhaseTime - blinkFrom) * 8)) % 2 == 0;
            Set(sunColliders, sunBodies, sun, on); Set(moonColliders, moonBodies, !sun, on);
        }

        static void Set(Collider[] cols, Renderer[] bodies, bool active, bool visible)
        {
            if (cols != null) foreach (var c in cols) if (c) c.enabled = active;
            if (bodies != null) foreach (var r in bodies) if (r) r.enabled = active && visible;
        }

        /// <summary>Solo para pruebas: fija el reloj.</summary>
        public void SetClock(float t) { clock = t; lastBeat = Mathf.FloorToInt(t / (60f / bpm)); Apply(); }
    }
}
