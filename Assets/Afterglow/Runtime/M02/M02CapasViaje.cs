using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M02
{
    /// <summary>
    /// 2 dic 2026: capas del viaje a las cataratas (traslado de Tools/Prototipos/Parallax, modo «Viaje», aceptado por el
    /// diseñador). Datos en Resources/Parallax/Viaje/capas.json; piezas PNG del mismo directorio (maqueta procedural hasta tener
    /// las ilustraciones finales con el mismo nombre). Todo va unido a la cámara: el «plano de acción» (techo y suelo del túnel,
    /// vía, caballete y cueva) a 148–150 m y el resto detrás; el primer plano a 4 m, delante de la vagoneta 3D.
    /// La posición de cada capa depende solo de u (fracción del recorrido): camX = distancia(u), como en la demo. Sin zoom de
    /// cámara (la demo abría el encuadre en la revelación; en Unity se mantiene fijo para no deformar la vagoneta 3D).
    /// </summary>
    public sealed class M02CapasViaje : MonoBehaviour
    {
        [Serializable] public class Cascada { public float dx, w; public string img; }
        [Serializable] public class Pieza { public string img; public float x, y, ax, ay, w, h; public bool interior; public Cascada cascada; }
        [Serializable] public class Capa { public string id, nombre; public float f, periodo; public bool delante, opaca; public List<Pieza> piezas = new List<Pieza>(); }
        [Serializable] public class PrimerPlano { public Capa suave, marcada; }
        [Serializable] public class RayoFrio { public string img; public List<float> banda = new List<float>(); }
        [Serializable] public class CascadaLejana { public float x, y, w; public string cascada; }
        [Serializable] public class Fotogramas { public string clave; public List<string> fotogramas = new List<string>(); }
        [Serializable] public class Desplaza { public float a, b, c, d, px; }
        [Serializable]
        public class Datos
        {
            public float alto = 1080, duracion = 38, carroX = 820, railY = 712, tunelFin, cuevaX; public List<float> distancia = new List<float>();
            public Desplaza desplazaCarro; public List<Capa> capas = new List<Capa>(); public PrimerPlano primerPlano; public string cielo, bruma, via, caballete, cueva;
            public RayoFrio rayoFrio; public List<CascadaLejana> cascadasLejanas = new List<CascadaLejana>(); public List<Fotogramas> cascadas = new List<Fotogramas>();
        }
        public static bool PrimerPlanoMarcado = false;
        const string Carpeta = "Parallax/Viaje/"; const float H = 1080;

        Camera cam; Datos datos; readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly List<(Capa c, float d, List<SpriteRenderer> r)> capas = new List<(Capa, float, List<SpriteRenderer>)>();
        readonly Dictionary<string, Sprite[]> cascadas = new Dictionary<string, Sprite[]>();
        readonly List<(SpriteRenderer r, CascadaLejana c)> lejanas = new List<(SpriteRenderer, CascadaLejana)>();
        readonly List<(SpriteRenderer r, Pieza p)> monumentales = new List<(SpriteRenderer, Pieza)>();
        SpriteRenderer cielo, cueva, brumaL0, brumaL1; readonly List<SpriteRenderer> via = new List<SpriteRenderer>(), caballete = new List<SpriteRenderer>(), rayos = new List<SpriteRenderer>(), polvo = new List<SpriteRenderer>();
        Sprite poste; Vector4[] motas;

        public float Duracion => datos.duracion; public float RailY => datos.railY; public float Ancho => H * cam.aspect;
        public float PxPorMetro => H / (2f * 17.1f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
        public float U { get; private set; }
        public int Piezas => GetComponentsInChildren<SpriteRenderer>(true).Length;

        public static M02CapasViaje Crear(Camera cam)
        {
            var json = Resources.Load<TextAsset>(Carpeta + "capas"); if (!json || !cam) return null;
            var go = new GameObject("Capas del viaje"); go.transform.SetParent(cam.transform, false);
            var c = go.AddComponent<M02CapasViaje>(); c.cam = cam; c.datos = JsonUtility.FromJson<Datos>(json.text); c.Construir(); return c;
        }
        public void Destruir() { gameObject.SetActive(false); Destroy(gameObject); }

        Sprite S(string n, Rect? sub = null)
        {
            if (string.IsNullOrEmpty(n)) return null; string k = sub.HasValue ? n + sub.Value : n; if (sprites.TryGetValue(k, out var s)) return s;
            var tex = Resources.Load<Texture2D>(Carpeta + n); if (!tex) { Debug.LogWarning("M02CapasViaje: falta " + n); return sprites[k] = null; }
            var r = sub ?? new Rect(0, 0, tex.width, tex.height);
            s = Sprite.Create(tex, r, new Vector2(0, 1), 1f, 0, SpriteMeshType.FullRect); return sprites[k] = s;
        }
        SpriteRenderer R(string nombre, Sprite s, int orden) { var go = new GameObject(nombre); go.transform.SetParent(transform, false); var r = go.AddComponent<SpriteRenderer>(); r.sprite = s; r.sortingOrder = orden; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r; }

        void Construir()
        {
            foreach (var f in datos.cascadas) { var a = new Sprite[f.fotogramas.Count]; for (int i = 0; i < a.Length; i++) a[i] = S(f.fotogramas[i]); cascadas[f.clave] = a; }
            cielo = R("Cielo", S(datos.cielo), -400);
            float[] dist = { 170, 166, 162, 160, 150 };
            for (int i = 0; i < datos.capas.Count; i++)
            {
                var c = datos.capas[i]; float d = c.id == "T" ? 150 : dist[Mathf.Min(i, 3)]; var lista = new List<SpriteRenderer>();
                foreach (var p in c.piezas) { var r = R(c.id + " · " + p.img, S(p.img), -390 + i * 10); lista.Add(r); if (p.cascada != null && !string.IsNullOrEmpty(p.cascada.img)) monumentales.Add((R("Cascada", null, -385 + i * 10), p)); }
                capas.Add((c, d, lista));
                if (c.id == "L0") { foreach (var l in datos.cascadasLejanas) lejanas.Add((R("Cascada lejana", null, -385), l)); brumaL0 = R("Bruma L0", S(datos.bruma), -384); }
                if (c.id == "L1") brumaL1 = R("Bruma L1", S(datos.bruma), -374);
            }
            var fp = PrimerPlanoMarcado ? datos.primerPlano.marcada : datos.primerPlano.suave;
            if (fp != null) { var lista = new List<SpriteRenderer>(); foreach (var p in fp.piezas) lista.Add(R("L4 · " + p.img, S(p.img), 900)); capas.Add((fp, 4, lista)); }
            for (int i = 0; i < 3; i++) via.Add(R("Vía", S(datos.via), -300));
            var tc = Resources.Load<Texture2D>(Carpeta + datos.caballete); if (tc) poste = S(datos.caballete, new Rect(0, 0, 160, tc.height));
            for (int i = 0; i < 16; i++) caballete.Add(R("Caballete", poste, -301));
            cueva = R("Cueva del Mundo 2", S(datos.cueva), -299);
            if (datos.rayoFrio != null) for (int i = 0; i < 3; i++) rayos.Add(R("Rayo frío", S(datos.rayoFrio.img), -350));
            var mota = Mota(); var rnd = new System.Random(77); motas = new Vector4[40];
            for (int i = 0; i < motas.Length; i++) { polvo.Add(R("Mota", mota, -340)); motas[i] = new Vector4((float)rnd.NextDouble() * 2600, (float)rnd.NextDouble() * H, 8 + (float)rnd.NextDouble() * 18, (float)rnd.NextDouble() * 6); }
        }
        static Sprite Mota()
        {
            var t = new Texture2D(8, 8, TextureFormat.RGBA32, false); var c = new Color32[64];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { float dx = x - 3.5f, dy = y - 3.5f; c[y * 8 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) / 3.8f) * 255)); }
            t.SetPixels32(c); t.Apply(); return Sprite.Create(t, new Rect(0, 0, 8, 8), new Vector2(0, 1), 1f);
        }

        /// <summary>Distancia recorrida en px virtuales del plano de acción para la fracción u (tabla de la demo, 601 muestras).</summary>
        public float D(float u) { var t = datos.distancia; float k = Mathf.Clamp01(u) * (t.Count - 1); int i = Mathf.Min(t.Count - 2, (int)k); return Mathf.Lerp(t[i], t[i + 1], k - i); }
        public float CarroX(float u) { var b = datos.desplazaCarro; return datos.carroX - (b != null ? b.px * Banda(u, b.a, b.b, b.c, b.d) : 0); }
        public static float Banda(float u, float a, float b, float c, float d) { if (u <= a || u >= d) return 0; if (u < b) return (u - a) / (b - a); if (u <= c) return 1; return (d - u) / (d - c); }

        void Poner(SpriteRenderer r, float x, float y, float d, float escalaX = 1, float escalaY = 1)
        {
            float k = 2f * d * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / H;
            r.transform.localPosition = new Vector3((x - Ancho * .5f) * k, -(y - H * .5f) * k, d); r.transform.localRotation = Quaternion.identity; r.transform.localScale = new Vector3(k * escalaX, k * escalaY, 1);
        }
        bool Visible(float x, float w) => x < Ancho + 50 && x + w > -50;

        /// <summary>Coloca todo para la fracción u del recorrido (t: segundos, para las animaciones).</summary>
        public void Fijar(float u, float t)
        {
            U = u; float camX = D(u), W = Ancho;
            Poner(cielo, 0, 0, 175, W / 1920f, 1);
            foreach (var (c, d, lista) in capas)
                for (int i = 0; i < c.piezas.Count; i++) { var p = c.piezas[i]; float x = p.x - camX * c.f - p.ax, y = p.y - p.ay; bool v = Visible(x, p.w); lista[i].enabled = v; if (v) Poner(lista[i], x, y, d); }
            // cascadas animadas (8 fotogramas/s) y bruma
            int fr = (int)(t * 8);
            float x0 = -340 + D(.5f) * .03f - camX * .03f;
            foreach (var (r, l) in lejanas) { if (cascadas.TryGetValue(l.cascada, out var a) && a.Length > 0) r.sprite = a[fr % a.Length]; Poner(r, x0 + l.x - l.w * .1f - 2, l.y, 169); }
            if (brumaL0) { brumaL0.color = new Color(1, 1, 1, .4f); Poner(brumaL0, -200, 740, 168.5f, 2300 / 1200f, 1); }
            foreach (var (r, p) in monumentales) { float X = p.x - camX * .14f + p.cascada.dx; bool v = X > -700 && X < W + 700; r.enabled = v; if (!v) continue; if (cascadas.TryGetValue(p.cascada.img, out var a) && a.Length > 0) r.sprite = a[(fr + 2) % a.Length]; Poner(r, X - p.cascada.w * .1f - 2, 150, 165.5f); }
            if (brumaL1) { brumaL1.color = new Color(1, 1, 1, .45f); Poner(brumaL1, -700, 820, 165, 3300 / 1200f, 340 / 300f); }
            // rayos fríos del umbral
            float vis = datos.rayoFrio != null && datos.rayoFrio.banda.Count == 4 ? Banda(u, datos.rayoFrio.banda[0], datos.rayoFrio.banda[1], datos.rayoFrio.banda[2], datos.rayoFrio.banda[3]) : 0;
            for (int i = 0; i < rayos.Count; i++) { rayos[i].enabled = vis > 0; if (vis <= 0) continue; rayos[i].color = new Color(1, 1, 1, vis * .67f); Poner(rayos[i], 300 + i * 600 + Mathf.Sin(t * .5f + i) * 40, 0, 161.5f); }
            // polvo: ámbar en la mina, frío en el umbral; desaparece en el desfiladero
            float m = 1 - Banda(u, .3f, .38f, .9f, 1.1f); var col = u < .25f ? new Color(1f, .85f, .54f) : new Color(.84f, .95f, 1f);
            for (int i = 0; i < polvo.Count; i++) { var v4 = motas[i]; polvo[i].enabled = m > 0; if (m <= 0) continue; float x = Mod(v4.x - camX * .55f + Mathf.Sin(t * .3f + v4.w) * 40, 2600) - 340, y = Mod(v4.y - t * v4.z, H); col.a = m * (.25f + .25f * Mathf.Sin(t * 1.3f + v4.w)); polvo[i].color = col; Poner(polvo[i], x, y, 159, .4f * (1 + i % 3), .4f * (1 + i % 3)); }
            // vía en todo el ancho; caballete solo entre la boca del túnel y la cueva
            float vx = -Mod(camX, 1600); for (int i = 0; i < via.Count; i++) Poner(via[i], vx + i * 1600, datos.railY, 149.5f);
            float a0 = datos.tunelFin - 420 - camX, a1 = datos.cuevaX + 300 - camX, px0 = -Mod(camX, 160) - 160; int n = 0;
            for (float x = px0; x < W + 160 && n < caballete.Count; x += 160) { bool v = poste && x + 160 > a0 && x < a1; if (!v) continue; caballete[n].enabled = true; Poner(caballete[n++], x, datos.railY, 149.8f); }
            for (; n < caballete.Count; n++) caballete[n].enabled = false;
            float cx = datos.cuevaX - camX; cueva.enabled = cx < W + 50 && cx > -4450; if (cueva.enabled) Poner(cueva, cx, 0, 149);
        }
        static float Mod(float a, float m) => ((a % m) + m) % m;
    }
}
