using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Gives the ninja and the werewolf their passives and the rarity that goes with them. Only a card that has no passive
    /// yet is changed, so whatever is edited by hand afterwards stays. No other field and no other card is touched.
    /// </summary>
    static class PassiveUpdate
    {
        public static void Run()
        {
            Give("ninja", PassiveType.Dodge, Rarity.VeryRare);
            Give("kurt_adam", PassiveType.FullMoon, Rarity.Legendary);
        }

        static void Give(string id, PassiveType passive, Rarity rarity)
        {
            var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset");
            if (card == null || card.PassiveType != PassiveType.None) return;
            AssetWriter.Set(card, ("passive.type", passive), ("rarity", rarity));
            AssetDatabase.SaveAssetIfDirty(card);
        }
    }
}
