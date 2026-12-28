using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>Everything <see cref="PlayerProgress"/> goes by. One asset, so that every scene uses the same rules.</summary>
    [CreateAssetMenu(fileName = "ProgressionRules", menuName = "Mashed!/Progression Rules")]
    public sealed class ProgressionRules : ScriptableObject
    {
        [SerializeField] CardCollection collection;
        [SerializeField] UnlockRules unlocks;
        [SerializeField] PotRules pots;
        [SerializeField] ShopRules shop;
        [SerializeField] EconomyConfig economy;
        [SerializeField] CampaignRules campaign;

        public CardCollection Collection => collection;
        public UnlockRules Unlocks => unlocks;
        public PotRules Pots => pots;
        public ShopRules Shop => shop;
        public EconomyConfig Economy => economy;
        public CampaignRules Campaign => campaign;
    }
}
