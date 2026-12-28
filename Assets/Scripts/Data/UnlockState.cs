namespace PatatesJoe.Data
{
    /// <summary>Which cards the player owns. A view of the save data; only <see cref="PlayerProgress"/> adds to it.</summary>
    public sealed class UnlockState
    {
        readonly UnlockRules _rules;
        readonly SaveData _save;

        public UnlockState(UnlockRules rules, SaveData save)
        {
            _rules = rules;
            _save = save;
        }

        /// <summary>For testing. Says nothing about what the player really has.</summary>
        internal bool Everything => _rules.UnlockEverything || _save.unlockEverything;

        public bool IsUnlocked(CardData card) =>
            Everything || _rules.IsOpenAtStart(card) || _save.unlocked.Contains(card.Id);

        internal void Unlock(CardData card)
        {
            if (!IsUnlocked(card)) _save.unlocked.Add(card.Id);
        }
    }
}
