using System.Collections;
using System.Reflection;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class PlayableCombatFixTests
    {
        [TearDown]
        public void TearDown()
        {
            foreach (var name in new[] { "[Inventory]", "[TalentManager]" })
            {
                var go = GameObject.Find(name);
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void PooledBossBaseline_UsesArchetypeInsteadOfPrimaryConversion()
        {
            var obj = new GameObject("boss-probe");
            try
            {
                obj.SetActive(false);
                obj.AddComponent<Rigidbody2D>();
                obj.AddComponent<BoxCollider2D>();
                var boss = obj.AddComponent<Boss>();
                boss.InitializeCombatBaseline();

                Assert.That(boss.Baseline.MaxHp, Is.EqualTo(300));
                Assert.That(boss.Baseline.Damage, Is.EqualTo(25));
                Assert.That(boss.Baseline.MoveSpeed, Is.EqualTo(2.5f).Within(0.001f));

                var waveTen = EnemyWaveScaling.Calculate(
                    boss.Baseline,
                    9,
                    new EnemyWaveMultipliers(1.15f, 1.1f, 1.05f));
                Assert.That(waveTen.MaxHp, Is.GreaterThan(1000),
                    "第 10 波 Boss 应该按 300 基线放大，而不是体力换算出来的 60。");
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void PooledArchetypes_KeepDeclaredBaselinesBeforeAwake()
        {
            AssertArchetype<Grunt>(30, 10, 2f);
            AssertArchetype<Archer>(20, 8, 1.5f);
            AssertArchetype<Elite>(80, 20, 3f);
        }

        [Test]
        public void Player_AwakeFillsRecalculatedMaxHp()
        {
            var player = new GameObject("player-hp");
            try
            {
                var stats = player.AddComponent<CharacterStats>();
                InvokePrivate(stats, "Awake");
                Assert.That(stats.maxHp, Is.EqualTo(120));
                Assert.That(stats.currentHp, Is.EqualTo(stats.maxHp));
                Assert.That(stats.currentStamina, Is.EqualTo(stats.maxStamina));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void AutoWeapon_UsesItsOwnAttackPower()
        {
            var player = new GameObject("player-weapon");
            var enemyGo = new GameObject("enemy-weapon");
            try
            {
                player.AddComponent<Rigidbody2D>();
                var stats = player.AddComponent<CharacterStats>();
                stats.primary.comprehension = 0;
                stats.extraCritValue = 0;
                stats.RecalculateSecondaryStats();

                enemyGo.tag = "Enemy";
                enemyGo.AddComponent<Rigidbody2D>();
                enemyGo.AddComponent<BoxCollider2D>();
                var grunt = enemyGo.AddComponent<Grunt>();
                InvokePrivate(grunt, "Awake");
                grunt.primary = default;
                grunt.damageReduction = 0f;
                grunt.hp = 1000;
                grunt.maxHp = 1000;

                var low = DamageWith(stats, grunt, enemyGo, 10);
                var high = DamageWith(stats, grunt, enemyGo, 80);
                Assert.That(high, Is.GreaterThan(low));
                Assert.That(high, Is.EqualTo(80));
                Assert.That(low, Is.EqualTo(10));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(enemyGo);
            }
        }

        [Test]
        public void PlayerMeleeKnockback_StaysInsideTheHitboxReach()
        {
            var hitboxObject = new GameObject("hitbox");
            try
            {
                var hitbox = hitboxObject.AddComponent<Hitbox>();
                Assert.That(hitbox.knockbackForce, Is.GreaterThan(0f));
                Assert.That(hitbox.knockbackForce, Is.LessThanOrEqualTo(1.5f),
                    "默认击退要让 0.3 秒硬直内的位移留在约 0.8 米的命中范围内。");
            }
            finally
            {
                Object.DestroyImmediate(hitboxObject);
            }
        }

        [Test]
        public void WeaponForwardOffset_FollowsFacingDirection()
        {
            var player = new GameObject("player-facing");
            try
            {
                player.AddComponent<Rigidbody2D>();
                var stats = player.AddComponent<CharacterStats>();
                player.AddComponent<PlayerStateMachine>();
                var mediator = player.AddComponent<InputMediator>();
                var controller = player.AddComponent<PlayerController>();
                InvokePrivate(stats, "Awake");
                InvokePrivate(mediator, "Awake");
                InvokePrivate(controller, "Awake");
                var probe = player.AddComponent<FacingProbe>();
                probe.Bind(stats);
                mediator.ScriptedInputSupplier = () => new ScriptedBattleInput { Move = -1f };
                InvokePrivate(mediator, "Update");
                InvokePrivate(controller, "Update");

                Assert.That(controller.FacingDirection, Is.EqualTo(-1));
                Assert.That(probe.Forward().x, Is.LessThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void EnemyOutsideArena_DiesWithoutDrops()
        {
            var obj = new GameObject("fall-grunt");
            try
            {
                obj.SetActive(false);
                obj.AddComponent<Rigidbody2D>();
                obj.AddComponent<BoxCollider2D>();
                var grunt = obj.AddComponent<Grunt>();
                grunt.InitializeCombatBaseline();
                grunt.expValue = 5;
                obj.SetActive(true);
                obj.transform.position = new Vector3(0f, -3f, 0f);

                Assert.That(grunt.TryApplyArenaFailsafe(), Is.True);
                Assert.That(grunt.IsDead, Is.True);
                Assert.That(GameObject.Find("ExpCrystal"), Is.Null);
                Assert.That(GameObject.Find("InkPot"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void Player_FallIgnoresInvulnerabilityAndRegenTicks()
        {
            var player = new GameObject("player-fall");
            try
            {
                player.AddComponent<Rigidbody2D>();
                var stats = player.AddComponent<CharacterStats>();
                player.AddComponent<PlayerStateMachine>();
                var mediator = player.AddComponent<InputMediator>();
                var controller = player.AddComponent<PlayerController>();
                InvokePrivate(stats, "Awake");
                InvokePrivate(mediator, "Awake");
                InvokePrivate(controller, "Awake");
                controller.rescuePoint = new Vector3(0f, 1f, 0f);
                int full = stats.currentHp;
                stats.SetDashInvulnerable(true);
                stats.TakeDamage(30);
                Assert.That(stats.currentHp, Is.EqualTo(full));

                stats.GrantInvulnerability(2f);
                stats.TakeDamage(30);
                Assert.That(stats.currentHp, Is.EqualTo(full));
                stats.PayHealth(8);
                Assert.That(stats.currentHp, Is.EqualTo(full - 8));

                stats.currentHp = 40;
                stats.TickHpRegen(1f);
                Assert.That(stats.currentHp, Is.EqualTo(40 + stats.Secondary.hpRegen));

                player.transform.position = new Vector3(0f, -4f, 0f);
                int beforeFall = stats.currentHp;
                InvokePrivate(controller, "Update");
                Assert.That(player.transform.position.y, Is.EqualTo(1f).Within(0.01f));
                Assert.That(stats.currentHp, Is.EqualTo(beforeFall - BattleArenaSafety.FallHealthCost(stats.maxHp)));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void DefaultCampaign_KeepsTenWaveComposition()
        {
            var waves = BattleWaveCatalog.CreateDefaultCampaign();
            Assert.That(waves.Length, Is.EqualTo(10));
            int total = 0;
            for (int i = 0; i < waves.Length; i++)
            {
                foreach (var entry in waves[i].enemies)
                {
                    total += entry.count;
                    if (entry.enemyType == "boss")
                    {
                        Assert.That((i + 1) % 5, Is.EqualTo(0));
                    }
                }
            }

            Assert.That(total, Is.EqualTo(181));
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var type = target.GetType();
            MethodInfo method = null;
            while (type != null && method == null)
            {
                method = type.GetMethod(
                    methodName,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                type = type.BaseType;
            }

            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, args);
        }

        private static int DamageWith(CharacterStats stats, Grunt grunt, GameObject enemyGo, int power)
        {
            grunt.hp = 1000;
            var weaponGo = new GameObject("weapon");
            try
            {
                weaponGo.AddComponent<Rigidbody2D>();
                var collider = weaponGo.AddComponent<CircleCollider2D>();
                collider.isTrigger = true;
                var weapon = weaponGo.AddComponent<AutoWeapon>();
                weapon.SetParameters(power, 2f, string.Empty, null, Color.black, stats);
                InvokePrivate(weapon, "OnTriggerEnter2D", enemyGo.GetComponent<Collider2D>());
                return 1000 - grunt.hp;
            }
            finally
            {
                Object.DestroyImmediate(weaponGo);
            }
        }

        private static void AssertArchetype<T>(int maxHp, int damage, float moveSpeed) where T : EnemyBase
        {
            var obj = new GameObject(typeof(T).Name);
            try
            {
                obj.SetActive(false);
                obj.AddComponent<Rigidbody2D>();
                obj.AddComponent<BoxCollider2D>();
                var enemy = obj.AddComponent<T>();
                enemy.InitializeCombatBaseline();
                Assert.That(enemy.Baseline.MaxHp, Is.EqualTo(maxHp), typeof(T).Name);
                Assert.That(enemy.Baseline.Damage, Is.EqualTo(damage), typeof(T).Name);
                Assert.That(enemy.Baseline.MoveSpeed, Is.EqualTo(moveSpeed).Within(0.001f), typeof(T).Name);
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        private sealed class FacingProbe : AutoWeaponSpawner
        {
            protected override IEnumerator StartAttack()
            {
                yield break;
            }

            public void Bind(CharacterStats stats)
            {
                var field = typeof(AutoWeaponSpawner).GetField(
                    "playerStats",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                field.SetValue(this, stats);
            }

            public Vector3 Forward()
            {
                return GetDirectionOffset(Direction.Forward);
            }
        }
    }
}
