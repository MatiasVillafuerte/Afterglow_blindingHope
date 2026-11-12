using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterglow.M01
{
    /// <summary>
    /// E14–E17 (10 nov): figura por piezas de Platicio, los mineros y el Capitán Plata (prefabs en Resources/Personajes,
    /// generados por M01CharacterRigBuilder). Anima Talk mientras su nombre es el hablante del diálogo, Walk al moverse e
    /// Idle en reposo; mira al jugador cuando está cerca o habla. Los mineros se pasean un tramo corto de ida y vuelta
    /// (horizontal o en profundidad) y se detienen cuando el jugador se acerca.
    ///
    /// Al cargar cada escena sustituye las figuras planas antiguas (Actor_Hijo, Actor_Minero) por estas figuras, sin
    /// reconstruir las escenas aprobadas.
    /// </summary>
    public sealed class M01CharacterRig : MonoBehaviour
    {
        public string displayName;
        public Animator animator;
        public Transform visual;
        [Header("Paseo (E17)")]
        // 11 nov: camina → 2 s quieto → vuelve a caminar, con ritmo constante (como los NPC de los videos de referencia).
        public bool pace; public Vector3 paceAxis = Vector3.right; public float paceDistance = 1.2f, paceSpeed = .9f, pauseAtEnds = 2f;
        /// <summary>Capitán Plata: mira siempre al mismo lado (11 nov).</summary>
        public bool fixedFacing;
        /// <summary>Si se asigna, mira a este objetivo en reposo (minero de la escena de desbloqueo).</summary>
        public Transform faceTarget;
        public string State { get; private set; } = "Idle";
        /// <summary>Raíz que se mueve al pasear: el objeto del personaje con sus componentes y su colisión.</summary>
        Transform mover; Vector3 home, lastPos; float target = 1, pausedUntil, movingUntil; string playing;
        Transform player; M01Dialogue dialogue;

        void Start()
        {
            mover = transform.parent ? transform.parent : transform; home = lastPos = mover.position;
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform; dialogue = FindAnyObjectByType<M01Dialogue>();
            Play("Idle");
        }

        void Play(string s) { State = s; if (!animator || playing == s) return; playing = s; animator.CrossFadeInFixedTime(s, .12f, 0); }

        public bool Talking => dialogue && dialogue.IsOpen && dialogue.CurrentSpeaker == displayName && NearestNamed() == this;

        M01CharacterRig NearestNamed()
        {
            if (!player) return this;
            return FindObjectsByType<M01CharacterRig>().Where(r => r.displayName == displayName && r.isActiveAndEnabled)
                .OrderBy(r => Vector3.Distance(r.transform.position, player.position)).FirstOrDefault();
        }

        /// <summary>
        /// Mira hacia «dx» (signo). 11 nov: el dibujo mira a la derecha; antes solo giraba si el paso de un fotograma superaba
        /// 5 cm, así que al pasear despacio hacia la izquierda caminaba de espaldas. Ahora se le pasa la dirección del destino.
        /// </summary>
        void Face(float dx) { if (!visual || fixedFacing || Mathf.Abs(dx) < .001f) return; var s = visual.localScale; s.x = Mathf.Abs(s.x) * (dx < 0 ? -1 : 1); visual.localScale = s; }

        void Update()
        {
            if (!animator) return;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // el diálogo pausa el tiempo, pero quien habla gesticula
            bool talking = Talking;
            float toPlayer = player ? Vector3.Distance(Flat(player.position), Flat(mover.position)) : 99;
            if (talking) { if (player) Face(player.position.x - mover.position.x); Play("Talk"); return; }
            if (Time.timeScale == 0) { Play("Idle"); return; }
            // Si otro componente lo mueve (escolta), camina mirando hacia donde va.
            var moved = mover.position - lastPos; moved.y = 0; lastPos = mover.position;
            if (!pace && moved.magnitude > .004f) { if (Mathf.Abs(moved.x) > .002f) Face(moved.x); movingUntil = Time.time + .15f; }
            if (!pace && Time.time < movingUntil) { Play("Walk"); return; }
            // Si el jugador se acerca, el minero vuelve a su sitio y espera ahí: siempre se le encuentra en el mismo lugar.
            if (pace && toPlayer <= 4f)
            {
                var back = Vector3.MoveTowards(mover.position, home, paceSpeed * 1.4f * Time.deltaTime);
                if (Vector3.Distance(back, mover.position) > .001f) { Face(home.x - mover.position.x); mover.position = back; lastPos = back; Play("Walk"); return; }
                if (player) Face(player.position.x - mover.position.x);
                Play("Idle"); return;
            }
            if (pace && Time.time >= pausedUntil)
            {
                var goal = home + paceAxis.normalized * paceDistance * target;
                var step = Vector3.MoveTowards(mover.position, goal, paceSpeed * Time.deltaTime);
                // No pasea hacia un borde sin suelo.
                if (!Physics.Raycast(step + Vector3.up * .6f, Vector3.down, 1.4f, ~0, QueryTriggerInteraction.Ignore)) { target = -target; pausedUntil = Time.time + pauseAtEnds; Play("Idle"); return; }
                Face(goal.x - mover.position.x);
                mover.position = step; lastPos = step; Play("Walk");
                if (Vector3.Distance(mover.position, goal) < .02f) { target = -target; pausedUntil = Time.time + pauseAtEnds; Play("Idle"); }
                return;
            }
            if (faceTarget) Face(faceTarget.position.x - mover.position.x);
            else if (player && toPlayer < 4) Face(player.position.x - mover.position.x);
            Play("Idle");
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        // ---------- Sustitución de las figuras planas antiguas ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; Swap(); }
        static void OnLoaded(Scene s, LoadSceneMode m) => Swap();

        public static int Swapped { get; private set; }

        /// <summary>Tipo de minero estable por nombre del objeto (E17: solo cansado, veterano o principiante).</summary>
        public static string MinerFor(string name)
        {
            // Fase 3 (12 nov): un minero de conversación nombrado por su tipo usa ese tipo (líneas CH del guion).
            string low = name.ToLowerInvariant();
            if (low.StartsWith("minero cansado")) return "MineroCansado"; if (low.StartsWith("minero veterano")) return "MineroVeterano"; if (low.StartsWith("minero principiante")) return "MineroPrincipiante";
            unchecked { int h = 23; foreach (char c in name) h = h * 31 + c; return new[] { "MineroCansado", "MineroVeterano", "MineroPrincipiante" }[(h & 0x7fffffff) % 3]; }
        }

        static void Rename(GameObject go, string oldName, string display)
        {
            foreach (var t in FindObjectsByType<TMPro.TextMeshPro>())
            {
                if (!t || string.IsNullOrEmpty(t.text) || !t.text.StartsWith(oldName)) continue;
                if (Vector3.Distance(new Vector3(t.transform.position.x, 0, t.transform.position.z), new Vector3(go.transform.position.x, 0, go.transform.position.z)) > 1.5f) continue;
                t.text = display + t.text.Substring(oldName.Length);
            }
            var quest = go.GetComponent<M01QuestNPC>(); if (quest) quest.npcName = display;
            var rigName = go.GetComponentInChildren<M01CharacterRig>(); if (rigName) rigName.displayName = display;
        }

        public static void Swap()
        {
            foreach (var sr in FindObjectsByType<SpriteRenderer>())
            {
                if (!sr || !sr.sprite || sr.GetComponentInParent<AfterglowPlayer>() || sr.GetComponentInParent<M01CharacterRig>() || sr.GetComponentInChildren<M01CharacterRig>()) continue;
                string sprite = sr.sprite.name, n = sr.gameObject.name;
                string who = null;
                // Figuras planas antiguas: «Hijo» (Platicio), «Minero» y «Capitan» (nombres de sprite de los .asset de Modelado).
                string key = sprite.Replace("Actor_", "");
                if (key == "Hijo") who = "Platicio_NPC";
                else if (key == "Capitan" || (key == "Minero" && (n.Contains("Capitán") || n.Contains("Capitan")))) who = "CapitanPlata";
                else if (key == "Minero") who = MinerFor(n);
                if (who == null) continue;
                var prefab = Resources.Load<GameObject>("Personajes/" + who); if (!prefab) continue;
                var figure = Instantiate(prefab, sr.transform, false); figure.name = "Figura " + who;
                // La figura nueva ocupa el lugar de la plana: pies en el mismo punto y altura parecida a la bolivianita.
                var parentScale = sr.transform.lossyScale; figure.transform.localScale = new Vector3(1 / Mathf.Max(.01f, parentScale.x), 1 / Mathf.Max(.01f, parentScale.y), 1 / Mathf.Max(.01f, parentScale.z)) * (who == "CapitanPlata" ? 1.08f : 1f);
                figure.transform.position = new Vector3(sr.transform.position.x, sr.bounds.min.y, sr.transform.position.z);
                sr.enabled = false;
                var rig = figure.GetComponent<M01CharacterRig>();
                // Paseo solo para mineros que únicamente conversan o encargan: no para Platicio ni el capitán, ni para escoltas o la vagoneta.
                bool miner = who.StartsWith("Minero");
                bool fixedRole = sr.GetComponent<M01EscortNPC>() || sr.GetComponent<M01CartMiner>() || sr.GetComponent<M01Investigation>() || sr.GetComponent<M01StoryPoint>();
                rig.pace = miner && !fixedRole;
                rig.fixedFacing = who == "CapitanPlata";
                rig.paceAxis = (MinerFor(n + "eje") == "MineroCansado") ? Vector3.forward : Vector3.right;
                // E17: solo «Minero cansado/veterano/principiante» y «Capitán Plata» en carteles y títulos (no nombres propios ni de función).
                if (who != "Platicio_NPC") Rename(sr.gameObject, n, rig.displayName);
                // 11 nov: si Platicio no tiene nada nuevo que contar, repite su frase por defecto (PLAT.DEFAULT).
                if (who == "Platicio_NPC") foreach (var dp in sr.GetComponents<M01DialoguePoint>()) dp.lineIds = new[] { "PLAT.DEFAULT" };
                Swapped++;
            }
        }
    }
}
