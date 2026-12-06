using NUnit.Framework;
using UnityEditor;

namespace Game.Editor.Build
{
    public sealed class WebGLAssetImportTests
    {
        [TestCase("Assets/Resources/UIKit/plates/plate-menu-v2.png", 2048, TextureImporterFormat.ASTC_5x5)]
        [TestCase("Assets/DeferredAssets/BattleAnimation/Player/Idle/01.png", 1024, TextureImporterFormat.ASTC_6x6)]
        [TestCase("Assets/DeferredAssets/UIKit/hud/player-avatar.png", 256, TextureImporterFormat.ASTC_5x5)]
        public void SpritesHaveExplicitWebGLSettings(string path, int maxSize, TextureImporterFormat format)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer, Is.Not.Null, path);
            var settings = importer.GetPlatformTextureSettings("WebGL");
            // Postprocessors set platform overrides on import; the active texture is only
            // WebGL-compressed when Unity has imported with the WebGL build target.
            Assert.That(settings.overridden, Is.True);
            Assert.That(settings.maxTextureSize, Is.EqualTo(maxSize));
            Assert.That(settings.format, Is.EqualTo(format));
        }

        [TestCase("Assets/DeferredAssets/Sounds/bgm_battle.wav", 0.30f)]
        [TestCase("Assets/Resources/Sounds/ui_tap.wav", 0.45f)]
        public void AudioHasWebGLAacOverride(string path, float quality)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer, Is.Not.Null, path);
            Assert.That(importer.ContainsSampleSettingsOverride("WebGL"), Is.True);
            var sample = importer.GetOverrideSampleSettings("WebGL");
            Assert.That(sample.compressionFormat, Is.EqualTo(UnityEngine.AudioCompressionFormat.AAC));
            Assert.That(sample.quality, Is.EqualTo(quality).Within(0.001f));
            if (quality == 0.45f) Assert.That(importer.forceToMono, Is.True);
        }
    }
}
