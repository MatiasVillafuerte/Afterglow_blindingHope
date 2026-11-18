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
        public float wander = 2.5f, hover = 1.1f, detect = 7f, interval = 2.4f, shotSpeed = 5f, windup = .45f, mouthOpen = .35f; public int shotDamage = 1;
        /// <summary>Boca en el dibujo de boca abierta, como fracción de su tamaño desde el centro (x, cara a la derecha) y desde abajo (y).</summary>
        public Vector2 mouth = new Vector2(.14f, .2f);
        /// <summary>Altura del centro del dibujo sobre el suelo (justo por encima de la cabeza del jugador, 1,9 m).</summary>
        public float headHeight = 2.35f;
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
            // altura». El plano los dejaba flotando 2,6–4 m sobre el suelo más el desfase del dibujo; ahora el centro del
            // dibujo queda a «headHeight» sobre el suelo que tienen debajo (si no hay suelo cerca, sobre un hueco, no cambia).
            var start = transform.position;
            foreach (var hit in Physics.RaycastAll(start + Vector3.up * .2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<AfterglowPlayer>() || hit.collider.GetComponentInParent<AfterglowEnemy>()) continue;
                if (start.y - hit.point.y > 4.6f) break; // fondo de un hueco: se queda donde estaba
                transform.position = new Vector3(start.x, hit.point.y + headHeight - hover, start.z); Physics.SyncTransforms(); break;
            }
            home = transform.position; target = home;
            glow = new GameObject("Luz del Lighmet").AddComponent<Light>(); glow.transform.SetParent(transform, false); glow.transform.localPosition = Vector3.up * (hover + .5f);
            glow.type = LightType.Point; glow.color = new Color(.75f, 1f, .35f); glow.range = 6; glow.intensity = 2.2f; glow.shadows = LightShadows.None;
            if (body) { body.transform.localPosition = Vector3.up * hover; body.sprite = idle; }
        }
        void Update()
        {
            if (enemy.Defeated) { if (glow) glow.enabled = false; return; }
            if (Time.timeScale == 0 || !player) return;
            if (Vector3.Distance(transform.position, target) < .2f) target = home + new Vector3(Random.Range(-wander, wander), 0, Random.Range(-wander * .5f, wander * .5f));
            transform.position = Vector3.MoveTowards(transform.position, target, .8f * Time.deltaTime); Physics.SyncTransforms();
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
                nextShot = Time.time + interval; releaseAt = Time.time + windup; windupStart = Time.time; hitsAtCast = enemy.HitsTaken;
            }
        }
        void Shoot()
        {
            // La boca se abre y la bola nace en ella en el mismo fotograma.
            castUntil = Time.time + mouthOpen;
            if (body) body.sprite = cast;
            bool left = body ? body.flipX : player.position.x < transform.position.x;
            var b = body ? body.bounds : new Bounds(transform.position + Vector3.up * (hover + .4f), Vector3.one * .8f);
            var origin = new Vector3(b.center.x + (left ? -1 : 1) * mouth.x * b.size.x, b.min.y + mouth.y * b.size.y, b.center.z);
            var shot = new GameObject("Bola de fuego"); shot.transform.position = origin;
            var p = shot.AddComponent<M01Fireball>(); p.velocity = (player.position + Vector3.up * .9f - origin).normalized * shotSpeed; p.damage = shotDamage; p.sprite = fireball;
            Shots++; MouthOpenAtLastShot = body && body.sprite == cast; LastShotOrigin = origin; LastShotBounds = b;
        }
    }
}
