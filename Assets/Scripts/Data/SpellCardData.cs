using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    [CreateAssetMenu(fileName = "SpellCard", menuName = "Mashed!/Spell Card")]
    public sealed class SpellCardData : CardData
    {
        [Header("Spell")]
        [Tooltip("On: ProjectileSpell, thrown at an enemy unit. Off: SpellCard, uses Effect.")]
        [SerializeField] bool isProjectile = true;
        [Tooltip("Own turn starts until the card is back in hand.")]
        [SerializeField, Min(1)] int cooldownTurns = 2;
        [Tooltip("Projectile damage, or heal/buff amount.")]
        [SerializeField, Min(0)] int amount = 4;

        [Header("SpellCard only")]
        [SerializeField] SpellEffect effect;

        [Header("ProjectileSpell only")]
        [Tooltip("Damage to the target's left and right neighbours.")]
        [SerializeField, Min(0)] int splashDamage;
        [Tooltip("Damage per turn to every unit hit, neighbours included.")]
        [SerializeField, Min(0)] int burnDamage;
        [Tooltip("How many of the victim's turn starts the burn lasts.")]
        [SerializeField, Min(0)] int burnTurns;
        [SerializeField] GameObject projectilePrefab;

        [Header("Look and sound, all optional")]
        [Tooltip("Flight, trail, impact and shake. Empty uses the arena's default.")]
        [SerializeField] SpellVfx vfx;
        [Tooltip("Played when the spell is cast or thrown.")]
        [SerializeField] AudioClip castClip;
        [Tooltip("Played when it lands or takes effect.")]
        [SerializeField] AudioClip impactClip;

        public SpellVfx Vfx => vfx;
        public AudioClip CastClip => castClip;
        public AudioClip ImpactClip => impactClip;
        public int Amount => amount;
        public int SplashDamage => splashDamage;
        public int CooldownTurns => cooldownTurns;
        public SpellEffect Effect => effect;

        public override CardType Type => isProjectile ? CardType.ProjectileSpell : CardType.SpellCard;
        public GameObject ProjectilePrefab => projectilePrefab;

        public SpellDefinition ToDefinition() => isProjectile
            ? SpellDefinition.Projectile(Id, Rarity, cooldownTurns, amount, splashDamage, burnDamage, burnTurns)
            : SpellDefinition.Spell(Id, Rarity, cooldownTurns, effect, amount);
    }
}
