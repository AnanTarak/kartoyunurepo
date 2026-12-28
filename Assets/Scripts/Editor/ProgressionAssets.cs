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
        /// <summary>Never sold.</summary>
        static readonly string[] PotExclusives = { "keskin_nisanci", "buyucu", "fritoz", "kurt_adam" };

        internal static ProgressionRules Rules()
        {
            var rules = AssetWriter.GetOrCreate(Folder + "_Ilerleme.asset", ScriptableObject.CreateInstance<ProgressionRules>);
            AssetWriter.Set(rules, ("collection", CardCollectionUpdater.Refresh()), ("unlocks", Unlocks()),
                ("pots", AssetWriter.GetOrCreate(Folder + "_Saksi.asset", ScriptableObject.CreateInstance<PotRules>)), ("shop", Shop()),
                ("economy", EconomyBuilder.Config()), ("campaign", CampaignBuilder.Rules()));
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
                var entry = cards.GetArrayElementAtIndex(cards.arraySize++);
                entry.FindPropertyRelative("card").objectReferenceValue = card;
                entry.FindPropertyRelative("price").intValue = 0; // What its rarity costs.
                entry.FindPropertyRelative("source").intValue = (int)(PotExclusives.Contains(card.Id) ? UnlockSource.PotOnly : UnlockSource.ShopOrPot);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rules;
        }
    }
}
