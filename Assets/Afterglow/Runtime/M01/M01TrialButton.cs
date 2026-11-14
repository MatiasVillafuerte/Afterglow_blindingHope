using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 13 nov (N3 v4): botón de suelo de la prueba de N03S06. Se pulsa al pisarlo (sin E, para no frenar la carrera);
    /// vuelve a contar cuando el jugador sale y entra de nuevo. Encendido = luz verde y tapa luminosa.
    /// </summary>
    public sealed class M01TrialButton : MonoBehaviour
    {
        public string buttonId, symbol;
        public M01ButtonTrial trial;
        public Renderer cap; public Material litMaterial, offMaterial; public Light glow;
        public float radius = .75f, height = .8f;
        public bool Lit { get; private set; }
        bool inside;

        void Start() => SetLit(Lit);

        public void SetLit(bool on)
        {
            Lit = on;
            if (cap) cap.sharedMaterial = on ? litMaterial : offMaterial;
            if (glow) glow.enabled = on;
        }

        void Update()
        {
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (!player || player.Dead || Time.timeScale == 0) return;
            var d = player.transform.position - transform.position; float dy = d.y; d.y = 0;
            bool now = d.magnitude <= radius && dy > -.2f && dy < height;
            if (now && !inside && trial) trial.Press(this);
            inside = now;
        }
    }
}
