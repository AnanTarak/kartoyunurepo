using System;
using PatatesJoe.Audio;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The only place that plays sounds. ArenaView calls it while it plays the queued rule events, pot scene and shop when
    /// something happens on the screen, so a sound starts in the same frame as its picture. Empty clips are silent.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] float volume = 1;
        [Tooltip("Random pitch change, so repeated hits do not sound identical.")]
        [SerializeField, Range(0, 0.3f)] float pitchVariation = 0.06f;
        [Tooltip("How many sounds may overlap.")]
        [SerializeField, Range(1, 32)] int voices = 10;

        [Header("Used when a card has no clip of its own. Optional.")]
        [SerializeField] AudioClip defaultAttack;
        [SerializeField] AudioClip defaultDeath;
        [SerializeField] AudioClip defaultPassive;
        [SerializeField] AudioClip defaultCast;
        [SerializeField] AudioClip defaultImpact;

        AudioSource[] _sources;
        int _next;

        /// <summary>Raised for every clip that starts.</summary>
        public event Action<AudioClip> Played;

        void Awake()
        {
            _sources = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
                _sources[i].spatialBlend = 0;
            }
        }

        public void PlayAttack(AudioClip clip) => Play(clip != null ? clip : defaultAttack);
        public void PlayDeath(AudioClip clip) => Play(clip != null ? clip : defaultDeath);
        public void PlayPassive(AudioClip clip) => Play(clip != null ? clip : defaultPassive);
        public void PlayCast(AudioClip clip) => Play(clip != null ? clip : defaultCast);
        public void PlayImpact(AudioClip clip) => Play(clip != null ? clip : defaultImpact);

        /// <summary>For sounds that belong to no card. Pitch 1 is the clip as recorded.</summary>
        public void Play(AudioClip clip, float pitch = 1)
        {
            if (clip == null) return;
            var source = _sources[_next]; // The oldest voice is cut off when all are busy.
            _next = (_next + 1) % _sources.Length;
            source.clip = clip;
            source.volume = volume * GameVolume.EffectsGain;
            source.pitch = pitch * (1 + UnityEngine.Random.Range(-pitchVariation, pitchVariation));
            source.Play();
            Played?.Invoke(clip);
        }
    }
}
