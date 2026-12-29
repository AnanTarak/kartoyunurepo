using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    [CreateAssetMenu(fileName = "PotatoCard", menuName = "Mashed!/Potato Card")]
    public sealed class PotatoCardData : CardData
    {
        [Header("Stats")]
        [SerializeField, Min(1)] int maxHp = 10;
        [SerializeField, Min(0)] int attack = 3;
        [SerializeField] PassiveData passive = new PassiveData();
        [Tooltip("Synergy groups this unit counts for. Any number of them.")]
        [SerializeField] List<SynergyGroupSO> synergyGroups = new List<SynergyGroupSO>();

        [Tooltip("Belongs to the story: only the player ever has it. Not in pots, shop or the rival's deck, and without upgrades.")]
        [SerializeField] bool storyCard;

        [Header("Look")]
        [SerializeField] PotatoSkin skin = new PotatoSkin();

        [Tooltip("Attack, death and passive effects. Empty: the library picks one by passive, else the default.")]
        [SerializeField] UnitVfx vfx;

        [Header("Audio, all optional")]
        [Tooltip("Played the moment the attack lands.")]
        [SerializeField] AudioClip attackClip;
        [SerializeField] AudioClip deathClip;
        [Tooltip("Played when the passive does something: revive, wipe, interception, mind control, explosion, blocked attack.")]
        [SerializeField] AudioClip passiveActivationClip;

        public UnitVfx Vfx => vfx;
        public AudioClip AttackClip => attackClip;
        public AudioClip DeathClip => deathClip;
        public AudioClip PassiveActivationClip => passiveActivationClip;

        public override CardType Type => CardType.Unit;
        public int MaxHp => maxHp;
        public int Attack => attack;
        public PassiveType PassiveType => passive.type;
        /// <summary>FullMoon: the group that profits. Null when the card has none.</summary>
        public SynergyGroupSO MoonGroup => passive.moonGroup != null ? passive.moonGroup : synergyGroups.Find(g => g != null);
        public bool IsStoryCard => storyCard;
        public PotatoSkin Skin => skin;
        public IReadOnlyList<SynergyGroupSO> SynergyGroups => synergyGroups;

        /// <summary>The card as printed.</summary>
        public UnitDefinition ToDefinition() => ToDefinition(0, 1);

        /// <summary>With its upgrades, see <see cref="EconomyConfig.StatMultiplier"/>.</summary>
        public UnitDefinition ToDefinition(int elite, float statMultiplier)
        {
            var groups = synergyGroups.Where(g => g != null).Distinct().ToArray();
            return new UnitDefinition(Id, Rarity, Mathf.RoundToInt(maxHp * statMultiplier), Mathf.RoundToInt(attack * statMultiplier),
                passive.ToSpec(MoonGroup), groups.Select(g => g.ToDefinition()).ToArray(), elite);
        }
    }

    /// <summary>Only the fields named after the selected type are used.</summary>
    [Serializable]
    public sealed class PassiveData
    {
        public PassiveType type;

        [Tooltip("ReviveLightningChance: chance per own turn start while in the graveyard.")]
        [Range(0f, 1f)] public float reviveChance = 0.35f;

        [Tooltip("BoardWipeSelfDamage: oil damage dealt to the owner's Nexus. Only used while Self Damage Share is 0.")]
        [Min(0)] public int selfDamage = 10;

        [Tooltip("BoardWipeSelfDamage: share of the HP the owner's Nexus has at that moment, rounded down. 0.35 = 35 percent. Above 0 it replaces Self Damage.")]
        [Range(0f, 1f)] public float selfDamageShare;

        [Tooltip("ExplodeAlliesOnDeath: damage to its own left and right allies.")]
        [Min(0)] public int explosionDamage = 4;

        [Tooltip("InterceptProjectile: chance to shoot down each projectile. 0 never, 1 always.")]
        [Range(0f, 1f)] public float interceptChance = 0.4f;

        [Header("Canlı Bomba")]
        [Tooltip("ExplodeAlliesOnDeath: share of its base attack that both neighbours of its target take. 0.4 = 40 percent.")]
        [Range(0f, 2f)] public float attackSplash = 0.4f;

        [Header("Büyücü")]
        [Tooltip("ReviveLightningChance: base stats times this for every revival in a row.")]
        [Min(1)] public float reviveMultiplier = 1.5f;
        [Tooltip("ReviveLightningChance: may attack in the turn it comes back.")]
        public bool revivesReady = true;

        [Header("Ninja")]
        [Tooltip("Dodge: chance to vanish in smoke and take nothing of a hit by a unit or a spell.")]
        [Range(0f, 1f)] public float dodgeChance = 0.3f;

        [Header("Kurt Adam")]
        [Tooltip("FullMoon: own turn starts it has to live through on the board before the moon rises.")]
        [Min(1)] public int moonTurns = 2;
        [Tooltip("FullMoon: base stats of the unit itself, times this.")]
        [Min(1)] public float moonSelf = 2;
        [Tooltip("FullMoon: base stats of its allies in the group, times this.")]
        [Min(1)] public float moonAllies = 1.5f;
        [Tooltip("FullMoon: the allies that profit. Empty: the first synergy group of the card itself.")]
        public SynergyGroupSO moonGroup;

        [Header("Astronot")]
        [Tooltip("ShieldAlliesOnTurnStart: every unit on its side, itself included, gets this much at its own turn start. It piles up.")]
        [Min(0)] public int allyShield = 25;

        [Header("Vampir")]
        [Tooltip("Lifesteal: share of the damage of its hits it gets as HP, rounded up. It may go beyond max HP. 0.35 = 35 percent.")]
        [Range(0f, 2f)] public float lifestealShare = 0.35f;

        public PassiveSpec ToSpec(SynergyGroupSO ownGroup = null) => new PassiveSpec(
            type, reviveChance, selfDamage, explosionDamage, interceptChance, Exact(attackSplash), Exact(reviveMultiplier), revivesReady,
            dodgeChance, moonTurns, Exact(moonSelf), Exact(moonAllies), (moonGroup != null ? moonGroup : ownGroup)?.Id,
            Exact(selfDamageShare), allyShield, Exact(lifestealShare));

        /// <summary>0.7 as typed in the Inspector, not 0.69999999: products are rounded.</summary>
        static double Exact(float value) => (double)(decimal)value;
    }

    /// <summary>Every potato is the shared Patates Joe rig plus these overrides.</summary>
    [Serializable]
    public sealed class PotatoSkin
    {
        [Tooltip("Shared Patates Joe rig prefab.")]
        public GameObject baseRig;
        [Tooltip("Replaces the rig's body material. Empty keeps the default Joe.")]
        public Material bodyMaterial;
        [Tooltip("Hat, rifle, fuse...")]
        public Accessory[] accessories = Array.Empty<Accessory>();
        [Tooltip("Optional clip swaps on top of the base Animator Controller.")]
        public AnimatorOverrideController animatorOverride;

        [Serializable]
        public struct Accessory
        {
            public GameObject prefab;
            [Tooltip("Name of the rig bone to parent to.")]
            public string boneName;
        }
    }
}
