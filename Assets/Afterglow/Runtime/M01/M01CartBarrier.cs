using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// 12 nov (N2 v3): detiene los carros en un punto de la vía mientras está activa. Se desactiva con un evento (puente
    /// bajado, portón abierto desde la cabina) o mientras su reja de placas está abierta (portón del depósito de S02).
    /// </summary>
    public sealed class M01CartBarrier : MonoBehaviour
    {
        public static readonly List<M01CartBarrier> All = new List<M01CartBarrier>();
        public string openEvent; public M01PlateGate gate;
        public bool Active => !(gate ? gate.Open : (!string.IsNullOrEmpty(openEvent) && M01Session.Instance.data.events.Contains(openEvent)));
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }
}
