using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>The frame a card wears once it is upgraded. The first entry belongs to the first upgrade.</summary>
    [CreateAssetMenu(fileName = "CardFrameStyle", menuName = "Mashed!/Card Frame Style")]
    public sealed class CardFrameStyle : ScriptableObject
    {
        [Serializable]
        public sealed class Level
        {
            public Sprite frame;
            [Tooltip("For the frame, e.g. the one with the moving sheen. Empty: plain.")]
            public Material material;
            [Tooltip("Lies below the frame and shows through its setting, in the colour of the rarity. Optional.")]
            public Sprite gem;
            [Tooltip("Height above the middle of the card, in its own units: a card is 150 x 210.")]
            public float gemHeight = -108;
            [Min(0)] public float gemSize = 24;
            [Tooltip("How far the rails stand out on each side. Neighbours make this much room.")]
            [Min(0)] public float outset = 8;
        }

        [Tooltip("How far the pictures reach beyond the card on each side, their empty edge included.")]
        [SerializeField] Vector2 margin = new Vector2(25, 27);
        [Tooltip("The gem shows the rarity colour mixed with this much white, so that dark ones still shine.")]
        [SerializeField, Range(0, 1)] float gemLight = 0.2f;
        [SerializeField] List<Level> levels = new List<Level>();

        public Vector2 Margin => margin;
        public float GemLight => gemLight;

        /// <summary>Null for a card without upgrades. Above the last entry the last one is used.</summary>
        public Level Of(int elite) => elite <= 0 || levels.Count == 0 ? null : levels[Mathf.Min(elite, levels.Count) - 1];
    }
}
