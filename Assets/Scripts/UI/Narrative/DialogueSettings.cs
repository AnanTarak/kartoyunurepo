using UnityEngine;

namespace PatatesJoe.UI
{
    public enum TextSpeed { Slow, Normal, Fast, Instant }

    /// <summary>How the player likes to read, kept between sessions like <see cref="PatatesJoe.Audio.GameVolume"/>. For the machine, not for a save slot.</summary>
    public static class DialogueSettings
    {
        /// <summary>Tests use names of their own and leave those of the player alone.</summary>
        internal static string Prefix = "dialogue.";
        static string SpeedKey => Prefix + "speed";
        static string VoiceKey => Prefix + "voice";

        internal static void Forget()
        {
            PlayerPrefs.DeleteKey(SpeedKey);
            PlayerPrefs.DeleteKey(VoiceKey);
        }

        public static TextSpeed Speed
        {
            get => (TextSpeed)Mathf.Clamp(PlayerPrefs.GetInt(SpeedKey, (int)TextSpeed.Normal), 0, (int)TextSpeed.Instant);
            set => PlayerPrefs.SetInt(SpeedKey, (int)value);
        }

        /// <summary>The little sounds while somebody speaks. Their volume is that of the effects.</summary>
        public static bool Voice
        {
            get => PlayerPrefs.GetInt(VoiceKey, 1) == 1;
            set => PlayerPrefs.SetInt(VoiceKey, value ? 1 : 0);
        }

        /// <summary>Times the speed of the box. Infinity: the whole line at once.</summary>
        internal static float Factor(TextSpeed speed) => speed == TextSpeed.Slow ? 0.6f : speed == TextSpeed.Fast ? 1.8f : speed == TextSpeed.Instant ? float.PositiveInfinity : 1;
    }
}
