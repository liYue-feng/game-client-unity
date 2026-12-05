using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class CombatUiFontProviderTests
    {
        [TearDown]
        public void TearDown()
        {
            CombatUiFontProvider.ClearCache();
        }

        [Test]
        public void GetFonts_LoadSubsettedSourceHanSerifRegularAndBold()
        {
            var regular = CombatUiFontProvider.GetRegularFont();
            var bold = CombatUiFontProvider.GetTitleFont();

            Assert.That(regular, Is.Not.Null, "Regular Source Han Serif CN font must load from Resources.");
            Assert.That(bold, Is.Not.Null, "Bold Source Han Serif CN font must load from Resources.");
            Assert.That(regular.name, Is.EqualTo("SourceHanSerifCN-Regular"));
            Assert.That(bold.name, Is.EqualTo("SourceHanSerifCN-Bold"));
            Assert.That(regular, Is.Not.SameAs(bold));

            var builtin = Resources.GetBuiltinResource<Font>(CombatUiFontProvider.LegacyFallbackResourcePath);
            Assert.That(regular, Is.Not.SameAs(builtin));
            Assert.That(bold, Is.Not.SameAs(builtin));
        }

        [Test]
        public void SubsetFonts_CoverCoreChinesePunctuationAsciiAndProjectExtraGlyphs()
        {
            var regular = CombatUiFontProvider.GetRegularFont();
            var bold = CombatUiFontProvider.GetTitleFont();
            Assert.That(regular, Is.Not.Null);
            Assert.That(bold, Is.Not.Null);

            const string requiredGlyphs =
                "胜利落败剑气弹反破设置排行榜开始战斗离线游玩游侠水墨武侠行于无尽" +
                "阶段波次存活连击血量升级选择强化行囊暂停继续游戏返回主菜单" +
                "渲筝罡茗阈" +
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
                "，。！？；：“”‘’（）【】《》—…·、：+-/:%.";

            foreach (var glyph in requiredGlyphs)
            {
                Assert.That(
                    regular.HasCharacter(glyph),
                    Is.True,
                    $"Regular font missing glyph '{glyph}' (U+{(int)glyph:X4}).");
                Assert.That(
                    bold.HasCharacter(glyph),
                    Is.True,
                    $"Bold font missing glyph '{glyph}' (U+{(int)glyph:X4}).");
            }
        }

        [Test]
        public void ResolveFont_FallsBackFromBoldToRegularToLegacyBuiltin()
        {
            var regular = CombatUiFontProvider.GetRegularFont();
            var bold = CombatUiFontProvider.GetTitleFont();
            var builtin = Resources.GetBuiltinResource<Font>(CombatUiFontProvider.LegacyFallbackResourcePath);

            Assert.That(
                CombatUiFontProvider.ResolveFont(
                    UiFontWeight.Bold,
                    path => path == CombatUiFontProvider.BoldResourcePath ? bold : regular,
                    _ => builtin),
                Is.SameAs(bold));

            Assert.That(
                CombatUiFontProvider.ResolveFont(
                    UiFontWeight.Bold,
                    path => path == CombatUiFontProvider.RegularResourcePath ? regular : null,
                    _ => builtin),
                Is.SameAs(regular));

            Assert.That(
                CombatUiFontProvider.ResolveFont(
                    UiFontWeight.Regular,
                    _ => null,
                    path => path == CombatUiFontProvider.LegacyFallbackResourcePath ? builtin : null),
                Is.SameAs(builtin));

            Assert.That(
                CombatUiFontProvider.ResolveFont(
                    UiFontWeight.Bold,
                    _ => null,
                    path => path == CombatUiFontProvider.LegacyFallbackResourcePath ? builtin : null),
                Is.SameAs(builtin));
        }

        [Test]
        public void Apply_AssignsTrueBoldWithoutFauxBoldAndSyncsTextMeshMaterial()
        {
            var uiGo = new GameObject("[FontApplyTextProbe]");
            var meshGo = new GameObject("[FontApplyTextMeshProbe]");
            try
            {
                var text = uiGo.AddComponent<Text>();
                var assignedBold = CombatUiFontProvider.Apply(text, UiFontWeight.Bold, FontStyle.Bold);
                Assert.That(text.font, Is.SameAs(assignedBold));
                Assert.That(text.font.name, Is.EqualTo("SourceHanSerifCN-Bold"));
                Assert.That(text.fontStyle, Is.EqualTo(FontStyle.Normal),
                    "True Bold OTF must not stack Unity faux Bold on top.");

                var assignedRegular = CombatUiFontProvider.ApplyWithStyle(text, FontStyle.Normal);
                Assert.That(text.font, Is.SameAs(assignedRegular));
                Assert.That(text.font.name, Is.EqualTo("SourceHanSerifCN-Regular"));
                Assert.That(text.fontStyle, Is.EqualTo(FontStyle.Normal));

                var textMesh = meshGo.AddComponent<TextMesh>();
                var meshFont = CombatUiFontProvider.Apply(textMesh, UiFontWeight.Bold);
                Assert.That(textMesh.font, Is.SameAs(meshFont));
                Assert.That(
                    meshGo.GetComponent<MeshRenderer>().sharedMaterial,
                    Is.SameAs(meshFont.material),
                    "TextMesh renderer material must sync with the assigned font material.");
            }
            finally
            {
                Object.DestroyImmediate(uiGo);
                Object.DestroyImmediate(meshGo);
            }
        }

        [Test]
        public void OfficialLicenseAndProvenanceDocumentation_AreCommitted()
        {
            Assert.That(File.Exists("Assets/Fonts/SourceHanSerif/LICENSE.txt"), Is.True);
            Assert.That(File.Exists("Assets/Fonts/SourceHanSerif/README.md"), Is.True);
            Assert.That(File.Exists("Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Regular.otf"), Is.True);
            Assert.That(File.Exists("Assets/Resources/Fonts/SourceHanSerif/SourceHanSerifCN-Bold.otf"), Is.True);

            var licenseText = File.ReadAllText("Assets/Fonts/SourceHanSerif/LICENSE.txt");
            Assert.That(licenseText, Does.Contain("SIL OPEN FONT LICENSE Version 1.1"));
        }
    }
}
