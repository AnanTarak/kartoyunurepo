using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The 20 chapters, and the kinds of rival they use: five that get better, and one for each boss. Written once: afterwards
    /// every value in Assets/Cards/_Macera.asset and Assets/Cards/Macera is yours to change. CampaignTests prints how hard each
    /// chapter is. The menu brings an asset from before the bosses to this version, once.
    /// </summary>
    static class CampaignChapters
    {
        const string Path = "Assets/Cards/_Macera.asset", Folder = "Assets/Cards/Macera/";

        sealed class Rival
        {
            public string Name;
            /// <summary>Common, rare, very rare, legendary.</summary>
            public float[] Weights;
            public Vector2Int Units, Spells;
            public float Synergy;
        }

        static readonly Rival[] Rivals =
        {
            new Rival { Name = "1_Acemi", Weights = new[] { 80f, 20, 0, 0 }, Units = new Vector2Int(8, 9), Spells = new Vector2Int(0, 0), Synergy = 1 },
            new Rival { Name = "2_Cirak", Weights = new[] { 60f, 34, 6, 0 }, Units = new Vector2Int(8, 10), Spells = new Vector2Int(1, 2), Synergy = 1 },
            new Rival { Name = "3_Kalfa", Weights = new[] { 45f, 40, 13, 2 }, Units = new Vector2Int(9, 11), Spells = new Vector2Int(2, 3), Synergy = 1.5f },
            new Rival { Name = "4_Usta", Weights = new[] { 43f, 39, 15, 3 }, Units = new Vector2Int(9, 12), Spells = new Vector2Int(2, 3), Synergy = 2 },
            new Rival { Name = "5_Sef", Weights = new[] { 40f, 39, 16, 5 }, Units = new Vector2Int(10, 12), Spells = new Vector2Int(2, 3), Synergy = 2 },
            new Rival { Name = "Patron_05", Weights = new[] { 52f, 37, 10, 1 }, Units = new Vector2Int(9, 10), Spells = new Vector2Int(1, 3), Synergy = 1.5f },
            new Rival { Name = "Patron_10", Weights = new[] { 41f, 39, 14, 6 }, Units = new Vector2Int(9, 11), Spells = new Vector2Int(2, 3), Synergy = 1.5f },
            new Rival { Name = "Patron_15", Weights = new[] { 36f, 40, 17, 7 }, Units = new Vector2Int(10, 12), Spells = new Vector2Int(2, 4), Synergy = 2 },
            new Rival { Name = "Patron_20", Weights = new[] { 35f, 40, 17, 8 }, Units = new Vector2Int(10, 12), Spells = new Vector2Int(3, 4), Synergy = 2 }
        };

        /// <summary>Every fifth chapter has a boss.</summary>
        const int BossEvery = 5;
        const string BossPrefix = "Patron_";

        /// <summary>Title, biome, kind of rival, its player HP and level, chance and height of upgrades, what the player reads.</summary>
        static readonly (string title, Biome biome, int rival, int hp, int level, float chance, int elite, string hint)[] Chapters =
        {
            ("Filiz Veren Patika", Biome.Forest, 0, 1000, 1, 0.08f, 1, "Tarladan yeni çıkmış, çoğu sıradan patatesler. Isınmak için birebir."),
            ("Mantar Başı Meyhanesi", Biome.Forest, 0, 1250, 1, 0.12f, 1, "Hancı hesabı ödemeyenleri maça çağırıyor. Büyüden hiç anlamaz."),
            ("Kabuk Soyan Haydutlar", Biome.Forest, 1, 1750, 1, 0.18f, 1, "Gürültücü ama acemi bir çete. Bıçaklarına dikkat."),
            ("Yumrulu Koru", Biome.Forest, 1, 1750, 1, 0.22f, 1, "Kökler seni izliyor. Rakibin cebinde büyü var, sakın belli etme."),
            ("Çürük Çuval Pususu", Biome.Forest, 5, 2000, 2, 0.3f, 1, "Çuvalın ağası burada: yükseltilmiş patatesler, büyüler ve kötü bir koku."),
            ("Yaşlı Meşenin Bodrumu", Biome.Forest, 1, 1750, 2, 0.29f, 1, "Karanlık, nemli, filizli. Nadir birimler ve bir iki büyü."),
            ("Tereyağlı Köprü", Biome.Bridge, 2, 1750, 2, 0.29f, 1, "Ayağın kayarsa dere sıcak. Rakibin büyü çantası da iyice doldu."),
            ("Geçiş Ücreti: Bir Cips", Biome.Bridge, 2, 2250, 2, 0.33f, 2, "Bekçi pazarlık etmez. Nadir patatesleri nöbette."),
            ("Köprü Altındaki Kumpir", Biome.Bridge, 2, 2500, 2, 0.4f, 2, "İri, tok ve huysuz. Büyülerini sakınmaz."),
            ("Halatı Kesen Rende", Biome.Bridge, 6, 2750, 3, 0.42f, 2, "Sinerjisi olan bir takım. Çok nadir bir yüz de çıkabilir."),
            ("Buharlı Vadi", Biome.Valley, 2, 2500, 3, 0.4f, 2, "Göz gözü görmüyor. Birimleri birbirini kolluyor."),
            ("Kızgın Yağ Deresi", Biome.Valley, 3, 2500, 3, 0.41f, 2, "Kenarda dur, sıçrıyor. Rakibin büyüsü bol."),
            ("Püre Bataklığı", Biome.Valley, 3, 2500, 3, 0.42f, 2, "Buraya sert giren yumuşak çıkar."),
            ("Sarımsaklı Sis", Biome.Valley, 3, 2500, 3, 0.43f, 2, "Vampirler bile uzak duruyor. Burnunu tut."),
            ("Cüce Aşçının Kazanı", Biome.Valley, 7, 2750, 4, 0.45f, 2, "Kazan kaynıyor, tarif gizli. Efsanevi bir malzeme eklenmiş olabilir."),
            ("Kızartma Yamacı", Biome.Heights, 3, 2500, 4, 0.43f, 2, "Tırmandıkça çıtırlaşıyorlar. Güçlü sinerjiler."),
            ("Donmuş Dilim Geçidi", Biome.Heights, 4, 2500, 4, 0.43f, 2, "Dondurucudan çıkma gaziler. Çözülmelerini bekleme."),
            ("Ejder Ocağı", Biome.Heights, 4, 2500, 5, 0.43f, 2, "Ocak hiç sönmez. Nadir ve ötesi patatesler."),
            ("Kayıp Soyacak Kulesi", Biome.Heights, 4, 2750, 5, 0.43f, 2, "Kuleye çıkan herkes kabuksuz döndü."),
            ("Sisin Eşiğindeki Kale", Biome.Heights, 8, 3000, 6, 0.45f, 2, "Bilinen dünyanın son masası. En iyi destenle gel.")
        };

        /// <summary>Fills the asset while it has no chapters.</summary>
        internal static CampaignRules Rules()
        {
            var rules = AssetWriter.GetOrCreate(Path, ScriptableObject.CreateInstance<CampaignRules>);
            if (rules.Chapters.Count > 0) return rules;

            Write(rules, (chapter, from) =>
            {
                chapter.FindPropertyRelative("title").stringValue = from.title;
                chapter.FindPropertyRelative("biome").intValue = (int)from.biome;
                chapter.FindPropertyRelative("hint").stringValue = from.hint;
            });
            return rules;
        }

        /// <summary>
        /// The asset of a project from before the bosses: player HP, level, upgrades, decks and bosses of this version. Titles and
        /// biomes stay, and so does every hint that is still true. Does nothing once a boss has a deck of his own.
        /// </summary>
        [MenuItem("Mashed!/22. Macera Zorluğunu ve Patronları Ekle", priority = 22)]
        public static void Retune()
        {
            var rules = Rules();
            if (rules.Chapters.Count != Chapters.Length || rules.Chapters.Any(c => c.rival != null && c.rival.name.StartsWith(BossPrefix))) return;
            foreach (var kind in Rivals) Fill(Asset(kind), kind);
            Write(rules, (chapter, from) =>
            {
                var hint = chapter.FindPropertyRelative("hint");
                if (NoLongerTrue.Contains(hint.stringValue)) hint.stringValue = from.hint;
            });
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Macera zorluğu ve patronlar hazır.");
        }

        static readonly string[] NoLongerTrue =
        {
            "Kökler seni izliyor. Rakibin destesi hâlâ sade.",
            "Çuvaldan nadir patatesler ve ilk büyüler çıkmaya başladı.",
            "Karanlık, nemli, filizli. Nadir birimler ve birkaç büyü.",
            "Ayağın kayarsa dere sıcak. Oyuncu Canı artık daha yüksek."
        };

        /// <summary>How strong the rival of each chapter is, and whatever else the caller wants to write.</summary>
        static void Write(CampaignRules rules, System.Action<SerializedProperty, (string title, Biome biome, string hint)> words)
        {
            var kinds = Rivals.Select(Asset).ToArray();
            var serialized = new SerializedObject(rules);
            var chapters = serialized.FindProperty("chapters");
            chapters.arraySize = Chapters.Length;
            for (int i = 0; i < Chapters.Length; i++)
            {
                var from = Chapters[i];
                var to = chapters.GetArrayElementAtIndex(i);
                words(to, (from.title, from.biome, from.hint));
                to.FindPropertyRelative("rival").objectReferenceValue = kinds[from.rival];
                to.FindPropertyRelative("rivalHp").intValue = from.hp;
                to.FindPropertyRelative("rivalLevel").intValue = from.level;
                to.FindPropertyRelative("eliteChance").floatValue = from.chance;
                to.FindPropertyRelative("highestElite").intValue = from.elite;
                to.FindPropertyRelative("boss").boolValue = (i + 1) % BossEvery == 0;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The player's deck does not count here: how strong a chapter is must not depend on what the player brings.</summary>
        static RivalDeckRules Asset(Rival rival) => AssetWriter.GetOrCreate($"{Folder}{rival.Name}.asset", () =>
        {
            var rules = ScriptableObject.CreateInstance<RivalDeckRules>();
            AssetWriter.Set(rules, ("collection", CardCollectionUpdater.Refresh()), ("playerInfluence", 0f));
            Fill(rules, rival);
            return rules;
        });

        static void Fill(RivalDeckRules rules, Rival rival)
        {
            AssetWriter.Set(rules, ("common", rival.Weights[0]), ("rare", rival.Weights[1]), ("veryRare", rival.Weights[2]), ("legendary", rival.Weights[3]), ("synergy", rival.Synergy));
            var sizes = new SerializedObject(rules);
            sizes.FindProperty("units").vector2IntValue = rival.Units;
            sizes.FindProperty("spells").vector2IntValue = rival.Spells;
            sizes.FindProperty("sizeDifference").vector2IntValue = new Vector2Int(-DeckRules.MaxUnits, DeckRules.MaxUnits);
            sizes.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
