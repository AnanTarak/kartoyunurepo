using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>XP and new levels at the end of a match, in the real match scene.</summary>
    public sealed class ResultTests
    {
        MatchController _controller;
        ProgressionRules _rules;

        PlayerProgress Progress => GameFlow.Progress(_rules);
        LevelProgress Shown => _controller.Hud.LevelProgress;
        string PlaqueText => _controller.Hud.PlayerPlaque.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.transform.parent.name == "Level").text;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        IEnumerator Open(int level, int xp)
        {
            TestProfile.Use(new SaveData { unlockEverything = true, medals = 100, level = level, xp = xp });
            Time.timeScale = 15;
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _controller = Object.FindAnyObjectByType<MatchController>();
            yield return null;
        }

        /// <summary>The match itself is of no interest here, only what its end pays.</summary>
        IEnumerator Win()
        {
            _controller.StopAllCoroutines();
            _controller.Hud.ShowResult(true, Progress.RewardMatch(true), Progress);
            yield return new WaitForSeconds(6);
        }

        [UnityTest]
        public IEnumerator TheBarRunsToTheNewXp()
        {
            yield return Open(2, 300);
            Assert.AreEqual("Sv 2", PlaqueText);
            yield return Win();
            int gain = _rules.Economy.XpFor(true), needed = _rules.Economy.XpToNext(2);
            Assert.AreEqual(("Seviye 2", $"+{gain} XP", $"{300 + gain} / {TurkishText.Number(needed)} XP"), (Shown.LevelText, Shown.GainedText, Shown.AmountText));
            Assert.AreEqual((300f + gain) / needed, Shown.Filled, 0.001f);
            Assert.IsFalse(Shown.NewLevelShown);
            Assert.AreEqual($"+{_rules.Shop.MedalsFor(true)} madalya / Toplam: {TurkishText.Number(Progress.Medals)}", _controller.Hud.MedalText);
        }

        [UnityTest]
        public IEnumerator ANewLevelTellsItsReward()
        {
            var economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>("Assets/Cards/_Ekonomi.asset");
            int gain = economy.XpFor(true);
            yield return Open(1, economy.XpToNext(1) - gain + 20);
            _controller.StopAllCoroutines();
            _controller.Hud.ShowResult(true, Progress.RewardMatch(true), Progress);
            Assert.AreEqual(("Sv 1", false), (PlaqueText, Shown.NewLevelShown), "the bar runs first");
            yield return new WaitForSeconds(6);
            Assert.AreEqual(2, Progress.Level);
            Assert.IsTrue(Shown.NewLevelShown);
            Assert.AreEqual($"Seviye 2! / +{economy.PotsPerLevel} saksı / +{TurkishText.Medals(economy.MedalsForLevel(1))} / Oyuncu Canı {TurkishText.Number(economy.PlayerHp(2))}", Shown.RewardText);
            Assert.AreEqual(("Seviye 2", $"20 / {TurkishText.Number(economy.XpToNext(2))} XP"), (Shown.LevelText, Shown.AmountText));
            Assert.AreEqual("Sv 2", PlaqueText);

            // The next match starts clean, and the next result does too.
            _controller.StartMatch(3);
            Assert.IsFalse(_controller.Hud.ResultShown);
            yield return Win();
            Assert.IsFalse(Shown.NewLevelShown);
        }

        [UnityTest]
        public IEnumerator TheHighestLevelHasAFullBar()
        {
            var economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>("Assets/Cards/_Ekonomi.asset");
            yield return Open(economy.MaxLevel, 0);
            yield return Win();
            Assert.AreEqual(($"Seviye {economy.MaxLevel}", "", "En yüksek seviye", 1f, false),
                (Shown.LevelText, Shown.GainedText, Shown.AmountText, Shown.Filled, Shown.NewLevelShown));
        }

        [UnityTest]
        public IEnumerator NothingOnTheResultOverlaps()
        {
            yield return Open(1, 450);
            yield return Win();
            Canvas.ForceUpdateCanvases();
            var result = _controller.Hud.transform.Find("Result");
            var parts = new[] { "Label", "Play Again", "To Menu", "Medals", "Level", "New Level" }.Select(name => (name, area: Area(result.Find(name)))).ToArray();
            foreach (var a in parts)
            {
                foreach (var b in parts)
                    if (a.name != b.name) Assert.IsFalse(a.area.Overlaps(b.area), a.name + " and " + b.name);
                Assert.IsTrue(a.area.yMin >= -540 && a.area.yMax <= 540, a.name + " is on the screen");
            }

            static Rect Area(Transform part)
            {
                var rect = (RectTransform)part;
                return new Rect(rect.anchoredPosition - rect.sizeDelta / 2, rect.sizeDelta);
            }
        }
    }
}
