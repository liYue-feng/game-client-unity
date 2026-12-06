using System;
using System.Collections.Generic;
using Game.Gameplay;

namespace Game.Gameplay.Onboarding
{
    /// <summary>从游戏事件选择一条可展示提示，记录已完成的进度。</summary>
    public sealed class OnboardingDirector
    {
        private sealed class PendingHint
        {
            public OnboardingStep Step { get; } // 对应的引导步骤
            public float VisibleSeconds { get; set; } // 累计可见时间

            // ----------------------------------------------------
            // @doc
            //      为一次尚未完成的提示记录独立的显示时间。
            // @end
            // ----------------------------------------------------
            public PendingHint(OnboardingStep step)
            {
                Step = step;
            }
        }

        private readonly IOnboardingStore _store; // 已完成引导与跳过状态
        private readonly List<PendingHint> _pending = new List<PendingHint>(); // 按触发先后保存
        private PendingHint _current; // 当前可见的队列项
        private TutorialSequence _tutorial; // 本局的初阵动作序列
        private OnboardingContext _context; // 当前前台场景或页面
        private int _legacyTutorialStep; // 等待迁移的初阵整数进度
        private int _activeLevel; // 本局的全局关卡号
        private int _viewedChapter; // 当前在选关中查看的章节
        private bool _automated; // 脚本正在供给输入
        private bool _presentationSuspended; // 暂停或面板覆盖时暂时隐藏
        private bool _levelUpOpen; // 升级面板处于前台

        private bool CanGuide => !_automated && !_store.IsSeen(OnboardingCatalog.SkipKey); // 真人且未全局跳过

        public OnboardingStep CurrentHint => _current?.Step; // 当前展示提示，空表示隐藏
        public bool IsTutorialLingering => _tutorial?.IsLingering == true && CurrentHint != null &&
            IsTutorialStep(CurrentHint.Id); // 当前纸条显示初阵完成反馈
        public event Action<OnboardingStep> HintChanged; // 当前纸条变换时通知展示层

        // ----------------------------------------------------
        // @doc
        //      注入引导存档和旧整数进度，首次真人进入初阵时迁移。
        // @end
        // ----------------------------------------------------
        public OnboardingDirector(IOnboardingStore store, bool automated = false, int legacyTutorialStep = 0)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _automated = automated;
            _legacyTutorialStep = Math.Max(0, Math.Min((int)TutorialStep.Done, legacyTutorialStep));
        }

        // ----------------------------------------------------
        // @doc
        //      开始新一局，第一关从已保存的初阵步骤接续。
        // @end
        // ----------------------------------------------------
        public void NotifyLevelStarted(int level)
        {
            if (level < 1)
            {
                return;
            }

            ClearBattleHints();
            _activeLevel = level;
            _context = OnboardingContext.Battle;
            StartTutorialIfNeeded();
            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      退出本局并撤下战斗提示，保留待展示的局外提示。
        // @end
        // ----------------------------------------------------
        public void NotifyLevelEnded()
        {
            ClearBattleHints();
            if (_context == OnboardingContext.Battle)
            {
                _context = OnboardingContext.None;
            }

            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      按真实输入推进当前初阵步骤，保留原教学的动作与停留规则。
        // @end
        // ----------------------------------------------------
        public void ObserveTutorialInput(float move, bool attack, bool dash, bool parry, float deltaTime)
        {
            if (_tutorial == null || _tutorial.IsDone || !CanGuide ||
                CurrentHint?.Id != OnboardingCatalog.TutorialSteps[(int)_tutorial.Current])
            {
                return;
            }

            var previous = _tutorial.Current;
            bool wasLingering = _tutorial.IsLingering;
            _tutorial.Observe(move, attack, dash, parry, deltaTime);
            var completedId = OnboardingCatalog.TutorialSteps[(int)previous];
            if (!wasLingering && _tutorial.IsLingering)
            {
                _store.MarkSeen(OnboardingCatalog.Get(completedId).OnceKey);
            }

            if (_tutorial.Current != previous)
            {
                _pending.RemoveAll(hint => hint.Step.Id == completedId);
                QueueTutorialStep();
                RefreshHint();
            }
        }

        // ----------------------------------------------------
        // @doc
        //      升级面板出现后，限制战斗提示只覆盖当前三选一。
        // @end
        // ----------------------------------------------------
        public void NotifyLevelUpChoiceShown()
        {
            if (_context != OnboardingContext.Battle)
            {
                return;
            }

            _levelUpOpen = true;
            Trigger(OnboardingStepId.FirstUpgrade);
        }

        // ----------------------------------------------------
        // @doc
        //      升级实际应用后完成当前三选一提示。
        // @end
        // ----------------------------------------------------
        public void NotifyLevelUpChoiceSelected()
        {
            if (_levelUpOpen)
            {
                Complete(OnboardingStepId.FirstUpgrade);
                RefreshHint();
            }
        }

        // ----------------------------------------------------
        // @doc
        //      撤下已关闭的升级提示并恢复战斗队列。
        // @end
        // ----------------------------------------------------
        public void NotifyLevelUpChoiceClosed()
        {
            _levelUpOpen = false;
            Withdraw(OnboardingStepId.FirstUpgrade);
        }

        // ----------------------------------------------------
        // @doc
        //      玩家成功换流派后提示专属资源。
        // @end
        // ----------------------------------------------------
        public void NotifyStyleSwitched() => TriggerBattle(OnboardingStepId.FirstStyleSwitch);

        // ----------------------------------------------------
        // @doc
        //      精英入场后给出应对提醒。
        // @end
        // ----------------------------------------------------
        public void NotifyEliteSpawned() => TriggerBattle(OnboardingStepId.FirstElite);

        // ----------------------------------------------------
        // @doc
        //      最后一只精英离场时撤下未完成提醒。
        // @end
        // ----------------------------------------------------
        public void NotifyEliteRemoved() => Withdraw(OnboardingStepId.FirstElite);

        // ----------------------------------------------------
        // @doc
        //      墨兽入场后给出阶段机制提示。
        // @end
        // ----------------------------------------------------
        public void NotifyBossSpawned() => TriggerBattle(OnboardingStepId.FirstBoss);

        // ----------------------------------------------------
        // @doc
        //      墨兽离场时撤下未完成提醒。
        // @end
        // ----------------------------------------------------
        public void NotifyBossRemoved() => Withdraw(OnboardingStepId.FirstBoss);

        // ----------------------------------------------------
        // @doc
        //      血量跌至低血区间时给出保命提醒。
        // @end
        // ----------------------------------------------------
        public void NotifyLowHp() => TriggerBattle(OnboardingStepId.LowHealth);

        // ----------------------------------------------------
        // @doc
        //      生命恢复到低血线以上时撤下未完成提醒。
        // @end
        // ----------------------------------------------------
        public void NotifyHealthRecovered() => Withdraw(OnboardingStepId.LowHealth);

        // ----------------------------------------------------
        // @doc
        //      根据实际盖在前台的局外页面切换提示，记录到访动作。
        // @end
        // ----------------------------------------------------
        public void NotifyMenuOpened(string screen, bool canSpendTalent = true)
        {
            if (_context == OnboardingContext.Battle)
            {
                ClearBattleHints();
            }

            if (screen != OnboardingCatalog.StageSelectScreen || _context != OnboardingContext.StageSelect)
            {
                _viewedChapter = 0;
            }

            switch (screen)
            {
                case OnboardingCatalog.MainMenuScreen:
                    _context = OnboardingContext.MainMenu;
                    Enqueue(OnboardingStepId.MainMenu);
                    break;
                case OnboardingCatalog.StageSelectScreen:
                    _context = OnboardingContext.StageSelect;
                    break;
                case OnboardingCatalog.TalentTreeScreen:
                    _context = OnboardingContext.TalentTree;
                    Complete(OnboardingStepId.FirstTalentPoint);
                    if (canSpendTalent && CanGuide && _store.IsSeen(OnboardingCatalog.Get(OnboardingStepId.FirstTalentPoint).OnceKey))
                    {
                        Enqueue(OnboardingStepId.TalentTree);
                    }
                    else
                    {
                        _pending.RemoveAll(hint => hint.Step.Id == OnboardingStepId.TalentTree);
                    }

                    break;
                case OnboardingCatalog.StylesScreen:
                    _context = OnboardingContext.Styles;
                    break;
                case OnboardingCatalog.AchievementsScreen:
                    _context = OnboardingContext.None;
                    Complete(OnboardingStepId.Achievement);
                    break;
                case OnboardingCatalog.EndlessScreen:
                    _context = OnboardingContext.None;
                    Complete(OnboardingStepId.EndlessUnlocked);
                    break;
                default:
                    _context = OnboardingContext.None;
                    break;
            }

            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      开始战斗按钮或选关确认出战后记录启程。
        // @end
        // ----------------------------------------------------
        public void NotifyStartBattleSelected()
        {
            if (_context == OnboardingContext.MainMenu || _context == OnboardingContext.StageSelect)
            {
                Complete(OnboardingStepId.MainMenu);
                RefreshHint();
            }
        }

        // ----------------------------------------------------
        // @doc
        //      已有确认的胜利且持有可用天赋点时，排入天赋树入口提示。
        // @end
        // ----------------------------------------------------
        public void NotifyTalentPointGained()
        {
            Enqueue(OnboardingStepId.FirstTalentPoint);
            if (_context == OnboardingContext.TalentTree)
            {
                // 已打开的天赋树由宿主使用最新可消费状态重发页面事件。
                Complete(OnboardingStepId.FirstTalentPoint);
            }

            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      在天赋页成功修习后记录点亮步骤。
        // @end
        // ----------------------------------------------------
        public void NotifyTalentSpent()
        {
            if (_context == OnboardingContext.TalentTree)
            {
                Complete(OnboardingStepId.TalentTree);
                RefreshHint();
            }
        }

        // ----------------------------------------------------
        // @doc
        //      新增非默认流派后排入引导。
        // @end
        // ----------------------------------------------------
        public void NotifyStyleUnlocked() => Trigger(OnboardingStepId.StyleUnlocked);

        // ----------------------------------------------------
        // @doc
        //      成就实际达成后排入成就册入口提示。
        // @end
        // ----------------------------------------------------
        public void NotifyAchievementCompleted() => Trigger(OnboardingStepId.Achievement);

        // ----------------------------------------------------
        // @doc
        //      第一章通关且第二章可进时排入章节提示。
        // @end
        // ----------------------------------------------------
        public void NotifyChapterCleared(int chapter)
        {
            if (chapter == 1)
            {
                Trigger(OnboardingStepId.ChapterCleared);
            }
        }

        // ----------------------------------------------------
        // @doc
        //      记录选关页当前章节，确定第二章提示何时开始计时。
        // @end
        // ----------------------------------------------------
        public void NotifyChapterViewed(int chapter)
        {
            if (_context == OnboardingContext.StageSelect)
            {
                _viewedChapter = chapter;
            }
        }

        // ----------------------------------------------------
        // @doc
        //      无尽入口实际开放后排入提示。
        // @end
        // ----------------------------------------------------
        public void NotifyEndlessUnlocked() => Trigger(OnboardingStepId.EndlessUnlocked);

        // ----------------------------------------------------
        // @doc
        //      累计已展示的纸条时间，完成无需操作的提醒。
        // @end
        // ----------------------------------------------------
        public void TickVisibleHint(float deltaTime)
        {
            if (_current == null || !(deltaTime > 0f))
            {
                return;
            }

            var step = _current.Step;
            if (step.RequiredVisibleSeconds <= 0f ||
                (step.Id == OnboardingStepId.StyleUnlocked && _context != OnboardingContext.Styles) ||
                (step.Id == OnboardingStepId.ChapterCleared &&
                    (_context != OnboardingContext.StageSelect || _viewedChapter != 2)))
            {
                return;
            }

            _current.VisibleSeconds += deltaTime;
            if (_current.VisibleSeconds >= step.RequiredVisibleSeconds)
            {
                Complete(step.Id);
                RefreshHint();
            }
        }

        // ----------------------------------------------------
        // @doc
        //      汇总遮挡状态，遮挡时隐藏纸条并暂停观察。
        // @end
        // ----------------------------------------------------
        public void SetPresentationSuspended(bool suspended)
        {
            _presentationSuspended = suspended;
            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      按输入来源切换自动模式，恢复真人时从已有初阵进度接续。
        // @end
        // ----------------------------------------------------
        public void SetAutomated(bool automated)
        {
            if (_automated == automated)
            {
                return;
            }

            _automated = automated;
            if (automated)
            {
                _pending.RemoveAll(hint => hint.Step.Contexts == OnboardingContext.Battle &&
                    !IsTutorialStep(hint.Step.Id));
            }
            else
            {
                StartTutorialIfNeeded();
            }

            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      迁移旧档的完成前缀，并加载第一条仍需学习的初阵步骤。
        // @end
        // ----------------------------------------------------
        private void StartTutorialIfNeeded()
        {
            if (!CanGuide || _activeLevel != 1 || _tutorial != null)
            {
                return;
            }

            for (int index = 0; index < _legacyTutorialStep; index++)
            {
                var key = OnboardingCatalog.Get(OnboardingCatalog.TutorialSteps[index]).OnceKey;
                if (!_store.IsSeen(key))
                {
                    _store.MarkSeen(key);
                }
            }

            _legacyTutorialStep = 0;
            _tutorial = new TutorialSequence(0);
            QueueTutorialStep();
        }

        // ----------------------------------------------------
        // @doc
        //      从当前初阵步骤开始，跳过所有已保存的操作。
        // @end
        // ----------------------------------------------------
        private void QueueTutorialStep()
        {
            int next = (int)_tutorial.Current;
            while (next < OnboardingCatalog.TutorialSteps.Count &&
                _store.IsSeen(OnboardingCatalog.Get(OnboardingCatalog.TutorialSteps[next]).OnceKey))
            {
                next++;
            }

            if (next != (int)_tutorial.Current)
            {
                _tutorial = new TutorialSequence(next);
            }

            if (!_tutorial.IsDone)
            {
                Enqueue(OnboardingCatalog.TutorialSteps[next]);
            }
        }

        // ----------------------------------------------------
        // @doc
        //      识别由旧教学顺序驱动的四种操作。
        // @end
        // ----------------------------------------------------
        private static bool IsTutorialStep(OnboardingStepId id)
        {
            return id == OnboardingStepId.Move || id == OnboardingStepId.Attack ||
                id == OnboardingStepId.Dash || id == OnboardingStepId.Parry;
        }

        // ----------------------------------------------------
        // @doc
        //      只在战斗上下文接收战斗提醒。
        // @end
        // ----------------------------------------------------
        private void TriggerBattle(OnboardingStepId id)
        {
            if (_context == OnboardingContext.Battle)
            {
                Trigger(id);
            }
        }

        // ----------------------------------------------------
        // @doc
        //      接收一次触发并更新当前纸条。
        // @end
        // ----------------------------------------------------
        private void Trigger(OnboardingStepId id)
        {
            Enqueue(id);
            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      按到达顺序保留待展示提示，过滤已完成与重复触发。
        // @end
        // ----------------------------------------------------
        private void Enqueue(OnboardingStepId id)
        {
            if (!CanGuide)
            {
                return;
            }

            var step = OnboardingCatalog.Get(id);
            if (!_store.IsSeen(step.OnceKey) && !_pending.Exists(hint => hint.Step.Id == id))
            {
                _pending.Add(new PendingHint(step));
            }
        }

        // ----------------------------------------------------
        // @doc
        //      按完成事件存档，即使对应步骤被更高优先级的纸条盖住。
        // @end
        // ----------------------------------------------------
        private void Complete(OnboardingStepId id)
        {
            if (!CanGuide)
            {
                return;
            }

            int index = _pending.FindIndex(hint => hint.Step.Id == id);
            if (index >= 0)
            {
                _store.MarkSeen(_pending[index].Step.OnceKey);
                _pending.RemoveAt(index);
            }
        }

        // ----------------------------------------------------
        // @doc
        //      结束已经失效的提示，保留下一次触发机会。
        // @end
        // ----------------------------------------------------
        private void Withdraw(OnboardingStepId id)
        {
            _pending.RemoveAll(hint => hint.Step.Id == id);
            RefreshHint();
        }

        // ----------------------------------------------------
        // @doc
        //      丢弃上一局战斗上下文和未完成的战斗提示。
        // @end
        // ----------------------------------------------------
        private void ClearBattleHints()
        {
            _activeLevel = 0;
            _levelUpOpen = false;
            _tutorial = null;
            _pending.RemoveAll(hint => hint.Step.Contexts == OnboardingContext.Battle);
        }

        // ----------------------------------------------------
        // @doc
        //      选出当前可展示的最高优先级提示，同优先级保持到达顺序。
        // @end
        // ----------------------------------------------------
        private void RefreshHint()
        {
            PendingHint next = null;
            if (!_presentationSuspended && CanGuide)
            {
                foreach (var hint in _pending)
                {
                    var step = hint.Step;
                    if ((step.Contexts & _context) == 0 ||
                        (_levelUpOpen && _context == OnboardingContext.Battle && step.Id != OnboardingStepId.FirstUpgrade))
                    {
                        continue;
                    }

                    if (next == null || step.Priority > next.Step.Priority)
                    {
                        next = hint;
                    }
                }
            }

            if (!ReferenceEquals(next, _current))
            {
                _current = next;
                HintChanged?.Invoke(CurrentHint);
            }
        }

        public void SkipAll()
        {
            if (CanGuide)
            {
                _store.MarkSeen(OnboardingCatalog.SkipKey);
                _pending.Clear();
                _tutorial = null;
                RefreshHint();
            }
        }

        public void ResetAll()
        {
            if (_automated)
            {
                return;
            }

            _store.ResetAll();
            _legacyTutorialStep = 0;
            _activeLevel = 0;
            _pending.Clear();
            _tutorial = null;
            RefreshHint();
        }
    }
}
