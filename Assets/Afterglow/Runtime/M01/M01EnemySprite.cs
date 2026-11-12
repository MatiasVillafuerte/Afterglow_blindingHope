using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Figura 2D del Resisworm a partir de las poses separadas de su lámina (Assets/Afterglow/Character/Enemigos).
    /// E07 (10 nov): las tres imágenes son tres presentaciones distintas del enemigo, no fotogramas. Cada ejemplar toma
    /// una al azar (estable por nombre, para que no cambie al volver a la sala) y la conserva; todos se mueven igual,
    /// dando brincos. Al preparar la mordida se agazapa (aplastado) y luego se estira hacia delante. Mira al jugador.
    /// </summary>
    public sealed class M01EnemySprite : MonoBehaviour
    {
        public AfterglowEnemy enemy;
        public SpriteRenderer body;
        public Sprite crouch, stand, hop;
        public float hopHeight = .35f, hopPeriod = .42f;
        /// <summary>Presentación elegida: 0 horizontal, 1 vertical, 2 en L.</summary>
        public int Variant { get; private set; } = -1;
        Transform player; Vector3 rest; Vector3 baseScale;

        void Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform; rest = body.transform.localPosition; baseScale = body.transform.localScale;
            var options = new[] { crouch, stand, hop };
            int seed = enemy ? StableHash(enemy.name) : Random.Range(0, 3);
            Variant = seed % 3; if (!options[Variant]) Variant = 0;
            body.sprite = options[Variant];
            // Las presentaciones vertical y en L miden 1,5 m de alto: se igualan a la horizontal (~1 m) para que el tamaño
            // del enemigo no dependa de la presentación.
            var size = body.sprite.bounds.size; float longest = Mathf.Max(size.x, size.y);
            if (longest > 1.05f) { baseScale *= 1.05f / longest; body.transform.localScale = baseScale; }
        }

        /// <summary>Hash estable entre sesiones (string.GetHashCode puede variar).</summary>
        static int StableHash(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h & 0x7fffffff; } }

        void LateUpdate()
        {
            if (!enemy || !body || Variant < 0) return;
            if (player) body.flipX = player.position.x < enemy.transform.position.x;
            float phase = enemy.AttackPhase;
            if (phase >= 0 && phase < .7f)
            {
                // Mordida: se agazapa y después se estira.
                float k = phase < .3f ? Mathf.Lerp(1, .8f, phase / .3f) : Mathf.Lerp(.8f, 1.12f, (phase - .3f) / .4f);
                body.transform.localScale = new Vector3(baseScale.x * (2 - k), baseScale.y * k, baseScale.z);
                body.transform.localPosition = rest; return;
            }
            if (enemy.Moving)
            {
                float t = (Time.time % hopPeriod) / hopPeriod;
                float lift = Mathf.Sin(t * Mathf.PI);
                // Aplasta al tocar el suelo y se estira en el aire.
                float squash = t < .12f || t > .88f ? .9f : 1 + lift * .06f;
                body.transform.localScale = new Vector3(baseScale.x * (2 - squash), baseScale.y * squash, baseScale.z);
                body.transform.localPosition = rest + Vector3.up * lift * hopHeight;
            }
            else
            {
                body.transform.localScale = baseScale;
                body.transform.localPosition = rest + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 2.2f)) * .04f;
            }
        }
    }
}
