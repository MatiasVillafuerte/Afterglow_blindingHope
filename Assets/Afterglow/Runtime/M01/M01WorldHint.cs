using TMPro;
using UnityEngine;
namespace Afterglow.M01
{
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class M01WorldHint:MonoBehaviour
    {
        TextMeshPro label;Camera view;AfterglowPlayer player;
        void Start(){label=GetComponent<TextMeshPro>();view=Camera.main;player=FindAnyObjectByType<AfterglowPlayer>();}
        void LateUpdate()
        {
            if(!view||!player)return;
            var delta=transform.position-player.transform.position;delta.y=0;
            var screen=view.WorldToViewportPoint(transform.position);
            // 13 nov: el diseñador quitó los textos sobre puertas, personajes y objetos (M01WorldLabels).
            label.enabled=false;
            transform.localScale=Vector3.one*Mathf.Clamp(screen.z/12,.25f,1.1f);
        }
    }
    /// <summary>
    /// 13 nov: sin carteles flotantes. Al cargar una escena se ocultan los textos 3D del escenario (nombres de puertas,
    /// personajes, palancas, «[E]»). Los números de daño se crean después, durante el juego, y no se tocan.
    /// </summary>
    public static class M01WorldLabels
    {
        public static int Hidden { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded; UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded; Hide(); }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Hide();
        public static void Hide()
        {
            Hidden = 0;
            foreach (var t in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            { if (t.GetComponentInParent<Canvas>()) continue; t.enabled = false; Hidden++; }
        }
    }
}
