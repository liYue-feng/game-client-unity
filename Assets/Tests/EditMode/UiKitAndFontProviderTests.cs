using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class UiKitAndFontProviderTests
    {
        [Test]
        public void CalligraphyFontsAndLicenses_ExistAndLoadFromResources()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Assert.That(File.Exists(Path.Combine(projectRoot, "Assets", "Fonts", "Calligraphy", "ZhiMangXing-OFL.txt")), Is.True);
            Assert.That(File.Exists(Path.Combine(projectRoot, "Assets", "Fonts", "Calligraphy", "MaShanZheng-OFL.txt")), Is.True);
            Assert.That(File.Exists(Path.Combine(projectRoot, "Assets", "Resources", "Fonts", "Calligraphy", "ZhiMangXing-Regular.ttf")), Is.True);
            Assert.That(File.Exists(Path.Combine(projectRoot, "Assets", "Resources", "Fonts", "Calligraphy", "MaShanZheng-Regular.ttf")), Is.True);

            var heroFont = Resources.Load<Font>("Fonts/Calligraphy/ZhiMangXing-Regular");
            var calliFont = Resources.Load<Font>("Fonts/Calligraphy/MaShanZheng-Regular");
            var serifRegular = Resources.Load<Font>("Fonts/SourceHanSerif/SourceHanSerifCN-Regular");
            var serifBold = Resources.Load<Font>("Fonts/SourceHanSerif/SourceHanSerifCN-Bold");

            Assert.That(heroFont, Is.Not.Null);
            Assert.That(calliFont, Is.Not.Null);
            Assert.That(serifRegular, Is.Not.Null);
            Assert.That(serifBold, Is.Not.Null);

            Assert.That(heroFont.HasCharacter('剑'), Is.True);
            Assert.That(heroFont.HasCharacter('胜'), Is.True);
            Assert.That(calliFont.HasCharacter('开'), Is.True);
            Assert.That(calliFont.HasCharacter('战'), Is.True);
            Assert.That(serifRegular.HasCharacter('·'), Is.True);
        }

        [Test]
        public void CombatUiFontProvider_ResolvesThreeFontHierarchyAndPunctuationFallback()
        {
            var providerType = FindRuntimeType("CombatUiFontProvider");
            var roleEnum = FindRuntimeType("UiFontRole");
            var getFontByRole = providerType.GetMethod("GetFont", BindingFlags.Static | BindingFlags.Public, null, new[] { roleEnum }, null);
            var hasAllChars = providerType.GetMethod("HasAllCharacters", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(Font), typeof(string) }, null);

            Assert.That(getFontByRole, Is.Not.Null);
            Assert.That(hasAllChars, Is.Not.Null);

            var heroFont = getFontByRole.Invoke(null, new[] { Enum.Parse(roleEnum, "HeroTitle") }) as Font;
            var calliFont = getFontByRole.Invoke(null, new[] { Enum.Parse(roleEnum, "Calligraphy") }) as Font;
            var bodyFont = getFontByRole.Invoke(null, new[] { Enum.Parse(roleEnum, "Body") }) as Font;
            var boldFont = getFontByRole.Invoke(null, new[] { Enum.Parse(roleEnum, "BodyBold") }) as Font;

            Assert.That(heroFont?.name, Is.EqualTo("ZhiMangXing-Regular"));
            Assert.That(calliFont?.name, Is.EqualTo("MaShanZheng-Regular"));
            Assert.That(bodyFont?.name, Is.EqualTo("SourceHanSerifCN-Regular"));
            Assert.That(boldFont?.name, Is.EqualTo("SourceHanSerifCN-Bold"));

            Assert.That((bool)hasAllChars.Invoke(null, new object[] { heroFont, "剑" }), Is.True);
            Assert.That((bool)hasAllChars.Invoke(null, new object[] { calliFont, "开始战斗" }), Is.True);
            Assert.That((bool)hasAllChars.Invoke(null, new object[] { boldFont, "第一章 · 墨林" }), Is.True);
        }

        [Test]
        public void UiKitSprites_LoadAsBilinearNoMipmapSprites()
        {
            var requiredPaths = new[]
            {
                "UIKit/buttons/btn-vermilion",
                "UIKit/buttons/btn-ink-a",
                "UIKit/buttons/btn-sub-a",
                "UIKit/buttons/btn-press",
                "UIKit/bars/bar-track",
                "UIKit/bars/bar-hp",
                "UIKit/bars/bar-qi",
                "UIKit/bars/bar-exp",
                "UIKit/frames/frame-title",
                "UIKit/frames/frame-wave",
                "UIKit/hud/avatar-frame",
                "UIKit/nav/select-glow",
                "UIKit/panels/panel-torn",
                "UIKit/panels/panel-mounted",
                "UIKit/panels/scroll-h",
                "UIKit/panels/scroll-v",
                "UIKit/seals/seal-square",
                "UIKit/seals/seal-round",
                "UIKit/seals/seal-oval",
                "UIKit/hud/joy-base",
                "UIKit/hud/joy-knob",
                "UIKit/hud/player-avatar",
                "UIKit/hud/hero-victory",
                "UIKit/hud/hero-standing",
                "UIKit/nav/back-stroke",
                "UIKit/nav/lock-seal",
                "UIKit/backgrounds/bg1-far",
                "UIKit/backgrounds/bg1-mid",
                "UIKit/backgrounds/bg1-near",
                "UIKit/maps/map1",
                "UIKit/maps/map2",
                "UIKit/maps/vignettes/vig1-1",
                "UIKit/maps/vignettes/vig2-5",
                "UIKit/plates/plate-menu-v2",
                "UIKit/plates/plate-levels",
                "UIKit/plates/plate-victory",
                "UIKit/plates/plate-defeat",
                "Sprites/UI/MainMenu_KeyArt"
            };

            foreach (var path in requiredPaths)
            {
                var sprite = Resources.Load<Sprite>(path);
                var deferred = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/DeferredAssets/{path}.png");
                Assert.That(sprite == null || deferred == null, Is.True, $"Duplicate first-pack sprite '{path}'.");
                sprite = sprite != null ? sprite : deferred;
                Assert.That(sprite, Is.Not.Null, $"UIKit sprite '{path}' must load as Sprite.");
                Assert.That(sprite.texture, Is.Not.Null, $"UIKit sprite '{path}' texture is null.");
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Bilinear),
                    $"UIKit sprite '{path}' must use Bilinear filtering (Art Direction §9).");
                Assert.That(sprite.texture.mipmapCount, Is.EqualTo(1),
                    $"UIKit sprite '{path}' must disable mipmaps (Art Direction §9).");
            }
        }

        private static Type FindRuntimeType(string typeName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Runtime type '{typeName}' not found.");
            return type;
        }
    }
}
