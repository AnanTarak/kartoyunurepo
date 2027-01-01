namespace PatatesJoe.Core.Events
{
    public enum DamageKind
    {
        Attack,
        Retaliation,
        Splash,
        Burn,
        Projectile,
        Explosion,
        /// <summary>Fritöz: oil damage to its owner, and the board wipe itself.</summary>
        BoardWipe,
        /// <summary>Both the landing hit and the damage at the following turn starts.</summary>
        Poison
    }

    /// <summary>Immutable fact about the match. Carries ids and numbers, never live state.</summary>
    public abstract class GameEvent
    {
        /// <summary>The version of this event the given player may see.</summary>
        public virtual GameEvent VisibleTo(PlayerSide viewer) => this;
    }

    // ---- Turn flow ----

    public sealed class TurnStarted : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int TurnNumber;
        public TurnStarted(PlayerSide side, int turnNumber) { Side = side; TurnNumber = turnNumber; }
    }

    public sealed class TurnEnded : GameEvent
    {
        public readonly PlayerSide Side;
        public TurnEnded(PlayerSide side) { Side = side; }
    }

    public sealed class MatchEnded : GameEvent
    {
        public readonly PlayerSide Winner;
        public MatchEnded(PlayerSide winner) { Winner = winner; }
    }

    // ---- Cards ----

    public sealed class UnitDrawn : GameEvent
    {
        public readonly PlayerSide Side;
        /// <summary>Null when hidden from the viewer.</summary>
        public readonly int? UnitId;
        /// <summary>Null when hidden from the viewer.</summary>
        public readonly string DefinitionId;

        public UnitDrawn(PlayerSide side, int? unitId, string definitionId)
        {
            Side = side; UnitId = unitId; DefinitionId = definitionId;
        }

        public override GameEvent VisibleTo(PlayerSide viewer) =>
            viewer == Side ? this : new UnitDrawn(Side, null, null);
    }

    public sealed class UnitSummoned : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int UnitId;
        public readonly string DefinitionId;
        public readonly int Slot;
        public UnitSummoned(PlayerSide side, int unitId, string definitionId, int slot)
        {
            Side = side; UnitId = unitId; DefinitionId = definitionId; Slot = slot;
        }
    }

    /// <summary>The unit finished its graveyard wait and went to the back of the draw queue.</summary>
    public sealed class UnitReturnedToQueue : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int UnitId;
        public UnitReturnedToQueue(PlayerSide side, int unitId) { Side = side; UnitId = unitId; }
    }

    /// <summary>Sandbox only: a card got other printed numbers. The new ones are in the view.</summary>
    public sealed class UnitRedefined : GameEvent
    {
        public readonly PlayerSide Owner;
        /// <summary>Null when hidden from the viewer.</summary>
        public readonly int? UnitId;
        /// <summary>It lies on the board or in the graveyard, where both players see it.</summary>
        public readonly bool FaceUp;
        public UnitRedefined(PlayerSide owner, int? unitId, bool faceUp) { Owner = owner; UnitId = unitId; FaceUp = faceUp; }

        public override GameEvent VisibleTo(PlayerSide viewer) => FaceUp || viewer == Owner ? this : new UnitRedefined(Owner, null, false);
    }

    // ---- Combat ----

    public sealed class AttackDeclared : GameEvent
    {
        public readonly int AttackerId;
        /// <summary>Null when attacking the player.</summary>
        public readonly int? TargetId;
        public AttackDeclared(int attackerId, int? targetId) { AttackerId = attackerId; TargetId = targetId; }
    }

    public sealed class UnitDamaged : GameEvent
    {
        public readonly int UnitId;
        /// <summary>What it really took: a unit that is new on the board is spared a share.</summary>
        public readonly int Amount;
        public readonly int HpLeft;
        public readonly DamageKind Kind;
        /// <summary>Part of <see cref="Amount"/> the shield took. HP lost is Amount - Absorbed.</summary>
        public readonly int Absorbed;
        public readonly int ShieldLeft;
        public UnitDamaged(int unitId, int amount, int hpLeft, DamageKind kind, int absorbed = 0, int shieldLeft = 0)
        {
            UnitId = unitId; Amount = amount; HpLeft = hpLeft; Kind = kind; Absorbed = absorbed; ShieldLeft = shieldLeft;
        }
    }

    public sealed class PlayerDamaged : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int Amount;
        public readonly int HpLeft;
        public readonly DamageKind Kind;
        public PlayerDamaged(PlayerSide side, int amount, int hpLeft, DamageKind kind)
        {
            Side = side; Amount = amount; HpLeft = hpLeft; Kind = kind;
        }
    }

    public sealed class UnitDied : GameEvent
    {
        public readonly int UnitId;
        /// <summary>Side and slot it died on; its card goes to Owner's graveyard.</summary>
        public readonly PlayerSide Side;
        public readonly int Slot;
        public readonly PlayerSide Owner;
        public readonly DamageKind Kind;
        public UnitDied(int unitId, PlayerSide side, int slot, PlayerSide owner, DamageKind kind)
        {
            UnitId = unitId; Side = side; Slot = slot; Owner = owner; Kind = kind;
        }
    }

    // ---- Passives ----

    public sealed class UnitRevived : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int UnitId;
        public readonly int Slot;
        /// <summary>Revivals in a row, this one included.</summary>
        public readonly int Stacks;
        public UnitRevived(PlayerSide side, int unitId, int slot, int stacks = 1) { Side = side; UnitId = unitId; Slot = slot; Stacks = stacks; }
    }

    /// <summary>The unit vanished in smoke and took nothing of this hit.</summary>
    public sealed class UnitDodged : GameEvent
    {
        public readonly int UnitId;
        /// <summary>What it would have taken.</summary>
        public readonly int Amount;
        public readonly DamageKind Kind;
        public UnitDodged(int unitId, int amount, DamageKind kind) { UnitId = unitId; Amount = amount; Kind = kind; }
    }

    /// <summary>
    /// A mood began or ended over the arena. Sent once per source; <see cref="Remaining"/> says what hangs there afterwards.
    /// </summary>
    public sealed class WorldStateChanged : GameEvent
    {
        public readonly WorldStateKind Kind;
        public readonly bool Began;
        public readonly int SourceId;
        public readonly PlayerSide Side;
        public readonly WorldStateEnd End;
        public readonly WorldStateKind Remaining;
        public WorldStateChanged(WorldStateKind kind, bool began, int sourceId, PlayerSide side, WorldStateEnd end, WorldStateKind remaining)
        {
            Kind = kind; Began = began; SourceId = sourceId; Side = side; End = end; Remaining = remaining;
        }
    }

    public sealed class BoardWiped : GameEvent
    {
        public readonly int SourceId;
        public readonly PlayerSide WipedSide;
        public BoardWiped(int sourceId, PlayerSide wipedSide) { SourceId = sourceId; WipedSide = wipedSide; }
    }

    public sealed class ProjectileIntercepted : GameEvent
    {
        public readonly int SpellId;
        public readonly int InterceptorId;
        public ProjectileIntercepted(int spellId, int interceptorId) { SpellId = spellId; InterceptorId = interceptorId; }
    }

    /// <summary>A sniper shot at the projectile and missed. The projectile flies on.</summary>
    public sealed class InterceptMissed : GameEvent
    {
        public readonly int SpellId;
        public readonly int SniperId;
        public InterceptMissed(int spellId, int sniperId) { SpellId = spellId; SniperId = sniperId; }
    }

    public sealed class UnitBurning : GameEvent
    {
        public readonly int UnitId;
        public readonly int DamagePerTurn;
        public readonly int TurnsLeft;
        public UnitBurning(int unitId, int damagePerTurn, int turnsLeft)
        {
            UnitId = unitId; DamagePerTurn = damagePerTurn; TurnsLeft = turnsLeft;
        }
    }

    /// <summary>Sent when poison is applied. The countdown afterwards is in <see cref="UnitView"/>.</summary>
    public sealed class UnitPoisoned : GameEvent
    {
        public readonly int UnitId;
        public readonly int DamagePerTurn;
        public readonly int TurnsLeft;
        public UnitPoisoned(int unitId, int damagePerTurn, int turnsLeft)
        {
            UnitId = unitId; DamagePerTurn = damagePerTurn; TurnsLeft = turnsLeft;
        }
    }

    /// <summary>A shield was added, by a spell, a synergy or an astronaut.</summary>
    public sealed class UnitShielded : GameEvent
    {
        public readonly int UnitId;
        public readonly int Added;
        /// <summary>Whole shield afterwards.</summary>
        public readonly int Shield;
        public UnitShielded(int unitId, int added, int shield) { UnitId = unitId; Added = added; Shield = shield; }
    }

    /// <summary>A side reached or lost a synergy tier. Not sent when only the member count changes.</summary>
    public sealed class SynergyChanged : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly string GroupId;
        public readonly int Count;
        /// <summary>Index into the group's tiers, -1 for none.</summary>
        public readonly int Tier;
        public readonly int PreviousTier;
        public SynergyChanged(PlayerSide side, string groupId, int count, int tier, int previousTier)
        {
            Side = side; GroupId = groupId; Count = count; Tier = tier; PreviousTier = previousTier;
        }
    }

    public sealed class UnitMindControlled : GameEvent
    {
        public readonly int UnitId;
        public readonly int ControllerUnitId;
        public readonly PlayerSide NewSide;
        public readonly int Slot;
        public UnitMindControlled(int unitId, int controllerUnitId, PlayerSide newSide, int slot)
        {
            UnitId = unitId; ControllerUnitId = controllerUnitId; NewSide = newSide; Slot = slot;
        }
    }

    public sealed class UnitExploded : GameEvent
    {
        public readonly int UnitId;
        public readonly PlayerSide Side;
        public readonly int Slot;
        public UnitExploded(int unitId, PlayerSide side, int slot) { UnitId = unitId; Side = side; Slot = slot; }
    }

    // ---- Spells ----

    public sealed class SpellCast : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int SpellId;
        public readonly string DefinitionId;
        public readonly int? TargetId;
        public SpellCast(PlayerSide side, int spellId, string definitionId, int? targetId)
        {
            Side = side; SpellId = spellId; DefinitionId = definitionId; TargetId = targetId;
        }
    }

    public sealed class SpellReady : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int SpellId;
        public SpellReady(PlayerSide side, int spellId) { Side = side; SpellId = spellId; }
    }

    public sealed class UnitHealed : GameEvent
    {
        public readonly int UnitId;
        /// <summary>Whole HP afterwards. Above the maximum after lifesteal.</summary>
        public readonly int Hp;
        public UnitHealed(int unitId, int hp) { UnitId = unitId; Hp = hp; }
    }

    public sealed class PlayerHealed : GameEvent
    {
        public readonly PlayerSide Side;
        public readonly int Hp;
        public PlayerHealed(PlayerSide side, int hp) { Side = side; Hp = hp; }
    }

    public sealed class UnitBuffed : GameEvent
    {
        public readonly int UnitId;
        public readonly int Attack;
        public UnitBuffed(int unitId, int attack) { UnitId = unitId; Attack = attack; }
    }
}
