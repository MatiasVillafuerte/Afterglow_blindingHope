using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>Reja de la cuadrilla (E13): registra su evento cuando caen todos los enemigos de la lista; los refuerzos no cuentan.</summary>
    public sealed class M01SquadGate : MonoBehaviour
    {
        public string eventId; public AfterglowEnemy[] squad;
        public int Remaining => squad.Count(e => e && !e.Defeated && e.gameObject.activeInHierarchy);
        void Update()
        {
            var data = M01Session.Instance.data; if (data.events.Contains(eventId)) { enabled = false; return; }
            if (Remaining == 0) data.events.Add(eventId);
        }
    }
}
