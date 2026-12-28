using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>The assets with the odds, prices and starting cards. Created once; every value in them is yours to change.</summary>
    static class ProgressionAssets
    {
        const string Folder = "Assets/Cards/";
        static readonly string[] StarterSpells = { "ketcap_roketi", "sifali_kompost" };
        /// <summary>One of each rarity above common: the creatures of the night, and the wizard.</summary>
        static readonly string[] PotExclusives = { "buyucu", "vampir", "kurt_adam" };

        /// <summary>
        /// The first price of each card. The rarity sets the level, how often a deck with the card wins sets the rest. A card
        /// that is not in here starts with the price of its rarity.
        /// </summary>
        static readonly Dictionary<string, int> FirstPrices = new Dictionary<string, int>
        {
            ["palyaco"] = 50, ["asci"] = 55, ["korsan"] = 55, ["patates_joe"] = 55, ["boksor"] = 60, ["ciftci"] = 60, ["ninja"] = 65,
            ["sovalye"] = 90, ["kurt_adam"] = 95, ["frankenstein"] = 95, ["zombi"] = 95, ["cyborg"] = 95,
            ["viking"] = 100, ["dinozor"] = 100, ["magara_adami"] = 100, ["kovboy"] = 110,
            ["vampir"] = 140, ["astronot"] = 145, ["keskin_nisanci"] = 150, ["canli_kalkan"] = 160,
            ["canli_bomba"] = 170, ["sevimli"] = 200, ["buyucu"] = 220, ["fritoz"] = 230,
            ["ketcap_roketi"] = 40, ["sifali_kompost"] = 40, ["gubre_takviyesi"] = 65, ["koruma_kalkani"] = 65, ["tuz_firtinasi"] = 70,
            ["toprak_ana"] = 90, ["zehir_sisesi"] = 130, ["alev_topu"] = 170
        };

        internal static ProgressionRules Rules()
        {
            var rules = AssetWriter.GetOrCreate(Folder + "_Ilerleme.asset", ScriptableObject.CreateInstance<ProgressionRules>);
            AssetWriter.Set(rules, ("collection", CardCollectionUpdater.Refresh()), ("unlocks", Unlocks()),
                ("pots", AssetWriter.GetOrCreate(Folder + "_Saksi.asset", ScriptableObject.CreateInstance<PotRules>)), ("shop", Shop()));
            return rules;
        }

        static UnlockRules Unlocks()
        {
            var rules = AssetWriter.GetOrCreate(Folder + "_KilitKurallari.asset", ScriptableObject.CreateInstance<UnlockRules>);
            if (new SerializedObject(rules).FindProperty("openAtStart").arraySize > 0) return rules;
            AssetWriter.Set(rules, ("openAtStart", StarterSpells.Select(CardCollectionUpdater.Refresh().Spell).Where(s => s != null).ToArray()));
            return rules;
        }

        /// <summary>One line per card of the collection. Lines that exist are left alone.</summary>
        static ShopRules Shop()
        {
            var rules = AssetWriter.GetOrCreate(Folder + "_Magaza.asset", ScriptableObject.CreateInstance<ShopRules>);
            var serialized = new SerializedObject(rules);
            var cards = serialized.FindProperty("cards");
            var listed = Enumerable.Range(0, cards.arraySize).Select(i => cards.GetArrayElementAtIndex(i).FindPropertyRelative("card").objectReferenceValue).ToList();
            foreach (var card in CardCollectionUpdater.Refresh().InOrder().Where(c => !listed.Contains(c)))
            {
                int price = FirstPrices.TryGetValue(card.Id, out int first) ? first : rules.PriceOf(card);
                var entry = cards.GetArrayElementAtIndex(cards.arraySize++);
                entry.FindPropertyRelative("card").objectReferenceValue = card;
                entry.FindPropertyRelative("price").intValue = price;
                entry.FindPropertyRelative("source").intValue = (int)(PotExclusives.Contains(card.Id) ? UnlockSource.PotOnly : UnlockSource.ShopOrPot);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rules;
        }
    }
}
