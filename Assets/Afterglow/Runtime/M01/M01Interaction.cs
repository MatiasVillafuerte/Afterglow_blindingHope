using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 10 nov: cuando una puerta y un personaje responden a la misma E, gana el más cercano al jugador.
    /// Antes ganaba el que se actualizaba primero: junto a la «Grieta alta» de N4 se abría el capataz en vez de la puerta.
    /// </summary>
    public static class M01Interaction
    {
        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>Verdadero si alguna puerta con E alcanza al jugador y está más cerca que este personaje.</summary>
        public static bool DoorCloser(Vector3 player, Vector3 self)
        {
            float mine = Flat(player, self);
            foreach (var door in Object.FindObjectsByType<M01RouteDoor>())
            {
                if (!door.requiresInteract || !door.isActiveAndEnabled) continue;
                float d = Flat(player, door.transform.position);
                if (d <= door.interactionRadius && d < mine) return true;
            }
            return false;
        }

        /// <summary>
        /// 11 nov: verdadero si otro personaje con conversación (o una puerta) alcanza al jugador y está más cerca que «self».
        /// Junto al capataz de N4, el minero del refugio respondía primero a la misma E.
        /// </summary>
        public static bool SomeoneCloser(Vector3 player, MonoBehaviour self)
        {
            if (DoorCloser(player, self.transform.position)) return true;
            float mine = Flat(player, self.transform.position);
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
            {
                if (mb == self || mb.gameObject == self.gameObject || !mb.isActiveAndEnabled) continue;
                float reach = Reach(mb); if (reach <= 0) continue;
                float d = Flat(player, mb.transform.position);
                if (d <= reach && d < mine - .01f) return true;
            }
            return false;
        }

        static float Reach(MonoBehaviour mb) => mb is M01QuestNPC ? 2.4f : mb is M01DialoguePoint dp ? dp.radius : mb is M01Investigation ? 2f : mb is M01ServiceNPC ? 2.4f : 0;

        /// <summary>Verdadero si un personaje con conversación está a su alcance y más cerca del jugador que esta puerta.</summary>
        public static bool TalkerCloser(Vector3 player, Vector3 door)
        {
            float mine = Flat(player, door);
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
            {
                float reach = mb is M01QuestNPC ? 2.4f : mb is M01DialoguePoint dp ? dp.radius : mb is M01Investigation ? 2f : mb is M01ServiceNPC ? 2.4f : 0;
                if (reach <= 0 || !mb.isActiveAndEnabled) continue;
                float d = Flat(player, mb.transform.position);
                if (d <= reach && d < mine) return true;
            }
            return false;
        }
    }
}
