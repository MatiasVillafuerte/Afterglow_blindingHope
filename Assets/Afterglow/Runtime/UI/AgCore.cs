using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Afterglow.UI
{
    /// <summary>
    /// Interfaz de Afterglow (30 nov 2026): la versión 2 del prototipo de navegador (Tools/Prototipos/UI_Audio/index.html),
    /// aprobada por el diseñador, llevada a Unity sin cambios. Composición de Aventura ilustrada; modo claro (Aventura tal
    /// cual) y modo oscuro (colores de Combinación). Medidas en píxeles de un escenario de 1920×1080, como el CSS.
    /// Ajustes guardados en PlayerPrefs (no en la partida): volúmenes, murmullos, velocidad del texto y modo.
    /// </summary>
    public static class AgSettings
    {
        static bool loaded; static bool dark, murmurs = true; static float music = .75f, sfx = .8f, voice = .7f; static int textSpeed = 1;
        public const float Master = .9f;
        public static event Action Changed;
        static void Load()
        {
            if (loaded) return; loaded = true;
            dark = PlayerPrefs.GetInt("ag.modo.oscuro", 0) == 1; murmurs = PlayerPrefs.GetInt("ag.murmullos", 1) == 1;
            music = PlayerPrefs.GetFloat("ag.vol.musica", .75f); sfx = PlayerPrefs.GetFloat("ag.vol.efectos", .8f); voice = PlayerPrefs.GetFloat("ag.vol.murmullos", .7f);
            textSpeed = Mathf.Clamp(PlayerPrefs.GetInt("ag.texto.velocidad", 1), 0, 2);
        }
        static void Save() { PlayerPrefs.SetInt("ag.modo.oscuro", dark ? 1 : 0); PlayerPrefs.SetInt("ag.murmullos", murmurs ? 1 : 0); PlayerPrefs.SetFloat("ag.vol.musica", music); PlayerPrefs.SetFloat("ag.vol.efectos", sfx); PlayerPrefs.SetFloat("ag.vol.murmullos", voice); PlayerPrefs.SetInt("ag.texto.velocidad", textSpeed); PlayerPrefs.Save(); Changed?.Invoke(); }
        public static bool Dark { get { Load(); return dark; } set { Load(); dark = value; Save(); } }
        public static bool Murmurs { get { Load(); return murmurs; } set { Load(); murmurs = value; Save(); } }
        /// <summary>0 lenta, 1 normal, 2 rápida (42, 28 y 16 ms por letra, como el prototipo).</summary>
        public static int TextSpeed { get { Load(); return textSpeed; } set { Load(); textSpeed = Mathf.Clamp(value, 0, 2); Save(); } }
        public static float CharactersPerSecond => 1000f / new[] { 42f, 28f, 16f }[TextSpeed];
        public static float Volume(string kind) { Load(); return kind == "music" ? music : kind == "sfx" ? sfx : kind == "voice" ? voice : Master; }
        public static void SetVolume(string kind, float v) { Load(); v = Mathf.Round(Mathf.Clamp01(v) * 20) / 20; if (kind == "music") music = v; else if (kind == "sfx") sfx = v; else if (kind == "voice") voice = v; Save(); }
        /// <summary>Curva perceptiva del prototipo: el control se eleva al cuadrado.</summary>
        public static float Gain(string kind) { float v = Volume(kind); return v * v * Master * Master; }
    }

    /// <summary>Colores de cada modo, copiados de css/v2-claro.css y css/v2-oscuro.css.</summary>
    public sealed class AgPalette
    {
        public Color tinta, fondo, papel, casco, chaleco, gema, alerta, sombra, texto, titulos, hover, foco, primario, item, itemSel, puntoSel, pista, pistaActiva, pistaTexto, pistaActivaTexto, pistaBorde,
            barra, vida, exp, nodo, nodoAdq, nodoMax, nodoBloq, nodoBloqTexto, nodoBloqBorde, enlace, enlaceOn, tronco, rama, ramaBorde, retrato, retratoBorde, retratoSel, retratoSelBorde,
            panelPersonaje, panelPersonajeTexto, panelPersonajeBorde, miembroActivo, velo, menuFondo, kbd, kbdTexto, kbdBorde, dinero, dineroTexto, estado, estadoTexto, aviso, inicioVelo1, inicioVelo2, inicioVelo3,
            mota, goFondo, goFondo2, goBrillo, goTitulo, goTexto, brasa, flecha;
        public bool dark;
        public static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        public static readonly AgPalette Claro = new AgPalette
        {
            dark = false, tinta = H("#3b2a1e"), fondo = H("#e9cf9c"), papel = H("#fff7e6"), casco = H("#f2b33d"), chaleco = H("#1f5e5b"), gema = H("#8b5cc9"), alerta = H("#c8553d"),
            sombra = H("#3b2a1e"), texto = H("#3b2a1e"), titulos = H("#3b2a1e"), hover = H("#fff0cc"), foco = H("#f2b33d"), primario = H("#f2b33d"), item = H("#fffdf6"), itemSel = H("#ffe3a3"), puntoSel = H("#1f5e5b"),
            pista = H("#fff7e6"), pistaActiva = H("#f2b33d"), pistaTexto = H("#3b2a1e"), pistaActivaTexto = H("#3b2a1e"), pistaBorde = H("#3b2a1e"),
            barra = H("#e6d6b3"), vida = H("#c8553d"), exp = H("#1f5e5b"), nodo = H("#fff7e6"), nodoAdq = H("#cfe5d8"), nodoMax = H("#cfe5d8"), nodoBloq = H("#d9ccb4"), nodoBloqTexto = H("#3b2a1e99"), nodoBloqBorde = H("#3b2a1e"),
            enlace = H("#3b2a1e66"), enlaceOn = H("#1f5e5b"), tronco = H("#3b2a1e55"), rama = H("#fff7e6aa"), ramaBorde = H("#3b2a1e"), retrato = H("#fff7e6"), retratoBorde = H("#3b2a1e"), retratoSel = H("#f2b33d"), retratoSelBorde = H("#3b2a1e"),
            panelPersonaje = H("#fff7e6"), panelPersonajeTexto = H("#3b2a1e"), panelPersonajeBorde = H("#3b2a1e"), miembroActivo = H("#fff0cc"), velo = H("#3b2a1e88"), menuFondo = H("#e9cf9cf2"),
            kbd = H("#fff7e6"), kbdTexto = H("#3b2a1e"), kbdBorde = H("#3b2a1e"), dinero = H("#f2b33d"), dineroTexto = H("#3b2a1e"), estado = H("#1f5e5b"), estadoTexto = Color.white, aviso = H("#ffd2c4"),
            inicioVelo1 = H("#e9cf9cbb"), inicioVelo2 = H("#e9cf9c22"), inicioVelo3 = H("#3b2a1e55"), mota = H("#fff7e6b3"),
            goFondo = H("#2a1f17"), goFondo2 = H("#2a1f17"), goBrillo = H("#f2b33d55"), goTitulo = H("#f2b33d"), goTexto = H("#fff7e6"), brasa = H("#f2b33d"), flecha = H("#3b2a1e")
        };
        public static readonly AgPalette Oscuro = new AgPalette
        {
            dark = true, tinta = H("#3b2a1e"), fondo = H("#221c27"), papel = H("#f6ead2"), casco = H("#f2a93b"), chaleco = H("#1f5e5b"), gema = H("#8e5bd6"), alerta = H("#c8553d"),
            sombra = H("#0b080d"), texto = H("#f6ead2"), titulos = H("#ffd98a"), hover = H("#fff3da"), foco = H("#ffd98a"), primario = H("#f2a93b"), item = H("#fbf3e3"), itemSel = H("#f3dfb5"), puntoSel = H("#8e5bd6"),
            pista = H("#2e2634"), pistaActiva = H("#f2a93b"), pistaTexto = H("#cdbfdc"), pistaActivaTexto = H("#3b2a1e"), pistaBorde = H("#5a4a3a"),
            barra = H("#e0cfae"), vida = H("#c8553d"), exp = H("#f2a93b"), nodo = H("#f6ead2"), nodoAdq = H("#f3dfb5"), nodoMax = H("#ffd98a"), nodoBloq = H("#3a3242"), nodoBloqTexto = H("#a99bb6"), nodoBloqBorde = H("#5a4a3a"),
            enlace = H("#6f6479"), enlaceOn = H("#f2a93b"), tronco = H("#5a4a3a"), rama = H("#00000033"), ramaBorde = H("#5a4a3a"), retrato = H("#2e2634"), retratoBorde = H("#5a4a3a"), retratoSel = H("#3c2a50"), retratoSelBorde = H("#f2a93b"),
            panelPersonaje = H("#3c2a50"), panelPersonajeTexto = H("#f6ead2"), panelPersonajeBorde = H("#5a4a3a"), miembroActivo = H("#f3dfb5"), velo = H("#0d0a10bb"), menuFondo = H("#1a151ef2"),
            kbd = H("#2e2634"), kbdTexto = H("#ffd98a"), kbdBorde = H("#f2a93b"), dinero = H("#f2a93b"), dineroTexto = H("#3b2a1e"), estado = H("#1f5e5b"), estadoTexto = Color.white, aviso = H("#f6ead2"),
            inicioVelo1 = H("#221c27cc"), inicioVelo2 = H("#221c2788"), inicioVelo3 = H("#0d0a10e0"), mota = H("#ffd98a"),
            goFondo = H("#0b080d"), goFondo2 = H("#2a2131"), goBrillo = H("#f2a93b33"), goTitulo = H("#ffd98a"), goTexto = H("#f6ead2"), brasa = H("#f2a93b"), flecha = H("#ffd98a")
        };
        public static AgPalette Current => AgSettings.Dark ? Oscuro : Claro;
        /// <summary>
        /// Velo oscuro semitransparente: el navegador mezcla en sRGB y Unity (espacio lineal) en lineal, lo que hace que un velo
        /// oscuro se vea más claro. Se compensa la opacidad (a' = 1 − (1 − a)^2,2) para que se vea como en el prototipo.
        /// </summary>
        public static Color Veil(Color c)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || c.a <= 0 || c.a >= 1) return c;
            float lum = .2126f * c.r + .7152f * c.g + .0722f * c.b; if (lum > .3f) return c;
            c.a = 1 - Mathf.Pow(1 - c.a, 2.2f); return c;
        }
    }

    /// <summary>Fuentes del prototipo: Baloo 2 (títulos, botones, pestañas) y Nunito (lectura). Licencia OFL 1.1.</summary>
    public static class AgFonts
    {
        static TMP_FontAsset balooR, balooB, nunitoR, nunitoB, symbols;
        public static TMP_FontAsset Baloo => balooR ??= Make("UI/Fuentes/Baloo2-Regular");
        public static TMP_FontAsset BalooBold => balooB ??= Make("UI/Fuentes/Baloo2-Bold");
        public static TMP_FontAsset Nunito => nunitoR ??= Make("UI/Fuentes/Nunito-Regular");
        public static TMP_FontAsset NunitoBold => nunitoB ??= Make("UI/Fuentes/Nunito-Bold");
        static TMP_FontAsset Make(string path)
        {
            var font = Resources.Load<Font>(path);
            var asset = font ? TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true) : TMP_Settings.defaultFontAsset;
            if (asset && font) { asset.name = font.name; asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>(); foreach (var s in Symbols) if (s && !asset.fallbackFontAssetTable.Contains(s)) asset.fallbackFontAssetTable.Add(s); }
            return asset;
        }
        static TMP_FontAsset Dynamic(string path) { var f = Resources.Load<Font>(path); return f ? TMP_FontAsset.CreateFontAsset(f, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true) : null; }
        /// <summary>Glifos que el navegador tomaba de la fuente de símbolos del sistema (★ ▶ ● ✓ ✧ ✹ y los iconos del
        /// árbol). En el juego: DejaVu Sans (licencia libre de Bitstream Vera) y, para 〰 y ⤴, STIX General (OFL 1.1).</summary>
        static TMP_FontAsset stix;
        static TMP_FontAsset[] Symbols { get { symbols ??= Dynamic("UI/Fuentes/DejaVuSans"); stix ??= Dynamic("UI/Fuentes/STIXGeneral"); return new[] { symbols, stix }; } }
    }

    /// <summary>Formas generadas en tiempo de ejecución: rectángulo redondeado (9 cortes), borde discontinuo, puntos del papel, gema y candado.</summary>
    public static class AgShapes
    {
        public const int R = 64;
        static Sprite rounded, circle, gem, lockIcon, star; static Texture2D dots; static readonly Dictionary<string, Sprite> dashed = new Dictionary<string, Sprite>();
        /// <summary>Blanco de radio 64; con <c>pixelsPerUnitMultiplier = 64 / radio</c> se dibuja cualquier radio.</summary>
        public static Sprite Rounded => rounded ??= MakeRounded();
        static Sprite MakeRounded()
        {
            int s = R * 2 + 2; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "ag_redondeado" };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float cx = Mathf.Clamp(x + .5f, R, s - R), cy = Mathf.Clamp(y + .5f, R, s - R);
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d + .5f) * 255));
            }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        }
        public static Sprite Circle => circle ??= MakeCircle(128);
        static Sprite MakeCircle(int s)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "ag_circulo" }; var px = new Color32[s * s]; float r = s / 2f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(r, r)); px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255)); }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100);
        }
        /// <summary>Grano del papel: radial-gradient(#0000000a 1px, transparent 1.4px) cada 7 px.</summary>
        public static Texture2D Dots
        {
            get
            {
                if (dots) return dots; int s = 14; dots = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "ag_grano" };
                var px = new Color32[s * s]; for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(0, 0)); d = Mathf.Min(d, Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s, s)), Mathf.Min(Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s, 0)), Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(0, s)))); px[y * s + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01((2.8f - d) / .8f) * 10)); }
                dots.SetPixels32(px); dots.Apply(); return dots;
            }
        }
        /// <summary>Borde discontinuo con esquinas redondeadas, al tamaño exacto (nodos disponibles, ramas del árbol, iconos provisionales).</summary>
        public static Sprite Dashed(int w, int h, int radius, int border, float dash, float gap)
        {
            string key = w + "x" + h + "r" + radius + "b" + border + "d" + dash + "g" + gap; if (dashed.TryGetValue(key, out var sp) && sp) return sp;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "ag_discontinuo" }; var px = new Color32[w * h];
            float per = 2 * (w + h - 4 * radius) + 2 * Mathf.PI * radius;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x + .5f, y + .5f); float cx = Mathf.Clamp(p.x, radius, w - radius), cy = Mathf.Clamp(p.y, radius, h - radius);
                float d = Vector2.Distance(p, new Vector2(cx, cy)); float outer = radius - d, inner = outer - border;
                float a = Mathf.Clamp01(outer + .5f) * Mathf.Clamp01(.5f - inner);
                if (a <= 0) continue;
                // posición a lo largo del contorno, para alternar trazo y hueco
                float s = Along(p, w, h, radius); float m = Mathf.Repeat(s, dash + gap);
                if (m > dash) a = 0;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px); t.Apply(); sp = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100); dashed[key] = sp; return sp;
        }
        static float Along(Vector2 p, int w, int h, int r)
        {
            float top = w - 2 * r, side = h - 2 * r;
            if (p.y >= h - r && p.x >= r && p.x <= w - r) return p.x - r;
            if (p.x >= w - r && p.y >= r && p.y <= h - r) return top + Mathf.PI * r / 2 + (h - r - p.y);
            if (p.y <= r && p.x >= r && p.x <= w - r) return top + side + Mathf.PI * r + (w - r - p.x);
            if (p.x <= r && p.y >= r && p.y <= h - r) return 2 * top + side + 1.5f * Mathf.PI * r + (p.y - r);
            float baseLen = 0; Vector2 c; float a0;
            if (p.x > w - r && p.y > h - r) { c = new Vector2(w - r, h - r); baseLen = top; a0 = 90; }
            else if (p.x > w - r) { c = new Vector2(w - r, r); baseLen = top + Mathf.PI * r / 2 + side; a0 = 0; }
            else if (p.y < r) { c = new Vector2(r, r); baseLen = 2 * top + side + Mathf.PI * r; a0 = -90; }
            else { c = new Vector2(r, h - r); baseLen = 2 * top + 2 * side + 1.5f * Mathf.PI * r; a0 = 180; }
            float ang = Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg; float delta = Mathf.Repeat(a0 - ang, 360); if (delta > 90) delta = 90;
            return baseLen + delta * Mathf.Deg2Rad * r;
        }
        /// <summary>Gema del prototipo (gema-ico): rombo violeta con facetas claras.</summary>
        public static Sprite Gem => gem ??= MakeGem();
        static Sprite MakeGem()
        {
            int s = 64; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "ag_gema" }; var px = new Color32[s * s];
            var fill = AgPalette.H("#9b6ae0"); var line = AgPalette.H("#3d2364"); var face = AgPalette.H("#e7d6ff");
            Vector2 T(float x, float y) => new Vector2(x / 20f * s, (20 - y) / 20f * s);
            Vector2[] poly = { T(10, 1), T(18, 7), T(10, 19), T(2, 7) };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                var p = new Vector2(x + .5f, y + .5f); float sd = PolyDist(p, poly); Color c = Color.clear;
                if (sd < 0) c = fill; if (Mathf.Abs(sd) < 1.9f) c = line;
                if (sd < -1.5f && (SegDist(p, T(2, 7), T(18, 7)) < 1.2f || SegDist(p, T(10, 1), T(6.5f, 7)) < 1.1f || SegDist(p, T(6.5f, 7), T(10, 19)) < 1.1f || SegDist(p, T(10, 1), T(13.5f, 7)) < 1.1f || SegDist(p, T(13.5f, 7), T(10, 19)) < 1.1f)) c = face;
                px[y * s + x] = c;
            }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100);
        }
        /// <summary>Candado de los nodos bloqueados (el prototipo usaba el emoji 🔒; dibujado aquí sin copiar ese arte).</summary>
        public static Sprite Lock => lockIcon ??= MakeLock();
        static Sprite MakeLock()
        {
            int s = 64; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "ag_candado" }; var px = new Color32[s * s];
            Color body = AgPalette.H("#f2b33d"), dark = AgPalette.H("#8a5a12"), shackle = AgPalette.H("#9aa3ad"), shackleDark = AgPalette.H("#5c646d");
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                var p = new Vector2(x + .5f, y + .5f); Color c = Color.clear;
                float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(32, 40)) - 13);
                if (ring < 4.5f && p.y > 34) c = ring < 2.5f ? shackle : shackleDark;
                if (p.x > 12 && p.x < 52 && p.y > 6 && p.y < 36) { bool edge = p.x < 15 || p.x > 49 || p.y < 9 || p.y > 33; c = edge ? dark : body; if (Vector2.Distance(p, new Vector2(32, 24)) < 4 || (Mathf.Abs(p.x - 32) < 1.8f && p.y > 13 && p.y < 24)) c = dark; }
                px[y * s + x] = c;
            }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100);
        }
        static float SegDist(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return Vector2.Distance(p, a + ab * k); }
        static float PolyDist(Vector2 p, Vector2[] poly)
        {
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                d = Mathf.Min(d, SegDist(p, poly[i], poly[j]));
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }
        static readonly Dictionary<string, Sprite> loaded = new Dictionary<string, Sprite>();
        /// <summary>Imagen de Resources como sprite (las imágenes del prototipo están en Resources/UI/Imagenes).</summary>
        public static Sprite Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null; if (loaded.TryGetValue(path, out var sp)) return sp;
            sp = Resources.Load<Sprite>(path);
            if (!sp) { var tex = Resources.Load<Texture2D>(path); if (tex) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100); }
            loaded[path] = sp; return sp;
        }
    }
}
