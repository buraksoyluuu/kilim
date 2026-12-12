using UnityEditor;

namespace Kilim.Editor
{
    /// <summary>
    /// Boyut (13.12): pakete gömülü müzikler (music_*) Vorbis %55 kaliteyle sıkıştırılır (önceden varsayılan %100).
    /// Kısa efektler (place, match …) ve görseller olduğu gibi kalır: oynanış ve görüntü değişmez.
    /// Sürüm numarası değişince Unity bu dosyaları yeniden içe aktarır.
    /// </summary>
    public sealed class SizeImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/audio/music_")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            s.compressionFormat = UnityEngine.AudioCompressionFormat.Vorbis;
            s.quality = 0.55f;
            ai.defaultSampleSettings = s;
        }
    }
}
