using System;

namespace PatatesJoe.Core
{
    public enum SpellTarget
    {
        None,
        EnemyUnit,
        FriendlyUnit
    }

    /// <summary>Immutable rules data of a ProjectileSpell or SpellCard.</summary>
    public sealed class SpellDefinition
    {
        public string Id { get; }
        public Rarity Rarity { get; }
        public CardType Type { get; }
        public int CooldownTurns { get; }

        /// <summary>Projectile damage, or heal/buff amount.</summary>
        public int Amount { get; }

        /// <summary>Ignored by projectiles.</summary>
        public SpellEffect Effect { get; }

        public int SplashDamage { get; }
        public int BurnDamage { get; }
        public int BurnTurns { get; }

        public SpellTarget Target
        {
            get
            {
                if (Type == CardType.ProjectileSpell) return SpellTarget.EnemyUnit;
                return Effect == SpellEffect.HealNexus ? SpellTarget.None : SpellTarget.FriendlyUnit;
            }
        }

        SpellDefinition(string id, Rarity rarity, CardType type, int cooldownTurns, int amount,
            SpellEffect effect, int splashDamage, int burnDamage, int burnTurns)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Card id is required.", nameof(id));
            // Spells cost no turn, so a zero cooldown would allow infinite casts.
            if (cooldownTurns < 1) throw new ArgumentOutOfRangeException(nameof(cooldownTurns));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));

            Id = id;
            Rarity = rarity;
            Type = type;
            CooldownTurns = cooldownTurns;
            Amount = amount;
            Effect = effect;
            SplashDamage = splashDamage;
            BurnDamage = burnDamage;
            BurnTurns = burnTurns;
        }

        public static SpellDefinition Projectile(string id, Rarity rarity, int cooldownTurns, int damage,
            int splashDamage = 0, int burnDamage = 0, int burnTurns = 0) =>
            new SpellDefinition(id, rarity, CardType.ProjectileSpell, cooldownTurns, damage,
                default, splashDamage, burnDamage, burnTurns);

        public static SpellDefinition Spell(string id, Rarity rarity, int cooldownTurns,
            SpellEffect effect, int amount) =>
            new SpellDefinition(id, rarity, CardType.SpellCard, cooldownTurns, amount, effect, 0, 0, 0);
    }
}
