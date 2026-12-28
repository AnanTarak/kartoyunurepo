using UnityEngine;

namespace PatatesJoe.Audio
{
    // Serialized into scenes: append new entries, never reorder.
    public enum MusicTrack { None = 0, Menu = 1, Match = 2, Hatch = 3, Shop = 4 }

    /// <summary>
    /// The music slots. One asset (Assets/Audio/Muzik.asset) serves every scene, so a clip has to be assigned only once.
    /// Empty slots are silent, except that pots and shop go on with the menu music until they have their own.
    /// </summary>
    [CreateAssetMenu(fileName = "Muzik", menuName = "Mashed!/Music Library")]
    public sealed class MusicLibrary : ScriptableObject
    {
        [Header("Drop your music here")]
        [SerializeField] AudioClip menuMusic;
        [SerializeField, Range(0, 1)] float menuVolume = 0.7f;
        [SerializeField] AudioClip matchMusic;
        [SerializeField, Range(0, 1)] float matchVolume = 0.6f;
        [Header("Optional. Empty: the menu music goes on")]
        [Tooltip("While pots are broken.")]
        [SerializeField] AudioClip hatchMusic;
        [SerializeField, Range(0, 1)] float hatchVolume = 0.7f;
        [SerializeField] AudioClip shopMusic;
        [SerializeField, Range(0, 1)] float shopVolume = 0.7f;

        [Header("Fades, in seconds")]
        [SerializeField, Min(0)] float fadeIn = 1.5f;
        [SerializeField, Min(0)] float fadeOut = 1;

        public float FadeIn => fadeIn;
        public float FadeOut => fadeOut;

        public AudioClip Clip(MusicTrack track)
        {
            switch (Filled(track))
            {
                case MusicTrack.Menu: return menuMusic;
                case MusicTrack.Match: return matchMusic;
                case MusicTrack.Hatch: return hatchMusic;
                case MusicTrack.Shop: return shopMusic;
                default: return null;
            }
        }

        public float Volume(MusicTrack track)
        {
            switch (Filled(track))
            {
                case MusicTrack.Match: return matchVolume;
                case MusicTrack.Hatch: return hatchVolume;
                case MusicTrack.Shop: return shopVolume;
                default: return menuVolume;
            }
        }

        MusicTrack Filled(MusicTrack track) =>
            track == MusicTrack.Hatch && hatchMusic == null || track == MusicTrack.Shop && shopMusic == null ? MusicTrack.Menu : track;
    }
}
