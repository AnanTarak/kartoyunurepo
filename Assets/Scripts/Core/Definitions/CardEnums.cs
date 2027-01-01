namespace PatatesJoe.Core
{
    // Values are serialized into card assets: append new entries, never reorder.

    public enum Rarity
    {
        Common = 0,
        Rare = 1,
        VeryRare = 2,
        Legendary = 3
    }

    public enum CardType
    {
        Unit = 0,
        /// <summary>Never lands on the board; thrown at an enemy unit and can be intercepted.</summary>
        ProjectileSpell = 1,
        SpellCard = 2
    }

    public enum PassiveType
    {
        None = 0,
        ReviveLightningChance = 1,
        BoardWipeSelfDamage = 2,
        InterceptProjectile = 3,
        // 4 was SplashAndBurn. Alev Topu is a ProjectileSpell, not a unit; do not reuse the value.
        MindControlOnKill = 5,
        GuardPlayer = 6,
        /// <summary>Also deals part of its attack to the target's neighbours.</summary>
        ExplodeAlliesOnDeath = 7,
        /// <summary>Ninja: a chance to vanish in smoke instead of taking a hit.</summary>
        Dodge = 8,
        /// <summary>Werewolf: brings the full moon after some turns on the board.</summary>
        FullMoon = 9,
        /// <summary>Astronaut: a shield for its whole side at every own turn start.</summary>
        ShieldAlliesOnTurnStart = 10,
        /// <summary>Vampire: gets part of the damage of its hits as HP, beyond its maximum too.</summary>
        Lifesteal = 11
    }

    /// <summary>What a non-projectile SpellCard does.</summary>
    public enum SpellEffect
    {
        HealUnit = 0,
        HealPlayer = 1,
        BuffAttack = 2,
        /// <summary>Adds a shield on top of HP, also at full HP.</summary>
        ShieldUnit = 3,
        /// <summary>Drops onto an enemy slot and poisons it and both neighbours. Not a projectile: nothing can intercept it.</summary>
        PoisonArea = 4
    }

    public enum PlayerSide
    {
        One = 0,
        Two = 1
    }

    public static class PlayerSideExtensions
    {
        public static PlayerSide Opponent(this PlayerSide side) =>
            side == PlayerSide.One ? PlayerSide.Two : PlayerSide.One;
    }
}
