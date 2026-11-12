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
        /// <summary>Tipo de ofrenda si kind es Offering (11 nov).</summary>
        public string offeringKind = "Coca";
        /// <summary>11 nov: el botín salta desde el enemigo hasta su sitio y solo se recoge después; la EXP ya no aparece de golpe al vencer.</summary>
        public Vector3 popFrom, popTo; public float popTime = .45f, collectDelay = .6f; float born = -1;
        bool collected;
        void Update()
        {
            if (collected || Time.timeScale == 0) return;
            if (born < 0) born = Time.time;
            float age = Time.time - born;
            if (popTo != popFrom && age < popTime) { float k = age / popTime; var p = Vector3.Lerp(popFrom, popTo, k); p.y += Mathf.Sin(k * Mathf.PI) * .9f; transform.position = p; return; }
            if (popTo != popFrom && age >= popTime && transform.position != popTo) transform.position = popTo;
            if (age < collectDelay) return;
            if (!persistent)
            {
                remaining -= Time.deltaTime;
                if (remaining <= 0) { Destroy(gameObject); return; }
                bool dressed = transform.Find("Dibujo de ofrenda"); foreach (var renderer in GetComponentsInChildren<Renderer>()) { if (dressed && renderer is MeshRenderer) continue; renderer.enabled = remaining > 3 || (int)(remaining * 10) % 2 == 0; }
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
            else data.AddDroppedOffering(string.IsNullOrEmpty(offeringKind) ? "Coca" : offeringKind);
            player.SynchronizeWorldOneState(); Destroy(gameObject);
        }
    }
}
