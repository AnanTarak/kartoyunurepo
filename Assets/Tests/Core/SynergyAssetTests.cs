using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The synergy groups made by "Mashed! > 8" fit together with the cards. The numbers are free to change.</summary>
    public sealed class SynergyAssetTests
    {
        static T[] All<T>() where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/Cards" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();

        static SynergyGroupSO[] Groups()
        {
            var groups = All<SynergyGroupSO>();
            Assume.That(groups, Is.Not.Empty, "no synergy groups yet, run \"Mashed! > 8\"");
            return groups;
        }

        [Test]
        public void EveryGroupIsCompleteAndCanBeReached()
        {
            var groups = Groups();
            CollectionAssert.AllItemsAreUnique(groups.Select(g => g.Id));
            CollectionAssert.AllItemsAreUnique(groups.Select(g => g.Color));
            foreach (var group in groups)
            {
                Assert.AreEqual(group.name, group.Id);
                Assert.IsNotEmpty(group.DisplayName, group.Id);
                Assert.IsNotEmpty(group.Description, group.Id);

                var definition = group.ToDefinition();
                Assert.IsNotEmpty(definition.Tiers, group.Id);
                Assert.IsTrue(definition.Tiers.All(t => t.Effects.Count > 0), group.Id);
                int members = All<PotatoCardData>().Count(card => card.SynergyGroups.Contains(group));
                Assert.GreaterOrEqual(members, definition.Tiers[0].RequiredUnits, group.Id + " can never be active");
            }
        }

        [Test]
        public void CardsListNoGroupTwiceAndNoMissingOne()
        {
            Groups();
            foreach (var card in All<PotatoCardData>())
            {
                Assert.IsTrue(card.SynergyGroups.All(g => g != null), card.Id);
                CollectionAssert.AllItemsAreUnique(card.SynergyGroups, card.Id);
                Assert.AreEqual(card.SynergyGroups.Count, card.ToDefinition().Synergies.Count, card.Id);
            }
        }
    }
}
