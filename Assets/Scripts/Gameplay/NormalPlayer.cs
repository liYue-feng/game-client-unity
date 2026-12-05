using System;

namespace Game.Gameplay
{
    /// <summary>
    /// 普通玩家模拟的全部参数。难度校准只改这里，完美机器人不读这份配置。
    /// 数值说明见 docs/normal-player.md。
    /// </summary>
    public sealed class NormalPlayerProfile
    {
        public static readonly NormalPlayerProfile Default = new NormalPlayerProfile();

        /// <summary>新威胁出现后，最快多久才开始反应（秒）。</summary>
        public float ReactionDelayMinSeconds = 0.25f;

        /// <summary>新威胁出现后，最慢多久才开始反应（秒）。</summary>
        public float ReactionDelayMaxSeconds = 0.40f;

        /// <summary>每次挥剑打空的概率。打空时站在命中距离之外出招。</summary>
        public float AttackWhiffChance = 0.35f;

        /// <summary>近战可弹反前摇里，按时按下弹反的概率。</summary>
        public float ParrySuccessChance = 0.30f;

        /// <summary>范围前摇、精英重击和 Boss 前摇里，冲刺躲开的概率。</summary>
        public float TelegraphDashSuccessChance = 0.60f;

        /// <summary>为假：不会主动躲开远程攻击，箭雨照常打中。</summary>
        public bool AvoidsRangedAttacks = false;

        /// <summary>攻击盒能打到的横向距离。更远的挥砍算打空。</summary>
        public float HitRangeX = 0.72f;

        /// <summary>打空时停住的横向距离，必须大于 HitRangeX。</summary>
        public float WhiffStandoffX = 1.05f;
    }

    public enum AutoplayStimulus
    {
        None = 0,
        Melee = 1,
        Ranged = 2,
        MeleeTelegraph = 3,
        WideTelegraph = 4
    }

    /// <summary>一帧看到的威胁。脑不读场景，方便 EditMode 回放。</summary>
    public struct AutoplaySense
    {
        public bool HasThreat;
        public int ThreatId;
        public float DeltaX;
        public float DeltaY;
        public AutoplayStimulus Stimulus;
        public float Now;
        public bool Swinging;
    }

    public struct AutoplayCommand
    {
        public float Move;
        public bool Attack;
        public bool Dash;
        public bool Parry;
    }

    /// <summary>
    /// 普通玩家的决策。同一威胁只掷一次骰子：近战前摇要么弹反要么吃招，
    /// 范围前摇要么冲刺躲开要么站着吃招，远程永不主动躲。
    /// </summary>
    public sealed class NormalPlayerBrain
    {
        private readonly Func<float> _nextUnit;
        private readonly NormalPlayerProfile _profile;
        private int _threatId = int.MinValue;
        private AutoplayStimulus _stimulus;
        private bool _hasStimulus;
        private float _readyAt;
        private bool _willParry;
        private bool _willDash;
        private bool _parrySent;
        private bool _dashSent;
        private bool _whiffLatched;
        private bool _whiffing;
        private float _whiffUntil;
        private bool _wasSwinging;

        public NormalPlayerBrain(int seed, NormalPlayerProfile profile = null)
            : this(CreateUnitSource(seed), profile)
        {
        }

        public NormalPlayerBrain(Func<float> nextUnit, NormalPlayerProfile profile)
        {
            _nextUnit = nextUnit ?? throw new ArgumentNullException(nameof(nextUnit));
            _profile = profile ?? NormalPlayerProfile.Default;
        }

        public AutoplayCommand Decide(AutoplaySense sense)
        {
            if (_wasSwinging && !sense.Swinging)
            {
                _whiffLatched = false;
                _whiffing = false;
            }
            _wasSwinging = sense.Swinging;
            if (!sense.HasThreat || sense.Stimulus == AutoplayStimulus.None)
            {
                _hasStimulus = false;
                return default;
            }

            if (!_hasStimulus || sense.ThreatId != _threatId || sense.Stimulus != _stimulus)
            {
                BeginStimulus(sense);
            }

            var reacting = sense.Now + 0.0001f < _readyAt;
            var toward = sense.DeltaX >= 0f ? 1f : -1f;
            var away = -toward;
            var command = new AutoplayCommand();

            if (sense.Stimulus == AutoplayStimulus.WideTelegraph)
            {
                if (reacting || !_willDash)
                {
                    return command;
                }

                command.Move = away;
                if (!_dashSent)
                {
                    command.Dash = true;
                    _dashSent = true;
                }

                return command;
            }

            if (sense.Stimulus == AutoplayStimulus.MeleeTelegraph && _willParry)
            {
                if (reacting)
                {
                    command.Move = toward;
                    return command;
                }

                if (!_parrySent)
                {
                    command.Parry = true;
                    _parrySent = true;
                }

                return command;
            }

            if (sense.Stimulus == AutoplayStimulus.Ranged && _profile.AvoidsRangedAttacks)
            {
                command.Move = away;
                command.Dash = !reacting && !_dashSent;
                _dashSent = _dashSent || command.Dash;
                return command;
            }

            if (reacting)
            {
                command.Move = toward;
                return command;
            }

            if (sense.Swinging)
            {
                return command;
            }

            if (ConsumeWhiff(sense))
            {
                if (Math.Abs(sense.DeltaX) < _profile.WhiffStandoffX - 0.05f)
                {
                    command.Move = away;
                    return command;
                }

                command.Attack = true;
                return command;
            }

            if (Math.Abs(sense.DeltaX) <= _profile.HitRangeX && Math.Abs(sense.DeltaY) <= 0.8f)
            {
                command.Attack = true;
                return command;
            }

            command.Move = toward;
            return command;
        }

        private void BeginStimulus(AutoplaySense sense)
        {
            _hasStimulus = true;
            _threatId = sense.ThreatId;
            _stimulus = sense.Stimulus;
            _parrySent = false;
            _dashSent = false;
            _willParry = false;
            _willDash = false;
            _whiffLatched = false;
            _whiffing = false;
            var span = _profile.ReactionDelayMaxSeconds - _profile.ReactionDelayMinSeconds;
            _readyAt = sense.Now + _profile.ReactionDelayMinSeconds + Math.Max(0f, span) * Unit();
            if (sense.Stimulus == AutoplayStimulus.MeleeTelegraph)
            {
                _willParry = Unit() < _profile.ParrySuccessChance;
            }
            else if (sense.Stimulus == AutoplayStimulus.WideTelegraph)
            {
                _willDash = Unit() < _profile.TelegraphDashSuccessChance;
            }
        }

        private bool ConsumeWhiff(AutoplaySense sense)
        {
            if (_whiffing && sense.Now <= _whiffUntil)
            {
                return true;
            }

            _whiffing = false;
            if (_whiffLatched || Math.Abs(sense.DeltaX) > _profile.WhiffStandoffX + 0.4f)
            {
                return false;
            }

            _whiffLatched = true;
            _whiffing = Unit() < _profile.AttackWhiffChance;
            if (_whiffing)
            {
                _whiffUntil = sense.Now + 0.45f;
            }

            return _whiffing;
        }

        private float Unit()
        {
            var value = _nextUnit();
            if (value < 0f)
            {
                return 0f;
            }

            if (value > 1f)
            {
                return 1f;
            }

            return value;
        }

        private static Func<float> CreateUnitSource(int seed)
        {
            var random = new Random(seed);
            return () => (float)random.NextDouble();
        }
    }
}
