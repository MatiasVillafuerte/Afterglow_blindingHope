using UnityEngine;
namespace Afterglow.M01
{
    /// <summary>
    /// Fase 3 (12 nov): premio colocado en el nivel (Fragmento, Núcleo, dinero o EXP) que se recoge una sola vez por partida.
    /// Se guarda en collectedStaticIds con prefijo «TES.», que, a diferencia de «EXP.», no se repone en cada expedición.
    /// </summary>
    public sealed class M01Treasure : MonoBehaviour
    {
        public string sourceId; public M01LootKind kind = M01LootKind.Fragment; public int amount = 1;
        Vector3 home;
        void Start()
        {
            if (M01Session.Instance.data.collectedStaticIds.Contains(sourceId)) { gameObject.SetActive(false); return; }
            home = transform.position; M01EnemyLoot.Tint(gameObject, kind);
        }
        void Update()
        {
            if (Time.timeScale == 0) return;
            transform.position = home + Vector3.up * Mathf.Sin(Time.time * 2.4f) * .08f; transform.Rotate(0, 70 * Time.deltaTime, 0, Space.World);
            var player = FindAnyObjectByType<AfterglowPlayer>();
            if (!player || player.Dead || Vector3.Distance(home, player.transform.position + Vector3.up * .35f) > .9f) return;
            var data = M01Session.Instance.data;
            if (data.collectedStaticIds.Contains(sourceId)) { gameObject.SetActive(false); return; }
            data.collectedStaticIds.Add(sourceId);
            if (kind == M01LootKind.Experience) { data.AddExperience(amount); M01Progress.Announce("EXP", amount); }
            else if (kind == M01LootKind.Money) { data.money += amount; M01Progress.Announce("Dinero", amount); }
            else if (kind == M01LootKind.Core) { data.restorers += Mathf.Max(1, amount); M01Progress.Announce("Núcleo", Mathf.Max(1, amount)); }
            else { data.fragments += Mathf.Max(1, amount); M01Progress.Announce("Fragmento pulido", Mathf.Max(1, amount)); }
            player.SynchronizeWorldOneState(); gameObject.SetActive(false);
        }
    }
}
