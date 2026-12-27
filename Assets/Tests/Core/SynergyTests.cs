using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class SynergyTests : MatchTestBase
    {
        const SynergyEffectType Attack = SynergyEffectType.BonusAttack, Percent = SynergyEffectType.BonusAttackPercent,
            MaxHp = SynergyEffectType.BonusMaxHp, TurnShield = SynergyEffectType.ShieldOnTurnStart, TurnHeal = SynergyEffectType.HealOnTurnStart;

        static SynergyTier Tier(int units, SynergyEffectType type, int amount, SynergyScope scope = SynergyScope.Members) =>
            new SynergyTier(units, new SynergyEffect(type, amount, scope));

        static readonly SynergyGroup Beasts = new SynergyGroup("beasts", Tier(2, Attack, 10), Tier(3, Attack, 25), Tier(4, Attack, 60));
        static readonly SynergyGroup Giants = new SynergyGroup("giants", Tier(2, MaxHp, 50));

        static UnitDefinition Member(string id, params SynergyGroup[] groups) => Unit(id, 100, 30, null, groups);

        /// <summary>The rules notice a board set up by hand with the next turn start.</summary>
        void Settle() => EndTurns(2);

        /// <summary>One's unit leaves the board the regular way.</summary>
        void Kill(UnitCard unit) { unit.ApplyBurn(100000, 1); EndTurns(2); }

        SynergyView Synergy(string id) => Match.GetView(One).Self.Synergies.Single(s => s.GroupId == id);

        // ---- Counting and tiers ----

        [Test]
        public void TierRisesAndFallsWithTheMembers()
        {
            var a = Place(One, 0, Member("a", Beasts));
            Settle();
            Assert.AreEqual(30, a.Attack);
            Assert.AreEqual((1, -1, 2, false), (Synergy("beasts").Count, Synergy("beasts").Tier, Synergy("beasts").Required, Synergy("beasts").IsActive));

            var b = Place(One, 1, Member("b", Beasts));
            Settle();
            Assert.AreEqual((40, 40), (a.Attack, b.Attack));
            var c = Place(One, 2, Member("c", Beasts));
            Settle();
            Assert.AreEqual(55, a.Attack, "only the highest tier counts");
            Assert.AreEqual((3, 1, 4, true), (Synergy("beasts").Count, Synergy("beasts").Tier, Synergy("beasts").Required, Synergy("beasts").IsActive));

            Kill(c);
            Assert.AreEqual(40, a.Attack);
            Kill(b);
            Assert.AreEqual(30, a.Attack);

            CollectionAssert.AreEqual(new[] { (-1, 0, 2), (0, 1, 3), (1, 0, 2), (0, -1, 1) },
                EventsOf<SynergyChanged>().Select(e => (e.PreviousTier, e.Tier, e.Count)));
            Assert.IsTrue(EventsOf<SynergyChanged>().All(e => e.Side == One && e.GroupId == "beasts"));
        }

        [Test]
        public void SummoningAppliesItBeforeTheTurnGoesOn()
        {
            var a = Place(One, 0, Member("a", Beasts, Giants));
            var b = GiveToHand(One, Member("b", Beasts, Giants));
            Ok(Match.PlayUnit(One, b.Id, 1));
            Assert.AreEqual((40, 150, 150), (a.Attack, a.Hp, a.MaxHp));
            Assert.AreEqual((40, 150, 150), (b.Attack, b.Hp, b.MaxHp));

            var history = Match.Events.History.ToList();
            int summoned = history.FindIndex(e => e is UnitSummoned), ended = history.FindLastIndex(e => e is TurnEnded);
            CollectionAssert.AreEqual(new[] { "beasts", "giants" },
                history.Skip(summoned + 1).Take(ended - summoned - 1).Cast<SynergyChanged>().Select(e => e.GroupId));
        }

        [Test]
        public void TwoCopiesOfACardCountOnceButBothGetTheBonus()
        {
            var a = Place(One, 0, Member("a", Beasts));
            var copy = Place(One, 1, Member("a", Beasts));
            Settle();
            Assert.AreEqual(30, a.Attack);
            Assert.AreEqual(1, Synergy("beasts").Count);

            Place(One, 2, Member("b", Beasts));
            Settle();
            Assert.AreEqual((40, 40), (a.Attack, copy.Attack));
            Assert.AreEqual(2, Synergy("beasts").Count);
        }

        [Test]
        public void AUnitInTwoGroupsCountsForBothAndAddsTheirBonuses()
        {
            var tough = new SynergyGroup("tough", Tier(2, Attack, 5));
            var both = Place(One, 0, Member("both", Beasts, tough));
            var beast = Place(One, 1, Member("beast", Beasts));
            Settle();
            Assert.AreEqual((40, 40), (both.Attack, beast.Attack));

            var toughOnly = Place(One, 2, Member("tough", tough));
            Settle();
            Assert.AreEqual((45, 40, 35), (both.Attack, beast.Attack, toughOnly.Attack));
            CollectionAssert.AreEquivalent(new[] { "beasts", "tough" }, Match.GetView(One).Self.Synergies.Select(s => s.GroupId));
        }

        [Test]
        public void ScopeAndSidesAreRespected()
        {
            var choir = new SynergyGroup("choir", Tier(2, Attack, 7, SynergyScope.AllAllies));
            var a = Place(One, 0, Member("a", choir));
            Place(One, 1, Member("b", choir));
            var outsider = Place(One, 2, Unit("outsider", 100, 30));
            var enemy = Place(Two, 0, Member("c", choir));
            Settle();
            Assert.AreEqual((37, 37, 30), (a.Attack, outsider.Attack, enemy.Attack));
        }

        [Test]
        public void PercentIsOfThePrintedAttackRoundedDownAfterAdding()
        {
            var x = new SynergyGroup("x", Tier(2, Percent, 5));
            var y = new SynergyGroup("y", Tier(2, Percent, 10));
            var a = Place(One, 0, Unit("a", 100, 33, null, x, y));
            Place(One, 1, Unit("b", 100, 33, null, x, y));
            a.BonusAttack = 100;
            Settle();
            Assert.AreEqual(33 + 100 + 4, a.Attack, "15% of 33, the spell buff is not multiplied");
        }

        [Test]
        public void SpellBuffsOutliveTheSynergy()
        {
            StartMatch(spellsOne: new[] { SpellDefinition.Spell("buff", Rarity.Common, 9, SpellEffect.BuffAttack, 100) });
            var a = Place(One, 0, Member("a", Beasts));
            var b = Place(One, 1, Member("b", Beasts));
            Settle();
            Cast(a);
            Assert.AreEqual(140, a.Attack);
            Kill(b);
            Assert.AreEqual(130, a.Attack);
        }

        // ---- Max HP ----

        [Test]
        public void MaxHpComesAndGoesForAFullUnit()
        {
            var a = Place(One, 0, Member("a", Giants));
            for (int round = 0; round < 3; round++)
            {
                var b = Place(One, 1, Member("b", Giants));
                Settle();
                Assert.AreEqual((150, 150), (a.Hp, a.MaxHp));
                Kill(b);
                Assert.AreEqual((100, 100), (a.Hp, a.MaxHp));
            }
        }

        [Test]
        public void TogglingMaxHpNeverHealsTwice()
        {
            var a = Place(One, 0, Member("a", Giants));
            a.Hp = 20;
            for (int round = 0; round < 4; round++)
            {
                var b = Place(One, 1, Member("b", Giants));
                Settle();
                Assert.AreEqual((70, 150), (a.Hp, a.MaxHp), "round " + round);
                Kill(b);
                Assert.AreEqual((70, 100), (a.Hp, a.MaxHp), "losing it only cuts HP down to the maximum");
            }
        }

        [Test]
        public void TogglingWithDamageInBetweenGivesNothingBack()
        {
            var a = Place(One, 0, Member("a", Giants));
            var b = Place(One, 1, Member("b", Giants));
            Settle();
            a.Hp -= 120; // 30 of 150.
            Kill(b);
            Assert.AreEqual((30, 100), (a.Hp, a.MaxHp), "it never kills");
            a.Hp -= 20;
            Place(One, 1, Member("b", Giants));
            Settle();
            Assert.AreEqual((10, 150), (a.Hp, a.MaxHp), "150 HP were given, 140 are gone");
        }

        [Test]
        public void HealSpellReachesTheRaisedMaximum()
        {
            StartMatch(spellsOne: new[] { SpellDefinition.Spell("heal", Rarity.Common, 2, SpellEffect.HealUnit, 500) });
            var a = Place(One, 0, Member("a", Giants));
            Place(One, 1, Member("b", Giants));
            Settle();
            a.Hp = 10;
            Cast(a);
            Assert.AreEqual(150, a.Hp);
            Assert.AreEqual((150, 150), (Match.GetView(One).Self.Board[0].Hp, Match.GetView(One).Self.Board[0].MaxHp));
        }

        // ---- Turn start ----

        [Test]
        public void TurnStartShieldTopsUpAndHealStopsAtTheMaximum()
        {
            var monks = new SynergyGroup("monks",
                new SynergyTier(2, new SynergyEffect(TurnShield, 40), new SynergyEffect(TurnHeal, 25)));
            var a = Place(One, 0, Member("a", monks));
            Place(One, 1, Member("b", monks));
            a.Hp = 60;
            EndTurns(1);
            Assert.AreEqual((60, 0), (a.Hp, a.Shield), "not at the opponent's turn start");
            EndTurns(1);
            Assert.AreEqual((85, 40), (a.Hp, a.Shield));
            a.Shield = 15;
            EndTurns(2);
            Assert.AreEqual((100, 40), (a.Hp, a.Shield));
            a.Shield = 90; // From a spell.
            int events = EventsOf<UnitShielded>().Count + EventsOf<UnitHealed>().Count;
            EndTurns(2);
            Assert.AreEqual((100, 90), (a.Hp, a.Shield), "never taken down to the amount");
            Assert.AreEqual(events, EventsOf<UnitShielded>().Count + EventsOf<UnitHealed>().Count);
        }

        [Test]
        public void TurnStartShieldAlreadyTakesThisTurnsPoison()
        {
            var monks = new SynergyGroup("monks", Tier(2, TurnShield, 40));
            var a = Place(One, 0, Member("a", monks));
            Place(One, 1, Member("b", monks));
            a.ApplyPoison(50, 1);
            Settle();
            Assert.AreEqual((90, 0), (a.Hp, a.Shield));
        }

        // ---- Everything that changes the board ----

        [Test]
        public void MindControlMovesTheMember()
        {
            var charmer = Place(One, 0, Unit("charmer", 100, 500, new PassiveSpec(PassiveType.MindControlOnKill), Beasts));
            var victim = Place(Two, 0, Member("victim", Beasts));
            var left = Place(Two, 1, Member("left", Beasts));
            Settle();
            Assert.AreEqual((40, 500), (left.Attack, charmer.Attack));

            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Assert.AreEqual((30, 510, 40), (left.Attack, charmer.Attack, victim.Attack));
            CollectionAssert.AreEqual(new[] { (One, 0), (Two, -1) }, EventsOf<SynergyChanged>().Skip(1).Select(e => (e.Side, e.Tier)));
        }

        [Test]
        public void RevivedUnitCountsAgain()
        {
            var wizard = Place(Two, 0, Unit("wizard", 10, 30, new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.5), Beasts));
            var friend = Place(Two, 1, Member("friend", Beasts));
            var killer = Place(One, 0, attack: 500);
            Settle();
            Assert.AreEqual(40, friend.Attack);
            Ok(Match.AttackUnit(One, killer.Id, wizard.Id));
            Assert.AreEqual(30, friend.Attack);
            Random.Roll = 0;
            EndTurns(1);
            Assert.AreEqual((40, 40), (friend.Attack, wizard.Attack));
        }

        [Test]
        public void BoardWipeEndsEveryTierAndALostMaximumNeverKills()
        {
            var a = Place(Two, 0, Member("a", Beasts, Giants));
            Place(Two, 1, Member("b", Beasts, Giants));
            Settle();
            var fryer = GiveToHand(One, Unit("fritoz", passive: new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1)));
            Ok(Match.PlayUnit(One, fryer.Id, 0));
            Assert.AreEqual(2, EventsOf<UnitDied>().Count);
            Assert.IsEmpty(Match.GetView(One).Opponent.Synergies);
            CollectionAssert.AreEqual(new[] { ("beasts", -1), ("giants", -1) }, EventsOf<SynergyChanged>().Skip(2).Select(e => (e.GroupId, e.Tier)));
            Assert.AreEqual((30, 100, 100), (a.Attack, a.Hp, a.MaxHp), "a card in the graveyard has its printed stats");
        }

        [Test]
        public void AnExplosionMeetsTheStatsAfterTheDeath()
        {
            // The bomb was the second giant: its neighbour loses the extra HP before the blast counts.
            var bomb = Place(Two, 0, Unit("bomb", 10, 1, Bomb(60), Giants));
            var neighbour = Place(Two, 1, Member("neighbour", Giants));
            var attacker = Place(One, 0, attack: 500);
            Settle();
            Assert.AreEqual(150, neighbour.Hp);
            Ok(Match.AttackUnit(One, attacker.Id, bomb.Id));
            Assert.AreEqual((40, 100), (neighbour.Hp, neighbour.MaxHp));
        }

        [Test]
        public void ACardListingAGroupTwiceCountsOnce()
        {
            var a = Place(One, 0, Member("a", Beasts, Beasts));
            Settle();
            Assert.AreEqual((1, 30), (Synergy("beasts").Count, a.Attack));
        }
    }
}
