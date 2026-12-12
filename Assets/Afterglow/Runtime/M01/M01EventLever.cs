using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>Palanca con E que registra un evento persistente (palanca de la cabina: abre el portón del depósito).</summary>
    public sealed class M01EventLever : MonoBehaviour
    {
        public string eventId, message = "Algo se abrió"; public Transform arm; public float radius = 1.6f, verticalTolerance = .9f; public GameObject prompt;
        InputAction interact; bool requested;
        void OnEnable() { interact = new InputAction("Event lever", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => requested = Time.timeScale > 0; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }
        bool Done => M01Session.Instance.data.events.Contains(eventId);
        void Start() { Show(); }
        void Show() { if (arm) arm.localRotation = Quaternion.Euler(0, 0, Done ? -40 : 40); if (prompt) prompt.SetActive(!Done); }
        void Update()
        {
            bool pressed = requested; requested = false; if (!pressed || Done || M01Expedition.Transitioning) return;
            var dialogue = FindAnyObjectByType<M01Dialogue>(); if (dialogue && dialogue.IsOpen) return;
            var p = FindAnyObjectByType<AfterglowPlayer>(); if (!p || p.Dead) return;
            var d = p.transform.position - transform.position; if (Mathf.Abs(d.y) > verticalTolerance) return; d.y = 0; if (d.magnitude > radius) return;
            M01Session.Instance.data.events.Add(eventId); Show(); Afterglow.UI.AgAudio.Sfx("palanca");
            // 25 nov: si una reja abre con este evento, el aviso lo da ella al terminar de subir (uno solo, con este texto).
            var gates = FindObjectsByType<M01Gate>().Where(g => g.eventId == eventId).ToArray();
            if (gates.Length > 0) foreach (var g in gates) g.openedMessage = message; else M01Toast.Message(message, 2.2f);
        }
    }
}
