using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 2 dic 2026 (diseñador): parallax del recorrido en vagoneta de N5, opción A «interior de mina», aprobada en la demo
    /// Tools/Prototipos/Parallax. Es un traslado directo de esa demo:
    /// · Las capas son láminas UNIDAS A LA CÁMARA (sprites hijos de la cámara, de cara a ella). La perspectiva no les añade
    ///   movimiento propio, así que el parallax no se aplica dos veces: cada capa se desplaza f veces lo que se mueve la cámara
    ///   sobre las vías (f = 1), igual que en la demo. Detrás de toda la escena (a 158–170 m de la cámara) van el fondo remoto,
    ///   el relieve, la roca intermedia, el hito de la sección y los rayos; el primer plano (f = 1,7) va a 4 m, delante de la
    ///   vagoneta, y no cruza la banda de juego.
    /// · Las piezas son PNG de Resources/Parallax/N5A (exportadas de la maqueta aprobada; se sustituirán por las ilustraciones
    ///   finales con el mismo nombre y tamaño) y su disposición está en Resources/Parallax/N5A/capas.json.
    /// · Lo añade M01MineCartRide.Start en N05S02–N05S07; no se edita ninguna escena. Cada escena muestra el hito de su sección.
    /// No toca la vía, los obstáculos, la velocidad, las colisiones ni los minerales.
    /// </summary>
    public sealed class M01Parallax : MonoBehaviour
    {
        /// <summary>Interruptores (pruebas y comparación). Primer plano «suave» por defecto, como se propuso para N5.</summary>
        public static bool Enabled = true, PrimerPlanoMarcado = false;

        [Serializable] public class Pieza { public string img; public float x, y, ax, ay, w, h; public bool interior; }
        [Serializable] public class Capa { public string id, nombre; public float f, periodo; public bool delante, opaca; public List<Pieza> piezas = new List<Pieza>(); }
        [Serializable] public class Vagonetas { public List<float> ini = new List<float>(); public float fin, pantalla, sep; }
        [Serializable] public class Hito { public string seccion, texto, img; public float f, y, ax, ay, w, h, tiempo; public Vagonetas vagonetas; public List<string> fotogramas = new List<string>(); }
        [Serializable] public class Rayo { public string img; public float f, periodo, separacion, desfase; public List<float> alfa = new List<float>(); }
        [Serializable] public class PrimerPlano { public Capa suave, marcada; }
        [Serializable] public class Datos { public float alto = 1080, velocidadReferencia = 642; public List<Capa> capas = new List<Capa>(); public PrimerPlano primerPlano; public Rayo rayo; public List<Hito> hitos = new List<Hito>(); public List<string> vagonetaLejana = new List<string>(); }

        const string Carpeta = "Parallax/N5A/";
        const float H = 1080;

        /// <summary>Una capa construida: f, distancia a la cámara, período y las copias de cada pieza.</summary>
        sealed class Lamina { public float f, d, periodo; public Transform raiz; public List<(Pieza p, List<SpriteRenderer> copias)> piezas = new List<(Pieza, List<SpriteRenderer>)>(); }

        public static Datos Cargar()
        {
            var json = Resources.Load<TextAsset>(Carpeta + "capas"); return json ? JsonUtility.FromJson<Datos>(json.text) : null;
        }

        /// <summary>La añade la vagoneta de N5 al empezar la escena (sceneIndex 0–5 = N05S02–N05S07).</summary>
        public static M01Parallax Attach(int seccion)
        {
            if (!Enabled) return null;
            var cam = Camera.main; if (!cam) return null;
            var datos = Cargar(); if (datos == null) { Debug.LogWarning("M01Parallax: falta Resources/" + Carpeta + "capas.json"); return null; }
            var go = new GameObject("Parallax N5 · opción A"); go.transform.SetParent(cam.transform, false);
            var p = go.AddComponent<M01Parallax>(); p.cam = cam; p.datos = datos; p.seccion = Mathf.Clamp(seccion, 0, datos.hitos.Count - 1); p.Construir();
            return p;
        }

        Camera cam; Datos datos; int seccion; float camX0, camY0; bool origen;
        readonly List<Lamina> laminas = new List<Lamina>(); Lamina primerPlano;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        SpriteRenderer hito; Hito hitoDatos; Sprite[] cascada; readonly List<SpriteRenderer> vagonetas = new List<SpriteRenderer>(); Sprite[] ruedas;
        readonly List<SpriteRenderer> rayos = new List<SpriteRenderer>(); readonly List<(SpriteRenderer r, Vector4 v)> polvo = new List<(SpriteRenderer, Vector4)>();
        float hitoD;

        /// <summary>Píxeles virtuales (1080 de alto) por metro en el plano de las vías: 1080 / (2·17,1·tan 19°) ≈ 91,7.</summary>
        public float PxPorMetro => H / (2f * RideDistance * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
        float RideDistance { get { var ac = cam.GetComponent<AfterglowCamera>(); return ac ? ac.rideDistance : 17.1f; } }
        float Ancho => H * cam.aspect;
        /// <summary>Desplazamiento de la cámara en píxeles virtuales desde que empezó la escena (lo que en la demo es camX).</summary>
        public float CamX => (cam.transform.position.x - camX0) * PxPorMetro;
        public int Piezas => GetComponentsInChildren<SpriteRenderer>(true).Length;
        public string HitoActual => hitoDatos != null ? hitoDatos.seccion + " · " + hitoDatos.texto : "";

        Sprite S(string nombre)
        {
            if (sprites.TryGetValue(nombre, out var s)) return s;
            var tex = Resources.Load<Texture2D>(Carpeta + nombre);
            if (!tex) { Debug.LogWarning("M01Parallax: falta la imagen " + nombre); sprites[nombre] = null; return null; }
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0, 1), 1f, 0, SpriteMeshType.FullRect); s.name = nombre;
            sprites[nombre] = s; return s;
        }
        SpriteRenderer Nuevo(Transform padre, string nombre, int orden)
        {
            var go = new GameObject(nombre); go.transform.SetParent(padre, false); go.layer = gameObject.layer;
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = S(nombre); r.sortingOrder = orden; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        void Construir()
        {
            // distancias a la cámara: detrás de toda la escena (recorte lejano 180 m) y, el primer plano, delante de la vagoneta
            float[] d = { 170, 166, 162, 160 };
            for (int i = 0; i < datos.capas.Count; i++) laminas.Add(Hacer(datos.capas[i], d[Mathf.Min(i, d.Length - 1)], -300 + i * 10));
            var fp = PrimerPlanoMarcado ? datos.primerPlano.marcada : datos.primerPlano.suave;
            if (fp != null && fp.piezas.Count > 0) { primerPlano = Hacer(fp, 4f, 900); }
            // hito de la sección: entre la capa de f inmediatamente menor y la siguiente
            hitoDatos = datos.hitos.Count > seccion ? datos.hitos[seccion] : null;
            if (hitoDatos != null)
            {
                hitoD = 168; for (int i = 0; i < datos.capas.Count; i++) if (datos.capas[i].f <= hitoDatos.f) hitoD = d[Mathf.Min(i, d.Length - 1)] - 1.5f;
                hito = Nuevo(transform, hitoDatos.img, -250); hito.name = "Hito " + hitoDatos.seccion;
                if (hitoDatos.fotogramas != null && hitoDatos.fotogramas.Count > 0) { cascada = new Sprite[hitoDatos.fotogramas.Count]; for (int i = 0; i < cascada.Length; i++) cascada[i] = S(hitoDatos.fotogramas[i]); }
                if (hitoDatos.vagonetas != null && hitoDatos.vagonetas.ini != null && hitoDatos.vagonetas.ini.Count > 0)
                {
                    ruedas = new Sprite[datos.vagonetaLejana.Count]; for (int i = 0; i < ruedas.Length; i++) ruedas[i] = S(datos.vagonetaLejana[i]);
                    for (int i = 0; i < hitoDatos.vagonetas.ini.Count; i++) { var v = Nuevo(transform, datos.vagonetaLejana[0], -249); v.name = "Vagoneta lejana " + (i + 1); vagonetas.Add(v); }
                }
            }
            // ambiente: rayos de luz desde las grietas del techo (f 0,55) y motas de polvo
            if (datos.rayo != null && !string.IsNullOrEmpty(datos.rayo.img))
                for (int i = 0; i < 4; i++) { var r = Nuevo(transform, datos.rayo.img, -240); r.name = "Rayo " + (i + 1); rayos.Add(r); }
            var mota = Mota(); var rnd = new System.Random(77);
            for (int i = 0; i < 46; i++)
            {
                var go = new GameObject("Mota"); go.transform.SetParent(transform, false); var r = go.AddComponent<SpriteRenderer>(); r.sprite = mota; r.sortingOrder = -239;
                polvo.Add((r, new Vector4((float)rnd.NextDouble() * 2600, (float)rnd.NextDouble() * H, 8 + (float)rnd.NextDouble() * 18, (float)rnd.NextDouble() * 6)));
            }
        }
        Lamina Hacer(Capa c, float dist, int orden)
        {
            var l = new Lamina { f = c.f, d = dist, periodo = c.periodo }; l.raiz = new GameObject(c.id + " · " + c.nombre + " (f " + c.f + ")").transform; l.raiz.SetParent(transform, false);
            foreach (var p in c.piezas)
            {
                int n = c.periodo > 0 ? Mathf.CeilToInt(2600f / c.periodo) + 2 : 1; var copias = new List<SpriteRenderer>();
                for (int k = 0; k < n; k++) copias.Add(Nuevo(l.raiz, p.img, orden));
                l.piezas.Add((p, copias));
            }
            return l;
        }
        static Sprite Mota()
        {
            var t = new Texture2D(8, 8, TextureFormat.RGBA32, false); var c = new Color32[64];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { float dx = x - 3.5f, dy = y - 3.5f; byte a = (byte)(Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) / 3.8f) * 255); c[y * 8 + x] = new Color32(255, 217, 138, a); }
            t.SetPixels32(c); t.Apply(); return Sprite.Create(t, new Rect(0, 0, 8, 8), new Vector2(.5f, .5f), 1f);
        }

        /// <summary>Coloca un sprite (ancla arriba a la izquierda) en píxeles virtuales de pantalla, a la distancia d.</summary>
        void Poner(SpriteRenderer r, float xPx, float yPx, float d)
        {
            float k = 2f * d * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / H;
            r.transform.localPosition = new Vector3((xPx - Ancho * .5f) * k, -(yPx - H * .5f) * k, d);
            r.transform.localRotation = Quaternion.identity; r.transform.localScale = new Vector3(k, k, 1);
        }

        void LateUpdate()
        {
            if (!cam) return;
            if (!origen) { camX0 = cam.transform.position.x; camY0 = cam.transform.position.y; origen = true; }
            float camX = CamX, camY = (cam.transform.position.y - camY0) * PxPorMetro, t = Time.time, W = Ancho;
            foreach (var l in laminas) Colocar(l, camX, camY, W);
            if (primerPlano != null) Colocar(primerPlano, camX, camY, W);
            if (hito)
            {
                float hf = hitoDatos.f, x0 = hitoDatos.tiempo * datos.velocidadReferencia * hf + W * .5f - camX * hf - hitoDatos.ax, y0 = hitoDatos.y - hitoDatos.ay + camY * hf;
                if (cascada != null) hito.sprite = cascada[(int)(t * 8) % cascada.Length];
                Poner(hito, x0, y0, hitoD);
                // vagonetas lejanas: avanzan con nosotros (quietas en pantalla) hasta el tope de su vía y luego se quedan atrás
                var vg = hitoDatos.vagonetas;
                for (int i = 0; i < vagonetas.Count; i++)
                {
                    float ini = vg.ini[i], fin = vg.fin + i * vg.sep, loc = Mathf.Max(ini, Mathf.Min(fin, vg.pantalla + i * vg.sep - x0)); bool mueve = loc > ini && loc < fin;
                    if (ruedas != null && ruedas.Length > 0) vagonetas[i].sprite = ruedas[mueve ? (int)(t * 12) % ruedas.Length : 0];
                    Poner(vagonetas[i], x0 + loc - 55, y0 + 14 - 52, hitoD - .2f);
                }
            }
            if (rayos.Count > 0)
            {
                var ry = datos.rayo; float off = camX * ry.f;
                for (int i = 0; i < rayos.Count; i++)
                {
                    float x = Mod(i * ry.separacion + ry.desfase - off, ry.periodo) - 300, a = .05f + .04f * Mathf.Sin(t * .7f + i * 1.7f);
                    rayos[i].color = new Color(1, 1, 1, Mathf.Clamp01(a * 2 / .26f)); Poner(rayos[i], x, camY * ry.f, 158);
                }
            }
            float offP = camX * .55f;
            foreach (var (r, v) in polvo)
            {
                float x = Mod(v.x - offP + Mathf.Sin(t * .3f + v.w) * 30, 2600) - 340, y = Mod(v.y - t * v.z, H);
                r.color = new Color(1, 1, 1, .25f + .25f * Mathf.Sin(t * 1.3f + v.w)); Poner(r, x, y, 157);
                float k = 2f * 157 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / H; r.transform.localScale = Vector3.one * k * (1.5f + (int)(v.w * 10) % 3) * .5f;
            }
        }
        void Colocar(Lamina l, float camX, float camY, float W)
        {
            float off = camX * l.f;
            foreach (var (p, copias) in l.piezas)
            {
                float x = p.x - off - p.ax, y = p.y - p.ay + camY * l.f;
                if (l.periodo > 0)
                {
                    x = Mod(x, l.periodo); int k0 = -1;
                    for (int i = 0; i < copias.Count; i++) { float xx = x + (k0 + i) * l.periodo; bool vis = xx < W + 50 && xx + p.w > -50; copias[i].enabled = vis; if (vis) Poner(copias[i], xx, y, l.d); }
                }
                else { bool vis = x < W + 50 && x + p.w > -50; copias[0].enabled = vis; if (vis) Poner(copias[0], x, y, l.d); }
            }
        }
        static float Mod(float a, float m) => ((a % m) + m) % m;
    }
}
