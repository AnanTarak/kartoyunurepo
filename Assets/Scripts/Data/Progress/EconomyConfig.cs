using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// Experience, account levels, Nexus HP and card upgrades. Prices and medals per match are in <see cref="ShopRules"/>, the
    /// odds of the pots in <see cref="PotRules"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "Mashed!/Economy Config")]
    public sealed class EconomyConfig : ScriptableObject
    {
        [Serializable]
        public sealed class EliteStep
        {
            [Tooltip("Extra copies this upgrade uses up. The card itself is not one of them.")]
            [Min(1)] public int copies = 1;
            [Tooltip("Printed attack and HP times this once the card has this level.")]
            [Min(1)] public float statMultiplier = 1.5f;
            [Min(0)] public int xp = 150;
        }

        [Header("Card upgrades, first to last")]
        [SerializeField] List<EliteStep> eliteSteps = new List<EliteStep>
        {
            new EliteStep { copies = 1, statMultiplier = 1.5f, xp = 150 },
            new EliteStep { copies = 3, statMultiplier = 2, xp = 300 },
            new EliteStep { copies = 5, statMultiplier = 2.5f, xp = 600 }
        };
        [Header("Account level")]
        [Tooltip("XP from level 1 to 2, from 2 to 3 and so on. Each level starts at 0 again. The list also sets the highest level.")]
        [SerializeField] int[] xpToNext = { 500, 1500, 5000, 10000, 15000, 20000 };
        [SerializeField, Min(0)] int xpForWin = 100;
        [SerializeField, Min(0)] int xpForLoss = 30;
        [Header("Reward for a new level")]
        [SerializeField, Min(0)] int potsPerLevel = 1;
        [Tooltip("Times the level the player has just finished: 500 for level 1, 1000 for level 2...")]
        [SerializeField, Min(0)] int medalsPerLevel = 500;
        [Header("The player's Nexus")]
        [SerializeField, Min(1)] int startNexusHp = 2000;
        [SerializeField, Min(0)] int nexusHpPerLevel = 500;
        [SerializeField, Min(1)] int mostNexusHp = 5000;

        public int MaxElite => eliteSteps.Count;
        public int MaxLevel => xpToNext.Length + 1;
        public int PotsPerLevel => potsPerLevel;

        /// <summary>The step that leads from this many upgrades to the next. Null at the top.</summary>
        public EliteStep StepAfter(int elite) => elite < MaxElite ? eliteSteps[Mathf.Max(0, elite)] : null;
        public float StatMultiplier(int elite)
        {
            int reached = Mathf.Min(elite, MaxElite);
            return reached <= 0 ? 1 : eliteSteps[reached - 1].statMultiplier;
        }

        /// <summary>Extra copies that all upgrades still to come use up together.</summary>
        public int CopiesToTop(int elite) => eliteSteps.Skip(Mathf.Max(0, elite)).Sum(s => s.copies);

        /// <summary>XP this level asks for, at least 1. 0 at the highest level, which has no next one.</summary>
        public int XpToNext(int level) => level < MaxLevel ? Mathf.Max(1, xpToNext[Mathf.Max(1, level) - 1]) : 0;
        public int XpFor(bool won) => won ? xpForWin : xpForLoss;
        public int MedalsForLevel(int finished) => medalsPerLevel * finished;
        public int NexusHp(int level) => Mathf.Min(mostNexusHp, startNexusHp + nexusHpPerLevel * (Mathf.Max(1, level) - 1));

        /// <summary>What is wrong with the numbers in the Inspector, in the designer's language. The game copes with all of it.</summary>
        internal IEnumerable<string> Problems()
        {
            if (eliteSteps.Count == 0) yield return "Yükseltme listesi boş: hiçbir kart yükseltilemez ve hiçbir birimin kopyası çıkmaz.";
            for (int i = 0; i < eliteSteps.Count; i++)
            {
                if (eliteSteps[i].copies <= 0) yield return $"{i + 1}. yükseltme bedava: istediği kopya sayısı 0.";
                if (eliteSteps[i].statMultiplier <= StatMultiplier(i))
                    yield return $"{i + 1}. yükseltme kartı güçlendirmiyor: çarpanı bir önceki kademeden büyük değil.";
            }
            if (xpToNext.Length == 0) yield return "Hesap seviyesi listesi boş: oyuncu hep 1. seviyede kalır.";
            for (int i = 0; i < xpToNext.Length; i++)
                if (xpToNext[i] <= 0) yield return $"{i + 1}. seviyenin istediği XP 0. Oyun bunu 1 XP sayar.";
            if (xpForWin <= 0 && xpForLoss <= 0) yield return "Maçlar hiç XP vermiyor: kazanmanın da kaybetmenin de XP'si 0.";
            else if (xpForLoss > xpForWin) yield return "Kaybetmek kazanmaktan çok XP veriyor.";
            if (startNexusHp > mostNexusHp) yield return $"Başlangıç Nexus canı ({startNexusHp}) en yüksek candan ({mostNexusHp}) büyük: oyuncu {mostNexusHp} canla başlar.";
        }

        void OnValidate()
        {
            foreach (string problem in Problems()) Debug.LogWarning($"{name}: {problem}", this);
        }
    }
}
