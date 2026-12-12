using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Carro sobre riel (N2). El jugador lo empuja caminando contra él a lo largo del riel; los topes limitan su recorrido.
    /// Sobre su placa registra un evento persistente: abre una reja o cuenta para Q03. Los carros marcados quedan
    /// enganchados en su apartadero. La palanca de topes devuelve los no enganchados a su inicio.
    ///
    /// 12 nov (N2 v3): vía con forma. Si <see cref="trunk"/> tiene puntos, el carro recorre esa polilínea y, tras su último
    /// punto, el ramal A o B que marque su aguja (<see cref="M01RailSwitch"/>). min, max, start y plate pasan a medirse en
    /// metros a lo largo de la vía (s). Sin puntos, la vía es recta en X como antes (s = x), y N2 y N4 no cambian.
    /// Las barreras (<see cref="M01CartBarrier"/>) detienen el carro mientras están activas: portón cerrado, puente levantado.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class M01RailCart : MonoBehaviour
    {
        public string cartId, eventId;
        public float min, max, start, plate, speed = 2.6f;
        public bool marked;
        public float halfLength = .68f;
        public Vector3[] trunk, branchA, branchB;
        public M01RailSwitch railSwitch;
        /// <summary>Placa de evento en la vía con forma (posición en el mundo). En la vía recta se usa «plate» (x).</summary>
        public Vector3 platePoint; public bool hasPlatePoint;
        public bool Latched { get; private set; }
        public float S => s;
        public bool OnTrunk => !Shaped || s <= TrunkLength + .01f;
        public bool Shaped => trunk != null && trunk.Length >= 2;
        public float TrunkLength { get; private set; }
        public bool OnPlate => Shaped ? (hasPlatePoint && (Flat(transform.position - platePoint) < .32f || AtEndPlate)) : Mathf.Abs(transform.position.x - plate) < .32f;
        /// <summary>
        /// 25 nov (diseñador, N04S05 bloqueado): si la placa está al final de la vía, el carro no puede centrarse en ella
        /// (el tope lo deja a medio largo del final, 0,73 m) y nunca se activaba. Cuenta como pisada cuando el carro llega
        /// al tope y la placa queda debajo de su caja.
        /// </summary>
        bool AtEndPlate => cum.Count > 0 && s >= max - .02f && PlateS >= max - .02f && Flat(transform.position - platePoint) < halfLength + .15f;
        AfterglowPlayer player; float s; bool onB;
        readonly List<Vector3> path = new List<Vector3>(); readonly List<float> cum = new List<float>();

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        void Awake() { BuildPath(); }

        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>();
            var data = M01Session.Instance.data;
            // 23 nov (diseñador): al morir o volver a la escena, el carro sigue donde se dejó.
            // 25 nov (diseñador, N04S05): también el carro que ya pisó su placa. Antes, si el evento existía, volvía siempre a
            // la placa, aunque la palanca de topes lo hubiera devuelto a su inicio. Se engancha solo si está sobre su placa.
            var saved = data.carts != null ? data.carts.Find(c => c.id == Key) : null;
            bool done = !string.IsNullOrEmpty(eventId) && data.events.Contains(eventId);
            if (saved != null)
            {
                if (Shaped) BuildPath(saved.onB); SetS(saved.s);
                if (done && marked && OnPlate) { SetS(PlateS); Latched = true; }
            }
            else if (done)
            {
                if (Shaped && hasPlatePoint && railSwitch) { Project(platePoint, out float off); if (off > .5f) BuildPath(!railSwitch.branchB); }
                SetS(PlateS); Latched = marked;
            }
            else SetS(start);
            // 1 dic (diseñador, Q03): un carro guardado sobre su placa sin el evento (la placa lógica de N02S07 estaba 1,1 m
            // más allá de la visible) cuenta al volver a la escena.
            if (!done && saved != null && !string.IsNullOrEmpty(eventId) && OnPlate) { data.events.Add(eventId); if (marked) { SetS(PlateS); Latched = true; Remember(); } }
        }

        string Key => gameObject.scene.name + "/" + cartId;
        void Remember()
        {
            var data = M01Session.Instance != null ? M01Session.Instance.data : null; if (data == null || string.IsNullOrEmpty(cartId)) return;
            if (data.carts == null) data.carts = new List<M01CartState>();
            var saved = data.carts.Find(c => c.id == Key);
            if (saved == null) data.carts.Add(saved = new M01CartState { id = Key });
            saved.s = s; saved.onB = onB;
        }

        float PlateS => Shaped ? (hasPlatePoint ? Project(platePoint, out _) : plate) : plate;

        /// <summary>Recalcula la vía con el ramal de la aguja. Solo se llama con el carro en el tronco.</summary>
        public void BuildPath(bool? forceB = null)
        {
            path.Clear(); cum.Clear();
            if (!Shaped) return;
            onB = forceB ?? (railSwitch ? railSwitch.branchB : onB);
            path.AddRange(trunk);
            TrunkLength = 0; for (int i = 1; i < trunk.Length; i++) TrunkLength += Vector3.Distance(trunk[i - 1], trunk[i]);
            var branch = onB ? branchB : branchA;
            if (branch != null) for (int i = 0; i < branch.Length; i++) if (i > 0 || Vector3.Distance(branch[0], trunk[trunk.Length - 1]) > .01f) path.Add(branch[i]);
            float total = 0; cum.Add(0);
            for (int i = 1; i < path.Count; i++) { total += Vector3.Distance(path[i - 1], path[i]); cum.Add(total); }
            min = Mathf.Max(0, min); max = total - halfLength - .05f;
        }

        public float Length => cum.Count > 0 ? cum[cum.Count - 1] : 0;

        Vector3 PointAt(float d, out Vector3 tangent)
        {
            if (!Shaped) { tangent = Vector3.right; var p = transform.position; p.x = d; return p; }
            for (int i = 1; i < path.Count; i++)
                if (d <= cum[i] || i == path.Count - 1)
                {
                    float seg = cum[i] - cum[i - 1]; float t = seg > 0 ? Mathf.Clamp01((d - cum[i - 1]) / seg) : 0;
                    tangent = (path[i] - path[i - 1]); tangent.y = 0; tangent = tangent.sqrMagnitude > 0 ? tangent.normalized : Vector3.right;
                    return Vector3.Lerp(path[i - 1], path[i], t);
                }
            tangent = Vector3.right; return path.Count > 0 ? path[0] : transform.position;
        }

        /// <summary>Distancia a lo largo de la vía del punto más cercano a «world»; «off» es la distancia en planta.</summary>
        public float Project(Vector3 world, out float off)
        {
            if (!Shaped) { off = Mathf.Abs(world.z - transform.position.z); return world.x; }
            float best = 1e9f, bestS = 0;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1], b = path[i]; Vector3 ab = b - a; ab.y = 0; Vector3 aw = world - a; aw.y = 0;
                float L2 = ab.sqrMagnitude; float t = L2 > 0 ? Mathf.Clamp01(Vector3.Dot(aw, ab) / L2) : 0;
                float d = (aw - ab * t).magnitude;
                if (d < best) { best = d; bestS = cum[i - 1] + Mathf.Sqrt(L2) * t; }
            }
            off = best; return bestS;
        }

        /// <summary>Vuelve al inicio. Un carro enganchado solo vuelve con «release» (palanca «Tope A» de N04S05, 25 nov).</summary>
        public void ResetToStart(bool release = false) { if (Latched && !release) return; Latched = false; s = start; if (Shaped && railSwitch && railSwitch.branchB != onB) BuildPath(); SetS(start); Remember(); }

        void SetS(float d)
        {
            s = Mathf.Clamp(d, min, max);
            var p = PointAt(s, out var tan);
            if (Shaped) { transform.position = p; transform.rotation = Quaternion.Euler(0, -Mathf.Atan2(tan.z, tan.x) * Mathf.Rad2Deg, 0); }
            else transform.position = p;
        }

        /// <summary>Límites de este empuje: topes y barreras activas en la vía.</summary>
        void Limits(out float lo, out float hi)
        {
            lo = min; hi = max;
            foreach (var b in M01CartBarrier.All)
            {
                if (!b || !b.Active) continue;
                float bs = Project(b.transform.position, out float off);
                if (off > .8f) continue;
                if (s <= bs) hi = Mathf.Min(hi, bs - halfLength - .05f); else lo = Mathf.Max(lo, bs + halfLength + .05f);
            }
        }

        AudioSource roll; float lastRoll; bool bumped = true;
        void LateUpdate() { if (roll && Time.time - lastRoll > .15f) { Destroy(roll.gameObject); roll = null; } }
        void Update()
        {
            if (Latched || Time.timeScale == 0 || !player || player.Dead) return;
            PointAt(s, out var tan);
            var delta = player.transform.position - transform.position;
            if (Mathf.Abs(delta.y) > .7f) return;
            Vector3 flat = new Vector3(delta.x, 0, delta.z);
            float along = Vector3.Dot(flat, tan), lateral = Vector3.Dot(flat, new Vector3(-tan.z, 0, tan.x));
            if (Mathf.Abs(lateral) > .75f) return;
            var mv = player.MoveInput; float push = Shaped ? Vector3.Dot(new Vector3(mv.x, 0, mv.y), tan) : mv.x;
            // El jugador está pegado a una cara del carro y avanza hacia él.
            bool fromBack = along < 0 && along > -(halfLength + .55f) && push > .4f;
            bool fromFront = along > 0 && along < halfLength + .55f && push < -.4f;
            if (!fromBack && !fromFront) return;
            Limits(out float lo, out float hi);
            float next = Mathf.Clamp(s + Mathf.Sign(push) * speed * Time.deltaTime, Mathf.Min(lo, s), Mathf.Max(hi, s));
            // 30 nov (S3): rumor mientras rueda y golpe seco al llegar al tope.
            if (Mathf.Abs(next - s) > 1e-4f) { lastRoll = Time.time; bumped = false; if (!roll && Afterglow.UI.AgRoot.Active) roll = Afterglow.UI.AgAudio.Loop("carro_rodar", transform, .7f); }
            else if (!bumped) { bumped = true; Afterglow.UI.AgAudio.Sfx("carro_tope", -1, .8f); }
            // Al volver al tronco, el carro adopta el ramal de la aguja para el siguiente empuje.
            SetS(next);
            if (Shaped && railSwitch && s <= TrunkLength + .01f && railSwitch.branchB != onB) { BuildPath(); SetS(s); }
            Remember();
            if (OnPlate && !string.IsNullOrEmpty(eventId))
            {
                var data = M01Session.Instance.data;
                if (!data.events.Contains(eventId)) { data.events.Add(eventId); M01Toast.Message("Vagoneta en su lugar", 2.2f); } // 1 dic (diseñador)
                if (marked) { SetS(PlateS); Latched = true; Remember(); }
            }
        }
    }
}
