using System.Collections.Generic;
using System.Globalization;
using PatatesJoe.Core;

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
