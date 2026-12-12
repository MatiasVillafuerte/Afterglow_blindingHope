using UnityEngine;
using UnityEngine.InputSystem;
namespace Afterglow.M01
{
    public sealed class M01QuestNPC:MonoBehaviour
    {
        public M01Dialogue dialogue;
        public string questId="Q01", startLine="SEC.01", endLine="SEC.02";
        public string requiredItem;
        /// <summary>Encargos de colocación (Q03): se cumplen cuando todos estos eventos existen.</summary>
        public string[] requiredEvents;
        public string npcName="Minero";
        /// <summary>13 nov (N3 v4): lo que dice tras cobrar (la pista del muro de N03S11); sin valor, SEC.CIERRE.</summary>
        public string[] paidLines;
        public int requiredCount=3, offeringReward=1, moneyReward=5;
        InputAction interact;
        bool requested;
        void OnEnable(){interact=new InputAction("Quest",InputActionType.Button,"<Keyboard>/e");interact.performed+=_=>{if(!dialogue.IsOpen)requested=true;};interact.Enable();}
        void OnDisable(){interact?.Dispose();}
        void Update()
        {
            if(!requested)return;requested=false;var player=FindAnyObjectByType<AfterglowPlayer>();
            if(!player||player.Dead||dialogue.IsOpen||Vector3.Distance(player.transform.position,transform.position)>2.4f||M01Interaction.SomeoneCloser(player.transform.position,this))return;
            var data=M01Session.Instance.data;var quest=data.Quest(questId);
            if(quest.paid){if(paidLines!=null&&paidLines.Length>0)dialogue.Begin(paidLines);else dialogue.BeginText(npcName,dialogue.LookupText("SEC.CIERRE"));return;}
            if(!quest.active)
            {
                dialogue.Begin(new[]{startLine},()=>dialogue.BeginChoice("¿Aceptar el encargo "+questId+"?",new[]{"Aceptar","Ahora no"},choice=>{
                    if(choice!=0)return;quest.active=true;if(!CountsBeforeAccepting(questId))quest.count=0;quest.attempt=data.expeditionActive?data.expeditionAttempt:data.expeditionAttempt+1;
                    // 30 nov (diseñador): si ya derrotaste a los enemigos antes de aceptar, el encargo se puede entregar en el acto.
                    if(Complete(data,quest))StartCoroutine(PayNextFrame(data,quest));
                },"Encargo "+questId));return;
            }
            if(!Complete(data,quest))
            {
                // 30 nov (diseñador): al volver a hablar, quien dio el encargo recuerda qué había que hacer (REC.Qxx) y después el progreso.
                string progress=requiredEvents!=null&&requiredEvents.Length>0?"Carros en su apartadero: "+System.Array.FindAll(requiredEvents,e=>data.events.Contains(e)).Length+" / "+requiredEvents.Length+".":string.IsNullOrEmpty(requiredItem)?"Progreso: "+quest.count+" / "+requiredCount+".":"Busca el objeto y vuelve para entregarlo.";
                string reminder="REC."+questId;
                if(dialogue.HasLine(reminder))dialogue.Begin(new[]{reminder},()=>StartCoroutine(ShowNextFrame("Encargo "+questId,progress)));
                else dialogue.BeginText("Encargo "+questId,progress);
                return;
            }
            Pay(data,quest);
        }
        bool Complete(M01Progress data,M01QuestState quest)=>requiredEvents!=null&&requiredEvents.Length>0?System.Array.TrueForAll(requiredEvents,e=>data.events.Contains(e)):string.IsNullOrEmpty(requiredItem)?quest.count>=requiredCount:data.questItems.Contains(requiredItem);
        System.Collections.IEnumerator PayNextFrame(M01Progress data,M01QuestState quest){while(dialogue.IsOpen)yield return null;Pay(data,quest);}
        System.Collections.IEnumerator ShowNextFrame(string title,string text){while(dialogue.IsOpen)yield return null;dialogue.BeginText(title,text);}
        void Pay(M01Progress data,M01QuestState quest)
        {
            quest.paid=true;quest.active=false;
            if(!string.IsNullOrEmpty(requiredItem))data.questItems.Remove(requiredItem);
            data.money+=moneyReward;
            for(int i=0;i<offeringReward;i++)data.CollectOffering(questId+".REWARD."+quest.attempt+"."+i,M01Offerings.RandomKind(),false);
            dialogue.Begin(new[]{endLine});
        }
        /// <summary>E27: los encargos de rocas (Q07) cuentan lo roto antes de aceptarlos. 30 nov (diseñador): también los de
        /// derrotar enemigos (Q01 y Q10), con un conteo oculto que no se muestra hasta aceptar.</summary>
        public static bool CountsBeforeAccepting(string id)=>id=="Q07"||id=="Q01"||id=="Q10";
        public static void RecordKill(string enemyId)
        {
            var data=M01Session.Instance.data;string id=enemyId.StartsWith("N01.")?"Q01":enemyId.StartsWith("N04.")?"Q10":null;
            if(id==null)return;var quest=data.Quest(id);if(quest.paid)return;
            // Conteo oculto: cuenta aunque el encargo no se haya aceptado; pertenece a esta expedición (se reinicia con la siguiente).
            if(!quest.active)quest.attempt=data.expeditionAttempt;
            quest.count++;
        }
    }
}
