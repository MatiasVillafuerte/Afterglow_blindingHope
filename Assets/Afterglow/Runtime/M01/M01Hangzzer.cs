using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>
    /// Hangzzer (GDD 7.2, N2): 4 de vida, cuelga del travesaño de un poste. Al ver al jugador baja, silba y llama
    /// Resisworm desde la boca del túnel; luego vuelve a su posición y repite tras un intervalo configurable.
    /// Solo puede recibir golpes mientras está abajo. Los refuerzos no dan botín (no se puede cultivar EXP).
    ///
    /// E12 (10 nov): figura por piezas (cuerpo, cejas, brazo rojo y brazo negro) según el boceto del diseñador:
    /// 1 colgado del travesaño con la mano del brazo rojo; 2 estira ese brazo hasta tocar el suelo; 3 en el suelo pasa a la
    /// pose de silbar; 4 tras 2 s vuelve a la pose colgada con la mano en el poste y sube recogiendo el brazo; 5 colgado.
    /// Ya no hay cable: lo sostiene su propio brazo, a la altura de la mano y sin taparle la cara.
    /// </summary>
    [RequireComponent(typeof(AfterglowEnemy))]
    public sealed class M01Hangzzer : MonoBehaviour
    {
        public Vector3 anchor, ground, tunnel;
        /// <summary>
        /// 25 nov (prefab Prefabs/Hangzzer): anchor, ground y tunnel se leen como desplazamientos desde este objeto (que se
        /// coloca en la mano, bajo el travesaño de su farol) y el suelo se busca debajo. Así se puede arrastrar a cualquier sala.
        /// Las escenas montadas desde el plano lo tienen apagado (coordenadas del mundo).
        /// </summary>
        public bool pointsRelative;
        public float detect = 6.5f, interval = 2.5f, descend = .9f, whistle = 1.3f, exposed = 2f;  // E12: 2 s en el suelo en total
        public int maxAlive = 2, maxPerCycle = 2, maxTotal = 4;
        public GameObject reinforcementPrefab;
        public Material lootMaterial;
        /// <summary>Figura antigua de una sola imagen; se oculta cuando están las piezas.</summary>
        public SpriteRenderer body;
        public Sprite hanging, whistling;
        [Header("Piezas (E12)")]
        public Sprite hangBody, hangBrowLeft, hangBrowRight, hangArmRed, hangArmBlack;
        public Sprite whistleBody, whistleBrowLeft, whistleBrowRight, whistleArmRed, whistleArmBlack;
        public float rigScale = .7f;
        /// <summary>Altura del travesaño sobre el ancla del plano (la mano se agarra ahí).</summary>
        public float barAboveAnchor = .25f;
        public Transform wire;
        public string State { get; private set; } = "Colgado";
        public int Summoned { get; private set; }
        /// <summary>Largo actual del brazo rojo (m); para pruebas.</summary>
        public float ArmLength { get; private set; }
        /// <summary>Segundos que pasó en el suelo en el último ciclo (E12: 2 s), para pruebas.</summary>
        public float LastGroundTime { get; private set; }
        AfterglowEnemy enemy; Transform player; readonly List<AfterglowEnemy> alive = new List<AfterglowEnemy>();
        float nextCycle; AudioSource audioSource; AudioClip whistleClip;
        Transform rig; SpriteRenderer rBody, rBrowL, rBrowR, rArmRed, rArmBlack; bool rigged;

        // Distancias del rig en metros a escala 1 (se multiplican por rigScale). Origen: centro del cuerpo.
        const float BodyHalfHeight = .395f, ShoulderX = -.30f, ShoulderY = .22f, HangArm = .95f;

        Vector3 Hand => new Vector3(anchor.x, anchor.y + barAboveAnchor, anchor.z);
        float S => rigScale;

        void Awake()
        {
            enemy = GetComponent<AfterglowEnemy>(); enemy.stationary = true;
            if (pointsRelative)
            {
                var o = transform.position; anchor += o; ground += o; tunnel += o; pointsRelative = false;
                foreach (var h in Physics.RaycastAll(anchor, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                {
                    if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<AfterglowEnemy>() || h.collider.GetComponentInParent<AfterglowPlayer>()) continue;
                    float dy = h.point.y + .05f - ground.y; ground.y += dy; tunnel.y = h.point.y; break;
                }
            }
            audioSource = gameObject.AddComponent<AudioSource>(); audioSource.spatialBlend = .6f;
        }

        IEnumerator Start()
        {
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform;
            BuildRig();
            if (wire) wire.gameObject.SetActive(false);
            yield return null;
            if (enemy.Defeated) yield break;
            Hang(HangArm);
            while (!enemy.Defeated)
            {
                if (Time.timeScale == 0 || !player || Time.time < nextCycle || Vector3.Distance(Flat(player.position), Flat(ground)) > detect) { Sway(); yield return null; continue; }
                // 2: estira el brazo rojo hasta que el cuerpo toca el suelo.
                State = "Bajando"; float full = GroundArm();
                for (float t = 0; t < descend; t += Time.deltaTime) { Hang(Mathf.Lerp(HangArm, full, Mathf.SmoothStep(0, 1, t / descend))); yield return null; }
                // 3: en el suelo, pose de silbar.
                Hang(full); State = "Silbando"; Whistling(); Whistle(); float landed = Time.time;
                yield return new WaitForSeconds(whistle * .45f);
                Call();
                yield return new WaitForSeconds(whistle * .55f);
                State = "Expuesto";
                yield return new WaitForSeconds(Mathf.Max(0, exposed - whistle));
                if (enemy.Defeated) break;
                // 4: vuelve a la pose colgada con la mano en el poste y sube recogiendo el brazo.
                State = "Subiendo"; LastGroundTime = Time.time - landed;
                for (float t = 0; t < descend; t += Time.deltaTime) { Hang(Mathf.Lerp(full, HangArm, Mathf.SmoothStep(0, 1, t / descend))); yield return null; }
                // 5: colgado.
                Hang(HangArm); State = "Colgado"; nextCycle = Time.time + interval;
            }
            State = "Derrotado";
        }

        /// <summary>13 nov: la figura por piezas cuelga del enemigo, no de «visual»; al vencerlo también se oculta (antes quedaba el dibujo).</summary>
        void LateUpdate() { if (enemy && enemy.Defeated && rig && rig.gameObject.activeSelf) rig.gameObject.SetActive(false); }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>Largo del brazo (a escala 1) para que el cuerpo apoye en el suelo.</summary>
        float GroundArm() => Mathf.Max(HangArm, (Hand.y - ground.y - BodyHalfHeight * S) / S - ShoulderY);

        /// <summary>Pose colgada: la mano en el travesaño y el cuerpo bajo el brazo de largo «arm» (a escala 1).</summary>
        void Hang(float arm)
        {
            ArmLength = arm * S;
            var center = Hand + new Vector3(-ShoulderX, -(ShoulderY + arm), 0) * S;
            transform.position = center + Vector3.down * BodyHalfHeight * S;
            Physics.SyncTransforms();
            if (!rigged) { if (body) { body.sprite = hanging; body.enabled = true; } return; }
            rig.rotation = Quaternion.identity;
            Set(rBody, hangBody, Vector3.zero, 1);
            Set(rBrowL, hangBrowLeft, new Vector3(-.13f, .55f, 0), 1);
            Set(rBrowR, hangBrowRight, new Vector3(.13f, .55f, 0), 1);
            Set(rArmBlack, hangArmBlack, new Vector3(.47f, -.47f, 0), 1);
            // Brazo rojo: su extremo superior (la mano) en el travesaño y el inferior en el hombro; se estira en vertical.
            if (rArmRed && hangArmRed)
            {
                rArmRed.sprite = hangArmRed; rArmRed.enabled = true;
                float h = hangArmRed.bounds.size.y, k = (arm + .05f) / h;
                var shoulder = new Vector3(ShoulderX, ShoulderY - .05f, 0);
                rArmRed.transform.localScale = new Vector3(1, k, 1);
                rArmRed.transform.localPosition = shoulder - new Vector3(hangArmRed.bounds.center.x, hangArmRed.bounds.min.y * k, 0);
            }
        }

        /// <summary>Pose de silbar en el suelo (brazo rojo doblado hacia la cara y brazo negro en lazo).</summary>
        void Whistling()
        {
            if (!rigged) { if (body) body.sprite = whistling; return; }
            Set(rBody, whistleBody, new Vector3(.15f, .02f, 0), 1);
            Set(rBrowL, whistleBrowLeft, new Vector3(-.13f, .58f, 0), 1);
            Set(rBrowR, whistleBrowRight, new Vector3(.13f, .58f, 0), 1);
            Set(rArmRed, whistleArmRed, new Vector3(-.62f, .05f, 0), 1);
            Set(rArmBlack, whistleArmBlack, new Vector3(.47f, -.22f, 0), 1);
        }

        static void Set(SpriteRenderer r, Sprite s, Vector3 center, float scale)
        {
            if (!r || !s) { if (r) r.enabled = false; return; }
            r.sprite = s; r.enabled = true; r.transform.localScale = Vector3.one * scale;
            r.transform.localPosition = center - s.bounds.center * scale;
        }

        void BuildRig()
        {
            if (!hangBody || !hangArmRed) return;
            rig = new GameObject("Figura por piezas").transform; rig.SetParent(transform, false);
            // El rig cuelga del centro del cuerpo: el transform del enemigo está en la base del cuerpo.
            rig.localPosition = Vector3.up * BodyHalfHeight * S; rig.localScale = Vector3.one * S;
            SpriteRenderer Part(string n, int order) { var sr = new GameObject(n).AddComponent<SpriteRenderer>(); sr.transform.SetParent(rig, false); sr.sortingOrder = order; return sr; }
            rArmRed = Part("Brazo rojo", 0); rBody = Part("Cuerpo", 1); rArmBlack = Part("Brazo negro", 2); rBrowL = Part("Ceja izquierda", 3); rBrowR = Part("Ceja derecha", 3);
            if (body) body.enabled = false;
            rigged = true;
        }

        // Con piezas no se balancea: la mano debe seguir en el travesaño. El cuerpo respira un poco.
        void Sway() { if (rig && State == "Colgado" && rBody) rBody.transform.localScale = new Vector3(1, 1 + Mathf.Sin(Time.time * 2.2f) * .015f, 1); else if (!rig && body && State == "Colgado") body.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.6f) * 6); }

        void Call()
        {
            alive.RemoveAll(e => !e || e.Defeated);
            int calls = Mathf.Min(Mathf.Min(maxPerCycle, maxAlive - alive.Count), maxTotal - Summoned);
            for (int i = 0; i < calls && reinforcementPrefab; i++)
            {
                // 13 nov: el refuerzo solo aparece sobre suelo firme; si el punto del túnel no lo tiene, sale junto al Hangzzer.
                var spawn = tunnel + new Vector3((i - .5f) * 1.2f, 0, 0);
                if (!SolidGround(spawn, tunnel.y)) spawn = ground + new Vector3((i - .5f) * 1.4f, .05f, -1.2f);
                if (!SolidGround(spawn, ground.y)) spawn = ground + Vector3.up * .05f;
                var go = Instantiate(reinforcementPrefab, spawn, Quaternion.identity);
                go.name = "N02.REFUERZO." + (++Summoned);
                var worm = go.GetComponent<AfterglowEnemy>(); worm.noReward = true; worm.detection = 14;
                alive.Add(worm);
            }
            if (calls > 0) M01Toast.Message("¡Hangzzer llama refuerzos!", 2f);
        }

        static bool SolidGround(Vector3 p, float expectedY)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 1f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.GetComponentInParent<AfterglowEnemy>() && !h.collider.GetComponentInParent<AfterglowPlayer>() && Mathf.Abs(h.point.y - expectedY) < .5f) return true;
            return false;
        }

        void Whistle()
        {
            if (Afterglow.UI.AgRoot.Active) { Afterglow.UI.AgAudio.Sfx("hangzzer_silbido"); return; }   // 30 nov (S3)
            if (!whistleClip)
            {
                const int rate = 22050; var samples = new float[(int)(rate * .8f)];
                for (int i = 0; i < samples.Length; i++) { float t = (float)i / rate; float f = 1500 + Mathf.Sin(t * 9) * 380 + t * 600; samples[i] = Mathf.Sin(t * f * Mathf.PI * 2) * .12f * Mathf.Clamp01(t * 12) * Mathf.Clamp01((.8f - t) * 8); }
                whistleClip = AudioClip.Create("Silbido Hangzzer", samples.Length, 1, rate, false); whistleClip.SetData(samples, 0);
            }
            audioSource.PlayOneShot(whistleClip);
        }
    }
}
