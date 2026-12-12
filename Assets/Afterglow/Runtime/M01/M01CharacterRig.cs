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
        Transform mover; Vector3 home, lastPos; float target = 1, pausedUntil, movingUntil; string playing; bool waiting;
        Transform player; M01Dialogue dialogue;

        void Start()
        {
            mover = transform.parent ? transform.parent : transform; home = lastPos = mover.position;
            player = FindAnyObjectByType<AfterglowPlayer>()?.transform; dialogue = FindAnyObjectByType<M01Dialogue>();
            if (pace) paceAxis = FreeAxis();
            Play("Idle");
        }

        void Play(string s) { State = s; if (!animator || playing == s) return; playing = s; animator.CrossFadeInFixedTime(s, .12f, 0); }

        public bool Talking => dialogue && dialogue.IsOpen && SpeakerRig(dialogue.CurrentSpeaker, player ? player.position : mover.position) == this;

        /// <summary>
        /// Figura que habla para un nombre de hablante: la del mismo nombre más cercana al jugador. 17 nov (diseñador): si
        /// ninguna se llama así y el hablante es un minero o capataz («Capataz Huanca», «Minero principiante» con una figura de
        /// otro tipo), habla la figura de minero más cercana al jugador (a menos de 5 m). Antes no gesticulaban (N04S03).
        /// </summary>
        public static M01CharacterRig SpeakerRig(string speaker, Vector3 near)
        {
            if (string.IsNullOrEmpty(speaker)) return null;
            var all = FindObjectsByType<M01CharacterRig>().Where(r => r && r.isActiveAndEnabled && !r.GetComponentInParent<AfterglowPlayer>()).ToArray();
            var named = all.Where(r => r.displayName == speaker).OrderBy(r => Vector3.Distance(r.transform.position, near)).FirstOrDefault();
            if (named) return named;
            if (!(speaker.StartsWith("Minero") || speaker.StartsWith("Minera") || speaker.StartsWith("Capataz"))) return null;
            return all.Where(r => r.displayName != null && r.displayName.StartsWith("Minero") && Vector3.Distance(Flat(r.transform.position), Flat(near)) < 5f)
                .OrderBy(r => Vector3.Distance(r.transform.position, near)).FirstOrDefault();
        }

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
            // 25 nov (diseñador, vídeo de N01S01): quien escucha mira a quien habla (si está a menos de 6 m). Antes, con el
            // diálogo abierto (tiempo parado), Platicio se quedaba mirando hacia el otro lado hasta que le tocaba hablar.
            if (Time.timeScale == 0)
            {
                if (dialogue && dialogue.IsOpen)
                {
                    var speaker = SpeakerRig(dialogue.CurrentSpeaker, player ? player.position : mover.position);
                    if (speaker && speaker != this && Vector3.Distance(Flat(speaker.transform.position), Flat(mover.position)) < 6f) Face(speaker.transform.position.x - mover.position.x);
                }
                Play("Idle"); return;
            }
            // Si otro componente lo mueve (escolta), camina mirando hacia donde va.
            var moved = mover.position - lastPos; moved.y = 0; lastPos = mover.position;
            if (!pace && moved.magnitude > .004f) { if (Mathf.Abs(moved.x) > .002f) Face(moved.x); movingUntil = Time.time + .15f; }
            if (!pace && Time.time < movingUntil) { Play("Walk"); return; }
            // Si el jugador se acerca, el minero vuelve a su sitio y espera ahí: siempre se le encuentra en el mismo lugar.
            // 17 nov: con margen (se queda a menos de 4 m, vuelve a pasear a más de 5,5 m). Antes, justo a 4 m alternaba
            // cada fotograma entre volver y pasear y se quedaba trabado repitiendo el mismo paso (vídeo del diseñador).
            if (pace && (toPlayer <= 4f || (waiting && toPlayer <= 5.5f)))
            {
                waiting = true;
                var flatHome = new Vector3(home.x, mover.position.y, home.z);
                if (Vector3.Distance(flatHome, mover.position) > .03f)
                {
                    var moved1 = M01NpcWalk.Step(mover, home, paceSpeed * 1.4f * Time.deltaTime);
                    if (moved1.sqrMagnitude > 1e-8f) { Face(home.x - mover.position.x); lastPos = mover.position; Play("Walk"); return; }
                }
                if (player) Face(player.position.x - mover.position.x);
                Play("Idle"); return;
            }
            waiting = false;
            if (pace && Time.time >= pausedUntil)
            {
                var goal = home + paceAxis.normalized * paceDistance * target;
                // 17 nov: el paso respeta paredes, faroles, plataformas y personajes, y no baja de bordes (vídeo del diseñador:
                // un minero atravesaba la pared). Si no puede avanzar, se da la vuelta y espera.
                var moved2 = M01NpcWalk.Step(mover, goal, paceSpeed * Time.deltaTime);
                if (moved2.sqrMagnitude < 1e-8f) { target = -target; pausedUntil = Time.time + pauseAtEnds; Play("Idle"); return; }
                Face(goal.x - mover.position.x);
                lastPos = mover.position; Play("Walk");
                var flatGoal = new Vector3(goal.x, mover.position.y, goal.z);
                if (Vector3.Distance(mover.position, flatGoal) < .02f) { target = -target; pausedUntil = Time.time + pauseAtEnds; Play("Idle"); }
                return;
            }
            if (faceTarget) Face(faceTarget.position.x - mover.position.x);
            else if (player && toPlayer < 4) Face(player.position.x - mover.position.x);
            Play("Idle");
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>
        /// 17 nov: eje de paseo con sitio libre. Se prueba el eje asignado y los otros (izquierda-derecha, fondo-frente y las
        /// diagonales) y se queda con el que tiene más recorrido sin paredes ni bordes a los dos lados de su sitio.
        /// </summary>
        Vector3 FreeAxis()
        {
            var axes = new[] { paceAxis.normalized, Vector3.right, Vector3.forward, new Vector3(1, 0, 1).normalized, new Vector3(1, 0, -1).normalized };
            Vector3 best = paceAxis.normalized; float bestRoom = -1;
            foreach (var a in axes)
            {
                float room = Mathf.Min(Room(a), Room(-a));
                if (room > bestRoom + .05f) { bestRoom = room; best = a; }
                if (room >= paceDistance) break;
            }
            if (bestRoom < .3f) pace = false; // sin sitio para pasear: se queda quieto en su lugar
            else paceDistance = Mathf.Min(paceDistance, bestRoom);
            return best;
        }

        float Room(Vector3 dir)
        {
            float free = 0;
            for (float d = .2f; d <= paceDistance + .01f; d += .2f)
            {
                var at = home + dir * d;
                if (M01NpcWalk.Blocked(mover, home, dir, d)) break;
                if (Mathf.Abs(M01NpcWalk.GroundY(mover, at) - home.y) > .3f) break;
                free = d;
            }
            return free;
        }

        // ---------- Sustitución de las figuras planas antiguas ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; Swap(); }
        static void OnLoaded(Scene s, LoadSceneMode m) => Swap();

        public static int Swapped { get; private set; }

        /// <summary>17 nov: figuras planas ya sustituidas; nadie debe volver a encenderlas.</summary>
        static readonly System.Collections.Generic.HashSet<Renderer> hiddenFlat = new System.Collections.Generic.HashSet<Renderer>();
        public static bool IsHiddenFlat(Renderer r) => r && hiddenFlat.Contains(r);

        /// <summary>Tipo de minero estable por nombre del objeto (E17: solo cansado, veterano o principiante).</summary>
        public static string MinerFor(string name)
        {
            // Fase 3 (12 nov): un minero de conversación nombrado por su tipo usa ese tipo (líneas CH del guion).
            string low = name.ToLowerInvariant();
            if (low.StartsWith("minero cansado")) return "MineroCansado"; if (low.StartsWith("minero veterano")) return "MineroVeterano"; if (low.StartsWith("minero principiante")) return "MineroPrincipiante";
            unchecked { int h = 23; foreach (char c in name) h = h * 31 + c; return new[] { "MineroCansado", "MineroVeterano", "MineroPrincipiante" }[(h & 0x7fffffff) % 3]; }
        }

        /// <summary>
        /// 18 nov (diseñador): la figura del minero es del tipo que dice su línea (si su conversación la dice el «Minero
        /// principiante», la figura es la del principiante). Antes el tipo salía del nombre del objeto y no coincidía.
        /// </summary>
        static string TypeFromLines(GameObject go)
        {
            var dialogue = FindAnyObjectByType<M01Dialogue>(); if (!dialogue) return null;
            foreach (var dp in go.GetComponents<M01DialoguePoint>())
                foreach (var id in dp.lineIds ?? new string[0])
                {
                    var sp = dialogue.LookupSpeaker(id); if (string.IsNullOrEmpty(sp)) continue;
                    if (sp == "Minero cansado") return "MineroCansado"; if (sp == "Minero veterano") return "MineroVeterano"; if (sp == "Minero principiante") return "MineroPrincipiante";
                }
            return null;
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
                // 25 nov (diseñador): un sprite de minero apagado a propósito en la escena (p. ej. «Marca del equipo» de N03S03,
                // que solo es un punto de historia) no es un personaje: no se sustituye. Los que muestra/oculta M01EventVisible
                // (rescatados, escoltas) sí, porque su renderer se apaga y enciende en ejecución.
                if (!sr.enabled && !sr.GetComponentInParent<M01EventVisible>() && !hiddenFlat.Contains(sr)) continue;
                string sprite = sr.sprite.name, n = sr.gameObject.name;
                string who = null;
                // Figuras planas antiguas: «Hijo» (Platicio), «Minero» y «Capitan» (nombres de sprite de los .asset de Modelado).
                string key = sprite.Replace("Actor_", "");
                if (key == "Hijo") who = "Platicio_NPC";
                else if (key == "Capitan" || (key == "Minero" && (n.Contains("Capitán") || n.Contains("Capitan")))) who = "CapitanPlata";
                else if (key == "Minero") who = TypeFromLines(sr.gameObject) ?? MinerFor(n);
                if (who == null) continue;
                var prefab = Resources.Load<GameObject>("Personajes/" + who); if (!prefab) continue;
                var figure = Instantiate(prefab, sr.transform, false); figure.name = "Figura " + who;
                // La figura nueva ocupa el lugar de la plana: pies en el mismo punto y altura parecida a la bolivianita.
                var parentScale = sr.transform.lossyScale; figure.transform.localScale = new Vector3(1 / Mathf.Max(.01f, parentScale.x), 1 / Mathf.Max(.01f, parentScale.y), 1 / Mathf.Max(.01f, parentScale.z)) * (who == "CapitanPlata" ? 1.08f : 1f);
                figure.transform.position = new Vector3(sr.transform.position.x, sr.bounds.min.y, sr.transform.position.z);
                sr.enabled = false; hiddenFlat.RemoveWhere(x => !x); hiddenFlat.Add(sr);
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
                // 18 nov (diseñador): en el corredor de N6, mientras te sigue, habla del rescate (N6A.00B), no la frase por defecto.
                if (who == "Platicio_NPC") foreach (var dp in sr.GetComponents<M01DialoguePoint>()) dp.lineIds = new[] { sr.GetComponent<M01Follower>() ? "N6A.00B" : "PLAT.DEFAULT" };
                Swapped++;
            }
        }
    }
}
