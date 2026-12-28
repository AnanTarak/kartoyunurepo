using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Data;

namespace PatatesJoe.UI
{
    // Copies, upgrades and account levels.
    public static partial class TurkishText
    {
        /// <summary>2 / 3</summary>
        public static string Copies(int owned, int needed) => $"{owned} / {needed}";

        /// <summary>Why a card cannot be upgraded, or what the upgrade brings.</summary>
        public static string Describe(UpgradeResult result, int missing, int xp)
        {
            switch (result)
            {
                case UpgradeResult.NotEnoughCopies: return $"{missing} kopya daha gerekli  (+{Number(xp)} XP)";
                case UpgradeResult.Highest: return "Bütün yükseltmeleri tamam.";
                case UpgradeResult.NotOwned: return "Bu patates henüz sende değil.";
                default: return $"+{Number(xp)} XP kazandırır";
            }
        }

        /// <summary>+150 XP, or "Seviye 2!" with the reward when it was enough for a new level.</summary>
        public static string Describe(XpGain gain, int level)
        {
            string xp = $"+{Number(gain.Xp)} XP";
            if (gain.LevelsGained == 0) return xp;
            var rewards = new List<string>();
            if (gain.Medals > 0) rewards.Add(Medals(gain.Medals));
            if (gain.Pots > 0) rewards.Add(gain.Pots + " saksı");
            return $"{xp}. Seviye {level}!" + (rewards.Any() ? " +" + string.Join(", ", rewards) : "");
        }
    }
}
