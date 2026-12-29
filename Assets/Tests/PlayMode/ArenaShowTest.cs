using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The Match scene with an empty arena, for tests that play the events themselves.</summary>
    public abstract class ArenaShowTest
    {
        protected const PlayerSide One = PlayerSide.One, Two = PlayerSide.Two;
        protected const string MatchScene = "Assets/Scenes/Match.unity";
        protected MatchController Controller;
        protected ArenaView Arena;

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1;
            GameFlow.Reset();
        }

        protected static IEnumerator Open(string scene)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
        }

        protected IEnumerator LoadQuiet()
        {
            yield return Open(MatchScene);
            Controller = Object.FindAnyObjectByType<MatchController>();
            Arena = Controller.Arena;
            yield return null;
            Controller.StopAllCoroutines();
            Controller.Bottle.Hide();
            NewMatch();
            yield return null;
        }

        protected void NewMatch()
        {
            var units = AssetDatabase.FindAssets("t:PotatoCardData").Select(g => AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(g)));
            var deck = DeckData.Create(units, new SpellCardData[0]);
            Arena.ResetArena(new CardCatalog(deck));
            Object.Destroy(deck);
        }

        protected IEnumerator Play(params GameEvent[] events)
        {
            foreach (var e in events) yield return Arena.Play(e);
        }

        protected static IEnumerator WaitUntil(System.Func<bool> done, string what, float seconds = 20)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "still waiting for: " + what);
                yield return null;
            }
        }
    }
}
