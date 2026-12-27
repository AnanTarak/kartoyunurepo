using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Why a slot, card or figure stands out. Later entries are stronger.</summary>
    public enum Highlight
    {
        None = 0,
        /// <summary>Could be chosen with the current selection.</summary>
        Available,
        /// <summary>The pointer rests on it.</summary>
        Hover,
        /// <summary>Clicked or held: the unit that is about to act.</summary>
        Selected,
        /// <summary>Would also be hit by the spell under the pointer.</summary>
        Splash,
        /// <summary>Main target of a helpful spell, or the slot a unit would land in.</summary>
        Friendly,
        /// <summary>Main target of an attack or a harmful spell.</summary>
        Target
    }

    /// <summary>One look per state, shared by the arena, the table and the hand. Differs in shape as well as colour.</summary>
    public static class HighlightStyle
    {
        public static Color ColorOf(Highlight highlight)
        {
            switch (highlight)
            {
                case Highlight.Available: return new Color(1f, 0.93f, 0.62f, 0.75f);
                case Highlight.Hover: return new Color(1f, 1f, 1f, 0.95f);
                case Highlight.Selected: return new Color(0.2f, 0.95f, 1f, 1f);
                case Highlight.Splash: return new Color(1f, 0.6f, 0.08f, 1f);
                case Highlight.Friendly: return new Color(0.45f, 1f, 0.35f, 1f);
                case Highlight.Target: return new Color(1f, 0.16f, 0.12f, 1f);
                default: return Color.clear;
            }
        }

        /// <summary>Outline width around figures, in thousandths of the screen height. Zero: no outline.</summary>
        public static float OutlineOf(Highlight highlight)
        {
            switch (highlight)
            {
                case Highlight.Hover: return 2.6f;
                case Highlight.Splash: return 3.4f;
                case Highlight.Selected:
                case Highlight.Friendly:
                case Highlight.Target: return 5f;
                default: return 0;
            }
        }

        /// <summary>How far a figure or card rises, in world units.</summary>
        public static float LiftOf(Highlight highlight)
        {
            switch (highlight)
            {
                case Highlight.Hover: return 0.12f;
                case Highlight.Selected: return 0.24f;
                default: return 0;
            }
        }

        /// <summary>Ring dashes: none for calm states, a few for "this one", many for "this one too".</summary>
        public static float DashesOf(Highlight highlight)
        {
            switch (highlight)
            {
                case Highlight.Selected: return 6;
                case Highlight.Target: return 4;
                case Highlight.Splash: return 14;
                default: return 0;
            }
        }

        public static bool IsStrong(Highlight highlight) => highlight >= Highlight.Selected;
    }
}
