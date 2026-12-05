using System;

namespace Game.Gameplay
{
    public enum TutorialStep
    {
        Move = 0,
        Attack = 1,
        Dash = 2,
        Parry = 3,
        Done = 4
    }

    public enum InputScheme
    {
        Keyboard,
        Touch
    }

    /// <summary>
    /// 第 1 关操作指引的纯逻辑：移动 → 攻击 → 冲刺 → 弹反，依次用真实输入完成。
    /// 不暂停、不拦截输入，只观察玩家这一帧做了什么；进度以整数步存档，中途退出下次接着教。
    /// </summary>
    public sealed class TutorialSequence
    {
        /// <summary>移动需要累计按住的时长，避免误触一下就算学会。</summary>
        public const float MoveSecondsRequired = 0.6f;
        /// <summary>完成一步后停留片刻再换下一条提示，让玩家看见"已完成"的反馈。</summary>
        public const float StepLingerSeconds = 0.8f;

        private float _moveSeconds;
        private float _linger;

        public TutorialSequence(int savedStep)
        {
            Current = (TutorialStep)Math.Max(0, Math.Min((int)TutorialStep.Done, savedStep));
        }

        public TutorialStep Current { get; private set; }
        public bool IsDone => Current == TutorialStep.Done;
        /// <summary>刚完成一步、正在停留展示完成反馈。</summary>
        public bool IsLingering => _linger > 0f;
        public event Action<TutorialStep> StepCompleted;

        public void Observe(float move, bool attack, bool dash, bool parry, float deltaTime)
        {
            if (IsDone)
            {
                return;
            }

            if (_linger > 0f)
            {
                _linger -= Math.Max(0f, deltaTime);
                if (_linger <= 0f)
                {
                    _linger = 0f;
                    Current = Current + 1;
                }

                return;
            }

            var completed = false;
            switch (Current)
            {
                case TutorialStep.Move:
                    if (Math.Abs(move) > 0.1f)
                    {
                        _moveSeconds += Math.Max(0f, deltaTime);
                    }

                    completed = _moveSeconds >= MoveSecondsRequired;
                    break;
                case TutorialStep.Attack:
                    completed = attack;
                    break;
                case TutorialStep.Dash:
                    completed = dash;
                    break;
                case TutorialStep.Parry:
                    completed = parry;
                    break;
            }

            if (!completed)
            {
                return;
            }

            var step = Current;
            _linger = StepLingerSeconds;
            StepCompleted?.Invoke(step);
        }

        /// <summary>需要写入存档的步数：停留期间已算完成。</summary>
        public int PersistedStep => IsLingering ? (int)Current + 1 : (int)Current;

        public static string Hint(TutorialStep step, InputScheme scheme)
        {
            var touch = scheme == InputScheme.Touch;
            switch (step)
            {
                case TutorialStep.Move:
                    return touch ? "左半屏按住拖动，行走" : "A D 或 ← →，行走";
                case TutorialStep.Attack:
                    return touch ? "右半屏轻点，出剑" : "按 J，出剑";
                case TutorialStep.Dash:
                    return touch ? "右半屏横划，疾行闪身" : "按 L，疾行闪身";
                case TutorialStep.Parry:
                    return touch ? "右半屏长按，格挡弹反" : "按 K，格挡弹反";
                default:
                    return string.Empty;
            }
        }
    }
}
