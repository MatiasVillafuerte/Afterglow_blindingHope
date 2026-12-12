using System.Linq;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Gasplode (GDD 7.2, N3): sensor de gas inmóvil. Al detectar al jugador dentro de su zona se alarma y explota.
    /// Se puede rodear. Parámetros de prueba: 1 de vida, zona de aviso 2,6 m, radio de explosión 1,9 m, daño 2.
    /// Un pico lo desactiva.
    ///
    /// E09 (10 nov): sin estirarse. Avisa alternando negro → rojo → negro → rojo en 0,5 s mientras muestra en el suelo
    /// el área de la explosión (como las piedras del jefe); después estalla en una onda 3D que crece hasta ese radio.
    /// El daño se calcula con la distancia en el momento de estallar.
    /// </summary>
    [RequireComponent(typeof(AfterglowEnemy))]
    public sealed class M01Gasplode : MonoBehaviour
    {
        public float warnRadius = 2.6f, blastRadius = 1.9f, fuse = .5f, waveTime = .4f; public int blastDamage = 2;
        public SpriteRenderer body; public Sprite idle, alert, blast;
        public string State { get; private set; } = "Quieto";
        /// <summary>Número de cambios negro/rojo mostrados durante el aviso (para pruebas).</summary>
        public int Flashes { get; private set; }
        public bool AreaShown { get; private set; }
        public bool WaveShown { get; private set; }
        AfterglowEnemy enemy; Transform player; float armedAt = -1, blastAt; Transform area, wave; Material areaMat, waveMat; int lastStep = -1;
        void Awake() { enemy = GetComponent<AfterglowEnemy>(); enemy.stationary = true; }
        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform; if (body && idle) body.sprite = idle;
            // 25 nov (diseñador): el Gasplode no tiene gravedad (stationary) y se quedaba donde se colocó a mano; varios
            // estaban hasta 17 cm bajo el suelo (N03S02–S04) y su círculo de aviso quedaba debajo, atravesando el suelo.
            // Se apoya en el suelo que tiene debajo (o encima, si se hundió) al empezar.
            var floor = FloorY(); if (floor.HasValue && Mathf.Abs(transform.position.y - (floor.Value + .05f)) > .01f) { var p = transform.position; p.y = floor.Value + .05f; transform.position = p; Physics.SyncTransforms(); }
        }
        /// <summary>Altura del suelo bajo el Gasplode (rayo desde 0,6 m por encima, hasta 1,6 m: no salta a un puente o techo), sin contar enemigos ni jugador.</summary>
        float? FloorY()
        {
            foreach (var h in Physics.RaycastAll(transform.position + Vector3.up * .6f, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!h.collider.GetComponentInParent<AfterglowEnemy>() && !h.collider.GetComponentInParent<AfterglowPlayer>()) return h.point.y;
            return null;
        }

        static Material Translucent(Color c) { var m = new Material(Shader.Find("Sprites/Default")); m.color = c; return m; }

        void Update()
        {
            if (Time.timeScale == 0 || !player) return;
            if (State == "Explotó") { Wave(); return; }
            if (enemy.Defeated) { State = "Desactivado"; if (area) Destroy(area.gameObject); return; }
            var d = player.position - transform.position; d.y = 0;
            if (State == "Quieto" && d.magnitude < warnRadius && Mathf.Abs(player.position.y - transform.position.y) < 1.2f) Arm();
            if (State == "Alarma")
            {
                float t = Time.time - armedAt;
                int step = Mathf.Min(3, (int)(t / (fuse / 4)));
                if (step != lastStep) { lastStep = step; Flashes++; if (body) body.sprite = step % 2 == 0 ? idle : alert; }
                if (area) { float pulse = 1 + Mathf.Sin(t * 30) * .03f; area.localScale = new Vector3(blastRadius * 2 * pulse, .01f, blastRadius * 2 * pulse); areaMat.color = new Color(1, .12f, .08f, .25f + .2f * (step % 2)); }
                if (t >= fuse) Explode();
            }
        }

        void Arm()
        { Afterglow.UI.AgAudio.Sfx("gasplode_aviso");
            State = "Alarma"; armedAt = Time.time; Flashes = 0; lastStep = -1;
            var a = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(a.GetComponent<Collider>()); a.name = "Área de la explosión";
            var fy = FloorY(); a.transform.position = new Vector3(transform.position.x, (fy ?? transform.position.y) + .04f, transform.position.z); // siempre sobre el suelo real a.transform.localScale = new Vector3(blastRadius * 2, .01f, blastRadius * 2);
            areaMat = Translucent(new Color(1, .12f, .08f, .3f)); a.GetComponent<MeshRenderer>().sharedMaterial = areaMat; area = a.transform; AreaShown = true;
        }

        void Explode()
        {
            Afterglow.UI.AgAudio.Sfx("gasplode_explosion");
            State = "Explotó"; blastAt = Time.time;
            if (area) Destroy(area.gameObject);
            if (body && blast) { body.sprite = blast; body.transform.localScale = Vector3.one * 1.3f; }
            var w = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(w.GetComponent<Collider>()); w.name = "Onda de la explosión";
            w.transform.position = transform.position + Vector3.up * .4f; w.transform.localScale = Vector3.one * .2f;
            waveMat = Translucent(new Color(1f, .55f, .15f, .6f)); w.GetComponent<MeshRenderer>().sharedMaterial = waveMat; wave = w.transform; WaveShown = true;
            var flash = new GameObject("Destello").AddComponent<Light>(); flash.transform.SetParent(w.transform, false); flash.type = LightType.Point; flash.color = new Color(1, .6f, .25f); flash.range = blastRadius * 3; flash.intensity = 4;
            var p = player.GetComponent<AfterglowPlayer>(); var dist = player.position - transform.position; dist.y = 0;
            if (dist.magnitude <= blastRadius && p) p.TakeDamage(blastDamage);
            var col = GetComponent<CharacterController>(); if (col) col.enabled = false;
            enemy.enabled = false;
        }

        void Wave()
        {
            float k = (Time.time - blastAt) / waveTime;
            if (wave)
            {
                if (k >= 1) { Destroy(wave.gameObject); if (body) body.enabled = false; return; }
                wave.localScale = Vector3.one * Mathf.Lerp(.2f, blastRadius * 2, Mathf.Sqrt(k));
                waveMat.color = new Color(1f, .55f, .15f, .6f * (1 - k));
            }
            if (body && k > .6f) body.color = new Color(1, 1, 1, Mathf.Clamp01((1 - k) / .4f));
        }
    }
}
