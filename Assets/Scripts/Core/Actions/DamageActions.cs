using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    readonly struct UnitHit
    {
        public readonly UnitCard Target;
        public readonly int Amount;
        public readonly DamageKind Kind;
        /// <summary>Unit credited with the kill, or null.</summary>
        public readonly UnitCard Source;
        public readonly int BurnDamage;
        public readonly int BurnTurns;

        public UnitHit(UnitCard target, int amount, DamageKind kind, UnitCard source = null,
            int burnDamage = 0, int burnTurns = 0)
        {
            Target = target;
            Amount = amount;
            Kind = kind;
            Source = source;
            BurnDamage = burnDamage;
            BurnTurns = burnTurns;
        }
    }

    /// <summary>Applies simultaneous hits, then lets the deaths resolve in hit order.</summary>
    sealed class DamageUnitsAction : IGameAction
    {
        readonly IReadOnlyList<UnitHit> _hits;

        public DamageUnitsAction(IReadOnlyList<UnitHit> hits) => _hits = hits;

        public void Execute(MatchContext context)
        {
            foreach (var hit in _hits)
            {
                var unit = hit.Target;
                if (unit.PendingDeath || !context.State.IsOnBoard(unit)) continue;

                if (hit.Amount > 0)
                {
                    unit.Hp -= hit.Amount;
                    context.Events.Publish(new UnitDamaged(unit.Id, hit.Amount, unit.Hp, hit.Kind));
                }

                if (unit.Hp <= 0)
                {
                    unit.PendingDeath = true;
                    context.Queue.Enqueue(new DeathAction(unit, hit.Kind, hit.Source));
                }
                else if (hit.BurnDamage > 0 && hit.BurnTurns > 0)
                {
                    unit.ApplyBurn(hit.BurnDamage, hit.BurnTurns);
                    context.Events.Publish(new UnitBurning(unit.Id, unit.BurnDamage, unit.BurnTurns));
                }
            }
        }
    }

    sealed class DamageNexusAction : IGameAction
    {
        readonly PlayerSide _side;
        readonly int _amount;
        readonly DamageKind _kind;

        public DamageNexusAction(PlayerSide side, int amount, DamageKind kind)
        {
            _side = side;
            _amount = amount;
            _kind = kind;
        }

        public void Execute(MatchContext context)
        {
            if (_amount <= 0) return;

            var player = context.State[_side];
            player.NexusHp -= _amount;
            context.Events.Publish(new NexusDamaged(_side, _amount, player.NexusHp, _kind));

            if (player.NexusHp > 0) return;
            context.State.Winner = _side.Opponent();
            context.Events.Publish(new MatchEnded(_side.Opponent()));
        }
    }

    /// <summary>Kills regardless of HP. Does nothing if an earlier chain already removed the unit.</summary>
    sealed class KillUnitAction : IGameAction
    {
        readonly UnitCard _unit;
        readonly DamageKind _kind;

        public KillUnitAction(UnitCard unit, DamageKind kind)
        {
            _unit = unit;
            _kind = kind;
        }

        public void Execute(MatchContext context)
        {
            if (_unit.PendingDeath || !context.State.IsOnBoard(_unit)) return;
            _unit.PendingDeath = true;
            context.Queue.Enqueue(new DeathAction(_unit, _kind, null));
        }
    }

    /// <summary>
    /// Takes a doomed unit off its slot. Mind control replaces the death entirely (no death
    /// triggers); otherwise the card goes to its owner's graveyard and death passives fire.
    /// </summary>
    sealed class DeathAction : IGameAction
    {
        readonly UnitCard _unit;
        readonly DamageKind _kind;
        readonly UnitCard _killer;

        public DeathAction(UnitCard unit, DamageKind kind, UnitCard killer)
        {
            _unit = unit;
            _kind = kind;
            _killer = killer;
        }

        public void Execute(MatchContext context)
        {
            var state = context.State;
            var side = _unit.Controller;
            var player = state[side];
            int slot = player.SlotOf(_unit);

            player.Board[slot] = null;
            if (TryMindControl(context)) return;

            _unit.Reset(_unit.Owner);
            _unit.WaitTurns = state.Config.GraveyardTurns;
            state[_unit.Owner].Graveyard.Add(_unit);
            context.Events.Publish(new UnitDied(_unit.Id, side, slot, _unit.Owner, _kind));

            if (_unit.Has(PassiveType.ExplodeAlliesOnDeath))
                Explode(context, player, slot);
        }

        bool TryMindControl(MatchContext context)
        {
            bool directKill = _kind == DamageKind.Attack || _kind == DamageKind.Retaliation;
            if (!directKill || _killer == null || !_killer.Has(PassiveType.MindControlOnKill)) return false;
            if (_killer.PendingDeath || !context.State.IsOnBoard(_killer)) return false;

            var thief = context.State[_killer.Controller];
            int slot = thief.FirstEmptySlot();
            if (slot < 0) return false;

            _unit.Reset(thief.Side);
            thief.Board[slot] = _unit;
            context.Events.Publish(new UnitMindControlled(_unit.Id, _killer.Id, thief.Side, slot));
            return true;
        }

        void Explode(MatchContext context, PlayerState player, int slot)
        {
            context.Events.Publish(new UnitExploded(_unit.Id, player.Side, slot));

            var hits = new List<UnitHit>();
            foreach (var ally in player.Neighbours(slot))
                hits.Add(new UnitHit(ally, _unit.Passive.ExplosionDamage, DamageKind.Explosion));
            context.Queue.Enqueue(new DamageUnitsAction(hits));
        }
    }
}
