using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Creates 20 unit cards, 6 spell cards and two decks with placeholder numbers and models.
    /// Existing assets are left as they are.
    /// </summary>
    public static class SampleCardGenerator
    {
        const string Root = "Assets/Cards/";

        static readonly PassiveData NoPassive = new PassiveData { type = PassiveType.None };

        [MenuItem("Mashed!/1. Örnek Kartları Üret", priority = 1)]
        public static void Generate()
        {
            var units = CreateUnits();
            var spells = CreateSpells();
            // Twelve units each: a few signature potatoes on both sides, the rest split between them.
            CreateDeck("PlayerDeck", units, spells,
                "patates_joe", "sovalye", "buyucu", "canli_kalkan", "keskin_nisanci", "cyborg",
                "palyaco", "magara_adami", "fritoz", "canli_bomba", "sevimli", "ninja");
            CreateDeck("OpponentDeck", units, spells,
                "zombi", "korsan", "canli_kalkan", "keskin_nisanci", "canli_bomba", "viking",
                "asci", "astronot", "boksor", "ciftci", "kovboy", "sevimli");
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: {units.Count} birim ve {spells.Count} büyü kartı hazır ({Root}).");
        }

        public static DeckData LoadDeck(string name) =>
            AssetDatabase.LoadAssetAtPath<DeckData>($"{Root}Decks/{name}.asset");

        static List<PotatoCardData> CreateUnits()
        {
            const Rarity common = Rarity.Common, rare = Rarity.Rare, veryRare = Rarity.VeryRare, legendary = Rarity.Legendary;
            var cards = new List<PotatoCardData>();

            // The six units with passives.
            Unit("buyucu", "Büyücü Patates", legendary, 5, 2, "D9A860",
                "Ölünce tur başında yıldırımla dirilebilir.",
                new PassiveData { type = PassiveType.ReviveLightningChance, reviveChance = 0.35f }, "WizardHat", "Staff");
            Unit("fritoz", "Fritöz", legendary, 4, 1, "F2C230",
                "Nexus'unun canından yer, rakip tahtayı siler.",
                new PassiveData { type = PassiveType.BoardWipeSelfDamage, selfDamageShare = 0.35f }, "Fryer");
            Unit("keskin_nisanci", "Keskin Nişancı", veryRare, 3, 3, "D9A860",
                "Rakip mermileri havada vurur.",
                new PassiveData { type = PassiveType.InterceptProjectile }, "BrimHat", "Rifle");
            Unit("sevimli", "Sevimli Patates", legendary, 3, 3, "F0B8A0",
                "Öldürdüğü kart senin tarafına geçer.",
                new PassiveData { type = PassiveType.MindControlOnKill }, "Bow");
            Unit("canli_kalkan", "Canlı Kalkan", rare, 7, 1, "B08A50",
                "Sahadayken Nexus'a saldırılamaz.",
                new PassiveData { type = PassiveType.GuardNexus }, "FullArmor", "Shield");
            Unit("canli_bomba", "Canlı Bomba Patates", rare, 3, 2, "C98B45",
                "Ölünce yanındaki dostlarına 3 hasar verir.",
                new PassiveData { type = PassiveType.ExplodeAlliesOnDeath, explosionDamage = 3 }, "Dynamite", "Fuse");

            // Plain fighters.
            Unit("patates_joe", "Patates Joe", common, 4, 3, "D9A860", "Asıl patates.", NoPassive);
            Unit("sovalye", "Şövalye Patates", rare, 3, 4, "D9A860", "Mızrağı keskindir.", NoPassive, "Helmet", "Spear");
            Unit("cyborg", "Cyborg Patates", rare, 4, 3, "C2A477", "Yarı patates, yarı makine.", NoPassive, "RobotEye");
            Unit("palyaco", "Palyaço Patates", common, 2, 1, "F3E6D8", "Kimse gülmüyor.", NoPassive, "ClownKit");
            Unit("magara_adami", "Mağara Adamı", rare, 3, 4, "B9803F", "Önce vurur, sonra düşünür.", NoPassive, "Hair", "Club");
            Unit("zombi", "Zombi Patates", common, 5, 4, "8FA35A", "Biraz filizlenmiş.", NoPassive, "Bandana");
            Unit("korsan", "Korsan Patates", common, 3, 2, "D49A45", "Hazine toprağın altında.", NoPassive, "Bandana", "EyePatch");
            Unit("viking", "Viking Patates", rare, 5, 3, "D9A860", "Kuzeyin yumrusu.", NoPassive, "Horns", "Club");
            Unit("ninja", "Ninja Patates", veryRare, 2, 5, "D9A860", "Görmeden soyulursun.",
                new PassiveData { type = PassiveType.Dodge }, "NinjaMask");
            Unit("asci", "Aşçı Patates", common, 4, 2, "E2B873", "Kendi türünü pişirmez.", NoPassive, "ChefHat");
            Unit("astronot", "Astronot Patates", veryRare, 6, 3, "D9A860", "Mars'ta yetişti.",
                new PassiveData { type = PassiveType.ShieldAlliesOnTurnStart }, "SpaceHelmet");
            Unit("boksor", "Boksör Patates", rare, 4, 4, "C98B45", "Ezilmeye alışık.", NoPassive, "Gloves");
            Unit("ciftci", "Çiftçi Patates", common, 3, 3, "C79A58", "Toprağı bilir.", NoPassive, "BrimHat", "Staff");
            Unit("kovboy", "Kovboy Patates", common, 3, 3, "E0AC62", "Bu tarla ikimize dar.", NoPassive, "BrimHat", "Bandana");
            return cards;

            void Unit(string id, string displayName, Rarity rarity, int hp, int attack, string bodyColor,
                string description, PassiveData passive, params string[] accessories)
            {
                cards.Add(AssetWriter.GetOrCreate($"{Root}Units/{id}.asset", () =>
                {
                    var skin = new PotatoSkin
                    {
                        baseRig = PotatoPrefabs.BaseRig.gameObject,
                        bodyMaterial = PlaceholderArt.Solid(PotatoPrefabs.Hex(bodyColor)),
                        accessories = accessories.Select(PotatoPrefabs.Accessory).ToArray()
                    };
                    var card = ScriptableObject.CreateInstance<PotatoCardData>();
                    SetIdentity(card, id, displayName, rarity, description, PotatoPrefabs.Portrait(id, () =>
                    {
                        var rig = Object.Instantiate(PotatoPrefabs.BaseRig);
                        rig.ApplySkin(skin);
                        return rig.gameObject;
                    }));
                    AssetWriter.Set(card, ("maxHp", hp), ("attack", attack),
                        ("passive.type", passive.type), ("passive.reviveChance", passive.reviveChance),
                        ("passive.selfDamage", passive.selfDamage), ("passive.selfDamageShare", passive.selfDamageShare), ("passive.explosionDamage", passive.explosionDamage),
                        ("skin.baseRig", skin.baseRig), ("skin.bodyMaterial", skin.bodyMaterial));
                    SetAccessories(card, skin.accessories);
                    return card;
                }));
            }
        }

        internal static void SetAccessories(PotatoCardData card, PotatoSkin.Accessory[] accessories)
        {
            var serialized = new SerializedObject(card);
            var list = serialized.FindProperty("skin.accessories");
            list.arraySize = accessories.Length;
            for (int i = 0; i < accessories.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue = accessories[i].prefab;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("boneName").stringValue = accessories[i].boneName;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static List<SpellCardData> CreateSpells()
        {
            return new List<SpellCardData>
            {
                Projectile("alev_topu", "Alev Topu", Rarity.VeryRare, 3, 6, 2, 1, 2, "FF7A1A",
                    "6 hasar, komşulara 2. Vurulanlar 2 tur yanar."),
                Projectile("ketcap_roketi", "Ketçap Roketi", Rarity.Common, 2, 3, 0, 0, 0, "C9281E",
                    "Bir rakip birime 3 hasar."),
                Projectile("tuz_firtinasi", "Tuz Fırtınası", Rarity.Rare, 3, 2, 2, 0, 0, "F4F1EA",
                    "Hedefe ve komşularına 2 hasar."),
                Spell("sifali_kompost", "Şifalı Kompost", Rarity.Common, 2, SpellEffect.HealUnit, 3, "6FA84A",
                    "Bir dost birimi 3 iyileştirir."),
                Spell("toprak_ana", "Toprak Ana", Rarity.Rare, 4, SpellEffect.HealNexus, 5, "7A5230",
                    "Canını 5 artırır."),
                Spell("gubre_takviyesi", "Gübre Takviyesi", Rarity.Rare, 3, SpellEffect.BuffAttack, 2, "E3B23C",
                    "Bir dost birime +2 saldırı.")
            };
        }

        static SpellCardData Projectile(string id, string displayName, Rarity rarity, int cooldown, int damage,
            int splash, int burnDamage, int burnTurns, string color, string description) =>
            AssetWriter.GetOrCreate($"{Root}Spells/{id}.asset", () =>
            {
                var prefab = AssetWriter.GetOrCreatePrefab($"Assets/Prefabs/Projectiles/{id}.prefab", () => Orb(color, 0.5f));
                var card = NewSpell(id, displayName, rarity, cooldown, damage, color, description);
                AssetWriter.Set(card, ("isProjectile", true), ("splashDamage", splash),
                    ("burnDamage", burnDamage), ("burnTurns", burnTurns), ("projectilePrefab", prefab));
                return card;
            });

        static SpellCardData Spell(string id, string displayName, Rarity rarity, int cooldown, SpellEffect effect,
            int amount, string color, string description) =>
            AssetWriter.GetOrCreate($"{Root}Spells/{id}.asset", () =>
            {
                var card = NewSpell(id, displayName, rarity, cooldown, amount, color, description);
                AssetWriter.Set(card, ("isProjectile", false), ("effect", effect));
                return card;
            });

        static SpellCardData NewSpell(string id, string displayName, Rarity rarity, int cooldown, int amount,
            string color, string description)
        {
            var card = ScriptableObject.CreateInstance<SpellCardData>();
            SetIdentity(card, id, displayName, rarity, description, PotatoPrefabs.Portrait(id, () =>
            {
                var orb = new GameObject("Portrait");
                Orb(color, 1).transform.SetParent(orb.transform, false);
                orb.transform.GetChild(0).localPosition = Vector3.up * 0.75f;
                return orb;
            }));
            AssetWriter.Set(card, ("cooldownTurns", cooldown), ("amount", amount));
            return card;
        }

        static GameObject Orb(string color, float size)
        {
            var root = new GameObject("Orb");
            var material = PlaceholderArt.Solid(PotatoPrefabs.Hex(color));
            PlaceholderArt.Shape(root.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * size, material);
            for (int i = 0; i < 3; i++)
                PlaceholderArt.Shape(root.transform, PrimitiveType.Cube, Vector3.zero, Vector3.one * (size * 0.68f),
                    material, new Vector3(i * 30, i * 45, i * 60));
            return root;
        }

        static void SetIdentity(CardData card, string id, string displayName, Rarity rarity, string description, Sprite artwork) =>
            AssetWriter.Set(card, ("id", id), ("displayName", displayName), ("rarity", rarity),
                ("description", description), ("artwork", artwork));

        static void CreateDeck(string name, List<PotatoCardData> units, List<SpellCardData> spells, params string[] unitIds) =>
            AssetWriter.GetOrCreate($"{Root}Decks/{name}.asset", () =>
            {
                var deck = ScriptableObject.CreateInstance<DeckData>();
                AssetWriter.Set(deck,
                    ("units", unitIds.Select(id => units.Single(u => u.Id == id)).ToArray()),
                    ("spells", spells.ToArray()));
                return deck;
            });
    }
}
