using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>Palanca con E que alterna la aguja A/B. Solo cambia con todos sus carros en el tronco.</summary>
    public sealed class M01RailSwitch : MonoBehaviour
    {
        public bool branchB; public M01RailCart[] carts; public Transform arm; public TextMeshPro label;
        public string nameA = "depósito", nameB = "cabina"; public float radius = 1.7f;
        /// <summary>14 nov (N4 v3, S05): aguja remota; cambia aunque el carro esté en un ramal (al volver al tronco tomará el nuevo).</summary>
        public bool allowOffTrunk;
        InputAction interact; bool requested;
        void OnEnable() { interact = new InputAction("Rail switch", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => requested = Time.timeScale > 0; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }
        void Start() { Show(); }
        void Show()
        {
            if (arm) arm.localRotation = Quaternion.Euler(0, 0, branchB ? -35 : 35);
            if (label) label.text = "Aguja: " + (branchB ? "B · " + nameB : "A · " + nameA) + "  [E]";
        }
        void Update()
        {
            bool pressed = requested; requested = false; if (!pressed || M01Expedition.Transitioning) return;
            var dialogue = FindAnyObjectByType<M01Dialogue>(); if (dialogue && dialogue.IsOpen) return;
            var p = FindAnyObjectByType<AfterglowPlayer>(); if (!p || p.Dead) return;
            var d = p.transform.position - transform.position; if (Mathf.Abs(d.y) > .9f) return; d.y = 0; if (d.magnitude > radius) return;
            if (M01Interaction.TalkerCloser(p.transform.position, transform.position)) return;
            if (!allowOffTrunk && carts.Any(c => c && !c.OnTrunk && !c.Latched)) { M01Toast.Message("La aguja está trabada: hay un carro en el desvío", 2.4f); return; }
            branchB = !branchB; Show(); M01Toast.Message("Cambio de dirección de rail", 1.8f); // 1 dic (diseñador)
        }
    }
}
