using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    /// <summary>Placa de presencia: está pisada mientras un carro está encima. No guarda estado.</summary>
    public sealed class M01Plate : MonoBehaviour
    {
        public string plateId; public float tolerance = .4f; public Renderer surface;
        public bool Occupied { get; private set; }
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock block;
        void Update()
        {
            // 25 nov: también se enciende si un carro cuya placa es esta la está pisando al final de su vía (M01RailCart.OnPlate).
            bool now = FindObjectsByType<M01RailCart>(FindObjectsSortMode.None).Any(c => { var d = c.transform.position - transform.position; return Mathf.Abs(d.y) < .6f && (new Vector2(d.x, d.z).magnitude < tolerance || (c.hasPlatePoint && new Vector2(c.platePoint.x - transform.position.x, c.platePoint.z - transform.position.z).magnitude < .6f && c.OnPlate)); });
            if (now == Occupied && block != null) return;
            Occupied = now;
            if (!surface) return;
            block ??= new MaterialPropertyBlock(); surface.GetPropertyBlock(block);
            var c = now ? new Color(1f, .86f, .25f) : new Color(.45f, .36f, .12f); block.SetColor(BaseColor, c); block.SetColor(ColorId, c); surface.SetPropertyBlock(block);
        }
    }
}
