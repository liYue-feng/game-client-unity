namespace Game.Gameplay
{
    public enum Chapter2GuardVerdict
    {
        Blocked = 0,
        BreakAndHit = 1,
        Hit = 2
    }

    /// <summary>
    /// 墨僧正面格挡。击退方向与面朝方向同号时，伤害来自背后。
    /// </summary>
    public static class Chapter2InkMonkGuard
    {
        public static bool IsFrontHit(int facingDirection, float knockbackDirectionX)
        {
            var facing = facingDirection < 0 ? -1 : 1;
            return knockbackDirectionX * facing <= 0f;
        }

        public static Chapter2GuardVerdict Evaluate(bool guardBroken, bool fromFront, bool isHeavy)
        {
            if (guardBroken || !fromFront)
            {
                return Chapter2GuardVerdict.Hit;
            }

            return isHeavy
                ? Chapter2GuardVerdict.BreakAndHit
                : Chapter2GuardVerdict.Blocked;
        }
    }
}
