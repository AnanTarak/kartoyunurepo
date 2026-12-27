using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>
    /// Turn economy. Start-of-turn order: refresh attacks, graveyard (revive roll, then wait
    /// counter), spell cooldowns, synergy shields and heals, burn, poison, draw. The graveyard goes
    /// before burn and poison so a unit they kill now still waits its full time. Synergies go before
    /// them so their shield already helps, and after the graveyard so a revived unit counts. Burn and
    /// poison are separate hits: whatever the burn sets off is over before the poison acts.
    /// </summary>
    sealed class TurnSystem
    {
        readonly MatchContext _context;

        MatchState State => _context.State;

        public TurnSystem(MatchContext context) => _context = context;

        public void BeginTurn(PlayerSide side)
        {
            State.ActiveSide = side;
            State.TurnNumber++;
            _context.Events.Publish(new TurnStarted(side, State.TurnNumber));

            var player = State.Active;
            RefreshAttacks(player);
            TickGraveyard(player);
            TickSpellCooldowns(player);
            _context.Synergies.Refresh();
            _context.Synergies.ApplyTurnStart(player);
            QueueBurn(player);
            QueuePoison(player);
        }

        public void EndTurn() => _context.Events.Publish(new TurnEnded(State.ActiveSide));

        /// <summary>Fills the hand from the queue. An empty queue is fine: the hand just stays short.</summary>
        public void RefillHand(PlayerState player)
        {
            while (player.Hand.Count < State.Config.HandSize && player.DrawQueue.Count > 0)
            {
                var unit = player.DrawQueue[0];
                player.DrawQueue.RemoveAt(0);
                player.Hand.Add(unit);
                _context.Events.Publish(new UnitDrawn(player.Side, unit.Id, unit.Definition.Id));
            }
        }

        static void RefreshAttacks(PlayerState player)
        {
            foreach (var unit in player.Board)
                if (unit != null)
                    unit.CanAttack = true;
        }

        void TickGraveyard(PlayerState player)
        {
            foreach (var unit in player.Graveyard.ToArray())
            {
                if (TryRevive(player, unit)) continue;

                unit.WaitTurns--;
                if (unit.WaitTurns > 0) continue;

                player.Graveyard.Remove(unit);
                player.DrawQueue.Add(unit);
                _context.Events.Publish(new UnitReturnedToQueue(player.Side, unit.Id));
            }
        }

        bool TryRevive(PlayerState player, UnitCard unit)
        {
            if (!unit.Has(PassiveType.ReviveLightningChance)) return false;

            int slot = player.FirstEmptySlot();
            if (slot < 0 || State.Random.NextDouble() >= unit.Passive.ReviveChance) return false;

            player.Graveyard.Remove(unit);
            unit.Reset(player.Side); // CanAttack stays false for this turn.
            player.Board[slot] = unit;
            _context.Events.Publish(new UnitRevived(player.Side, unit.Id, slot));
            return true;
        }

        void TickSpellCooldowns(PlayerState player)
        {
            foreach (var spell in player.SpellCooldown.ToArray())
            {
                spell.CooldownLeft--;
                if (spell.CooldownLeft > 0) continue;

                player.SpellCooldown.Remove(spell);
                player.SpellHand.Add(spell);
                _context.Events.Publish(new SpellReady(player.Side, spell.Id));
            }
        }

        void QueueBurn(PlayerState player)
        {
            var hits = new List<UnitHit>();
            foreach (var unit in player.Board)
            {
                if (unit == null || unit.BurnTurns <= 0) continue;
                hits.Add(new UnitHit(unit, unit.BurnDamage, DamageKind.Burn));
                unit.ConsumeBurnTurn();
            }
            if (hits.Count > 0) _context.Queue.Enqueue(new DamageUnitsAction(hits));
        }

        void QueuePoison(PlayerState player)
        {
            var hits = new List<UnitHit>();
            foreach (var unit in player.Board)
            {
                if (unit == null || unit.PoisonTurns <= 0) continue;
                hits.Add(new UnitHit(unit, unit.PoisonDamage, DamageKind.Poison));
                unit.ConsumePoisonTurn();
            }
            if (hits.Count > 0) _context.Queue.Enqueue(new DamageUnitsAction(hits));
        }
    }
}
