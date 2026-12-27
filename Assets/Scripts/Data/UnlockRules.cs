using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// Which cards a new player does not own yet. Every other card is open, so a new card never disappears by accident.
    /// What the player opens later is in <see cref="UnlockState"/>, not here.
    /// </summary>
    [CreateAssetMenu(fileName = "UnlockRules", menuName = "Mashed!/Unlock Rules")]
    public sealed class UnlockRules : ScriptableObject
    {
        [Tooltip("For testing: every card counts as open. Changes neither the list below nor the save file.")]
        [SerializeField] bool unlockEverything;
        [Tooltip("Shown as silhouettes until they are unlocked. A card in the player's own deck is open anyway.")]
        [SerializeField] List<CardData> lockedAtStart = new List<CardData>();

        public bool UnlockEverything => unlockEverything;
        public IEnumerable<CardData> LockedAtStart => lockedAtStart.Where(c => c != null);
    }
}
