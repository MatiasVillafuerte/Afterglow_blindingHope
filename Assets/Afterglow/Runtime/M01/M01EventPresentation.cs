using System.Collections;
using System.Linq;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3): presentación breve de cámara la primera vez que aparece un evento durante el juego
    /// (palanca de la reja de S04, placa de la vagoneta de S05). Si el evento ya existía al cargar, no se repite.
    /// Mientras dura, la protagonista no tiene control ni recibe daño (BlocksControl) y los enemigos y proyectiles quedan
    /// quietos; después tiene 0,5 s más de invulnerabilidad. No toca Time.timeScale.
    /// </summary>
    public sealed class M01EventPresentation : MonoBehaviour
    {
        public string eventId; public Vector3 target; public float travel = .6f, hold = 1.6f;
        bool had; public bool Played { get; private set; } public bool Running { get; private set; }

        void Start() { had = M01Session.Instance.data.events.Contains(eventId); }

        void Update()
        {
            if (had || Running) return;
            if (!M01Session.Instance.data.events.Contains(eventId)) return;
            had = true; StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            Running = true;
            var player = FindAnyObjectByType<AfterglowPlayer>(); var rules = player ? player.GetComponent<M01PlayerRules>() : null;
            if (rules) rules.scriptedControl = true;
            var frozen = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(b => b.enabled && (b is AfterglowEnemy || b is M01Lighmet || b is M01Gasplode || b is M01Drilly || b is M01Hangzzer || b is M01Fireball)).ToArray();
            foreach (var b in frozen) b.enabled = false;
            Vector3 from = player ? player.transform.position + Vector3.up : target;
            for (float t = 0; t < travel; t += Time.deltaTime) { AfterglowCamera.FocusOverride = Vector3.Lerp(from, target, Mathf.SmoothStep(0, 1, t / travel)); yield return null; }
            AfterglowCamera.FocusOverride = target;
            for (float t = 0; t < hold; t += Time.deltaTime) yield return null;
            for (float t = 0; t < travel; t += Time.deltaTime) { AfterglowCamera.FocusOverride = Vector3.Lerp(target, from, Mathf.SmoothStep(0, 1, t / travel)); yield return null; }
            AfterglowCamera.FocusOverride = null;
            foreach (var b in frozen) if (b) b.enabled = true;
            if (player) player.GrantInvulnerability(.5f);
            if (rules) rules.scriptedControl = false;
            Running = false; Played = true;
        }
    }
}
