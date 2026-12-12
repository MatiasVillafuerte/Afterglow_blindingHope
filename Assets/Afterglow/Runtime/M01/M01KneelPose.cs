using System.Linq;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 1 dic 2026 (diseñador, cierre de Mundo 1): de rodillas en la vagoneta con las manos juntas, como en el minijuego de N5
    /// (M01MineCartRide.LateUpdate). Se pone en el objeto del Animator de una figura por piezas; actúa después del Animator.
    /// </summary>
    public sealed class M01KneelPose : MonoBehaviour
    {
        Transform head, armRA, armRB, armRC, armLA, armLB, armLC, legRA, legRB, legRC, legLA, legLB, legLC; bool found; float phase;

        void Find()
        {
            found = true; phase = Random.value * 6f;
            var all = GetComponentsInChildren<Transform>(true);
            Transform B(string n) => all.FirstOrDefault(t => t.name.EndsWith("_" + n));
            head = B("Head"); armRA = B("RightArmA"); armRB = B("RightArmB"); armRC = B("RightArmC"); armLA = B("LeftArmA"); armLB = B("LeftArmB"); armLC = B("LeftArmC");
            legRA = B("RightLegA"); legRB = B("RightLegB"); legRC = B("RightLegC"); legLA = B("LeftLegA"); legLB = B("LeftLegB"); legLC = B("LeftLegC");
        }

        static void Z(Transform t, float z) { if (t) t.localRotation = Quaternion.Euler(0, 0, z); }
        static void Show(Transform t, bool on) { if (t && t.TryGetComponent<SpriteRenderer>(out var r)) r.enabled = on; }

        void LateUpdate()
        {
            if (!found) Find();
            Z(legRA, 0); Z(legLA, 0); Show(legRB, false); Show(legRC, false); Show(legLB, false); Show(legLC, false);
            Z(armRA, 25); Z(armRB, 98); Z(armRC, 15); Z(armLA, -25); Z(armLB, -98); Z(armLC, -15);
            Z(head, Mathf.Sin(Time.unscaledTime * 2.2f + phase) * 3);
        }

        void OnDisable() { foreach (var t in new[] { legRB, legRC, legLB, legLC }) Show(t, true); }
    }
}
