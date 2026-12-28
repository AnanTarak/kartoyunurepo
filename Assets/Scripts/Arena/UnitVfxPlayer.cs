using System;
using System.Collections;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Plays a <see cref="UnitVfx"/>. ArenaView calls it while it plays the queued rule events, one at a time, so every
    /// effect keeps the order of the ActionQueue. BattleShowcase uses it for the fight behind the main menu.
    /// </summary>
    sealed class UnitVfxPlayer
    {
        readonly MonoBehaviour _host;
        readonly ArenaEffects _effects;
        readonly ArenaCamera _camera;
        readonly HitStop _hitStop;
        readonly float _scale;

        /// <summary>Without a camera nothing shakes, without a hit-stop time never freezes.</summary>
        public UnitVfxPlayer(MonoBehaviour host, ArenaEffects effects, ArenaCamera camera, HitStop hitStop, float scale)
        {
            _host = host;
            _effects = effects;
            _camera = camera;
            _hitStop = hitStop;
            _scale = scale;
        }

        // ---- Attack ----

        /// <summary>Target is the ground below the victim. Ends when the last hit lands.</summary>
        public IEnumerator Attack(PotatoFigure attacker, Vector3 target, UnitVfx vfx, Action onLanded)
        {
            bool runs = vfx.AttackStyle == AttackStyle.Strike || vfx.AttackStyle == AttackStyle.Slam;
            var aim = target + Vector3.up * (0.6f * _scale);
            for (int hit = 0; hit < vfx.Hits; hit++)
            {
                if (runs)
                {
                    if (hit == 0) _effects.Impact(vfx.LaunchEffect, attacker.Chest, _scale);
                    yield return attacker.Strike(target, vfx.AttackStyle == AttackStyle.Slam);
                }
                else
                {
                    yield return attacker.Aim(target, hit == 0 ? 0.16f : 0.07f);
                    var muzzle = attacker.Chest + (aim - attacker.Chest).normalized * (0.55f * _scale);
                    _effects.Impact(vfx.LaunchEffect, muzzle, _scale);
                    yield return Reach(muzzle, aim, vfx);
                }

                bool last = hit == vfx.Hits - 1;
                // Several blows land a little apart, the last one hardest.
                var spread = vfx.Hits > 1 ? UnityEngine.Random.insideUnitSphere * (0.3f * _scale) : Vector3.zero;
                var place = vfx.AttackStyle == AttackStyle.Slam ? target + Vector3.up * 0.1f : aim + spread;
                _effects.Impact(vfx.HitEffect, place, _scale * vfx.HitScale * (last ? 1 : 0.65f));
                if (_camera != null) _camera.Shake(last ? vfx.Shake : vfx.Shake * 0.5f);
                if (last) onLanded();
            }
            if (_hitStop != null) _hitStop.Freeze(vfx.HitStop);
            // Overlaps the hit events that follow. Runs on the figure so it stops if the figure dies.
            attacker.StartCoroutine(runs ? attacker.ReturnHome() : attacker.Recover());
        }

        IEnumerator Reach(Vector3 from, Vector3 to, UnitVfx vfx)
        {
            switch (vfx.AttackStyle)
            {
                case AttackStyle.Throw when vfx.Projectile != null:
                    var projectile = SpellProjectile.Launch(vfx.Projectile, vfx.Flight, from, to, _effects.transform, _effects.TrailMaterial, _scale);
                    yield return projectile.FlyTo(1);
                    projectile.Finish();
                    break;
                case AttackStyle.Beam:
                    _host.StartCoroutine(_effects.Line(from, to, vfx.LineColor, vfx.LineWidth * _scale, vfx.LineJitter, 0.45f));
                    yield return new WaitForSeconds(0.14f);
                    break;
                default:
                    // A second, crooked line next to the first makes a bolt out of a stroke.
                    _host.StartCoroutine(_effects.Line(from, to, vfx.LineColor, vfx.LineWidth * _scale, vfx.LineJitter));
                    if (vfx.LineJitter > 0)
                        _host.StartCoroutine(_effects.Line(from, to, Color.Lerp(vfx.LineColor, Color.white, 0.6f), vfx.LineWidth * _scale * 0.45f, vfx.LineJitter * 1.6f));
                    yield return new WaitForSeconds(0.05f);
                    break;
            }
        }

        // ---- Death and passive ----

        public void Death(UnitVfx vfx, Vector3 position) => _effects.Impact(vfx.DeathEffect, position, _scale);

        public void Passive(UnitVfx vfx, Vector3 position) => _effects.Impact(vfx.PassiveEffect, position, _scale);

        public void PassiveHit(UnitVfx vfx, Vector3 position, float size = 1) => _effects.Impact(vfx.PassiveTargetEffect, position, _scale * size);

        public void PassiveLine(UnitVfx vfx, Vector3 from, Vector3 to, float seconds = 0.3f, float size = 1)
        {
            if (vfx.PassiveLineWidth <= 0) return;
            _host.StartCoroutine(_effects.Line(from, to, vfx.PassiveLineColor, vfx.PassiveLineWidth * _scale * size, vfx.PassiveLineJitter * size, seconds));
        }
    }
}
