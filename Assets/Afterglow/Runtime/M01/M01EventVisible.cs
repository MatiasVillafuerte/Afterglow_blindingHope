using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>Muestra el objeto solo si existe el evento (p. ej. el minero rescatado de Q05 en la bocamina).</summary>
    public sealed class M01EventVisible : MonoBehaviour
    {
        public string eventId;
        public GameObject[] extra;
        /// <summary>12 nov (N2 v3): invierte la condición (el tope del puente se oculta al bajarlo).</summary>
        public bool hideWhenEvent;
        /// <summary>13 nov (N3 v4): también activa o desactiva los colliders de los hijos (puente colgante de N03S01).</summary>
        public bool colliders;
        readonly HashSet<Renderer> seen = new HashSet<Renderer>(), unusedPieces = new HashSet<Renderer>();
        void Start() { Refresh(); }
        void Update() { Refresh(); }
        void Refresh()
        {
            bool on = M01Session.Instance.data.events.Contains(eventId) != hideWhenEvent;
            // 17 nov: no volver a encender la figura plana antigua que la figura por piezas sustituyó (salía el dibujo 2D).
            // 1 dic (diseñador, n.º 39): las figuras por piezas traen apagadas las piezas que su dibujo no tiene (el Capitán
            // Plata no tiene piernas propias y conserva las de la bolivianita, apagadas). Antes se encendían aquí y se veían
            // las piernas de la bolivianita entre las del capitán en N01S01. Se recuerda lo que la figura trae apagado.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (seen.Add(r) && !r.enabled && r.GetComponentInParent<M01CharacterRig>(true)) unusedPieces.Add(r);
                r.enabled = on && !M01CharacterRig.IsHiddenFlat(r) && !unusedPieces.Contains(r);
            }
            if (colliders) foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
            foreach (var b in GetComponents<Behaviour>()) if (b != this) b.enabled = on;
            if (extra != null) foreach (var g in extra) if (g) g.SetActive(on);
        }
    }
}
