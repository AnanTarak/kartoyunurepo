using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The second wave of cards: vampire, Frankenstein, werewolf, shield and poison, plus drawings and models for the ninja,
    /// the cook and the dung heap. A card is created once and then belongs to whoever edits it.
    /// </summary>
    public static class RosterUpdate
    {
        const string Units = "Assets/Cards/Units/", Spells = "Assets/Cards/Spells/";

        [MenuItem("Mashed!/9. Yeni Kadroyu Ekle", priority = 9)]
        public static void Run()
        {
            var newUnits = new[]
            {
                Unit("vampir", "Vampir Patates", Rarity.VeryRare, 200, 200, "Güneşte cipse döner.", PassiveType.Lifesteal),
                Unit("frankenstein", "Frankenstein Patates", Rarity.Rare, 200, 100, "Üç ayrı çuvaldan dikildi."),
                Unit("kurt_adam", "Kurt Adam Patates", Rarity.Legendary, 100, 200, "Dolunayda kabuğuna sığmaz.")
            };
            PassiveUpdate.Run();
            HandDrawnPotatoes.Illustrate(Spell("koruma_kalkani", "Koruma Kalkanı", Rarity.Rare, SpellEffect.ShieldUnit, 100,
                "Bir dost birime, canı dolu olsa da 100 kalkan."));
            HandDrawnPotatoes.Illustrate(Spell("zehir_sisesi", "Zehir Şişesi", Rarity.VeryRare, SpellEffect.PoisonArea, 50,
                "Hedefe ve iki yanına 50 hasar, 2 raunt 50 zehir. Vurulamaz.", ("poisonDamage", 50), ("poisonTurns", 2)));
            var dung = AssetDatabase.LoadAssetAtPath<SpellCardData>(Spells + "gubre_takviyesi.asset");
            if (dung != null) HandDrawnPotatoes.Illustrate(dung);

            bool armed = ArmAstronaut();
            HandDrawnPotatoes.DressUnits();
            if (armed) PhotographAstronaut(); // Now that its new parts have their final materials.
            WorldArt.Connect();
            foreach (string deck in new[] { "PlayerDeck", "OpponentDeck" }) Append(deck, newUnits);
            AssetDatabase.SaveAssets();
            // By itself the deck builder's list follows a moment later, which a run from the command line does not live to see.
            if (AssetDatabase.LoadAssetAtPath<CardCollection>(CardCollectionUpdater.Path) != null) CardCollectionUpdater.Refresh();
            Debug.Log("Mashed!: yeni birimler, büyüler ve çizimler hazır. Var olan kartların sayılarına dokunulmadı.");
        }

        static PotatoCardData Unit(string id, string displayName, Rarity rarity, int hp, int attack, string quote, PassiveType passive = PassiveType.None) =>
            AssetWriter.GetOrCreate($"{Units}{id}.asset", () =>
            {
                var card = ScriptableObject.CreateInstance<PotatoCardData>();
                AssetWriter.Set(card, ("id", id), ("displayName", displayName), ("rarity", rarity), ("description", quote),
                    ("maxHp", hp), ("attack", attack), ("passive.type", passive));
                return card;
            });

        static SpellCardData Spell(string id, string displayName, Rarity rarity, SpellEffect effect, int amount, string text,
            params (string, object)[] more) =>
            AssetWriter.GetOrCreate($"{Spells}{id}.asset", () =>
            {
                var card = ScriptableObject.CreateInstance<SpellCardData>();
                AssetWriter.Set(card, more.Concat(new (string, object)[]
                {
                    ("id", id), ("displayName", displayName), ("rarity", rarity), ("description", text), ("isProjectile", false),
                    ("effect", effect), ("amount", amount), ("cooldownTurns", 4)
                }).ToArray());
                return card;
            });

        /// <summary>He shoots plasma, so he carries something that can. True if he got it just now.</summary>
        static bool ArmAstronaut()
        {
            var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>(Units + "astronot.asset");
            if (card == null || !HandDrawnPotatoes.HasPlaceholderRig(card)) return false;
            var worn = card.Skin.accessories;
            if (worn.Length != 1 || worn[0].prefab != PotatoPrefabs.Accessory("SpaceHelmet").prefab) return false;
            SampleCardGenerator.SetAccessories(card, worn.Append(PotatoPrefabs.Accessory("LaserGun")).ToArray());
            return true;
        }

        static void PhotographAstronaut()
        {
            var skin = AssetDatabase.LoadAssetAtPath<PotatoCardData>(Units + "astronot.asset").Skin;
            PotatoPrefabs.RetakePortrait("astronot", "laser", () =>
            {
                var rig = Object.Instantiate(PotatoPrefabs.BaseRig);
                rig.ApplySkin(skin);
                return rig.gameObject;
            });
        }

        /// <summary>Adds what is missing, as long as the deck stays within the rules.</summary>
        static void Append(string deckName, PotatoCardData[] units)
        {
            var deck = SampleCardGenerator.LoadDeck(deckName);
            if (deck == null) return;
            var added = units.Except(deck.Units).Take(DeckRules.MaxUnits - deck.Units.Count).ToArray();
            if (added.Length > 0) AssetWriter.Set(deck, ("units", deck.Units.Concat(added).ToArray()));
        }
    }
}
