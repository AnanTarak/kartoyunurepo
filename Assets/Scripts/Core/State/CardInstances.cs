namespace PatatesJoe.Core
{
    /// <summary>One physical unit card in a match.</summary>
    sealed class UnitCard
    {
        public int Id { get; }
        public UnitDefinition Definition { get; }

        /// <summary>Whose deck it belongs to. Never changes.</summary>
        public PlayerSide Owner { get; }

        /// <summary>Whose side it fights on. Differs from Owner while mind controlled.</summary>
        public PlayerSide Controller { get; private set; }

        public int Hp { get; set; }
        public int BonusAttack { get; set; }
        public bool CanAttack { get; set; }
        public int BurnDamage { get; private set; }
        public int BurnTurns { get; private set; }

        /// <summary>Owner turn starts left in the graveyard.</summary>
        public int WaitTurns { get; set; }

        /// <summary>Doomed but its DeathAction has not resolved yet. Takes no further damage.</summary>
        public bool PendingDeath { get; set; }

        public int Attack => Definition.Attack + BonusAttack;
        public PassiveSpec Passive => Definition.Passive;

        public UnitCard(int id, UnitDefinition definition, PlayerSide owner)
        {
            Id = id;
            Definition = definition;
            Owner = owner;
            Reset(owner);
        }

        public bool Has(PassiveType type) => Passive.Type == type;

        /// <summary>Back to printed stats, unable to attack, on the given side.</summary>
        public void Reset(PlayerSide controller)
        {
            Controller = controller;
            Hp = Definition.MaxHp;
            BonusAttack = 0;
            CanAttack = false;
            BurnDamage = 0;
            BurnTurns = 0;
            WaitTurns = 0;
            PendingDeath = false;
        }

        /// <summary>Burns do not stack: the stronger damage and the longer duration win.</summary>
        public void ApplyBurn(int damage, int turns)
        {
            if (damage > BurnDamage) BurnDamage = damage;
            if (turns > BurnTurns) BurnTurns = turns;
        }

        public void ConsumeBurnTurn()
        {
            BurnTurns--;
            if (BurnTurns <= 0) BurnDamage = 0;
        }
    }

    sealed class SpellCardInstance
    {
        public int Id { get; }
        public SpellDefinition Definition { get; }
        public int CooldownLeft { get; set; }

        public SpellCardInstance(int id, SpellDefinition definition)
        {
            Id = id;
            Definition = definition;
        }
    }
}
