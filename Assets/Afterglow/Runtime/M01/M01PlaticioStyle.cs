using System.Linq;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 1 dic 2026 (diseñador, vídeo 3): Platicio jugable tenía el reposo, el salto y la caída de la bolivianita. Su carácter es
    /// el de un chico nervioso y entusiasta (FIN.13: «¿¡Quieres que vaya contigo!?»), así que, sobre el mismo esqueleto:
    /// · Reposo: inquieto; da saltitos sobre las puntas, se frota las manos y mira a un lado y a otro.
    /// · Salto: brazos arriba de alegría y piernas recogidas.
    /// · Caída: agita los brazos como aspas y patalea.
    /// Se aplica después del Animator (LateUpdate), solo en esos tres estados; caminar y el golpe siguen igual.
    /// </summary>
    public sealed class M01PlaticioStyle : MonoBehaviour
    {
        public AfterglowPlayer player;
        Transform chest, head, armRA, armRB, armRC, armLA, armLB, armLC, legRA, legRB, legLA, legLB; Vector3 chestRest; bool found, offset;

        void Find()
        {
            found = true; var all = GetComponentsInChildren<Transform>(true);
            Transform B(string n) => all.FirstOrDefault(t => t.name.EndsWith("_" + n));
            chest = B("Chest"); head = B("Head"); armRA = B("RightArmA"); armRB = B("RightArmB"); armRC = B("RightArmC"); armLA = B("LeftArmA"); armLB = B("LeftArmB"); armLC = B("LeftArmC");
            legRA = B("RightLegA"); legRB = B("RightLegB"); legLA = B("LeftLegA"); legLB = B("LeftLegB");
            if (chest) chestRest = chest.localPosition;
        }

        static void Z(Transform t, float z) { if (t) t.localRotation = Quaternion.Euler(0, 0, z); }

        void LateUpdate()
        {
            if (!player) player = GetComponentInParent<AfterglowPlayer>();
            if (!player) return;
            if (!found) Find();
            var kneel = GetComponent<M01KneelPose>(); if (kneel && kneel.enabled) return; // de rodillas en la vagoneta del cierre
            string state = player.AnimationState; float t = Time.time;
            bool mine = state == "Idle" || state == "Jump" || state == "Falling";
            if (!mine) { if (offset && chest) { chest.localPosition = chestRest; offset = false; } return; }
            if (state == "Idle")
            {
                // Saltitos nerviosos (dos rápidos y una pausa), manos que se frotan y mirada inquieta.
                float cycle = t % 1.6f, hop = cycle < .5f ? Mathf.Abs(Mathf.Sin(cycle / .5f * Mathf.PI * 2)) : 0;
                if (chest) { chest.localPosition = chestRest + Vector3.up * hop * .22f; offset = true; }
                float rub = Mathf.Sin(t * 9f) * 9f;
                Z(armRA, 22 + rub); Z(armRB, 78 - rub * .6f); Z(armRC, 10); Z(armLA, -22 + rub); Z(armLB, -78 - rub * .6f); Z(armLC, -10);
                Z(head, Mathf.Sin(t * 1.7f) * 7f + Mathf.Sin(t * 4.3f) * 2f);
                Z(legRA, -hop * 4); Z(legLA, hop * 4);
            }
            else if (state == "Jump")
            {
                // ¡Yuju! Brazos arriba y piernas recogidas.
                if (chest && offset) { chest.localPosition = chestRest; offset = false; }
                float wave = Mathf.Sin(t * 16f) * 8f;
                Z(armRA, -150 + wave); Z(armRB, -15); Z(armRC, 0); Z(armLA, 150 - wave); Z(armLB, 15); Z(armLC, 0);
                Z(legRA, -18); Z(legRB, 42); Z(legLA, 18); Z(legLB, -42);
                Z(head, 6f);
            }
            else
            {
                // Cae agitando los brazos como aspas y pataleando.
                if (chest && offset) { chest.localPosition = chestRest; offset = false; }
                Z(armRA, -110 + Mathf.Sin(t * 18f) * 55f); Z(armRB, -20 + Mathf.Sin(t * 18f + 1f) * 25f);
                Z(armLA, 110 - Mathf.Sin(t * 18f + 1.7f) * 55f); Z(armLB, 20 - Mathf.Sin(t * 18f + 2.4f) * 25f);
                Z(legRA, Mathf.Sin(t * 14f) * 24f); Z(legRB, 15 + Mathf.Sin(t * 14f + 1f) * 15f);
                Z(legLA, -Mathf.Sin(t * 14f) * 24f); Z(legLB, -15 - Mathf.Sin(t * 14f + 1f) * 15f);
                Z(head, Mathf.Sin(t * 11f) * 8f);
            }
        }
    }
}
