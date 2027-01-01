using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    readonly struct UnitHit
    {
        public readonly UnitCard Target;
        public readonly int Amount;
        public readonly DamageKind Kind;
        /// <summary>Unit that strikes, credited with the kill and fed by its lifesteal. Null for spells, burn, poison and blasts.</summary>
        public readonly UnitCard Source;
        public readonly int BurnDamage;
        public readonly int BurnTurns;
        public readonly int PoisonDamage;
        public readonly int PoisonTurns;

        public bool HasEffect => Amount > 0 || (BurnDamage > 0 && BurnTurns > 0) || (PoisonDamage > 0 && PoisonTurns > 0);

        public UnitHit(UnitCard target, int amount, DamageKind kind, UnitCard source = null,
            int burnDamage = 0, int burnTurns = 0, int poisonDamage = 0, int poisonTurns = 0)
        {
            Target = target;
            Amount = amount;
            Kind = kind;
            Source = source;
            BurnDamage = burnDamage;
            BurnTurns = burnTurns;
            PoisonDamage = poisonDamage;
            PoisonTurns = poisonTurns;
        }
    }

    /// <summary>
    /// Applies simultaneous hits, then lets the deaths resolve in hit order. A dodge avoids a hit altogether; otherwise a
    /// unit that is new on the board is spared its share, and then the shield takes every kind of damage first. Lifesteal comes after all the hits, so it cannot save a vampire from a blow
    /// of the same moment.
    /// </summary>
    sealed class DamageUnitsAction : IGameAction
    {
        readonly IReadOnlyList<UnitHit> _hits;
        readonly bool _canBeDodged;

        /// <summary>What already burns or poisons a unit cannot be dodged.</summary>
        public DamageUnitsAction(IReadOnlyList<UnitHit> hits, bool canBeDodged = true)
        {
            _hits = hits;
            _canBeDodged = canBeDodged;
        }

        public void Execute(MatchContext context)
        {
            List<(UnitCard vampire, int hp)> stolen = null;
            foreach (var hit in _hits)
            {
                var unit = hit.Target;
                if (unit.PendingDeath || !context.State.IsOnBoard(unit)) continue;
                int amount = DamageShare.Taken(hit.Amount, unit.Protection);
                if (Dodges(context.State, hit))
                {
                    context.Events.Publish(new UnitDodged(unit.Id, amount, hit.Kind));
                    continue;
                }

                if (amount > 0)
                {
                    int absorbed = System.Math.Min(unit.Shield, amount);
                    unit.Shield -= absorbed;
                    unit.Hp -= amount - absorbed;
                    context.Events.Publish(new UnitDamaged(unit.Id, amount, unit.Hp, hit.Kind, absorbed, unit.Shield));

                    int hp = hit.Source?.Passive.StolenHp(amount) ?? 0;
                    if (hp > 0) (stolen = stolen ?? new List<(UnitCard, int)>()).Add((hit.Source, hp));
                }

                if (unit.Hp <= 0)
                {
                    unit.PendingDeath = true;
                    context.Queue.Enqueue(new DeathAction(unit, hit.Kind, hit.Source));
                    continue;
                }
                if (hit.BurnDamage > 0 && hit.BurnTurns > 0)
                {
                    unit.ApplyBurn(hit.BurnDamage, hit.BurnTurns);
                    context.Events.Publish(new UnitBurning(unit.Id, unit.BurnDamage, unit.BurnTurns));
                }
                if (hit.PoisonDamage > 0 && hit.PoisonTurns > 0)
                {
                    unit.ApplyPoison(hit.PoisonDamage, hit.PoisonTurns);
                    context.Events.Publish(new UnitPoisoned(unit.Id, unit.PoisonDamage, unit.PoisonTurns));
                }
            }
            if (stolen == null) return;
            foreach (var (vampire, hp) in stolen) Feed(context, vampire, hp);
        }

        /// <summary>Without a maximum. Whoever is dying or gone gets nothing.</summary>
        internal static void Feed(MatchContext context, UnitCard vampire, int hp)
        {
            if (hp <= 0 || vampire.PendingDeath || !context.State.IsOnBoard(vampire)) return;
            vampire.Hp = (int)System.Math.Min(int.MaxValue, (long)vampire.Hp + hp);
            context.Events.Publish(new UnitHealed(vampire.Id, vampire.Hp));
        }

        /// <summary>One roll per hit, and none for a hit without an effect or a unit without the passive.</summary>
        bool Dodges(MatchState state, UnitHit hit) => _canBeDodged && hit.Target.Has(PassiveType.Dodge) && hit.HasEffect
            && state.Random.NextDouble() < hit.Target.Passive.DodgeChance;
    }

    sealed class DamagePlayerAction : IGameAction
    {
        readonly PlayerSide _side;
        readonly int _amount;
        readonly DamageKind _kind;
        readonly UnitCard _attacker;

        /// <summary>The attacker is only needed for its lifesteal.</summary>
        public DamagePlayerAction(PlayerSide side, int amount, DamageKind kind, UnitCard attacker = null)
        {
            _side = side;
            _amount = amount;
            _kind = kind;
            _attacker = attacker;
        }

        public void Execute(MatchContext context)
        {
            if (_amount <= 0) return;

            var player = context.State[_side];
            player.PlayerHp -= _amount;
            context.Events.Publish(new PlayerDamaged(_side, _amount, player.PlayerHp, _kind));
            if (_attacker != null) DamageUnitsAction.Feed(context, _attacker, _attacker.Passive.StolenHp(_amount));

            if (player.PlayerHp > 0) return;
            context.State.Winner = _side.Opponent();
            context.Events.Publish(new MatchEnded(_side.Opponent()));
        }
    }

    /// <summary>Kills regardless of HP, shield and the protection of new units. Does nothing if an earlier chain already removed the unit.</summary>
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

            _unit.Reset(_unit.Owner, _unit.ReviveStacks);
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
