using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The cards say what the rules do.</summary>
    public sealed class PassiveTextTests
    {
        static PotatoCardData Card(string id) => AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset");

        [TestCase("ninja", Rarity.VeryRare, PassiveType.Dodge)]
        [TestCase("kurt_adam", Rarity.Legendary, PassiveType.FullMoon)]
        public void TheTwoCardsHaveTheirPassives(string id, Rarity rarity, PassiveType passive) =>
            Assert.AreEqual((rarity, passive), (Card(id).Rarity, Card(id).PassiveType));

        [Test]
        public void TheWolfHelpsTheBeasts()
        {
            Assert.AreEqual("yaratiklar", Card("kurt_adam").ToDefinition().Passive.MoonGroup);
            Assert.AreEqual("yaratiklar", Card("kurt_adam").MoonGroup.Id);
        }

        /// <summary>After "Mashed! > 17". Which numbers they have is up to whoever tunes them.</summary>
        [TestCase("fritoz", PassiveType.BoardWipeSelfDamage)]
        [TestCase("astronot", PassiveType.ShieldAlliesOnTurnStart)]
        [TestCase("vampir", PassiveType.Lifesteal)]
        public void TheCombatTweaksAreOnTheCards(string id, PassiveType passive) => Assert.AreEqual(passive, Card(id).PassiveType);

        [Test]
        public void TheFuturisticGroupShieldsAtOnceAndSaysSo()
        {
            var groups = AssetDatabase.FindAssets("t:SynergyGroupSO", new[] { "Assets/Cards" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<SynergyGroupSO>(AssetDatabase.GUIDToAssetPath(guid))).ToList();
            CollectionAssert.AreEqual(new[] { "futuristik" }, groups.Where(g => g.ToDefinition().ShieldsAtOnce).Select(g => g.Id));
            foreach (var tier in groups.Single(g => g.Id == "futuristik").Tiers) StringAssert.Contains("kurulduğu anda", TurkishText.Describe(tier));
            foreach (var tier in groups.Single(g => g.Id == "buyulu").Tiers) StringAssert.DoesNotContain("kurulduğu anda", TurkishText.Describe(tier));
        }

        [Test]
        public void TheNewPassivesTellTheirNumbers()
        {
            var fryer = TurkishText.Describe(new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1500, selfDamageShare: 0.35));
            StringAssert.Contains("o anki miktarının %35'i", fryer);
            StringAssert.DoesNotContain("1500", fryer);
            StringAssert.Contains("kendi oyuncusuna 1500 hasar", TurkishText.Describe(new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1500)));
            StringAssert.Contains("+25 kalkan", TurkishText.Describe(new PassiveSpec(PassiveType.ShieldAlliesOnTurnStart, allyShield: 25)));
            StringAssert.Contains("%40'ı kadar can", TurkishText.Describe(new PassiveSpec(PassiveType.Lifesteal, lifestealShare: 0.4)));

            Loc.Language = "en";
            try { StringAssert.Contains("40% of the damage", TurkishText.Describe(new PassiveSpec(PassiveType.Lifesteal, lifestealShare: 0.4))); }
            finally { Loc.Language = Loc.DefaultLanguage; }
        }

        [TestCase(1, "i")] [TestCase(2, "si")] [TestCase(3, "ü")] [TestCase(6, "sı")] [TestCase(9, "u")] [TestCase(10, "u")] [TestCase(20, "si")]
        [TestCase(35, "i")] [TestCase(40, "ı")] [TestCase(50, "si")] [TestCase(60, "ı")] [TestCase(70, "i")] [TestCase(90, "ı")] [TestCase(100, "ü")]
        public void TurkishEndingOfANumber(int number, string ending) =>
            StringAssert.Contains($"%{number}'{ending} kadar", TurkishText.Describe(new PassiveSpec(PassiveType.Lifesteal, lifestealShare: number / 100.0)));

        [Test]
        public void NumbersTypedInTheInspectorArriveExactly()
        {
            var spec = new PassiveData { attackSplash = 0.7f, reviveMultiplier = 1.4f, moonSelf = 2.3f, moonAllies = 1.1f }.ToSpec();
            Assert.AreEqual((0.7, 1.4, 2.3, 1.1), (spec.AttackSplash, spec.ReviveMultiplier, spec.MoonSelf, spec.MoonAllies));
            spec = new PassiveData { selfDamageShare = 0.35f, allyShield = 30, lifestealShare = 0.7f }.ToSpec();
            Assert.AreEqual((0.35, 30, 0.7), (spec.SelfDamageShare, spec.AllyShield, spec.LifestealShare));
            Assert.AreEqual(0, new PassiveData().ToSpec().SelfDamageShare, "a card from before keeps its fixed cost");
        }

        [Test]
        public void EveryValueIsInTheText()
        {
            var wizard = TurkishText.Describe(new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.35, reviveMultiplier: 1.5, revivesReady: true));
            StringAssert.Contains("%35", wizard);
            StringAssert.Contains("1,5 katına", wizard);
            StringAssert.Contains("Dirildiği tur saldırabilir.", wizard);
            var plain = TurkishText.Describe(new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.35));
            StringAssert.DoesNotContain("katına", plain);
            StringAssert.DoesNotContain("saldırabilir", plain);

            var bomb = TurkishText.Describe(new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: 250, attackSplash: 0.4));
            StringAssert.Contains("%40", bomb);
            StringAssert.Contains("250 hasar", bomb);
            StringAssert.DoesNotContain("saldırınca", TurkishText.Describe(new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: 250)));

            StringAssert.Contains("%30", TurkishText.Describe(new PassiveSpec(PassiveType.Dodge, dodgeChance: 0.3)));

            var wolf = TurkishText.Describe(new PassiveSpec(PassiveType.FullMoon, moonTurns: 3, moonSelf: 2, moonAllies: 1.5, moonGroup: "yaratiklar"), Card("kurt_adam").MoonGroup);
            foreach (string part in new[] { "3 tur", "2 katına", "Yaratıklar sinerjisindeki", "1,5 katına" }) StringAssert.Contains(part, wolf);
            StringAssert.DoesNotContain("sinerji", TurkishText.Describe(new PassiveSpec(PassiveType.FullMoon)));
        }
    }
}
