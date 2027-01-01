using System.Collections.Generic;
using System.Linq;

namespace PatatesJoe.Core
{
    /// <summary>
    /// Placeholder opponent. Issues one command per call and decides only from its own
    /// <see cref="MatchView"/>, so it cannot peek at the other hand.
    /// </summary>
    public sealed class SimpleBot
    {
        readonly PlayerSide _side;
        readonly IRandom _random;

        public SimpleBot(PlayerSide side, IRandom random)
        {
            _side = side;
            _random = random;
        }

        public CommandResult Act(MatchStateMachine match)
        {
            var view = match.GetView(_side);
            var mine = view.Self.Board.Where(u => u != null).ToList();
            var enemies = view.Opponent.Board.Where(u => u != null).ToList();

            foreach (var spell in view.SpellHand)
            {
                bool isProjectile = spell.Type == CardType.ProjectileSpell;
                if (!isProjectile && spell.Effect == SpellEffect.PoisonArea && enemies.Count > 0)
                    return match.CastSpell(_side, spell.Id, MostCrowded(view.Opponent).Id);
                if (!isProjectile && spell.Effect == SpellEffect.ShieldUnit && mine.Count > 0)
                    return match.CastSpell(_side, spell.Id, MostValuable(mine).Id);
                if (spell.Target == SpellTarget.EnemyUnit && enemies.Count > 0)
                    return match.CastSpell(_side, spell.Id, Weakest(enemies).Id);
                if (spell.Target == SpellTarget.FriendlyUnit && mine.Count > 0)
                    return match.CastSpell(_side, spell.Id, mine.OrderByDescending(u => u.MaxHp - u.Hp).First().Id);
                if (spell.Target == SpellTarget.None && view.Self.PlayerHp * 3 <= view.Self.PlayerMaxHp * 2)
                    return match.CastSpell(_side, spell.Id);
            }

            var attacker = mine.FirstOrDefault(u => u.CanAttack);
            if (attacker != null)
            {
                if (view.Opponent.PlayerGuarded)
                    return match.AttackUnit(_side, attacker.Id, enemies.First(u => u.Passive == PassiveType.GuardPlayer).Id);
                if (enemies.Count == 0 || _random.NextDouble() < 0.4)
                    return match.AttackPlayer(_side, attacker.Id);
                return match.AttackUnit(_side, attacker.Id, (attacker.SplashDamage > 0 ? MostCrowded(view.Opponent) : Weakest(enemies)).Id);
            }

            // The board wipe also hurts its owner, by what it costs right now, so keep it for a crowded enemy board.
            var playable = view.Hand
                .Where(u => u.Passive != PassiveType.BoardWipeSelfDamage || (enemies.Count >= 2 && Survives(view.Self, u.SelfDamage)))
                .ToList();
            var freeSlots = Enumerable.Range(0, view.Self.Board.Count).Where(i => view.Self.Board[i] == null).ToList();
            return playable.Count > 0 && freeSlots.Count > 0
                ? match.PlayUnit(_side, Pick(playable).Id, Pick(freeSlots))
                : match.EndTurn(_side);
        }

        /// <summary>More than two fifths of the player are left after paying this much.</summary>
        static bool Survives(PlayerView player, int damage) => (player.PlayerHp - damage) * 5L > player.PlayerMaxHp * 2L;

        static UnitView Weakest(IEnumerable<UnitView> units) => units.OrderBy(u => u.DamageToKill).First();

        /// <summary>A guard first: everything behind it is safe while it stands.</summary>
        static UnitView MostValuable(IEnumerable<UnitView> units) => units
            .OrderByDescending(u => u.Passive == PassiveType.GuardPlayer).ThenByDescending(u => u.Attack + u.Hp).First();

        /// <summary>The unit whose slot lets a splash hit the most units.</summary>
        static UnitView MostCrowded(PlayerView player) => player.Board
            .Select((unit, slot) => (unit, slot)).Where(u => u.unit != null)
            .OrderByDescending(u => player.SplashSlots(u.slot).Count()).First().unit;

        T Pick<T>(IReadOnlyList<T> items) => items[_random.NextInt(items.Count)];
    }
}
