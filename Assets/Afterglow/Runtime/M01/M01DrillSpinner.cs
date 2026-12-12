using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 1 dic 2026 (diseñador, corredor de N6): la PerforAudora nueva que atraviesa la pared gira sus brocas igual que el
    /// jefe: cada pivote solo sobre su propio eje, sin tocar posición ni escala.
    /// </summary>
    public sealed class M01DrillSpinner : MonoBehaviour
    {
        public Transform[] pivots; public Vector3[] axes; public float[] speedScale;
        public float turnsPerSecond = 3f;
        Quaternion[] baseRot; float[] angle;

        void Awake()
        {
            baseRot = new Quaternion[pivots != null ? pivots.Length : 0]; angle = new float[baseRot.Length];
            for (int i = 0; i < baseRot.Length; i++) if (pivots[i]) baseRot[i] = pivots[i].localRotation;
        }

        void Update()
        {
            for (int i = 0; i < baseRot.Length; i++)
            {
                if (!pivots[i]) continue;
                float k = speedScale != null && i < speedScale.Length ? speedScale[i] : 1f;
                angle[i] = (angle[i] + turnsPerSecond * k * 360f * Time.deltaTime) % 360f;
                pivots[i].localRotation = baseRot[i] * Quaternion.AngleAxis(angle[i], axes != null && i < axes.Length ? axes[i] : Vector3.right);
            }
        }
    }
}
