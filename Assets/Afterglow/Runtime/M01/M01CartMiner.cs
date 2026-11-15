using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// Mineros de la vagoneta (N5 v3). Rol "salida" (estación S00): mientras la vagoneta no esté en el botón dice que hace
    /// falta un carro («lockedLines», N5.09); con la vagoneta colocada («requiredEvent») explica el recorrido («lines», N5.02B)
    /// y ofrece Subir / Todavía no. Rol "llegada" (andén S08): cuenta los minerales del recorrido entero; si faltan ofrece
    /// volver a empezar desde E1 con los minerales a 0 («retryLines», N5.10); si alcanza el umbral entrega una sola vez
    /// las ofrendas necesarias para la cuota de N5 (N5.04). Recarga y repetición no duplican la recompensa.
    /// </summary>
    public sealed class M01CartMiner : MonoBehaviour
    {
        public M01Dialogue dialogue; public bool arrivalRole; public int threshold = 116;
        public string rideScene = "N05S02", rewardEvent = "N5.PREMIO", requiredEvent; public Vector3 rideStart = new Vector3(2, .6f, 0);
        public string[] lines = { "N5.02B" }, lockedLines = { "N5.09" }, retryLines = { "N5.10" };
        InputAction interact; bool requested;
        M01Progress Data => M01Session.Instance.data;
        void OnEnable() { interact = new InputAction("Cart miner", InputActionType.Button, "<Keyboard>/e"); interact.performed += _ => { if (dialogue && !dialogue.IsOpen) requested = true; }; interact.Enable(); }
        void OnDisable() { interact?.Dispose(); }

        System.Collections.IEnumerator Start()
        {
            if (!arrivalRole || M01MineCartRide.LastAttemptMinerals < 0) yield break;
            while (M01Expedition.Transitioning || dialogue.IsOpen) yield return null;
            yield return new WaitForSeconds(.4f);
            Evaluate(M01MineCartRide.LastAttemptMinerals); M01MineCartRide.LastAttemptMinerals = -1;
        }

        void Update()
        {
            if (!requested) return; requested = false;
            var p = FindAnyObjectByType<AfterglowPlayer>();
            if (!p || p.Dead || dialogue.IsOpen || Vector3.Distance(p.transform.position, transform.position) > 2.4f) return;
            if (arrivalRole)
            {
                if (Data.events.Contains(rewardEvent)) { dialogue.BeginText("Minero del andén", "Ya te di las ofrendas del viaje. El camino bloqueado está al fondo, pasando la reja."); return; }
                OfferRetry("Aquí cuento los minerales de todo el recorrido. Necesitamos " + threshold + ". ¿Vuelves a empezar desde el principio?");
                return;
            }
            if (!string.IsNullOrEmpty(requiredEvent) && !Data.events.Contains(requiredEvent)) { dialogue.Begin(lockedLines); return; }
            dialogue.Begin(lines, () => dialogue.BeginChoice("¿Subir a la vagoneta? Hacen falta " + threshold + " minerales en todo el recorrido.", new[] { "Subir", "Todavía no" }, choice =>
            {
                if (choice == 0) StartRide();
            }, "Minero de la estación"));
        }

        void StartRide() { M01MineCartRide.RunMinerals = 0; M01MineCartRide.LastAttemptMinerals = -1; M01Expedition.Travel(rideScene, rideStart, fade: true); }

        void OfferRetry(string question)
        {
            dialogue.BeginChoice(question, new[] { "Volver a empezar", "Ahora no" }, choice => { if (choice == 0) StartRide(); }, "Minero del andén");
        }

        void Evaluate(int minerals)
        {
            if (minerals < threshold)
            {
                if (Data.events.Contains(rewardEvent)) { dialogue.BeginText("Minero del andén", minerals + " minerales. Con el viaje anterior ya cumpliste; la recompensa ya te la había dado."); return; }
                dialogue.Begin(retryLines, () => OfferRetry("Este recorrido trajo " + minerals + " de " + threshold + " minerales. Faltan " + (threshold - minerals) + ". ¿Volver a empezar desde el principio, con los minerales a cero?"));
                return;
            }
            if (Data.events.Contains(rewardEvent)) { dialogue.BeginText("Minero del andén", minerals + " minerales. Buen viaje; la recompensa ya te la había dado."); return; }
            Data.events.Add(rewardEvent);
            int missing = Mathf.Max(0, M01Progress.Quotas[4] - Data.contributions[4]);
            // E05: el premio iguala lo que pide el Tío para N5, sin descontar lo que ya se lleva encima.
            for (int i = 0; i < missing; i++) Data.CollectOffering("N5.PREMIO." + i, M01Offerings.RandomKind(), false);
            dialogue.Begin(new[] { "N5.04" });
        }
    }
}
