using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PatatesJoe.UI
{
    /// <summary>The way between menu and match. Nobody else loads scenes.</summary>
    public static class GameFlow
    {
        public const string MenuScene = "MainMenu", MatchScene = "Match";

        /// <summary>Deck chosen in the menu. Null when the match scene was opened directly: it then uses its own deck.</summary>
        public static DeckData PlayerDeck { get; private set; }

        /// <summary>The menu opens on the deck builder, because a match refused the deck.</summary>
        public static bool DeckNeedsWork { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            PlayerDeck = null;
            DeckNeedsWork = false;
        }

        /// <summary>False, and no scene change, when the deck breaks the rules.</summary>
        public static bool StartMatch(DeckData deck)
        {
            if (!deck.Check().IsValid) return false;
            PlayerDeck = deck;
            DeckNeedsWork = false;
            Load(MatchScene);
            return true;
        }

        public static void OpenMenu(bool deckNeedsWork = false)
        {
            DeckNeedsWork = deckNeedsWork;
            Load(MenuScene);
        }

        static void Load(string scene)
        {
            Time.timeScale = 1; // A pause must not leak into the next scene.
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Debug.LogError($"Scene '{scene}' is not in the build list. Run the menu 'Mashed! > 7. Oyun Adını ve Sahne Listesini Uygula'.");
        }
    }
}
