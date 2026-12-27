using UnityEngine;

namespace PatatesJoe.Audio
{
    // Serialized into scenes: append new entries, never reorder.
    public enum MusicTrack { None = 0, Menu = 1, Match = 2 }

    /// <summary>
    /// The music slots. One asset (Assets/Audio/Muzik.asset) serves every scene, so a clip has to be assigned only once.
    /// Empty slots are silent.
    /// </summary>
    [CreateAssetMenu(fileName = "Muzik", menuName = "Mashed!/Music Library")]
    public sealed class MusicLibrary : ScriptableObject
    {
        [Header("Drop your music here")]
        [SerializeField] AudioClip menuMusic;
        [SerializeField, Range(0, 1)] float menuVolume = 0.7f;
        [SerializeField] AudioClip matchMusic;
        [SerializeField, Range(0, 1)] float matchVolume = 0.6f;

        [Header("Fades, in seconds")]
        [SerializeField, Min(0)] float fadeIn = 1.5f;
        [SerializeField, Min(0)] float fadeOut = 1;

        public float FadeIn => fadeIn;
        public float FadeOut => fadeOut;

        public AudioClip Clip(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Menu: return menuMusic;
                case MusicTrack.Match: return matchMusic;
                default: return null;
            }
        }

        public float Volume(MusicTrack track) => track == MusicTrack.Menu ? menuVolume : matchVolume;
    }
}
