using System;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The vampire: what its hits give back, and what happens to HP above the maximum.</summary>
    public sealed class LifestealTests : MatchTestBase
    {
        static readonly PassiveSpec Vampire = new PassiveSpec(PassiveType.Lifesteal, lifestealShare: 0.35);
        static readonly SynergyGroup Giants = new SynergyGroup("giants", new SynergyTier(2, new SynergyEffect(SynergyEffectType.BonusMaxHp, 50)));
        static readonly SynergyGroup Healers = new SynergyGroup("healers", new SynergyTier(1, new SynergyEffect(SynergyEffectType.HealOnTurnStart, 40)));

        static (int, int) Hp(UnitCard unit) => (unit.Hp, unit.MaxHp);

        void Big(bool retaliates = false, params SpellDefinition[] spells) =>
            StartMatch(new MatchConfig(playerHp: 10000, boardSlots: 5, defenderRetaliates: retaliates), spells);

        [TestCase(100, 35)]
        [TestCase(200, 70)]
        [TestCase(20, 7)]
        [TestCase(1, 1)]
        [TestCase(3, 2)]
        [TestCase(101, 36)]
        [TestCase(0, 0)]
        public void TheShareIsRoundedUpButNotByFloatingPoint(int damage, int stolen) => Assert.AreEqual(stolen, Vampire.StolenHp(damage));

        [Test]
        public void EveryPercentageOfEveryRoundNumberIsExact()
        {
            for (int percent = 1; percent <= 200; percent++)
                for (int damage = 100; damage <= 3000; damage += 100)
                    Assert.AreEqual(percent * damage / 100, new PassiveSpec(PassiveType.Lifesteal, lifestealShare: (double)(percent / 100m)).StolenHp(damage), $"{percent}% of {damage}");
        }

        [Test]
        public void AHitOnAUnitHealsBeyondTheMaximum()
        {
            var vampire = Place(One, 0, 200, 200, Vampire);
            Ok(Match.AttackUnit(One, vampire.Id, Place(Two, 0, 500).Id));
            Assert.AreEqual((270, 200), Hp(vampire));
            Assert.AreEqual((270, 200), (Match.GetView(Two).Opponent.Board[0].Hp, Match.GetView(Two).Opponent.Board[0].MaxHp));
            CollectionAssert.AreEqual(new[] { typeof(AttackDeclared), typeof(UnitDamaged), typeof(UnitHealed) },
                Match.Events.History.Skip(Match.Events.History.Count - 3).Select(e => e.GetType()));
            Assert.AreEqual(270, EventsOf<UnitHealed>().Single().Hp);
            Assert.AreEqual((270, 200), Hp(vampire));
            EndTurns(4);
            Assert.AreEqual((270, 200), Hp(vampire), "it stays");
        }

        [Test]
        public void AHitOnThePlayerHealsToo()
        {
            Big();
            var vampire = Place(One, 0, 200, 200, Vampire);
            vampire.Hp = 10;
            Ok(Match.AttackPlayer(One, vampire.Id));
            Assert.AreEqual((80, 9800), (vampire.Hp, Match.State[Two].PlayerHp));
        }

        [Test]
        public void TheLastBlowEndsTheMatchAsBefore()
        {
            var vampire = Place(One, 0, 200, 200, Vampire);
            Ok(Match.AttackPlayer(One, vampire.Id));
            Assert.AreEqual(One, Match.Winner);
            Assert.IsInstanceOf<MatchEnded>(Match.Events.History.Last());
        }

        [Test]
        public void WhatTheShieldTakesCountsAndADodgedHitDoesNot()
        {
            Big();
            var vampire = Place(One, 0, 200, 100, Vampire);
            var target = Place(Two, 0, 500);
            target.Shield = 80;
            Ok(Match.AttackUnit(One, vampire.Id, target.Id));
            Assert.AreEqual(235, vampire.Hp);

            var ninja = Place(Two, 1, 500, 3, new PassiveSpec(PassiveType.Dodge, dodgeChance: 0.3));
            Random.Roll = 0;
            vampire.CanAttack = true;
            Ok(Match.AttackUnit(One, vampire.Id, ninja.Id));
            Assert.AreEqual((235, 500), (vampire.Hp, ninja.Hp));
            Assert.AreEqual(1, EventsOf<UnitHealed>().Count);
        }

        [Test]
        public void ItAlsoHealsWhenItStrikesBack()
        {
            Big(retaliates: true);
            var vampire = Place(Two, 0, 200, 100, Vampire);
            Ok(Match.AttackUnit(One, Place(One, 0, 500, 60).Id, vampire.Id));
            Assert.AreEqual(200 - 60 + 35, vampire.Hp);
        }

        [Test]
        public void ADyingVampireGetsNothing([Values] bool attacks)
        {
            Big(retaliates: true);
            var vampire = Place(attacks ? One : Two, 0, 50, 200, Vampire);
            var other = Place(attacks ? Two : One, 0, 500, 60);
            Ok(attacks ? Match.AttackUnit(One, vampire.Id, other.Id) : Match.AttackUnit(One, other.Id, vampire.Id));
            Assert.AreEqual(300, other.Hp, "both blows land at the same moment");
            Assert.AreEqual(1, EventsOf<UnitDied>().Count, "70 stolen HP would have saved it");
            Assert.IsEmpty(EventsOf<UnitHealed>());
        }

        [Test]
        public void TwoVampiresFeedOnEachOther()
        {
            Big(retaliates: true);
            var one = Place(One, 0, 200, 100, Vampire);
            var two = Place(Two, 0, 200, 40, Vampire);
            Ok(Match.AttackUnit(One, one.Id, two.Id));
            Assert.AreEqual((200 - 40 + 35, 200 - 100 + 14), (one.Hp, two.Hp));
        }

        [Test]
        public void AStolenVampireStartsWithPrintedHp()
        {
            Big();
            var vampire = Place(Two, 0, 200, 100, Vampire);
            vampire.Hp = 900;
            var charmer = Place(One, 0, 100, 1000, new PassiveSpec(PassiveType.MindControlOnKill));
            Ok(Match.AttackUnit(One, charmer.Id, vampire.Id));
            Assert.AreEqual((One, 200), (vampire.Controller, vampire.Hp));
        }

        // ---- HP above the maximum ----

        [Test]
        public void AHealSpellNeverCutsIt()
        {
            Big(false, SpellDefinition.Spell("heal", Rarity.Common, 2, SpellEffect.HealUnit, 50), SpellDefinition.Spell("heal2", Rarity.Common, 2, SpellEffect.HealUnit, 50));
            var vampire = Place(One, 0, 200, 200, Vampire);
            vampire.Hp = 270;
            Cast(vampire);
            Assert.AreEqual((270, 200), Hp(vampire));
            vampire.Hp = 180;
            Cast(vampire);
            Assert.AreEqual((200, 200), Hp(vampire), "and still stops at the maximum");
        }

        [Test]
        public void TheTurnStartHealLeavesItAlone()
        {
            var vampire = Place(One, 0, Unit("vampire", 200, 200, Vampire, Healers));
            vampire.Hp = 270;
            EndTurns(2);
            Assert.AreEqual((270, 200), Hp(vampire));
            vampire.Hp = 170;
            EndTurns(2);
            Assert.AreEqual((200, 200), Hp(vampire));
        }

        [Test]
        public void LosingASynergyOnlyTakesWhatTheSynergyGave()
        {
            var vampire = Place(One, 0, Unit("vampire", 100, 200, Vampire, Giants));
            for (int round = 0; round < 3; round++)
            {
                var friend = Place(One, 1, Unit("friend", 100, 1, null, Giants));
                EndTurns(2);
                if (round == 0) vampire.Hp += 70;
                Assert.AreEqual((220, 150), Hp(vampire));
                friend.ApplyBurn(100000, 1);
                EndTurns(2);
                Assert.AreEqual((170, 100), Hp(vampire));
            }
        }

        [Test]
        public void TheEndOfTheMoonLeavesIt()
        {
            var beasts = new SynergyGroup("beasts");
            var wolf = Place(One, 0, Unit("wolf", 100, 20, new PassiveSpec(PassiveType.FullMoon, moonTurns: 1, moonGroup: "beasts"), beasts));
            var vampire = Place(One, 1, Unit("vampire", 100, 200, Vampire, beasts));
            EndTurns(2);
            Assert.AreEqual((150, 150), Hp(vampire));
            vampire.Hp += 70;
            wolf.ApplyBurn(100000, 1);
            EndTurns(2);
            Assert.AreEqual((170, 100), Hp(vampire));
        }

        [Test]
        public void ABonusMayLiftTheMaximumAboveItForAWhile()
        {
            // 20 of 100, 70 of 150, 70 of 100 with the bonus gone: those 50 are not given again.
            var vampire = new UnitCard(1, Unit("vampire", 100, 200, Vampire), One) { Hp = 20 };
            vampire.SetSynergy(0, 50);
            vampire.SetSynergy(0, 0);
            Assert.AreEqual((70, 100), Hp(vampire));
            vampire.Hp += 70;
            Assert.AreEqual((140, 100), Hp(vampire));
            vampire.SetSynergy(0, 50);
            Assert.AreEqual((140, 150), Hp(vampire));
            vampire.SetSynergy(0, 0);
            Assert.AreEqual((140, 100), Hp(vampire), "the 40 above the maximum were never the synergy's");

            vampire.SetSynergy(0, 50);
            vampire.Hp -= 30;
            vampire.SetSynergy(0, 0);
            Assert.AreEqual((110, 100), Hp(vampire), "damage takes them first");
        }

        /// <summary>Any history of hits, bites, heals, synergies and moons: a bonus that comes and goes is no source of HP.</summary>
        [Test]
        public void NoHistoryTurnsABonusIntoAHeal()
        {
            for (int seed = 0; seed < 3000; seed++)
            {
                var random = new Random(seed);
                var unit = new UnitCard(1, Unit("vampire", 100, 200, Vampire), One);
                int fed = 0, healed = 0, taken = 0;
                for (int step = 0; step < 40; step++)
                {
                    switch (random.Next(5))
                    {
                        case 0: unit.SetSynergy(0, random.Next(3) * 50); break;
                        case 1: unit.SetAura(1 + random.Next(3) * 0.5); break;
                        case 2:
                            int bite = random.Next(80);
                            unit.Hp += bite;
                            fed += bite;
                            break;
                        case 3:
                            int before = unit.Hp;
                            unit.Heal(random.Next(80));
                            Assert.IsTrue(unit.Hp >= before && (unit.Hp == before || unit.Hp <= unit.MaxHp));
                            healed += unit.Hp - before;
                            break;
                        default:
                            int hit = random.Next(Math.Min(unit.Hp, 90));
                            unit.Hp -= hit;
                            taken += hit;
                            break;
                    }
                    Assert.Greater(unit.Hp, 0, "losing a bonus never kills");
                    // The most both bonuses can have given: 100 and 100, once.
                    Assert.LessOrEqual(unit.Hp, 100 + fed + healed - taken + 200, "seed " + seed);
                }
                unit.SetSynergy(0, 0);
                unit.SetAura(1);
                int above = unit.Hp - unit.MaxHp;
                unit.SetSynergy(0, 50);
                unit.SetSynergy(0, 0);
                int once = unit.Hp;
                if (above >= 0) Assert.AreEqual(100 + above, once, "extra HP come through unharmed, seed " + seed);
                for (int i = 0; i < 3; i++)
                {
                    unit.SetSynergy(0, 50);
                    unit.SetSynergy(0, 0);
                    Assert.AreEqual(once, unit.Hp, "seed " + seed);
                }
            }
        }
    }
}
