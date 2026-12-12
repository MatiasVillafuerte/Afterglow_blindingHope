using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterglow.M01
{
    public sealed class M01StoryPoint : MonoBehaviour
    {
        public M01Dialogue dialogue;
        public string eventId;
        public string[] lineIds;
        public bool automatic, givePickaxe, givePhone;
        public float radius = 2;
        public string destination;
        public Vector3 arrival = new Vector3(4,.05f,0);
        public AfterglowEnemy[] wakeEnemies;
        public string prerequisiteEvent;
        public AfterglowEnemy defeatedEnemy;
        /// <summary>Si no está vacío, al terminar la conversación se evalúa el regalo único de Platicio de ese nivel.</summary>
        public string giftLevel;
        /// <summary>
        /// 25 nov (diseñador): si no está vacío, después de esta línea hay un corte a negro (mismo fundido y duración que el
        /// del altar) durante el que desaparecen los personajes que se van al terminar esta conversación (M01EventVisible
        /// con el mismo evento y hideWhenEvent); al volver la imagen sigue el resto de líneas. N01S01: N1A.03, el Capitán se va.
        /// </summary>
        public string blackCutAfter;
        InputAction interact;
        bool requested, running;
        void OnEnable()
        {
            interact = new InputAction("Story interaction",InputActionType.Button,"<Keyboard>/e");
            interact.performed += _ => { if(dialogue && !dialogue.IsOpen) requested=true; }; interact.Enable();
        }
        void OnDisable() { interact?.Dispose(); }
        void Start()
        {
            if(wakeEnemies!=null)foreach(var enemy in wakeEnemies)if(enemy)enemy.enabled=M01Session.Instance.data.events.Contains(eventId);
        }
        void Update()
        {
            bool pressed=requested;requested=false;
            if(running || (!automatic&&!pressed) || dialogue.IsOpen || M01Expedition.Transitioning)return;
            var player=FindAnyObjectByType<AfterglowPlayer>();
            if(!player||player.Dead||Vector3.Distance(player.transform.position,transform.position)>radius)return;
            var data=M01Session.Instance.data;
            if((!string.IsNullOrEmpty(prerequisiteEvent)&&!data.events.Contains(prerequisiteEvent))||(defeatedEnemy&&!defeatedEnemy.Defeated))return;
            if(!string.IsNullOrEmpty(eventId)&&data.events.Contains(eventId))return;
            running=true;
            int cut=string.IsNullOrEmpty(blackCutAfter)?-1:System.Array.IndexOf(lineIds,blackCutAfter);
            if(cut>=0&&cut<lineIds.Length-1)
            {
                var before=new string[cut+1];System.Array.Copy(lineIds,before,cut+1);
                var after=new string[lineIds.Length-cut-1];System.Array.Copy(lineIds,cut+1,after,0,after.Length);
                dialogue.Begin(before,()=>StartCoroutine(BlackCut(player,after)));
                return;
            }
            Converse(player,lineIds);
        }
        /// <summary>Corte a negro a mitad de la conversación: el diálogo sigue «abierto» (tiempo parado) mientras dura.</summary>
        System.Collections.IEnumerator BlackCut(AfterglowPlayer player,string[] rest)
        {
            var rules=player?player.GetComponent<M01PlayerRules>():null;var fade=rules?rules.fade:null;
            if(rules)rules.scriptedControl=true;
            bool modal=dialogue.AcquireModal();
            if(fade){fade.transform.SetAsLastSibling();for(float t=0;t<M01Expedition.FadeHalf;t+=Time.unscaledDeltaTime){fade.alpha=t/M01Expedition.FadeHalf;yield return null;}fade.alpha=1;}
            foreach(var v in FindObjectsByType<M01EventVisible>(FindObjectsInactive.Exclude))
                if(v.hideWhenEvent&&v.eventId==eventId)v.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(.1f);
            if(fade){for(float t=0;t<M01Expedition.FadeHalf;t+=Time.unscaledDeltaTime){fade.alpha=1-t/M01Expedition.FadeHalf;yield return null;}fade.alpha=0;}
            if(modal)dialogue.ReleaseModal();
            while(dialogue.IsOpen)yield return null;
            if(rules)rules.scriptedControl=false;
            Converse(player,rest);
        }
        void Converse(AfterglowPlayer player,string[] ids)
        {
            var data=M01Session.Instance.data;
            dialogue.Begin(ids,()=>{
                if(!string.IsNullOrEmpty(eventId))data.events.Add(eventId);
                if(eventId=="P02.CAPTAIN"&&!data.events.Contains("M01.WORLD_STARTED"))data.events.Add("M01.WORLD_STARTED");
                if(givePickaxe){data.GrantKeyItem("PICO");player.GetComponent<M01PlayerRules>().hasPickaxe=true;}
                if(givePhone)data.GrantKeyItem("TELEFONO");
                if(!string.IsNullOrEmpty(giftLevel)){bool before=M01PlaticioGift.Rolled(giftLevel);string gift=M01PlaticioGift.Roll(giftLevel);
                    // 13 nov: el regalo llega con una frase, no sin contexto.
                    if(!before&&gift!="NADA")StartCoroutine(SayAfter(gift=="OFRENDA"?"Ten esta ofrenda por si te sirve.":"Ten estas monedas por si te sirven."));}
                if(wakeEnemies!=null)foreach(var enemy in wakeEnemies)if(enemy)enemy.enabled=true;
                running=false;
                if(!string.IsNullOrEmpty(destination))M01Expedition.Travel(destination,arrival,fade:eventId=="P02.CAPTAIN");
            });
        }
        System.Collections.IEnumerator SayAfter(string text){for(int i=0;i<3||dialogue.IsOpen;i++){if(i>600)yield break;yield return null;}dialogue.BeginText("Platicio",text);}
    }
}
