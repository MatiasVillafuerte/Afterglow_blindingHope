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
        /// <summary>
        /// 1 dic (diseñador): toda puerta de cambio de escena lleva un muro invisible del tamaño de su marco, para no
        /// meterse en el hueco. Se toma el hueco oscuro («Túnel» o «Hueco») más cercano; si el marco no tiene hueco (puertas
        /// hacia la cámara), el muro va entre sus dos jambas. Fino, así que la E y las puertas de paso siguen al alcance.
        /// </summary>
        void Start()
        {
            if(transform.Find("Muro invisible de puerta"))return;
            Vector3 p=transform.position;Bounds? box=null;float best=1.7f;var jambs=new System.Collections.Generic.List<Bounds>();
            foreach(var r in FindObjectsByType<MeshRenderer>())
            {
                if(r.name!="Túnel"&&r.name!="Hueco"&&r.name!="Jamba")continue;
                var b=r.bounds;float d=Vector3.Distance(b.ClosestPoint(p),p);
                if(r.name=="Jamba"){if(d<2.2f)jambs.Add(b);continue;}
                if(d<best){best=d;box=b;}
            }
            if(box==null&&jambs.Count>=2){var b=jambs[0];b.Encapsulate(jambs[1]);box=b;}
            if(box==null)return;
            var w=box.Value;var size=w.size;
            // Plano fino: el eje delgado (x o z) se engrosa a 0,3 m; la altura va desde el suelo de la puerta.
            if(size.x<size.z)size.x=Mathf.Max(.3f,Mathf.Min(size.x,.5f));else size.z=Mathf.Max(.3f,Mathf.Min(size.z,.5f));
            var go=new GameObject("Muro invisible de puerta");go.transform.SetParent(transform,false);go.transform.position=w.center;go.transform.rotation=Quaternion.identity;
            var col=go.AddComponent<BoxCollider>();var ls=go.transform.lossyScale;col.size=new Vector3(size.x/Mathf.Max(.001f,ls.x),Mathf.Max(size.y,2.6f)/Mathf.Max(.001f,ls.y),size.z/Mathf.Max(.001f,ls.z));
        }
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
            Afterglow.UI.AgAudio.Sfx("puerta");
            M01Expedition.Travel(destination,arrival,leaveExpedition,enterExpedition,fade);
        }
    }
}
