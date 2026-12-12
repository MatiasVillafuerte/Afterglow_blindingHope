using UnityEngine;

namespace Afterglow
{
    /// <summary>
    /// 26 nov (diseñador: «tirones de cámara» en el .exe). El juego corría sin límite (VSync apagado, 150–280 fps) y, en el
    /// portátil del diseñador, Windows y el driver presentaban los fotogramas a ritmo irregular: congelones de 25–85 ms aunque la
    /// GPU tardara 1–2 ms y la CPU 3–5 ms por fotograma. Medido con la sonda M01FrameProbe a pantalla completa:
    /// sin límite o a 120 fps con VSync, 5–26 % de fotogramas irregulares; a 60 fps fijos, 0–0,4 %.
    /// Ritmo elegido: sincronía vertical con tantos refrescos por fotograma como hagan falta para quedar cerca de 60 fps
    /// (60 Hz → 1, 120 Hz → 2, 144 Hz → 2, 240 Hz → 4). Si la pantalla no informa su frecuencia, tope de 60 fps.
    /// </summary>
    public static class AfterglowFramePacing
    {
        public const float TargetFps = 60;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            double hz = Screen.currentResolution.refreshRateRatio.value;
            if (hz >= 50)
            {
                QualitySettings.vSyncCount = Mathf.Clamp(Mathf.RoundToInt((float)(hz / TargetFps)), 1, 4);
                Application.targetFrameRate = -1;
            }
            else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = (int)TargetFps; }
        }
    }
}
