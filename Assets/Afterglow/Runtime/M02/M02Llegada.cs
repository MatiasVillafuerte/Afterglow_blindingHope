using System;
using System.Collections;
using System.Collections.Generic;
using Afterglow.M01;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M02
{
    /// <summary>
    /// 2 dic 2026 (diseñador): viaje entre mundos y llegada jugable a una cueva del Mundo 2 (sustituye a «Continuará»).
    /// Escena Scenes/M02/M02_LLEGADA. Al subir a la vagoneta en N06S02, M01Ending carga esta escena con DesdeViaje = true:
    /// 1. VIAJE (38 s, sin control): la vagoneta 3D con Bolivianita y Platicio de rodillas, delante de las capas del viaje
    ///    (Resources/Parallax/Viaje, exportadas de la demo aceptada): salida de las galerías → umbral húmedo → boca del túnel →
    ///    desfiladero con cataratas → entrada a la cueva. Las capas van unidas a la cámara y se desplazan f veces la distancia
    ///    recorrida (tabla distancia–tiempo de la demo). Espacio o Enter omiten el viaje (Esc es el menú de pausa).
    /// 2. LLEGADA: fundido corto a la cueva jugable; la vagoneta queda parada junto al andén, bajan, diálogo VIA.01–04 (texto
    ///    propuesto, pendiente de aprobación) y vuelve el control con la cámara de exploración.
    /// Estados (eventos de la partida): FIN.VIAJE (subió a la vagoneta) → M02.LLEGADA (llegó) → M02.LLEGADA_DIALOGO.
    /// Cargar una partida con FIN.VIAJE y sin M02.LLEGADA lleva aquí sin repetir el viaje (M01Ending.Resume). No hay autoguardado.
    /// </summary>
    public sealed class M02Llegada : MonoBehaviour
    {
        public const string Escena = "M02_LLEGADA", EventoLlegada = "M02.LLEGADA", EventoDialogo = "M02.LLEGADA_DIALOGO";
        public static readonly string[] Dialogo = { "VIA.01", "VIA.02", "VIA.03", "VIA.04" };
        /// <summary>Lo pone M01Ending al subir a la vagoneta: esta carga reproduce el viaje.</summary>
        public static bool DesdeViaje;
        /// <summary>Punto del andén donde aparece el jugador (también para M01Expedition.Travel).</summary>
        public static readonly Vector3 Anden = new Vector3(9f, .25f, 0f);

        [Header("Escena")] public Transform vagoneta; public Transform paradaVagoneta, origenViaje, puntoJugador, puntoCompanero;
        public Transform vista; public float duracionFundido = .5f;

        public string Estado { get; private set; } = "Inactivo";
        public float T { get; private set; }
        public bool Omitido { get; private set; }
        public Transform Companero { get; private set; }

        AfterglowPlayer player; M01PlayerRules rules; CharacterController cc; Camera cam; AfterglowCamera follow; M01Dialogue dialogue;
        M01Progress Data => M01Session.Instance.data;
        static readonly Vector3 AsientoA = new Vector3(-.38f, -.27f, 0), AsientoB = new Vector3(.42f, -.27f, .05f);

        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>(); rules = player.GetComponent<M01PlayerRules>(); cc = player.GetComponent<CharacterController>();
            cam = Camera.main; follow = cam ? cam.GetComponent<AfterglowCamera>() : null; dialogue = FindAnyObjectByType<M01Dialogue>();
            Companero = CrearCompanero();
            bool viaje = DesdeViaje; DesdeViaje = false;
            if (Data.events.Contains(EventoLlegada)) { Explorar(); return; }
            StartCoroutine(viaje ? Viaje() : Llegada(false));
        }

        // ------------------------------------------------------------------ acompañante: el miembro que no se controla
        Transform CrearCompanero()
        {
            GameObject go;
            if (Data.activeMember == 0)
            {
                var prefab = Resources.Load<GameObject>("Personajes/Platicio"); if (!prefab) return null;
                go = Instantiate(prefab); go.name = "Platicio (acompañante)";
                var rig = go.GetComponent<M01CharacterRig>(); if (rig) { rig.displayName = "Platicio"; rig.pace = false; rig.faceTarget = player.transform; }
            }
            else
            {   // se juega con Platicio: copia de la figura de la bolivianita (como el viaje antiguo de M01Ending)
                go = Instantiate(player.visual.gameObject); go.name = "La bolivianita (acompañante)";
                foreach (Transform c in go.transform) if (c.name.StartsWith("Figura de Platicio")) c.gameObject.SetActive(false);
                foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = !r.name.StartsWith("Pickaxe") && !r.name.StartsWith("Figura de Platicio");
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (!(mb is M01CharacterRig)) mb.enabled = false;
                var s = go.transform.localScale; s.x = Mathf.Abs(s.x); go.transform.localScale = s;
            }
            go.transform.position = puntoCompanero ? puntoCompanero.position : Anden + Vector3.left * 1.4f;
            return go.transform;
        }

        void Rodillas(bool si)
        {
            foreach (var t in new[] { player.animator ? player.animator.transform : player.visual, Companero })
            {
                if (!t) continue; var anim = t.GetComponentInChildren<Animator>(); var g = anim ? anim.gameObject : t.gameObject;
                var k = g.GetComponent<M01KneelPose>(); if (si && !k) g.AddComponent<M01KneelPose>(); if (!si && k) Destroy(k);
            }
        }
        void Sentar(Vector3 carro)
        {
            vagoneta.position = carro; player.transform.position = carro + AsientoA; if (Companero) Companero.position = carro + AsientoB;
            player.RestoreWorldOneFacing(Vector3.right);
            if (Companero) foreach (var rig in Companero.GetComponentsInChildren<M01CharacterRig>()) if (rig.visual) { var vs = rig.visual.localScale; vs.x = Mathf.Abs(vs.x); rig.visual.localScale = vs; }
        }
        void Control(bool si)
        {
            rules.scriptedControl = !si; cc.enabled = si; if (follow) follow.enabled = si;
            var hud = FindAnyObjectByType<Afterglow.UI.AgHud>(FindObjectsInactive.Include); if (hud) hud.gameObject.SetActive(si);
            // también las pistas de controles y demás del HUD de la escena: en la cinemática no se controla nada
            var escenaHud = FindAnyObjectByType<AfterglowHUD>(FindObjectsInactive.Include); var lienzo = escenaHud ? escenaHud.GetComponentInParent<Canvas>(true) : null; if (lienzo) lienzo.enabled = si;
            if (Companero) { var f = Companero.GetComponent<M01Follower>(); if (f) f.following = si; }
        }
        IEnumerator Fundido(float a, float b, float s)
        {
            var fade = rules ? rules.fade : null; if (!fade) yield break; fade.transform.SetAsLastSibling();
            for (float t = 0; t < s; t += Time.unscaledDeltaTime) { fade.alpha = Mathf.Lerp(a, b, t / s); yield return null; }
            fade.alpha = b;
        }

        // ------------------------------------------------------------------ 1 · viaje
        IEnumerator Viaje()
        {
            Estado = "Viaje"; Control(false); Rodillas(true);
            var capas = M02CapasViaje.Crear(cam); if (capas == null) { yield return Llegada(false); yield break; }
            float dur = capas.Duracion; var origen = origenViaje ? origenViaje.position : new Vector3(-400, 0, 0);
            Sentar(origen);
            // cámara cinematográfica: la vagoneta (rueda sobre la cota 712 px) en x = carroX px, plano lateral a 17,1 m
            float pxu = capas.PxPorMetro, dist = follow ? follow.rideDistance : 17.1f;
            cam.transform.rotation = Quaternion.identity;
            var aviso = Aviso("Espacio · Omitir viaje");
            StartCoroutine(Fundido(1, 0, duracionFundido));
            for (T = 0; T < dur; T += Time.deltaTime)
            {
                float u = T / dur; capas.Fijar(u, T);
                float carroPx = capas.CarroX(u), bote = Mathf.Sin(T * 9) * .015f;
                vagoneta.position = origen + Vector3.up * bote; player.transform.position = vagoneta.position + AsientoA; if (Companero) Companero.position = vagoneta.position + AsientoB;
                cam.transform.SetPositionAndRotation(new Vector3(origen.x + (capas.Ancho * .5f - carroPx) / pxu, origen.y + (capas.RailY - 540) / pxu, origen.z - dist), Quaternion.identity);   // plano lateral sin inclinación: la rueda cae en la vía dibujada
                if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)) { Omitido = true; break; }
                if (u > .985f) break;   // ya dentro de la cueva, casi parada
                yield return null;
            }
            if (aviso) Destroy(aviso);
            yield return Fundido(0, 1, duracionFundido);
            capas.Destruir();
            yield return Llegada(true);
        }

        // ------------------------------------------------------------------ 2 · llegada
        IEnumerator Llegada(bool fundidoHecho)
        {
            Estado = "Llegada"; Control(false); Rodillas(true);
            if (!fundidoHecho) { var fade = rules.fade; if (fade) fade.alpha = 1; }
            var parada = paradaVagoneta ? paradaVagoneta.position : new Vector3(5.2f, 0, 0);
            Sentar(parada);
            if (!Data.events.Contains(EventoLlegada)) Data.events.Add(EventoLlegada);
            if (follow) { follow.enabled = true; follow.Snap(); follow.enabled = false; }
            yield return Fundido(1, 0, duracionFundido);
            // bajan al andén con un saltito
            Vector3 a0 = player.transform.position, b0 = Companero ? Companero.position : Vector3.zero;
            Vector3 a1 = puntoJugador ? puntoJugador.position : Anden, b1 = puntoCompanero ? puntoCompanero.position : Anden + Vector3.left * 1.4f;
            Rodillas(false);
            for (float t = 0; t < .7f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / .7f), arco = Mathf.Sin(k * Mathf.PI) * .9f;
                player.transform.position = Vector3.Lerp(a0, a1, k) + Vector3.up * arco;
                if (Companero) Companero.position = Vector3.Lerp(b0, b1, Mathf.Clamp01(k * 1.15f - .15f)) + Vector3.up * Mathf.Sin(Mathf.Clamp01(k * 1.15f - .15f) * Mathf.PI) * .8f;
                yield return null;
            }
            player.transform.position = a1; if (Companero) Companero.position = b1;
            if (follow) { follow.enabled = true; follow.Snap(); }
            Estado = "Diálogo";
            if (dialogue && !Data.events.Contains(EventoDialogo))
            {
                bool fin = false; dialogue.Begin(Dialogo, () => fin = true);
                for (float t = 0; !fin && t < 120; t += Time.unscaledDeltaTime) yield return null;
                Data.events.Add(EventoDialogo);
            }
            Explorar();
        }

        void Explorar()
        {
            Estado = "Exploración";
            if (vagoneta && paradaVagoneta) vagoneta.position = paradaVagoneta.position;
            Control(true); if (follow) follow.Snap();
            if (Companero && !Companero.GetComponent<M01Follower>()) Companero.gameObject.AddComponent<M01Follower>();
        }

        GameObject Aviso(string texto)
        {
            var go = new GameObject("Aviso de omitir", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)); var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 400;
            var sc = go.GetComponent<UnityEngine.UI.CanvasScaler>(); sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            var t = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); t.transform.SetParent(go.transform, false);
            var r = (RectTransform)t.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0); r.anchoredPosition = new Vector2(-40, 40); r.sizeDelta = new Vector2(600, 50);
            t.text = texto; t.fontSize = 28; t.alignment = TextAlignmentOptions.MidlineRight; t.color = new Color(1, .97f, .9f, .85f);
            return go;
        }
    }
}
