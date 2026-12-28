using System;
using System.Collections;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>What just happened on the stage. Raised in the frame it becomes visible, so a sound can start with it.</summary>
    public enum PotMoment { Landed, Tapped, Charging, Shattered, Revealed }

    /// <summary>
    /// The place where pots break: pot, camera, light and the potato that comes out. Knows nothing of medals or saves; it is
    /// told which card to show. How it all looks and how long it takes is in <see cref="HatchStyle"/>.
    /// </summary>
    public sealed class HatchStage : MonoBehaviour
    {
        [SerializeField] HatchStyle style;
        [SerializeField] HatchClock clock;
        [SerializeField] PotView pot;
        [SerializeField] HatchCamera view;
        [SerializeField] HatchLights lights;

        [Header("The potato")]
        [SerializeField] ArenaEffects effects;
        [SerializeField] PotatoRig defaultRig;
        [Tooltip("Where it lands.")]
        [SerializeField] Transform stand;
        [SerializeField, Min(0.1f)] float potatoScale = 1.6f;
        [Tooltip("Half the width and the height a potato may take up with all it wears. Larger ones are made smaller.")]
        [SerializeField] Vector2 potatoBox = new Vector2(1.4f, 2.55f);

        HatchHero _hero;
        GameObject _afterglow;
        int _taps, _blows;
        float _side = 1;
        /// <summary>Counts the pots, so that a reveal nobody waits for any more cannot disturb the next one.</summary>
        int _pot;

        /// <summary>Until the last tap nobody knows what is inside, so Landed and Tapped always say Common.</summary>
        public event Action<PotMoment, Rarity> Moment;

        /// <summary>A pot stands there and waits for the next tap.</summary>
        public bool CanTap { get; private set; }

        /// <summary>0 for a whole pot, 1 for one that is about to break.</summary>
        public float Damage { get; private set; }

        public HatchStyle Style => style;
        /// <summary>The potato on the stage, or null.</summary>
        public HatchHero Hero => _hero;

        /// <summary>Clears the stage and lets a new pot land.</summary>
        public void NewPot()
        {
            _pot++;
            _blows = 0;
            _taps = style.DrawTaps();
            Damage = 0;
            CanTap = false;
            clock.Release();
            view.Rest();
            lights.Rest();
            FadeAfterglow();
            float wait = 0;
            if (_hero != null)
            {
                wait = style.LeaveSeconds;
                _hero.Leave(wait);
                _hero = null;
            }
            pot.Drop(wait, style.DropSeconds, Landed);
        }

        void Landed()
        {
            CanTap = true;
            Play(style.LandEffect, pot.transform.position);
            view.Shake(style.LandShake);
            Moment?.Invoke(PotMoment.Landed, Rarity.Common);
        }

        /// <summary>Whether this screen position is on the pot.</summary>
        public bool IsPotAt(Vector2 screen)
        {
            if (!pot.Stands) return false;
            const float halfWidth = 0.9f, height = 2.1f; // With the plant, and room for a thumb.
            Vector3 foot = pot.transform.position + Vector3.down * 0.15f, right = view.View.transform.right * halfWidth;
            Vector2 a = view.View.WorldToScreenPoint(foot - right), b = view.View.WorldToScreenPoint(foot + right + Vector3.up * height);
            return screen.x >= a.x && screen.x <= b.x && screen.y >= a.y && screen.y <= b.y;
        }

        /// <summary>One blow. True when it was the last one: now call <see cref="Reveal"/>.</summary>
        public bool Tap()
        {
            if (!CanTap) return false;
            _blows++;
            _side = -_side;
            Damage = (float)_blows / _taps;
            CanTap = _blows < _taps;
            pot.Hit(_side, Damage, style.WobbleAt(Damage));
            Play(style.TapEffect, pot.Middle + new Vector3(_side * 0.55f, 0.15f, -0.35f), _side);
            view.Shake(style.ShakeAt(Damage));
            Moment?.Invoke(PotMoment.Tapped, Rarity.Common);
            return !CanTap;
        }

        /// <summary>The pot breaks and the potato comes out, the rarer the grander. Ends when its page may be shown.</summary>
        public IEnumerator Reveal(PotatoCardData card)
        {
            int current = _pot;
            var tier = style.Of(card.Rarity);
            CanTap = false;
            if (tier.charge > 0)
            {
                Moment?.Invoke(PotMoment.Charging, card.Rarity);
                view.Push(tier.pushIn);
                yield return clock.Run(tier.charge, t => Charge(current, tier, t));
                if (tier.heldBreath > 0) yield return clock.Run(tier.heldBreath, t => HoldBreath(current, tier, t));
                if (current != _pot) yield break;
            }

            pot.Shatter(tier.shardSpeed);
            Play(style.BreakEffect, pot.Middle);
            Play(tier.burst, pot.Middle);
            lights.Blow(tier, pot.Middle);
            view.Shake(tier.shake);
            Moment?.Invoke(PotMoment.Shattered, card.Rarity);
            clock.Freeze(tier.hitStop);
            yield return clock.Run(tier.hitStop, _ => { });
            if (current != _pot) yield break;
            clock.Slow(tier.slowMotion, tier.slowSeconds);
            yield return clock.Run(tier.pause, _ => { });
            if (current != _pot) yield break;

            var hero = _hero = HatchHero.Spawn(card, defaultRig, effects, clock, view.View.transform, stand, potatoScale, potatoBox, tier);
            float middle = potatoBox.y * 0.4f;
            // Room for the leap; comes close once it has landed.
            view.Show(stand, middle + tier.height * 0.5f, tier.height * 1.4f);
            if (tier.afterglow != null) _afterglow = Instantiate(tier.afterglow, stand.position, tier.afterglow.transform.rotation, transform);
            Moment?.Invoke(PotMoment.Revealed, card.Rarity);
            bool waved = tier.secondWave <= 0;
            yield return clock.Run(tier.leap, t =>
            {
                if (current != _pot) return;
                hero.Fly(t);
                if (waved || t * tier.leap < tier.secondWave) return;
                waved = true;
                SecondWave(tier);
            });
            if (current != _pot) yield break;

            hero.Land();
            Play(style.StepEffect, stand.position);
            view.Show(stand, middle);
            lights.Portrait(tier, stand.position + Vector3.up * middle);
            view.Shake(0.03f + tier.shake * 0.25f);
            yield return clock.Run(tier.settle, _ => { });
        }

        /// <summary>Slow at first, then faster and faster.</summary>
        void Charge(int current, HatchStyle.Tier tier, float t)
        {
            if (current != _pot) return;
            float strength = Mathf.Lerp(0.12f, 1, t * t);
            pot.Tremble(tier.tremble * strength);
            pot.Shine(tier.Light, strength);
            lights.Charge(tier.Light, pot.Middle, strength, tier.darkness);
            view.Shake(tier.tremble * 0.35f * t);
        }

        /// <summary>The light dies away as if that had been all, and comes back at the very end.</summary>
        void HoldBreath(int current, HatchStyle.Tier tier, float t)
        {
            if (current != _pot) return;
            float back = Mathf.InverseLerp(0.8f, 1, t), strength = Mathf.Max(0.35f * Mathf.Exp(-12 * t), back * 1.2f);
            pot.Tremble(tier.tremble * 1.5f * back);
            pot.Shine(tier.Light, strength);
            lights.Charge(tier.Light, pot.Middle, strength, tier.darkness);
        }

        void SecondWave(HatchStyle.Tier tier)
        {
            Play(tier.secondBurst, stand.position + Vector3.up * 1.2f);
            pot.Shards.Push(pot.Middle, tier.shardSpeed * 0.7f);
            lights.Pulse(tier);
            view.Shake(tier.shake * 0.7f);
        }

        void FadeAfterglow()
        {
            if (_afterglow == null) return;
            foreach (var particles in _afterglow.GetComponentsInChildren<ParticleSystem>()) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(_afterglow, 3);
            _afterglow = null;
        }

        /// <summary>Side 1 leaves the effect as it is, -1 turns it around.</summary>
        void Play(GameObject effect, Vector3 position, float side = 1)
        {
            if (effect == null) return;
            var turn = side < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            Destroy(Instantiate(effect, position, turn * effect.transform.rotation, transform), 4);
        }
    }
}
