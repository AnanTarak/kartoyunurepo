using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>One colour per kind of number, the same on badges, forecasts and tooltips.</summary>
    static class StatColor
    {
        public static readonly Color Damage = new Color(1, 0.42f, 0.32f);
        public static readonly Color Heal = new Color(0.6f, 1, 0.45f);
        public static readonly Color Shield = new Color(0.45f, 0.79f, 1);

        /// <summary>Rich text in this colour.</summary>
        public static string Paint(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>{text}</color>";
    }
}
