using System;
using System.Collections.Generic;

namespace Game.Gameplay.Onboarding
{
    public enum OnboardingStepId
    {
        Move, Attack, Dash, Parry, FirstUpgrade, FirstStyleSwitch, FirstElite,
        FirstBoss, LowHealth, MainMenu, FirstTalentPoint, TalentTree, SpendTalent,
        StyleUnlocked, Achievement, ChapterCleared
    }

    public sealed class OnboardingStep
    {
        public OnboardingStepId Id { get; }
        public string Trigger { get; }
        public string Completion { get; }
        public string KeyboardText { get; }
        public string TouchText { get; }
        public string TargetControl { get; }
        public bool PausesGame { get; }
        public string OnceKey { get; }
        public int Priority { get; }

        public OnboardingStep(OnboardingStepId id, string trigger, string completion, string keyboardText, string touchText, string targetControl, bool pausesGame, string onceKey, int priority)
        {
            Id = id; Trigger = trigger; Completion = completion; KeyboardText = keyboardText;
            TouchText = touchText; TargetControl = targetControl; PausesGame = pausesGame; OnceKey = onceKey; Priority = priority;
        }
    }

    public interface IOnboardingStore
    {
        bool IsSeen(string key);
        void MarkSeen(string key);
        void ResetAll();
        int SavedTutorialStep { get; }
        void SaveTutorialStep(int step);
    }

    public sealed class OnboardingDirector
    {
        private readonly IOnboardingStore _store;
        private readonly List<OnboardingStep> _queue = new List<OnboardingStep>();
        private readonly HashSet<OnboardingStepId> _queued = new HashSet<OnboardingStepId>();
        private readonly bool _automated;
        private int _tutorialStep;
        public OnboardingStep CurrentHint { get; private set; }
        public event Action<OnboardingStep> HintChanged;
        public OnboardingDirector(IOnboardingStore store, bool automated = false)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store)); _automated = automated;
            _tutorialStep = Math.Max(store.SavedTutorialStep, store.IsSeen("tutorial.parry") ? 4 : 0);
        }
        private void Fire(OnboardingStepId id)
        {
            if (_automated) return;
            var step = OnboardingCatalog.Get(id);
            if (step == null || _store.IsSeen(step.OnceKey) || !_queued.Add(id)) return;
            if (id == OnboardingStepId.Move && _tutorialStep > 0) return;
            _queue.Add(step); _queue.Sort((a, b) => b.Priority.CompareTo(a.Priority)); ShowNext();
        }
        private void ShowNext()
        {
            if (CurrentHint != null || _queue.Count == 0) return;
            CurrentHint = _queue[0]; _queue.RemoveAt(0); HintChanged?.Invoke(CurrentHint);
        }
        private void Complete(OnboardingStepId id)
        {
            if (CurrentHint == null || CurrentHint.Id != id) return;
            _store.MarkSeen(CurrentHint.OnceKey); _queued.Remove(id); CurrentHint = null; HintChanged?.Invoke(null); ShowNext();
        }
        public void CompleteCurrent() { if (CurrentHint != null) Complete(CurrentHint.Id); }
        public void NotifyLevelStarted(int level) { if (level == 1) Fire(new[] { OnboardingStepId.Move, OnboardingStepId.Attack, OnboardingStepId.Dash, OnboardingStepId.Parry }[Math.Min(_tutorialStep, 3)]); }
        public void NotifyTutorialStepCompleted(int step) { if (_automated) return; _tutorialStep = Math.Max(_tutorialStep, step + 1); _store.SaveTutorialStep(_tutorialStep); Complete((OnboardingStepId)step); }
        public void NotifyLevelUpChoiceShown() => Fire(OnboardingStepId.FirstUpgrade);
        public void NotifyStyleSwitched() => Fire(OnboardingStepId.FirstStyleSwitch);
        public void NotifyEliteSpawned() => Fire(OnboardingStepId.FirstElite);
        public void NotifyBossSpawned() => Fire(OnboardingStepId.FirstBoss);
        public void NotifyLowHp() => Fire(OnboardingStepId.LowHealth);
        public void NotifyMenuOpened(string screen) { if (screen == "MainMenu") Fire(OnboardingStepId.MainMenu); if (screen == "TalentTree") Fire(OnboardingStepId.TalentTree); }
        public void NotifyTalentPointGained() => Fire(OnboardingStepId.FirstTalentPoint);
        public void NotifyStyleUnlocked() => Fire(OnboardingStepId.StyleUnlocked);
        public void NotifyAchievementCompleted() => Fire(OnboardingStepId.Achievement);
        public void NotifyChapterCleared() => Fire(OnboardingStepId.ChapterCleared);
        public void SkipAll() { if (_automated) return; _queue.Clear(); _queued.Clear(); CurrentHint = null; _store.MarkSeen(OnboardingCatalog.SkipKey); HintChanged?.Invoke(null); }
        public void ResetAll() { _store.ResetAll(); _tutorialStep = 0; _queue.Clear(); _queued.Clear(); CurrentHint = null; HintChanged?.Invoke(null); }
    }
}
