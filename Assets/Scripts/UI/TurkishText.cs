using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;

namespace PatatesJoe.UI
{
    static class TurkishText
    {
        /// <summary>Uppercases i to İ and ı to I.</summary>
        public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>What is missing or too much, e.g. "2 birim eksik". Empty for a valid deck.</summary>
        public static string Describe(DeckCheck check)
        {
            var parts = new List<string>();
            Add(check.MissingUnits, "birim eksik");
            Add(check.ExtraUnits, "birim fazla");
            Add(check.MissingSpells, "büyü eksik");
            Add(check.ExtraSpells, "büyü fazla");
            return string.Join(", ", parts);

            void Add(int count, string text)
            {
                if (count > 0) parts.Add(count + " " + text);
            }
        }

        /// <summary>The designer's words for a synergy tier, or a sentence made from its effects.</summary>
        public static string Describe(SynergyGroupSO.Tier tier)
        {
            if (!string.IsNullOrWhiteSpace(tier.description)) return tier.description;
            var effects = tier.effects.Where(e => e.type != SynergyEffectType.None).ToList();
            return effects.Count == 0 ? "Henüz etkisi yok." : string.Join(", ", effects.Select(Describe));
        }

        static string Describe(SynergyGroupSO.Effect effect) =>
            (effect.scope == SynergyScope.AllAllies ? "Tüm takım: " : "Üyeler: ") + Gain(effect);

        static string Gain(SynergyGroupSO.Effect effect)
        {
            switch (effect.type)
            {
                case SynergyEffectType.BonusAttack: return $"+{effect.amount} saldırı";
                case SynergyEffectType.BonusAttackPercent: return $"+%{effect.amount} saldırı";
                case SynergyEffectType.BonusMaxHp: return $"+{effect.amount} can";
                case SynergyEffectType.ShieldOnTurnStart: return $"her tur başında {effect.amount} kalkan";
                case SynergyEffectType.HealOnTurnStart: return $"her tur başında {effect.amount} can yeniler";
                default: return effect.type.ToString();
            }
        }

        public static string Describe(CommandResult result)
        {
            switch (result)
            {
                case CommandResult.NexusGuarded: return "Önce Canlı Kalkan'ı geçmelisin!";
                case CommandResult.AttackerExhausted: return "Bu birim bu tur saldıramaz.";
                case CommandResult.InvalidSlot: return "Bu slot dolu.";
                case CommandResult.InvalidTarget: return "Geçersiz hedef.";
                case CommandResult.NotYourTurn: return "Sıra sende değil.";
                default: return "Bu hamle yapılamaz.";
            }
        }
    }
}
