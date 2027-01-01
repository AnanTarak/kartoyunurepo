using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core.Events;
using PatatesJoe.UI;

namespace PatatesJoe.Core.Tests
{
    public sealed class TargetingPreviewTests : MatchTestBase
    {
        static readonly SpellDefinition Fireball =
            SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2);

        static HoverTarget Over(PlayerSide side, int slot) => new HoverTarget { Side = side, Slot = slot, Board = true };

        TargetingPreview Preview(Selection selection, HoverTarget hover) =>
            TargetingPreview.Compute(Match.GetView(One), selection, hover);

        [Test]
        public void WithoutASelectionOnlyTheUnitUnderThePointerIsHovered()
        {
            Place(One, 1);
            Assert.AreEqual(Highlight.Hover, Preview(null, Over(One, 1)).Mine[1]);
            Assert.AreEqual(Highlight.None, Preview(null, Over(One, 2)).Mine[2]);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        public void SpellPreviewMarksExactlyTheUnitsTheSpellThenHits(int slot)
        {
            StartMatch(new MatchConfig(playerHp: 30, boardSlots: 5), new[] { Fireball });
            foreach (int i in new[] { 0, 1, 2, 4 }) Place(Two, i, hp: 20);
            var spell = Match.GetView(One).SpellHand.Single();
            var preview = Preview(new Selection { Spell = spell }, Over(Two, slot));

            var board = Match.State[Two].Board.ToArray();
            Ok(Match.CastSpell(One, spell.Id, board[slot].Id));
            var hits = EventsOf<UnitDamaged>();
            for (int i = 0; i < 5; i++)
            {
                var hit = board[i] == null ? null : hits.FirstOrDefault(e => e.UnitId == board[i].Id);
                var expected = board[i] == null ? Highlight.None : hit == null ? Highlight.Available
                    : hit.Kind == DamageKind.Splash ? Highlight.Splash : Highlight.Target;
                Assert.AreEqual(expected, preview.Theirs[i], "slot " + i);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        public void BombPreviewMarksExactlyTheUnitsItsAttackThenHits(int slot)
        {
            foreach (int i in new[] { 0, 1, 2, 4 }) Place(Two, i, hp: 20);
            var bomb = Place(One, 3, 5, 5, new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, attackSplash: 0.4));
            var preview = Preview(new Selection { AttackerSlot = 3 }, Over(Two, slot));

            var board = Match.State[Two].Board.ToArray();
            Ok(Match.AttackUnit(One, bomb.Id, board[slot].Id));
            var hits = EventsOf<UnitDamaged>();
            for (int i = 0; i < 5; i++)
            {
                var hit = board[i] == null ? null : hits.FirstOrDefault(e => e.UnitId == board[i].Id);
                Assert.AreEqual(board[i] == null ? Highlight.None : hit == null ? Highlight.Available
                    : hit.Kind == DamageKind.Splash ? Highlight.Splash : Highlight.Target, preview.Theirs[i], "slot " + i);
            }
            Assert.IsFalse(Preview(new Selection { AttackerSlot = 3 }, HoverTarget.Nothing).Theirs.Contains(Highlight.Splash));
        }

        [Test]
        public void AttackPreviewOffersThePlayerOnlyWithoutAGuard()
        {
            Place(One, 0);
            var attack = new Selection { AttackerSlot = 0 };
            Assert.AreEqual(Highlight.Available, Preview(attack, HoverTarget.Nothing).TheirPlayer);
            Assert.AreEqual(Highlight.Selected, Preview(attack, HoverTarget.Nothing).Mine[0]);
            Place(Two, 3, passive: new PassiveSpec(PassiveType.GuardPlayer));
            Assert.AreEqual(Highlight.None, Preview(attack, HoverTarget.Nothing).TheirPlayer);
            Assert.AreEqual(Highlight.Target, Preview(attack, Over(Two, 3)).Theirs[3]);
        }

        [Test]
        public void UnitCardsCanOnlyGoToEmptySlots()
        {
            Place(One, 0);
            var card = new Selection { UnitCard = Match.GetView(One).Hand.First() };
            Assert.AreEqual(Highlight.None, Preview(card, Over(One, 0)).Mine[0]);
            Assert.AreEqual(Highlight.Friendly, Preview(card, Over(One, 1)).Mine[1]);
            Assert.AreEqual(Highlight.Available, Preview(card, Over(One, 1)).Mine[2]);
        }

        [TestCase(Rarity.Common, "S")]
        [TestCase(Rarity.Rare, "N")]
        [TestCase(Rarity.VeryRare, "ÇN")]
        [TestCase(Rarity.Legendary, "E")]
        public void RarityLetters(Rarity rarity, string letter) => Assert.AreEqual(letter, CardView.RarityLetter(rarity));
    }
}
