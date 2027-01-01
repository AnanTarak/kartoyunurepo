using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>What is printed on a card: the coin of the rarity stands out, and the lines fit.</summary>
    public sealed class CardFaceTests
    {
        static readonly Color Paper = new Color(0.92f, 0.875f, 0.77f);

        static T Prefab<T>(string name) where T : Component => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/UI/{name}.prefab").GetComponent<T>();

        static IEnumerable<PotatoCardData> Units => AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset").Units;

        static float Contrast(Color a, Color b)
        {
            float la = Light(a) + 0.05f, lb = Light(b) + 0.05f;
            return Mathf.Max(la, lb) / Mathf.Min(la, lb);

            float Light(Color c)
            {
                var l = c.linear;
                return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
            }
        }

        [TestCase("Card")]
        [TestCase("CardPage")]
        public void TheCoinHasADarkRingAndALightRim(string prefab)
        {
            var ring = Prefab<Transform>(prefab).GetComponentsInChildren<Image>(true).Single(i => i.name == "Rarity");
            var rim = ring.transform.Find("Rim").GetComponent<Image>();
            var fill = ring.transform.Find("Fill").GetComponent<Image>();
            Assert.Less(rim.transform.GetSiblingIndex(), fill.transform.GetSiblingIndex());
            float outer = ring.rectTransform.rect.width, middle = rim.rectTransform.rect.width, inner = fill.rectTransform.rect.width;
            Assert.That(outer - middle, Is.InRange(3.5f, 6), "at 0.62 of its size the ring is still a pixel wide");
            Assert.That(middle - inner, Is.InRange(3.5f, 6));
            Assert.Greater(Contrast(ring.color, Paper), 7);
            Assert.Greater(Contrast(ring.color, rim.color), 7);
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                Assert.Greater(Contrast(CardView.RarityColor(rarity), rim.color), 2.5f, rarity.ToString());
                Assert.Greater(Contrast(CardView.RarityColor(rarity), Color.white), 2.9f, "the letter on " + rarity);
            }
        }

        [Test]
        public void TheGemHasItsRimOnlyWithAGem()
        {
            var view = Object.Instantiate(Prefab<CardView>("Card"));
            var images = view.GetComponentsInChildren<Image>(true);
            Image gem = images.Single(i => i.name == "Gem"), rim = images.Single(i => i.name == "Gem Rim");
            var unit = Units.First(u => u.Rarity == Rarity.Rare);
            for (int elite = 0; elite <= 3; elite++)
            {
                view.ShowCard(unit, elite);
                Assert.AreEqual((elite > 1, elite > 1), (gem.enabled, rim.enabled), "elite " + elite);
                if (elite < 2) continue;
                Assert.Less(rim.transform.GetSiblingIndex(), gem.transform.GetSiblingIndex());
                Assert.Less(gem.rectTransform.rect.width, rim.rectTransform.rect.width);
                Assert.AreEqual(gem.rectTransform.anchoredPosition, rim.rectTransform.anchoredPosition);
            }
            Object.DestroyImmediate(view.gameObject);
        }

        [Test]
        public void EveryLineFitsOnTheCardWithoutShrinking()
        {
            var view = Object.Instantiate(Prefab<CardView>("Card"));
            var label = view.GetComponentsInChildren<Text>(true).Single(t => t.name == "Description");
            foreach (var unit in Units)
            {
                view.ShowCard(unit);
                var settings = label.GetGenerationSettings(new Vector2(label.rectTransform.rect.width, 0));
                settings.resizeTextForBestFit = false;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                Assert.LessOrEqual(new TextGenerator().GetPreferredHeight(label.text, settings) / label.pixelsPerUnit, label.rectTransform.rect.height, unit.Id + ": " + label.text);
            }
            Object.DestroyImmediate(view.gameObject);
        }
    }
}
