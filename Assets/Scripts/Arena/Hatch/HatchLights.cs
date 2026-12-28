using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Everything that shines on the pot stage: the dim room, the lamp above the stand, the coloured light of the rarity,
    /// and the painted light behind the potato (glow, rays, column, flash).
    /// </summary>
    public sealed class HatchLights : MonoBehaviour
    {
        [SerializeField] HatchClock clock;
        [SerializeField] Camera view;

        [Header("Lights")]
        [Tooltip("The main light: shapes the drawn bands on pot and potato.")]
        [SerializeField] Light key;
        [Tooltip("Light on the potato alone, once it is out.")]
        [SerializeField] Light portrait;
        [Tooltip("Fire and lamps of the room. They flicker and go down with the darkness.")]
        [SerializeField] Light[] room;
        [Tooltip("Shines out of the pot in the colour of the rarity.")]
        [SerializeField] Light inner;
        [Tooltip("Stands behind the potato and draws a coloured edge around it.")]
        [SerializeField] Light rim;
        [SerializeField] float innerIntensity = 26, rimIntensity = 40;

        [Header("Painted light")]
        [SerializeField] Renderer glow;
        [SerializeField] Renderer rays, otherRays;
        [SerializeField] Renderer column;
        [SerializeField] Renderer flash;
        [Tooltip("Shadow that closes in from the corners.")]
        [SerializeField] Renderer vignette;
        [Tooltip("How far behind the pot the rays stand. Behind the table, so that its edge cuts them off like a horizon.")]
        [SerializeField] float raysBehind = 17;

        float[] _roomRest;
        float _keyRest, _portraitRest;
        Color _ambientRest;
        Vector3 _raysSize;

        Color _light = Color.white;
        Vector3 _center;
        float _time;
        Fade _dark, _inner, _rim, _glow, _rays, _column, _flash, _portrait;

        /// <summary>A strength on its way to where it should be.</summary>
        struct Fade
        {
            public float Now, To, Speed;

            public void Go(float to, float speed) => (To, Speed) = (to, speed);
            public void Jump(float now, float to, float speed) => (Now, To, Speed) = (now, to, speed);
            public void Step(float dt) => Now = Mathf.Lerp(Now, To, 1 - Mathf.Exp(-Speed * dt));
        }

        void Awake()
        {
            _roomRest = System.Array.ConvertAll(room, l => l.intensity);
            (_keyRest, _portraitRest, _ambientRest, _raysSize) = (key.intensity, portrait.intensity, RenderSettings.ambientLight, rays.transform.localScale);
            _center = glow.transform.position;
            Apply();
        }

        void OnDisable() => RenderSettings.ambientLight = _ambientRest;

        /// <summary>Only the lamp and the fire.</summary>
        public void Rest()
        {
            _dark.Go(0, 5);
            _inner.Go(0, 14);
            _rim.Go(0, 8);
            _glow.Go(0, 8);
            _rays.Go(0, 9);
            _column.Go(0, 9);
            _portrait.Go(0, 6);
        }

        /// <summary>The room grows dark and the pot shines from inside. Strength goes from 0 to 1.</summary>
        public void Charge(Color light, Vector3 center, float strength, float darkness)
        {
            (_light, _center) = (light, center);
            _dark.Go(darkness, 6);
            _inner.Go(strength * 0.55f, 18);
            _glow.Go(strength * 0.5f, 12);
            _rays.Go(strength * strength * 0.12f, 10);
        }

        /// <summary>The pot breaks.</summary>
        public void Blow(HatchStyle.Tier tier, Vector3 center)
        {
            (_light, _center) = (tier.Light, center);
            _dark.Go(tier.darkness, 8);
            _flash.Jump(tier.flash, 0, 5);
            _inner.Jump(0.7f + tier.glow, 0.1f, 4);
            _glow.Jump(Mathf.Max(0.8f, tier.glow * 1.6f), tier.glow, 3.5f);
            _rays.Jump(tier.rays * 1.5f, tier.rays, 2.5f);
            _column.Go(tier.column, 9);
        }

        /// <summary>A second blow of light.</summary>
        public void Pulse(HatchStyle.Tier tier)
        {
            _flash.Jump(tier.flash * 0.45f, 0, 7);
            _inner.Jump(1, 0.1f, 4);
            _glow.Jump(1.2f, tier.glow, 3);
            _rays.Jump(tier.rays * 1.8f, tier.rays, 2.5f);
        }

        /// <summary>The potato is what counts now: it is lit clearly, the room stays behind.</summary>
        public void Portrait(HatchStyle.Tier tier, Vector3 center)
        {
            _center = center;
            _dark.Go(tier.darkness * 0.55f, 4);
            _portrait.Go(1, 6);
            _rim.Go(0.35f + 0.65f * tier.glow, 6);
            _column.Go(tier.column * 0.35f, 3);
        }

        void LateUpdate()
        {
            float dt = clock.Delta;
            _time += dt;
            _dark.Step(dt);
            _inner.Step(dt);
            _rim.Step(dt);
            _glow.Step(dt);
            _rays.Step(dt);
            _column.Step(dt);
            _flash.Step(dt);
            _portrait.Step(dt);
            Apply();
        }

        void Apply()
        {
            float bright = 1 - _dark.Now;
            for (int i = 0; i < room.Length; i++)
                room[i].intensity = _roomRest[i] * bright * (0.78f + 0.44f * Mathf.PerlinNoise(i * 5.3f, _time * 4.5f));
            key.intensity = _keyRest * Mathf.Lerp(1, 0.22f, _dark.Now * (1 - _portrait.Now * 0.6f));
            RenderSettings.ambientLight = _ambientRest * Mathf.Lerp(1, 0.25f, _dark.Now);
            portrait.intensity = _portraitRest * _portrait.Now;
            inner.color = rim.color = _light;
            inner.intensity = innerIntensity * _inner.Now;
            inner.enabled = _inner.Now > 0.01f;
            rim.intensity = rimIntensity * _rim.Now;

            PotGlow.Set(glow, _light, _glow.Now);
            glow.transform.position = _center + (_center - view.transform.position).normalized * 1.1f;
            PotGlow.Set(rays, _light, _rays.Now * (0.85f + 0.15f * Mathf.Sin(_time * 2.3f)));
            PotGlow.Set(otherRays, _light, _rays.Now * 0.7f);
            // Seen from the camera, always right behind the middle of the pot or the potato.
            var behind = _center + (_center - view.transform.position).normalized * raysBehind;
            rays.transform.SetPositionAndRotation(behind, view.transform.rotation * Quaternion.Euler(0, 0, _time * 9));
            otherRays.transform.SetPositionAndRotation(behind, view.transform.rotation * Quaternion.Euler(0, 0, -_time * 6));
            rays.transform.localScale = _raysSize * (1 + 0.03f * Mathf.Sin(_time * 3));

            PotGlow.Set(column, _light, _column.Now * (0.9f + 0.1f * Mathf.Sin(_time * 11)));
            // White at its height, then the colour of the rarity, and gone before it turns into a grey veil.
            PotGlow.Set(flash, Color.Lerp(_light, Color.white, _flash.Now), 1.8f * _flash.Now * _flash.Now);
            PotGlow.Set(vignette, Color.black, 0, Mathf.Lerp(0.55f, 1, _dark.Now));
            Fill(flash.transform);
            Fill(vignette.transform);
        }

        /// <summary>As large as the picture, whatever its shape.</summary>
        void Fill(Transform screen)
        {
            float high = 2.1f * screen.localPosition.z * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            screen.localScale = new Vector3(high * view.aspect, high, 1);
        }
    }
}
