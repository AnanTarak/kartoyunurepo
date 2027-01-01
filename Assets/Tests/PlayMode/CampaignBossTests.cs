using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>A boss is told from the other stops before, while and after he is fought, and his chapter says so.</summary>
    public sealed class CampaignBossTests
    {
        CampaignController _map;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");

        [TearDown]
        public void TearDown()
        {
            Loc.Language = Loc.DefaultLanguage;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        IEnumerator OpenMap(int won)
        {
            TestProfile.Use(new SaveData { unlockEverything = true, chaptersWon = won });
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Campaign.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _map = Object.FindAnyObjectByType<CampaignController>();
            yield return null;
        }

        static bool IsRed(Color color) => color.r > color.g * 2.1f && color.r > color.b * 2.1f;

        [UnityTest]
        public IEnumerator BossesAreRedAndCrownedInEveryState()
        {
            // The fifth stop is locked, next and won.
            foreach (var (won, state) in new[] { (0, StopState.Locked), (4, StopState.Next), (7, StopState.Won) })
            {
                yield return OpenMap(won);
                CollectionAssert.AreEqual(new[] { 5, 10, 15, 20 }, _map.Stops.Where(s => s.IsBoss).Select(s => s.Index + 1));
                for (int i = 0; i < _map.Stops.Count; i++) Assert.AreEqual(Rules.Campaign.Chapters[i].boss, _map.Stops[i].IsBoss, "the chapter decides");
                var boss = _map.Stops[4];
                Assert.AreEqual(state, boss.State);
                Assert.IsTrue(IsRed(boss.Face.color), $"{state} {boss.Face.color}");
                Assert.IsTrue(boss.BossMark.gameObject.activeInHierarchy, state.ToString());
                foreach (var plain in _map.Stops.Where(s => !s.IsBoss))
                {
                    Assert.IsFalse(IsRed(plain.Face.color) && plain.Face.color.r > 0.3f, "nobody else is red");
                    Assert.IsFalse(plain.BossMark.gameObject.activeSelf);
                }
            }
        }

        [UnityTest]
        public IEnumerator TheStatesOfABossDiffer()
        {
            yield return OpenMap(4);
            var boss = _map.Stops[4];
            var looks = new[] { StopState.Locked, StopState.Next, StopState.Won }.Select(state =>
            {
                boss.SetState(state);
                return (boss.Rim.color, boss.Face.color);
            }).ToArray();
            Assert.AreEqual(3, looks.Distinct().Count());
            // As light on dark or dark on light, the number can be read.
            foreach (StopState state in new[] { StopState.Locked, StopState.Next, StopState.Won })
            {
                boss.SetState(state);
                Assert.Greater(Mathf.Abs(boss.Number.color.grayscale - boss.Face.color.grayscale), 0.35f, state.ToString());
            }
        }

        [UnityTest]
        public IEnumerator ABossIsLargerAndCoversNobody()
        {
            yield return OpenMap(4);
            CampaignStop boss = _map.Stops[4], plain = _map.Stops[3];
            foreach (var stop in new[] { boss, plain }) stop.Place(Vector2.one / 2, 1);
            Assert.GreaterOrEqual(boss.transform.localScale.x, plain.transform.localScale.x * 1.3f);

            var corners = new Vector3[4];
            // With all of it that sticks out.
            bool InPicture(CampaignStop stop)
            {
                float y = ((RectTransform)stop.transform).anchorMin.y;
                return y > -0.15f && y < 1.15f;
            }
            Rect Of(RectTransform part)
            {
                part.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            for (float focus = _map.View.Min; focus <= _map.View.Max; focus += 3)
            {
                _map.View.Jump(focus);
                yield return null;
                for (int i = 1; i < _map.Stops.Count; i++)
                {
                    CampaignStop one = _map.Stops[i - 1], next = _map.Stops[i];
                    if (!InPicture(one) || !InPicture(next)) continue;
                    Assert.IsFalse(Of((RectTransform)one.transform).Overlaps(Of((RectTransform)next.transform)), $"{i} and {i + 1} at {focus}");
                    if (one.IsBoss) Assert.IsFalse(Of(one.BossMark.rectTransform).Overlaps(Of((RectTransform)next.transform)), $"crown of {i} at {focus}");
                }
            }
        }

        [UnityTest]
        public IEnumerator KeyboardAndPointerTreatABossLikeTheOthers()
        {
            yield return OpenMap(5);
            var boss = _map.Stops[4];
            float size = boss.transform.localScale.x;
            EventSystem.current.SetSelectedGameObject(boss.gameObject);
            yield return null;
            Assert.IsTrue(boss.ShowsFocus);
            var body = boss.transform.Find("Body");
            Assert.AreEqual(1.1f, body.localScale.x, 0.01f);
            EventSystem.current.SetSelectedGameObject(_map.Stops[5].gameObject);
            Assert.IsFalse(boss.ShowsFocus);
            Assert.AreEqual(1, body.localScale.x, 0.01f);
            var pointer = new PointerEventData(EventSystem.current);
            boss.OnPointerEnter(pointer);
            Assert.AreEqual(1.1f, body.localScale.x, 0.01f);
            Assert.IsFalse(boss.ShowsFocus);
            boss.OnPointerExit(pointer);
            Assert.AreEqual(1, body.localScale.x, 0.01f);
            Assert.AreEqual(size, boss.transform.localScale.x, size * 0.3f, "only the distance changes the whole");
        }

        [UnityTest]
        public IEnumerator TheChapterSaysThatItIsABoss()
        {
            yield return OpenMap(5);
            _map.Stops[4].onClick.Invoke();
            Assert.IsTrue(_map.Panel.ShowsBoss);
            Assert.AreEqual("Boss Maçı", _map.Panel.BossText);
            _map.Panel.Close();
            _map.Stops[3].onClick.Invoke();
            Assert.IsFalse(_map.Panel.ShowsBoss);
            _map.Panel.Close();
            Loc.Language = "en";
            _map.Stops[4].onClick.Invoke();
            Assert.AreEqual("Boss Fight", _map.Panel.BossText);
        }

        [UnityTest]
        public IEnumerator ThePotatoStandsClearOfTheCrown()
        {
            foreach (int won in new[] { 4, 9, 14, 19, 20 })
            {
                yield return OpenMap(won);
                yield return null;
                var boss = _map.Stops[Mathf.Min(won, 19)];
                var pawn = GameObject.Find("Pawn").transform.position;
                float feet = _map.View.View.WorldToViewportPoint(pawn).y, stop = ((RectTransform)boss.transform).anchorMin.y;
                Assert.Greater(feet - stop, 0.09f, $"after {won}: above the medallion");
            }
        }
    }
}
