using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PatatesJoe.Core.Events;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>
    /// The design's edge cases, one test each. Every check is collected, so the log shows the
    /// whole expected/actual table even when an early check fails.
    /// </summary>
    public sealed class EdgeCaseScenarioTests : MatchTestBase
    {
        readonly List<(string label, string expected, string actual)> _checks =
            new List<(string, string, string)>();

        void Check(string label, object expected, object actual) =>
            _checks.Add((label, expected.ToString(), actual?.ToString() ?? "null"));

        void Report(string scenario)
        {
            int failed = _checks.Count(c => c.expected != c.actual);
            var log = new StringBuilder($"[{(failed == 0 ? "PASS" : "FAIL")}] {scenario}\n");
            foreach (var (label, expected, actual) in _checks)
                log.Append($"  {(expected == actual ? "ok  " : "FAIL")} {label} | beklenen: {expected} | gerçekleşen: {actual}\n");
            _checks.Clear();

            Debug.Log(log.ToString());
            Assert.AreEqual(0, failed, log.ToString());
        }

        [Test]
        public void S1_FryerKillsBomb_ChainDamagesAlliesInOrder()
        {
            var names = new Dictionary<int, string>();
            UnitCard Named(string name, UnitCard unit) { names[unit.Id] = name; return unit; }

            Named("sol", Place(Two, 0));
            Named("bomba", Place(Two, 1, passive: Bomb(4)));
            Named("tank", Place(Two, 2, hp: 50));       // Survives the blast, then the wipe takes it.
            Named("bomba2", Place(Two, 3, hp: 50, passive: Bomb(9)));
            Named("uc", Place(Two, 4));                  // Killed by bomba2 before the wipe reaches it.
            var ally = Place(One, 0);
            var fryer = GiveToHand(One, Unit("fritoz",
                passive: new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 10)));

            int before = Match.Events.History.Count;
            Check("Fritöz oynandı", CommandResult.Ok, Match.PlayUnit(One, fryer.Id, 1));

            var order = new List<string>();
            foreach (var e in Match.Events.History.Skip(before))
            {
                switch (e)
                {
                    case PlayerDamaged n: order.Add($"yağ-{n.Amount}"); break;
                    case UnitDied d: order.Add($"{names[d.UnitId]} öldü"); break;
                    case UnitExploded x: order.Add($"{names[x.UnitId]} patladı"); break;
                    case UnitDamaged h: order.Add($"{names[h.UnitId]}-{h.Amount}"); break;
                }
            }
            Check("olay sırası",
                "yağ-10 > sol öldü > bomba öldü > bomba patladı > tank-4 > tank öldü > " +
                "bomba2 öldü > bomba2 patladı > uc-9 > uc öldü",
                string.Join(" > ", order));
            Check("rakip tahtada kalan", 0, Match.State[Two].Board.Count(u => u != null));
            Check("rakip mezarlığı", 5, Match.State[Two].Graveyard.Count);
            Check("Fritöz tarafındaki dostun canı", 5, ally.Hp);
            Report("1. Fritöz -> Canlı Bomba zinciri");
        }

        [Test]
        public void S2_SniperCancelsFireballProjectileCompletely()
        {
            StartMatch(spellsOne: new[]
            {
                SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2),
                SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2)
            });
            var left = Place(Two, 0, hp: 10);
            var target = Place(Two, 1, hp: 10);
            var right = Place(Two, 2, hp: 10);
            var sniper = Place(Two, 4, passive: new PassiveSpec(PassiveType.InterceptProjectile));
            var spells = Match.GetView(One).SpellHand;

            string Hp() => $"{left.Hp}/{target.Hp}/{right.Hp}";
            int Burning() => new[] { left, target, right }.Count(u => u.BurnTurns > 0);

            Check("büyü atıldı", CommandResult.Ok, Match.CastSpell(One, spells[0].Id, target.Id));
            Check("vuran nişancı", sniper.Id, EventsOf<ProjectileIntercepted>().SingleOrDefault()?.InterceptorId);
            Check("can sol/hedef/sağ", "10/10/10", Hp());
            Check("yanan birim", 0, Burning());
            Check("büyü harcandı (cooldown)", 1, Match.State[One].SpellCooldown.Count);
            EndTurns(1);
            Check("rakip tur başı DoT sonrası can", "10/10/10", Hp());

            // Control: the same spell does work once the sniper is gone.
            EndTurns(1);
            Match.State[Two].Board[4] = null;
            Check("nişancısız atış", CommandResult.Ok, Match.CastSpell(One, spells[1].Id, target.Id));
            Check("nişancısız can", "8/4/8", Hp());
            Check("nişancısız yanan birim", 3, Burning());
            Report("2. Keskin Nişancı, Alev Topu mermisini iptal eder");
        }

        [Test]
        public void S3_StolenUnitReturnsToOwnerAndTheDrawCycleKeepsMoving()
        {
            // The victim comes from Two's real 8-card deck, so the whole cycle can be followed.
            EndTurns(1);
            var two = Match.State[Two];
            var victim = two.Hand[0];
            Ok(Match.PlayUnit(Two, victim.Id, 0));

            var charmer = Place(One, 0, attack: 9, passive: new PassiveSpec(PassiveType.MindControlOnKill));
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Check("çalınan kartın tarafı", One, victim.Controller);
            Check("çalınan kartın canı", victim.Definition.MaxHp, victim.Hp);
            Check("çalınınca sahibin mezarlığı", 0, two.Graveyard.Count);

            EndTurns(1);
            Check("kart çalınmışken sahibin eli", 4, two.Hand.Count);
            Check("kart çalınmışken draw queue", 3, two.DrawQueue.Count);

            var avenger = Place(Two, 4, attack: 9);
            Ok(Match.AttackUnit(Two, avenger.Id, victim.Id));
            Check("ölünce sahibin mezarlığında", true, two.Graveyard.Contains(victim));
            Check("hırsızın mezarlığında", false, Match.State[One].Graveyard.Contains(victim));
            Check("bekleme sayacı", 2, victim.WaitTurns);

            // Two keeps playing one unit per turn.
            PlayTurnAndReturn(1);
            Check("1 tur sonra sayaç", 1, victim.WaitTurns);
            Check("1 tur sonra el", 4, two.Hand.Count);

            PlayTurnAndReturn(2);
            Check("2 tur sonra mezarlıkta", false, two.Graveyard.Contains(victim));
            Check("2 tur sonra kuyruğun sonunda", true, two.DrawQueue.LastOrDefault() == victim);
            Check("2 tur sonra el", 4, two.Hand.Count);

            PlayTurnAndReturn(3);
            Check("3 tur sonra el", 4, two.Hand.Count);
            PlayTurnAndReturn(0);
            Check("kart yeniden çekildi", true, two.Hand.Contains(victim));
            Check("son durumda el", 4, two.Hand.Count);
            Report("3. Sevimli'nin çaldığı kart sahibine döner, cycle aksamaz");

            void PlayTurnAndReturn(int slot)
            {
                Ok(Match.PlayUnit(Two, two.Hand[0].Id, slot));
                EndTurns(1);
            }
        }

        [Test]
        public void S4_GuardBlocksDirectPlayerAttacks()
        {
            var first = Place(One, 0, attack: 9);
            var second = Place(One, 1, attack: 9);
            var guard = Place(Two, 2, passive: new PassiveSpec(PassiveType.GuardPlayer));

            Check("kalkan varken oyuncuya saldırı", CommandResult.PlayerGuarded, Match.AttackPlayer(One, first.Id));
            Check("Oyuncu Canı", 30, Match.State[Two].PlayerHp);
            Check("saldırı hakkı harcanmadı", true, first.CanAttack);
            Check("kalkana saldırı", CommandResult.Ok, Match.AttackUnit(One, first.Id, guard.Id));
            Check("kalkan ölünce oyuncuya saldırı", CommandResult.Ok, Match.AttackPlayer(One, second.Id));
            Check("Oyuncu Canı (30-9)", 21, Match.State[Two].PlayerHp);
            Report("4. Canlı Kalkan oyuncuyu korur");
        }

        [Test]
        public void S5_RevivedWizardCannotAttackThatTurn()
        {
            var killer = Place(One, 0, attack: 9);
            var wizard = Place(Two, 0,
                passive: new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.35));
            Ok(Match.AttackUnit(One, killer.Id, wizard.Id));
            Check("ölünce mezarlıkta", true, Match.State[Two].Graveyard.Contains(wizard));

            Random.Roll = 0; // The revive roll succeeds.
            EndTurns(1);
            Check("kendi tur başında sahada", true, Match.State.IsOnBoard(wizard));
            Check("can", 5, wizard.Hp);
            Check("CanAttack", false, wizard.CanAttack);
            Check("saldırı denemesi", CommandResult.AttackerExhausted, Match.AttackPlayer(Two, wizard.Id));
            EndTurns(2);
            Check("sonraki turunda CanAttack", true, wizard.CanAttack);
            Report("5. Dirilen Büyücü saldırı hakkı olmadan başlar");
        }

        [Test]
        public void S6_SpellsChainWithoutEndingTheTurn()
        {
            StartMatch(spellsOne: new[]
            {
                SpellDefinition.Projectile("roket", Rarity.Rare, 2, 2),
                SpellDefinition.Spell("guc", Rarity.Common, 2, SpellEffect.BuffAttack, 2),
                SpellDefinition.Spell("oyuncu_can", Rarity.Common, 2, SpellEffect.HealPlayer, 5)
            });
            Match.State[One].PlayerHp = 20;
            var ally = Place(One, 0);
            var enemy = Place(Two, 0);
            var spells = Match.GetView(One).SpellHand;
            int turn = Match.State.TurnNumber;

            Check("1. büyü", CommandResult.Ok, Match.CastSpell(One, spells[0].Id, enemy.Id));
            Check("2. büyü", CommandResult.Ok, Match.CastSpell(One, spells[1].Id, ally.Id));
            Check("3. büyü", CommandResult.Ok, Match.CastSpell(One, spells[2].Id));
            Check("etkiler düşman/saldırı/oyuncu", "3/5/25", $"{enemy.Hp}/{ally.Attack}/{Match.State[One].PlayerHp}");
            Check("sıra hâlâ", $"One, tur {turn}", $"{Match.ActiveSide}, tur {Match.State.TurnNumber}");
            Check("faz", MatchPhase.Main, Match.Phase);
            Check("cooldown'daki büyü tekrar", CommandResult.CardNotInHand, Match.CastSpell(One, spells[2].Id));
            Check("büyülerden sonra saldırı", CommandResult.Ok, Match.AttackPlayer(One, ally.Id));
            Check("büyülerden sonra birim oynama", CommandResult.Ok,
                Match.PlayUnit(One, Match.GetView(One).Hand[0].Id, 1));
            Check("birim oynayınca sıra", Two, Match.ActiveSide);
            Report("6. Büyüler art arda atılır, tur bitmez");
        }
    }
}
