namespace Game.Gameplay
{
    public interface IParryResponder
    {
        void OnParried();
    }

    public enum CombatHitResult
    {
        Ignored,
        Damaged,
        Parried
    }

    public readonly struct CombatHit
    {
        public CombatHit(
            int damage,
            float knockbackDirectionX,
            float knockbackForce,
            bool isParryable,
            IParryResponder source = null,
            bool isHeavy = false)
        {
            Damage = damage;
            KnockbackDirectionX = knockbackDirectionX;
            KnockbackForce = knockbackForce;
            IsParryable = isParryable;
            Source = source;
            IsHeavy = isHeavy;
        }

        public int Damage { get; }

        public float KnockbackDirectionX { get; }

        public float KnockbackForce { get; }

        public bool IsParryable { get; }

        public IParryResponder Source { get; }

        public bool IsHeavy { get; }
    }

    /// <summary>
    /// 敌人在扣血前可以吃掉这一击。默认照常结算。
    /// </summary>
    public enum EnemyIncomingHitAction
    {
        Apply = 0,
        Negate = 1
    }
}
