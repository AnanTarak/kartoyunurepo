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

        [Test]
        public void NumbersTypedInTheInspectorArriveExactly()
        {
            var spec = new PassiveData { attackSplash = 0.7f, reviveMultiplier = 1.4f, moonSelf = 2.3f, moonAllies = 1.1f }.ToSpec();
            Assert.AreEqual((0.7, 1.4, 2.3, 1.1), (spec.AttackSplash, spec.ReviveMultiplier, spec.MoonSelf, spec.MoonAllies));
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
