using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>13 nov (N3 v4, E26): enemigo que solo existe mientras la escolta de Q05 está activa.</summary>
    public sealed class M01EscortOnly : MonoBehaviour
    {
        void Awake() { if (!M01Session.Instance.data.escortActive) gameObject.SetActive(false); }
    }
}
