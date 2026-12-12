using UnityEditor;
using UnityEngine;

namespace Afterglow.EditorTools
{
    /// <summary>
    /// 30 nov: importación de los recursos de la interfaz y el audio aprobados (Resources/Audio, Resources/UI/Imagenes).
    /// Música en streaming (bucles de 2 min); efectos y sílabas comprimidos en memoria; imágenes de la interfaz sin
    /// compresión ni mipmaps, como en el prototipo.
    /// </summary>
    public sealed class AgUiImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings;
            bool music = assetPath.Contains("/Musica/");
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = music ? .7f : .8f; s.preloadAudioData = !music;
            a.defaultSampleSettings = s; a.loadInBackground = music;
        }
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/UI/Imagenes/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed; t.maxTextureSize = 2048; t.alphaIsTransparency = true; t.isReadable = true;
        }
        [MenuItem("Afterglow/Interfaz/Reimportar audio e imágenes de la interfaz")]
        public static void Reimport()
        {
            foreach (var folder in new[] { "Assets/Afterglow/Resources/Audio", "Assets/Afterglow/Resources/UI/Imagenes" })
                foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
                { var p = AssetDatabase.GUIDToAssetPath(guid); if (!AssetDatabase.IsValidFolder(p)) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); }
            Debug.Log("AgUiImport: reimportado");
        }
    }
}
