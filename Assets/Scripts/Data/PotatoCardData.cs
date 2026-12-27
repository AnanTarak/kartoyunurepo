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
        public PotatoSkin Skin => skin;
        public IReadOnlyList<SynergyGroupSO> SynergyGroups => synergyGroups;

        public UnitDefinition ToDefinition() =>
            new UnitDefinition(Id, Rarity, maxHp, attack, passive.ToSpec(),
                synergyGroups.Where(g => g != null).Distinct().Select(g => g.ToDefinition()).ToArray());
    }

    /// <summary>Only the fields named after the selected type are used.</summary>
    [Serializable]
    public sealed class PassiveData
    {
        public PassiveType type;

        [Tooltip("ReviveLightningChance: chance per own turn start while in the graveyard.")]
        [Range(0f, 1f)] public float reviveChance = 0.35f;

        [Tooltip("BoardWipeSelfDamage: oil damage dealt to the owner's Nexus.")]
        [Min(0)] public int selfDamage = 10;

        [Tooltip("ExplodeAlliesOnDeath: damage to its own left and right allies.")]
        [Min(0)] public int explosionDamage = 4;

        [Tooltip("InterceptProjectile: chance to shoot down each projectile. 0 never, 1 always.")]
        [Range(0f, 1f)] public float interceptChance = 0.4f;

        public PassiveSpec ToSpec() => new PassiveSpec(
            type, reviveChance, selfDamage, explosionDamage, interceptChance);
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
