using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The 3D board. Plays one event at a time: the caller waits for <see cref="Play"/> before
    /// sending the next, which keeps the screen in ActionQueue order.
    /// </summary>
    public sealed class ArenaView : MonoBehaviour
    {
        static readonly Color Fire = new Color(1f, 0.45f, 0.1f);
        static readonly Color Gold = new Color(0.95f, 0.75f, 0.2f);
        static readonly Color Smoke = new Color(0.45f, 0.4f, 0.35f);
        static readonly Color Heal = new Color(0.45f, 0.9f, 0.4f);
        static readonly Color Hurt = new Color(1f, 0.3f, 0.25f);
        static readonly Color Poison = new Color(0.95f, 0.32f, 0.66f);
        static readonly Color Shield = new Color(0.45f, 0.78f, 1f);
        static readonly Color Bolt = new Color(0.72f, 0.82f, 1f);
        static readonly Color Ghost = new Color(0.86f, 0.9f, 0.96f);
        /// <summary>Decimal comma.</summary>
        static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        [Header("Slots, left to right on screen. Index = slot index in the rules.")]
        [SerializeField] ArenaSlot[] playerSlots;
        [SerializeField] ArenaSlot[] opponentSlots;
        [Header("Where attacks on a player land and spells come from")]
        [SerializeField] Transform playerPoint;
        [SerializeField] Transform opponentPoint;
        [Header("Parts")]
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] ArenaEffects effects;
        [SerializeField] PotatoRig defaultRig;
        [SerializeField] AudioManager audioManager;
        [SerializeField] HitStop hitStop;
        [Tooltip("Size of the potatoes and their effects on this board.")]
        [SerializeField, Min(0.1f)] float unitScale = 1;
        [Tooltip("Entrances of upgraded units, dodge, splash and revival. Empty: everybody just drops in.")]
        [SerializeField] BattleStyle style;
        [Tooltip("Night and full moon. Optional.")]
        [SerializeField] ArenaNight night;
        [Tooltip("Clouds, lightning and crystals of a revived wizard. Optional.")]
        [SerializeField] ArenaStorm storm;
        [Tooltip("Hot oil of a board wipe. Empty: a splash per slot, and every unit dies its own death.")]
        [SerializeField] OilFlood oil;
        [Tooltip("Where the cards of the units lie on the table, left to right. The oil takes them along.")]
        [SerializeField] Transform[] playerCards = new Transform[0];
        [SerializeField] Transform[] opponentCards = new Transform[0];

        readonly Dictionary<int, PotatoFigure> _figures = new Dictionary<int, PotatoFigure>();
        /// <summary>Every unit seen on the board, so a revive knows what to spawn.</summary>
        readonly Dictionary<int, string> _definitions = new Dictionary<int, string>();
        CardCatalog _catalog;
        UnitVfxPlayer _unitVfx;

        /// <summary>Share of the flight after which a projectile can be shot down.</summary>
        const float InterceptPoint = 0.6f;

        SpellProjectile _projectile;
        SpellCardData _projectileSpell;
        ArenaSlot _projectileSlot;
        /// <summary>Places of cards that lie under the oil, with the unit that went under there and their own size.</summary>
        readonly Dictionary<Transform, (int unit, Vector3 size)> _drowned = new Dictionary<Transform, (int, Vector3)>();
        /// <summary>Whose neighbours the attack under way may burn. Null outside of one.</summary>
        Vector3? _struck;
        /// <summary>A turn has begun and its astronauts have not sent out their shields yet.</summary>
        bool _shieldsDue;
        /// <summary>Where the last blow on each side landed: a vampire of the other side drinks from there.</summary>
        readonly Vector3?[] _wounds = new Vector3?[2];

        /// <summary>World position, text and colour of a floating number.</summary>
        public event Action<Vector3, string, Color> PopupRequested;

        public int SlotCount => playerSlots.Length;
        public float UnitScale => unitScale;
        public IReadOnlyDictionary<int, PotatoFigure> Figures => _figures;
        public AudioManager Audio => audioManager;
        public ArenaNight Night => night;
        public ArenaStorm Storm => storm;
        public OilFlood Oil => oil;

        /// <summary>The player is impatient: the show that runs right now goes on fast.</summary>
        public void Skip()
        {
            if (night != null) night.Skip();
            if (oil != null) oil.Skip();
        }

        public void ResetArena(CardCatalog catalog)
        {
            StopAllCoroutines();
            _catalog = catalog;
            _unitVfx = new UnitVfxPlayer(this, effects, arenaCamera, hitStop, unitScale);
            foreach (var figure in _figures.Values) Destroy(figure.gameObject);
            _figures.Clear();
            _definitions.Clear();
            if (_projectile != null) EndProjectile();
            effects.Clear();
            _struck = null;
            Array.Clear(_wounds, 0, 2);
            _shieldsDue = false;
            if (night != null) night.ResetToDay();
            if (storm != null) storm.Clear();
            if (oil != null) oil.Clear();
            BringBackCards();
            foreach (var slot in playerSlots.Concat(opponentSlots)) slot.SetHighlight(Highlight.None);
        }

        public ArenaSlot Slot(PlayerSide side, int index) =>
            (side == PlayerSide.One ? playerSlots : opponentSlots)[index];

        Vector3 SlotPosition(PlayerSide side, int index) => Slot(side, index).transform.position;

        Vector3 PlayerPosition(PlayerSide side) =>
            (side == PlayerSide.One ? playerPoint : opponentPoint).position;

        static PlayerSide SideOf(PotatoFigure figure) => figure.Home.z < 0 ? PlayerSide.One : PlayerSide.Two;

        static Quaternion Facing(PlayerSide side) =>
            Quaternion.LookRotation(side == PlayerSide.One ? Vector3.forward : Vector3.back);

        /// <summary>Applies lasting status that has no event of its own: burn and poison running out, a shield lost.</summary>
        public void Refresh(MatchView view)
        {
            RefreshSide(view.Self);
            RefreshSide(view.Opponent);
        }

        void RefreshSide(PlayerView player)
        {
            for (int i = 0; i < player.Board.Count; i++)
            {
                var unit = player.Board[i];
                if (unit != null && _figures.TryGetValue(unit.Id, out var figure))
                    figure.ShowStatus(unit);
            }
        }

        /// <summary>
        /// Pass null once the queue has settled, to finish anything still in flight. The view is the board right after the
        /// event; without it units enter as if they had no upgrades.
        /// </summary>
        public IEnumerator Play(GameEvent gameEvent, MatchView view = null)
        {
            // A projectile hovers mid-flight until the next event tells whether it was shot down.
            if (_projectile != null && !(gameEvent is ProjectileIntercepted || gameEvent is InterceptMissed))
                yield return LandProjectile();
            // Let overlapping moves finish before the player may act again. Who still lives comes out of the oil.
            if (gameEvent == null)
            {
                foreach (var figure in _figures.Values) figure.Surface();
                BringBackCards();
                while (_figures.Values.Any(f => f.IsBusy)) yield return null;
            }

            if (gameEvent == null || gameEvent is SpellCast || gameEvent is UnitExploded) _struck = null;
            // Synergies and spells heal and shield too; only what follows a turn start or a blow belongs to these passives.
            if (gameEvent is TurnStarted || gameEvent is SpellCast || gameEvent is AttackDeclared)
            {
                Array.Clear(_wounds, 0, 2);
                _shieldsDue = gameEvent is TurnStarted;
            }
            switch (gameEvent)
            {
                case UnitSummoned e:
                    _definitions[e.UnitId] = e.DefinitionId;
                    yield return Spawn(e.UnitId, e.Side, e.Slot, view);
                    break;
                case UnitRevived e:
                    yield return Revive(e, view);
                    break;
                case UnitDodged e:
                    yield return Dodge(e);
                    break;
                case WorldStateChanged e:
                    yield return ChangeWorld(e);
                    break;
                case AttackDeclared e:
                    yield return Attack(e);
                    break;
                case SpellCast e:
                    yield return Cast(e);
                    break;
                case ProjectileIntercepted e:
                    yield return Intercept(e);
                    break;
                case InterceptMissed e:
                    yield return MissShot(e);
                    break;
                case UnitDamaged e:
                    yield return Damage(e);
                    break;
                case PlayerDamaged e:
                    var point = PlayerPosition(e.Side);
                    _wounds[(int)e.Side] = point;
                    effects.Burst(point, e.Kind == DamageKind.BoardWipe ? Gold : Hurt, 1.5f * unitScale);
                    arenaCamera.Shake(0.12f);
                    PopupRequested?.Invoke(point, "-" + e.Amount, Hurt);
                    yield return new WaitForSeconds(0.35f);
                    break;
                case BoardWiped e:
                    PlayPassive(e.SourceId);
                    yield return Wipe(e);
                    break;
                case UnitExploded e:
                    yield return Explode(e);
                    break;
                case UnitDied e:
                    yield return Kill(e.UnitId);
                    break;
                case UnitMindControlled e:
                    yield return Charm(e);
                    break;
                case MatchEnded _:
                    if (storm != null) storm.EndAll();
                    break;
                case UnitBurning e:
                    _figures[e.UnitId].SetBurning(true);
                    break;
                case UnitPoisoned e:
                    _figures[e.UnitId].SetPoisoned(true);
                    break;
                case UnitShielded e:
                    ShareShields(e.UnitId);
                    _figures[e.UnitId].SetShielded(true);
                    _figures[e.UnitId].FlashShield();
                    yield return Boost(_figures[e.UnitId].Head, $"+{e.Added} Kalkan", Shield);
                    break;
                case SynergyChanged e when e.Tier > e.PreviousTier:
                    yield return Rally(e);
                    break;
                case UnitHealed e:
                    Drink(e.UnitId);
                    yield return Boost(_figures[e.UnitId].Head, "+Can", Heal);
                    break;
                case UnitBuffed e:
                    yield return Boost(_figures[e.UnitId].Head, "+Saldırı", Gold);
                    break;
                case PlayerHealed e:
                    yield return Boost(PlayerPosition(e.Side), "+Can", Heal);
                    break;
            }
        }

        PotatoCardData CardOf(int unitId) => _catalog.Unit(_definitions[unitId]);

        UnitVfx VfxOf(int unitId) => effects.VfxOf(CardOf(unitId));

        /// <summary>Picture and sound of a unit's passive. Also called by the controller when a guard blocks an attack.</summary>
        public void PlayPassive(int unitId)
        {
            if (_figures.TryGetValue(unitId, out var figure)) _unitVfx.Passive(VfxOf(unitId), figure.Chest);
            PlayPassiveSound(unitId);
        }

        /// <summary>With the first shield of a turn: every astronaut of that side pulses and reaches out to all. Runs along with the numbers.</summary>
        void ShareShields(int unitId)
        {
            if (!_shieldsDue) return;
            _shieldsDue = false;
            var side = SideOf(_figures[unitId]);
            foreach (var pair in _figures)
            {
                if (SideOf(pair.Value) != side || CardOf(pair.Key).PassiveType != PassiveType.ShieldAlliesOnTurnStart) continue;
                PlayPassive(pair.Key);
                var vfx = VfxOf(pair.Key);
                foreach (var ally in _figures.Values)
                {
                    if (ally == pair.Value || SideOf(ally) != side) continue;
                    _unitVfx.PassiveLine(vfx, pair.Value.Chest, ally.Chest, 0.5f);
                    _unitVfx.PassiveHit(vfx, ally.Chest);
                }
            }
        }

        /// <summary>A vampire heals: the blood runs over from whom it hit. Runs along with the number.</summary>
        void Drink(int unitId)
        {
            var vampire = _figures[unitId];
            if (!(_wounds[(int)SideOf(vampire).Opponent()] is Vector3 wound) || CardOf(unitId).PassiveType != PassiveType.Lifesteal) return;
            var vfx = VfxOf(unitId);
            _unitVfx.PassiveHit(vfx, wound);
            _unitVfx.PassiveLine(vfx, wound, vampire.Chest, 0.45f);
            PlayPassive(unitId);
        }

        void PlayPassiveSound(int unitId) => audioManager.PlayPassive(CardOf(unitId).PassiveActivationClip);

        IEnumerator Spawn(int unitId, PlayerSide side, int slot, MatchView view)
        {
            var home = SlotPosition(side, slot);
            var entrance = style != null ? style.EntranceOf(EliteOf(view, side, slot, unitId)) : BattleStyle.Plain;
            if (entrance.heraldSeconds > 0)
            {
                effects.Impact(entrance.herald, home, unitScale);
                yield return new WaitForSeconds(entrance.heraldSeconds);
            }
            var figure = PotatoFigure.Spawn(CardOf(unitId), defaultRig, effects, transform, home, Facing(side), unitScale);
            figure.AddOutline(effects.HighlightMask, effects.HighlightOutline);
            _figures[unitId] = figure;

            if (entrance.ring != null) Instantiate(entrance.ring, figure.transform, false);

            yield return figure.Drop(entrance, () =>
            {
                effects.Impact(entrance.landing, home, unitScale);
                audioManager.Play(entrance.sound);
                arenaCamera.Shake(entrance.shake);
                hitStop.Freeze(entrance.hitStop);
            });
            effects.Burst(home, Smoke, 0.7f * unitScale, 12);
        }

        static int EliteOf(MatchView view, PlayerSide side, int slot, int unitId)
        {
            if (view == null) return 0;
            var unit = (view.Self.Side == side ? view.Self : view.Opponent).Board[slot];
            return unit != null && unit.Id == unitId ? unit.Elite : 0;
        }

        /// <summary>
        /// A bolt from the sky, bigger with every revival in a row, and by how much the numbers have grown. A wizard brings the
        /// storm with it, which stays until it leaves the board, also if it changes sides meanwhile.
        /// </summary>
        IEnumerator Revive(UnitRevived e, MatchView view)
        {
            var ground = SlotPosition(e.Side, e.Slot);
            var vfx = VfxOf(e.UnitId);
            float size = style != null ? style.BoltSize(e.Stacks) : 1;
            bool storms = storm != null && CardOf(e.UnitId).PassiveType == PassiveType.ReviveLightningChance;
            if (storms)
            {
                yield return storm.Strike(ground, size);
                storm.Begin(e.UnitId, ground);
            }
            else _unitVfx.PassiveLine(vfx, ground + Vector3.up * 11, ground, size: size);
            _unitVfx.PassiveHit(vfx, ground + Vector3.up * 0.3f, size);
            arenaCamera.Shake(0.14f * size);
            PlayPassiveSound(e.UnitId);
            yield return Spawn(e.UnitId, e.Side, e.Slot, view);
            double grown = Math.Pow(CardOf(e.UnitId).ToDefinition().Passive.ReviveMultiplier, e.Stacks);
            if (grown > 1) PopupRequested?.Invoke(_figures[e.UnitId].Head, "x" + grown.ToString("0.##", Turkish), Bolt);
        }

        /// <summary>The blow goes through smoke. The unit is back before anything else happens.</summary>
        IEnumerator Dodge(UnitDodged e)
        {
            if (!_figures.TryGetValue(e.UnitId, out var figure)) yield break;
            if (e.Kind == DamageKind.Splash) yield return BurnOver(figure);
            var vfx = VfxOf(e.UnitId);
            PlayPassiveSound(e.UnitId);
            PopupRequested?.Invoke(figure.Head, "Kaçındı!", Ghost);
            yield return figure.Dodge(style != null ? style.VanishSeconds : 0, style != null ? style.DodgeStep : Vector2.zero,
                at => _unitVfx.Passive(vfx, at), at => _unitVfx.PassiveHit(vfx, at));
        }

        /// <summary>An attack that also burns the neighbours: fire jumps over from the one that was struck.</summary>
        IEnumerator BurnOver(PotatoFigure neighbour)
        {
            if (_struck == null || style == null || style.Splash == null) yield break;
            var vfx = style.Splash;
            var fire = SpellProjectile.Launch(vfx.CastModel, vfx.Flight, _struck.Value + Vector3.up * (0.5f * unitScale), neighbour.Chest,
                effects.transform, effects.TrailMaterial, unitScale);
            yield return fire.FlyTo(1);
            fire.Finish();
            effects.Impact(vfx.ImpactEffect, neighbour.Chest, unitScale);
            arenaCamera.Shake(vfx.Shake);
            hitStop.Freeze(vfx.HitStop);
        }

        /// <summary>One moon stays as long as one source of it does.</summary>
        IEnumerator ChangeWorld(WorldStateChanged e)
        {
            if (night == null || e.Kind != WorldStateKind.FullMoon) yield break;
            if (e.Began)
            {
                _figures.TryGetValue(e.SourceId, out var wolf);
                yield return night.Rise(wolf, () => WakePack(e, wolf));
            }
            else if (e.Remaining == WorldStateKind.None) yield return night.Set();
        }

        /// <summary>The howl: the wolf's group lights up on its side of the arena.</summary>
        void WakePack(WorldStateChanged e, PotatoFigure wolf)
        {
            if (wolf == null) return;
            var vfx = VfxOf(e.SourceId);
            PlayPassive(e.SourceId);
            string group = CardOf(e.SourceId).ToDefinition().Passive.MoonGroup;
            if (group == null) return;
            var members = new HashSet<string>(_catalog.Members(group).Select(card => card.Id));
            foreach (var pair in _figures)
            {
                var figure = pair.Value;
                if (figure == wolf || SideOf(figure) != e.Side || !members.Contains(_definitions[pair.Key])) continue;
                _unitVfx.PassiveHit(vfx, figure.Chest);
                effects.Burst(figure.Chest, night.Style.pack, unitScale, 26);
                figure.StartCoroutine(figure.Cheer());
            }
        }

        /// <summary>Returns the moment the last hit lands, so the damage events that follow appear with it.</summary>
        IEnumerator Attack(AttackDeclared e)
        {
            var attacker = _figures[e.AttackerId];
            var target = e.TargetId.HasValue
                ? _figures[e.TargetId.Value].transform.position
                : PlayerPosition(SideOf(attacker).Opponent());
            _struck = e.TargetId.HasValue ? target : (Vector3?)null;
            var clip = CardOf(e.AttackerId).AttackClip;
            yield return _unitVfx.Attack(attacker, target, VfxOf(e.AttackerId), () => audioManager.PlayAttack(clip));
        }

        /// <summary>What the shield took is shown on its own, in blue above the HP that was lost.</summary>
        IEnumerator Damage(UnitDamaged e)
        {
            var figure = _figures[e.UnitId];
            _wounds[(int)SideOf(figure)] = figure.Chest;
            if (e.Kind == DamageKind.Splash) yield return BurnOver(figure);
            int lost = e.Amount - e.Absorbed;
            if (e.Absorbed > 0)
            {
                bool holds = e.ShieldLeft > 0;
                if (holds) figure.FlashShield();
                else figure.SetShielded(false);
                effects.Burst(figure.Chest, Shield, (holds ? 0.6f : 1) * unitScale, holds ? 8 : 26);
                PopupRequested?.Invoke(figure.Head + Vector3.up * ((lost > 0 ? 1 : 0.5f) * unitScale), "-" + e.Absorbed, Shield);
            }
            if (lost > 0)
            {
                effects.Burst(figure.Head, ColorOf(e.Kind), 0.6f * unitScale, 10);
                PopupRequested?.Invoke(figure.Head, "-" + lost, ColorOf(e.Kind));
            }
            yield return figure.Flinch();
        }

        static Color ColorOf(DamageKind kind)
        {
            switch (kind)
            {
                case DamageKind.Burn:
                case DamageKind.Projectile:
                case DamageKind.Splash: return Fire;
                case DamageKind.Poison: return Poison;
                default: return Hurt;
            }
        }

        /// <summary>The members of a synergy that just got stronger jump up in its colour.</summary>
        IEnumerator Rally(SynergyChanged e)
        {
            var color = _catalog.Synergy(e.GroupId).Color;
            var members = new HashSet<string>(_catalog.Members(e.GroupId).Select(card => card.Id));
            foreach (var pair in _figures)
            {
                if (SideOf(pair.Value) != e.Side || !members.Contains(_definitions[pair.Key])) continue;
                effects.Burst(pair.Value.Chest, color, unitScale, 26);
                pair.Value.StartCoroutine(pair.Value.Cheer());
            }
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Kill(int unitId)
        {
            var figure = _figures[unitId];
            _figures.Remove(unitId);
            if (storm != null) storm.End(unitId);
            BringBackCards(unitId);
            if (figure.IsSunk) // It has gone already.
            {
                audioManager.PlayDeath(CardOf(unitId).DeathClip);
                Destroy(figure.gameObject);
                yield break;
            }
            figure.SetHighlight(Highlight.None);
            audioManager.PlayDeath(CardOf(unitId).DeathClip);
            var vfx = VfxOf(unitId);
            yield return figure.Die(vfx.DeathStyle);
            _unitVfx.Death(vfx, figure.transform.position + Vector3.up * (0.4f * unitScale));
            Destroy(figure.gameObject);
        }

        IEnumerator Boost(Vector3 position, string text, Color color)
        {
            effects.Burst(position, color, 0.8f * unitScale, 16);
            PopupRequested?.Invoke(position, text, color);
            yield return new WaitForSeconds(0.2f); // Short: at a turn start a synergy may boost the whole row.
        }

        IEnumerator Wipe(BoardWiped e)
        {
            var vfx = VfxOf(e.SourceId);
            arenaCamera.Shake(0.16f);
            if (oil != null)
            {
                _unitVfx.PassiveHit(vfx, SlotPosition(e.WipedSide, 0) + new Vector3(-2, 0.3f, 0), 1.3f);
                yield return oil.Flow((int)e.WipedSide, x => Swallow(e.WipedSide, x, vfx));
                yield break;
            }
            for (int i = 0; i < SlotCount; i++)
            {
                _unitVfx.PassiveHit(vfx, SlotPosition(e.WipedSide, i) + Vector3.up * 0.3f);
                yield return new WaitForSeconds(0.09f);
            }
        }

        /// <summary>Units and cards up to here are under the oil. Their deaths, which follow, have nothing left to show.</summary>
        void Swallow(PlayerSide side, float x, UnitVfx vfx)
        {
            foreach (var pair in _figures)
            {
                var figure = pair.Value;
                if (figure.IsSunk || SideOf(figure) != side || figure.Home.x > x) continue;
                figure.Sink();
                _unitVfx.PassiveHit(vfx, figure.Home + Vector3.up * (0.4f * unitScale), 0.8f);
                if (storm != null) storm.End(pair.Key);
                int slot = Array.IndexOf(side == PlayerSide.One ? playerSlots : opponentSlots, SlotAt(figure.Home));
                var cards = side == PlayerSide.One ? playerCards : opponentCards;
                if (slot >= cards.Length) continue;
                _drowned[cards[slot]] = (pair.Key, cards[slot].localScale);
                // Not switched off: the table goes on dealing with the card until its unit has died.
                cards[slot].localScale = Vector3.one * 0.001f;
            }
        }

        /// <summary>The places are free again for the next cards. Without a unit: all of them.</summary>
        void BringBackCards(int? unitId = null)
        {
            foreach (var pair in _drowned.Where(pair => unitId == null || pair.Value.unit == unitId).ToArray())
            {
                pair.Key.localScale = pair.Value.size;
                _drowned.Remove(pair.Key);
            }
        }

        /// <summary>The blast runs over to both neighbours: they are the ones the rules hurt next.</summary>
        IEnumerator Explode(UnitExploded e)
        {
            var vfx = VfxOf(e.UnitId);
            var center = SlotPosition(e.Side, e.Slot) + Vector3.up * 0.6f;
            _unitVfx.Passive(vfx, center);
            PlayPassiveSound(e.UnitId);
            arenaCamera.Shake(0.28f);
            hitStop.Freeze(0.08f);
            yield return new WaitForSeconds(0.1f);
            foreach (int slot in new[] { e.Slot - 1, e.Slot + 1 })
            {
                if (slot < 0 || slot >= SlotCount) continue;
                var neighbour = SlotPosition(e.Side, slot) + Vector3.up * 0.5f;
                _unitVfx.PassiveLine(vfx, center, neighbour);
                _unitVfx.PassiveHit(vfx, neighbour);
            }
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator Charm(UnitMindControlled e)
        {
            var vfx = VfxOf(e.ControllerUnitId);
            var victim = _figures[e.UnitId];
            PlayPassive(e.ControllerUnitId);
            if (_figures.TryGetValue(e.ControllerUnitId, out var charmer))
            {
                _unitVfx.PassiveLine(vfx, charmer.Chest, victim.Chest, 0.55f);
                yield return new WaitForSeconds(0.3f);
            }
            _unitVfx.PassiveHit(vfx, victim.Chest);
            yield return victim.HopTo(SlotPosition(e.NewSide, e.Slot), Facing(e.NewSide));
            if (storm != null && storm.Holds(e.UnitId)) storm.Begin(e.UnitId, victim.Home);
            _unitVfx.PassiveHit(vfx, victim.Chest);
        }

        // ---- Spells ----

        IEnumerator Cast(SpellCast e)
        {
            var spell = _catalog.Spell(e.DefinitionId);
            var vfx = spell.Vfx != null ? spell.Vfx : effects.DefaultVfx;
            audioManager.PlayCast(spell.CastClip);
            if (spell.Type != CardType.ProjectileSpell)
            {
                yield return CastOnTarget(e, spell, vfx); // Its effect event follows.
                yield break;
            }

            var target = _figures[e.TargetId.Value].transform.position;
            var prefab = spell.ProjectilePrefab != null ? spell.ProjectilePrefab : effects.DefaultProjectile;
            _projectileSpell = spell;
            _projectileSlot = SlotAt(target);
            _projectileSlot.SetIncoming(true);
            _projectile = SpellProjectile.Launch(prefab, vfx.Flight, PlayerPosition(e.Side) + Vector3.up,
                target + Vector3.up * (0.5f * unitScale), effects.transform, effects.TrailMaterial, unitScale);
            yield return _projectile.FlyTo(InterceptPoint);
        }

        ArenaSlot SlotAt(Vector3 position) => playerSlots.Concat(opponentSlots)
            .OrderBy(slot => (slot.transform.position - position).sqrMagnitude).First();

        void EndProjectile()
        {
            _projectile.Finish();
            _projectile = null;
            _projectileSlot.SetIncoming(false);
        }

        IEnumerator LandProjectile()
        {
            yield return _projectile.FlyTo(1);
            Impact(_projectileSpell, _projectile.Target);
            EndProjectile();
        }

        void Impact(SpellCardData spell, Vector3 position)
        {
            var vfx = spell.Vfx != null ? spell.Vfx : effects.DefaultVfx;
            effects.Impact(vfx.ImpactEffect, position, unitScale);
            audioManager.PlayImpact(spell.ImpactClip);
            arenaCamera.Shake(vfx.Shake);
            hitStop.Freeze(vfx.HitStop);
        }

        IEnumerator CastOnTarget(SpellCast e, SpellCardData spell, SpellVfx vfx)
        {
            if (vfx.CastStyle == CastStyle.DropFromAbove && e.TargetId.HasValue)
                yield return DropOnto(_figures[e.TargetId.Value], spell, vfx);
            else
                yield return PourOut(e.TargetId.HasValue ? _figures[e.TargetId.Value].transform.position : PlayerPosition(e.Side), spell, vfx);
        }

        static readonly Quaternion TowardsCamera = Quaternion.Euler(-30, 180, 0);

        /// <summary>
        /// The spell's model appears above the target, tips over, falls straight down and breaks. Then its effect rises from
        /// the slot and, a moment later, from both neighbours.
        /// </summary>
        IEnumerator DropOnto(PotatoFigure target, SpellCardData spell, SpellVfx vfx)
        {
            var side = SideOf(target);
            var slot = SlotAt(target.Home);
            int index = Array.IndexOf(side == PlayerSide.One ? playerSlots : opponentSlots, slot);
            var top = target.Head + Vector3.up * (0.1f * unitScale);
            slot.SetIncoming(true);
            if (vfx.CastModel != null)
            {
                var model = Instantiate(vfx.CastModel, effects.transform, false).transform;
                var high = top + Vector3.up * (1.9f * unitScale);
                yield return Tween.Run(0.28f, t =>
                {
                    model.localScale = Vector3.one * (unitScale * Tween.EaseOutBack(t));
                    model.SetPositionAndRotation(high, TowardsCamera);
                });
                yield return Tween.Run(0.3f, t => model.rotation = TowardsCamera * Quaternion.Euler(0, 0, 150 * Tween.EaseIn(t)));
                yield return Tween.Run(0.2f, t => model.position = Vector3.Lerp(high, top, Tween.EaseIn(t)));
                Destroy(model.gameObject);
            }
            slot.SetIncoming(false);
            Impact(spell, top);

            effects.Impact(vfx.AreaEffect, SlotPosition(side, index), unitScale);
            yield return new WaitForSeconds(0.12f);
            foreach (int neighbour in new[] { index - 1, index + 1 })
                if (neighbour >= 0 && neighbour < SlotCount)
                    effects.Impact(vfx.AreaEffect, SlotPosition(side, neighbour), unitScale);
            yield return new WaitForSeconds(0.12f);
        }

        /// <summary>The spell's model pops up over the target and pours itself out.</summary>
        IEnumerator PourOut(Vector3 ground, SpellCardData spell, SpellVfx vfx)
        {
            if (vfx.CastModel != null)
            {
                var model = Instantiate(vfx.CastModel, effects.transform, false).transform;
                var high = ground + Vector3.up * (2.1f * unitScale);
                yield return Tween.Run(0.3f, t =>
                {
                    model.localScale = Vector3.one * (unitScale * Tween.EaseOutBack(t));
                    model.SetPositionAndRotation(high, TowardsCamera);
                });
                yield return Tween.Run(0.45f, t => model.rotation = TowardsCamera * Quaternion.Euler(0, 0, Mathf.Sin(t * 19) * 14 * (1 - t)));
                yield return Tween.Run(0.18f, t =>
                {
                    model.position = Vector3.Lerp(high, ground + Vector3.up * 0.9f, Tween.EaseIn(t));
                    model.localScale = Vector3.one * (unitScale * (1 - 0.8f * Tween.EaseIn(t)));
                });
                Destroy(model.gameObject);
            }
            Impact(spell, ground + Vector3.up * 0.6f);
        }

        IEnumerator Intercept(ProjectileIntercepted e)
        {
            var hit = _projectile.transform.position;
            var sniper = _figures[e.InterceptorId];
            var vfx = VfxOf(e.InterceptorId);
            PlayPassive(e.InterceptorId);
            _unitVfx.PassiveLine(vfx, sniper.Head, hit);
            _unitVfx.PassiveHit(vfx, hit);
            effects.Burst(hit, Smoke, unitScale, 16);
            EndProjectile();
            arenaCamera.Shake(0.1f);
            hitStop.Freeze(0.08f);
            PopupRequested?.Invoke(hit, "VURULDU!", Color.white);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>The shot goes past the projectile, which then flies on.</summary>
        IEnumerator MissShot(InterceptMissed e)
        {
            var sniper = _figures[e.SniperId];
            var near = _projectile.transform.position + new Vector3(0.7f, 0.35f, 0);
            var vfx = VfxOf(e.SniperId);
            _unitVfx.Passive(vfx, sniper.Chest);
            _unitVfx.PassiveLine(vfx, sniper.Head, sniper.Head + (near - sniper.Head) * 1.5f);
            PopupRequested?.Invoke(sniper.Head, "ISKA!", new Color(0.85f, 0.85f, 0.85f));
            yield return new WaitForSeconds(0.12f);
        }
    }
}
