using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// What a new player owns before the first pot. Every other card is locked. What the player gets later is in
    /// <see cref="SaveData"/>, not here.
    /// </summary>
    [CreateAssetMenu(fileName = "UnlockRules", menuName = "Mashed!/Unlock Rules")]
    public sealed class UnlockRules : ScriptableObject
    {
        [Tooltip("For testing: every card counts as owned. Changes neither the list below nor the save file.")]
        [SerializeField] bool unlockEverything;
        [Tooltip("Owned from the start. Units come out of the starter pots, so this is for spells.")]
        [SerializeField] List<CardData> openAtStart = new List<CardData>();

        public bool UnlockEverything => unlockEverything;
        public bool IsOpenAtStart(CardData card) => openAtStart.Contains(card);
    }
}
