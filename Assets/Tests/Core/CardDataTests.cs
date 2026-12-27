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
            so.FindProperty("effect").intValue = (int)SpellEffect.HealNexus;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(CardType.SpellCard, card.ToDefinition().Type);
            Assert.AreEqual(SpellTarget.None, card.ToDefinition().Target);
            Object.DestroyImmediate(card);
        }
    }
}
