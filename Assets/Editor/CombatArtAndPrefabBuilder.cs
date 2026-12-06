using System;
using System.Collections.Generic;
using System.IO;
using Game.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// 战斗美术图集切片、预制体、ScriptableObject 配置库及大厅场景批处理构建器。
    /// 可通过菜单或 Unity -batchmode -executeMethod Game.Editor.CombatArtAndPrefabBuilder.BuildAll 执行。
    /// </summary>
    public static class CombatArtAndPrefabBuilder
    {
        [MenuItem("Tools/Game/Build Combat Art, Prefabs, Data & LobbyScene")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureCombatAnimationImporters();
            ConfigureStaticSpriteImporters();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            BuildAllPrefabs();
            BuildAllDatabases();
            BuildLobbyScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[CombatArtAndPrefabBuilder] BuildAll completed successfully.");
        }

        private static void ConfigureCombatAnimationImporters()
        {
            string combatRoot = "Assets/DeferredAssets/CombatArt";
            if (!Directory.Exists(combatRoot))
            {
                return;
            }

            foreach (var filePath in Directory.GetFiles(combatRoot, "*.png", SearchOption.AllDirectories))
            {
                string assetPath = filePath.Replace('\\', '/');
                ConfigureMultiSpriteSheet(assetPath, new Vector2(0.5f, 0f), SpriteAlignment.BottomCenter);
            }

            foreach (var tilePath in new[]
                     {
                         "Assets/Resources/Sprites/Environment/GroundTiles.png",
                         "Assets/Resources/Sprites/Environment/WallTiles.png"
                     })
            {
                if (File.Exists(tilePath))
                {
                    ConfigureMultiSpriteSheet(tilePath, new Vector2(0.5f, 0.5f), SpriteAlignment.Center);
                }
            }
        }

        private static void ConfigureMultiSpriteSheet(
            string assetPath,
            Vector2 pivot,
            SpriteAlignment alignment)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"TextureImporter not found: {assetPath}");
            }

            var bytes = File.ReadAllBytes(assetPath);
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            int width;
            int height;
            try
            {
                probe.LoadImage(bytes);
                width = probe.width;
                height = probe.height;
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }

            int cellSize = height;
            if (cellSize <= 0 || width % cellSize != 0)
            {
                throw new InvalidOperationException(
                    $"Sprite sheet height must divide width: {assetPath} ({width}x{height})");
            }

            bool large = assetPath.Contains("/Elite/") || assetPath.Contains("/Boss/");
            int frameCount = width / cellSize;
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var metas = new SpriteMetaData[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i:00}",
                    rect = new Rect(i * cellSize, 0, cellSize, height),
                    alignment = (int)alignment,
                    pivot = pivot
                };
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritesheet = metas;
            importer.spritePixelsPerUnit = CombatArtMetrics.PixelsPerUnitForCell(cellSize, large);
            importer.filterMode = CombatArtMetrics.SpriteFilter;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (width > 2048 || height > 2048)
            {
                importer.maxTextureSize = 4096;
            }

            importer.SaveAndReimport();
        }

        private static void ConfigureStaticSpriteImporters()
        {
            // Character & enemy static sprites keep Center pivot (0.5, 0.5) for single-sprite
            // viewport compatibility (GeneratedCombatResourceTests), while 26 multi-frame
            // combat sheets under CombatArt/ strictly use BottomCenter pivot (0.5, 0).
            foreach (var path in new[]
                     {
                         "Assets/Resources/Sprites/Characters/Player.png",
                         "Assets/Resources/Sprites/Enemies/Grunt.png",
                         "Assets/Resources/Sprites/Enemies/Archer.png",
                         "Assets/Resources/Sprites/Enemies/Elite.png",
                         "Assets/Resources/Sprites/Enemies/Boss.png"
                     })
            {
                if (!File.Exists(path)) continue;
                ApplyScaledSingleSprite(path);
            }

            if (Directory.Exists("Assets/Resources/Sprites/Items"))
            {
                foreach (var f in Directory.GetFiles("Assets/Resources/Sprites/Items", "*.png"))
                {
                    ApplyScaledSingleSprite(f.Replace('\\', '/'));
                }
            }

            if (Directory.Exists("Assets/Resources/Sprites/UI"))
            {
                foreach (var f in Directory.GetFiles("Assets/Resources/Sprites/UI", "*.png"))
                {
                    string p = f.Replace('\\', '/');
                    Vector4 border = p.EndsWith("UI_Panel_Scroll.png", StringComparison.OrdinalIgnoreCase)
                        ? new Vector4(24, 24, 24, 24)
                        : p.Contains("UI_Button_")
                            ? new Vector4(20, 16, 20, 16)
                            : Vector4.zero;
                    ConfigureSingleSprite(p, 100f, FilterMode.Bilinear, new Vector2(0.5f, 0.5f), border);
                }
            }

            if (Directory.Exists("Assets/Resources/Sprites/Environment"))
            {
                foreach (var f in Directory.GetFiles("Assets/Resources/Sprites/Environment", "BG_*.png"))
                {
                    ConfigureSingleSprite(f.Replace('\\', '/'), 100f, FilterMode.Bilinear, new Vector2(0.5f, 0.5f), Vector4.zero);
                }
            }
        }

        private static void ApplyScaledSingleSprite(string assetPath)
        {
            ReadPngSize(assetPath, out int width, out int height);
            bool large = assetPath.Contains("/Elite") || assetPath.Contains("/Boss");
            float ppu = CombatArtMetrics.PixelsPerUnitForCell(Mathf.Max(width, height), large);
            ConfigureSingleSprite(assetPath, ppu, CombatArtMetrics.SpriteFilter, new Vector2(0.5f, 0.5f), Vector4.zero);
        }

        private static void ReadPngSize(string assetPath, out int width, out int height)
        {
            var bytes = File.ReadAllBytes(assetPath);
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!probe.LoadImage(bytes))
                {
                    throw new InvalidOperationException($"PNG load failed: {assetPath}");
                }

                width = probe.width;
                height = probe.height;
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        private static void ConfigureSingleSprite(
            string assetPath,
            float ppu,
            FilterMode filterMode,
            Vector2 pivot,
            Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.textureShape = TextureImporterShape.Texture2D;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteBorder = border;
            importer.SetTextureSettings(settings);

            importer.textureType = TextureImporterType.Sprite;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = filterMode;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static void BuildAllPrefabs()
        {
            EnsureFolder("Assets/Resources/Prefabs");
            EnsureFolder("Assets/Resources/Prefabs/Enemies");
            EnsureFolder("Assets/Resources/Prefabs/Items");
            EnsureFolder("Assets/Resources/Prefabs/Weapons");
            EnsureFolder("Assets/Resources/Prefabs/UI");

            SavePlayerPrefab("Assets/Resources/Prefabs/Player.prefab");
            SaveEnemyPrefab<Grunt>("Enemy_Grunt", "grunt", "Sprites/Enemies/Grunt", 1, "Assets/Resources/Prefabs/Enemies/Enemy_Grunt.prefab");
            SaveEnemyPrefab<Archer>("Enemy_Archer", "archer", "Sprites/Enemies/Archer", 2, "Assets/Resources/Prefabs/Enemies/Enemy_Archer.prefab");
            SaveEnemyPrefab<Elite>("Enemy_Elite", "elite", "Sprites/Enemies/Elite", 5, "Assets/Resources/Prefabs/Enemies/Enemy_Elite.prefab");
            SaveEnemyPrefab<Boss>("Enemy_Boss", "boss", "Sprites/Enemies/Boss", 20, "Assets/Resources/Prefabs/Enemies/Enemy_Boss.prefab");

            SaveExpCrystalPrefab("Assets/Resources/Prefabs/Items/ExpCrystal.prefab");
            SaveWeaponPrefab("InkBolt", "Sprites/Items/InkBolt", false, "Assets/Resources/Prefabs/Weapons/InkBolt.prefab");
            SaveWeaponPrefab("InkSwirl", "Sprites/Items/InkSwirl", false, "Assets/Resources/Prefabs/Weapons/InkSwirl.prefab");
            SaveWeaponPrefab("InkStrike", "Sprites/Items/InkStrike", false, "Assets/Resources/Prefabs/Weapons/InkStrike.prefab");
            SaveWeaponPrefab("InkSlash", "Sprites/Items/InkSlash", true, "Assets/Resources/Prefabs/Weapons/InkSlash.prefab");

            SaveDamageNumberPrefab("Assets/Resources/Prefabs/UI/DamageNumber.prefab");
            SaveBattleHudPrefab("Assets/Resources/Prefabs/UI/BattleHUD.prefab");
        }

        private static void SavePlayerPrefab(string prefabPath)
        {
            var go = new GameObject("Player");
            try
            {
                go.tag = "Player";
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Resources.Load<Sprite>("Sprites/Characters/Player");

                var rb = go.AddComponent<Rigidbody2D>();
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.gravityScale = 3f;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.32f, 0.48f);

                var stats = go.AddComponent<CharacterStats>();
                var sm = go.AddComponent<PlayerStateMachine>();
                go.AddComponent<StaminaController>();
                go.AddComponent<InputHandler>();
                go.AddComponent<InputMediator>();
                go.AddComponent<PlayerInputBridge>();
                go.AddComponent<PlayerController>();

                var hurtbox = go.AddComponent<Hurtbox>();
                hurtbox.stats = stats;
                hurtbox.stateMachine = sm;

                var hitboxObj = new GameObject("AttackHitbox");
                hitboxObj.transform.SetParent(go.transform, false);
                hitboxObj.transform.localPosition = new Vector3(0.5f, 0.2f, 0f);
                var hbCol = hitboxObj.AddComponent<BoxCollider2D>();
                hbCol.isTrigger = true;
                hbCol.size = new Vector2(0.6f, 0.4f);
                var hb = hitboxObj.AddComponent<Hitbox>();
                hb.damage = 10;
                hb.owner = go;
                hb.autoDisableTime = 0f;

                go.AddComponent<HitEffectPlayer>();

                var slashObj = new GameObject("InkSlash");
                slashObj.transform.SetParent(go.transform, false);
                slashObj.AddComponent<InkSlashEffect>();

                go.AddComponent<InkHitEffect>();
                go.AddComponent<WeaponSystem>();

                var anim = go.AddComponent<CombatSpriteFrameAnimator>();
                anim.roleName = "Player";

                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveEnemyPrefab<TEnemy>(
            string name,
            string roleKey,
            string spriteResPath,
            int expValue,
            string prefabPath) where TEnemy : EnemyBase
        {
            var go = new GameObject(name);
            try
            {
                go.tag = "Enemy";
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Resources.Load<Sprite>(spriteResPath);

                var rb = go.AddComponent<Rigidbody2D>();
                rb.freezeRotation = true;
                rb.gravityScale = 3f;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.32f, 0.48f);

                go.AddComponent<HitEffectPlayer>();
                var enemy = go.AddComponent<TEnemy>();
                enemy.expValue = expValue;

                var anim = go.AddComponent<CombatSpriteFrameAnimator>();
                anim.roleName = roleKey;

                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveExpCrystalPrefab(string prefabPath)
        {
            var go = new GameObject("ExpCrystal");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Resources.Load<Sprite>("Sprites/Items/ExpCrystal");
                sr.sortingOrder = 50;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.25f;

                go.AddComponent<ExpCrystal>();
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveWeaponPrefab(string name, string spritePath, bool isSlash, string prefabPath)
        {
            var go = new GameObject(name);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Resources.Load<Sprite>(spritePath);
                sr.sortingOrder = 15;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.bodyType = isSlash ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;

                if (isSlash)
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(0.9f, 1.2f);
                    go.AddComponent<InkSlashBehaviour>();
                }
                else
                {
                    var circle = go.AddComponent<CircleCollider2D>();
                    circle.isTrigger = true;
                    circle.radius = 0.3f;
                }

                go.AddComponent<AutoWeapon>();
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveDamageNumberPrefab(string prefabPath)
        {
            var go = new GameObject("DamageNumber");
            try
            {
                go.AddComponent<DamageNumber>();
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveBattleHudPrefab(string prefabPath)
        {
            var go = new GameObject("BattleHUD");
            try
            {
                // BattleHUD.Awake() creates Canvas and CanvasScaler at runtime,
                // keeping prefab script GUIDs strictly within project Assets/.
                go.AddComponent<BattleHUD>();
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void SaveVfxPrefab(string vfxName, string prefabPath)
        {
            var go = new GameObject(vfxName);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                var sprites = Resources.LoadAll<Sprite>($"Sprites/VFX/{vfxName}");
                if (sprites != null && sprites.Length > 0)
                {
                    sr.sprite = sprites[0];
                }

                sr.sortingOrder = 25;
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void BuildAllDatabases()
        {
            EnsureFolder("Assets/Resources/Data");

            // 1. StyleDatabase.asset
            var styleDb = ScriptableObject.CreateInstance<StyleDatabaseAsset>();
            foreach (var s in StyleDatabase.AllStyles)
            {
                string iconKey = s.styleID switch
                {
                    CombatStyleID.Sword => "Sprites/UI/Icon_Style_Sword",
                    CombatStyleID.Blade => "Sprites/UI/Icon_Style_Blade",
                    CombatStyleID.Seal => "Sprites/UI/Icon_Style_Seal",
                    CombatStyleID.Poison => "Sprites/UI/Icon_Style_Poison",
                    CombatStyleID.Blood => "Sprites/UI/Icon_Style_Blood",
                    _ => "Sprites/UI/Icon_Style_Sword"
                };
                styleDb.styles.Add(new StyleConfigEntry
                {
                    styleId = s.styleID,
                    styleName = s.styleName,
                    damageMultiplier = s.damageMult,
                    speedMultiplier = s.speedMult,
                    parryMultiplier = s.parryMult,
                    dashSpeedMultiplier = s.dashSpeedMult,
                    dashCostMultiplier = s.dashCostMult,
                    specialResourceMax = s.specialResourceMax,
                    specialResourceName = s.specialResourceName,
                    description = s.description,
                    icon = Resources.Load<Sprite>(iconKey)
                });
            }
            CreateOrReplaceAsset(styleDb, "Assets/Resources/Data/StyleDatabase.asset");

            // 2. EnemyDatabase.asset
            var enemyDb = ScriptableObject.CreateInstance<EnemyDatabaseAsset>();
            enemyDb.enemies.AddRange(new[]
            {
                new EnemyConfigEntry
                {
                    enemyId = "grunt", displayName = "水墨小妖", maxHp = 30, damage = 10, moveSpeed = 2.0f,
                    attackRange = 1.2f, chaseRange = 8f, telegraphDuration = 0.5f, attackDuration = 0.25f,
                    expValue = 1, isBoss = false, portrait = Resources.Load<Sprite>("Sprites/Enemies/Grunt")
                },
                new EnemyConfigEntry
                {
                    enemyId = "archer", displayName = "竹林弓手", maxHp = 20, damage = 8, moveSpeed = 1.5f,
                    attackRange = 6.0f, chaseRange = 10f, telegraphDuration = 0.6f, attackDuration = 0.20f,
                    expValue = 2, isBoss = false, portrait = Resources.Load<Sprite>("Sprites/Enemies/Archer")
                },
                new EnemyConfigEntry
                {
                    enemyId = "elite", displayName = "玄甲刀客", maxHp = 80, damage = 18, moveSpeed = 2.2f,
                    attackRange = 1.5f, chaseRange = 9f, telegraphDuration = 0.5f, attackDuration = 0.35f,
                    expValue = 5, isBoss = false, portrait = Resources.Load<Sprite>("Sprites/Enemies/Elite")
                },
                new EnemyConfigEntry
                {
                    enemyId = "boss", displayName = "墨灵巨妖", maxHp = 300, damage = 25, moveSpeed = 2.5f,
                    attackRange = 2.0f, chaseRange = 12f, telegraphDuration = 0.8f, attackDuration = 0.50f,
                    expValue = 20, isBoss = true, portrait = Resources.Load<Sprite>("Sprites/Enemies/Boss")
                }
            });
            CreateOrReplaceAsset(enemyDb, "Assets/Resources/Data/EnemyDatabase.asset");

            // 3. ItemDatabase.asset (32 items covering Attack/Defense/Speed/Utility/Elemental/Summon + 4 auto weapons)
            var itemDb = ScriptableObject.CreateInstance<Game.Data.ItemDatabaseAsset>();
            itemDb.items.AddRange(BuildCanonicalItems());
            CreateOrReplaceAsset(itemDb, "Assets/Resources/Data/ItemDatabase.asset");
        }

        private static List<ItemConfigEntry> BuildCanonicalItems()
        {
            return new List<ItemConfigEntry>
            {
                // Auto Weapons (4)
                new ItemConfigEntry { itemId = "wpn_ink_bolt", itemName = "墨弹", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Common, description = "向前方扇形发射墨滴飞弹", isWeapon = true, weaponBehaviourId = "ink_bolt", attackBonus = 6 },
                new ItemConfigEntry { itemId = "wpn_ink_swirl", itemName = "墨旋", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Common, description = "环绕周身旋转的护体墨滴", isWeapon = true, weaponBehaviourId = "ink_swirl", attackBonus = 5 },
                new ItemConfigEntry { itemId = "wpn_ink_strike", itemName = "墨柱", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Rare, description = "召唤墨柱从天而降震击敌人", isWeapon = true, weaponBehaviourId = "ink_strike", attackBonus = 12 },
                new ItemConfigEntry { itemId = "wpn_ink_slash", itemName = "墨斩", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Rare, description = "沿朝向挥出推进的宽阔墨刃", isWeapon = true, weaponBehaviourId = "ink_slash", attackBonus = 9 },
                // Attack (6)
                new ItemConfigEntry { itemId = "atk_sharp_blade", itemName = "青锋磨石", type = ItemData.ItemType.Attack, description = "攻击力 +4", attackBonus = 4 },
                new ItemConfigEntry { itemId = "atk_crit_eye", itemName = "破绽洞察", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Rare, description = "暴击率 +5%", critChanceBonus = 0.05f },
                new ItemConfigEntry { itemId = "atk_heavy_ink", itemName = "浓墨重彩", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Rare, description = "攻击力 +7", attackBonus = 7 },
                new ItemConfigEntry { itemId = "atk_sword_intent", itemName = "剑意通玄", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Epic, description = "攻击力 +10，暴击 +4%", attackBonus = 10, critChanceBonus = 0.04f },
                new ItemConfigEntry { itemId = "atk_blood_edge", itemName = "朱砂血刃", type = ItemData.ItemType.Attack, rarity = ItemData.Rarity.Rare, description = "攻击力 +6，命中回血", attackBonus = 6, specialEffect = "lifesteal" },
                new ItemConfigEntry { itemId = "atk_armor_break", itemName = "碎甲重笔", type = ItemData.ItemType.Attack, description = "攻击力 +5，破防强化", attackBonus = 5, specialEffect = "armor_pierce" },
                // Defense (6)
                new ItemConfigEntry { itemId = "def_jade_body", itemName = "玄玉护身", type = ItemData.ItemType.Defense, description = "最大生命 +25", maxHpBonus = 25 },
                new ItemConfigEntry { itemId = "def_iron_cloth", itemName = "金钟铁布", type = ItemData.ItemType.Defense, rarity = ItemData.Rarity.Rare, description = "最大生命 +40", maxHpBonus = 40 },
                new ItemConfigEntry { itemId = "def_parry_seal", itemName = "不动明印", type = ItemData.ItemType.Defense, rarity = ItemData.Rarity.Rare, description = "弹反收益强化，生命 +20", maxHpBonus = 20, specialEffect = "parry_guard" },
                new ItemConfigEntry { itemId = "def_vital_tea", itemName = "清茗回春", type = ItemData.ItemType.Defense, description = "最大生命 +20，缓慢回复", maxHpBonus = 20, specialEffect = "hp_regen" },
                new ItemConfigEntry { itemId = "def_ink_barrier", itemName = "墨障护盾", type = ItemData.ItemType.Defense, rarity = ItemData.Rarity.Epic, description = "最大生命 +50，受击反伤", maxHpBonus = 50, specialEffect = "thorns" },
                new ItemConfigEntry { itemId = "def_steady_stance", itemName = "千斤坠步", type = ItemData.ItemType.Defense, description = "最大生命 +30，抗击退", maxHpBonus = 30 },
                // Speed (5)
                new ItemConfigEntry { itemId = "spd_light_step", itemName = "踏雪无痕", type = ItemData.ItemType.Speed, description = "移动速度 +0.5", moveSpeedBonus = 0.5f },
                new ItemConfigEntry { itemId = "spd_wind_cloak", itemName = "御风披风", type = ItemData.ItemType.Speed, rarity = ItemData.Rarity.Rare, description = "移速 +0.6，冷却缩减 +5%", moveSpeedBonus = 0.6f, cooldownReduction = 0.05f },
                new ItemConfigEntry { itemId = "spd_quick_draw", itemName = "拔剑如雷", type = ItemData.ItemType.Speed, description = "技能冷却缩减 +8%", cooldownReduction = 0.08f },
                new ItemConfigEntry { itemId = "spd_shadow_dash", itemName = "墨影疾行", type = ItemData.ItemType.Speed, rarity = ItemData.Rarity.Rare, description = "冲刺速度提升，移速 +0.4", moveSpeedBonus = 0.4f, specialEffect = "dash_boost" },
                new ItemConfigEntry { itemId = "spd_flow_rhythm", itemName = "行云流水", type = ItemData.ItemType.Speed, rarity = ItemData.Rarity.Epic, description = "冷却缩减 +12%，移速 +0.5", moveSpeedBonus = 0.5f, cooldownReduction = 0.12f },
                // Utility (4)
                new ItemConfigEntry { itemId = "util_wisdom_scroll", itemName = "悟道残卷", type = ItemData.ItemType.Utility, description = "经验获取 +15%", expGainBonus = 15f },
                new ItemConfigEntry { itemId = "util_magnet_jade", itemName = "聚灵玉佩", type = ItemData.ItemType.Utility, description = "经验吸取范围大幅增加", specialEffect = "pickup_range" },
                new ItemConfigEntry { itemId = "util_lucky_coin", itemName = "招财铜钱", type = ItemData.ItemType.Utility, rarity = ItemData.Rarity.Rare, description = "运气提升，经验 +10%", expGainBonus = 10f, specialEffect = "luck" },
                new ItemConfigEntry { itemId = "util_master_brush", itemName = "文房四宝", type = ItemData.ItemType.Utility, rarity = ItemData.Rarity.Epic, description = "全项轻微强化，经验 +20%", attackBonus = 3, maxHpBonus = 15, expGainBonus = 20f },
                // Elemental (5)
                new ItemConfigEntry { itemId = "elem_burn", itemName = "赤焰焚墨", type = ItemData.ItemType.Elemental, rarity = ItemData.Rarity.Rare, description = "攻击附带灼烧持续伤害", specialEffect = "elem_burn" },
                new ItemConfigEntry { itemId = "elem_frost", itemName = "寒霜凝墨", type = ItemData.ItemType.Elemental, rarity = ItemData.Rarity.Rare, description = "攻击附带减速冰霜效果", specialEffect = "elem_frost" },
                new ItemConfigEntry { itemId = "elem_thunder", itemName = "惊雷落墨", type = ItemData.ItemType.Elemental, rarity = ItemData.Rarity.Epic, description = "攻击触发连锁雷电打击", specialEffect = "elem_thunder" },
                new ItemConfigEntry { itemId = "elem_poison", itemName = "幽毒蚀骨", type = ItemData.ItemType.Elemental, description = "攻击叠加剧毒持续扣血", specialEffect = "elem_poison" },
                new ItemConfigEntry { itemId = "elem_ink_flame", itemName = "玄火墨莲", type = ItemData.ItemType.Elemental, rarity = ItemData.Rarity.Epic, description = "墨焰爆发造成范围元素伤", specialEffect = "elem_ink_flame" },
                // Summon (2)
                new ItemConfigEntry { itemId = "summon_ink_spirit", itemName = "墨灵侍从", type = ItemData.ItemType.Summon, rarity = ItemData.Rarity.Rare, description = "召唤墨灵自动追击敌人", specialEffect = "summon_spirit" },
                new ItemConfigEntry { itemId = "summon_sword_shadow", itemName = "剑影分身", type = ItemData.ItemType.Summon, rarity = ItemData.Rarity.Epic, description = "召唤悬空水墨飞剑助战", specialEffect = "summon_sword" }
            };
        }

        private static void BuildLobbyScene()
        {
            const string scenePath = "Assets/Scenes/LobbyScene.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ShuiMoPalette.RicePaper;
            camObj.AddComponent<AudioListener>();

            var lobbyRoot = new GameObject("[LobbyScene]");
            lobbyRoot.AddComponent<LobbyUI>();

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[CombatArtAndPrefabBuilder] Saved {scenePath}");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void CreateOrReplaceAsset(ScriptableObject asset, string path)
        {
            if (File.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(asset, path);
        }
    }
}
