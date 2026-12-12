using System.Linq;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Lighmet (GDD 7.2, N4): 4 de vida. Espíritu de fuego que levita sin rumbo fijo dentro de su zona. Al detectar al
    /// jugador lanza bolas de fuego. El espíritu y cada proyectil emiten luz que ayuda a orientarse en la oscuridad.
    ///
    /// E11 (10 nov): arte nuevo. Durante el aviso conserva la boca cerrada, tiembla y su luz se aviva; la bola sale de la
    /// boca en el mismo fotograma en que la abre, y la boca queda abierta un instante después del disparo.
    /// </summary>
    [RequireComponent(typeof(AfterglowEnemy))]
    public sealed class M01Lighmet : MonoBehaviour
    {
        public float wander = 2.5f, hover = 1.1f, detect = 11f, interval = 2.4f, shotSpeed = 5f, windup = .45f, mouthOpen = .35f; public int shotDamage = 1;
        /// <summary>1 dic (diseñador): bolas de fuego un 25 % más lentas y un 20 % menos de tiempo entre disparos (sobre los valores de cada escena).</summary>
        public const float SpeedFactor = .75f, IntervalFactor = .8f;
        /// <summary>
        /// 25 nov (diseñador): más alcance (7 → 11 m) y persecución. Al ver a la protagonista la sigue a «chaseSpeed», sin
        /// acercarse a menos de «keepDistance» y sin alejarse más de «leash» de su sitio; si la pierde, vuelve a pasear allí.
        /// </summary>
        public float chaseSpeed = 1.8f, keepDistance = 3f, leash = 8f;
        public bool Chasing { get; private set; }
        /// <summary>Boca en el dibujo de boca abierta, como fracción de su tamaño desde el centro (x, cara a la derecha) y desde abajo (y).</summary>
        public Vector2 mouth = new Vector2(.14f, .2f);
        /// <summary>17 nov: altura prevista sobre el suelo. Sustituida el 25 nov por <see cref="drawingHeight"/>; se conserva porque las escenas la guardan.</summary>
        public float headHeight = 2.35f;
        /// <summary>
        /// 25 nov (diseñador, captura de N04S03): altura del centro del dibujo sobre el suelo, la del Lighmet bajo que marcó como
        /// sugerida (≈ 3,3 m) o un poco más. Antes el ajuste no se aplicaba sobre el vacío entre islas y no medía el desfase del
        /// dibujo, así que en N4 el dibujo quedaba a ≈ 5,7 m y apenas alcanzaba a disparar.
        /// 25 nov (segunda revisión del diseñador): «dos cuadrados de la cuadrícula más abajo» (cuadrícula de 1 m): 3,4 → 1,4 m,
        /// a la altura de la cabeza de la protagonista (1,64 m).
        /// </summary>
        public float drawingHeight = 1.4f;
        public int Shots { get; private set; }
        public bool MouthOpenAtLastShot { get; private set; }
        /// <summary>Punto de salida del último disparo y su distancia a la figura, para pruebas.</summary>
        public Vector3 LastShotOrigin { get; private set; }
        public Bounds LastShotBounds { get; private set; }
        public SpriteRenderer body; public Sprite idle, cast, fireball;
        AfterglowEnemy enemy; Transform player; Vector3 home, target; float nextShot, castUntil, releaseAt = -1, windupStart; int hitsAtCast; Light glow;
        void Awake() { enemy = GetComponent<AfterglowEnemy>(); enemy.stationary = true; }
        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform;
            // 17 nov (diseñador): «no tan arriba, a la altura del jugador (de su cabeza más arriba) y que se queden en esa
            // altura». 25 nov (diseñador): más abajo, a la altura del Lighmet que marcó en N04S03. El centro real del dibujo
            // (medido con sus bounds) queda a «drawingHeight» sobre el suelo de debajo o, sobre el vacío, sobre la isla más cercana.
            var start = transform.position;
            if (body) body.transform.localPosition = Vector3.up * hover;
            float? floor = FloorBelow(start) ?? NearestFloor(start);
            if (floor.HasValue)
            {
                float offset = body ? body.bounds.center.y - start.y : hover + .4f;
                transform.position = new Vector3(start.x, floor.Value + drawingHeight - offset, start.z); Physics.SyncTransforms();
            }
            home = transform.position; target = home;
            glow = new GameObject("Luz del Lighmet").AddComponent<Light>(); glow.transform.SetParent(transform, false); glow.transform.localPosition = Vector3.up * (hover + .5f);
            glow.type = LightType.Point; glow.color = new Color(.75f, 1f, .35f); glow.range = 6; glow.intensity = 2.2f; glow.shadows = LightShadows.None;
            if (body) { body.transform.localPosition = Vector3.up * hover; body.sprite = idle; }
        }
        bool Ignored(Collider c) => c.isTrigger || c.transform.IsChildOf(transform) || c.GetComponentInParent<AfterglowPlayer>() || c.GetComponentInParent<AfterglowEnemy>();
        /// <summary>Suelo justo debajo (hasta 8 m), o null sobre un hueco.</summary>
        float? FloorBelow(Vector3 p)
        {
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * .2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!Ignored(hit.collider)) return hit.point.y;
            return null;
        }
        /// <summary>Sobre el vacío (islas de N4): la cara superior del suelo transitable más cercano en horizontal, hasta 10 m.</summary>
        float? NearestFloor(Vector3 p)
        {
            float best = float.MaxValue; float? y = null;
            foreach (var c in Physics.OverlapBox(new Vector3(p.x, p.y - 6, p.z), new Vector3(10, 9, 10), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(c)) continue; var b = c.bounds; if (b.size.x < 1.2f || b.size.z < 1.2f || b.max.y > p.y + 1) continue;
                var q = c.ClosestPoint(new Vector3(p.x, b.max.y, p.z)); float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                if (d < best) { best = d; y = b.max.y; }
            }
            return y;
        }
        void Update()
        {
            if (enemy.Defeated) { if (glow) glow.enabled = false; return; }
            if (Time.timeScale == 0 || !player) return;
            var toPlayer = player.position - transform.position; toPlayer.y = 0;
            Chasing = toPlayer.magnitude < detect;
            if (Chasing)
            {
                var goal = player.position - toPlayer.normalized * keepDistance; var off = goal - home; off.y = 0;
                if (off.magnitude > leash) off = off.normalized * leash;
                goal = home + off; goal.y = home.y; target = transform.position;
                transform.position = Vector3.MoveTowards(transform.position, goal, chaseSpeed * Time.deltaTime);
            }
            else
            {
                if (Vector3.Distance(transform.position, target) < .2f) target = home + new Vector3(Random.Range(-wander, wander), 0, Random.Range(-wander * .5f, wander * .5f));
                transform.position = Vector3.MoveTowards(transform.position, target, .8f * Time.deltaTime);
            }
            Physics.SyncTransforms();
            bool winding = releaseAt >= 0;
            if (body)
            {
                var shake = winding ? new Vector3(Mathf.Sin(Time.time * 70) * .03f, 0, 0) : Vector3.zero;
                body.transform.localPosition = Vector3.up * (hover + Mathf.Sin(Time.time * 2.4f) * .12f) + shake;
                body.flipX = player.position.x < transform.position.x;
                body.sprite = Time.time < castUntil ? cast : idle;
            }
            glow.intensity = winding ? Mathf.Lerp(2.2f, 4.5f, Mathf.Clamp01((Time.time - windupStart) / windup)) : 2f + Mathf.Sin(Time.time * 9) * .25f;
            var d = player.position - transform.position;
            // Aviso legible: el conjuro dura «windup» con el sprite de lanzamiento; un golpe del pico durante el aviso lo cancela.
            if (releaseAt >= 0)
            {
                if (enemy.HitsTaken > hitsAtCast) { releaseAt = -1; }
                else if (Time.time >= releaseAt) { releaseAt = -1; Shoot(); }
            }
            else if (d.magnitude < detect && Time.time >= nextShot)
            {
                nextShot = Time.time + interval * IntervalFactor; releaseAt = Time.time + windup; windupStart = Time.time; hitsAtCast = enemy.HitsTaken;
            }
        }
        void Shoot()
        {
            Afterglow.UI.AgAudio.Sfx("lighmet_disparo");
            // La boca se abre y la bola nace en ella en el mismo fotograma.
            castUntil = Time.time + mouthOpen;
            if (body) body.sprite = cast;
            bool left = body ? body.flipX : player.position.x < transform.position.x;
            var b = body ? body.bounds : new Bounds(transform.position + Vector3.up * (hover + .4f), Vector3.one * .8f);
            var origin = new Vector3(b.center.x + (left ? -1 : 1) * mouth.x * b.size.x, b.min.y + mouth.y * b.size.y, b.center.z);
            var shot = new GameObject("Bola de fuego"); shot.transform.position = origin;
            var p = shot.AddComponent<M01Fireball>(); p.velocity = (player.position + Vector3.up * .9f - origin).normalized * shotSpeed * SpeedFactor; p.damage = shotDamage; p.sprite = fireball;
            Shots++; MouthOpenAtLastShot = body && body.sprite == cast; LastShotOrigin = origin; LastShotBounds = b;
        }
    }
}
