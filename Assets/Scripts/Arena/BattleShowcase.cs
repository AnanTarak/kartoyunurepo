using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// A fight without rules for the background of a menu. Potatoes of two or more teams attack each other with their real
    /// effects, fall and come back, for as long as the component is enabled. Silent, and it never touches the time scale.
    /// Disabling it clears the field, enabling it starts over.
    /// </summary>
    public sealed class BattleShowcase : MonoBehaviour
    {
        const float SpellChance = 0.16f, ShieldChance = 0.12f;
        const float AimSeconds = 1;
        const float TurnSeconds = 0.18f;
        /// <summary>Share of the way that waiting fighters turn to the viewer, so that their faces are seen.</summary>
        const float FaceTheViewer = 0.35f;
        static readonly Vector2 ComeBackAfter = new Vector2(2.5f, 5);
        static readonly Color AimColor = new Color(1, 0.18f, 0.12f, 0.9f);
        static readonly Color Dust = new Color(0.45f, 0.4f, 0.35f);
        static readonly Color Hurt = new Color(1f, 0.3f, 0.25f);
        static readonly Color ShieldBlue = new Color(0.45f, 0.78f, 1f);

        [Serializable]
        struct Fighter
        {
            public PotatoCardData card;
            [Tooltip("Where it stands. It turns to its opponents by itself.")]
            public Transform stand;
            public int team;
        }

        [SerializeField] Fighter[] fighters = new Fighter[0];
        [SerializeField] ArenaEffects effects;
        [Tooltip("Optional. Shakes a little when a blow lands.")]
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField, Min(0.1f)] float unitScale = 1;
        [Tooltip("Seconds from the start of one action to the next, from-to. Short values overlap.")]
        [SerializeField] Vector2 pause = new Vector2(0.35f, 1.1f);
        [Tooltip("Optional. Thrown spells for a change; empty uses the arena's default projectile.")]
        [SerializeField] SpellCardData[] spells = new SpellCardData[0];

        /// <summary>One fighter's place in the battle. The figure comes and goes, this stays.</summary>
        sealed class Soldier
        {
            public Fighter Data;
            public UnitVfx Vfx;
            public PotatoFigure Figure;
            /// <summary>Actions it takes part in right now, as attacker or victim.</summary>
            public int Engaged;
            public int HitsLeft;
            public int ShieldHits;

            public bool Stands => Figure != null && !Figure.IsBusy;
            public bool IsFree => Stands && Engaged == 0;
            public Vector3 Ground => Data.stand.position;
        }

        readonly List<Soldier> _soldiers = new List<Soldier>();
        UnitVfxPlayer _player;

        void OnEnable()
        {
            _player = new UnitVfxPlayer(this, effects, arenaCamera, null, unitScale);
            foreach (var fighter in fighters)
                if (fighter.card != null && fighter.card.Skin.baseRig != null && fighter.stand != null)
                    _soldiers.Add(new Soldier { Data = fighter, Vfx = effects.VfxOf(fighter.card) });
            StartCoroutine(Battle());
        }

        void OnDisable()
        {
            StopAllCoroutines();
            foreach (var soldier in _soldiers)
                if (soldier.Figure != null) Destroy(soldier.Figure.gameObject);
            _soldiers.Clear();
            if (effects != null) effects.Clear();
        }

        // ---- Director ----

        IEnumerator Battle()
        {
            foreach (var soldier in _soldiers)
            {
                StartCoroutine(Enter(soldier));
                yield return new WaitForSeconds(0.08f);
            }
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(pause.x, pause.y));
                var actor = Pick(_soldiers.Where(s => s.IsFree && s.Vfx != null));
                if (actor == null) continue;

                float roll = Random.value;
                if (roll < ShieldChance && actor.ShieldHits == 0) Raise(actor);
                // Whoever is running about is no target: the blow would land on an empty place.
                var victim = Pick(_soldiers.Where(s => s.Data.team != actor.Data.team && s.Stands));
                if (victim == null) continue;
                StartCoroutine(roll > 1 - SpellChance ? ThrowSpell(actor, victim) : Attack(actor, victim));
            }
        }

        static Soldier Pick(IEnumerable<Soldier> soldiers)
        {
            var list = soldiers.ToList();
            return list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
        }

        Quaternion FacingOf(Soldier soldier)
        {
            var center = Vector3.zero;
            int count = 0;
            foreach (var other in _soldiers)
            {
                if (other.Data.team == soldier.Data.team) continue;
                center += other.Ground;
                count++;
            }
            if (count == 0) return soldier.Data.stand.rotation;
            var facing = Towards(soldier.Ground, center / count);
            if (arenaCamera == null) return facing;
            return Quaternion.Slerp(facing, Towards(soldier.Ground, arenaCamera.transform.position), FaceTheViewer);
        }

        static Quaternion Towards(Vector3 from, Vector3 to)
        {
            var direction = Vector3.ProjectOnPlane(to - from, Vector3.up);
            return direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        }

        // ---- Actions ----

        IEnumerator Enter(Soldier soldier)
        {
            soldier.HitsLeft = Random.Range(2, 5);
            soldier.ShieldHits = 0;
            soldier.Figure = PotatoFigure.Spawn(soldier.Data.card, null, effects, transform, soldier.Ground, FacingOf(soldier), unitScale);
            yield return soldier.Figure.Drop();
            effects.Burst(soldier.Ground, Dust, 0.7f * unitScale, 12);
        }

        IEnumerator Attack(Soldier actor, Soldier victim)
        {
            actor.Engaged++;
            victim.Engaged++;
            yield return actor.Figure.TurnTo(Towards(actor.Ground, victim.Ground), TurnSeconds);
            if (actor.Data.card.PassiveType == PassiveType.InterceptProjectile) // The sniper takes its time.
            {
                StartCoroutine(effects.Line(actor.Figure.Chest, victim.Figure.Chest, AimColor, 0.035f * unitScale, 0, AimSeconds));
                yield return new WaitForSeconds(AimSeconds);
            }
            yield return _player.Attack(actor.Figure, victim.Ground, actor.Vfx, () => { });
            StartCoroutine(Suffer(victim));
            while (actor.Figure.IsBusy) yield return null; // Still on its way back.
            yield return actor.Figure.TurnTo(FacingOf(actor), TurnSeconds);
            actor.Engaged--;
        }

        IEnumerator ThrowSpell(Soldier actor, Soldier victim)
        {
            var spell = spells.Length > 0 ? spells[Random.Range(0, spells.Length)] : null;
            var vfx = spell != null && spell.Vfx != null ? spell.Vfx : effects.DefaultVfx;
            var prefab = spell != null && spell.ProjectilePrefab != null ? spell.ProjectilePrefab : effects.DefaultProjectile;
            if (vfx == null || prefab == null) yield break;

            victim.Engaged++;
            actor.Figure.StartCoroutine(actor.Figure.Cheer()); // On the figure: it may fall before it is done.
            var projectile = SpellProjectile.Launch(prefab, vfx.Flight, actor.Figure.Head, victim.Figure.Chest,
                effects.transform, effects.TrailMaterial, unitScale);
            yield return projectile.FlyTo(1);
            effects.Impact(vfx.ImpactEffect, projectile.Target, unitScale);
            if (arenaCamera != null) arenaCamera.Shake(vfx.Shake * 0.5f);
            projectile.Finish();
            yield return Suffer(victim);
        }

        void Raise(Soldier soldier)
        {
            soldier.ShieldHits = 2;
            soldier.Figure.SetShielded(true);
            effects.Burst(soldier.Figure.Chest, ShieldBlue, unitScale, 16);
        }

        /// <summary>The end of every blow: shield, flinch, or the fall. Ends the victim's part in the action.</summary>
        IEnumerator Suffer(Soldier victim)
        {
            if (victim.ShieldHits > 0)
            {
                victim.ShieldHits--;
                victim.Figure.FlashShield();
                victim.Figure.SetShielded(victim.ShieldHits > 0);
                effects.Burst(victim.Figure.Chest, ShieldBlue, 0.8f * unitScale, victim.ShieldHits > 0 ? 8 : 24);
            }
            else
            {
                victim.HitsLeft--;
                effects.Burst(victim.Figure.Head, Hurt, 0.6f * unitScale, 10);
            }

            bool alone = _soldiers.Count(s => s.Data.team == victim.Data.team && s.Figure != null) < 2;
            // Others may still aim at it: then it holds out a little longer.
            if (victim.HitsLeft > 0 || victim.Engaged > 1 || alone)
            {
                yield return victim.Figure.Flinch();
                victim.Engaged--;
                yield break;
            }

            var figure = victim.Figure;
            var style = victim.Vfx != null ? victim.Vfx.DeathStyle : DeathStyle.Fall;
            yield return figure.Die(style);
            if (victim.Vfx != null) _player.Death(victim.Vfx, figure.transform.position + Vector3.up * (0.4f * unitScale));
            Destroy(figure.gameObject);
            victim.Figure = null;
            victim.Engaged--;
            yield return new WaitForSeconds(Random.Range(ComeBackAfter.x, ComeBackAfter.y));
            yield return Enter(victim);
        }
    }
}
