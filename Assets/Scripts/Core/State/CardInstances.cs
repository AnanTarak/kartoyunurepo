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
        /// <summary>From spells. Synergy bonuses are kept apart, see <see cref="SetSynergy"/>.</summary>
        public int BonusAttack { get; set; }
        public bool CanAttack { get; set; }
        public int BurnDamage { get; private set; }
        public int BurnTurns { get; private set; }

        /// <summary>Taken before HP. Independent of max HP.</summary>
        public int Shield { get; set; }
        public int PoisonDamage { get; private set; }
        public int PoisonTurns { get; private set; }

        /// <summary>Owner turn starts left in the graveyard.</summary>
        public int WaitTurns { get; set; }

        /// <summary>Doomed but its DeathAction has not resolved yet. Takes no further damage.</summary>
        public bool PendingDeath { get; set; }

        int _synergyAttack, _synergyMaxHp;
        /// <summary>HP a lost synergy gave and the unit kept, because it was below its printed maximum.</summary>
        int _synergyHpKept;

        public int Attack => Definition.Attack + BonusAttack + _synergyAttack;
        public int MaxHp => Definition.MaxHp + _synergyMaxHp;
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
            Shield = 0;
            PoisonDamage = 0;
            PoisonTurns = 0;
            _synergyAttack = 0;
            _synergyMaxHp = 0;
            _synergyHpKept = 0;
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

        /// <summary>Merges like <see cref="ApplyBurn"/>.</summary>
        public void ApplyPoison(int damage, int turns)
        {
            if (damage > PoisonDamage) PoisonDamage = damage;
            if (turns > PoisonTurns) PoisonTurns = turns;
        }

        public void ConsumePoisonTurn()
        {
            PoisonTurns--;
            if (PoisonTurns <= 0) PoisonDamage = 0;
        }

        /// <summary>
        /// Replaces the bonus of all active synergies. A higher maximum raises HP by the same amount; a lower one only
        /// cuts HP down to it, so losing a synergy never kills. HP kept that way is not given a second time: a tier that
        /// comes and goes cannot be used to heal.
        /// </summary>
        public void SetSynergy(int attack, int maxHp)
        {
            int change = maxHp - _synergyMaxHp;
            _synergyAttack = attack;
            _synergyMaxHp = maxHp;
            if (change > 0)
            {
                int alreadyGiven = System.Math.Min(change, _synergyHpKept);
                _synergyHpKept -= alreadyGiven;
                Hp += change - alreadyGiven;
            }
            else if (change < 0)
            {
                int cut = System.Math.Max(0, Hp - MaxHp);
                _synergyHpKept += -change - cut;
                Hp -= cut;
            }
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
