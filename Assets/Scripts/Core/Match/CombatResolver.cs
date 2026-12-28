using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>Validates attacks and spells and turns them into queued actions.</summary>
    sealed class CombatResolver
    {
        readonly MatchContext _context;

        MatchState State => _context.State;

        public CombatResolver(MatchContext context) => _context = context;

        // ---- Attacks ----

        public CommandResult AttackUnit(PlayerSide side, int attackerId, int targetId)
        {
            var check = CheckAttacker(side, attackerId, out var attacker);
            if (check != CommandResult.Ok) return check;

            var target = State.FindOnBoard(targetId);
            if (target == null || target.Controller == side) return CommandResult.InvalidTarget;

            attacker.CanAttack = false;
            _context.Events.Publish(new AttackDeclared(attacker.Id, target.Id));

            var hits = new List<UnitHit> { new UnitHit(target, attacker.Attack, DamageKind.Attack, attacker) };
            if (attacker.SplashDamage > 0)
            {
                var defender = State[target.Controller];
                foreach (var neighbour in defender.Neighbours(defender.SlotOf(target)))
                    hits.Add(new UnitHit(neighbour, attacker.SplashDamage, DamageKind.Splash, attacker));
            }
            if (State.Config.DefenderRetaliates)
                hits.Add(new UnitHit(attacker, target.Attack, DamageKind.Retaliation, target));

            _context.Queue.Enqueue(new DamageUnitsAction(hits));
            return CommandResult.Ok;
        }

        public CommandResult AttackNexus(PlayerSide side, int attackerId)
        {
            var check = CheckAttacker(side, attackerId, out var attacker);
            if (check != CommandResult.Ok) return check;

            var enemy = side.Opponent();
            if (State[enemy].FirstOnBoard(PassiveType.GuardNexus) != null) return CommandResult.NexusGuarded;

            attacker.CanAttack = false;
            _context.Events.Publish(new AttackDeclared(attacker.Id, null));
            _context.Queue.Enqueue(new DamageNexusAction(enemy, attacker.Attack, DamageKind.Attack));
            return CommandResult.Ok;
        }

        CommandResult CheckAttacker(PlayerSide side, int attackerId, out UnitCard attacker)
        {
            attacker = State.FindOnBoard(attackerId);
            if (attacker == null || attacker.Controller != side) return CommandResult.InvalidAttacker;
            return attacker.CanAttack ? CommandResult.Ok : CommandResult.AttackerExhausted;
        }

        // ---- Spells ----

        public CommandResult CastSpell(PlayerSide side, int spellId, int? targetId)
        {
            var player = State[side];
            var spell = player.SpellHand.Find(s => s.Id == spellId);
            if (spell == null) return CommandResult.CardNotInHand;

            var definition = spell.Definition;
            var target = targetId.HasValue ? State.FindOnBoard(targetId.Value) : null;
            if (!IsValidTarget(definition.Target, side, targetId, target)) return CommandResult.InvalidTarget;

            player.SpellHand.Remove(spell);
            spell.CooldownLeft = definition.CooldownTurns;
            player.SpellCooldown.Add(spell);
            _context.Events.Publish(new SpellCast(side, spell.Id, definition.Id, targetId));

            if (definition.Type == CardType.ProjectileSpell)
                LaunchProjectile(side, spell, target);
            else
                ApplySpell(player, definition, target);
            return CommandResult.Ok;
        }

        static bool IsValidTarget(SpellTarget rule, PlayerSide side, int? targetId, UnitCard target)
        {
            switch (rule)
            {
                case SpellTarget.None: return targetId == null;
                case SpellTarget.EnemyUnit: return target != null && target.Controller != side;
                case SpellTarget.FriendlyUnit: return target != null && target.Controller == side;
                default: return false;
            }
        }

        void LaunchProjectile(PlayerSide side, SpellCardInstance spell, UnitCard target)
        {
            // Every sniper gets its own shot, left to right, until one hits.
            foreach (var sniper in State[side.Opponent()].Board)
            {
                if (sniper == null || sniper.PendingDeath || !sniper.Has(PassiveType.InterceptProjectile)) continue;
                if (State.Random.NextDouble() < sniper.Passive.InterceptChance)
                {
                    _context.Events.Publish(new ProjectileIntercepted(spell.Id, sniper.Id));
                    return;
                }
                _context.Events.Publish(new InterceptMissed(spell.Id, sniper.Id));
            }

            _context.Queue.Enqueue(new DamageUnitsAction(ProjectileHits(spell.Definition, target)));
        }

        /// <summary>Main hit plus splash on the target's neighbours. Burn applies to everyone hit.</summary>
        List<UnitHit> ProjectileHits(SpellDefinition d, UnitCard target)
        {
            var hits = new List<UnitHit>
            {
                new UnitHit(target, d.Amount, DamageKind.Projectile, null, d.BurnDamage, d.BurnTurns)
            };
            if (d.SplashDamage <= 0) return hits;

            var player = State[target.Controller];
            foreach (var neighbour in player.Neighbours(player.SlotOf(target)))
                hits.Add(new UnitHit(neighbour, d.SplashDamage, DamageKind.Splash, null, d.BurnDamage, d.BurnTurns));
            return hits;
        }

        /// <summary>The same for all three. Nothing is thrown, so no sniper is asked.</summary>
        List<UnitHit> PoisonHits(SpellDefinition d, UnitCard target)
        {
            UnitHit Hit(UnitCard unit) => new UnitHit(unit, d.Amount, DamageKind.Poison,
                poisonDamage: d.PoisonDamage, poisonTurns: d.PoisonTurns);

            var hits = new List<UnitHit> { Hit(target) };
            var player = State[target.Controller];
            foreach (var neighbour in player.Neighbours(player.SlotOf(target))) hits.Add(Hit(neighbour));
            return hits;
        }

        void ApplySpell(PlayerState player, SpellDefinition definition, UnitCard target)
        {
            switch (definition.Effect)
            {
                case SpellEffect.HealUnit:
                    target.Hp = System.Math.Min(target.MaxHp, target.Hp + definition.Amount);
                    _context.Events.Publish(new UnitHealed(target.Id, target.Hp));
                    break;
                case SpellEffect.HealNexus:
                    player.NexusHp = System.Math.Min(State.Config.NexusHpOf(player.Side), player.NexusHp + definition.Amount);
                    _context.Events.Publish(new NexusHealed(player.Side, player.NexusHp));
                    break;
                case SpellEffect.BuffAttack:
                    target.BonusAttack += definition.Amount;
                    _context.Events.Publish(new UnitBuffed(target.Id, target.Attack));
                    break;
                case SpellEffect.ShieldUnit:
                    target.Shield += definition.Amount;
                    _context.Events.Publish(new UnitShielded(target.Id, definition.Amount, target.Shield));
                    break;
                case SpellEffect.PoisonArea:
                    _context.Queue.Enqueue(new DamageUnitsAction(PoisonHits(definition, target)));
                    break;
            }
        }
    }
}
