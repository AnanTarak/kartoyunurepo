using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;

namespace PatatesJoe.UI
{
    public static partial class TurkishText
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
            return effects.Count == 0 ? "Henüz etkisi yok." : string.Join(", ", effects.Select(e => Describe(e, tier.ShieldsAtOnce)));
        }

        static string Describe(SynergyGroupSO.Effect effect, bool shieldsAtOnce) =>
            (effect.scope == SynergyScope.AllAllies ? "Tüm takım: " : "Üyeler: ") + Gain(effect, shieldsAtOnce);

        static string Gain(SynergyGroupSO.Effect effect, bool shieldsAtOnce)
        {
            switch (effect.type)
            {
                case SynergyEffectType.BonusAttack: return $"+{effect.amount} saldırı";
                case SynergyEffectType.BonusAttackPercent: return $"+%{effect.amount} saldırı";
                case SynergyEffectType.BonusMaxHp: return $"+{effect.amount} can";
                case SynergyEffectType.ShieldOnTurnStart when shieldsAtOnce: return Loc.T("synergy.shield_at_once", effect.amount);
                case SynergyEffectType.ShieldOnTurnStart: return $"her tur başında {effect.amount} kalkan";
                case SynergyEffectType.HealOnTurnStart: return $"her tur başında {effect.amount} can yeniler";
                default: return effect.type.ToString();
            }
        }

        public static string Describe(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Rare: return "Nadir";
                case Rarity.VeryRare: return "Çok nadir";
                case Rarity.Legendary: return "Efsanevi";
                default: return "Sıradan";
            }
        }

        public const string PotOnly = "Sadece saksıdan çıkar";

        /// <summary>1.250</summary>
        public static string Number(int value) => value.ToString("N0", Culture);

        public static string Medals(int medals) => Number(medals) + " madalya";

        /// <summary>The way to a card the player does not own.</summary>
        public static string HowToGet(CardData card, ShopRules shop) =>
            shop.SourceOf(card) == UnlockSource.PotOnly ? PotOnly : "Mağazada " + Medals(shop.PriceOf(card));

        /// <summary>
        /// Written from the values the rules use, so it stays true when a card is tuned. The rules only know the id of the
        /// group a full moon helps; whoever has the card gives its <see cref="PotatoCardData.MoonGroup"/> for the name.
        /// </summary>
        public static string Describe(PassiveSpec passive, SynergyGroupSO moonGroup = null)
        {
            switch (passive.Type)
            {
                case PassiveType.None: return "Pasifi yok.";
                case PassiveType.ReviveLightningChance: return Revival(passive);
                case PassiveType.BoardWipeSelfDamage when passive.SelfDamageShare > 0: return WithShare("passive.board_wipe_share", passive.SelfDamageShare);
                case PassiveType.BoardWipeSelfDamage: return $"Oynanınca rakibin bütün birimlerini öldürür, kendi oyuncusuna {passive.SelfDamage} hasar verir.";
                case PassiveType.InterceptProjectile: return $"Rakibin fırlattığı her mermiyi {Percent(passive.InterceptChance)} ihtimalle havada vurur.";
                case PassiveType.MindControlOnKill: return "Saldırırken ya da karşılık verirken öldürdüğü birim, boş slotun varsa senin tarafına geçer.";
                case PassiveType.GuardPlayer: return "Sahadayken oyuncusuna doğrudan saldırılamaz.";
                case PassiveType.ExplodeAlliesOnDeath: return (passive.AttackSplash > 0 ? $"Bir birime saldırınca onun iki komşusuna da hasar verir: temel saldırısının {Percent(passive.AttackSplash)} kadarı. " : "")
                    + $"Ölünce solundaki ve sağındaki dostlarına {passive.ExplosionDamage} hasar verir.";
                case PassiveType.Dodge: return $"Bir birim ya da büyü ona vururken {Percent(passive.DodgeChance)} ihtimalle duman içinde kaybolur ve o vuruştan hiçbir şey almaz.";
                case PassiveType.FullMoon: return FullMoon(passive, moonGroup);
                case PassiveType.ShieldAlliesOnTurnStart: return Loc.T("passive.ally_shield", passive.AllyShield);
                case PassiveType.Lifesteal: return WithShare("passive.lifesteal", passive.LifestealShare);
                default: return passive.Type.ToString();
            }
        }

        static string Revival(PassiveSpec passive)
        {
            var parts = new List<string> { $"Mezarlıktayken, boş slotun varsa her tur başında {Percent(passive.ReviveChance)} ihtimalle yıldırımla dirilir." };
            if (passive.ReviveMultiplier > 1) parts.Add($"Arka arkaya her dirilişte temel saldırısı ve canı yeniden {Times(passive.ReviveMultiplier)} katına çıkar.");
            if (passive.RevivesReady) parts.Add("Dirildiği tur saldırabilir.");
            return string.Join(" ", parts);
        }

        static string FullMoon(PassiveSpec passive, SynergyGroupSO group)
        {
            string allies = passive.MoonGroup == null ? "" : $" {(group != null ? group.DisplayName + " " : "")}sinerjisindeki dostlarınınki {Times(passive.MoonAllies)} katına.";
            return $"Sahada {passive.MoonTurns} tur hayatta kalınca dolunay çıkar. Temel saldırısı ve canı {Times(passive.MoonSelf)} katına çıkar"
                + (allies == "" ? "." : "," + allies) + " Kurt gidince dolunay da gider.";
        }

        /// <summary>1,5</summary>
        static string Times(double factor) => factor.ToString("0.##", Culture);

        /// <summary>{0} is the percentage, {1} the ending it takes in Turkish: %35'i, %40'ı.</summary>
        static string WithShare(string key, double share)
        {
            int percent = (int)System.Math.Round(share * 100);
            // The ending belongs to the Turkish number, so it is one value with it and not one of its own in the table.
            return Loc.T(key, Loc.Language == Loc.FallbackLanguage ? percent + "%" : $"%{percent}'{Ending(percent)}");
        }

        /// <summary>Follows the last word of the number when it is read aloud: otuz beş'i, kırk'ı, elli'si.</summary>
        static string Ending(int number)
        {
            if (number != 0 && number % 100 == 0) return "ü"; // yüz
            return number % 10 != 0 || number == 0
                ? new[] { "ı", "i", "si", "ü", "ü", "i", "sı", "si", "i", "u" }[number % 10]
                : new[] { "", "u", "si", "u", "ı", "si", "ı", "i", "i", "ı" }[number / 10 % 10];
        }

        static string Percent(double chance) => "%" + System.Math.Round(chance * 100);

        /// <summary>What a spell does, in numbers.</summary>
        public static string Describe(SpellDefinition spell)
        {
            var parts = new List<string>();
            if (spell.Type == CardType.ProjectileSpell)
            {
                parts.Add($"Bir düşman birime {spell.Amount} hasar verir.");
                if (spell.SplashDamage > 0) parts.Add($"İki komşusuna {spell.SplashDamage} hasar verir.");
                if (spell.BurnDamage > 0 && spell.BurnTurns > 0) parts.Add($"Vurduklarını {spell.BurnTurns} tur yakar: her tur {spell.BurnDamage} hasar.");
                parts.Add("Havada vurulabilir.");
                return string.Join(" ", parts);
            }
            switch (spell.Effect)
            {
                case SpellEffect.HealUnit: return $"Bir birimine {spell.Amount} can verir.";
                case SpellEffect.HealPlayer: return $"Oyuncu Canı'nı {spell.Amount} artırır.";
                case SpellEffect.BuffAttack: return $"Bir biriminin saldırısını {spell.Amount} artırır.";
                case SpellEffect.ShieldUnit: return $"Bir birimine {spell.Amount} kalkan verir. Hasarı önce kalkan alır.";
                case SpellEffect.PoisonArea:
                    parts.Add($"Bir düşman birime ve iki komşusuna {spell.Amount} hasar verir.");
                    if (spell.PoisonDamage > 0 && spell.PoisonTurns > 0) parts.Add($"Sonra {spell.PoisonTurns} tur zehirler: her tur {spell.PoisonDamage} hasar.");
                    parts.Add("Havada vurulamaz.");
                    return string.Join(" ", parts);
                default: return spell.Effect.ToString();
            }
        }

        public static string Describe(CommandResult result)
        {
            switch (result)
            {
                case CommandResult.PlayerGuarded: return "Önce Canlı Kalkan'ı geçmelisin!";
                case CommandResult.AttackerExhausted: return "Bu birim bu tur saldıramaz.";
                case CommandResult.InvalidSlot: return "Bu slot dolu.";
                case CommandResult.InvalidTarget: return "Geçersiz hedef.";
                case CommandResult.NotYourTurn: return "Sıra sende değil.";
                default: return "Bu hamle yapılamaz.";
            }
        }
    }
}
