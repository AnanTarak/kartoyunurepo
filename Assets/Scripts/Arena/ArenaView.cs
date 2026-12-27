using System;
using System.Collections;
using System.Collections.Generic;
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

        [Header("Slots, left to right on screen. Index = slot index in the rules.")]
        [SerializeField] ArenaSlot[] playerSlots;
        [SerializeField] ArenaSlot[] opponentSlots;
        [Header("Where Nexus attacks land and spells come from")]
        [SerializeField] Transform playerNexus;
        [SerializeField] Transform opponentNexus;
        [Header("Parts")]
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] ArenaEffects effects;
        [SerializeField] PotatoRig defaultRig;
        [SerializeField] AudioManager audioManager;
        [SerializeField] HitStop hitStop;
        [Tooltip("Size of the potatoes and their effects on this board.")]
        [SerializeField, Min(0.1f)] float unitScale = 1;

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

        /// <summary>World position, text and colour of a floating number.</summary>
        public event Action<Vector3, string, Color> PopupRequested;

        public int SlotCount => playerSlots.Length;
        public float UnitScale => unitScale;
        public IReadOnlyDictionary<int, PotatoFigure> Figures => _figures;
        public AudioManager Audio => audioManager;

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
            foreach (var slot in playerSlots.Concat(opponentSlots)) slot.SetHighlight(Highlight.None);
        }

        public ArenaSlot Slot(PlayerSide side, int index) =>
            (side == PlayerSide.One ? playerSlots : opponentSlots)[index];

        Vector3 SlotPosition(PlayerSide side, int index) => Slot(side, index).transform.position;

        Vector3 NexusPosition(PlayerSide side) =>
            (side == PlayerSide.One ? playerNexus : opponentNexus).position;

        static Quaternion Facing(PlayerSide side) =>
            Quaternion.LookRotation(side == PlayerSide.One ? Vector3.forward : Vector3.back);

        /// <summary>Applies lasting status that has no event of its own (burn running out).</summary>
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
                    figure.SetBurning(unit.BurnTurns > 0);
            }
        }

        /// <summary>Pass null once the queue has settled, to finish anything still in flight.</summary>
        public IEnumerator Play(GameEvent gameEvent)
        {
            // A projectile hovers mid-flight until the next event tells whether it was shot down.
            if (_projectile != null && !(gameEvent is ProjectileIntercepted || gameEvent is InterceptMissed))
                yield return LandProjectile();
            // Let overlapping moves finish before the player may act again.
            if (gameEvent == null)
                while (_figures.Values.Any(f => f.IsBusy)) yield return null;

            switch (gameEvent)
            {
                case UnitSummoned e:
                    _definitions[e.UnitId] = e.DefinitionId;
                    yield return Spawn(e.UnitId, e.Side, e.Slot);
                    break;
                case UnitRevived e:
                    var ground = SlotPosition(e.Side, e.Slot);
                    var revive = VfxOf(e.UnitId);
                    _unitVfx.PassiveLine(revive, ground + Vector3.up * 11, ground);
                    _unitVfx.PassiveHit(revive, ground + Vector3.up * 0.3f);
                    arenaCamera.Shake(0.14f);
                    PlayPassiveSound(e.UnitId);
                    yield return Spawn(e.UnitId, e.Side, e.Slot);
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
                case NexusDamaged e:
                    var nexus = NexusPosition(e.Side);
                    effects.Burst(nexus, e.Kind == DamageKind.BoardWipe ? Gold : Hurt, 1.5f * unitScale);
                    arenaCamera.Shake(0.12f);
                    PopupRequested?.Invoke(nexus, "-" + e.Amount, Hurt);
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
                case UnitBurning e:
                    _figures[e.UnitId].SetBurning(true);
                    break;
                case UnitHealed e:
                    yield return Boost(_figures[e.UnitId].Head, "+Can", Heal);
                    break;
                case UnitBuffed e:
                    yield return Boost(_figures[e.UnitId].Head, "+Saldırı", Gold);
                    break;
                case NexusHealed e:
                    yield return Boost(NexusPosition(e.Side), "+Can", Heal);
                    break;
            }
        }

        PotatoCardData CardOf(int unitId) => _catalog.Unit(_definitions[unitId]);

        UnitVfx VfxOf(int unitId) => effects.UnitVfx.For(CardOf(unitId));

        /// <summary>Picture and sound of a unit's passive. Also called by the controller when a guard blocks an attack.</summary>
        public void PlayPassive(int unitId)
        {
            if (_figures.TryGetValue(unitId, out var figure)) _unitVfx.Passive(VfxOf(unitId), figure.Chest);
            PlayPassiveSound(unitId);
        }

        void PlayPassiveSound(int unitId) => audioManager.PlayPassive(CardOf(unitId).PassiveActivationClip);

        IEnumerator Spawn(int unitId, PlayerSide side, int slot)
        {
            var card = _catalog.Unit(_definitions[unitId]);
            var figure = new GameObject(card.DisplayName).AddComponent<PotatoFigure>();
            figure.transform.SetParent(transform, false);

            var prefab = card.Skin.baseRig != null ? card.Skin.baseRig : defaultRig.gameObject;
            var rig = Instantiate(prefab, figure.transform, false).GetComponent<PotatoRig>();
            rig.ApplySkin(card.Skin);

            var home = SlotPosition(side, slot);
            figure.Init(rig, effects.CreateFlames(figure.transform), home, Facing(side), unitScale);
            var outline = figure.gameObject.AddComponent<FigureOutline>();
            outline.Build(rig.transform, effects.HighlightMask, effects.HighlightOutline);
            figure.SetOutline(outline);
            _figures[unitId] = figure;

            yield return figure.Drop();
            effects.Burst(home, Smoke, 0.7f * unitScale, 12);
        }

        /// <summary>Returns the moment the last hit lands, so the damage events that follow appear with it.</summary>
        IEnumerator Attack(AttackDeclared e)
        {
            var attacker = _figures[e.AttackerId];
            bool fromPlayer = attacker.transform.position.z < 0;
            var target = e.TargetId.HasValue
                ? _figures[e.TargetId.Value].transform.position
                : NexusPosition(fromPlayer ? PlayerSide.Two : PlayerSide.One);
            var clip = CardOf(e.AttackerId).AttackClip;
            yield return _unitVfx.Attack(attacker, target, VfxOf(e.AttackerId), () => audioManager.PlayAttack(clip));
        }

        IEnumerator Damage(UnitDamaged e)
        {
            var figure = _figures[e.UnitId];
            bool isFire = e.Kind == DamageKind.Burn || e.Kind == DamageKind.Projectile || e.Kind == DamageKind.Splash;
            effects.Burst(figure.Head, isFire ? Fire : Hurt, 0.6f * unitScale, 10);
            PopupRequested?.Invoke(figure.Head, "-" + e.Amount, isFire ? Fire : Hurt);
            yield return figure.Flinch();
        }

        IEnumerator Kill(int unitId)
        {
            var figure = _figures[unitId];
            _figures.Remove(unitId);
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
            yield return new WaitForSeconds(0.35f);
        }

        IEnumerator Wipe(BoardWiped e)
        {
            var vfx = VfxOf(e.SourceId);
            arenaCamera.Shake(0.16f);
            for (int i = 0; i < SlotCount; i++)
            {
                _unitVfx.PassiveHit(vfx, SlotPosition(e.WipedSide, i) + Vector3.up * 0.3f);
                yield return new WaitForSeconds(0.09f);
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
            _projectile = SpellProjectile.Launch(prefab, vfx.Flight, NexusPosition(e.Side) + Vector3.up,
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

        /// <summary>The spell's model pops up over the target and pours itself out.</summary>
        IEnumerator CastOnTarget(SpellCast e, SpellCardData spell, SpellVfx vfx)
        {
            var ground = e.TargetId.HasValue ? _figures[e.TargetId.Value].transform.position : NexusPosition(e.Side);
            if (vfx.CastModel != null)
            {
                var model = Instantiate(vfx.CastModel, effects.transform, false).transform;
                var facing = Quaternion.Euler(-30, 180, 0); // Towards the camera.
                var high = ground + Vector3.up * (2.1f * unitScale);
                yield return Tween.Run(0.3f, t =>
                {
                    model.localScale = Vector3.one * (unitScale * Tween.EaseOutBack(t));
                    model.SetPositionAndRotation(high, facing);
                });
                yield return Tween.Run(0.45f, t => model.rotation = facing * Quaternion.Euler(0, 0, Mathf.Sin(t * 19) * 14 * (1 - t)));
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
