using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 13 nov (N3 v4): temblor de cámara del derrumbe de N03S06. No cambia el encuadre aprobado: suma un desplazamiento
    /// después de AfterglowCamera y lo retira antes del siguiente fotograma, así el seguimiento no se desvía.
    /// Funciona con el tiempo detenido (diálogos) porque usa tiempo real.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class M01CameraShake : MonoBehaviour
    {
        float strength, until; Vector3 applied;
        public static float Strength => instance && Time.unscaledTime < instance.until ? instance.strength : 0;
        static M01CameraShake instance;

        public static void Shake(float strength, float seconds)
        {
            var cam = FindAnyObjectByType<AfterglowCamera>();
            if (!cam) return;
            if (!instance || instance.gameObject != cam.gameObject) instance = cam.GetComponent<M01CameraShake>() ?? cam.gameObject.AddComponent<M01CameraShake>();
            instance.strength = Mathf.Max(strength, Time.unscaledTime < instance.until ? instance.strength : 0);
            instance.until = Mathf.Max(instance.until, Time.unscaledTime + seconds);
        }

        public static void Stop() { if (instance) instance.until = 0; }

        void Update() { transform.position -= applied; applied = Vector3.zero; }

        void LateUpdate()
        {
            transform.position -= applied; applied = Vector3.zero;
            if (Time.unscaledTime >= until) return;
            float t = Time.unscaledTime * 31f;
            applied = new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, 0) * strength * 2f;
            transform.position += applied;
        }
    }
}
