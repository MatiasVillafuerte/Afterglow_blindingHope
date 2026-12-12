using System.Collections;
using UnityEngine;

namespace Afterglow.M01
{
    /// <summary>World-one rules are opt-in; prototype scenes keep their original behavior.</summary>
    [RequireComponent(typeof(AfterglowPlayer))]
    public sealed class M01PlayerRules : MonoBehaviour
    {
        public bool hasPickaxe = true;
        public bool walkingAttackUnlocked;
        public bool airAttackUnlocked;
        public bool foundationTestKit = true;
        public bool restrictedActivity;
        public Vector3 sectionEntrance = new Vector3(4, .05f, 0);
        public Vector3 levelEntrance = new Vector3(4, .05f, 0);
        public float fallHeight = -8;
        public CanvasGroup fade;
        public bool Recovering { get; private set; }
        public bool scriptedControl;
        /// <summary>Modificadores temporales de la arena (efectos del Tío) y bloqueo de guardado durante jefe o minijuego.</summary>
        public static float SpeedMultiplier = 1, IntervalMultiplier = 1; public static int DamageBonus; public static bool SaveBlocked;
        /// <summary>Figura de Platicio cuando es el personaje activo (solo en el cierre de Mundo 1).</summary>
        public Sprite sonSprite; SpriteRenderer sonFigure;
        /// <summary>
        /// Aplica el personaje activo sin curar: vida propia, figura y acción de 0,9 s del hijo.
        /// E16 (10 nov): Platicio jugable usa su figura por piezas (Resources/Personajes/Platicio) con las mismas animaciones
        /// que la bolivianita y su propio pico; si el prefab falta, se usa la figura plana anterior.
        /// </summary>
        public void ApplyMember()
        {
            bool son = Progress.activeMember == 1; player.ClearBlink();
            if (!bolivianitaAnimator) bolivianitaAnimator = player.animator;
            if (son && !sonRig)
            {
                var prefab = Resources.Load<GameObject>("Personajes/Platicio");
                if (prefab)
                {
                    var go = Instantiate(prefab, player.visual, false); go.name = "Figura de Platicio (piezas)";
                    var vs = player.visual.localScale; go.transform.localScale = new Vector3(1 / Mathf.Abs(vs.x), 1 / Mathf.Abs(vs.y), 1 / Mathf.Abs(vs.z));
                    sonRig = go; var rig = go.GetComponent<M01CharacterRig>(); if (rig) rig.enabled = false;
                    // 1 dic (diseñador): reposo, salto y caída propios de Platicio (M01PlaticioStyle).
                    var sonAnimator = go.GetComponentInChildren<Animator>(true); if (sonAnimator) sonAnimator.gameObject.AddComponent<M01PlaticioStyle>().player = player;
                    foreach (var v in go.GetComponentsInChildren<M01PickaxeVisual>(true)) v.player = player;
                }
            }
            foreach (var r in player.visual.GetComponentsInChildren<SpriteRenderer>(true))
                if (r != sonFigure && (!sonRig || !r.transform.IsChildOf(sonRig.transform))) r.enabled = !son && !r.name.StartsWith("Pickaxe");
            if (sonRig) { sonRig.SetActive(son); player.animator = son ? sonRig.GetComponentInChildren<Animator>() : bolivianitaAnimator; }
            else
            {
                if (son && !sonFigure && sonSprite) { sonFigure = new GameObject("Figura de Platicio").AddComponent<SpriteRenderer>(); sonFigure.transform.SetParent(transform, false); sonFigure.sprite = sonSprite; }
                if (sonFigure) sonFigure.enabled = son;
            }
            player.SynchronizeWorldOneState();
        }
        GameObject sonRig; Animator bolivianitaAnimator;
        public static void ResetTemporary() { SpeedMultiplier = IntervalMultiplier = 1; DamageBonus = 0; SaveBlocked = false; }
        public bool BlocksControl => Recovering || scriptedControl || M01Expedition.Transitioning || Time.timeScale == 0;
        AfterglowPlayer player;
        float baseSpeed;
        float lastAttack=-10;int chain;
        /// <summary>Golpes enlazados: dentro de 0,8 s el siguiente golpe es más rápido, hasta 2 (rango 1) o 3 (rango 2) seguidos.</summary>
        public void RegisterAttack(){int linked=M01SkillTree.Rank("ENLAZADOS");chain=Time.time-lastAttack<.8f&&chain<linked?chain+1:0;lastAttack=Time.time;}
        float ChainFactor=>chain>0?.65f:1f;
        /// <summary>Daño de un golpe: base + Filo firme + efecto del Tío, con crítico doble de Golpe preciso.</summary>
        public int StrikeDamage(){int d=Mathf.Max(1,player.damage+M01SkillTree.Rank("FILO")+DamageBonus);int precise=M01SkillTree.Rank("PRECISO");if(precise>0&&Random.value<.05f*precise)d*=2;return d;}
        public float AttackInterval=>ChainFactor*(Progress.activeMember==1?.9f:.6f)*(Progress.preparationRemaining>0&&Progress.preparation=="Intervalo"?.9f:1)*IntervalMultiplier;
        public M01Progress Progress => M01Session.Instance.data;

        void Awake() { player = GetComponent<AfterglowPlayer>();baseSpeed=player.speed; if(!GetComponent<M01SkillEffects>())gameObject.AddComponent<M01SkillEffects>(); }
        void Start() { if (foundationTestKit) Progress.phoneOwned = true; else hasPickaxe = Progress.pickaxeOwned; player.SynchronizeWorldOneState(); if (Progress.activeMember == 1) ApplyMember(); } // 1 dic: al cargar con Platicio activo se ve Platicio
        /// <summary>
        /// 1 dic (diseñador): jugando con Platicio, el Platicio de la escena (personaje con quien se habla o que sigue) se
        /// oculta para no verse duplicado, y vuelve al cambiar a la bolivianita.
        /// </summary>
        readonly System.Collections.Generic.List<GameObject> hiddenNpcPlaticio = new System.Collections.Generic.List<GameObject>(); float nextNpcCheck;
        M01Dialogue talk;
        void LateUpdate()
        {
            // 1 dic (diseñador): durante una conversación la protagonista mira a quien habla (minero, Platicio, capitán).
            if (!talk) talk = FindAnyObjectByType<M01Dialogue>();
            if (talk && talk.IsOpen && !player.Dead)
            {
                var speaker = M01CharacterRig.SpeakerRig(talk.CurrentSpeaker, transform.position);
                if (speaker && !speaker.GetComponentInParent<AfterglowPlayer>())
                {
                    float dx = speaker.transform.position.x - transform.position.x;
                    if (Mathf.Abs(dx) > .15f && Vector3.Distance(speaker.transform.position, transform.position) < 9f && Mathf.Sign(dx) != Mathf.Sign(player.visual.localScale.x)) player.RestoreWorldOneFacing(new Vector3(Mathf.Sign(dx), 0, 0));
                }
            }
            if (Time.unscaledTime < nextNpcCheck) return; nextNpcCheck = Time.unscaledTime + .25f;
            if (Progress.activeMember != 1) { foreach (var g in hiddenNpcPlaticio) if (g) g.SetActive(true); hiddenNpcPlaticio.Clear(); return; }
            foreach (var rig in FindObjectsByType<M01CharacterRig>(FindObjectsSortMode.None))
            {
                if (!rig || rig.GetComponentInParent<AfterglowPlayer>() || !rig.name.Contains("Platicio")) continue;
                var parent = rig.transform.parent;
                bool npc = parent && (parent.GetComponent<M01DialoguePoint>() || parent.GetComponent<M01Follower>() || parent.GetComponent<SpriteRenderer>());
                if (!npc && !rig.name.Contains("Platicio_NPC")) continue;
                var root = npc ? parent.gameObject : rig.gameObject; root.SetActive(false); hiddenNpcPlaticio.Add(root);
            }
        }
        public bool CanAttack(bool grounded) => hasPickaxe && !BlocksControl && (grounded || airAttackUnlocked);
        void Update()
        {
            Progress.preparationRemaining=Mathf.Max(0,Progress.preparationRemaining-Time.deltaTime);
            player.speed=Mathf.Min(baseSpeed*1.4f,baseSpeed*(Progress.preparationRemaining>0&&Progress.preparation=="Velocidad"?1.1f:1)*SpeedMultiplier*(1+.05f*M01SkillTree.Rank("PASO")));
            if (!Recovering && !player.Dead && transform.position.y < fallHeight)
            {
                Recovering = true;
                if (player.ApplyWorldOneFallDamage(2)) StartCoroutine(Return(false));
            }
        }
        public void HandleDeath()
        {
            StopAllCoroutines();
            Recovering = true;
            StartCoroutine(Return(true));
        }
        IEnumerator Return(bool death)
        {
            // This local transition does not replace the level or erase permanent session data.
            if (fade) { fade.transform.SetAsLastSibling(); for (float t = 0; t < M01Expedition.FadeHalf; t += Time.unscaledDeltaTime) { fade.alpha = t / M01Expedition.FadeHalf; yield return null; } fade.alpha = 1; }
            // 1 dic (diseñador): al morir, el negro dura 2 s antes del Game Over.
            yield return new WaitForSecondsRealtime(death && Afterglow.UI.AgRoot.Active ? 2f : .15f);
            var room = FindAnyObjectByType<M01Expedition>();
            if (death && Afterglow.UI.AgRoot.Active)
            {
                // 30 nov (diseñador, C30-01): después de la transición a negro de siempre aparece la pantalla de Game Over.
                // No se pierde nada y la partida se guarda en la primera escena del nivel (C30-02).
                if (room && !room.safeArea && !M01Expedition.SaveAtLevelStart(out string saveError)) Debug.LogWarning("M01 autosave: " + saveError);
                bool chosen = false, restart = false; float scale = Time.timeScale; Time.timeScale = 0;
                Afterglow.UI.AgGameOver.Show(() => { chosen = true; restart = true; }, () => chosen = true);
                while (!chosen) yield return null;
                Time.timeScale = scale <= 0 ? 1 : scale;
                if (!restart) { M01Expedition.ToTitle(); yield break; }
            }
            if(death && room && !room.safeArea) { M01Expedition.RespawnLevel(); yield break; }
            var controller = GetComponent<CharacterController>();
            controller.enabled = false;
            transform.position = death ? levelEntrance : sectionEntrance;
            controller.enabled = true;
            player.ResetWorldOneBody(death);
            var camera = FindAnyObjectByType<AfterglowCamera>();
            if (camera) camera.Snap();
            if (fade) for (float t = 0; t < M01Expedition.FadeHalf; t += Time.unscaledDeltaTime) { fade.alpha = 1 - t / M01Expedition.FadeHalf; yield return null; }
            if (fade) fade.alpha = 0;
            Recovering = false;
        }
    }
}
