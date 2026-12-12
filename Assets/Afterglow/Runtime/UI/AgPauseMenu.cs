using System;
using System.Collections.Generic;
using System.Linq;
using Afterglow.M01;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Afterglow.UI
{
    /// <summary>
    /// Menú unificado por pestañas de la versión 2 (Aventura ilustrada): Resumen, Inventario, Objetos clave, Encargos,
    /// Habilidades, Equipo y Ajustes. Esc abre Resumen e I abre Inventario; Q/E, Tab o 1–7 cambian de pestaña; Esc cierra.
    /// Sustituye a la pausa por diálogo (M01PauseMenu), al inventario de I (M01InventoryPhone) y al árbol por opciones.
    /// </summary>
    public sealed class AgPauseMenu
    {
        static AgPauseMenu open;
        public static bool IsOpen => open != null;
        public static AgPauseMenu Current => open;
        static readonly (string id, string label)[] Tabs = { ("resumen", "Resumen"), ("inventario", "Inventario"), ("clave", "Objetos clave"), ("encargos", "Encargos"), ("habilidades", "Habilidades"), ("equipo", "Equipo"), ("ajustes", "Ajustes") };
        public string tab; public int inspect; readonly Dictionary<string, string> sel = new Dictionary<string, string>();
        RectTransform full, stage; AgNav.Layer layer; M01Dialogue dialogue; bool enter;
        static M01Progress D => M01Session.Instance.data;
        static AgPalette P => AgPalette.Current;

        public static bool TryOpen(string tab)
        {
            if (open != null || AgGameOver.Visible) return false;
            var player = UnityEngine.Object.FindAnyObjectByType<AfterglowPlayer>(); var rules = player ? player.GetComponent<M01PlayerRules>() : null;
            var dlg = UnityEngine.Object.FindAnyObjectByType<M01Dialogue>();
            if (!player || !rules || !dlg || player.Dead || M01Expedition.Transitioning || rules.Recovering) return false;
            if (!UnityEngine.Object.FindAnyObjectByType<M01PauseMenu>()) return false;   // solo donde el juego tenía pausa
            if (!dlg.AcquireModal()) return false;
            open = new AgPauseMenu { tab = tab, dialogue = dlg, inspect = D.activeMember, enter = true };
            AgAudio.Ui("confirmar"); open.Render(); return true;
        }
        public void Close()
        {
            AgAudio.Ui("atras"); if (layer != null) AgNav.Pop(layer); if (full) UnityEngine.Object.Destroy(full.gameObject);
            open = null; dialogue.ReleaseModal(); var player = UnityEngine.Object.FindAnyObjectByType<AfterglowPlayer>(); if (player) player.ClearPendingInput();
        }
        public void SwitchTab(int delta, int abs = -1)
        {
            int k = Array.FindIndex(Tabs, t => t.id == tab); int n = abs >= 0 ? abs : (k + delta + Tabs.Length) % Tabs.Length; if (n < 0 || n >= Tabs.Length) return;
            tab = Tabs[n].id; AgAudio.Ui("pestana"); Render();
        }
        bool OnKey(Key k)
        {
            if (k == Key.Q || k == Key.PageUp) { SwitchTab(-1); return true; }
            if (k == Key.E || k == Key.PageDown) { SwitchTab(1); return true; }
            if (k == Key.Tab) { bool sh = Keyboard.current.shiftKey.isPressed; SwitchTab(sh ? -1 : 1); return true; }
            if (k >= Key.Digit1 && k <= Key.Digit7) { SwitchTab(0, k - Key.Digit1); return true; }
            if (k == Key.I) { if (tab == "inventario") Close(); else { tab = "inventario"; AgAudio.Ui("pestana"); Render(); } return true; }
            return false;
        }

        // ------------------------------------------------------------------------------------------------- render
        public void Render(string focusKey = null)
        {
            string prev = focusKey ?? (AgNav.Current ? AgNav.Current.key : null);
            if (layer != null) AgNav.Pop(layer); if (full) UnityEngine.Object.Destroy(full.gameObject);
            var p = P; (full, stage) = AgRoot.NewScreen("menú · " + tab);
            var bg = AgKit.Fill(full, "menú-fondo", AgPalette.Veil(p.menuFondo)); bg.raycastTarget = true;
            if (p.dark) { var glow = AgKit.Stretch(full, "resplandor").gameObject.AddComponent<RawImage>(); glow.texture = AgRoot.Radial(192, 108, new Vector2(.5f, 0), new Vector2(.7f, .5f), AgPalette.Veil(AgPalette.H("#3c2a50cc")), AgPalette.H("#3c2a5000")); glow.raycastTarget = false; }
            else { var dots = AgKit.Stretch(full, "puntos").gameObject.AddComponent<RawImage>(); dots.texture = DotsMenu; dots.raycastTarget = false; dots.gameObject.AddComponent<AgUv>().cell = 9; }
            var menu = AgKit.Stretch(stage, "menú");
            if (enter) { menu.gameObject.AddComponent<AgMenuPop>(); enter = false; }
            TabBar(menu);
            var body = AgKit.Box(menu, "cuerpo", 60, 150 + 36, 1800, 1080 - 64 - 150 - 36 - 20);
            switch (tab)
            {
                case "resumen": Resumen(body); break; case "inventario": Inventario(body); break; case "clave": Clave(body); break;
                case "encargos": Encargos(body); break; case "habilidades": Habilidades(body); break; case "equipo": Equipo(body); break; default: Ajustes(body); break;
            }
            AgHints.Build(menu, "pistas", 1080 - 64, 64, new[] { ("Q+E", "Pestaña"), ("↑+↓+←+→", "Mover"), ("Enter", "Aceptar"), ("Esc", tab == "inventario" ? "Cerrar (o I)" : "Cerrar") }, false);
            layer = AgNav.Push(full, Close, OnKey, "menú"); AgNav.FocusKey(prev, layer);
        }
        static Texture2D dotsMenu;
        static Texture2D DotsMenu
        {
            get
            {
                if (dotsMenu) return dotsMenu; int s = 18; dotsMenu = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
                var c = AgPalette.H("#3b2a1e12"); for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float d = Mathf.Min(Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.zero), Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s, s)), Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s, 0)), Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(0, s))); dotsMenu.SetPixel(x, y, AgKit.A(c, c.a * Mathf.Clamp01((3.2f - d) / .8f))); }
                dotsMenu.Apply(); return dotsMenu;
            }
        }

        void TabBar(RectTransform menu)
        {
            var p = P; float h = 27 * 1.4f + 24, gap = 10; var widths = new List<float>();
            foreach (var (id, label) in Tabs) { var probe = AgKit.Text(menu, "m", 0, 0, 10, 10, label, AgFonts.Baloo, 27, p.tinta, TextAlignmentOptions.Left, false); widths.Add(44 + 27 * .7f * .62f + 10 + probe.GetPreferredValues(label).x); UnityEngine.Object.Destroy(probe.gameObject); }
            float total = widths.Sum() + gap * (Tabs.Length - 1), x = 60 + (1800 - total) / 2, y = 150 - 14 - h;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (id, label) = Tabs[i]; bool active = tab == id; float w = widths[i];
                var wrap = AgKit.Box(menu, "pestaña · " + label, x, y, w, h); var piece = AgKit.Stretch(wrap, "pieza"); piece.pivot = new Vector2(.5f, .5f);
                var card = AgKit.MakeCard(piece, 22, 4, active ? 6 : 4, false);
                card.Colors(active ? p.pistaActiva : p.pista, p.dark && !active ? p.pistaBorde : p.tinta, p.sombra);
                var num = AgKit.Text(card.content, "n", 22, 0, 30, h, (i + 1).ToString(), AgFonts.Baloo, 27 * .7f, AgKit.A(active ? p.pistaActivaTexto : p.pistaTexto, .7f), TextAlignmentOptions.Left, false);
                num.rectTransform.anchoredPosition = new Vector2(22, -4); num.alignment = TextAlignmentOptions.Left; num.verticalAlignment = VerticalAlignmentOptions.Middle;
                float nw = num.GetPreferredValues(num.text).x;
                var lab = AgKit.Text(card.content, "l", 22 + nw + 10, 0, w - 44 - nw - 10, h, label, AgFonts.Baloo, 27, active ? p.pistaActivaTexto : p.pistaTexto, TextAlignmentOptions.Left, false); lab.verticalAlignment = VerticalAlignmentOptions.Middle;
                if (active) { var line = AgKit.Box(card.content, "subrayado", 22 + nw + 10, h / 2 + 16, lab.GetPreferredValues(label).x, 4).gameObject.AddComponent<Image>(); line.sprite = AgShapes.Rounded; line.type = Image.Type.Sliced; line.pixelsPerUnitMultiplier = AgShapes.R / 2f; line.color = p.dark ? p.tinta : p.tinta; line.raycastTarget = false; }
                piece.localRotation = Quaternion.Euler(0, 0, active ? 0 : (i % 2 == 0 ? 1.5f : -1.2f)); piece.localScale = Vector3.one * (active ? 1.08f : 1); piece.anchoredPosition = new Vector2(0, active ? 10 : 0);
                card.fill.raycastTarget = true; int k = i; var btn = wrap.gameObject.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.onClick.AddListener(() => { if (tab == Tabs[k].id) return; tab = Tabs[k].id; AgAudio.Ui("pestana"); Render(); });
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                x += w + gap;
            }
            // Q E a la derecha (hombros)
            AgHints.Build(menu, "hombros", 0, 10, new (string, string)[0], false);
            float kw = 27 * .82f * 1.7f; for (int j = 0; j < 2; j++)
            {
                var c = AgKit.Card(menu, "hombro", 1920 - 60 - 2 * kw - 6 + j * (kw + 6), 150 - 24 - 30, kw, 30, 22 * .82f * .35f, 2, 0, false); c.Colors(p.kbd, p.kbdBorde, Color.clear);
                AgKit.Text(c.content, "t", 0, 0, kw, 30, j == 0 ? "Q" : "E", AgFonts.NunitoBold, 22 * .82f, p.kbdTexto, TextAlignmentOptions.Center, false);
            }
        }

        // ---------------------------------------------------------------------------------------------- utilidades
        static TextMeshProUGUI T(Transform parent, float x, float y, float w, string text, TMP_FontAsset f, float size, Color c, out float h, TextAlignmentOptions a = TextAlignmentOptions.TopLeft)
        { var t = AgKit.Text(parent, "t", x, y, w, 10, text, f, size, c, a); h = t.GetPreferredValues(text, w, 0).y; t.rectTransform.sizeDelta = new Vector2(w, h); return t; }
        static float Flow(Transform parent, float x, float y, float size, Color color, params object[] parts)
        {
            // línea con texto, barras («bar:valor:máximo:clase») y la gema
            float cx = x, lh = size * 1.4f;
            foreach (var part in parts)
            {
                if (part is string s && s.StartsWith("bar:")) { var a = s.Split(':'); Bar(parent, cx, y + (lh - 20) / 2, float.Parse(a[1]), float.Parse(a[2]), a[3]); cx += 200 + size * .25f; continue; }
                if (part is string g && g == "gem") { var im = AgKit.Img(parent, "gema", cx, y + (lh - size) / 2 + size * .12f, size, size, AgShapes.Gem); cx += size + size * .25f; continue; }
                var txt = (string)part; var t = AgKit.Text(parent, "t", cx, y, 1600, lh, txt, AgFonts.Nunito, size, color, TextAlignmentOptions.Left, false); float w = t.GetPreferredValues(txt).x; t.rectTransform.sizeDelta = new Vector2(w + 1, lh); cx += w + size * .25f;
            }
            return lh;
        }
        static void Bar(Transform parent, float x, float y, float v, float max, string kind)
        {
            var p = P; var c = AgKit.Card(parent, "barra", x, y, 200, 20, 9, 3, 0, false); c.Colors(p.barra, p.tinta, Color.clear);
            float k = Mathf.Clamp01(max > 0 ? v / max : 0); var f = AgKit.Box(c.fill.transform, "nivel", 0, 0, (200 - 6) * k, 14).gameObject.AddComponent<Image>(); f.color = kind == "vida" ? p.vida : p.exp; f.raycastTarget = false;
            c.fill.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        }
        AgCard Panel(Transform parent, string name, float x, float y, float w, float h, float radius = 26)
        { var c = AgKit.Card(parent, name, x, y, w, h, radius); c.Colors(P.papel, P.tinta, P.sombra); return c; }
        /// <summary>Fila seleccionable (.item / .enc): papel claro, borde 3, sombra 4; seleccionada con punto; foco en casco con ▶.</summary>
        AgFocusable Row(Transform parent, string key, float x, float y, float w, float h, bool selected, Action act)
        {
            var p = P; var wrap = AgKit.Box(parent, "fila · " + key, x, y, w, h); var piece = AgKit.Stretch(wrap, "pieza"); piece.pivot = new Vector2(.5f, .5f);
            var card = AgKit.MakeCard(piece, 18, 3, 4, false); card.fill.raycastTarget = true;
            var dot = AgKit.Img(piece, "punto", w - 14, -14, 28, 28, AgShapes.Circle, false); var dotIn = AgKit.Img(dot.transform, "●", 3, 3, 22, 22, AgShapes.Circle, false);
            var arrow = AgKit.Text(wrap, "flecha", -38, 0, 30, h, "▶", AgFonts.Nunito, 26, p.dark ? p.flecha : p.tinta, TextAlignmentOptions.Left, false); arrow.verticalAlignment = VerticalAlignmentOptions.Middle; arrow.gameObject.AddComponent<AgArrow>();
            var f = wrap.gameObject.AddComponent<AgFocusable>(); f.key = key; f.onActivate = act; f.selected = selected;
            f.restyle = x2 =>
            {
                var q = P; card.Colors(x2.focused ? q.foco : x2.hovered ? q.hover : x2.selected ? q.itemSel : q.item, q.tinta, q.sombra);
                card.Shape(18, 3, new Vector2(4, 4));
                piece.localRotation = Quaternion.Euler(0, 0, x2.focused ? 1 : 0); piece.anchoredPosition = x2.focused ? new Vector2(-3, 3) : Vector2.zero;
                dot.gameObject.SetActive(x2.selected); dot.color = q.dark ? q.gema : q.tinta; dotIn.color = q.puntoSel; arrow.gameObject.SetActive(x2.focused);
                if (q.dark) { dot.color = q.gema; dotIn.color = q.gema; }
            };
            f.Restyle(); return f;
        }
        static string Ico(string kind) => kind;

        // ---------------------------------------------------------------------------------------------- resumen
        void Resumen(RectTransform body)
        {
            var p = P; var d = D; var m = d.Active; float colW = (1800 - 50) / 2f;
            string name = d.activeMember == 1 ? "Platicio" : "La bolivianita";
            // ficha
            float fichaH = Mathf.Max(170, 36 * 1.4f + 3 * (26 * 1.4f + 12)) + 56;
            var ficha = Panel(body, "ficha", 0, 0, colW, fichaH);
            AgKit.Img(ficha.content, "cara", 28, (fichaH - 170) / 2, 170, 170, Face(d.activeMember));
            float tx = 28 + 170 + 28, ty = (fichaH - (36 * 1.4f + 3 * (26 * 1.4f + 12))) / 2;
            AgKit.Text(ficha.content, "nombre", tx, ty, colW - tx - 20, 36 * 1.4f, name, AgFonts.BalooBold, 36, p.tinta); ty += 36 * 1.4f + 6;
            Flow(ficha.content, tx, ty, 26, p.tinta, "Vida", $"bar:{m.health}:{m.maxHealth}:vida", m.health + " / " + m.maxHealth); ty += 26 * 1.4f + 12;
            Flow(ficha.content, tx, ty, 26, p.tinta, "Nivel de equipo " + d.teamLevel + " · EXP", $"bar:{d.experience}:100:exp", d.experience + " / 100"); ty += 26 * 1.4f + 12;
            Flow(ficha.content, tx, ty, 26, p.tinta, "Dinero " + d.money + " ·", "gem", m.gems + " gemas");
            // lugar y encargos activos
            var activos = AgQuests.All.Where(q => { var s = d.quests.Find(x => x.id == q.id); return s != null && s.active && !s.paid; }).ToList();
            var lugar = Panel(body, "lugar", colW + 50, 0, colW, fichaH); float ly = 28;
            T(lugar.content, 28, ly, colW - 56, "Dónde estás", AgFonts.BalooBold, 28, p.tinta, out var h1); ly += h1 + 10;
            T(lugar.content, 28, ly, colW - 56, AgTitle.PlaceOf(SceneManager.GetActiveScene().path), AgFonts.Nunito, 26, p.tinta, out var h2); ly += h2 + 26;
            T(lugar.content, 28, ly, colW - 56, "Encargos activos", AgFonts.BalooBold, 28, p.tinta, out var h3); ly += h3 + 10;
            if (activos.Count == 0) { T(lugar.content, 28, ly, colW - 56, "Ninguno.", AgFonts.Nunito, 26, p.tinta, out var h4); ly += h4; }
            foreach (var q in activos) { var s = d.quests.Find(x => x.id == q.id); T(lugar.content, 28 + 26, ly, colW - 56 - 26, q.id + " · " + q.title + " (" + Mathf.Min(AgQuests.Count(d, q, s), q.need) + "/" + q.need + ")", AgFonts.Nunito, 26, p.tinta, out var hq); AgKit.Text(lugar.content, "•", 28 + 4, ly, 20, 30, "•", AgFonts.Nunito, 26, p.tinta); ly += hq; }
            float realH = Mathf.Max(fichaH, ly + 28); ((RectTransform)lugar.transform).sizeDelta = new Vector2(colW, realH); ((RectTransform)ficha.transform).sizeDelta = new Vector2(colW, realH);
            // acciones
            float by = realH + 30, bh = 30 * 1.4f + 32, bx = 0; bool canSave = M01Save.AllowedFromMenu;
            foreach (var (key, label, act, blocked) in new (string, string, Action, bool)[] { ("r-cont", "Continuar", (Action)Close, false), ("r-guar", canSave ? "Guardar" : "Guardar · bloqueado", (Action)Save, !canSave), ("r-ini", "Volver a la pantalla de inicio", (Action)ToTitle, false) })
            {
                var probe = AgKit.Text(body, "m", 0, 0, 10, 10, label, AgFonts.BalooBold, 30, p.tinta, TextAlignmentOptions.Left, false); float w = probe.GetPreferredValues(label).x + 72; UnityEngine.Object.Destroy(probe.gameObject);
                AgKit.Button(body, key, bx, by, w, bh, label, act, 30, false, blocked, () => "Espera a estar sobre suelo seguro y fuera de una secuencia para guardar."); bx += w + 22;
            }
        }
        void Save()
        {
            AgAudio.Ui("confirmar");
            // TryWrite exige que no haya diálogo abierto: el menú se suelta un instante para guardar.
            M01Save.FromMenu = true; bool ok; string error; try { ok = M01Save.TryWrite(out error); } finally { M01Save.FromMenu = false; }
            if (ok) AgToastView.Show("Partida guardada."); else { Debug.LogWarning("M01 save: " + error); AgToastView.Show("No se pudo guardar la partida. Tu sesión sigue abierta. Inténtalo de nuevo.", true); }
            Render("r-guar");
        }
        void ToTitle()
        {
            AgAudio.Ui("confirmar");
            Action leave = () => { Close(); M01Expedition.ToTitle(); };
            if (!M01Save.AllowedFromMenu)
            {
                AgDialog.Show("Salir", "No puedes guardar durante una batalla de jefe, un recorrido en vagoneta o una escena. Para salir ahora, tendrás que usar tu último guardado",
                    new AgDialog.Option { label = "Salir sin guardar", run = leave }, new AgDialog.Option { label = "Cancelar", cancel = true, primary = true }); return;
            }
            AgDialog.Show("Volver a la pantalla de inicio", "¿Quieres guardar antes de salir?",
                new AgDialog.Option { label = "Guardar y salir", primary = true, run = () => { M01Save.FromMenu = true; bool ok; try { ok = M01Save.TryWrite(out _); } finally { M01Save.FromMenu = false; } if (ok) leave(); else AgToastView.Show("No se pudo guardar la partida. Tu sesión sigue abierta. Inténtalo de nuevo.", true); } },
                new AgDialog.Option { label = "Salir sin guardar", run = () => AgDialog.Show("Salir sin guardar", "Perderás los cambios desde el último guardado. ¿Salir de todas formas?", new AgDialog.Option { label = "Salir", run = leave }, new AgDialog.Option { label = "Cancelar", cancel = true, primary = true }) },
                new AgDialog.Option { label = "Cancelar", cancel = true });
        }
        static Sprite Face(int member) => AgShapes.Load(member == 1 ? "UI/Imagenes/platicio_cara" : "UI/Imagenes/bolivianita_cabeza");
        static Sprite Body(int member) => AgShapes.Load(member == 1 ? "UI/Imagenes/platicio_cuerpo" : "UI/Imagenes/bolivianita_cuerpo");

        // ---------------------------------------------------------------------------------------------- inventario
        sealed class Item { public string key, kind, name, desc, img, glyph; public int count, heal; public bool provisional; }
        List<Item> InvItems()
        {
            var d = D; var list = new List<Item>();
            foreach (var (kind, name, img, desc) in new[] { ("Coca", "Hoja de coca", "Objetos/Coca", "Ofrenda para el altar del Tío. La más común (50 % del botín)."), ("Alcohol", "Alcohol", "Objetos/Alcohol", "Ofrenda para el altar del Tío (25 % del botín)."), ("Cigarro", "Cigarro", "Objetos/Cigarro", "Ofrenda para el altar del Tío (25 % del botín).") })
                list.Add(new Item { key = "o-" + kind, kind = "ofrenda", name = name, img = img, desc = desc, count = d.offerings.Count(o => o.kind == kind) });
            list.Add(new Item { key = "c-fragments", kind = "consumible", name = "Fragmento", count = d.fragments, heal = 2, desc = "Recupera 2 de vida. No se gasta con la vida llena.", provisional = true, glyph = "✧" });
            list.Add(new Item { key = "c-restorers", kind = "consumible", name = "Núcleo", count = d.restorers, heal = 5, desc = "Recupera 5 de vida. No se gasta con la vida llena.", provisional = true, glyph = "✹" });
            return list;
        }
        void Icon(Transform parent, float x, float y, float s, string img, string glyph)
        {
            var sp = AgShapes.Load(img);
            if (sp) { AgKit.Img(parent, "icono", x, y, s, s, sp); return; }
            var box = AgKit.Img(parent, "icono-provisional", x, y, s, s, AgShapes.Dashed(Mathf.RoundToInt(s), Mathf.RoundToInt(s), 12, 2, 6, 4), false); box.color = AgKit.A(P.tinta, .8f);
            AgKit.Text(box.transform, "glifo", 0, 0, s, s, glyph ?? "?", AgFonts.Nunito, s * .65f, AgKit.A(P.tinta, .8f), TextAlignmentOptions.Center, false);
        }
        void Inventario(RectTransform body)
        {
            var p = P; var d = D; var items = InvItems(); string selKey = sel.TryGetValue("inv", out var sk) && items.Any(i => i.key == sk) ? sk : items[0].key; var it = items.First(i => i.key == selKey);
            // listas (760 px, sangría 48 para la flecha)
            float x = 48 + 4, w = 760 - 48 - 8 - 20, y = 4;
            T(body, x, y, w, "Ofrendas", AgFonts.BalooBold, 28, p.dark ? p.titulos : p.tinta, out var h); y += h + 10;
            if (items.Where(i => i.kind == "ofrenda").All(i => i.count == 0)) { T(body, x, y, w, "Aún no llevas ofrendas. Los enemigos y los rincones de las minas las sueltan.", AgFonts.Nunito, 26, AgKit.A(p.dark ? p.titulos : p.tinta, .8f), out var he); y += he + 10; }
            float rh = 84;
            foreach (var i in items.Where(i => i.kind == "ofrenda")) { RowItem(body, i, x, y, w, rh, i.key == selKey); y += rh + 10; }
            y += 22 - 10;
            T(body, x, y, w, "Consumibles", AgFonts.BalooBold, 28, p.dark ? p.titulos : p.tinta, out var hc); y += hc + 10;
            foreach (var i in items.Where(i => i.kind == "consumible")) { RowItem(body, i, x, y, w, rh, i.key == selKey); y += rh + 10; }
            // detalle: bocadillo de 1000 px con la esquina inferior izquierda casi recta
            float dx = 760 + 40, dw = 1800 - dx, dh = body.rect.height;
            var det = AgBubble.Make(body, "detalle", dx, 0, dw, dh, 44, 44, 44, 10); float py = 30, px = 36, iw = dw - 72;
            Icon(det.content, px, py, 150, it.img, it.glyph); py += 158;
            var title = T(det.content, px, py, iw, it.name + " <size=70%>×" + it.count + "</size>", AgFonts.BalooBold, 28, p.tinta, out var ht); py += ht + 10;
            T(det.content, px, py, iw, it.desc, AgFonts.Nunito, 26, p.tinta, out var hd); py += hd + 26;
            if (it.provisional) { T(det.content, px, py, iw, "<i>Icono provisional: el juego aún no tiene dibujo para este objeto.</i>", AgFonts.Nunito, 26 * .78f, AgKit.A(p.tinta, .75f), out var hp); py += hp + 26 * .78f; }
            var m = d.Active; string who = d.activeMember == 1 ? "Platicio" : "La bolivianita";
            if (it.kind == "consumible") { T(det.content, px, py, iw, "Vida de " + who + ": " + m.health + " / " + m.maxHealth, AgFonts.Nunito, 26, p.tinta, out var hv); py += hv + 26; }
            if (it.kind == "ofrenda")
            {
                T(det.content, px, py, iw, "Las ofrendas no curan ni se consumen: se entregan en el altar del Tío.", AgFonts.Nunito, 26 * .82f, p.tinta, out var hr); py += hr + 26 * .82f;
                Btn(det.content, "inv-ofr", px, py + 8, "Entregar · solo en el altar", () => { }, 26, true, () => "Las ofrendas solo se entregan en el altar del acceso.");
            }
            else
            {
                bool full = m.health >= m.maxHealth; int have = it.count;
                Btn(det.content, "inv-usar", px, py + 8, "Usar · +" + it.heal + " de vida", () => Use(it), 26, full || have <= 0, () => have <= 0 ? "No tienes ese objeto." : "Ya tienes la vida completa.");
            }
            // dinero arriba a la derecha (.inv-dinero)
            var probe = AgKit.Text(body, "m", 0, 0, 10, 10, "Dinero " + d.money, AgFonts.Nunito, 24, p.tinta, TextAlignmentOptions.Left, false); float mw = probe.GetPreferredValues(probe.text).x + 36 + 6; UnityEngine.Object.Destroy(probe.gameObject);
            var money = AgKit.Card(body, "dinero", 1800 - mw, -6 - 6, mw, 24 * 1.4f + 4 + 6, (24 * 1.4f + 10) / 2, 3, 0, false); money.Colors(p.dinero, p.tinta, Color.clear);
            AgKit.Text(money.content, "t", 0, 0, mw, 24 * 1.4f + 10, "Dinero " + d.money, AgFonts.Nunito, 24, p.dineroTexto, TextAlignmentOptions.Center, false);
        }
        void RowItem(Transform parent, Item i, float x, float y, float w, float h, bool selected)
        {
            var f = Row(parent, i.key, x, y, w, h, selected, () => { sel["inv"] = i.key; AgAudio.Ui("confirmar"); Render(i.key); });
            var c = f.transform.GetChild(0).GetComponent<AgCard>().content; var p = P;
            var iconHolder = AgKit.Box(c, "ico", 20, 10, 64, 64); Icon(iconHolder, 0, 0, 64, i.img, i.glyph); if (i.count == 0) iconHolder.gameObject.AddComponent<CanvasGroup>().alpha = .45f;
            AgKit.Text(c, "nombre", 20 + 76 + 18, 0, w - 200, h, i.name, AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
            AgKit.Text(c, "cantidad", w - 20 - 100, 0, 100, h, "×" + i.count, AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineRight, false);
        }
        AgFocusable Btn(Transform parent, string key, float x, float y, string label, Action act, float size = 26, bool blocked = false, Func<string> why = null, bool primary = false)
        {
            var probe = AgKit.Text(parent, "m", 0, 0, 10, 10, label, AgFonts.BalooBold, size, P.tinta, TextAlignmentOptions.Left, false); float w = probe.GetPreferredValues(label).x + 52; UnityEngine.Object.Destroy(probe.gameObject);
            return AgKit.Button(parent, key, x, y, w, size * 1.4f + 24, label, act, size, primary, blocked, why);
        }
        void Use(Item it)
        {
            var d = D; var m = d.Active; if (it.key == "c-fragments") d.fragments--; else d.restorers--;
            m.health = Mathf.Min(m.maxHealth, m.health + it.heal); var player = UnityEngine.Object.FindAnyObjectByType<AfterglowPlayer>(); if (player) player.SynchronizeWorldOneState();
            AgAudio.Sfx("curacion"); AgToastView.Show("Vida recuperada: " + m.health + " / " + m.maxHealth); Render("inv-usar");
        }

        // ---------------------------------------------------------------------------------------------- objetos clave
        sealed class Key2 { public string id, name, img, type, use, how, cond; public bool owned, provisional; }
        List<Key2> KeyItems()
        {
            var d = D;
            return new List<Key2>
            {
                new Key2 { id = "PICO", name = "Pico", img = "UI/Imagenes/pico", type = "Objeto clave", owned = d.pickaxeOwned, how = "Se obtiene en N1 (N1B).", use = "Atacar con X y romper rocas agrietadas. Habilita el árbol de Técnicas de pico." },
                new Key2 { id = "TELEFONO", name = "Teléfono de minas", img = "UI/Imagenes/telefono", type = "Objeto clave", owned = d.phoneOwned, how = "Lo entrega Platicio en N1 (N1C).", use = "Con T, durante la exploración de las minas: pide volver al inicio del nivel actual conservando lo recogido.", cond = "Solo en suelo firme y fuera de combate, jefe o minijuego. No admite acompañantes: durante una escolta no funciona. Tras cerrar el Mundo 1 solo se puede consultar." },
                new Key2 { id = "PIEZA", name = "Pieza dorada del taladro", img = "UI/Imagenes/pieza", type = "Objeto clave", owned = d.events.Contains("KEY.PIEZA"), how = "Recompensa del jefe PerforAudora (N6).", use = "Objeto de historia. No tiene uso directo." },
                new Key2 { id = "Q02.CASCO", name = "Casco", type = "Objeto de encargo Q02", owned = d.questItems.Contains("Q02.CASCO"), how = "Se encuentra durante el encargo.", use = "Entrégalo a quien te dio el encargo Q02.", provisional = true },
                new Key2 { id = "Q04.CAJA", name = "Caja de herramientas", type = "Objeto de encargo Q04", owned = d.questItems.Contains("Q04.CAJA"), how = "Se encuentra durante el encargo.", use = "Entrégalo a quien te dio el encargo Q04.", provisional = true },
                new Key2 { id = "Q08.PAQUETE", name = "Paquete de la vía", img = "UI/Imagenes/paquete", type = "Objeto de encargo Q08", owned = d.questItems.Contains("Q08.PAQUETE"), how = "Se encuentra durante el encargo.", use = "Entrégalo a quien te dio el encargo Q08." }
            };
        }
        void Clave(RectTransform body)
        {
            var p = P; var d = D; var items = KeyItems();
            var s = items.FirstOrDefault(i => sel.TryGetValue("clave", out var k) && i.id == k) ?? items.FirstOrDefault(i => i.owned) ?? items[0];
            float x = 48 + 4, w = 760 - 48 - 4 - 20, y = 18, rh = 84;
            foreach (var i in items)
            {
                var f = Row(body, "k-" + i.id, x, y, w, rh, i.id == s.id, () => { sel["clave"] = i.id; AgAudio.Ui("confirmar"); Render("k-" + i.id); });
                var c = f.transform.GetChild(0).GetComponent<AgCard>().content;
                var holder = AgKit.Box(c, "ico", 20, 10, 64, 64); if (i.owned) Icon(holder, 0, 0, 64, i.img, "✦"); else Icon(holder, 0, 0, 64, null, "?");
                AgKit.Text(c, "nombre", 20 + 76 + 18, 0, w - 400, rh, i.owned ? i.name : "Sin encontrar", AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
                AgKit.Text(c, "tipo", w - 20 - 300, 0, 300, rh, i.type, AgFonts.Nunito, 26 * .7f, AgKit.A(p.tinta, .75f), TextAlignmentOptions.MidlineRight, false);
                y += rh + 10;
            }
            float dx = 760 + 40, dw = 1800 - dx; var det = Panel(body, "detalle", dx, 0, dw, body.rect.height); float py = 30, px = 36, iw = dw - 72;
            if (!s.owned) { T(det.content, px, py, iw, "Sin encontrar", AgFonts.BalooBold, 28, p.tinta, out var h0); py += h0 + 10; T(det.content, px, py, iw, "Este espacio se llenará cuando lo consigas.", AgFonts.Nunito, 26, p.tinta, out _); return; }
            Icon(det.content, px, py, 200, s.img, "✦"); py += 208;
            T(det.content, px, py, iw, s.name, AgFonts.BalooBold, 28, p.tinta, out var h1); py += h1 + 10;
            string cita = s.id == "TELEFONO" ? (d.worldClosed ? "Teléfono de minas. Sirvió para pedir ayuda en las minas bolivianas. Fuera de ese recorrido ya no puede utilizarse." : "Teléfono de minas. Permite pedir ayuda para regresar al acceso durante la exploración de las minas. Las llamadas se realizan con [T]. No se admite acompañantes") : s.use;
            T(det.content, px, py, iw, "<i>" + cita + "</i>", AgFonts.Nunito, 26, p.tinta, out var h2); py += h2 + 26;
            foreach (var (dt, dd) in new[] { ("Cómo se usa", s.use), ("Condiciones", s.cond), ("Origen", s.how) })
            {
                if (dd == null) continue; AgKit.Text(det.content, "dt", px, py, 220, 40, dt, AgFonts.NunitoBold, 26, p.tinta);
                T(det.content, px + 240, py, iw - 240, dd, AgFonts.Nunito, 26, p.tinta, out var hh); py += Mathf.Max(hh, 26 * 1.4f) + 10;
            }
            if (s.id == "TELEFONO") { py += 16; T(det.content, px, py, iw, "Se usa con [T] fuera de este menú; aquí solo se consulta.", AgFonts.Nunito, 26 * .82f, p.tinta, out var h3); py += h3 + 16; }
            if (s.provisional) T(det.content, px, py, iw, "<i>Icono provisional.</i>", AgFonts.Nunito, 26 * .78f, AgKit.A(p.tinta, .75f), out _);
        }

        // ---------------------------------------------------------------------------------------------- encargos
        void Encargos(RectTransform body)
        {
            var p = P; var d = D;
            // Solo los encargos aceptados o entregados: el conteo oculto de bajas no revela un encargo sin aceptar (30 nov).
            var known = AgQuests.All.Where(q => { var s = d.quests.Find(x => x.id == q.id); return s != null && (s.active || s.paid); }).ToList();
            int hidden = AgQuests.All.Length - known.Count;
            if (known.Count == 0) { T(body, 0, 0, 1800, "Aún no tienes encargos. Habla con los mineros del acceso.", AgFonts.Nunito, 26, AgKit.A(p.dark ? p.titulos : p.tinta, .8f), out _); return; }
            var s0 = known.FirstOrDefault(q => sel.TryGetValue("enc", out var k) && q.id == k) ?? known.FirstOrDefault(q => d.quests.Find(x => x.id == q.id).active) ?? known[0];
            float x = 48 + 4, w = 760 - 48 - 4 - 20, y = 18, rh = 26 * 1.4f + 28 + 6;
            foreach (var q in known)
            {
                var st = d.quests.Find(z => z.id == q.id); string state = st.paid ? "✓ Entregado" : "Activo";
                var f = Row(body, "q-" + q.id, x, y, w, rh, q.id == s0.id, () => { sel["enc"] = q.id; AgAudio.Ui("confirmar"); Render("q-" + q.id); });
                var c = f.transform.GetChild(0).GetComponent<AgCard>().content;
                AgKit.Text(c, "id", 20, 0, 90, rh, "<b>" + q.id + "</b>", AgFonts.NunitoBold, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
                AgKit.Text(c, "título", 20 + 90 + 16, 0, w - 20 - 90 - 16 - 160, rh, q.title, AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, true);
                AgKit.Text(c, "estado", w - 20 - 150, 0, 150, rh, state, AgFonts.Nunito, 26 * .78f, p.tinta, TextAlignmentOptions.MidlineRight, false);
                y += rh + 10;
            }
            if (hidden > 0) T(body, x, y, w, "Quedan " + hidden + " encargos por descubrir.", AgFonts.Nunito, 26 * .82f, AgKit.A(p.dark ? p.titulos : p.tinta, .75f), out _);
            var s1 = d.quests.Find(z => z.id == s0.id);
            float dx = 760 + 40, dw = 1800 - dx; var det = Panel(body, "detalle", dx, 0, dw, body.rect.height); float py = 30, px = 36, iw = dw - 72;
            T(det.content, px, py, iw, s0.id + " · " + s0.title, AgFonts.BalooBold, 28, p.tinta, out var h1); py += h1 + 6;
            T(det.content, px, py, iw, s0.level + (s0.giver != null ? " · lo pide: " + s0.giver : ""), AgFonts.Nunito, 26, AgKit.A(p.tinta, .8f), out var h2); py += h2 + 26;
            void Row2(string dt, Action<float> dd, float hh) { AgKit.Text(det.content, "dt", px, py, 220, 40, dt, AgFonts.NunitoBold, 26, p.tinta); dd(py); py += hh + 10; }
            T(det.content, px + 240, py, iw - 240, s0.goal, AgFonts.Nunito, 26, p.tinta, out var hg); AgKit.Text(det.content, "dt", px, py, 220, 40, "Objetivo", AgFonts.NunitoBold, 26, p.tinta); py += hg + 10;
            int count = Mathf.Min(AgQuests.Count(d, s0, s1), s0.need); if (s1.paid) count = s0.need;
            AgKit.Text(det.content, "dt", px, py, 220, 40, "Progreso", AgFonts.NunitoBold, 26, p.tinta); Flow(det.content, px + 240, py, 26, p.tinta, $"bar:{count}:{s0.need}:prog", count + " / " + s0.need + (s1.paid ? " · entregado" : "")); py += 26 * 1.4f + 10;
            T(det.content, px + 240, py, iw - 240, s0.reward, AgFonts.Nunito, 26, p.tinta, out var hr); AgKit.Text(det.content, "dt", px, py, 220, 40, "Recompensa", AgFonts.NunitoBold, 26, p.tinta); py += hr + 10;
            T(det.content, px + 240, py, iw - 240, s0.repeat, AgFonts.Nunito, 26, p.tinta, out var hp); AgKit.Text(det.content, "dt", px, py, 220, 40, "Repetición", AgFonts.NunitoBold, 26, p.tinta);
        }

        // ---------------------------------------------------------------------------------------------- habilidades
        static readonly Dictionary<string, (int c, int r)> Pos = new Dictionary<string, (int, int)> {
            { "ENLAZADOS", (0, 0) }, { "BARRIDO", (1, 0) }, { "GIRO", (2, 0) }, { "FILO", (0, 1) }, { "PRECISO", (1, 1) }, { "MARCHA", (0, 2) }, { "AEREO", (1, 2) },
            { "VITALIDAD", (0, 0) }, { "RECUPERACION", (1, 0) }, { "PASO", (0, 1) }, { "SALTO", (1, 1) }, { "ESQUIVA", (2, 1) }, { "OJO", (0, 2) }, { "BOLSILLOS", (1, 2) }, { "AFINIDAD", (2, 2) } };
        static readonly Dictionary<string, string> Glyph = new Dictionary<string, string> {
            { "ENLAZADOS", "⚒" }, { "BARRIDO", "〰" }, { "GIRO", "↻" }, { "FILO", "◆" }, { "PRECISO", "✦" }, { "MARCHA", "➜" }, { "AEREO", "⤴" },
            { "VITALIDAD", "♥" }, { "RECUPERACION", "✚" }, { "PASO", "»" }, { "SALTO", "⇧" }, { "ESQUIVA", "⇢" }, { "OJO", "◉" }, { "BOLSILLOS", "¤" }, { "AFINIDAD", "✧" } };
        static int BaseHealth(int i) => i == 1 ? 14 : 10;
        string State(M01Member m, M01SkillTree.Node n)
        {
            int r = M01SkillTree.Rank(m, n.id);
            if (!m.unlocked) return "bloqueado"; if (n.technique && !D.pickaxeOwned) return "bloqueado"; if (r >= n.costs.Length) return "max";
            if (n.requires != null && M01SkillTree.Rank(m, n.requires) == 0) return "bloqueado"; if (m.gems < n.costs[r]) return r > 0 ? "adquirido-sin" : "sin-gemas";
            return r > 0 ? "adquirido" : "disponible";
        }
        void Habilidades(RectTransform body)
        {
            var p = P; var d = D; if (inspect < 0 || inspect >= d.members.Length || !d.members[inspect].unlocked) inspect = d.activeMember;
            int i = inspect; var m = d.members[i]; string name = i == 1 ? "Platicio" : "La bolivianita";
            // personaje (440 px)
            float H = body.rect.height; var pane = AgKit.Card(body, "personaje", 0, 0, 440, H); pane.Colors(p.panelPersonaje, p.panelPersonajeBorde, p.sombra);
            if (p.dark) { pane.fill.sprite = null; var g = AgKit.Stretch(pane.fill.transform, "radial").gameObject.AddComponent<RawImage>(); g.texture = AgRoot.Radial(88, 160, new Vector2(.5f, .5f), new Vector2(.6f / .8f, .5f / .8f), AgPalette.H("#3c2a50"), AgPalette.H("#221c27")); g.raycastTarget = false; pane.fill.sprite = AgShapes.Rounded; }
            float rx = 18 + 8;
            for (int k = 0; k < d.members.Length; k++)
            {
                if (!d.members[k].unlocked) continue;   // solo los personajes que ya se unieron (C29-27)
                int kk = k; var wrap = AgKit.Box(pane.content, "retrato", rx, 18 + 8, 100, 100); var circ = AgKit.Img(wrap, "círculo", 0, 0, 100, 100, AgShapes.Circle, false); var inner = AgKit.Img(wrap, "relleno", 4, 4, 92, 92, AgShapes.Circle, false);
                AgKit.Img(wrap, "cara", 10, 10, 80, 80, Face(k)); circ.raycastTarget = true;
                if (k == d.activeMember) { var pill = AgKit.Card(wrap, "en juego", 50 - 40, 100 - 12, 80, 22, 11, 0, 0, false); pill.Colors(p.estado, p.estado, Color.clear); AgKit.Text(pill.content, "t", 0, 0, 80, 22, "En juego", AgFonts.Nunito, 15, Color.white, TextAlignmentOptions.Center, false); }
                var f = wrap.gameObject.AddComponent<AgFocusable>(); f.key = "h-ret-" + k; f.selected = k == i; f.onActivate = () => { inspect = kk; AgAudio.Ui("confirmar"); Render("h-ret-" + kk); };
                f.restyle = x2 => { var q = P; circ.color = x2.selected ? q.retratoSelBorde : q.retratoBorde; inner.color = x2.focused ? q.foco : x2.selected ? q.retratoSel : x2.hovered ? q.hover : q.retrato; wrap.localScale = Vector3.one * (x2.focused ? 1.06f : 1); };
                f.Restyle(); rx += 112;
            }
            float by = 18 + 8 + 100 + 8 + 14;
            AgKit.Img(pane.content, "cuerpo", 18, by, 440 - 36, 480, Body(i)); by += 480 + 14;
            var txt = p.panelPersonajeTexto;
            AgKit.Text(pane.content, "nombre", 18, by, 404, 32 * 1.4f, name, AgFonts.BalooBold, 32, txt); by += 32 * 1.4f + 2;
            AgKit.Text(pane.content, "vida", 18, by, 404, 22 * 1.4f, "Vida " + m.health + " / " + m.maxHealth, AgFonts.Nunito, 22, txt); by += 22 * 1.4f + 2;
            AgKit.Text(pane.content, "nivel", 18, by, 404, 22 * 1.4f, "Nivel de equipo " + d.teamLevel + " · EXP " + d.experience + "/100", AgFonts.Nunito, 22, txt); by += 22 * 1.4f + 2;
            Flow(pane.content, 18, by, 22, txt, "gem", m.gems + " gemas de " + name);
            // ramas
            float tx = 440 + 30, tw = 1800 - tx; string selId = sel.TryGetValue("nodo", out var sn) && M01SkillTree.Catalog.Any(n => n.id == sn) ? sn : "ENLAZADOS";
            float ry = 0; foreach (var tech in new[] { true, false }) { Branch(body, tx, ry, tw, tech, m, selId); ry += 274 + 14; }
            // detalle del nodo
            var node = M01SkillTree.Catalog.First(n => n.id == selId); int r = M01SkillTree.Rank(m, node.id); string st = State(m, node); var req = node.requires != null ? M01SkillTree.Catalog.First(n => n.id == node.requires) : null;
            string stText = st == "bloqueado" ? (!m.unlocked ? "Personaje aún no disponible" : node.technique && !d.pickaxeOwned ? "Requiere el pico" : "Bloqueado: requiere " + (req != null ? req.name : "") + " 1")
                : st == "disponible" ? "Disponible" : st == "sin-gemas" ? "Faltan gemas" : st == "adquirido" ? "Aprendido · se puede mejorar" : st == "adquirido-sin" ? "Aprendido · faltan gemas para mejorar" : "Completo";
            string edit = M01SkillTree.EditBlockedReason(); bool canBuy = (st == "disponible" || st == "adquirido") && edit == null;
            float dh = H - ry; var det = Panel(body, "nodo-detalle", tx, ry, tw, dh); float px = 26, py = 18, iw = tw - 52 - 260;
            var ico = AgKit.Text(det.content, "ico", px, py, 44, 44, Glyph[node.id], AgFonts.Nunito, 34, p.tinta, TextAlignmentOptions.Center, false);
            var hx = px + 44 + 16; var h3 = AgKit.Text(det.content, "nombre", hx, py, 600, 44, node.name, AgFonts.BalooBold, 28, p.tinta, TextAlignmentOptions.MidlineLeft, false); float nw = h3.GetPreferredValues(node.name).x;
            AgKit.Text(det.content, "rango", hx + nw + 16, py, 200, 44, "<b>Rango " + r + " / " + node.costs.Length + "</b>", AgFonts.NunitoBold, 22, p.tinta, TextAlignmentOptions.MidlineLeft, false);
            var probe = AgKit.Text(det.content, "m", 0, 0, 10, 10, stText, AgFonts.Nunito, 22 * .85f, Color.white, TextAlignmentOptions.Left, false); float sw = probe.GetPreferredValues(stText).x + 28; UnityEngine.Object.Destroy(probe.gameObject);
            var pill2 = AgKit.Card(det.content, "estado", tw - 26 - sw, py + 6, sw, 32, 16, 0, 0, false); pill2.Colors(p.estado, p.estado, Color.clear); AgKit.Text(pill2.content, "t", 0, 0, sw, 32, stText, AgFonts.Nunito, 22 * .85f, Color.white, TextAlignmentOptions.Center, false);
            py += 44 + 6;
            T(det.content, px, py, iw, node.effect, AgFonts.Nunito, 22, p.tinta, out var he); py += he + 6;
            int? next = r < node.costs.Length ? node.costs[r] : (int?)null;
            T(det.content, px, py, iw, (next != null ? "Siguiente rango: " + next + " gemas" : "Rango máximo") + (req != null ? " · Requisito: " + req.name + " 1" : "") + (node.technique ? " · Técnica de pico" : ""), AgFonts.Nunito, 22 * .85f, AgKit.A(p.tinta, .9f), out var hm); py += hm + 6;
            if (edit != null) T(det.content, px, py, iw, edit, AgFonts.Nunito, 22 * .82f, p.tinta, out _);
            float bw = 240, bh = 22 * 1.4f + 24, bx = tw - 26 - bw, byy = 18 + 44 + (dh - 18 - 44 - 2 * bh - 8) / 2;
            AgKit.Button(det.content, "nd-comprar", bx, byy, bw, bh, r > 0 ? "Mejorar a " + (r + 1) + "/" + node.costs.Length : "Aprender", () => Buy(i, node), 22, false, !canBuy, () => BuyReason(i, node));
            AgKit.Button(det.content, "nd-reemb", bx, byy + bh + 8, bw, bh, "Reembolsar", () => Refund(i, node), 22, false, !(r > 0 && edit == null), () => edit ?? "No hay rangos aprendidos en este nodo.");
        }
        void Branch(RectTransform body, float x, float y, float w, bool tech, M01Member m, string selId)
        {
            var p = P; var box = AgKit.Box(body, tech ? "rama técnicas" : "rama fundamentos", x, y, w, 274);
            var fillImg = AgKit.Fill(box, "fondo", p.rama, AgShapes.Rounded); fillImg.type = Image.Type.Sliced; fillImg.pixelsPerUnitMultiplier = AgShapes.R / 22f;
            if (p.dark) { var b = AgKit.Img(box, "borde", 0, 0, w, 274, AgShapes.Dashed((int)w, 274, 22, 2, 100000, 0), false); b.color = p.ramaBorde; }
            else { var b = AgKit.Img(box, "borde", 0, 0, w, 274, AgShapes.Dashed((int)w, 274, 22, 3, 9, 6), false); b.color = p.ramaBorde; }
            var label = AgKit.Text(box, "nombre", 3, 3 + 4, 52, 260, tech ? "Técnicas de pico" : "Fundamentos", AgFonts.BalooBold, 24, p.dark ? p.titulos : p.tinta, TextAlignmentOptions.Center, false);
            label.rectTransform.pivot = new Vector2(.5f, .5f); label.rectTransform.sizeDelta = new Vector2(260, 52); label.rectTransform.anchoredPosition = new Vector2(3 + 26, -(3 + 4 + 130)); label.rectTransform.localRotation = Quaternion.Euler(0, 0, 90);
            var canvas = AgKit.Box(box, "lienzo", 3 + 52, 3 + 4, 940, 260);
            var nodes = M01SkillTree.Catalog.Where(n => n.technique == tech).ToArray();
            Vector2 PosOf(string id) { var (c, r) = Pos[id]; return new Vector2(130 + c * 290, 44 + r * 86); }
            foreach (var n in nodes)
            {
                var b = PosOf(n.id);
                if (n.requires != null) { var a = PosOf(n.requires); bool on = M01SkillTree.Rank(m, n.requires) > 0; Line(canvas, a.x + 92, b.x - 92, b.y, on ? p.enlaceOn : p.enlace, on ? 0 : 10, 10); }
                else Line(canvas, 16, b.x - 92, b.y, p.tronco, 2, 10, true);
            }
            foreach (var n in nodes) NodeButton(canvas, n, PosOf(n.id), m, n.id == selId);
        }
        static void Line(Transform parent, float x0, float x1, float y, Color c, float dash, float gap, bool round = false)
        {
            if (x1 <= x0) return;
            if (dash <= 0) { var im = AgKit.Img(parent, "línea", x0, y - 2, x1 - x0, 4, null, false); im.color = c; return; }
            for (float x = x0; x < x1; x += dash + gap) { var seg = AgKit.Img(parent, "trazo", x - (round ? 1 : 0), y - 2, Mathf.Min(dash + (round ? 2 : 0), x1 - x + 2), 4, round ? AgShapes.Rounded : null, false); seg.color = c; if (round) { seg.type = Image.Type.Sliced; seg.pixelsPerUnitMultiplier = AgShapes.R / 2f; } }
        }
        void NodeButton(Transform canvas, M01SkillTree.Node n, Vector2 at, M01Member m, bool selected)
        {
            var p = P; int r = M01SkillTree.Rank(m, n.id); string st = State(m, n); float w = 190, h = 76;
            var wrap = AgKit.Box(canvas, "nodo · " + n.name, at.x - w / 2, at.y - h / 2, w, h); var piece = AgKit.Stretch(wrap, "pieza"); piece.pivot = new Vector2(.5f, .5f);
            var card = AgKit.MakeCard(piece, 24, 4, 4, false); card.fill.raycastTarget = true;
            Image dashed = null; if (st == "disponible") { card.border.enabled = false; dashed = AgKit.Img(piece, "borde discontinuo", 0, 0, w, h, AgShapes.Dashed((int)w, (int)h, 24, p.dark ? 3 : 4, 10, 6), false); dashed.rectTransform.anchorMin = Vector2.zero; dashed.rectTransform.anchorMax = Vector2.one; dashed.rectTransform.offsetMin = dashed.rectTransform.offsetMax = Vector2.zero; dashed.color = p.tinta; }
            Color text = st == "bloqueado" ? p.nodoBloqTexto : p.tinta;
            AgKit.Text(card.content, "ico", 12, 0, 44, h, Glyph[n.id], AgFonts.Nunito, 30, text, TextAlignmentOptions.Center, false);
            var nm = AgKit.Text(card.content, "nombre", 12 + 44 + 8, 8, w - 12 - 44 - 8 - 12, h - 30, n.name, AgFonts.Nunito, 19, text, TextAlignmentOptions.BottomLeft, true); nm.lineSpacing = AgKit.LineSpacing(AgFonts.Nunito, 19, 1.15f);
            float longest = n.name.Split(' ').Max(word => nm.GetPreferredValues(word).x); if (longest > nm.rectTransform.sizeDelta.x) nm.rectTransform.sizeDelta = new Vector2(longest + 1, nm.rectTransform.sizeDelta.y);
            for (int k = 0; k < n.costs.Length; k++) { var pip = AgKit.Img(card.content, "pip", 12 + 44 + 8 + k * 19, h - 8 - 18, 14, 14, AgShapes.Circle, false); pip.color = p.tinta; var pin = AgKit.Img(pip.transform, "i", 2, 2, 10, 10, AgShapes.Circle, false); pin.color = k < r ? (p.dark ? p.gema : p.chaleco) : p.barra; }
            if (st == "bloqueado") AgKit.Img(piece, "candado", w - 22 + 10 - 12, -14, 26, 26, AgShapes.Lock);
            if (st == "max") { var star = AgKit.Text(piece, "estrella", w - 16, -20, 32, 32, "★", AgFonts.Nunito, 26, p.casco, TextAlignmentOptions.Center, false); var o = star.gameObject.AddComponent<Outline>(); o.effectColor = p.tinta; }
            Image outline = null; if (selected) { outline = AgKit.Img(piece, "contorno", -9, -9, w + 18, h + 18, AgShapes.Dashed((int)w + 18, (int)h + 18, 30, 4, 100000, 0), false); outline.color = p.dark ? p.gema : p.chaleco; outline.transform.SetAsFirstSibling(); }
            var f = wrap.gameObject.AddComponent<AgFocusable>(); f.key = "n-" + n.id; f.selected = selected; f.onActivate = () => { sel["nodo"] = n.id; AgAudio.Ui("confirmar"); Render("nd-comprar"); };
            f.restyle = x2 =>
            {
                var q = P; Color fill = st == "bloqueado" ? q.nodoBloq : st == "max" ? q.nodoMax : st.StartsWith("adquirido") ? q.nodoAdq : q.nodo;
                if (x2.focused) fill = q.foco; else if (x2.hovered && st != "bloqueado") fill = q.hover;
                card.Colors(fill, st == "bloqueado" ? q.nodoBloqBorde : q.tinta, q.sombra); card.border.enabled = dashed == null;
                piece.localScale = Vector3.one * (x2.focused ? 1.1f : 1); piece.localRotation = Quaternion.Euler(0, 0, x2.focused ? 2 : 0);
            };
            f.Restyle();
        }
        string BuyReason(int i, M01SkillTree.Node n)
        {
            var m = D.members[i]; int r = M01SkillTree.Rank(m, n.id); var edit = M01SkillTree.EditBlockedReason(); if (edit != null) return edit;
            if (!m.unlocked) return "Se une al equipo en el cierre del Mundo 1."; if (n.technique && !D.pickaxeOwned) return "Las técnicas de pico requieren el pico.";
            if (r >= n.costs.Length) return n.name + " ya está al máximo."; if (n.requires != null && M01SkillTree.Rank(m, n.requires) == 0) return "Requiere " + M01SkillTree.Catalog.First(c => c.id == n.requires).name + " 1.";
            return "Cuesta " + n.costs[r] + " gemas; tienes " + m.gems + ".";
        }
        /// <summary>Compra con las gemas del personaje examinado (C30-03: se pueden mejorar las habilidades de la bolivianita jugando con Platicio).</summary>
        void Buy(int i, M01SkillTree.Node n)
        {
            var m = D.members[i]; int r = M01SkillTree.Rank(m, n.id), cost = n.costs[r];
            AgDialog.Show("Habilidades", n.name + " " + (r + 1) + "/" + n.costs.Length + ": " + n.effect + ". Coste " + cost + " gemas. Te quedarán " + (m.gems - cost) + ".",
                new AgDialog.Option { label = r > 0 ? "Mejorar" : "Aprender", primary = true, run = () => { m.gems -= cost; M01SkillTree.SetRank(m, n.id, r + 1); M01SkillTree.Apply(); AgAudio.Sfx(r > 0 ? "mejora" : "compra"); AgToastView.Show(n.name + " " + (r + 1) + "/" + n.costs.Length); Render("n-" + n.id); } },
                new AgDialog.Option { label = "Cancelar", cancel = true });
        }
        void Refund(int i, M01SkillTree.Node n)
        {
            var m = D.members[i]; var chain = new[] { n }.Concat(M01SkillTree.DescendantsOf(n.id).Where(x => M01SkillTree.Rank(m, x.id) > 0)).ToArray();
            int total = chain.Sum(x => x.costs.Take(M01SkillTree.Rank(m, x.id)).Sum());
            AgDialog.Show("Reembolso", "Se retirarán: " + string.Join(", ", chain.Select(x => x.name)) + ". Recuperas " + total + " gemas.",
                new AgDialog.Option { label = "Reembolsar", primary = true, run = () => { foreach (var x in chain) M01SkillTree.SetRank(m, x.id, 0); m.gems += total; M01SkillTree.Apply(); AgAudio.Sfx("reembolso"); AgToastView.Show("Reembolso: " + total + " gemas"); Render("n-" + n.id); } },
                new AgDialog.Option { label = "Cancelar", cancel = true });
        }

        // ---------------------------------------------------------------------------------------------- equipo
        void Equipo(RectTransform body)
        {
            var p = P; var d = D; int joined = d.members.Count(x => x.unlocked); float H = body.rect.height;
            string[] names = { "La bolivianita", "Platicio" };
            string[] roles = { "Hijo de los mineros más famosos de este mundo. No de muchas palabras.", "Hijo del Capitán Plata. Su primera aventura fuera de la mina." };
            float colW = joined == 1 ? 640 : (1800 - 420 - 60) / 2f, x = joined == 1 ? (1800 - 640) / 2 : 0;
            for (int k = 0; k < d.members.Length; k++)
            {
                var m = d.members[k]; if (!m.unlocked) continue; bool active = k == d.activeMember; int kk = k;
                var card = Panel(body, "miembro · " + names[k], x, 0, colW, H); if (active) card.Colors(p.miembroActivo, p.tinta, p.sombra);
                if (active && p.dark) { var ring = AgKit.Img(card.transform, "anillo", -4, -4, colW + 8, H + 8, AgShapes.Rounded, false); ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = AgShapes.R / 30f; ring.color = p.casco; ring.transform.SetSiblingIndex(1); }
                AgKit.Img(card.content, "cuerpo", 22, 22, colW - 44, 420, Body(k)); float y = 22 + 420;
                var h3 = AgKit.Text(card.content, "nombre", 22, y, colW - 44, 28 * 1.4f, names[k], AgFonts.BalooBold, 28, p.tinta, TextAlignmentOptions.MidlineLeft, false);
                if (active) { float nw = h3.GetPreferredValues(names[k]).x; var pill = AgKit.Card(card.content, "jugando", 22 + nw + 14, y + 8, 110, 24, 12, 0, 0, false); pill.Colors(p.estado, p.estado, Color.clear); AgKit.Text(pill.content, "t", 0, 0, 110, 24, "Jugando", AgFonts.BalooBold, 28 * .6f, Color.white, TextAlignmentOptions.Center, false); }
                y += 28 * 1.4f + 10;
                T(card.content, 22, y, colW - 44, roles[k], AgFonts.Nunito, 22, p.tinta, out var hr); y += hr + 12;
                Flow(card.content, 22, y, 22, p.tinta, "Vida " + m.health + " / " + m.maxHealth + " ·", "gem", m.gems + " gemas"); y += 22 * 1.4f + 12;
                Btn(card.content, "eq-jugar-" + k, 22, y + 8, active ? "Ya juegas con este personaje" : "Jugar con este personaje", () => Play(kk), 26, active, () => "Ya juegas con este personaje.", !active);
                float bw2 = 26 * 1.4f + 24; Btn(card.content, "eq-arbol-" + k, 22, y + 8 + bw2 + 8, "Ver su árbol", () => { inspect = kk; tab = "habilidades"; AgAudio.Ui("pestana"); Render(); });
                x += colW + 30;
            }
            if (joined > 1)
            {
                var r = Panel(body, "reglas", 1800 - 420, 0, 420, H); float y = 26;
                T(r.content, 26, y, 368, "Al cambiar de personaje", AgFonts.BalooBold, 28, p.tinta, out var h); y += h + 10;
                foreach (var li in new[] { "Cada uno conserva su vida: cambiar no cura.", "Las gemas son de cada personaje y no se transfieren.", "Examinar un árbol no cambia a quién controlas.", "No se puede cambiar durante una secuencia o con el control bloqueado." })
                { AgKit.Text(r.content, "•", 26, y, 20, 30, "•", AgFonts.Nunito, 22, p.tinta); T(r.content, 26 + 24, y, 368 - 24, li, AgFonts.Nunito, 22, p.tinta, out var hl); y += hl + 10; }
            }
        }
        void Play(int k)
        {
            var d = D; var player = UnityEngine.Object.FindAnyObjectByType<AfterglowPlayer>(); var rules = player ? player.GetComponent<M01PlayerRules>() : null;
            if (!rules || rules.Recovering || rules.scriptedControl || M01Expedition.Transitioning) { AgAudio.Sfx("ui_bloqueado"); AgToastView.Show("No se puede cambiar durante una secuencia o con el control bloqueado.", true); return; }
            d.activeMember = k; rules.ApplyMember(); AgAudio.Sfx("cambio_personaje");
            AgToastView.Show(k == 1 ? "Ahora juegas con Platicio" : "Ahora juegas con la bolivianita"); Render("eq-jugar-" + k);
        }

        // ---------------------------------------------------------------------------------------------- ajustes
        void Ajustes(RectTransform body)
        {
            var p = P; float rightW = 500, gapX = 50, leftW = 1800 - rightW - gapX, gapY = 26;
            // Apariencia y Texto (columna derecha)
            float aH = Section(body, 1800 - rightW, 0, rightW, "Apariencia", (c, y) => OptionRow(c, y, rightW, "Modo de la interfaz", new[] { ("aj-modo-claro", "Modo claro", !AgSettings.Dark, (Action)(() => SetMode(false))), ("aj-modo-oscuro", "Modo oscuro", AgSettings.Dark, (Action)(() => SetMode(true))) }, true));
            float tH = Section(body, 1800 - rightW, aH + gapY, rightW, "Texto", (c, y) => OptionRow(c, y, rightW, "Velocidad del texto", new[] { ("aj-tx-lenta", "Lenta", AgSettings.TextSpeed == 0, (Action)(() => SetSpeed(0))), ("aj-tx-normal", "Normal", AgSettings.TextSpeed == 1, (Action)(() => SetSpeed(1))), ("aj-tx-rapida", "Rápida", AgSettings.TextSpeed == 2, (Action)(() => SetSpeed(2))) }, true));
            // Sonido (izquierda, alto de las dos filas)
            float sH = aH + gapY + tH;
            Section(body, 0, 0, leftW, "Sonido", (c, y) =>
            {
                float y0 = y;
                y += Slider(c, y, "aj-mus", "Música", "music"); y += Slider(c, y, "aj-sfx", "Efectos", "sfx"); y += Slider(c, y, "aj-voz", "Murmullos de diálogo", "voice");
                y += OptionRow(c, y, leftW, "Murmullos", new[] { ("aj-mu-on", "Activados", AgSettings.Murmurs, (Action)(() => SetMurmurs(true))), ("aj-mu-off", "Desactivados", !AgSettings.Murmurs, (Action)(() => SetMurmurs(false))) }, false);
                return y - y0;
            }, sH);
            Section(body, 0, sH + gapY, leftW, "Información", (c, y) => { var b = Btn(c, "aj-cred", 32, y, "Créditos y licencias", () => { AgAudio.Ui("confirmar"); var keep = this; full.gameObject.SetActive(false); AgNav.Pop(layer); AgCredits.Show(() => { keep.full.gameObject.SetActive(true); keep.layer = AgNav.Push(keep.full, keep.Close, keep.OnKey, "menú"); AgNav.FocusKey("aj-cred", keep.layer); }); }, 26); return 26 * 1.4f + 16 + 14; });
        }
        float Section(Transform body, float x, float y, float w, string title, Func<Transform, float, float> fill, float fixedH = -1)
        {
            var p = P; var probeHolder = AgKit.Box(body, "medida", 0, 0, w, 10); float contentH = fill(probeHolder, 0); UnityEngine.Object.DestroyImmediate(probeHolder.gameObject);
            float h = fixedH > 0 ? fixedH : 26 + 28 * 1.4f + 10 + contentH + 26;
            var card = Panel(body, "ajustes · " + title, x, y, w, h);
            T(card.content, 32, 26, w - 64, title, AgFonts.BalooBold, 28, p.tinta, out var th); fill(card.content, 26 + th + 10); return h;
        }
        float Slider(Transform c, float y, string key, string label, string kind)
        {
            var p = P; float rowH = 44; int v = Mathf.RoundToInt(AgSettings.Volume(kind) * 100);
            AgKit.Text(c, "etiqueta", 32, y, 300, rowH, label, AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
            var wrap = AgKit.Box(c, "deslizador", 32 + 300 + 18, y + 7, 250, 30); var track = AgKit.Img(wrap, "pista", 0, 11, 250, 8, AgShapes.Rounded, false); track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = AgShapes.R / 4f; track.color = AgPalette.H("#efefef"); track.raycastTarget = true;
            var filled = AgKit.Img(wrap, "nivel", 0, 11, 250 * v / 100f, 8, AgShapes.Rounded, false); filled.type = Image.Type.Sliced; filled.pixelsPerUnitMultiplier = AgShapes.R / 4f; filled.color = p.chaleco;
            var knob = AgKit.Img(wrap, "mando", 250 * v / 100f - 10, 5, 20, 20, AgShapes.Circle, false); knob.color = p.chaleco;
            var value = AgKit.Text(c, "valor", 32 + 300 + 18 + 250 + 18, y, 80, rowH, v + " %", AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
            var focusRing = AgKit.Img(wrap, "foco", -8, -8, 266, 46, AgShapes.Dashed(266, 46, 8, 4, 100000, 0), false); focusRing.color = AgPalette.H("#f2b33d");
            var f = wrap.gameObject.AddComponent<AgFocusable>(); f.key = key; f.slider = true;
            f.restyle = x2 => focusRing.gameObject.SetActive(x2.focused);
            f.onSlide = dir => { AgSettings.SetVolume(kind, AgSettings.Volume(kind) + .05f * dir); AgAudio.Ui("foco"); Render(key); };
            f.onActivate = () => { };
            wrap.gameObject.AddComponent<AgSliderDrag>().Set(wrap, v2 => { AgSettings.SetVolume(kind, v2); Render(key); });
            f.Restyle();
            Btn(c, key + "-p", 32 + 300 + 18 + 250 + 18 + 80 + 18, y + (rowH - (26 * .8f * 1.4f + 16)) / 2, "▶ Probar", () => Try(kind), 26 * .8f);
            return rowH + 28;
        }
        float OptionRow(Transform c, float y, float w, string label, (string key, string text, bool on, Action act)[] opts, bool wrapLine)
        {
            var p = P; float y0 = y, bh = 26 * 1.4f + 16, x = 32 + 300 + 18;
            AgKit.Text(c, "etiqueta", 32, y, wrapLine ? w - 64 : 300, 44, label, AgFonts.Nunito, 26, p.tinta, TextAlignmentOptions.MidlineLeft, false);
            if (wrapLine) { y += 44 + 14; x = 32; }
            foreach (var (key, text, on, act) in opts)
            {
                string shown = on ? "● <u>" + text + "</u>" : text;
                var probe = AgKit.Text(c, "m", 0, 0, 10, 10, "● " + text, AgFonts.BalooBold, 26, p.tinta, TextAlignmentOptions.Left, false); float bw = probe.GetPreferredValues(probe.text).x + 40 + 8; UnityEngine.Object.Destroy(probe.gameObject);
                if (wrapLine && x + bw > w - 32) { x = 32; y += bh + 14; }
                AgKit.Button(c, key, x, y + (wrapLine ? 0 : (44 - bh) / 2), bw, bh, shown, () => { AgAudio.Ui("confirmar"); act(); Render(key); }, 26);
                x += bw + 18;
            }
            return (wrapLine ? y - y0 + bh : 44) + 28;
        }
        static void SetMode(bool dark) { AgSettings.Dark = dark; }
        static void SetSpeed(int s) { AgSettings.TextSpeed = s; }
        static void SetMurmurs(bool on) { AgSettings.Murmurs = on; }
        void Try(string kind)
        {
            if (kind == "music") { AgToastView.Show("Música de exploración"); return; }
            if (kind == "sfx") { AgAudio.Sfx("golpe_roca"); return; }
            AgRoot.Instance.StartCoroutine(Syllables());
        }
        static System.Collections.IEnumerator Syllables() { for (int n = 0; n < 7; n++) { AgAudio.Voice("platicio"); yield return new WaitForSecondsRealtime(.095f); } }
    }

    /// <summary>Encargos del Mundo 1 (Mundo_1_Diseno.md, como js/datos.js del prototipo). Q07 fue retirada.</summary>
    public static class AgQuests
    {
        public sealed class Q { public string id, level, title, giver, goal, reward, repeat; public int need; }
        public static readonly Q[] All =
        {
            new Q { id = "Q01", level = "N1", title = "Resistencias en la galería", giver = "Minero", goal = "Derrota 3 resistencias del área marcada.", need = 3, reward = "1 ofrenda y 5 dinero", repeat = "Se renueva en una nueva expedición" },
            new Q { id = "Q02", level = "N1", title = "El casco perdido", giver = "Minero", goal = "Recupera el casco del ramal y entrégalo.", need = 1, reward = "1 ofrenda y 8 dinero", repeat = "Única" },
            new Q { id = "Q03", level = "N2", title = "Carros marcados", giver = "Minero veterano", goal = "Coloca los 2 carros marcados en su apartadero y avisa.", need = 2, reward = "2 ofrendas", repeat = "Única" },
            new Q { id = "Q04", level = "N2", title = "La caja tras las rocas", giver = "Minero cansado", goal = "Abre las 3 rocas del desvío alto y devuelve la caja.", need = 1, reward = "1 ofrenda y 10 dinero", repeat = "Única" },
            new Q { id = "Q05", level = "N3", title = "Minero perdido", giver = null, goal = "Lleva al minero perdido caminando hasta la entrada de N3.", need = 1, reward = "2 ofrendas y 10 dinero", repeat = "Única" },
            new Q { id = "Q06", level = "N3", title = "Carteles torcidos", giver = null, goal = "Corrige 3 placas del ramal opcional.", need = 3, reward = "1 ofrenda", repeat = "Única" },
            new Q { id = "Q08", level = "N5", title = "Paquete en la vía", giver = "Minero de la estación", goal = "Recoge el paquete del recorrido y entrégalo en el andén.", need = 1, reward = "2 ofrendas y 1 Fragmento pulido", repeat = "Única" },
            new Q { id = "Q09", level = "N4", title = "Luz para el refugio", giver = null, goal = "Lleva el carro de luz al refugio indicado.", need = 1, reward = "2 ofrendas", repeat = "Única" },
            new Q { id = "Q10", level = "N4", title = "Cruce despejado", giver = null, goal = "Derrota 4 componentes del cruce.", need = 4, reward = "2 ofrendas y 12 dinero", repeat = "Se renueva en una nueva expedición" },
            new Q { id = "Q11", level = "Pueblo", title = "La caja escondida", giver = "Habitante", goal = "Recupera la caja escondida y devuélvela a su dueño.", need = 1, reward = "8 dinero y una aclaración", repeat = "Única opcional; aparece tras descubrir el fraude" }
        };
        /// <summary>1 dic (diseñador, Q03): progreso real. Los encargos de colocación cuentan sus eventos y los de objeto, el objeto en la mochila.</summary>
        public static int Count(M01Progress d, Q q, M01QuestState s)
        {
            if (s == null) return 0;
            switch (q.id)
            {
                case "Q03": return (d.events.Contains("Q03.CARRO1") ? 1 : 0) + (d.events.Contains("Q03.CARRO2") ? 1 : 0);
                case "Q02": return d.questItems.Contains("Q02.CASCO") ? 1 : s.count;
                case "Q04": return d.questItems.Contains("Q04.CAJA") ? 1 : s.count;
                case "Q08": return d.questItems.Contains("Q08.PAQUETE") ? 1 : s.count;
                default: return s.count;
            }
        }
    }

    /// <summary>Bocadillo con radios distintos por esquina (inv-detalle de Aventura: 44 44 44 10).</summary>
    public static class AgBubble
    {
        public static AgCard Make(Transform parent, string name, float x, float y, float w, float h, float tl, float tr, float br, float bl)
        {
            var p = AgPalette.Current; var rt = AgKit.Box(parent, name, x, y, w, h); var card = rt.gameObject.AddComponent<AgCard>();
            card.shadow = AgKit.Fill(rt, "sombra", p.sombra, Shape((int)w, (int)h, tl, tr, br, bl)); card.shadow.rectTransform.offsetMin = new Vector2(8, -8); card.shadow.rectTransform.offsetMax = new Vector2(8, -8);
            card.border = AgKit.Fill(rt, "borde", p.tinta, Shape((int)w, (int)h, tl, tr, br, bl));
            card.fill = AgKit.Fill(rt, "relleno", p.papel, Shape((int)w - 8, (int)h - 8, tl - 4, tr - 4, br - 4, bl - 4)); card.fill.rectTransform.offsetMin = new Vector2(4, 4); card.fill.rectTransform.offsetMax = new Vector2(-4, -4);
            var mask = card.fill.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = true; var g = AgKit.Stretch(card.fill.transform, "grano").gameObject.AddComponent<RawImage>(); g.texture = AgShapes.Dots; g.raycastTarget = false; g.uvRect = new Rect(0, 0, w / 14f, h / 14f);
            card.content = AgKit.Stretch(rt, "contenido"); return card;
        }
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Sprite Shape(int w, int h, float tl, float tr, float br, float bl)
        {
            string key = w + "x" + h + ":" + tl + "," + tr + "," + br + "," + bl; if (cache.TryGetValue(key, out var s) && s) return s;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); var px = new Color32[w * h];
            for (int yy = 0; yy < h; yy++) for (int xx = 0; xx < w; xx++)
            {
                float fx = xx + .5f, fy = h - yy - .5f; float r = fx < w / 2f ? (fy < h / 2f ? tl : bl) : (fy < h / 2f ? tr : br);
                float cx = Mathf.Clamp(fx, r, w - r), cy = Mathf.Clamp(fy, r, h - r); float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                px[yy * w + xx] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + .5f) * 255));
            }
            t.SetPixels32(px); t.Apply(); s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100); cache[key] = s; return s;
        }
    }

    /// <summary>Entrada del menú (menuPop): sube 30 px y crece de 0,97 a 1 con rebote, 0,28 s.</summary>
    public sealed class AgMenuPop : MonoBehaviour
    {
        float t; CanvasGroup cg; RectTransform rt;
        void Awake() { rt = (RectTransform)transform; cg = gameObject.AddComponent<CanvasGroup>(); Apply(0); }
        void Update() { t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / .28f); Apply(k); if (k >= 1) { Destroy(cg); Destroy(this); } }
        void Apply(float k) { float e = 1 + 2.5f * Mathf.Pow(k - 1, 3) + 1.5f * Mathf.Pow(k - 1, 2); rt.anchoredPosition = new Vector2(0, -30 * (1 - e)); rt.localScale = Vector3.one * Mathf.LerpUnclamped(.97f, 1, e); cg.alpha = k; }
    }
    /// <summary>Flecha ▶ del foco en las listas (apunta: se mueve 8 px, 0,6 s ida y vuelta).</summary>
    public sealed class AgArrow : MonoBehaviour
    {
        RectTransform rt; Vector2 basePos; void Awake() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; }
        void Update() { float k = Mathf.PingPong(Time.unscaledTime / .6f, 1); k = k * k * (3 - 2 * k); rt.anchoredPosition = basePos + new Vector2(8 * k, 0); }
    }
    /// <summary>Repetición de una textura de puntos según el tamaño (fondo del menú, 9 px).</summary>
    public sealed class AgUv : MonoBehaviour
    {
        public float cell = 9; RawImage img; void Awake() { img = GetComponent<RawImage>(); }
        void LateUpdate() { var s = img.rectTransform.rect.size; img.uvRect = new Rect(0, 0, s.x / (cell * 2), s.y / (cell * 2)); }
    }
    /// <summary>Arrastrar el deslizador con el ratón.</summary>
    public sealed class AgSliderDrag : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        RectTransform area; Action<float> onSet; float pending = -1;
        public void Set(RectTransform a, Action<float> set) { area = a; onSet = set; }
        float Value(UnityEngine.EventSystems.PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var lp); return Mathf.Clamp01((lp.x - area.rect.xMin) / area.rect.width); }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { pending = Value(e); }
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { pending = Value(e); }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { if (pending >= 0) onSet?.Invoke(pending); pending = -1; }
    }
}
