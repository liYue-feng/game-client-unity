using System;
using System.Collections;
using System.Reflection;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class Chapter2EnemyBehaviorTests
    {
        private const BindingFlags Instance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator PaperDollDeathLeavesATelegraphedInkZoneThatDashIgnores()
        {
            yield return LoadBattleScene();
            SilenceChapterOneWaves();
            var player = GameObject.FindGameObjectWithTag("Player");
            var stats = PlayerStats(player);
            var first = Spawn("paper_doll", player.transform.position + new Vector3(1.4f, 0f, 0f));
            yield return null;
            FreezeBody(player);
            var hpBefore = Hp(stats);

            Invoke(first, "TakeDamage", Chapter2EnemyBalance.InkBurstDamage, 0f, 0f);
            var hazard = FindHazardNear(first.transform.position);
            Assert.That(hazard, Is.Not.Null, "纸人死亡后应留下墨区。");
            Assert.That(GetProperty(hazard, "Phase").ToString(), Is.EqualTo("Telegraph"));
            Assert.That((bool)GetProperty(hazard, "HasResolved"), Is.False);
            Assert.That(Hp(stats), Is.EqualTo(hpBefore));

            var center = (Vector2)GetProperty(hazard, "FrozenWorldCenter");
            player.transform.position = new Vector3(center.x, center.y, 0f);
            Physics2D.SyncTransforms();
            Assert.That((bool)GetProperty(hazard, "HasResolved"), Is.False);
            Assert.That(Hp(stats), Is.EqualTo(hpBefore), "预警期间站进墨区也不能伤人。");

            yield return WaitUntil(
                () => (bool)GetProperty(hazard, "HasResolved"),
                2f,
                "墨区没有在预警结束后结算。");
            Assert.That(Hp(stats), Is.LessThan(hpBefore));
            Assert.That((int)GetProperty(hazard, "AppliedHits"), Is.EqualTo(1));

            var secondOrigin = player.transform.position + new Vector3(4f, 0f, 0f);
            var second = Spawn("paper_doll", secondOrigin);
            yield return null;
            Invoke(stats, "SetDashInvulnerable", true);
            var protectedHp = Hp(stats);
            Invoke(second, "TakeDamage", 5, 0f, 0f);
            var secondHazard = FindHazardNear(secondOrigin);
            Assert.That(secondHazard, Is.Not.Null);
            var secondCenter = (Vector2)GetProperty(secondHazard, "FrozenWorldCenter");
            player.transform.position = new Vector3(secondCenter.x, secondCenter.y, 0f);
            Physics2D.SyncTransforms();
            yield return WaitUntil(
                () => (bool)GetProperty(secondHazard, "HasResolved"),
                2f,
                "第二团墨没有结算。");
            Assert.That(Hp(stats), Is.GreaterThanOrEqualTo(protectedHp), "冲刺无敌应穿过墨区结算。");
            Invoke(stats, "SetDashInvulnerable", false);
        }

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator InkMonkBlocksFrontLightBreaksOnHeavyAndTakesBonusWhileOpen()
        {
            yield return LoadBattleScene();
            SilenceChapterOneWaves();
            var player = GameObject.FindGameObjectWithTag("Player");
            var monk = Spawn("ink_monk", player.transform.position + new Vector3(1.25f, 0f, 0f));
            yield return null;
            Invoke(monk, "FacePlayer");
            var facing = (int)GetField(monk, "_facingDirection");
            var frontKnock = facing > 0 ? -1f : 1f;
            ((Behaviour)monk).enabled = false;
            var hp = (int)GetField(monk, "hp");
            var hurtbox = monk.GetComponent("Hurtbox");

            var blocked = Resolve(hurtbox, new CombatHit(24, frontKnock, 1.2f, false, null, false));
            Assert.That(blocked.Result, Is.EqualTo(CombatHitResult.Ignored));
            Assert.That(blocked.AppliedDamage, Is.EqualTo(0));
            Assert.That((int)GetField(monk, "hp"), Is.EqualTo(hp));
            Assert.That((int)GetProperty(monk, "BlockFeedbackCount"), Is.EqualTo(1));
            Assert.That(GetProperty(monk, "CurrentState").ToString(), Is.Not.EqualTo("Hurt"));

            var behind = Resolve(hurtbox, new CombatHit(24, -frontKnock, 1.2f, false, null, false));
            Assert.That(behind.Result, Is.EqualTo(CombatHitResult.Damaged));
            Assert.That((int)GetField(monk, "hp"), Is.LessThan(hp));

            SetField(monk, "hp", 160);
            SetField(monk, "_guardBrokenUntil", 0f);
            ((Behaviour)monk).enabled = true;
            var broken = Resolve(hurtbox, new CombatHit(20, frontKnock, 1.2f, false, null, true));
            Assert.That(broken.Result, Is.EqualTo(CombatHitResult.Damaged));
            Assert.That((bool)GetProperty(monk, "IsGuardBroken"), Is.True);
            Assert.That(GetProperty(monk, "CurrentState").ToString(), Is.EqualTo("Stunned"));
            Assert.That((float)GetField(monk, "_stateTimer"), Is.EqualTo(1.5f).Within(0.05f));

            ((Behaviour)monk).enabled = false;
            var beforeBonus = (int)GetField(monk, "hp");
            Invoke(monk, "TakeDamage", 30, 0f, 0f);
            var bonusDelta = beforeBonus - (int)GetField(monk, "hp");
            yield return WaitUntil(
                () => !(bool)GetProperty(monk, "IsGuardBroken"),
                3f,
                "破防没有在 1.5 秒后结束。");
            var beforeNormal = (int)GetField(monk, "hp");
            Invoke(monk, "TakeDamage", 30, 0f, 0f);
            var normalDelta = beforeNormal - (int)GetField(monk, "hp");
            Assert.That(bonusDelta, Is.GreaterThan(normalDelta));

            ((Behaviour)monk).enabled = true;
            SetField(monk, "_guardBrokenUntil", 0f);
            SetField(monk, "_stateTimer", 0f);
            Assert.That((bool)Invoke(monk, "TryStartPreparedAttack"), Is.True);
            var plan = (EnemyAttackPlan)GetProperty(monk, "CurrentAttackPlan");
            Assert.That(plan.AttackId, Is.EqualTo("ink_monk_sweep"));
            Assert.That(plan.IsParryable, Is.True);
            Assert.That(GetProperty(monk, "CurrentAttackPhase").ToString(), Is.EqualTo("Telegraph"));
            Assert.That(TelegraphVisible(monk), Is.True);
            yield return WaitUntil(
                () => GetProperty(monk, "CurrentAttackPhase").ToString() == "Commit"
                    || GetProperty(monk, "CurrentAttackPhase").ToString() == "Complete",
                3f,
                "墨僧横扫没有从预警进入结算。");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BellSoulChangesPhaseAndResolvesEachAttackAfterItsTelegraph()
        {
            yield return LoadBattleScene();
            SilenceChapterOneWaves();
            var player = GameObject.FindGameObjectWithTag("Player");
            var stats = PlayerStats(player);
            FreezeBody(player);
            var bell = Spawn("bell_soul", player.transform.position + new Vector3(2.4f, 0f, 0f));
            yield return null;
            ((Behaviour)bell).enabled = false;

            Assert.That((int)GetProperty(bell, "CurrentPhase"), Is.EqualTo(1));
            var maxHp = (int)GetField(bell, "maxHp");
            Assert.That(maxHp, Is.GreaterThan(300));
            SetField(bell, "hp", maxHp / 2);
            Invoke(bell, "RefreshPhaseFromHealth");
            Assert.That((int)GetProperty(bell, "CurrentPhase"), Is.EqualTo(1), "正好一半仍是阶段一。");
            SetField(bell, "hp", maxHp / 2 - 1);
            Invoke(bell, "RefreshPhaseFromHealth");
            Assert.That((int)GetProperty(bell, "CurrentPhase"), Is.EqualTo(2));
            Assert.That(bell.transform.Find("PhaseMark").gameObject.activeSelf, Is.True);
            SetField(bell, "hp", maxHp);
            Invoke(bell, "RefreshPhaseFromHealth");
            Assert.That((int)GetProperty(bell, "CurrentPhase"), Is.EqualTo(1));

            yield return AssertWave(player, stats, bell);
            Invoke(bell, "CancelCombatActions");
            yield return null;
            yield return AssertChargeStaysOnTheFrozenBox(player, stats, bell);
            Invoke(bell, "CancelCombatActions");
            yield return null;
            SetField(bell, "hp", maxHp / 2 - 1);
            Invoke(bell, "RefreshPhaseFromHealth");
            yield return AssertRain(player, stats, bell);
            Invoke(bell, "CancelCombatActions");
            yield return null;
            yield return AssertSummon(bell);
        }

        private static IEnumerator AssertWave(GameObject player, Component stats, Component bell)
        {
            var before = Hp(stats);
            ((Behaviour)bell).enabled = true;
            Invoke(bell, "ForceNextAttack", "bell_wave");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            var plan = (EnemyAttackPlan)GetProperty(bell, "CurrentAttackPlan");
            Assert.That(plan.AttackId, Is.EqualTo("bell_wave"));
            Assert.That(plan.IsParryable, Is.False);
            Assert.That(GetProperty(bell, "CurrentAttackPhase").ToString(), Is.EqualTo("Telegraph"));
            yield return null;

            var hazards = FindHazards();
            Assert.That(hazards.Length, Is.EqualTo(6));
            Component soonest = hazards[0];
            Component latest = hazards[0];
            for (var index = 0; index < hazards.Length; index++)
            {
                var hazardPlan = (EnemyAttackPlan)GetProperty(hazards[index], "Plan");
                Assert.That(hazardPlan.IsParryable, Is.False);
                Assert.That(hazardPlan.AttackId, Is.EqualTo("bell_wave"));
                if ((float)GetProperty(hazards[index], "InitialDelay") < (float)GetProperty(soonest, "InitialDelay"))
                {
                    soonest = hazards[index];
                }

                if ((float)GetProperty(hazards[index], "InitialDelay") > (float)GetProperty(latest, "InitialDelay"))
                {
                    latest = hazards[index];
                }
            }

            MovePlayer(player, (Vector2)GetProperty(soonest, "FrozenWorldCenter"));
            yield return new WaitForSeconds(0.12f);
            Assert.That(Hp(stats), Is.GreaterThanOrEqualTo(before), "震波预警期间不能扣血。");
            yield return WaitUntil(
                () => (bool)GetProperty(soonest, "HasResolved"),
                2f,
                "第一圈震波没有结算。");
            Assert.That(Hp(stats), Is.LessThan(before));
            Assert.That((bool)GetProperty(latest, "HasResolved"), Is.False, "外圈应晚于内圈。");
            ((Behaviour)bell).enabled = false;
        }

        private static IEnumerator AssertChargeStaysOnTheFrozenBox(
            GameObject player,
            Component stats,
            Component bell)
        {
            var before = Hp(stats);
            bell.transform.position = player.transform.position + new Vector3(2.2f, 0f, 0f);
            ((Behaviour)bell).enabled = true;
            Invoke(bell, "FacePlayer");
            Invoke(bell, "ForceNextAttack", "bell_charge");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            var plan = (EnemyAttackPlan)GetProperty(bell, "CurrentAttackPlan");
            Assert.That(plan.AttackId, Is.EqualTo("bell_charge"));
            Assert.That(plan.IsParryable, Is.True);
            Assert.That(TelegraphVisible(bell), Is.True);
            var frozenCenter = (Vector2)bell.transform.position + plan.LocalOffset;
            var originX = bell.transform.position.x;
            bell.transform.position += new Vector3(6f, 0f, 0f);
            MovePlayer(player, frozenCenter);
            yield return WaitUntil(
                () => GetProperty(bell, "CurrentAttackPhase").ToString() != "Telegraph",
                3f,
                "撞钟没有离开预警。");
            yield return WaitUntil(
                () => Hp(stats) < before
                    || GetProperty(bell, "CurrentAttackPhase").ToString() == "Complete",
                2f,
                "撞钟没有在冻结位置结算。");
            Assert.That(Hp(stats), Is.LessThan(before));
            Assert.That(Mathf.Abs(bell.transform.position.x - originX), Is.GreaterThan(2f));
            ((Behaviour)bell).enabled = false;
            yield break;
        }

        private static IEnumerator AssertRain(GameObject player, Component stats, Component bell)
        {
            var before = Hp(stats);
            ((Behaviour)bell).enabled = true;
            Invoke(bell, "ForceNextAttack", "bell_rain");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            yield return null;
            var hazards = FindHazards();
            Assert.That(hazards.Length, Is.EqualTo(Chapter2EnemyBalance.BellRainCount));
            MovePlayer(player, (Vector2)GetProperty(hazards[0], "FrozenWorldCenter"));
            Assert.That(Hp(stats), Is.GreaterThanOrEqualTo(before));
            yield return WaitUntil(
                () => (bool)GetProperty(hazards[0], "HasResolved"),
                3f,
                "墨雨没有在圆形预警后落下。");
            Assert.That(Hp(stats), Is.LessThan(before));
            ((Behaviour)bell).enabled = false;
            yield break;
        }

        private static IEnumerator AssertSummon(Component bell)
        {
            var before = CountActive("PaperDoll");
            ((Behaviour)bell).enabled = true;
            Invoke(bell, "ForceNextAttack", "bell_summon");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            Assert.That(GetProperty(bell, "CurrentAttackPhase").ToString(), Is.EqualTo("Telegraph"));
            Assert.That(CountActive("PaperDoll"), Is.EqualTo(before), "召唤应等预警结束。");
            yield return WaitUntil(
                () => GetProperty(bell, "CurrentAttackPhase").ToString() != "Telegraph",
                3f,
                "召唤没有离开预警。");
            Assert.That(CountActive("PaperDoll"), Is.EqualTo(before + Chapter2EnemyBalance.BellSummonCount));
        }

        private static IEnumerator LoadBattleScene()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;
            for (var frame = 0; frame < 120; frame++)
            {
                var host = GameObject.Find("[GameApplication]");
                if (host != null)
                {
                    var application = host.GetComponents<Component>();
                    for (var index = 0; index < application.Length; index++)
                    {
                        var state = application[index].GetType().GetProperty("State")?.GetValue(application[index])?.ToString();
                        if (state == "Ready")
                        {
                            var time = FindSceneComponent("BattleTimeController");
                            time?.GetType().GetMethod("SetPlaybackMultiplier")?.Invoke(time, new object[] { 1f });
                            yield break;
                        }
                    }
                }

                yield return null;
            }

            Assert.Fail("GameApplication 没有进入 Ready。");
        }

        private static void SilenceChapterOneWaves()
        {
            var spawner = FindSceneComponent("WaveSpawner") as MonoBehaviour;
            if (spawner != null)
            {
                spawner.StopAllCoroutines();
                spawner.enabled = false;
            }

            var behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            for (var index = 0; index < behaviours.Length; index++)
            {
                var behaviour = behaviours[index];
                if (behaviour == null || !IsEnemy(behaviour) || behaviour.GetType().Name == "PaperDoll"
                    || behaviour.GetType().Name == "InkMonk" || behaviour.GetType().Name == "BellSoul")
                {
                    continue;
                }

                UnityEngine.Object.Destroy(behaviour.gameObject);
            }
        }

        private static Component PlayerStats(GameObject player)
        {
            return player.GetComponent(FindRuntimeType("CharacterStats"));
        }

        private static int Hp(Component stats)
        {
            return (int)GetField(stats, "currentHp");
        }

        private static Component Spawn(string enemyType, Vector3 position)
        {
            var registry = FindRuntimeType("Chapter2EnemyRegistry");
            var spawn = registry.GetMethod("Spawn", Static);
            var enemy = spawn.Invoke(null, new object[] { enemyType, position }) as Component;
            Assert.That(enemy, Is.Not.Null, "没能生成 " + enemyType);
            return enemy;
        }

        private static CombatHitOutcome Resolve(Component hurtbox, CombatHit hit)
        {
            var method = hurtbox.GetType().GetMethod("ResolveHit", Instance);
            return (CombatHitOutcome)method.Invoke(hurtbox, new object[] { hit });
        }

        private static void FreezeBody(GameObject target)
        {
            var body = target.GetComponent<Rigidbody2D>();
            body.velocity = Vector2.zero;
            body.gravityScale = 0f;
            body.isKinematic = true;
        }

        private static void MovePlayer(GameObject player, Vector2 center)
        {
            player.transform.position = new Vector3(center.x, center.y, 0f);
            Physics2D.SyncTransforms();
        }

        private static Component FindHazardNear(Vector3 position)
        {
            Component nearest = null;
            var best = 1.5f;
            var hazards = FindHazards();
            for (var index = 0; index < hazards.Length; index++)
            {
                var distance = Vector2.Distance(hazards[index].transform.position, position);
                if (distance < best)
                {
                    best = distance;
                    nearest = hazards[index];
                }
            }

            return nearest;
        }

        private static Component[] FindHazards()
        {
            var found = new System.Collections.Generic.List<Component>();
            var behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            for (var index = 0; index < behaviours.Length; index++)
            {
                if (behaviours[index] != null && behaviours[index].GetType().Name == "Chapter2FrozenHazard")
                {
                    found.Add(behaviours[index]);
                }
            }

            return found.ToArray();
        }

        private static int CountActive(string typeName)
        {
            var count = 0;
            var behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            for (var index = 0; index < behaviours.Length; index++)
            {
                var behaviour = behaviours[index];
                if (behaviour != null
                    && behaviour.GetType().Name == typeName
                    && behaviour.gameObject.activeInHierarchy)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool TelegraphVisible(Component enemy)
        {
            var view = GetField(enemy, "_telegraphView");
            return view != null && (bool)GetProperty(view, "IsVisible");
        }

        private static bool IsEnemy(MonoBehaviour behaviour)
        {
            for (var type = behaviour.GetType(); type != null; type = type.BaseType)
            {
                if (type.Name == "EnemyBase")
                {
                    return true;
                }
            }

            return false;
        }

        private static IEnumerator WaitUntil(Func<bool> predicate, float seconds, string message)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (predicate())
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail(message);
        }

        private static Component FindSceneComponent(string typeName)
        {
            var scene = SceneManager.GetActiveScene();
            var components = Resources.FindObjectsOfTypeAll<Component>();
            for (var index = 0; index < components.Length; index++)
            {
                var component = components[index];
                if (component != null
                    && component.GetType().Name == typeName
                    && component.gameObject.scene == scene)
                {
                    return component;
                }
            }

            return null;
        }

        private static Type FindRuntimeType(string name)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var index = 0; index < assemblies.Length; index++)
            {
                var type = assemblies[index].GetType(name);
                if (type != null)
                {
                    return type;
                }
            }

            Assert.Fail("找不到运行时类型 " + name);
            return null;
        }

        private static object GetField(object target, string name)
        {
            return FindField(target.GetType(), name).GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FindField(target.GetType(), name).SetValue(target, value);
        }

        private static object GetProperty(object target, string name)
        {
            return target.GetType().GetProperty(name, Instance).GetValue(target);
        }

        private static object Invoke(object target, string name, params object[] args)
        {
            var parameterCount = args == null ? 0 : args.Length;
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var methods = type.GetMethods(Instance | BindingFlags.DeclaredOnly);
                for (var index = 0; index < methods.Length; index++)
                {
                    if (methods[index].Name != name || methods[index].GetParameters().Length != parameterCount)
                    {
                        continue;
                    }

                    return methods[index].Invoke(target, args);
                }
            }

            throw new MissingMethodException(target.GetType().Name, name);
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                var field = current.GetField(name, Instance);
                if (field != null)
                {
                    return field;
                }
            }

            throw new MissingFieldException(type.Name, name);
        }
    }
}
