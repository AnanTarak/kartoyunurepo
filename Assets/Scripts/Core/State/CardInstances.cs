namespace PatatesJoe.Core
{
    /// <summary>
    /// One physical unit card in a match. Its base stats are the printed ones times <see cref="ReviveStacks"/> times
    /// <see cref="Aura"/>, rounded down once. Spells and synergies add to them.
    /// </summary>
    sealed class UnitCard
    {
        /// <summary>No base stat gets higher, however often a unit revives, so no sum of two can overflow.</summary>
        const int MostBaseStat = 1000000000;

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

        /// <summary>Revivals in a row, see <see cref="PassiveSpec.ReviveMultiplier"/>.</summary>
        public int ReviveStacks { get; private set; }

        /// <summary>FullMoon: own turn starts it has lived through on the board. Starts over when its moon is dispelled.</summary>
        public int MoonTurnsLived { get; set; }

        /// <summary>What the world state over the arena multiplies its base stats by. 1 without one.</summary>
        public double Aura { get; private set; }

        int _synergyAttack, _synergyMaxHp;
        /// <summary>HP a lost synergy or aura gave and the unit kept, because it was below its maximum without them.</summary>
        int _synergyHpKept, _auraHpKept;

        public int BaseAttack => Scaled(Definition.Attack, StatFactor);
        public int BaseMaxHp => System.Math.Max(1, Scaled(Definition.MaxHp, StatFactor));
        public int Attack => BaseAttack + BonusAttack + _synergyAttack;
        public int MaxHp => BaseMaxHp + _synergyMaxHp;
        public PassiveSpec Passive => Definition.Passive;

        /// <summary>What its attack on a unit deals to both neighbours: a share of the base attack, without bonuses.</summary>
        public int SplashDamage => Has(PassiveType.ExplodeAlliesOnDeath) ? Scaled(BaseAttack, Passive.AttackSplash) : 0;

        public bool MoonLit => Has(PassiveType.FullMoon) && MoonTurnsLived >= Passive.MoonTurns;

        double StatFactor => System.Math.Pow(Passive.ReviveMultiplier, ReviveStacks) * Aura;

        public UnitCard(int id, UnitDefinition definition, PlayerSide owner)
        {
            Id = id;
            Definition = definition;
            Owner = owner;
            Reset(owner);
        }

        public bool Has(PassiveType type) => Passive.Type == type;

        /// <summary>Rounded down. The tiny addition makes up for 0.29 * 100 being a little less than 29.</summary>
        static int Scaled(int stat, double factor) =>
            stat == 0 ? 0 : (int)System.Math.Min(MostBaseStat, System.Math.Floor(stat * factor + 1e-6));

        /// <summary>
        /// Back to printed stats, unable to attack, on the given side. Only its own graveyard and its revival keep the
        /// revivals in a row.
        /// </summary>
        public void Reset(PlayerSide controller, int reviveStacks = 0)
        {
            Controller = controller;
            ReviveStacks = reviveStacks;
            Aura = 1;
            MoonTurnsLived = 0;
            Hp = BaseMaxHp;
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
            _auraHpKept = 0;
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

        /// <summary>Replaces the bonus of all active synergies.</summary>
        public void SetSynergy(int attack, int maxHp)
        {
            int before = MaxHp;
            _synergyAttack = attack;
            _synergyMaxHp = maxHp;
            FollowMaxHp(MaxHp - before, ref _synergyHpKept);
        }

        /// <summary>Replaces the multiplier of all active world states.</summary>
        public void SetAura(double multiplier)
        {
            int before = MaxHp;
            Aura = multiplier;
            FollowMaxHp(MaxHp - before, ref _auraHpKept);
        }

        /// <summary>
        /// A higher maximum raises HP by the same amount; a lower one only cuts HP down to it, so losing a bonus never
        /// kills. HP kept that way is not given a second time: a bonus that comes and goes cannot be used to heal.
        /// </summary>
        void FollowMaxHp(int change, ref int kept)
        {
            if (change > 0)
            {
                int alreadyGiven = System.Math.Min(change, kept);
                kept -= alreadyGiven;
                Hp += change - alreadyGiven;
            }
            else if (change < 0)
            {
                int cut = System.Math.Max(0, Hp - MaxHp);
                kept += -change - cut;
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
