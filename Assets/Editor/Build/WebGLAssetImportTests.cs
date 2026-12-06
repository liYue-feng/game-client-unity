using NUnit.Framework;
using UnityEditor;

namespace Game.Editor.Build
{
    public sealed class WebGLAssetImportTests
    {
        [TestCase("Assets/Resources/UIKit/plates/plate-menu-v2.png", 2048, TextureImporterFormat.ASTC_6x6)]
        [TestCase("Assets/Resources/UIKit/buttons/btn-vermilion.png", 512, TextureImporterFormat.ASTC_5x5)]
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

        [TestCase("Assets/DeferredAssets/Sounds/bgm_battle.wav")]
        [TestCase("Assets/Resources/Sounds/ui_tap.wav")]
        public void AudioUsesMonoSourcesAndUnityWebGLAacTranslation(string path)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer, Is.Not.Null, path);
            // In 2022.3.62f2 the native platform setter rejects even AAC and
            // Unity translates the platform settings itself.
            var sample = importer.GetOverrideSampleSettings(BuildTargetGroup.WebGL);
            Assert.That(sample.compressionFormat, Is.EqualTo(UnityEngine.AudioCompressionFormat.AAC));
            Assert.That(importer.forceToMono, Is.True);
        }
    }
}
