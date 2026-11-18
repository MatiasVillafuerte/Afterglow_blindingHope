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
        public string eventId; public Vector3 target; public float travel = .6f, hold = 1.0f, pitchBoost = 16f;
        bool had; public bool Played { get; private set; } public bool Running { get; private set; }

        void Start() { had = M01Session.Instance.data.events.Contains(eventId); }
        void OnDisable() { if (Running) { AfterglowCamera.PitchBoost = 0; AfterglowCamera.FocusOverride = null; M01Occluders.Clear(); if (M01Gate.Waiting == eventId) M01Gate.Waiting = null; } }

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
            // 17 nov (diseñador, N04S04): la palanca está a ~58 m de la reja y en 0,6 s la cámara no llegaba a verla. Ahora el
            // viaje dura según la distancia, la reja espera a que la cámara llegue para subir y la toma se mantiene hasta que
            // termina de abrirse; después vuelve al jugador. Solo ocurre una vez.
            var gates = FindObjectsByType<M01Gate>(FindObjectsSortMode.None).Where(g => g.eventId == eventId).ToArray();
            if (gates.Length > 0) M01Gate.Waiting = eventId;
            float trip = Mathf.Clamp(Vector3.Distance(from, target) / 28f, travel, 2.2f);
            var cam = FindAnyObjectByType<AfterglowCamera>();
            AfterglowCamera.PitchBoost = pitchBoost; var view = Camera.main;
            var gateBounds = gates.Select(g => g.bars ? g.bars.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray() : new Bounds[0]).SelectMany(b => b).ToArray();
            Vector3[] Watch() { var pts = new System.Collections.Generic.List<Vector3> { target }; foreach (var b in gateBounds) { pts.Add(b.center); pts.Add(new Vector3(b.min.x, b.center.y, b.center.z)); pts.Add(new Vector3(b.max.x, b.center.y, b.center.z)); } return pts.ToArray(); }
            for (float t = 0; t < trip; t += Time.deltaTime) { AfterglowCamera.FocusOverride = Vector3.Lerp(from, target, Mathf.SmoothStep(0, 1, t / trip)); yield return null; }
            AfterglowCamera.FocusOverride = target;
            if (view) M01Occluders.Hide(view, Watch());
            // Esperar a que la cámara esté encima del objetivo (sigue al foco con suavizado).
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                if (cam) { var c = Camera.main; if (c) { var vp = c.WorldToViewportPoint(target); if (vp.z > 0 && Mathf.Abs(vp.x - .5f) < .08f && Mathf.Abs(vp.y - .5f) < .12f) break; } }
                yield return null;
            }
            yield return new WaitForSeconds(.3f);
            M01Gate.Waiting = null;
            for (float t = 0; t < 3f && gates.Any(g => g && !g.Open); t += Time.deltaTime) { if (view) M01Occluders.Hide(view, Watch()); yield return null; }
            for (float t = 0; t < hold; t += Time.deltaTime) { if (view) M01Occluders.Hide(view, Watch()); yield return null; }
            M01Occluders.Clear(); AfterglowCamera.PitchBoost = 0;
            for (float t = 0; t < trip; t += Time.deltaTime) { AfterglowCamera.FocusOverride = Vector3.Lerp(target, from, Mathf.SmoothStep(0, 1, t / trip)); yield return null; }
            AfterglowCamera.FocusOverride = null;
            if (M01Gate.Waiting == eventId) M01Gate.Waiting = null;
            foreach (var b in frozen) if (b) b.enabled = true;
            if (player) player.GrantInvulnerability(.5f);
            if (rules) rules.scriptedControl = false;
            Running = false; Played = true;
        }
    }
}
