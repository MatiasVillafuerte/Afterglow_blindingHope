using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>
    /// Reja de placas. Sin «latchEvent» está abierta mientras todas sus placas estén pisadas (portón del depósito) y no baja
    /// con un carro debajo. Con «latchEvent», al pisarse todas a la vez registra el evento y queda abierta para siempre
    /// (reja este de S02). Las lámparas indican qué placas están pisadas.
    /// </summary>
    public sealed class M01PlateGate : MonoBehaviour
    {
        public M01Plate[] plates; public string latchEvent;
        public Transform bars; public Collider blocker; public Renderer[] indicators;
        public float lift = 2.9f, duration = .6f, underRadius = 1.1f;
        public bool Open => target;
        bool target; float t; Vector3 closed; MaterialPropertyBlock block;
        void Start() { closed = bars ? bars.localPosition : Vector3.zero; Evaluate(); t = target ? 1 : 0; Apply(); }
        bool Latched => !string.IsNullOrEmpty(latchEvent) && M01Session.Instance.data.events.Contains(latchEvent);
        void Evaluate()
        {
            bool all = plates.Length > 0 && plates.All(p => p && p.Occupied);
            if (all && !string.IsNullOrEmpty(latchEvent) && !Latched) { M01Session.Instance.data.events.Add(latchEvent); } // 13 nov: el aviso lo da la reja (M01Gate); antes salía dos veces
            bool under = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).Any(c => { var d = c.transform.position - transform.position; d.y = 0; return d.magnitude < underRadius; });
            target = Latched || all || (target && under);
        }
        void Update()
        {
            Evaluate();
            float goal = target ? 1 : 0;
            if (!Mathf.Approximately(t, goal)) { t = Mathf.MoveTowards(t, goal, Time.deltaTime / duration); Apply(); }
            if (indicators != null)
                for (int i = 0; i < indicators.Length && i < plates.Length; i++)
                {
                    if (!indicators[i]) continue; block ??= new MaterialPropertyBlock(); indicators[i].GetPropertyBlock(block);
                    var c = plates[i] && (plates[i].Occupied || Latched) ? new Color(1f, .85f, .3f) : new Color(.18f, .16f, .14f);
                    block.SetColor("_BaseColor", c); block.SetColor("_Color", c); block.SetColor("_EmissionColor", c * 1.5f); indicators[i].SetPropertyBlock(block);
                }
        }
        void Apply()
        {
            if (bars) bars.localPosition = closed + Vector3.up * lift * Mathf.SmoothStep(0, 1, t);
            if (blocker) blocker.enabled = t < .5f;
        }
    }
}
