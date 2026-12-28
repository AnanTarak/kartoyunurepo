using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The first version of the 20 chapters, and of the five kinds of rival they use. Written once: afterwards every value in
    /// Assets/Cards/_Macera.asset and Assets/Cards/Macera is yours to change. CampaignTests prints how hard each chapter is.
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
            new Rival { Name = "1_Acemi", Weights = new[] { 90f, 10, 0, 0 }, Units = new Vector2Int(8, 9), Spells = new Vector2Int(0, 0), Synergy = 1 },
            new Rival { Name = "2_Cirak", Weights = new[] { 70f, 30, 0, 0 }, Units = new Vector2Int(8, 10), Spells = new Vector2Int(0, 2), Synergy = 1 },
            new Rival { Name = "3_Kalfa", Weights = new[] { 50f, 40, 10, 0 }, Units = new Vector2Int(9, 11), Spells = new Vector2Int(1, 2), Synergy = 1.5f },
            new Rival { Name = "4_Usta", Weights = new[] { 42f, 40, 14, 4 }, Units = new Vector2Int(9, 12), Spells = new Vector2Int(1, 3), Synergy = 1.5f },
            new Rival { Name = "5_Sef", Weights = new[] { 32f, 40, 20, 8 }, Units = new Vector2Int(10, 12), Spells = new Vector2Int(2, 3), Synergy = 2 }
        };

        /// <summary>Title, biome, kind of rival, its Nexus HP and level, chance and height of upgrades, what the player reads.</summary>
        static readonly (string title, Biome biome, int rival, int hp, int level, float chance, int elite, string hint)[] Chapters =
        {
            ("Filiz Veren Patika", Biome.Forest, 0, 2000, 1, 0, 0, "Tarladan yeni çıkmış, çoğu sıradan patatesler. Isınmak için birebir."),
            ("Mantar Başı Meyhanesi", Biome.Forest, 0, 2000, 1, 0, 0, "Hancı hesabı ödemeyenleri maça çağırıyor. Büyüden hiç anlamaz."),
            ("Kabuk Soyan Haydutlar", Biome.Forest, 0, 2000, 1, 0, 0, "Gürültücü ama acemi bir çete. Bıçaklarına dikkat."),
            ("Yumrulu Koru", Biome.Forest, 0, 2000, 1, 0, 0, "Kökler seni izliyor. Rakibin destesi hâlâ sade."),
            ("Çürük Çuval Pususu", Biome.Forest, 1, 2000, 1, 0, 0, "Çuvaldan nadir patatesler ve ilk büyüler çıkmaya başladı."),
            ("Yaşlı Meşenin Bodrumu", Biome.Forest, 2, 2000, 2, 0, 0, "Karanlık, nemli, filizli. Nadir birimler ve birkaç büyü."),
            ("Tereyağlı Köprü", Biome.Bridge, 2, 2500, 2, 0, 0, "Ayağın kayarsa dere sıcak. Nexus'u artık daha sağlam."),
            ("Geçiş Ücreti: Bir Cips", Biome.Bridge, 2, 2500, 2, 0.05f, 1, "Bekçi pazarlık etmez. Nadir patatesleri nöbette."),
            ("Köprü Altındaki Kumpir", Biome.Bridge, 2, 2500, 2, 0.05f, 1, "İri, tok ve huysuz. Büyülerini sakınmaz."),
            ("Halatı Kesen Rende", Biome.Bridge, 3, 3000, 3, 0.05f, 1, "Sinerjisi olan bir takım. Çok nadir bir yüz de çıkabilir."),
            ("Buharlı Vadi", Biome.Valley, 3, 3000, 3, 0.1f, 1, "Göz gözü görmüyor. Birimleri birbirini kolluyor."),
            ("Kızgın Yağ Deresi", Biome.Valley, 3, 3000, 3, 0.1f, 1, "Kenarda dur, sıçrıyor. Rakibin büyüsü bol."),
            ("Püre Bataklığı", Biome.Valley, 3, 3500, 3, 0.15f, 1, "Buraya sert giren yumuşak çıkar."),
            ("Sarımsaklı Sis", Biome.Valley, 3, 3500, 3, 0.15f, 1, "Vampirler bile uzak duruyor. Burnunu tut."),
            ("Cüce Aşçının Kazanı", Biome.Valley, 4, 4000, 4, 0.15f, 1, "Kazan kaynıyor, tarif gizli. Efsanevi bir malzeme eklenmiş olabilir."),
            ("Kızartma Yamacı", Biome.Heights, 4, 4000, 4, 0.15f, 1, "Tırmandıkça çıtırlaşıyorlar. Güçlü sinerjiler."),
            ("Donmuş Dilim Geçidi", Biome.Heights, 4, 4000, 4, 0.2f, 1, "Dondurucudan çıkma gaziler. Çözülmelerini bekleme."),
            ("Ejder Ocağı", Biome.Heights, 4, 4500, 5, 0.25f, 1, "Ocak hiç sönmez. Nadir ve ötesi patatesler."),
            ("Kayıp Soyacak Kulesi", Biome.Heights, 4, 4500, 5, 0.3f, 1, "Kuleye çıkan herkes kabuksuz döndü."),
            ("Sisin Eşiğindeki Kale", Biome.Heights, 4, 5000, 5, 0.35f, 1, "Bilinen dünyanın son masası. En iyi destenle gel.")
        };

        /// <summary>Fills the asset while it has no chapters.</summary>
        internal static CampaignRules Rules()
        {
            var rules = AssetWriter.GetOrCreate(Path, ScriptableObject.CreateInstance<CampaignRules>);
            if (rules.Chapters.Count > 0) return rules;

            var kinds = Rivals.Select(Asset).ToArray();
            var serialized = new SerializedObject(rules);
            var chapters = serialized.FindProperty("chapters");
            chapters.arraySize = Chapters.Length;
            for (int i = 0; i < Chapters.Length; i++)
            {
                var from = Chapters[i];
                var to = chapters.GetArrayElementAtIndex(i);
                to.FindPropertyRelative("title").stringValue = from.title;
                to.FindPropertyRelative("biome").intValue = (int)from.biome;
                to.FindPropertyRelative("hint").stringValue = from.hint;
                to.FindPropertyRelative("rival").objectReferenceValue = kinds[from.rival];
                to.FindPropertyRelative("rivalNexusHp").intValue = from.hp;
                to.FindPropertyRelative("rivalLevel").intValue = from.level;
                to.FindPropertyRelative("eliteChance").floatValue = from.chance;
                to.FindPropertyRelative("highestElite").intValue = from.elite;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return rules;
        }

        /// <summary>The player's deck does not count here: how strong a chapter is must not depend on what the player brings.</summary>
        static RivalDeckRules Asset(Rival rival) => AssetWriter.GetOrCreate($"{Folder}{rival.Name}.asset", () =>
        {
            var rules = ScriptableObject.CreateInstance<RivalDeckRules>();
            AssetWriter.Set(rules, ("collection", CardCollectionUpdater.Refresh()), ("common", rival.Weights[0]), ("rare", rival.Weights[1]),
                ("veryRare", rival.Weights[2]), ("legendary", rival.Weights[3]), ("playerInfluence", 0f), ("synergy", rival.Synergy));
            var sizes = new SerializedObject(rules);
            sizes.FindProperty("units").vector2IntValue = rival.Units;
            sizes.FindProperty("spells").vector2IntValue = rival.Spells;
            sizes.FindProperty("sizeDifference").vector2IntValue = new Vector2Int(-DeckRules.MaxUnits, DeckRules.MaxUnits);
            sizes.ApplyModifiedPropertiesWithoutUndo();
            return rules;
        });
    }
}
