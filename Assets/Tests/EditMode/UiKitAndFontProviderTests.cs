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


            Assert.That(heroFont, Is.Not.Null);
            Assert.That(calliFont, Is.Not.Null);


            Assert.That(heroFont.HasCharacter('剑'), Is.True);
            Assert.That(heroFont.HasCharacter('胜'), Is.True);
            Assert.That(calliFont.HasCharacter('开'), Is.True);
            Assert.That(calliFont.HasCharacter('战'), Is.True);
            Assert.That(calliFont.HasCharacter('·'), Is.True);
        }

        [Test]
        public void CombatUiFontProvider_ResolvesBrushRolesAndPunctuation()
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
            Assert.That(bodyFont, Is.SameAs(calliFont));
            Assert.That(boldFont, Is.SameAs(calliFont));

            Assert.That((bool)hasAllChars.Invoke(null, new object[] { heroFont, "剑" }), Is.True);
            Assert.That((bool)hasAllChars.Invoke(null, new object[] { calliFont, "开始战斗" }), Is.True);
            Assert.That((bool)hasAllChars.Invoke(null, new object[] { boldFont, "第一章 · 墨林" }), Is.True);
        }

        [Test]
        public void MaShanZhengSubsetCoversCommonListAndProjectText()
        {
            var font = Resources.Load<Font>("Fonts/Calligraphy/MaShanZheng-Regular");
            Assert.That(font, Is.Not.Null);
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "..", "tools", "fonts", "tghz-2013-level-1.txt"));
            var common = table.Where(ch => !char.IsWhiteSpace(ch)).Distinct().ToArray();
            Assert.That(common, Has.Length.EqualTo(3500));

            var literals = new System.Text.RegularExpressions.Regex(
                @"//[^\x0D\x0A]*|/\*[\s\S]*?\*/|@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'",
                System.Text.RegularExpressions.RegexOptions.Compiled);
            var escapes = new System.Text.RegularExpressions.Regex(@"(?<!\\)\\(?:u([0-9a-fA-F]{4})|U([0-9a-fA-F]{8}))");
            var extensions = new[] { ".cs", ".asset", ".unity", ".prefab", ".csv", ".tsv", ".json", ".yaml", ".yml", ".txt" };
            var required = new System.Collections.Generic.HashSet<int>(common.Select(ch => (int)ch));
            required.UnionWith(Enumerable.Range(32, 95));
            foreach (var file in Directory.EnumerateFiles(Application.dataPath, "*", SearchOption.AllDirectories))
            {
                var relative = file.Substring(Application.dataPath.Length + 1).Replace('\\', '/');
                if (relative.Contains("/Fonts/") || relative.StartsWith("Fonts/", StringComparison.Ordinal)
                    || relative.StartsWith("Plugins/", StringComparison.Ordinal)) continue;
                var extension = Path.GetExtension(file);
                if (!extensions.Contains(extension)) continue;
                var source = File.ReadAllText(file);
                var text = extension == ".cs"
                    ? string.Concat(literals.Matches(source).Cast<System.Text.RegularExpressions.Match>()
                        .Select(m => m.Value).Where(value => !value.StartsWith("/", StringComparison.Ordinal)))
                    : source;
                text = escapes.Replace(text, m =>
                {
                    var code = Convert.ToInt32(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, 16);
                    return code >= 0x20 && code <= 0x10ffff && !(code >= 0xd800 && code <= 0xdfff)
                        ? char.ConvertFromUtf32(code) : m.Value;
                });
                for (int i = 0; i < text.Length; i++)
                {
                    if (char.IsSurrogatePair(text, i)) required.Add(char.ConvertToUtf32(text, i++));
                    else if (text[i] > 127 && !char.IsWhiteSpace(text[i]) && !char.IsControl(text[i])
                        && !char.IsSurrogate(text[i]) && text[i] != '\ufeff') required.Add(text[i]);
                }
            }
            // Font.HasCharacter 可命中系统回退；这里查随包 TTF 的 Unicode cmap，不依赖编辑器所在系统。
            var cmap = ReadSubsetCmap(File.ReadAllBytes(UnityEditor.AssetDatabase.GetAssetPath(font)));
            var missing = required.OrderBy(ch => ch).Where(ch => !cmap.Contains(ch))
                .Select(ch => $"{char.ConvertFromUtf32(ch)} (U+{ch:X4})").ToArray();
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        private static System.Collections.Generic.HashSet<int> ReadSubsetCmap(byte[] bytes)
        {
            int U16(int offset) => (bytes[offset] << 8) | bytes[offset + 1];
            int U32(int offset) => (U16(offset) << 16) | U16(offset + 2);
            var cmap = Enumerable.Range(0, U16(4)).Select(i => 12 + i * 16)
                .Single(i => U32(i) == 0x636d6170);
            var offset = U32(cmap + 8);
            var covered = new System.Collections.Generic.HashSet<int>();
            for (var i = 0; i < U16(offset + 2); i++)
            {
                int record = offset + 4 + i * 8;
                var encoding = U16(record + 2);
                if (U16(record) != 0 && (U16(record) != 3 || (encoding != 1 && encoding != 10))) continue;
                var table = offset + U32(record + 4);
                if (U16(table) == 12)
                {
                    int count = U32(table + 12);
                    for (int group = table + 16; group < table + 16 + count * 12; group += 12)
                    {
                        int first = U32(group);
                        int glyph = U32(group + 8);
                        for (int point = first; point <= U32(group + 4); point++)
                            if (glyph + point - first != 0) covered.Add(point);
                    }
                    continue;
                }
                if (U16(table) != 4) continue;
                int segments = U16(table + 6) / 2;
                int ends = table + 14;
                int starts = ends + segments * 2 + 2;
                int deltas = starts + segments * 2;
                int ranges = deltas + segments * 2;
                for (int j = 0; j < segments * 2; j += 2)
                {
                    int start = U16(starts + j);
                    int range = U16(ranges + j);
                    int delta = U16(deltas + j);
                    for (int point = start; point <= U16(ends + j) && point < 0xffff; point++)
                    {
                        int glyph = range == 0 ? point : U16(ranges + j + range + (point - start) * 2);
                        if ((range == 0 || glyph != 0) && ((glyph + delta) & 0xffff) != 0)
                            covered.Add(point);
                    }
                }
            }
            return covered;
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
                "UIKit/backgrounds/bg2-far",
                "UIKit/maps/map1",
                "UIKit/maps/map2",
                "UIKit/maps/vignettes/vig1-1",
                "UIKit/maps/vignettes/vig1-5",
                "UIKit/maps/vignettes/vig2-5",
                "UIKit/plates/plate-menu-v2",
                "UIKit/plates/plate-levels",
                "UIKit/plates/plate-victory",
                "UIKit/plates/plate-defeat"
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

        [Test]
        public void DeferredChapterOneMapAndUiBackdrop_MappedAndExcludedFromFirstPack()
        {
            var deferredType = FindRuntimeType("DeferredGameAssets");
            var groupFor = deferredType.GetMethod("GroupFor", BindingFlags.Static | BindingFlags.Public);
            Assert.That(groupFor, Is.Not.Null);

            var ch1Keys = new[]
            {
                "UIKit/plates/plate-levels",
                "UIKit/maps/map1",
                "UIKit/maps/vignettes/vig1-1",
                "UIKit/maps/vignettes/vig1-2",
                "UIKit/maps/vignettes/vig1-3",
                "UIKit/maps/vignettes/vig1-4",
                "UIKit/maps/vignettes/vig1-5",
            };

            foreach (var key in ch1Keys)
            {
                Assert.That(groupFor.Invoke(null, new object[] { key }), Is.EqualTo("chapter-one-map"), key);
                Assert.That(Resources.Load<Sprite>(key), Is.Null, $"'{key}' must not remain in Resources.");
                Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/DeferredAssets/{key}.png"),
                    Is.Not.Null, $"'{key}' must exist under Assets/DeferredAssets.");
            }

            Assert.That(groupFor.Invoke(null, new object[] { "UIKit/backgrounds/bg1-far" }), Is.EqualTo("ui-backdrop"));
            Assert.That(Resources.Load<Sprite>("UIKit/backgrounds/bg1-far"), Is.Null);
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DeferredAssets/UIKit/backgrounds/bg1-far.png"), Is.Not.Null);
            Assert.That(groupFor.Invoke(null, new object[] { "UIKit/panels/scroll-h" }), Is.EqualTo("chapter-two-map"));
            Assert.That(Resources.Load<Sprite>("UIKit/panels/scroll-h"), Is.Null);
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DeferredAssets/UIKit/panels/scroll-h.png"), Is.Not.Null);
            Assert.That(groupFor.Invoke(null, new object[] { "UIKit/panels/panel-torn" }), Is.EqualTo("battle-ui"));
            Assert.That(Resources.Load<Sprite>("UIKit/panels/panel-torn"), Is.Null);
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/DeferredAssets/UIKit/panels/panel-torn.png"), Is.Not.Null);
            Assert.That(groupFor.Invoke(null, new object[] { "Sounds/gentle_wind" }), Is.EqualTo("battle-sfx"));
            Assert.That(Resources.Load<AudioClip>("Sounds/gentle_wind"), Is.Null);
            Assert.That(Resources.Load<Sprite>("Sprites/UI/MainMenu_KeyArt"), Is.Null);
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
