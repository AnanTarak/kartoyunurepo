namespace PatatesJoe.Core
{
    /// <summary>A passive and its numbers. Only the values used by <see cref="Type"/> matter.</summary>
    public sealed class PassiveSpec
    {
        public static readonly PassiveSpec None = new PassiveSpec(PassiveType.None);

        public PassiveType Type { get; }
        public double ReviveChance { get; }
        /// <summary>BoardWipeSelfDamage: a fixed cost for the owner's Nexus. Only counts while <see cref="SelfDamageShare"/> is 0.</summary>
        public int SelfDamage { get; }
        /// <summary>BoardWipeSelfDamage: share of the HP the owner's Nexus has at that moment.</summary>
        public double SelfDamageShare { get; }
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
        /// <summary>ShieldAlliesOnTurnStart: added to every unit of the side.</summary>
        public int AllyShield { get; }
        /// <summary>Lifesteal: share of the damage of its hits it gets as HP.</summary>
        public double LifestealShare { get; }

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
            string moonGroup = null,
            double selfDamageShare = 0,
            int allyShield = 0,
            double lifestealShare = 0)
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
            SelfDamageShare = selfDamageShare;
            AllyShield = allyShield;
            LifestealShare = lifestealShare;
        }

        /// <summary>
        /// What the board wipe costs a Nexus with this many HP. A share is rounded down and never takes the last HP; the tiny
        /// addition makes up for products like 0.29 * 100 being a little less than 29.
        /// </summary>
        public int WipeCost(int nexusHp)
        {
            if (Type != PassiveType.BoardWipeSelfDamage) return 0;
            if (SelfDamageShare <= 0) return SelfDamage;
            return System.Math.Max(0, System.Math.Min(nexusHp - 1, (int)System.Math.Floor(nexusHp * SelfDamageShare + 1e-6)));
        }

        /// <summary>HP a hit of this much gives back, rounded up. The other way round: 0.07 * 100 is a little more than 7.</summary>
        public int StolenHp(int damage) => Type != PassiveType.Lifesteal || damage <= 0 || LifestealShare <= 0 ? 0
            : (int)System.Math.Min(int.MaxValue, System.Math.Ceiling(damage * LifestealShare - 1e-6));
    }
}
