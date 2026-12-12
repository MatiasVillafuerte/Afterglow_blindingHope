using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    public sealed class M01DialoguePoint : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public string[] lineIds;
        public float radius = 2;
        InputAction interact;
        bool requested;
        void OnEnable()
        {
            interact = new InputAction("Talk", InputActionType.Button, "<Keyboard>/e");
            interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable();
        }
        void Update()
        {
            if (!requested) return; requested = false;
            if (dialogue.IsOpen) return;
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (player && !player.Dead && Vector3.Distance(player.transform.position, transform.position) <= radius && !M01Interaction.SomeoneCloser(player.transform.position, this))
            {
                // 13 nov: con poca vida, Platicio ofrece su curativo al hablarle (una vez por nivel).
                var aid = GetComponent<M01PlaticioAid>(); if (aid && aid.TryAid(player)) return;
                dialogue.Begin(lineIds);
            }
        }
        void OnDisable() { interact?.Dispose(); }
    }
}
