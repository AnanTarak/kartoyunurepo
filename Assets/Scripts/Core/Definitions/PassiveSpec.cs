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
        /// <summary>ExplodeAlliesOnDeath: share of the base attack the target's neighbours take.</summary>
        public double AttackSplash { get; }
        /// <summary>ReviveLightningChance: base stats times this for every revival in a row.</summary>
        public double ReviveMultiplier { get; }
        /// <summary>ReviveLightningChance: may attack in the turn it comes back.</summary>
        public bool RevivesReady { get; }
        public double DodgeChance { get; }
        /// <summary>FullMoon: own turn starts it has to live through on the board.</summary>
        public int MoonTurns { get; }
        /// <summary>FullMoon: base stats of the unit itself, and of its allies in <see cref="MoonGroup"/>.</summary>
        public double MoonSelf { get; }
        public double MoonAllies { get; }
        public string MoonGroup { get; }

        public PassiveSpec(
            PassiveType type,
            double reviveChance = 0,
            int selfDamage = 0,
            int explosionDamage = 0,
            double interceptChance = 1,
            double attackSplash = 0,
            double reviveMultiplier = 1,
            bool revivesReady = false,
            double dodgeChance = 0,
            int moonTurns = 2,
            double moonSelf = 2,
            double moonAllies = 1.5,
            string moonGroup = null)
        {
            Type = type;
            ReviveChance = reviveChance;
            SelfDamage = selfDamage;
            ExplosionDamage = explosionDamage;
            InterceptChance = interceptChance;
            AttackSplash = attackSplash;
            ReviveMultiplier = reviveMultiplier;
            RevivesReady = revivesReady;
            DodgeChance = dodgeChance;
            MoonTurns = System.Math.Max(1, moonTurns);
            MoonSelf = moonSelf;
            MoonAllies = moonAllies;
            MoonGroup = moonGroup;
        }
    }
}
