using System.Collections.Generic;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Creates the first set of synergy groups and puts the units into them. The numbers are placeholders to be balanced
    /// in the Inspector: a group that exists is never written again, and a card that already lists a group is left alone.
    /// </summary>
    public static class SynergyAssets
    {
        const string Folder = "Assets/Cards/Synergies/";
        const string Icons = "Assets/Art/UI/Synergy/";

        sealed class Group
        {
            public string Id, Name, Description, Color;
            public string[] Members;
            /// <summary>Its turn start shield also comes the moment a tier is reached.</summary>
            public bool ShieldsAtOnce;
            /// <summary>One entry per tier. The first one needs two members, each further one a member more.</summary>
            public SynergyEffect[][] Tiers;
        }

        const int FirstThreshold = 2;

        static SynergyEffect[] Tier(params SynergyEffect[] effects) => effects;

        static SynergyEffect Members(SynergyEffectType type, int amount) => new SynergyEffect(type, amount);

        static SynergyEffect Everyone(SynergyEffectType type, int amount) => new SynergyEffect(type, amount, SynergyScope.AllAllies);

        static readonly Group[] Groups =
        {
            new Group
            {
                Id = "yaratiklar", Name = "Yaratıklar", Color = "7CCB4F",
                Description = "Gecenin çocukları. Her tur başında yaralarını kapatırlar.",
                Members = new[] { "vampir", "frankenstein", "kurt_adam", "zombi" },
                Tiers = new[]
                {
                    Tier(Members(SynergyEffectType.HealOnTurnStart, 25)),
                    Tier(Members(SynergyEffectType.HealOnTurnStart, 40), Members(SynergyEffectType.BonusAttack, 15)),
                    Tier(Members(SynergyEffectType.HealOnTurnStart, 60), Members(SynergyEffectType.BonusAttack, 40))
                }
            },
            new Group
            {
                Id = "mutfak", Name = "Mutfak", Color = "F59A2E",
                Description = "Karnı doyan ordu sağlam durur. Bütün dostların canı artar.",
                Members = new[] { "fritoz", "ciftci", "asci" },
                Tiers = new[]
                {
                    Tier(Everyone(SynergyEffectType.BonusMaxHp, 25)),
                    Tier(Everyone(SynergyEffectType.BonusMaxHp, 50))
                }
            },
            new Group
            {
                Id = "yakin_dovus", Name = "Yakın Dövüş", Color = "E8484A",
                Description = "Yumruk ve kılıç yan yana. Üyeler daha sert vurur.",
                Members = new[] { "ninja", "boksor" },
                Tiers = new[] { Tier(Members(SynergyEffectType.BonusAttack, 40)) }
            },
            new Group
            {
                Id = "futuristik", Name = "Fütüristik", Color = "35C4DC",
                Description = "Yarının teknolojisi. Üyelerin kalkanı her tur başında dolar.",
                Members = new[] { "astronot", "cyborg" }, ShieldsAtOnce = true,
                Tiers = new[] { Tier(Members(SynergyEffectType.ShieldOnTurnStart, 40)) }
            },
            new Group
            {
                Id = "nisancilar", Name = "Nişancılar", Color = "F4D941",
                Description = "Aynı hedefe bakan gözler. Üyelerin saldırısı yüzdeyle artar.",
                Members = new[] { "keskin_nisanci", "kovboy", "astronot" },
                Tiers = new[]
                {
                    Tier(Members(SynergyEffectType.BonusAttackPercent, 15)),
                    Tier(Members(SynergyEffectType.BonusAttackPercent, 30))
                }
            },
            new Group
            {
                Id = "eski_cag", Name = "Eski Çağ", Color = "C98E58",
                Description = "Tarihin en dayanıklı patatesleri. Üyelerin canı artar.",
                Members = new[] { "kovboy", "ninja", "korsan", "sovalye", "viking", "magara_adami", "dinozor" },
                Tiers = new[]
                {
                    Tier(Members(SynergyEffectType.BonusMaxHp, 25)),
                    Tier(Members(SynergyEffectType.BonusMaxHp, 50)),
                    Tier(Members(SynergyEffectType.BonusMaxHp, 80), Members(SynergyEffectType.BonusAttack, 20))
                }
            },
            new Group
            {
                Id = "buyulu", Name = "Büyülü", Color = "A97BF5",
                Description = "Biraz sihir, biraz sevimlilik. Her tur başında bütün dostlara küçük bir kalkan verir.",
                Members = new[] { "buyucu", "sevimli" },
                Tiers = new[] { Tier(Everyone(SynergyEffectType.ShieldOnTurnStart, 25)) }
            },
            new Group
            {
                Id = "ekstrem_ikili", Name = "Ekstrem İkili", Color = "FF7DB6",
                Description = "Biri patlar, biri dayanır. İkisi de güçlenir.",
                Members = new[] { "canli_bomba", "canli_kalkan" },
                Tiers = new[] { Tier(Members(SynergyEffectType.BonusMaxHp, 50), Members(SynergyEffectType.BonusAttack, 30)) }
            }
        };

        [MenuItem("Mashed!/8. Sinerji Gruplarını Bağla", priority = 8)]
        public static void Connect()
        {
            var groupsOf = new Dictionary<string, List<SynergyGroupSO>>();
            foreach (var group in Groups)
            {
                var asset = AssetWriter.GetOrCreate($"{Folder}{group.Id}.asset", () => Create(group));
                if (asset.Icon == null) AssetWriter.Set(asset, ("icon", Icon(group.Id)));
                foreach (string member in group.Members)
                {
                    if (!groupsOf.TryGetValue(member, out var list)) groupsOf[member] = list = new List<SynergyGroupSO>();
                    list.Add(asset);
                }
            }

            int linked = 0;
            var missing = new List<string>();
            foreach (var pair in groupsOf)
            {
                var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{pair.Key}.asset");
                if (card == null) missing.Add(pair.Key);
                else if (card.SynergyGroups.Count == 0)
                {
                    AssetWriter.Set(card, ("synergyGroups", pair.Value.ToArray()));
                    linked++;
                }
            }
            AssetDatabase.SaveAssets();
            if (missing.Count > 0) Debug.Log($"Mashed!: kartı olmayan sinerji üyeleri atlandı: {string.Join(", ", missing)}.");
            Debug.Log($"Mashed!: {Groups.Length} sinerji grubu hazır, {linked} karta bağlandı.");
        }

        static SynergyGroupSO Create(Group group)
        {
            var asset = ScriptableObject.CreateInstance<SynergyGroupSO>();
            var serialized = new SerializedObject(asset);
            serialized.FindProperty("id").stringValue = group.Id;
            serialized.FindProperty("displayName").stringValue = group.Name;
            serialized.FindProperty("description").stringValue = group.Description;
            ColorUtility.TryParseHtmlString("#" + group.Color, out var color);
            serialized.FindProperty("color").colorValue = color;

            serialized.FindProperty("shieldsAtOnce").boolValue = group.ShieldsAtOnce;
            var tiers = serialized.FindProperty("tiers");
            tiers.arraySize = group.Tiers.Length;
            for (int i = 0; i < group.Tiers.Length; i++)
            {
                var tier = tiers.GetArrayElementAtIndex(i);
                tier.FindPropertyRelative("requiredUnits").intValue = FirstThreshold + i;
                tier.FindPropertyRelative("description").stringValue = ""; // Written from the effects, so it follows the balancing.
                var effects = tier.FindPropertyRelative("effects");
                effects.arraySize = group.Tiers[i].Length;
                for (int e = 0; e < effects.arraySize; e++)
                {
                    var effect = effects.GetArrayElementAtIndex(e);
                    effect.FindPropertyRelative("type").intValue = (int)group.Tiers[i][e].Type;
                    effect.FindPropertyRelative("amount").intValue = group.Tiers[i][e].Amount;
                    effect.FindPropertyRelative("scope").intValue = (int)group.Tiers[i][e].Scope;
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        /// <summary>Null while there is no picture yet.</summary>
        static Sprite Icon(string id)
        {
            string path = $"{Icons}{id}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
