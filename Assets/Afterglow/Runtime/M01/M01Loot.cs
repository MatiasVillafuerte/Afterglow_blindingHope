using UnityEngine;
namespace Afterglow.M01
{
    /// <summary>Healing queda por compatibilidad con partidas guardadas y se trata como Fragmento (E20, 10 nov).</summary>
    public enum M01LootKind { Experience, Money, Offering, Healing, Fragment, Core }
    public sealed class M01Loot : MonoBehaviour
    {
        public M01LootKind kind;
        public int amount = 1;
        public float remaining = 5;
        /// <summary>Objeto tirado en el nivel (no caduca ni parpadea).</summary>
        public bool persistent;
        bool collected;
        void Update()
        {
            if (collected || Time.timeScale == 0) return;
            if (!persistent)
            {
                remaining -= Time.deltaTime;
                if (remaining <= 0) { Destroy(gameObject); return; }
                foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = remaining > 3 || (int)(remaining * 10) % 2 == 0;
            }
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (!player || player.Dead || Vector3.Distance(transform.position, player.transform.position + Vector3.up * .35f) > (kind == M01LootKind.Experience && M01SkillTree.Rank("AFINIDAD") > 0 ? 1.6f : .85f)) return;
            collected = true;
            var data = M01Session.Instance.data;
            if (kind == M01LootKind.Experience) { data.AddExperience(amount); M01Progress.Announce("EXP", amount); }
            else if (kind == M01LootKind.Money) { data.money += amount; M01Progress.Announce("Dinero", amount); }
            // E20: los curativos son los de la tienda y se acumulan en el inventario.
            else if (kind == M01LootKind.Healing || kind == M01LootKind.Fragment) { data.fragments += Mathf.Max(1, amount); M01Progress.Announce("Fragmento pulido", Mathf.Max(1, amount)); }
            else if (kind == M01LootKind.Core) { data.restorers += Mathf.Max(1, amount); M01Progress.Announce("Núcleo", Mathf.Max(1, amount)); }
            else data.AddDroppedOffering("Coca");
            player.SynchronizeWorldOneState(); Destroy(gameObject);
        }
    }
}
