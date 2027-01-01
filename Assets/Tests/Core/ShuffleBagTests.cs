using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>What Joe talks about next, and that every talk can be spoken.</summary>
    public sealed class ShuffleBagTests
    {
        /// <summary>Always the lowest or always the highest number: the ends are where a seam could repeat.</summary>
        sealed class Edge : IRandom
        {
            readonly bool _high;
            public Edge(bool high) => _high = high;
            public int NextInt(int maxExclusive) => _high ? maxExclusive - 1 : 0;
            public double NextDouble() => _high ? 0.999 : 0;
        }

        static IEnumerable<IRandom> Randoms() =>
            Enumerable.Range(1, 60).Select(seed => (IRandom)new SeededRandom((ulong)seed)).Append(new Edge(false)).Append(new Edge(true));

        [Test]
        public void EachComesOncePerRoundAndNeverTwiceInARow([Values(2, 3, 15)] int count)
        {
            foreach (var random in Randoms())
            {
                var bag = new ShuffleBag(random);
                int last = -1;
                for (int round = 0; round < 12; round++)
                {
                    var drawn = new List<int>();
                    for (int i = 0; i < count; i++)
                    {
                        int next = bag.Next(count);
                        Assert.AreNotEqual(last, next, "round " + round);
                        Assert.AreEqual(next, bag.Last);
                        drawn.Add(last = next);
                    }
                    CollectionAssert.AreEquivalent(Enumerable.Range(0, count), drawn);
                }
            }
        }

        [Test]
        public void TheOrderDiffersAndEveryoneMayBegin()
        {
            var rounds = Enumerable.Range(1, 200).Select(seed =>
            {
                var bag = new ShuffleBag(new SeededRandom((ulong)seed));
                return Enumerable.Range(0, 5).Select(_ => bag.Next(5)).ToArray();
            }).ToArray();
            Assert.Greater(rounds.Select(r => string.Concat(r)).Distinct().Count(), 60);
            for (int i = 0; i < 5; i++) Assert.That(rounds.Count(r => r[0] == i), Is.InRange(20, 65), "begins with " + i);
        }

        [Test]
        public void OneAloneRepeatsAndAnotherNumberStartsAnew()
        {
            var bag = new ShuffleBag(new SeededRandom(4));
            for (int i = 0; i < 4; i++) Assert.AreEqual(0, bag.Next(1));
            Assert.AreEqual(1, bag.Next(2), "0 was just there");
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 6), Enumerable.Range(0, 6).Select(_ => bag.Next(6)));
        }

        [Test]
        public void EveryTalkOfTheFieldIsShortAndHasItsTexts()
        {
            var talks = AssetDatabase.FindAssets("ciftlik_ziyaret_ t:DialogueScript", new[] { "Assets/Cards/Diyalog" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<DialogueScript>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.GreaterOrEqual(talks.Length, 13);
            var keys = talks.SelectMany(t => t.Lines).Select(l => l.Key).ToArray();
            CollectionAssert.AllItemsAreUnique(keys);
            Assert.IsTrue(keys.All(Loc.Has), string.Join(", ", keys.Where(k => !Loc.Has(k))));
            foreach (var talk in talks)
            {
                Assert.That(talk.Lines.Count, Is.InRange(1, 3), talk.name);
                Assert.IsTrue(talk.Lines.All(l => l.Speaker != null), talk.name);
                Assert.IsTrue(talk.Lines.Any(l => l.Speaker.Who == DialogueSpeaker.Identity.Joe), talk.name);
            }
        }
    }
}
