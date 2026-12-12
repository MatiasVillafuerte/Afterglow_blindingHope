using UnityEditor;

namespace Afterglow.EditorTools
{
    /// <summary>
    /// 2 dic 2026: importación de las piezas de parallax (Resources/Parallax). Se dibujan a escala fija frente a la cámara, así
    /// que van sin mipmaps, con alfa, recortadas en los bordes y con compresión de buena calidad. Tamaño máximo 8192 (algunas
    /// tiras del viaje superan 4096 px).
    /// </summary>
    public sealed class AgParallaxImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Parallax/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.mipmapEnabled = false; t.alphaIsTransparency = true; t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.wrapMode = UnityEngine.TextureWrapMode.Clamp; t.filterMode = UnityEngine.FilterMode.Bilinear; t.npotScale = TextureImporterNPOTScale.None;
            t.maxTextureSize = 8192; t.textureCompression = TextureImporterCompression.CompressedHQ; t.isReadable = false;
        }
    }
}
