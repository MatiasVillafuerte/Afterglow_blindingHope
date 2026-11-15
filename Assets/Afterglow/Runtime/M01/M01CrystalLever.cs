using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// 14 nov (N4 v3): palanca con E que enciende uno o varios grupos de cristal (<see cref="M01CrystalGroup"/>).
    /// No registra eventos: se puede accionar cuantas veces se quiera y cada vez reinicia el tiempo de sus grupos.
    /// </summary>
    public sealed class M01CrystalLever : MonoBehaviour
    {
        public string[] groups; public Transform arm; public float radius = 1.7f, verticalTolerance = 1f;
        InputAction interact; bool requested; float swing;
        public int Uses { get; private set; }

        void OnEnable() { interact = new InputAction("Crystal lever", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => requested = Time.timeScale > 0; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }

        /// <summary>Acciona la palanca (también la usan las pruebas).</summary>
        public void Pull()
        {
            Uses++; swing = 1;
            foreach (var id in groups) if (M01CrystalGroup.All.TryGetValue(id, out var g)) g.Activate();
            M01Toast.Message("El cristal se enciende", 1.2f);
        }

        void Update()
        {
            if (arm) { swing = Mathf.MoveTowards(swing, 0, Time.deltaTime / 4.5f); arm.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(40, -40, Mathf.Clamp01(swing * 3))); }
            bool pressed = requested; requested = false; if (!pressed || M01Expedition.Transitioning) return;
            var dialogue = FindAnyObjectByType<M01Dialogue>(); if (dialogue && dialogue.IsOpen) return;
            var p = FindAnyObjectByType<AfterglowPlayer>(); if (!p || p.Dead) return;
            var d = p.transform.position - transform.position; if (Mathf.Abs(d.y) > verticalTolerance) return; d.y = 0; if (d.magnitude > radius) return;
            if (M01Interaction.SomeoneCloser(p.transform.position, this)) return;
            Pull();
        }
    }
}
