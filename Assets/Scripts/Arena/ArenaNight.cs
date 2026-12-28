using System;
using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Night and full moon inside the arena. The pub around it never notices: neither sun, ambient light nor post processing
    /// change, only the parts below this object and the materials that read the global <see cref="Amount"/>.
    /// </summary>
    [DefaultExecutionOrder(50)] // After the camera, for the moon that faces it.
    public sealed class ArenaNight : MonoBehaviour
    {
        /// <summary>Global shader values, see Assets/Art/Stylized/MashedNight.hlsl.</summary>
        public static readonly int Amount = Shader.PropertyToID("_MashedNight"), Tint = Shader.PropertyToID("_MashedNightTint"),
            Moon = Shader.PropertyToID("_MashedMoonDirection"), MoonColor = Shader.PropertyToID("_MashedMoonColor");
        static readonly int Cover = Shader.PropertyToID("_Cover"), Glow = Shader.PropertyToID("_Light"), Closed = Shader.PropertyToID("_Closed"), Paint = Shader.PropertyToID("_Color");

        /// <summary>From the middle of the arena to the moon of the show, right in front of the far side of the dome.</summary>
        const float ShowDepth = 8.4f;
        /// <summary>The picture is this many times as wide as half the disc in it.</summary>
        const float MoonPicture = 4;

        /// <summary>
        /// The dome closes once the camera is this far on its way, within this part of it: from there on it fills the picture, so
        /// that nobody sees it from outside.
        /// </summary>
        const float DomeFrom = 0.42f, DomePart = 0.33f;

        [SerializeField] MoonStyle style;
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] ArenaEffects effects;
        [SerializeField] AudioManager audioManager;
        [SerializeField] HitStop hitStop;
        [Header("Parts, all switched off by day")]
        [SerializeField] GameObject parts;
        [Tooltip("The sky and the hills of the show.")]
        [SerializeField] Renderer[] dome;
        [SerializeField] Renderer[] mist;
        [SerializeField] Renderer moon;
        [SerializeField] Renderer beam;
        [Tooltip("Where the beam meets the ground. Turns it towards the camera.")]
        [SerializeField] Transform beamFoot;
        [SerializeField] Renderer[] glints;
        [SerializeField] ParticleSystem fireflies;

        MaterialPropertyBlock _block;
        float _pace;
        // How the night looks at the moment, each 0 to 1.
        float _night, _light, _cover, _mist, _rise, _settle, _beam, _glint;
        Vector3 _behind;
        float _behindRadius;

        public MoonStyle Style => style;

        public bool IsNight { get; private set; }

        /// <summary>The wolf's entrance runs. <see cref="Skip"/> shortens it.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>0 to 1: how far the show has taken the screen for itself. The match UI gives way to it.</summary>
        public float Drama { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearGlobals() => Shader.SetGlobalFloat(Amount, 0); // They outlive a scene, and play mode.

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            ResetToDay();
        }

        void OnDisable() => ResetToDay();

        /// <summary>The rest runs fast.</summary>
        public void Skip()
        {
            if (IsPlaying) _pace = style.hurry;
        }

        /// <summary>
        /// The whole show: darkness, moon, the wolf rises and howls. Short when it is night already. Without a wolf the night
        /// comes all the same.
        /// </summary>
        public IEnumerator Rise(PotatoFigure wolf, Action howled = null)
        {
            bool again = IsNight;
            IsNight = IsPlaying = true;
            _pace = 1;
            parts.SetActive(true);
            var facing = wolf != null ? wolf.transform.rotation : Quaternion.identity;
            var place = wolf != null ? wolf.Home : transform.position;
            if (!again) Aim(place);

            int cue = 0;
            for (float t = again ? style.shortStart : 0; t < style.Length; t += Time.deltaTime * _pace)
            {
                Cues(t);
                Pose(t);
                yield return null;
            }
            Cues(float.MaxValue);
            Pose(style.Length);
            if (wolf != null) wolf.EndPose(facing);
            IsPlaying = false;

            void Cues(float t)
            {
                if (cue == 0 && t >= style.bellAt)
                {
                    cue = 1;
                    if (!again) audioManager.Play(style.bell);
                }
                if (cue == 1 && t >= style.howl.start)
                {
                    cue = 2;
                    audioManager.Play(style.howlSound);
                    effects.Impact(style.shockwave, place + Vector3.up * 0.05f);
                    arenaCamera.Shake(style.shake);
                    hitStop.Freeze(style.hitStop);
                    howled?.Invoke();
                }
            }

            void Pose(float t)
            {
                float leave = style.back.At(t);
                if (!again)
                {
                    float close = style.closeIn.At(t) * (1 - leave);
                    _night = style.lightsOut.At(t);
                    _cover = Mathf.SmoothStep(0, 1, (close - DomeFrom) / DomePart);
                    _light = _rise = style.moonRise.At(t);
                    _mist = Mathf.Lerp(style.mist.At(t), style.restMist, leave);
                    _settle = leave;
                    Drama = Mathf.Min(1, close * 2.5f);
                    arenaCamera.Frame(place + Vector3.Lerp(style.shotFrom, style.shotTo, style.closeIn.At(t)), place + Vector3.up * style.lookHeight, style.shotFov, close);
                }
                float flash = (t - style.eyes.start) / style.eyes.seconds;
                _beam = wolf != null ? style.beam.At(t) * (1 - leave) : 0;
                _glint = wolf != null && flash > 0 && flash < 1 ? Tween.Arc(flash) : 0;
                if (wolf != null) PoseWolf(wolf, facing, t, again);
                Apply();
            }
        }

        /// <summary>It lies on its back in the dark, sits up towards the camera, howls, and turns to its enemy again.</summary>
        void PoseWolf(PotatoFigure wolf, Quaternion facing, float t, bool again)
        {
            float lying = again ? 0 : style.lightsOut.At(t) * (1 - style.sitUp.At(t));
            float howl = Mathf.Clamp01((t - style.howl.start) / style.howl.seconds);
            float stretch = Mathf.Clamp01(howl * 5) * Mathf.Clamp01((1 - howl) * 3.5f);
            float turned = (again ? Mathf.Clamp01((t - style.shortStart) * 6) : style.lightsOut.At(t)) * (1 - style.back.At(t));
            wolf.Pose(lying, Quaternion.Slerp(facing, Quaternion.LookRotation(Vector3.back), turned), stretch);

            beamFoot.position = wolf.Home;
            for (int i = 0; i < glints.Length; i++)
                glints[i].transform.position = wolf.OnModel(new Vector3(i == 0 ? -style.eye.x : style.eye.x, style.eye.y, style.eye.z));
        }

        /// <summary>The moon has to come up exactly behind the wolf, as the camera sees it at the end of its way.</summary>
        void Aim(Vector3 wolf)
        {
            var eye = wolf + style.shotTo;
            var ray = (wolf + Vector3.up * style.showHeight - eye).normalized;
            float distance = (transform.position.z + ShowDepth - eye.z) / ray.z;
            _behind = eye + ray * distance;
            _behindRadius = distance * Mathf.Tan(style.showSize * Mathf.Deg2Rad);
        }

        /// <summary>Morning comes. Fades from wherever the night is.</summary>
        public IEnumerator Set()
        {
            if (!IsNight) yield break;
            IsNight = IsPlaying = false;
            audioManager.Play(style.dawn);
            float night = _night, mist = _mist;
            yield return Tween.Run(style.dawnSeconds, t =>
            {
                float rest = 1 - Mathf.SmoothStep(0, 1, t);
                _night = night * rest;
                _mist = mist * rest;
                Apply();
            });
            ResetToDay();
        }

        /// <summary>At once, for a new match.</summary>
        public void ResetToDay()
        {
            IsNight = IsPlaying = false;
            Drama = _night = _light = _cover = _mist = _rise = _settle = _beam = _glint = 0;
            Shader.SetGlobalFloat(Amount, 0);
            if (arenaCamera != null) arenaCamera.Release();
            if (parts != null) parts.SetActive(false);
        }

        /// <summary>Puts everything on the screen as the numbers say.</summary>
        void Apply()
        {
            Shader.SetGlobalFloat(Amount, _night);
            Shader.SetGlobalColor(Tint, Color.Lerp(style.dark, style.night, _light));
            Shader.SetGlobalColor(MoonColor, style.moonlight * _light);
            Shader.SetGlobalVector(Moon, style.moonDirection.normalized);

            foreach (var part in dome) Cloak(part, _cover, Mathf.Lerp(0.18f, 1, _light));
            foreach (var part in mist) Cloak(part, _mist, Mathf.Lerp(0.3f, 1, _light));
            Fade(beam, _beam);
            foreach (var glint in glints) Fade(glint, _glint);
            bool swarm = IsNight && _settle > 0.1f;
            if (swarm != fireflies.isEmitting)
            {
                if (swarm) fireflies.Play();
                else fireflies.Stop();
            }

            // Up from behind the hills, then over to its place for the rest of the match.
            moon.transform.position = Vector3.Lerp(_behind + Vector3.down * (2.4f * _behindRadius * (1 - _rise)), transform.position + style.restPlace, _settle);
            moon.transform.localScale = Vector3.one * (Mathf.Lerp(_behindRadius, style.restRadius, _settle) * MoonPicture);
            Fade(moon, _settle > 0 ? _night : Mathf.Clamp01(_rise * 4));
        }

        void Cloak(Renderer part, float cover, float light)
        {
            part.enabled = cover > 0;
            _block.Clear();
            _block.SetFloat(Cover, cover);
            _block.SetFloat(Glow, light);
            _block.SetFloat(Closed, _cover);
            part.SetPropertyBlock(_block);
        }

        void Fade(Renderer part, float alpha)
        {
            part.enabled = alpha > 0;
            _block.Clear();
            _block.SetColor(Paint, new Color(1, 1, 1, alpha));
            part.SetPropertyBlock(_block);
        }

        void LateUpdate()
        {
            if (!parts.activeSelf) return;
            var view = arenaCamera.transform.rotation;
            moon.transform.rotation = view;
            foreach (var glint in glints) glint.transform.rotation = view;
            beamFoot.rotation = Quaternion.Euler(0, view.eulerAngles.y, 0);
        }
    }
}
