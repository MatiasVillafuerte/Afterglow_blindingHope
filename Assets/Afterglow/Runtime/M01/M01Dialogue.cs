using System;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace Afterglow.M01
{
    [Serializable] public sealed class M01Line { public string id, speaker, text; }
    [Serializable] public sealed class M01Script { public M01Line[] lines; }

    public sealed class M01Dialogue : MonoBehaviour
    {
        public TextAsset script;
        public TMP_Text body, hint;
        public TMP_Text speakerLabel;
        public TMP_Text[] choiceLabels;
        public UnityEngine.UI.Image[] choiceBackgrounds;
        int page = 1;
        int PageEnd => body.textInfo.pageCount > 0 ? body.textInfo.pageInfo[Mathf.Min(page-1,body.textInfo.pageCount-1)].lastCharacterIndex + 1 : body.textInfo.characterCount;
        public CanvasGroup panel;
        public float charactersPerSecond = 40;
        bool conversationOpen,externalModal;
        int releasedFrame=-1;
        float modalTimeScale;
        public bool IsOpen => conversationOpen||externalModal||Time.frameCount<=releasedFrame;
        /// <summary>30 nov: hay una conversación (no un menú modal); la música se atenúa y se oyen murmullos.</summary>
        public bool InConversation => conversationOpen;
        /// <summary>30 nov: botón de opción elegido (para el bocadillo de la interfaz nueva), o −1.</summary>
        public int SelectedSlot { get; private set; } = -1;
        public bool AcquireModal()
        {
            if(IsOpen)return false;externalModal=true;modalTimeScale=Time.timeScale;Time.timeScale=0;return true;
        }
        public void ReleaseModal(){if(!externalModal)return;externalModal=false;Time.timeScale=modalTimeScale;requested=false;releasedFrame=Time.frameCount+1;}
        public string CurrentId { get; private set; }
        public int VisibleCharacters => body.maxVisibleCharacters;
        public int LineIndex { get; private set; }
        InputAction advance;
        InputAction previousChoice, nextChoice;
        string[] choices;
        int choiceIndex;
        bool requested;
        M01Script catalog;
        string[] ids;
        float visible, previousTimeScale;
        Action finished;
        /// <summary>Nombre del hablante de la línea visible, o null si no hay diálogo (E14: anima a quien habla).</summary>
        public string CurrentSpeaker => IsOpen && speakerLabel ? speakerLabel.text : null;
        public string LookupText(string id) => Array.Find(catalog.lines, line => line.id == id).text;
        /// <summary>30 nov: ¿existe la línea en el guion? (recordatorios de encargo opcionales).</summary>
        public bool HasLine(string id) { if (catalog == null && script) catalog = JsonUtility.FromJson<M01Script>(script.text); return catalog != null && Array.Exists(catalog.lines, line => line.id == id); }
        /// <summary>18 nov: quién dice la línea (para que la figura del minero sea del mismo tipo que habla).</summary>
        public string LookupSpeaker(string id) { if (catalog == null && script) catalog = JsonUtility.FromJson<M01Script>(script.text); var l = catalog != null ? Array.Find(catalog.lines, line => line.id == id) : null; return l != null ? l.speaker : null; }
        public void BeginChoice(string text, string[] options, Action<int> onChosen, string title = "Teléfono de minas")
        {
            if (IsOpen) return;
            BeginText(title, text, () => onChosen(choiceIndex));
            choices = options; choiceIndex = 0; UpdateChoiceHint();
        }
        void UpdateChoiceHint()
        {
            hint.text = "[ E ]  Confirmar     ↑ / ↓  Elegir";
            UpdateChoicePresentation();
        }
        void UpdateChoicePresentation()
        {
            bool hasChoices=choices!=null;
            // Con más opciones que botones, la lista se desplaza alrededor de la elegida (▲/▼ indican que hay más).
            int slots=choiceLabels!=null?choiceLabels.Length:0;
            int first=hasChoices&&choices.Length>slots?Mathf.Clamp(choiceIndex-slots/2,0,choices.Length-slots):0;
            SelectedSlot=hasChoices?choiceIndex-first:-1;
            if(choiceLabels!=null)for(int i=0;i<choiceLabels.Length;i++){
                int option=first+i;
                bool active=hasChoices&&option<choices.Length;choiceLabels[i].transform.parent.gameObject.SetActive(active);
                if(active){
                    string mark=i==0&&first>0?"▲ ":i==slots-1&&option<choices.Length-1?"▼ ":"";
                    choiceLabels[i].text=mark+choices[option];choiceBackgrounds[i].color=option==choiceIndex?new Color(1,.79f,.32f):new Color(.89f,.88f,.81f);
                }
            }
            body.rectTransform.offsetMax=new Vector2(hasChoices?-350:-34,-58);
            body.ForceMeshUpdate();
        }
        public void BeginResolved(string id, int missing)
        {
            BeginText("Altar del Tío", LookupText(id).Replace("{cantidad}", missing.ToString()));
            if (IsOpen) CurrentId = id; // conserva el identificador del guion (ALT.xx) para pruebas y registros
        }
        /// <summary>1 dic (diseñador): línea que se cierra sola a los «seconds» s, sin pulsar E (aviso de Platicio en el jefe).</summary>
        public void BeginTimed(string[] lineIds, float seconds, Action onFinished = null) { Begin(lineIds, onFinished); if (conversationOpen) autoCloseAt = Time.unscaledTime + seconds; }
        public bool Timed => conversationOpen && autoCloseAt > 0;
        float autoCloseAt;
        public void BeginText(string speaker, string text, Action onFinished = null)
        {
            if (IsOpen) return;
            var lines = new System.Collections.Generic.List<M01Line>(catalog.lines);
            string id = "UI." + Guid.NewGuid().ToString("N");
            lines.Add(new M01Line { id = id, speaker = speaker, text = text });
            catalog.lines = lines.ToArray(); Begin(new[] { id }, onFinished);
        }

        void Awake()
        {
            catalog = JsonUtility.FromJson<M01Script>(script.text);
            panel.alpha = 0;
            advance = new InputAction("Advance dialogue", InputActionType.Button, "<Keyboard>/e");
            advance.performed += _ => requested = true;
            advance.Enable();
            previousChoice = new InputAction("Previous option", InputActionType.Button, "<Keyboard>/upArrow");
            nextChoice = new InputAction("Next option", InputActionType.Button, "<Keyboard>/downArrow");
            previousChoice.AddBinding("<Keyboard>/w"); nextChoice.AddBinding("<Keyboard>/s"); // 23 nov: WASD
            previousChoice.performed += _ => { if (IsOpen && choices != null) { choiceIndex = (choiceIndex + choices.Length - 1) % choices.Length; UpdateChoiceHint(); } };
            nextChoice.performed += _ => { if (IsOpen && choices != null) { choiceIndex = (choiceIndex + 1) % choices.Length; UpdateChoiceHint(); } };
            previousChoice.Enable(); nextChoice.Enable();
        }
        public void Begin(string[] lineIds, Action onFinished = null)
        {
            if (IsOpen || lineIds == null || lineIds.Length == 0) return;
            foreach (var id in lineIds)
                if (Array.Find(catalog.lines, line => line.id == id) == null)
                    throw new ArgumentException("Unknown dialogue ID: " + id);
            ids = Expand(lineIds); finished = onFinished; LineIndex = 0; choices = null; autoCloseAt = 0;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0; conversationOpen = true; requested = false;
            panel.transform.SetAsLastSibling();
            panel.alpha = 1;
            ShowLine();
        }
        /// <summary>
        /// 11 nov: cada línea arrastra sus bocadillos de continuación «ID~2», «ID~3»... (los que el diseñador escribió de más en
        /// una escena; Tools/Documentacion/Guion_a_Juego.py), así las escenas muestran todos sin cambiar sus números.
        /// </summary>
        string[] Expand(string[] lineIds)
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var id in lineIds)
            {
                list.Add(id);
                for (int k = 2; k < 20; k++) { string c = id + "~" + k; if (Array.Find(catalog.lines, l => l.id == c) == null) break; if (!Array.Exists(lineIds, x => x == c)) list.Add(c); }
            }
            return list.ToArray();
        }

        /// <summary>«{npc}»: el minero que habla es el más cercano al jugador (su tipo: cansado, veterano o principiante).</summary>
        static string ResolveSpeaker(string speaker)
        {
            if (speaker != "{npc}") return speaker;
            var player = FindAnyObjectByType<AfterglowPlayer>(); if (!player) return "Minero";
            M01CharacterRig best = null; float bestD = 4.5f;
            foreach (var r in FindObjectsByType<M01CharacterRig>())
            {
                if (!r.isActiveAndEnabled || !r.displayName.StartsWith("Minero")) continue;
                float d = Vector3.Distance(r.transform.position, player.transform.position); if (d < bestD) { bestD = d; best = r; }
            }
            return best ? best.displayName : "Minero";
        }

        void ShowLine()
        {
            var line = Array.Find(catalog.lines, candidate => candidate.id == ids[LineIndex]);
            CurrentId = line.id;
            if(speakerLabel)speakerLabel.text=ResolveSpeaker(line.speaker);
            body.text = line.text;
            body.overflowMode=TextOverflowModes.Page;page=1;body.pageToDisplay=page;
            UpdateChoicePresentation();
            body.ForceMeshUpdate();
            body.maxVisibleCharacters = 0; visible = 0; shownSoFar = 0; since = 3; pauseUntil = 0;
            voice = Afterglow.UI.AgAudio.VoiceFor(speakerLabel ? speakerLabel.text : line.speaker);
            hint.text = "[ E ]  Completar";
        }
        // 30 nov (interfaz y audio aprobados): murmullos y pausas en la puntuación, como el prototipo. Una sílaba como
        // mínimo cada 3 letras y nunca a menos de 75 ms de la anterior; nada en espacios ni signos; tras una coma se espera
        // 4 letras y tras otro signo 9. Al acelerar el texto se oyen menos sílabas, no más.
        int shownSoFar, since = 3; float pauseUntil, lastVoice; string voice;
        float Cps => Afterglow.UI.AgRoot.Active ? Afterglow.UI.AgSettings.CharactersPerSecond : charactersPerSecond;
        int Reveal(int target)
        {
            int shown = shownSoFar; var info = body.textInfo;
            while (shown < target)
            {
                char ch = shown < info.characterCount ? info.characterInfo[shown].character : ' '; shown++; since++;
                if (".,;:!?¿¡…".IndexOf(ch) >= 0) { pauseUntil = Time.unscaledTime + (ch == ',' ? 4 : 9) / Cps; since = 2; visible = shown; break; }
                if (char.IsLetter(ch) && since >= 3 && Time.unscaledTime - lastVoice > .075f) { Afterglow.UI.AgAudio.Voice(voice); lastVoice = Time.unscaledTime; since = 0; }
            }
            shownSoFar = shown; return shown;
        }
        void Update()
        {
            if (!conversationOpen) { requested = false; return; }
            if (Time.unscaledTime >= pauseUntil) visible += Cps * Time.unscaledDeltaTime;
            int target = Mathf.Min((int)visible, PageEnd);
            body.maxVisibleCharacters = target > shownSoFar ? Reveal(target) : target;
            if(choices==null)hint.text=body.maxVisibleCharacters<PageEnd?"[ E ]  Completar":"[ E ]  Siguiente";
            if (autoCloseAt > 0)
            {
                hint.text = ""; requested = false;
                if (Time.unscaledTime < autoCloseAt) return;
                autoCloseAt = 0; conversationOpen = false; panel.alpha = 0; Time.timeScale = previousTimeScale;
                var timedCallback = finished; finished = null; timedCallback?.Invoke(); return;
            }
            if (!requested) return;
            requested = false;
            if (body.maxVisibleCharacters < PageEnd)
            {
                visible = PageEnd; shownSoFar = PageEnd; pauseUntil = 0;
                body.maxVisibleCharacters = PageEnd;
            }
            else if(page<body.textInfo.pageCount){page++;body.pageToDisplay=page;visible=body.textInfo.pageInfo[page-1].firstCharacterIndex;shownSoFar=(int)visible;body.maxVisibleCharacters=(int)visible;}
            else if (++LineIndex < ids.Length) ShowLine();
            else
            {
                conversationOpen = false; panel.alpha = 0; Time.timeScale = previousTimeScale;
                var callback = finished; finished = null; callback?.Invoke();
            }
        }
        void OnDestroy()
        {
            advance?.Dispose();
            previousChoice?.Dispose(); nextChoice?.Dispose();
            if (conversationOpen) Time.timeScale = previousTimeScale;
            ReleaseModal();
        }
    }
}
