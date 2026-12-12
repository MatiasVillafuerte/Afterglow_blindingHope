using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>Palanca de topes: devuelve a su inicio los carros no enganchados (N2.03). No reinicia la galería.</summary>
    public sealed class M01CartResetLever : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public M01RailCart[] carts;
        public Transform arm;
        public string lineId = "N2.03", hintEvent = "N2.LEVER_HINT";
        public float radius = 1.8f;
        /// <summary>25 nov (diseñador): también devuelve al inicio los carros enganchados en su placa (N04S05, «Tope A»), para
        /// rehacer el paso si se murió o se dejó el carro donde no convenía. En N2 queda apagado: la carga entregada no vuelve.</summary>
        public bool releaseLatched;
        InputAction interact; bool requested; float animate;
        void OnEnable() { interact = new InputAction("Reset carts", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }
        void Update()
        {
            if (arm && animate > 0) { animate -= Time.deltaTime; arm.localRotation = Quaternion.Euler(0, 0, Mathf.Sin((1 - animate / .5f) * Mathf.PI) * 45); }
            if (!requested) return; requested = false;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (!player || player.Dead || Time.timeScale == 0 || Vector3.Distance(player.transform.position, transform.position) > radius) return;
            foreach (var cart in carts) if (cart) cart.ResetToStart(releaseLatched);
            animate = .5f;
            var data = M01Session.Instance.data;
            // 25 nov: N04S05 usa «SYS.TOPES», que no está en el guion; Begin lanzaba una excepción y no salía ningún aviso.
            if (!data.events.Contains(hintEvent) && dialogue.LookupSpeaker(lineId) != null) { data.events.Add(hintEvent); dialogue.Begin(new[] { lineId }); }
            else M01Toast.Message("Vagoneta volvió a su origen", 2f); // 1 dic (diseñador)
        }
    }
}
