using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Always answers the same roll. Roll 0 passes any chance above zero.</summary>
    sealed class FixedRandom : IRandom
    {
        public double Roll;
        public int NextInt(int maxExclusive) => maxExclusive - 1; // Leaves Fisher-Yates order unchanged.
        public double NextDouble() => Roll;
    }

    public abstract class MatchTestBase
    {
        protected const PlayerSide One = PlayerSide.One;
        protected const PlayerSide Two = PlayerSide.Two;

        internal FixedRandom Random;
        internal MatchStateMachine Match;
        int _nextId;

        [SetUp]
        public void SetUp()
        {
            Random = new FixedRandom { Roll = 0.99 };
            _nextId = 1000;
            StartMatch();
        }

        protected void StartMatch(MatchConfig config = null, SpellDefinition[] spellsOne = null, int unitsPerDeck = 8)
        {
            var units = Enumerable.Range(0, unitsPerDeck).Select(i => Unit("filler" + i)).ToArray();
            Match = new MatchStateMachine(config ?? new MatchConfig(playerHp: 30, boardSlots: 5),
                new PlayerDeck(units, spellsOne ?? new SpellDefinition[0]),
                new PlayerDeck(units, new SpellDefinition[0]), Random);
            Match.Start();
        }

        protected static UnitDefinition Unit(string id, int hp = 5, int attack = 3, PassiveSpec passive = null,
            params SynergyGroup[] synergies) => new UnitDefinition(id, Rarity.Common, hp, attack, passive, synergies);

        protected static PassiveSpec Bomb(int damage) =>
            new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: damage);

        /// <summary>Puts a ready-to-attack unit straight onto the board.</summary>
        internal UnitCard Place(PlayerSide side, int slot, int hp = 5, int attack = 3, PassiveSpec passive = null) =>
            Place(side, slot, Unit("placed", hp, attack, passive));

        internal UnitCard Place(PlayerSide side, int slot, UnitDefinition definition)
        {
            var unit = new UnitCard(_nextId++, definition, side) { CanAttack = true };
            Match.State[side].Board[slot] = unit;
            return unit;
        }

        internal UnitCard GiveToHand(PlayerSide side, UnitDefinition definition)
        {
            var unit = new UnitCard(_nextId++, definition, side);
            Match.State[side].Hand.Add(unit);
            return unit;
        }

        /// <summary>Casts the first ready spell of One.</summary>
        internal void Cast(UnitCard target) => Ok(Match.CastSpell(One, Match.GetView(One).SpellHand[0].Id, target.Id));

        protected void EndTurns(int count)
        {
            for (int i = 0; i < count; i++) Ok(Match.EndTurn(Match.ActiveSide));
        }

        protected static void Ok(CommandResult result) => Assert.AreEqual(CommandResult.Ok, result);

        protected List<T> EventsOf<T>() where T : GameEvent => Match.Events.History.OfType<T>().ToList();
    }
}
