using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 11 nov: las tres ofrendas ya tienen diseño (Resources/Objetos: Coca, Alcohol y Cigarro). Enemigos, recompensas,
    /// regalos y ofrendas del nivel entregan cualquiera de las tres al azar, con la hoja de coca más probable (50 %,
    /// alcohol 25 %, cigarro 25 %). Las ofrendas colocadas en el nivel eligen su tipo de forma estable por su identificador,
    /// así no cambian al volver a la sala. Su figura es plana, del mismo tamaño que la provisional.
    /// </summary>
    public static class M01Offerings
    {
        public static readonly string[] Kinds = { "Coca", "Alcohol", "Cigarro" };

        static string Pick(float r) => r < .5f ? "Coca" : r < .75f ? "Alcohol" : "Cigarro";

        /// <summary>Tipo al azar (botín, recompensas, regalos).</summary>
        public static string RandomKind() => Pick(Random.value);

        /// <summary>Tipo estable para una ofrenda fija del nivel.</summary>
        public static string KindFor(string sourceId)
        {
            unchecked { int h = 41; foreach (char c in sourceId ?? "") h = h * 31 + c; return Pick((h & 0x7fffffff) % 1000 / 1000f); }
        }

        public static Sprite Icon(string kind)
        {
            var s = Resources.Load<Sprite>("Objetos/" + kind);
            if (s) return s;
            var t = Resources.Load<Texture2D>("Objetos/" + kind);
            return t ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100) : null;
        }

        /// <summary>Sustituye la figura provisional (esfera o malla) por el dibujo de la ofrenda, con la misma altura aproximada.</summary>
        public static void Dress(GameObject go, string kind, float height = .42f)
        {
            var icon = Icon(kind); if (!icon || !go) return;
            foreach (var mr in go.GetComponents<MeshRenderer>()) mr.enabled = false;
            var child = go.transform.Find("Dibujo de ofrenda");
            SpriteRenderer sr = child ? child.GetComponent<SpriteRenderer>() : new GameObject("Dibujo de ofrenda").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(go.transform, false); sr.sprite = icon; sr.sortingOrder = 10;
            var ls = go.transform.lossyScale; float k = height / Mathf.Max(.01f, icon.bounds.size.y);
            sr.transform.localScale = new Vector3(k / Mathf.Max(.01f, ls.x), k / Mathf.Max(.01f, ls.y), k / Mathf.Max(.01f, ls.z));
            sr.transform.localPosition = Vector3.zero; sr.transform.rotation = Quaternion.identity;
        }
    }
}
