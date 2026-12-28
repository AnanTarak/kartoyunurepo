using System;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>The full moon: how the werewolf's entrance runs, and how the night looks that stays afterwards.</summary>
    [CreateAssetMenu(fileName = "MoonStyle", menuName = "Mashed!/Moon Style")]
    public sealed class MoonStyle : ScriptableObject
    {
        /// <summary>A part of the show, in seconds from its beginning.</summary>
        [Serializable]
        public struct Part
        {
            [Min(0)] public float start;
            [Min(0.01f)] public float seconds;

            public Part(float start, float seconds) { this.start = start; this.seconds = seconds; }

            public float End => start + seconds;

            /// <summary>0 before, 1 after, eased in between.</summary>
            public float At(float time) => Mathf.SmoothStep(0, 1, (time - start) / seconds);
        }

        [Header("The show, in seconds")]
        [Tooltip("The arena goes dark.")]
        public Part lightsOut = new Part(0, 0.55f);
        [Tooltip("The camera moves in.")]
        public Part closeIn = new Part(0.1f, 1.7f);
        [Tooltip("Mist creeps in from the edges.")]
        public Part mist = new Part(0.5f, 1.8f);
        [Tooltip("The bell, in the dark.")]
        public float bellAt = 0.6f;
        [Tooltip("The moon comes up behind the hills.")]
        public Part moonRise = new Part(1.0f, 1.7f);
        [Tooltip("The beam falls on the wolf.")]
        public Part beam = new Part(1.7f, 0.5f);
        [Tooltip("It sits up, stiff as a board.")]
        public Part sitUp = new Part(1.9f, 1.15f);
        [Tooltip("Its eyes flash.")]
        public Part eyes = new Part(3.05f, 0.45f);
        [Tooltip("It howls; the pack answers.")]
        public Part howl = new Part(3.35f, 0.95f);
        [Tooltip("Back to the table.")]
        public Part back = new Part(4.2f, 0.85f);

        [Header("When the moon is up already")]
        [Tooltip("The short version starts here in the show, without darkness and without the camera.")]
        [Min(0)] public float shortStart = 3;

        [Header("Skipping")]
        [Tooltip("A click or a key makes the rest run this many times as fast.")]
        [Min(1)] public float hurry = 7;

        [Header("Morning")]
        [Min(0.01f)] public float dawnSeconds = 1;

        [Header("Close shot, seen from the wolf")]
        public Vector3 shotFrom = new Vector3(1.6f, 6, -7);
        public Vector3 shotTo = new Vector3(0, 0.7f, -3.3f);
        public float lookHeight = 1.15f;
        [Range(10, 80)] public float shotFov = 50;

        [Header("Moon")]
        [Tooltip("Half of its width in the show, in degrees.")]
        [Range(1, 30)] public float showSize = 11;
        [Tooltip("How far above the wolf's feet the line from the camera to the moon passes.")]
        public float showHeight = 1.5f;
        [Tooltip("Where it hangs while the match goes on, and how large it is there.")]
        public Vector3 restPlace = new Vector3(0, 6.2f, 17);
        [Min(0)] public float restRadius = 1.7f;
        [Tooltip("Eyes of the wolf: to the side, up and forward, for a potato 1 unit tall.")]
        public Vector3 eye = new Vector3(0.25f, 0.68f, 0.46f);

        [Header("Light, only inside the arena")]
        [Tooltip("Everything is multiplied with this at night.")]
        [ColorUsage(false, true)] public Color night = new Color(0.34f, 0.44f, 0.76f);
        [Tooltip("The same while the lights are out and the moon is not up yet.")]
        [ColorUsage(false, true)] public Color dark = new Color(0.05f, 0.06f, 0.12f);
        [Tooltip("Added where a surface faces the moon.")]
        [ColorUsage(false, true)] public Color moonlight = new Color(0.17f, 0.25f, 0.44f);
        [Tooltip("Towards the moon, for that light.")]
        public Vector3 moonDirection = new Vector3(0, 0.62f, 0.78f);
        [Tooltip("The colour the pack lights up in.")]
        public Color pack = new Color(0.72f, 0.84f, 1);
        [Tooltip("How much of the mist stays during the match.")]
        [Range(0, 1)] public float restMist = 0.14f;

        [Header("Impact")]
        [Range(0, 0.6f)] public float shake = 0.3f;
        [Range(0, 0.3f)] public float hitStop = 0.07f;
        [Tooltip("At the feet of the howling wolf. Optional.")]
        public GameObject shockwave;

        [Header("Sounds. Empty: silent.")]
        public AudioClip bell;
        public AudioClip howlSound;
        public AudioClip dawn;

        public float Length => Mathf.Max(back.End, howl.End);
    }
}
