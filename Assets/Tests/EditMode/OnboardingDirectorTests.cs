using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Gameplay.Onboarding;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class OnboardingDirectorTests
    {
        // ----------------------------------------------------
        // @doc
        //      首关依序接收四种真人输入，每步完成即存档并停留。
        // @end
        // ----------------------------------------------------
        [Test]
        public void TutorialRunsInOrderAndPersistsAtTheStartOfLinger()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            var hints = new List<OnboardingStepId?>();
            director.HintChanged += hint => hints.Add(hint?.Id);

            director.NotifyLevelStarted(2);
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyLevelStarted(1);
            director.ObserveTutorialInput(0.1f, true, true, true, 1f);
            director.ObserveTutorialInput(1f, false, false, false, 0.3f);
            Assert.That(store.WriteCount, Is.Zero);
            director.ObserveTutorialInput(-1f, false, false, false, 0.3f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.Move)), Is.True);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Move));
            Assert.That(director.IsTutorialLingering, Is.True);

            director.ObserveTutorialInput(0f, true, true, true, TutorialSequence.StepLingerSeconds);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Attack));
            Assert.That(store.WriteCount, Is.EqualTo(1));
            director.ObserveTutorialInput(0f, true, false, false, 0f);
            director.ObserveTutorialInput(0f, false, false, false, TutorialSequence.StepLingerSeconds);
            director.ObserveTutorialInput(0f, false, true, false, 0f);
            director.ObserveTutorialInput(0f, false, false, false, TutorialSequence.StepLingerSeconds);
            director.ObserveTutorialInput(0f, false, false, true, 0f);
            director.ObserveTutorialInput(0f, false, false, false, TutorialSequence.StepLingerSeconds);

            Assert.That(store.WriteCount, Is.EqualTo(4));
            Assert.That(hints, Is.EqualTo(new OnboardingStepId?[]
            {
                OnboardingStepId.Move, OnboardingStepId.Attack, OnboardingStepId.Dash, OnboardingStepId.Parry, null
            }));
            var resumed = new OnboardingDirector(store);
            resumed.NotifyLevelStarted(1);
            Assert.That(resumed.CurrentHint, Is.Null);
        }

        // ----------------------------------------------------
        // @doc
        //      升级和濒危提示依优先级抢占，并恢复原有计时。
        // @end
        // ----------------------------------------------------
        [Test]
        public void ModalAndUrgentHintsPreemptAndResumeTheQueue()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyLevelStarted(1);
            director.NotifyEliteSpawned();
            director.TickVisibleHint(2f);
            director.NotifyStyleSwitched();
            director.NotifyBossSpawned();
            director.NotifyLowHp();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.LowHealth));
            director.NotifyLevelUpChoiceShown();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstUpgrade));
            Assert.That(director.CurrentHint.PausesGame, Is.True);

            director.TickVisibleHint(10f);
            director.ObserveTutorialInput(1f, true, true, true, 1f);
            Assert.That(store.WriteCount, Is.Zero);
            director.NotifyLevelUpChoiceSelected();
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyLevelUpChoiceClosed();

            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.LowHealth));
            director.TickVisibleHint(3f);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstBoss));
            director.TickVisibleHint(3f);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstElite));
            director.TickVisibleHint(1f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.FirstElite)), Is.True);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstStyleSwitch));
            director.TickVisibleHint(3f);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Move));
            Assert.That(store.IsSeen(Key(OnboardingStepId.Move)), Is.False);

            // 后续升级面板仍遮住战斗纸条。
            director.NotifyLevelUpChoiceShown();
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyLevelUpChoiceClosed();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Move));
        }

        // ----------------------------------------------------
        // @doc
        //      重复通知不刷新计时，完成的提示不会在另一局再出现。
        // @end
        // ----------------------------------------------------
        [Test]
        public void ARepeatedTriggerDoesNotDuplicateOrRestartTheHint()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            int changes = 0;
            director.HintChanged += _ => changes++;
            director.NotifyLevelStarted(2);
            director.NotifyBossSpawned();
            director.TickVisibleHint(2f);
            director.NotifyBossSpawned();
            director.TickVisibleHint(1f);

            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(changes, Is.EqualTo(2));
            Assert.That(store.WriteCount, Is.EqualTo(1));
            var resumed = new OnboardingDirector(store);
            resumed.NotifyLevelStarted(2);
            resumed.NotifyBossSpawned();
            Assert.That(resumed.CurrentHint, Is.Null);
        }

        // ----------------------------------------------------
        // @doc
        //      目标离场、升级取消和离局均撤下未完成提醒。
        // @end
        // ----------------------------------------------------
        [Test]
        public void ExpiredBattleHintsCanTriggerAgain()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyLevelStarted(2);
            director.NotifyEliteSpawned();
            director.NotifyBossSpawned();
            director.NotifyLowHp();
            director.NotifyLevelUpChoiceShown();
            director.NotifyEliteRemoved();
            director.NotifyBossRemoved();
            director.NotifyHealthRecovered();
            director.NotifyLevelUpChoiceClosed();

            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(store.WriteCount, Is.Zero);
            director.NotifyBossSpawned();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstBoss));
            director.NotifyLevelEnded();
            Assert.That(director.CurrentHint, Is.Null);
            director.TickVisibleHint(9f);
            Assert.That(store.WriteCount, Is.Zero);
        }

        // ----------------------------------------------------
        // @doc
        //      暂停或其他覆盖面板打开时，隐藏纸条并暂停计时。
        // @end
        // ----------------------------------------------------
        [Test]
        public void SuspendedPresentationDoesNotAccumulateVisibleTime()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyLevelStarted(2);
            director.NotifyLowHp();
            director.TickVisibleHint(2f);
            director.SetPresentationSuspended(true);
            director.TickVisibleHint(20f);
            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(store.WriteCount, Is.Zero);

            director.SetPresentationSuspended(false);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.LowHealth));
            director.TickVisibleHint(1f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.LowHealth)), Is.True);
        }

        // ----------------------------------------------------
        // @doc
        //      局外提示只在相应页面出现，真实到访与点亮分别存档。
        // @end
        // ----------------------------------------------------
        [Test]
        public void MenuAndTalentRequireTheirActualActions()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen);
            Assert.That(director.CurrentHint, Is.Null);

            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            director.NotifyTalentPointGained();
            director.NotifyAchievementCompleted();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.MainMenu));
            director.NotifyStartBattleSelected();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.FirstTalentPoint));
            director.NotifyTalentSpent();
            Assert.That(store.IsSeen(Key(OnboardingStepId.TalentTree)), Is.False);

            director.NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen, canSpendTalent: false);
            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(store.IsSeen(Key(OnboardingStepId.FirstTalentPoint)), Is.True);
            director.NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen, canSpendTalent: true);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.TalentTree));
            director.NotifyMenuOpened(OnboardingCatalog.OtherScreen);
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyMenuOpened(OnboardingCatalog.TalentTreeScreen, canSpendTalent: true);
            director.NotifyTalentSpent();
            Assert.That(store.IsSeen(Key(OnboardingStepId.TalentTree)), Is.True);
            Assert.That(director.CurrentHint, Is.Null);

            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Achievement));
            director.NotifyMenuOpened(OnboardingCatalog.AchievementsScreen);
            Assert.That(store.IsSeen(Key(OnboardingStepId.Achievement)), Is.True);
            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            Assert.That(director.CurrentHint, Is.Null);
        }

        // ----------------------------------------------------
        // @doc
        //      局外奖励可以在结算时入队，完成事件可兑现被抢占的提示。
        // @end
        // ----------------------------------------------------
        [Test]
        public void MetaRewardsWaitForTheirPagesAndQueuedVisitsCanComplete()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyLevelStarted(2);
            director.NotifyAchievementCompleted();
            director.NotifyStyleUnlocked();
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyLevelEnded();
            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.MainMenu));
            director.NotifyMenuOpened(OnboardingCatalog.AchievementsScreen);
            Assert.That(store.IsSeen(Key(OnboardingStepId.Achievement)), Is.True);

            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            director.NotifyStartBattleSelected();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.StyleUnlocked));
            director.TickVisibleHint(20f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.StyleUnlocked)), Is.False);
            director.NotifyMenuOpened(OnboardingCatalog.StylesScreen);
            director.TickVisibleHint(3f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.StyleUnlocked)), Is.True);
        }

        // ----------------------------------------------------
        // @doc
        //      第二章在查看地图后完成，无尽等独立的入口事件。
        // @end
        // ----------------------------------------------------
        [Test]
        public void ChapterAndEndlessHaveIndependentCompletion()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            director.NotifyStartBattleSelected();
            director.NotifyChapterCleared(2);
            Assert.That(director.CurrentHint, Is.Null);
            director.NotifyChapterCleared(1);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.ChapterCleared));
            director.TickVisibleHint(20f);
            director.NotifyMenuOpened(OnboardingCatalog.StageSelectScreen);
            director.NotifyChapterViewed(1);
            director.TickVisibleHint(20f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.ChapterCleared)), Is.False);
            director.NotifyChapterViewed(2);
            director.TickVisibleHint(3f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.ChapterCleared)), Is.True);
            Assert.That(director.CurrentHint, Is.Null);

            director.NotifyEndlessUnlocked();
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.EndlessUnlocked));
            director.NotifyMenuOpened(OnboardingCatalog.EndlessScreen);
            Assert.That(store.IsSeen(Key(OnboardingStepId.EndlessUnlocked)), Is.True);
        }

        // ----------------------------------------------------
        // @doc
        //      全局跳过持久屏蔽所有事件，重看清除新旧进度。
        // @end
        // ----------------------------------------------------
        [Test]
        public void SkipSurvivesRestartAndResetReplaysFromTheBeginning()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store, legacyTutorialStep: 2);
            director.NotifyLevelStarted(1);
            director.NotifyLowHp();
            director.SkipAll();
            director.NotifyLevelUpChoiceShown();
            director.NotifyLevelUpChoiceSelected();
            director.NotifyStyleUnlocked();
            Assert.That(director.CurrentHint, Is.Null);

            var resumed = new OnboardingDirector(store, legacyTutorialStep: 2);
            resumed.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            resumed.NotifyLevelStarted(1);
            Assert.That(resumed.CurrentHint, Is.Null);
            Assert.That(store.WriteCount, Is.EqualTo(3));

            resumed.ResetAll();
            Assert.That(store.ResetCount, Is.EqualTo(1));
            Assert.That(store.IsSeen(OnboardingCatalog.SkipKey), Is.False);
            Assert.That(store.IsSeen(Key(OnboardingStepId.Move)), Is.False);
            resumed.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            Assert.That(resumed.CurrentHint.Id, Is.EqualTo(OnboardingStepId.MainMenu));
            resumed.NotifyLevelStarted(1);
            Assert.That(resumed.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Move));
        }

        // ----------------------------------------------------
        // @doc
        //      从合法和越界的旧档整数迁移，之后只读新完成键即可续教。
        // @end
        // ----------------------------------------------------
        [TestCase(-10, 0, OnboardingStepId.Move)]
        [TestCase(0, 0, OnboardingStepId.Move)]
        [TestCase(1, 1, OnboardingStepId.Attack)]
        [TestCase(2, 2, OnboardingStepId.Dash)]
        [TestCase(3, 3, OnboardingStepId.Parry)]
        [TestCase(4, 4, null)]
        [TestCase(90, 4, null)]
        public void LegacyStepMigratesAsCompletedPrefix(int legacyStep, int expectedCount, OnboardingStepId? next)
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store, legacyTutorialStep: legacyStep);
            director.NotifyLevelStarted(2);
            Assert.That(store.WriteCount, Is.Zero);
            director.NotifyLevelStarted(1);
            Assert.That(store.WriteCount, Is.EqualTo(expectedCount));
            Assert.That(director.CurrentHint?.Id, Is.EqualTo(next));

            var resumed = new OnboardingDirector(store);
            resumed.NotifyLevelStarted(1);
            Assert.That(resumed.CurrentHint?.Id, Is.EqualTo(next));
            Assert.That(store.WriteCount, Is.EqualTo(expectedCount));
        }

        // ----------------------------------------------------
        // @doc
        //      新档已经超过旧步数时，从新档继续且不重复写入。
        // @end
        // ----------------------------------------------------
        [Test]
        public void MigrationDoesNotRegressModernProgress()
        {
            var store = new TestStore();
            store.MarkSeen(Key(OnboardingStepId.Move));
            store.MarkSeen(Key(OnboardingStepId.Attack));
            store.MarkSeen(Key(OnboardingStepId.Dash));

            var director = new OnboardingDirector(store, legacyTutorialStep: 1);
            director.NotifyLevelStarted(1);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Parry));
            Assert.That(store.WriteCount, Is.EqualTo(3));
        }

        // ----------------------------------------------------
        // @doc
        //      机器人事件、输入、跳过和重置均不改存档。
        // @end
        // ----------------------------------------------------
        [Test]
        public void AutomatedModeDoesNotShowHintsOrWriteProgress()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store, automated: true, legacyTutorialStep: 2);
            director.HintChanged += _ => Assert.Fail("脚本模式不应显示提示");
            director.NotifyMenuOpened(OnboardingCatalog.MainMenuScreen);
            director.NotifyLevelStarted(1);
            director.ObserveTutorialInput(1f, true, true, true, 5f);
            director.NotifyLevelUpChoiceShown();
            director.NotifyLevelUpChoiceSelected();
            director.NotifyLevelUpChoiceClosed();
            director.NotifyStyleSwitched();
            director.NotifyBossSpawned();
            director.NotifyEliteSpawned();
            director.NotifyLowHp();
            director.NotifyTalentPointGained();
            director.NotifyStyleUnlocked();
            director.NotifyAchievementCompleted();
            director.NotifyChapterCleared(1);
            director.NotifyEndlessUnlocked();
            director.TickVisibleHint(20f);
            director.SkipAll();
            director.ResetAll();

            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(store.WriteCount, Is.Zero);
            Assert.That(store.ResetCount, Is.Zero);
        }

        // ----------------------------------------------------
        // @doc
        //      运行中接管和归还真人输入，保留初阵已累计的部分。
        // @end
        // ----------------------------------------------------
        [Test]
        public void ScriptedInputCanTakeOverWithoutCompletingHumanTutorial()
        {
            var store = new TestStore();
            var director = new OnboardingDirector(store);
            director.NotifyLevelStarted(1);
            director.ObserveTutorialInput(1f, false, false, false, 0.3f);
            director.SetAutomated(true);
            director.ObserveTutorialInput(1f, true, true, true, 20f);
            director.NotifyBossSpawned();
            Assert.That(director.CurrentHint, Is.Null);
            Assert.That(store.WriteCount, Is.Zero);

            director.SetAutomated(false);
            Assert.That(director.CurrentHint.Id, Is.EqualTo(OnboardingStepId.Move));
            director.ObserveTutorialInput(1f, false, false, false, 0.3f);
            Assert.That(store.IsSeen(Key(OnboardingStepId.Move)), Is.True);
        }

        // ----------------------------------------------------
        // @doc
        //      每一步都有不同的存档键和两套合规中文对白。
        // @end
        // ----------------------------------------------------
        [Test]
        public void CatalogHasUniqueKeysAndShortChineseCopy()
        {
            var keys = new HashSet<string>();
            var ids = new HashSet<OnboardingStepId>();
            foreach (var step in OnboardingCatalog.All)
            {
                Assert.That(keys.Add(step.OnceKey), Is.True);
                Assert.That(ids.Add(step.Id), Is.True);
                Assert.That(step.TargetControl, Is.Not.Empty);
                foreach (var scheme in new[] { InputScheme.Keyboard, InputScheme.Touch })
                {
                    Assert.That(step.TextFor(scheme), Does.Match("^[一-龥，。！？、：]{1,20}$"), step.Id.ToString());
                }
            }

            Assert.That(ids.Count, Is.EqualTo(Enum.GetValues(typeof(OnboardingStepId)).Length));
            Assert.That(keys.Contains(OnboardingCatalog.SkipKey), Is.False);
        }

        // ----------------------------------------------------
        // @doc
        //      读取测试步骤的存档键。
        // @end
        // ----------------------------------------------------
        private static string Key(OnboardingStepId id) => OnboardingCatalog.Get(id).OnceKey;

        private sealed class TestStore : IOnboardingStore
        {
            private readonly HashSet<string> _keys = new HashSet<string>(); // 引导完成键
            public int WriteCount { get; private set; } // 累计写入调用次数
            public int ResetCount { get; private set; } // 累计重置调用次数

            // ----------------------------------------------------
            // @doc
            //      查询内存中的完成键。
            // @end
            // ----------------------------------------------------
            public bool IsSeen(string key) => _keys.Contains(key);

            // ----------------------------------------------------
            // @doc
            //      记录完成键，并记录每次写入。
            // @end
            // ----------------------------------------------------
            public void MarkSeen(string key)
            {
                _keys.Add(key);
                WriteCount++;
            }

            // ----------------------------------------------------
            // @doc
            //      清空测试用完成键，并记录重置。
            // @end
            // ----------------------------------------------------
            public void ResetAll()
            {
                _keys.Clear();
                ResetCount++;
            }
        }
    }
}
