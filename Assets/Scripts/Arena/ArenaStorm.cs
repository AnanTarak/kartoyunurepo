using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The weather a revived wizard brings: clouds over the arena, some rain, lightning now and then, and crystals around its
    /// slot. One sky for any number of wizards, one ring of crystals for each. ArenaView says who is there; the sky clears
    /// by itself when the last one has gone. It leaves the night to <see cref="ArenaNight"/> and steps back during its show.
    /// </summary>
    public sealed class ArenaStorm : MonoBehaviour
    {
        static readonly int Cover = Shader.PropertyToID("_Cover"), Part = Shader.PropertyToID("_Part"),
            FlashAt = Shader.PropertyToID("_FlashAt"), Moonlit = Shader.PropertyToID("_Moonlit");

        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] ArenaEffects effects;
        [SerializeField] HitStop hitStop;
        [SerializeField] ArenaNight night;
        [SerializeField] ArenaKeyLight keyLight;
        [Header("Parts")]
        [SerializeField] GameObject sky;
        [SerializeField] Renderer clouds;
        [SerializeField] ParticleSystem rain;
        [SerializeField] ParticleSystem splashes;
        [SerializeField] Light flash;
        [SerializeField] LightningBolt[] bolts;
        [SerializeField] CrystalRing crystals;
        [Tooltip("On the ground, where a revival strikes.")]
        [SerializeField] GameObject strikeEffect;
        [Header("Sky")]
        [Tooltip("Seconds until the clouds have closed, and until they are gone.")]
        [SerializeField, Min(0.05f)] float gather = 0.9f;
        [SerializeField, Min(0.05f)] float clear = 1.6f;
        [Tooltip("How far the first bolt waits for the clouds.")]
        [SerializeField, Range(0, 1)] float strikeAt = 0.4f;
        [Tooltip("The lamp over the table gets this much darker.")]
        [SerializeField, Range(0, 0.6f)] float gloom = 0.2f;
        [Header("Lightning")]
        [Tooltip("Seconds from one flash in the clouds to the next, at random between X and Y.")]
        [SerializeField] Vector2 pause = new Vector2(3, 6.5f);
        [Tooltip("Share of them that come down.")]
        [SerializeField, Range(0, 1)] float comesDown = 0.45f;
        [SerializeField, Min(0)] float flashLight = 900;
        [SerializeField, Min(0)] float shake = 0.3f;
        [SerializeField, Min(0)] float freeze = 0.06f;

        readonly Dictionary<int, CrystalRing> _rings = new Dictionary<int, CrystalRing>();
        MaterialPropertyBlock _block;
        float _cover, _part, _wait, _light;
        Vector3 _flashAt;

        /// <summary>Somebody keeps it going.</summary>
        public bool IsOn => _rings.Count > 0;
        public int Sources => _rings.Count;
        /// <summary>0 clear sky, 1 closed.</summary>
        public float Clouds => _cover;
        /// <summary>Clouds, rain and flashes are all gone.</summary>
        public bool IsClear => !sky.activeSelf;

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            Clear();
        }

        void OnDisable() => Clear();

        /// <summary>The bolt that wakes the wizard. Ends as it lands; the storm that stays needs <see cref="Begin"/>.</summary>
        public IEnumerator Strike(Vector3 ground, float size)
        {
            sky.SetActive(true);
            for (_called = true; _cover < strikeAt;) yield return null;
            _called = false;
            var cloud = new Vector3(ground.x * 0.8f + Random.Range(-1.4f, 1.4f), 9.1f, 5.5f); // Out of the clouds, which hang over the far half.
            Flare(cloud, 1);
            // At the ground, in front of the wizard: what stands around is lit from there.
            flash.transform.position = ground + new Vector3(0, 2.4f, -0.6f);
            Fire(cloud, ground, size, 0.6f, 3);
            effects.Impact(strikeEffect, ground, size);
            arenaCamera.Shake(shake * Mathf.Min(1.6f, size));
            hitStop.Freeze(freeze);
            yield return new WaitForSeconds(0.12f);
        }

        /// <summary>Called for, although nobody keeps it yet.</summary>
        bool _called;

        /// <summary>This unit keeps the storm from now on. Again with the same one: its crystals only move if it stands elsewhere.</summary>
        public void Begin(int unit, Vector3 slot)
        {
            if (_rings.TryGetValue(unit, out var ring))
            {
                if ((ring.transform.position - slot).sqrMagnitude < 0.01f) return;
                ring.Sink();
            }
            if (!IsOn) _wait = Random.Range(pause.x, pause.y);
            sky.SetActive(true);
            ring = Instantiate(crystals, slot, Quaternion.identity, transform);
            ring.gameObject.SetActive(true);
            ring.Grow();
            _rings[unit] = ring;
        }

        public bool Holds(int unit) => _rings.ContainsKey(unit);

        /// <summary>The unit has left. Nothing happens if it never brought a storm.</summary>
        public void End(int unit)
        {
            if (!_rings.TryGetValue(unit, out var ring)) return;
            _rings.Remove(unit);
            ring.Sink();
        }

        /// <summary>The match is over: everything fades.</summary>
        public void EndAll()
        {
            foreach (var ring in _rings.Values) ring.Sink();
            _rings.Clear();
        }

        /// <summary>At once, for a new match.</summary>
        public void Clear()
        {
            StopAllCoroutines();
            _rings.Clear();
            foreach (var ring in GetComponentsInChildren<CrystalRing>(true)) Destroy(ring.gameObject);
            foreach (var bolt in bolts) bolt.Hide();
            _called = false;
            _cover = _light = _part = 0;
            flash.intensity = 0;
            if (keyLight != null) keyLight.Dimmed = 0;
            sky.SetActive(false);
        }

        void Update()
        {
            if (!sky.activeSelf) return;
            bool stays = IsOn || _called;
            _cover = Mathf.MoveTowards(_cover, stays ? 1 : 0, Time.deltaTime / (stays ? gather : clear));
            _light = Mathf.Max(0, _light - Time.deltaTime * 3.4f);
            // The moon rises in the middle: the clouds make room, and hide while its show has the camera.
            float drama = night != null ? night.Drama : 0;
            _part = Mathf.MoveTowards(_part, night != null && night.IsNight ? 1 : 0, Time.deltaTime);

            _block.SetFloat(Cover, Mathf.SmoothStep(0, 1, _cover) * (1 - drama));
            _block.SetFloat(Part, _part);
            _block.SetFloat(Moonlit, _part);
            _block.SetVector(FlashAt, new Vector4(_flashAt.x, _flashAt.y, _flashAt.z, _light * (0.75f + 0.25f * Mathf.Sin(Time.time * 70))));
            clouds.SetPropertyBlock(_block);
            clouds.enabled = drama < 1;
            flash.intensity = _light * _light * flashLight;
            if (keyLight != null) keyLight.Dimmed = gloom * _cover;

            Pour(stays && _cover > 0.55f && drama < 0.05f);
            if (IsOn && drama <= 0 && (_wait -= Time.deltaTime) <= 0) Thunder();
            if (!stays && _cover <= 0 && _light <= 0) sky.SetActive(false);
        }

        void Pour(bool on)
        {
            if (rain.isEmitting == on) return;
            if (on)
            {
                rain.Play();
                splashes.Play();
            }
            else
            {
                rain.Stop();
                splashes.Stop();
            }
        }

        /// <summary>In the clouds, or down beside the units: it hits nobody, that is up to the rules.</summary>
        void Thunder()
        {
            _wait = Random.Range(pause.x, pause.y);
            var cloud = transform.position + new Vector3(Random.Range(-6f, 6), 8.4f, Random.Range(2f, 7));
            Flare(cloud, 0.55f);
            flash.transform.position = cloud + Vector3.down * 2;
            if (Random.value > comesDown) return;
            float side = Random.value < 0.5f ? -1 : 1;
            Fire(cloud, transform.position + new Vector3(side * Random.Range(6.2f, 6.9f), 0.2f, Random.Range(-1.5f, 7)), 0.42f, 0.26f, 2);
        }

        void Flare(Vector3 at, float strength)
        {
            _flashAt = at;
            _light = Mathf.Max(_light, strength);
        }

        void Fire(Vector3 from, Vector3 to, float size, float seconds, int flares)
        {
            foreach (var bolt in bolts)
            {
                if (bolt.IsOn) continue;
                StartCoroutine(bolt.Strike(from, to, size, seconds, flares));
                return;
            }
        }
    }
}
