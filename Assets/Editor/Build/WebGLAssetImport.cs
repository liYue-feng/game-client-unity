using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    // Leave the Standalone target unchanged. ASTC preserves the ink art's alpha
    // in the WebGL mobile build; use smaller blocks for full-screen and UI art.
    public sealed class WebGLAssetImport : AssetPostprocessor
    {
        public override uint GetVersion() => 3;
        public override int GetPostprocessOrder() => 100;

        internal static bool IsRuntimePath(string path) =>
            path.StartsWith("Assets/Resources/", StringComparison.Ordinal) ||
            path.StartsWith("Assets/DeferredAssets/", StringComparison.Ordinal) ||
            path.StartsWith("Assets/Art/InkVfx/", StringComparison.Ordinal);

        internal static TextureImporterPlatformSettings SpriteSettings(TextureImporterPlatformSettings settings,
            string path, int sourceWidth, int sourceHeight, int defaultMax)
        {
            var longEdge = Math.Max(sourceWidth, sourceHeight);
            // Never downsample a source already below 1:1. The only active
            // full-screen source above 1920 is the 16:9 defeat plate (2560x1440).
            var limit = path.EndsWith("/plate-defeat.png", StringComparison.Ordinal) ? 2048 : defaultMax;
            settings.name = "WebGL";
            settings.overridden = true;
            settings.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Math.Min(longEdge, limit)), 32, 8192);
            settings.format = path.Contains("/BattleAnimation/") || path.Contains("/CombatArt/")
                ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5;
            settings.compressionQuality = 100;
            settings.crunchedCompression = false;
            return settings;
        }

        private void OnPreprocessTexture()
        {
            if (!IsRuntimePath(assetPath) || !(assetImporter is TextureImporter importer)
                || importer.textureType != TextureImporterType.Sprite) return;

            // GetSourceTextureWidthAndHeight is not available during pre-import.
            int width = importer.maxTextureSize, height = width;
            if (assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                using (var stream = File.OpenRead(assetPath))
                using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length >= 24)
                    {
                        stream.Position = 16;
                        width = ReadPngInt(reader);
                        height = ReadPngInt(reader);
                    }
                }
            }
            importer.SetPlatformTextureSettings(SpriteSettings(importer.GetPlatformTextureSettings("WebGL"),
                assetPath, width, height, importer.maxTextureSize));
        }

        private static int ReadPngInt(BinaryReader reader) =>
            (reader.ReadByte() << 24) | (reader.ReadByte() << 16) | (reader.ReadByte() << 8) | reader.ReadByte();

        internal static AudioImporterSampleSettings AudioSettings(AudioImporterSampleSettings settings, bool music)
        {
            // Unity 2022 WebGL AudioImporter only accepts AAC; retain Vorbis
            // in the default settings for the non-WebGL targets.
            settings.compressionFormat = AudioCompressionFormat.AAC;
            settings.quality = music ? 0.30f : 0.45f;
            // Streaming is not supported by Unity's browser AudioSource path.
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            return settings;
        }

        private void OnPreprocessAudio()
        {
            if (!IsRuntimePath(assetPath) || !assetPath.Contains("/Sounds/") || !(assetImporter is AudioImporter importer)) return;
            bool music = System.IO.Path.GetFileName(assetPath).StartsWith("bgm_", StringComparison.Ordinal);
            if (!music) importer.forceToMono = true;
            importer.SetOverrideSampleSettings(BuildTargetGroup.WebGL, AudioSettings(importer.defaultSampleSettings, music));
        }
    }
}
