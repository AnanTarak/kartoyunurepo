using System;
using UnityEngine;

namespace PatatesJoe.Audio
{
    public enum VolumeChannel { Master, Music, Effects }

    /// <summary>
    /// The player's volume settings, kept between sessions. Sliders run from 0 to 1; the gains are what the audio sources
    /// use. Master and mute act on everything through the AudioListener.
    /// </summary>
    public static class GameVolume
    {
        const string KeyPrefix = "volume.", MutedKey = "volume.muted";
        static readonly float[] Defaults = { 0.8f, 0.7f, 0.9f };
        static readonly float[] Sliders = new float[3];

        public static event Action Changed;

        public static bool Muted { get; private set; }
        public static float MusicGain => Gain(VolumeChannel.Music);
        public static float EffectsGain => Gain(VolumeChannel.Effects);

        /// <summary>Runs on every Play, also when the editor keeps static fields between plays.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            Changed = null;
            for (int i = 0; i < Sliders.Length; i++) Sliders[i] = PlayerPrefs.GetFloat(Key(i), Defaults[i]);
            Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            Apply();
        }

        static string Key(int channel) => KeyPrefix + ((VolumeChannel)channel).ToString().ToLowerInvariant();

        public static float Get(VolumeChannel channel) => Sliders[(int)channel];

        public static void Set(VolumeChannel channel, float value)
        {
            Sliders[(int)channel] = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(Key((int)channel), Sliders[(int)channel]);
            Apply();
        }

        public static void SetMuted(bool muted)
        {
            Muted = muted;
            PlayerPrefs.SetInt(MutedKey, muted ? 1 : 0);
            Apply();
        }

        /// <summary>Squared, because the ear hears loudness roughly that way: half the slider sounds half as loud.</summary>
        static float Gain(VolumeChannel channel) => Sliders[(int)channel] * Sliders[(int)channel];

        static void Apply()
        {
            AudioListener.volume = Muted ? 0 : Gain(VolumeChannel.Master);
            Changed?.Invoke();
        }
    }
}
