using UnityEngine;
using UnityEngine.InputSystem;
namespace Afterglow.M01
{
    public sealed class M01RouteDoor:MonoBehaviour
    {
        public string destination;
        public Vector3 arrival=new Vector3(4,.05f,0);
        public bool leaveExpedition, enterExpedition;
        public int requiredOpening=-1;
        public string requiredEvent;
        /// <summary>Fase 3 (12 nov): texto propio del paso cerrado por evento (p. ej. el atajo de rocas de N1).</summary>
        public string lockedTitle, lockedMessage;
        /// <summary>12 nov (N2 v3): todos estos eventos deben existir (rocas del montacargas); «setsEvent» se registra al cruzar (primer viaje del montacargas).</summary>
        public string[] requiredEvents; public string setsEvent;
        bool warned;
        public bool requiresInteract;
        public float interactionRadius=1.8f;
        public float verticalTolerance;
        public bool fade, blockedWhenWorldClosed;
        /// <summary>Puerta equivocada de un cruce de N3: devuelve a la misma cámara lógica y muestra N3.03 o N3.04.</summary>
        public bool wrongDoor;
        public string firstErrorLine = "N3.03", laterErrorLine = "N3.04";
        /// <summary>13 nov (N3 v4): una puerta equivocada quita esta vida, una sola vez por elección. Con 1 de vida se muere (flujo de muerte).</summary>
        public int wrongDoorDamage = 1;
        InputAction interact;
        bool requested;
        void OnEnable()
        {
            if(!requiresInteract)return;
            interact=new InputAction("Door",InputActionType.Button,"<Keyboard>/e");
            interact.performed+=_=>requested=Time.timeScale>0&&!M01Expedition.Transitioning;
            interact.Enable();
        }
        void OnDisable(){interact?.Dispose();}
        void Update()
        {
            bool pressed=requested;requested=false;
            if(Time.timeScale==0||M01Expedition.Transitioning)return;
            if(requiresInteract&&!pressed)return;
            var player=FindAnyObjectByType<AfterglowPlayer>();
            if(!player||player.Dead)return;
            if(verticalTolerance>0&&Mathf.Abs(player.transform.position.y-transform.position.y)>verticalTolerance)return;
            var flat=player.transform.position-transform.position;flat.y=0;
            if(flat.magnitude>(requiresInteract?interactionRadius:1.05f)){warned=false;return;}
            if(requiresInteract&&M01Interaction.TalkerCloser(player.transform.position,transform.position))return;
            var data=M01Session.Instance.data;
            if(blockedWhenWorldClosed&&data.worldClosed)return;
            if((requiredOpening>=0&&!data.opened[requiredOpening])||(!string.IsNullOrEmpty(requiredEvent)&&!data.events.Contains(requiredEvent))||(requiredEvents!=null&&System.Array.Exists(requiredEvents,e=>!string.IsNullOrEmpty(e)&&!data.events.Contains(e))))
            {
                if(!warned){warned=true;FindAnyObjectByType<M01Dialogue>().BeginText(string.IsNullOrEmpty(lockedTitle)?"Paso cerrado":lockedTitle,requiredOpening>=0?"Primero termina la investigación y completa el aporte en el altar.":!string.IsNullOrEmpty(lockedMessage)?lockedMessage:"Habla con quien te espera junto a la entrada.");}return;
            }
            if(wrongDoor)
            {
                if(wrongDoorDamage>0){AfterglowDamagePopup.Spawn(player.transform,wrongDoorDamage);if(!player.ApplyWorldOneFallDamage(wrongDoorDamage))return;} // murió: lo resuelve el flujo de muerte
                bool first=!data.events.Contains("N3.ERROR");if(first)data.events.Add("N3.ERROR");M01Expedition.PendingLines=new[]{first?firstErrorLine:laterErrorLine};
            }
            if(!string.IsNullOrEmpty(setsEvent)&&!data.events.Contains(setsEvent))data.events.Add(setsEvent);
            M01Expedition.Travel(destination,arrival,leaveExpedition,enterExpedition,fade);
        }
    }
}
