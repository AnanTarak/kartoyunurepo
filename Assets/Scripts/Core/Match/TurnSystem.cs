using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>
    /// Turn economy. Start-of-turn order: end of the protection of new units, refresh attacks, graveyard (revive roll, then wait
    /// counter), spell cooldowns, synergy shields and heals, astronaut shields, burn, poison, full moon, draw. The graveyard goes
    /// before burn and poison so a unit they kill now still waits its full time. Synergies go before
    /// them so their shield already helps, and after the graveyard so a revived unit counts. The astronaut comes after the
    /// synergies: they only top a shield up, and what it adds would count towards that. Burn and
    /// poison are separate hits: whatever the burn sets off is over before the poison acts. The moon comes last
    /// because its unit has to live through all of that.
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
            EndProtection(State.Active); // Before anyone sees the new turn, and before a unit comes back with a new one.
            _context.Events.Publish(new TurnStarted(side, State.TurnNumber));

            var player = State.Active;
            RefreshAttacks(player);
            TickGraveyard(player);
            TickSpellCooldowns(player);
            _context.RefreshStats();
            _context.Synergies.ApplyTurnStart(player);
            ShieldAllies(player);
            QueueBurn(player);
            QueuePoison(player);
            _context.Queue.Enqueue(new CountMoonTurnsAction(side));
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

        static void EndProtection(PlayerState player)
        {
            foreach (var unit in player.Board)
                if (unit != null)
                    unit.Protection = 0;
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
                unit.Reset(player.Side); // Forgets its revivals.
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
            unit.Reset(player.Side, unit.ReviveStacks + 1);
            unit.CanAttack = unit.Passive.RevivesReady;
            unit.Protection = State.Config.DeployProtection;
            player.Board[slot] = unit;
            _context.Events.Publish(new UnitRevived(player.Side, unit.Id, slot, unit.ReviveStacks));
            return true;
        }

        /// <summary>Every astronaut on this side counts, whoever owns it. Added to what is there, without a maximum.</summary>
        void ShieldAllies(PlayerState player)
        {
            int amount = 0;
            foreach (var unit in player.Board)
                if (unit != null && unit.Has(PassiveType.ShieldAlliesOnTurnStart)) amount += unit.Passive.AllyShield;
            if (amount <= 0) return;
            foreach (var unit in player.Board)
            {
                if (unit == null) continue;
                unit.Shield += amount;
                _context.Events.Publish(new UnitShielded(unit.Id, amount, unit.Shield));
            }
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
            if (hits.Count > 0) _context.Queue.Enqueue(new DamageUnitsAction(hits, canBeDodged: false));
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
            if (hits.Count > 0) _context.Queue.Enqueue(new DamageUnitsAction(hits, canBeDodged: false));
        }
    }
}
