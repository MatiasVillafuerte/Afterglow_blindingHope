using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// 23 nov 2026 (diseñador): toma de presentación de la PerforAudora, de menos de 5 s, antes de que Platicio explique cómo
    /// vencerla. Referencia: Paper Mario: The Origami King, 1:43:57–1:44:02 (primeros planos rápidos desde abajo, polvo y plano
    /// general final). Cinco cortes mientras las tres brocas giran y el taladro se alza hacia arriba:
    /// 1) punta en primer plano, 2) broca del brazo, 3) travelling por el cuerpo, 4) se alza con polvo y temblor,
    /// 5) plano general con la protagonista; el taladro cae con un golpe.
    /// <see cref="Evaluate"/> es determinista (solo depende de t): sirve para el juego y para el vídeo de aprobación.
    /// </summary>
    public sealed class M01BossIntro
    {
        public const float Duration = 4.8f;
        /// <summary>
        /// 1 dic 2026 (diseñador; referencia: tráiler de novatos de Smash Bros. Ultimate, 0:05–0:09): tras el contrapicado
        /// (corte 4) se intercala un primer plano de 2 s con el nombre «PerforAudora» en letra imponente y con movimiento.
        /// Aprobado por el diseñador el 1 dic con el vídeo Docs/Implementacion/Nivel6/PerforAudora_Presentacion_nombre_propuesta.mp4.
        /// </summary>
        public static bool NameCard = true; // 1 dic: aprobado por el diseñador
        public const float CardStart = 3.8f, CardLength = 2f;
        public static float Total => NameCard ? Duration + CardLength : Duration;
        M01NameCard card;
        /// <summary>Inicio de cada corte (s).</summary>
        public static readonly float[] Cuts = { 0f, 1.0f, 1.8f, 2.7f, 3.8f };

        public struct Frame { public Vector3 position; public Quaternion rotation; public float fov, spin, pitch; public Vector3 shake; }

        readonly M01BossDrill drill; readonly Vector3 player;
        readonly List<Transform> puffs = new List<Transform>(); readonly List<Puff> plan = new List<Puff>();
        struct Puff { public float at, life, size; public Vector3 from, velocity; }
        Material dust;

        public M01BossIntro(M01BossDrill drill, Vector3 playerPosition) { this.drill = drill; player = playerPosition; }

        static float Ease(float x) => x * x * (3 - 2 * x);
        static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        /// <summary>Pose de cámara y del taladro en el instante t (con el cartel del nombre si está activo).</summary>
        public Frame Evaluate(float t)
        {
            if (!NameCard || t < CardStart) return EvaluateBase(t);
            if (t >= CardStart + CardLength) { var after = EvaluateBase(t - CardLength); after.spin = SpinTurns(t - CardLength) + 6f * CardLength; return after; }
            // Cartel: primer plano frontal y bajo del taladro alzado; la cámara se acerca despacio y las brocas siguen girando.
            float k = Ease(Seg(t, CardStart, CardStart + CardLength));
            var root = drill.transform; Vector3 c = root.position, f = root.forward, r = root.right, u = Vector3.up; float front = drill.frontReach;
            var fr = new Frame { spin = SpinTurns(CardStart) + 6f * (t - CardStart), pitch = 24f };
            var eye = c + f * (front + Mathf.Lerp(3.3f, 2.6f, k)) - r * Mathf.Lerp(1.4f, 1.1f, k) + u * .35f;
            var look = c + f * (front * .55f) + u * 3.3f - r * .2f;
            fr.position = eye; fr.rotation = Quaternion.LookRotation(look - eye, u); fr.fov = Mathf.Lerp(46f, 41f, k);
            float jolt = Mathf.Exp(-(t - CardStart) * 10f); fr.shake = new Vector3(Mathf.Sin(t * 83) * .05f, Mathf.Sin(t * 61) * .04f, 0) * jolt;
            fr.position += fr.shake;
            return fr;
        }

        Frame EvaluateBase(float t)
        {
            var root = drill.transform; Vector3 c = root.position, f = root.forward, r = root.right, u = Vector3.up;
            float front = drill.frontReach, back = drill.backReach, side = Mathf.Max(drill.armOuter, drill.halfWidth);
            var tip = c + f * (front - .6f) + u * 1.75f;
            var arm = c + r * ((drill.armInner + drill.armOuter) / 2) + f * (drill.armFront - .9f) + u * 1.6f;
            var fr = new Frame { fov = 40 };
            // Giro de las brocas (vueltas acumuladas): arranca despacio y llega a 6 vueltas/s.
            fr.spin = SpinTurns(t);
            // Alzarse: de 2,75 s a 3,25 s sube a 24°, se mantiene y cae de golpe a los 4,15 s.
            float rise = Ease(Seg(t, 2.75f, 3.25f)), fall = Seg(t, 4.0f, 4.15f);
            fr.pitch = 24f * rise * (1 - fall * fall) + (t > 4.15f ? -2.5f * Mathf.Exp(-(t - 4.15f) * 9) * Mathf.Sin((t - 4.15f) * 40) : 0);
            float quake = Mathf.Max(Seg(t, 2.7f, 2.8f) * (1 - Seg(t, 3.3f, 3.6f)) * .6f, t > 4.15f ? Mathf.Exp(-(t - 4.15f) * 6) : 0);
            fr.shake = new Vector3(Mathf.Sin(t * 83) * .05f, Mathf.Sin(t * 61) * .03f, 0) * quake * 2;
            if (t < Cuts[1])
            {
                // 1. Primer plano bajo de la punta, empujando hacia ella.
                float k = Ease(Seg(t, 0, Cuts[1]));
                var eye = tip + f * Mathf.Lerp(3.6f, 2.9f, k) - r * Mathf.Lerp(1.1f, .7f, k) - u * 1.15f;
                fr.position = eye; fr.rotation = Quaternion.LookRotation(tip - f * 1.1f + u * .2f - eye, u); fr.fov = 40;
            }
            else if (t < Cuts[2])
            {
                // 2. Broca del brazo de lado, la cámara se desliza hacia delante.
                float k = Ease(Seg(t, Cuts[1], Cuts[2]));
                var eye = arm + r * 2.6f + f * Mathf.Lerp(.2f, 1.4f, k) + u * .15f;
                fr.position = eye; fr.rotation = Quaternion.LookRotation(arm + f * .4f - eye, u); fr.fov = 38;
            }
            else if (t < Cuts[3])
            {
                // 3. Travelling bajo a lo largo del cuerpo, de la cola hacia el brazo (las franjas pasan delante).
                float k = Ease(Seg(t, Cuts[2], Cuts[3]));
                var eye = c - r * (side + 1.6f) + u * .5f + f * Mathf.Lerp(-back - .5f, -.6f, k);
                var look = c + u * 1.8f + f * Mathf.Lerp(-back + 1.2f, 1.6f, k);
                fr.position = eye; fr.rotation = Quaternion.LookRotation(look - eye, u); fr.fov = 46;
            }
            else if (t < Cuts[4])
            {
                // 4. Contrapicado de tres cuartos: se alza con polvo; la cámara retrocede un poco.
                float k = Ease(Seg(t, Cuts[3], Cuts[4]));
                var eye = c + f * (front + Mathf.Lerp(3.4f, 4.4f, k)) + r * 2.6f + u * .3f;
                var look = c + f * (front * .45f) + u * Mathf.Lerp(2.3f, 3.6f, k);
                fr.position = eye; fr.rotation = Quaternion.LookRotation(look - eye, u); fr.fov = 50;
            }
            else
            {
                // 5. Plano general: la protagonista de espaldas a la izquierda y el taladro de frente.
                float k = Ease(Seg(t, Cuts[4], Duration));
                var toDrill = c - player; toDrill.y = 0; var d = toDrill.normalized; var sideP = Vector3.Cross(u, d);
                var eye = player - d * Mathf.Lerp(5.4f, 6.2f, k) + sideP * 2.6f + u * Mathf.Lerp(2.6f, 3f, k);
                var look = Vector3.Lerp(player, c, .55f) + u * 2f;
                fr.position = eye; fr.rotation = Quaternion.LookRotation(look - eye, u); fr.fov = 44;
            }
            fr.position += fr.shake;
            return fr;
        }

        /// <summary>Vueltas acumuladas de las brocas en t (rampa de 0,5 a 6 vueltas/s).</summary>
        public static float SpinTurns(float t)
        {
            // velocidad: .5 + 5.5·(t/2.75)² hasta 2,75 s; luego 6 v/s.
            float a = Mathf.Min(t, 2.75f); float turns = .5f * a + 5.5f * a * a * a / (3 * 2.75f * 2.75f);
            if (t > 2.75f) turns += 6f * (t - 2.75f);
            return turns;
        }

        /// <summary>Coloca el taladro (giro de las brocas, alzado y temblor) y el polvo para el instante t.</summary>
        public Frame Apply(float t, Camera cam)
        {
            var mounted = drill.transform.Find("Resistencias montadas"); if (mounted && mounted.gameObject.activeSelf) mounted.gameObject.SetActive(false);
            var fr = Evaluate(t);
            drill.IntroPose(fr.spin * 360f, fr.pitch, fr.shake * .5f);
            if (cam) { cam.transform.SetPositionAndRotation(fr.position, fr.rotation); cam.fieldOfView = fr.fov; }
            // Con el cartel, el polvo del alzado se apaga durante el primer plano y el de la caída llega 2 s más tarde.
            Dust(!NameCard || t < CardStart ? t : t < CardStart + CardLength ? Mathf.Min(t, 4.05f) : Mathf.Max(t - CardLength, 4.05f));
            if (NameCard) { if (card == null) card = new M01NameCard("PerforAudora"); card.Show(t - CardStart, CardLength); }
            return fr;
        }

        /// <summary>Nubes de polvo deterministas: en el arranque de la punta, al alzarse y al caer.</summary>
        void Dust(float t)
        {
            if (plan.Count == 0) Plan();
            for (int i = 0; i < plan.Count; i++)
            {
                var p = plan[i]; float a = t - p.at; var tr = puffs[i];
                bool on = a >= 0 && a < p.life; if (tr.gameObject.activeSelf != on) tr.gameObject.SetActive(on);
                if (!on) continue;
                float k = a / p.life; float s = p.size * (k < .15f ? k / .15f : 1 - (k - .15f) * (k - .15f) / (.85f * .85f));
                tr.position = p.from + p.velocity * (a * (1 - k * .5f)) + Vector3.up * a * .6f;
                tr.localScale = new Vector3(1.15f, .8f, 1.15f) * Mathf.Max(.01f, s);
            }
        }

        void Plan()
        {
            var root = drill.transform; Vector3 c = root.position, f = root.forward, r = root.right;
            var rnd = new System.Random(7);
            float R() => (float)rnd.NextDouble();
            void Burst(float at, Vector3 center, int n, float radius, float speed, float size, bool backOnly = false)
            {
                for (int i = 0; i < n; i++)
                {
                    float ang = i * Mathf.PI * 2 / n + R() * .5f; var dir = Mathf.Cos(ang) * r + Mathf.Sin(ang) * f;
                    // En el primer plano la cámara está delante de la punta: ese polvo sale solo hacia los lados y atrás.
                    if (backOnly && Vector3.Dot(dir, f) > -.2f) dir = (Mathf.Sign(Mathf.Cos(ang)) * r * .6f - f * .8f).normalized;
                    var from = center + dir * radius + Vector3.up * .3f; var vel = dir * speed * (.6f + R() * .6f); float at0 = at + R() * .12f, life = .7f + R() * .4f, sz = size * (.7f + R() * .6f);
                    // Cada nube son tres bolas juntas de tamaños distintos.
                    for (int j = 0; j < 3; j++)
                    {
                        var off = (r * (R() - .5f) + f * (R() - .5f)) * sz * .9f + Vector3.up * R() * sz * .4f;
                        plan.Add(new Puff { at = at0 + j * .04f, life = life * (1 - j * .12f), size = sz * (1 - j * .22f), from = from + off, velocity = vel });
                    }
                }
            }
            Burst(.15f, c + f * (drill.frontReach - 2.4f), 5, 1.6f, 1.2f, .45f, true);                       // la punta arranca
            Burst(2.75f, c + f * 1.2f, 9, drill.halfWidth + 1.4f, 2.6f, .75f);                        // se alza
            Burst(2.8f, c - f * (drill.backReach - .3f), 5, 1.4f, 2f, .65f);                          // la cola empuja
            Burst(4.15f, c, 12, Mathf.Max(drill.armOuter, drill.halfWidth) + .8f, 3.2f, .85f);         // cae
            dust = new Material(Shader.Find("Universal Render Pipeline/Lit")); dust.SetColor("_BaseColor", new Color(.86f, .78f, .66f)); dust.SetFloat("_Smoothness", .05f);
            foreach (var p in plan)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Polvo de presentación"; Object.DestroyImmediate(go.GetComponent<Collider>());
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = dust; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false); puffs.Add(go.transform);
            }
        }

        /// <summary>Deja el taladro en su postura y borra el polvo.</summary>
        public void End()
        {
            // Las brocas no se detienen de golpe: conservan su giro y frenan solas (M01BossDrill.SpinTip).
            drill.IntroPose(SpinTurns(Duration) * 360f, 0, Vector3.zero); drill.HandOffSpin(6f);
            if (card != null) { card.Destroy(); card = null; }
            foreach (var p in puffs) if (p) Object.DestroyImmediate(p.gameObject);
            puffs.Clear(); plan.Clear();
            if (dust) Object.DestroyImmediate(dust);
        }
    }
}
