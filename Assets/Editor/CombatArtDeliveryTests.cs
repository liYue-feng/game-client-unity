using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class CombatArtDeliveryTests
    {
        [Test]
        public void AllCharacterAndEnemyFrameSheets_LoadWithExpectedFrameCountsAndPpu()
        {
            // 玩家和四名敌人的动作条都已换成 4 倍帧，PPU 256。
            var expectedSheets = new (string Path, int Frames, int CellSize, float Ppu)[]
            {
                ("CombatArt/Player/Idle", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Run", 6, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Attack", 6, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/HeavyAttack", 6, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Dash", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Hurt", 2, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Die", 6, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/Parry", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Player/ParrySuccess", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Grunt/Idle", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Grunt/Walk", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Grunt/Attack", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Grunt/Hurt", 2, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Grunt/Die", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Archer/Idle", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Archer/Attack", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Archer/Hurt", 2, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Archer/Die", 4, CombatArtMetrics.NormalCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Elite/Idle", 4, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Elite/Attack", 4, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Elite/Hurt", 2, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Elite/Die", 4, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Boss/Idle", 4, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Boss/Attack", 6, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Boss/Hurt", 2, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
                ("CombatArt/Enemies/Boss/Die", 6, CombatArtMetrics.LargeCell, CombatArtMetrics.PixelsPerUnit),
            };

            foreach (var spec in expectedSheets)
            {
                var frames = AssetDatabase.LoadAllAssetsAtPath($"Assets/ArchiveArt/{spec.Path}.png")
                    .OfType<Sprite>()
                    .ToArray();
                Assert.That(frames, Is.Not.Null, $"Missing archived sprite sheet: {spec.Path}");
                Assert.That(frames.Length, Is.EqualTo(spec.Frames), $"Unexpected frame count for {spec.Path}");
                foreach (var frame in frames)
                {
                    Assert.That(frame.pixelsPerUnit, Is.EqualTo(spec.Ppu).Within(0.01f), spec.Path);
                    Assert.That(frame.rect.width, Is.EqualTo(spec.CellSize).Within(0.01f), spec.Path);
                    Assert.That(frame.rect.height, Is.EqualTo(spec.CellSize).Within(0.01f), spec.Path);
                }
            }
        }

        [Test]
        public void AllPrefabsAndDatabasesAndLobbyScene_ExistAndLoad()
        {
            var prefabPaths = new[]
            {
                "Prefabs/Player",
                "Prefabs/Enemies/Enemy_Grunt",
                "Prefabs/Enemies/Enemy_Archer",
                "Prefabs/Enemies/Enemy_Elite",
                "Prefabs/Enemies/Enemy_Boss",
                "Prefabs/Items/ExpCrystal",
                "Prefabs/Weapons/InkBolt",
                "Prefabs/Weapons/InkSwirl",
                "Prefabs/Weapons/InkStrike",
                "Prefabs/Weapons/InkSlash",
                "Prefabs/UI/DamageNumber",
                "Prefabs/UI/BattleHUD",
            };

            foreach (var path in prefabPaths)
            {
                var prefab = Resources.Load<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, $"Missing prefab at Resources/{path}");
            }

            var styleDb = Resources.Load<StyleDatabaseAsset>("Data/StyleDatabase");
            Assert.That(styleDb, Is.Not.Null);
            Assert.That(styleDb.styles.Count, Is.EqualTo(5));

            var enemyDb = Resources.Load<EnemyDatabaseAsset>("Data/EnemyDatabase");
            Assert.That(enemyDb, Is.Not.Null);
            Assert.That(enemyDb.enemies.Count, Is.EqualTo(4));

            var itemDb = Resources.Load<Game.Data.ItemDatabaseAsset>("Data/ItemDatabase");
            Assert.That(itemDb, Is.Not.Null);
            Assert.That(itemDb.items.Count, Is.GreaterThanOrEqualTo(30));

            Assert.That(File.Exists("Assets/Scenes/LobbyScene.unity"), Is.True);
        }

        [Test]
        public void GruntAnimator_UsesAllFiveBattleAnimationClips()
        {
            var grunt = new GameObject("[AnimTestGrunt]");
            try
            {
                // 带上碰撞体，让运行时确实重建脚底 Pivot；比较纹理而非重建后的 Sprite 实例。
                grunt.AddComponent<BoxCollider2D>();
                grunt.AddComponent<Grunt>();
                var animator = grunt.AddComponent<CombatSpriteFrameAnimator>();
                animator.ConfigureForEnemy("grunt");
                Assert.That(animator.LoadedClipCount, Is.EqualTo(5));

                var clips = (Dictionary<string, Sprite[]>)typeof(CombatSpriteFrameAnimator)
                    .GetField("_clips", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(animator);
                foreach (var (action, count) in new[] { ("Idle", 4), ("Walk", 4), ("Attack", 4), ("Hurt", 2), ("Die", 4) })
                {
                    Assert.That(clips[action], Has.Length.EqualTo(count), action);
                    for (int i = 0; i < count; i++)
                    {
                        var path = $"BattleAnimation/Enemies/Grunt/{action}/{i:00}";
                        Assert.That(Resources.Load<Sprite>(path), Is.Null, "Must not be in the first resource pack");
                        var imported = DeferredGameAssets.Load<Sprite>(path);
                        Assert.That(imported, Is.Not.Null, path);
                        Assert.That(clips[action][i].texture, Is.SameAs(imported.texture), path);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(grunt);
            }
        }

        [Test]
        public void CombatSpriteFrameAnimator_LoadsAllClipsForPlayerAndEnemies()
        {
            var playerGo = new GameObject("[AnimTestPlayer]");
            var bossGo = new GameObject("[AnimTestBoss]");
            try
            {
                playerGo.AddComponent<SpriteRenderer>();
                playerGo.AddComponent<PlayerStateMachine>();
                var pAnim = playerGo.AddComponent<CombatSpriteFrameAnimator>();
                pAnim.ConfigureForPlayer();
                Assert.That(pAnim.LoadedClipCount, Is.EqualTo(9));
                Assert.That(pAnim.CurrentAction, Is.EqualTo("Idle"));
                Assert.That(playerGo.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
                Assert.That(playerGo.GetComponent<SpriteRenderer>().sprite.rect.height, Is.EqualTo(512));

                bossGo.AddComponent<SpriteRenderer>();
                bossGo.AddComponent<Rigidbody2D>();
                bossGo.AddComponent<Boss>();
                var bAnim = bossGo.AddComponent<CombatSpriteFrameAnimator>();
                bAnim.ConfigureForEnemy("boss");
                Assert.That(bAnim.LoadedClipCount, Is.EqualTo(4));
                Assert.That(bAnim.CurrentAction, Is.EqualTo("Idle"));
                Assert.That(bossGo.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
                Assert.That(bossGo.GetComponent<SpriteRenderer>().sprite.rect.height, Is.EqualTo(768));
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(bossGo);
            }
        }
    }
}
