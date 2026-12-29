using System.Collections;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>A label with a key follows the table and the language.</summary>
    public sealed class LocTextTests
    {
        Text _label;
        LocText _text;

        [UnitySetUp]
        public IEnumerator Build()
        {
            Loc.Use(("t", "key,tr,en\ngo,Başla,Go\ncards,{0} kart,{0} cards\n"));
            _label = new GameObject("Label").AddComponent<Text>();
            _label.text = "as built";
            _text = _label.gameObject.AddComponent<LocText>();
            yield return null;
        }

        [TearDown]
        public void Clear()
        {
            Object.Destroy(_label.gameObject);
            Loc.Reset();
        }

        [Test]
        public void WithoutKeyTheLabelStaysAsItIs()
        {
            Loc.Language = "en";
            Assert.AreEqual("as built", _label.text);
        }

        [Test]
        public void TextAndValuesFollowTheLanguage()
        {
            _text.Show("go");
            Assert.AreEqual("Başla", _label.text);
            _text.Show("cards", 3);
            Loc.Language = "en";
            Assert.AreEqual("3 cards", _label.text);
        }

        [Test]
        public void HiddenLabelCatchesUpWhenItIsShown()
        {
            _text.Show("go");
            _label.gameObject.SetActive(false);
            Loc.Language = "en";
            Assert.AreEqual("Başla", _label.text);
            _label.gameObject.SetActive(true);
            Assert.AreEqual("Go", _label.text);
        }
    }
}
