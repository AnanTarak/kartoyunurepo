namespace PatatesJoe.Core
{
    /// <summary>A passive and its numbers. Only the values used by <see cref="Type"/> matter.</summary>
    public sealed class PassiveSpec
    {
        public static readonly PassiveSpec None = new PassiveSpec(PassiveType.None);

        public PassiveType Type { get; }
        public double ReviveChance { get; }
        public int SelfDamage { get; }
        public int ExplosionDamage { get; }
        public double InterceptChance { get; }

        public PassiveSpec(
            PassiveType type,
            double reviveChance = 0,
            int selfDamage = 0,
            int explosionDamage = 0,
            double interceptChance = 1)
        {
            Type = type;
            ReviveChance = reviveChance;
            SelfDamage = selfDamage;
            ExplosionDamage = explosionDamage;
            InterceptChance = interceptChance;
        }
    }
}
