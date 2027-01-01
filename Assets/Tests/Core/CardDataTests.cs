using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    public sealed class CardDataTests
    {
        [Test]
        public void PotatoCardConvertsToItsDefinition()
        {
            var card = ScriptableObject.CreateInstance<PotatoCardData>();
            var so = new SerializedObject(card);
            so.FindProperty("id").stringValue = "bomb";
            so.FindProperty("rarity").intValue = (int)Rarity.Legendary;
            so.FindProperty("maxHp").intValue = 7;
            so.FindProperty("attack").intValue = 2;
            so.FindProperty("passive.type").intValue = (int)PassiveType.ExplodeAlliesOnDeath;
            so.FindProperty("passive.explosionDamage").intValue = 6;
            so.ApplyModifiedPropertiesWithoutUndo();

            var definition = card.ToDefinition();
            Assert.AreEqual("bomb", definition.Id);
            Assert.AreEqual(Rarity.Legendary, definition.Rarity);
            Assert.AreEqual(7, definition.MaxHp);
            Assert.AreEqual(2, definition.Attack);
            Assert.AreEqual(PassiveType.ExplodeAlliesOnDeath, definition.Passive.Type);
            Assert.AreEqual(6, definition.Passive.ExplosionDamage);
            Object.DestroyImmediate(card);
        }

        [Test]
        public void SpellCardTypeFollowsTheProjectileToggle()
        {
            var card = ScriptableObject.CreateInstance<SpellCardData>();
            var so = new SerializedObject(card);
            so.FindProperty("id").stringValue = "spell";
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(CardType.ProjectileSpell, card.ToDefinition().Type);

            so.FindProperty("isProjectile").boolValue = false;
            so.FindProperty("effect").intValue = (int)SpellEffect.HealPlayer;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(CardType.SpellCard, card.ToDefinition().Type);
            Assert.AreEqual(SpellTarget.None, card.ToDefinition().Target);
            Object.DestroyImmediate(card);
        }

        [TestCaseSource(nameof(CardPaths))]
        public void CardAssetIsComplete(string path)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            Assert.AreEqual(Path.GetFileNameWithoutExtension(path), card.Id);
            Assert.IsNotEmpty(card.DisplayName);
            Assert.IsNotEmpty(card.Description);
            Assert.IsNotNull(card.Artwork, "Artwork");
            if (card is PotatoCardData unit)
            {
                Assert.IsNotNull(unit.Skin.baseRig, "Model");
                Assert.IsNotNull(unit.Vfx, "Effects");
                Assert.DoesNotThrow(() => unit.ToDefinition());
            }
            else
            {
                Assert.IsNotNull(((SpellCardData)card).Vfx, "Effects");
                Assert.DoesNotThrow(() => ((SpellCardData)card).ToDefinition());
            }
        }

        [TestCase("sifali_kompost", SpellEffect.HealUnit, SpellTarget.FriendlyUnit)]
        [TestCase("gubre_takviyesi", SpellEffect.BuffAttack, SpellTarget.FriendlyUnit)]
        [TestCase("koruma_kalkani", SpellEffect.ShieldUnit, SpellTarget.FriendlyUnit)]
        [TestCase("zehir_sisesi", SpellEffect.PoisonArea, SpellTarget.EnemyUnit)]
        public void SpellHasItsEffectAndIsNoProjectile(string id, SpellEffect effect, SpellTarget target)
        {
            var spell = AssetDatabase.LoadAssetAtPath<SpellCardData>($"Assets/Cards/Spells/{id}.asset").ToDefinition();
            Assert.AreEqual(CardType.SpellCard, spell.Type, "The sniper can only shoot down projectiles.");
            Assert.AreEqual(effect, spell.Effect);
            Assert.AreEqual(target, spell.Target);
            Assert.AreEqual(effect == SpellEffect.PoisonArea, spell.HitsNeighbours);
            Assert.AreEqual(effect == SpellEffect.PoisonArea, spell.PoisonDamage > 0 && spell.PoisonTurns > 0);
        }

        [TestCase("PlayerDeck")]
        [TestCase("OpponentDeck")]
        public void DeckAssetFollowsTheRules(string name)
        {
            var deck = AssetDatabase.LoadAssetAtPath<DeckData>($"Assets/Cards/Decks/{name}.asset");
            Assert.IsTrue(deck.Check().IsValid);
            CollectionAssert.AllItemsAreUnique(deck.Units);
        }

        static IEnumerable<string> CardPaths() => AssetDatabase.FindAssets("t:CardData", new[] { "Assets/Cards" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p);
    }
}
