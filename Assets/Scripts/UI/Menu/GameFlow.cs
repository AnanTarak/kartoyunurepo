using System;
using System.IO;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PatatesJoe.UI
{
    /// <summary>What the menu shows when it opens.</summary>
    public enum MenuPage { Start, DeckBuilder, Shop }

    /// <summary>The way between menu, campaign map, pots and match, and what the player owns on that way. Nobody else loads scenes.</summary>
    public static class GameFlow
    {
        public const string MenuScene = "MainMenu", MatchScene = "Match", HatchScene = "Hatch", CampaignScene = "Campaign";

        /// <summary>Deck chosen in the menu. Null when the match scene was opened directly: it then uses its own deck.</summary>
        public static DeckData PlayerDeck { get; private set; }

        /// <summary>Chapter of the campaign the match is about, from 0. Null: a match outside of it.</summary>
        public static int? Chapter { get; private set; }

        /// <summary>Chapters won that the map has shown in this session. Null before its first visit.</summary>
        internal static int? ChaptersShown { get; set; }

        public static MenuPage NextPage { get; private set; }

        static PlayerProgress _progress;

        /// <summary>One for the whole session, so that menu, shop, pots and match never work on different copies.</summary>
        public static PlayerProgress Progress(ProgressionRules rules) => _progress = _progress ?? new PlayerProgress(rules);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            PlayerDeck = null;
            Chapter = null;
            ChaptersShown = null;
            NextPage = MenuPage.Start;
            _progress = null;
        }

        /// <summary>
        /// Back to the first pots: no cards, no medals, no deck of their own. The files are kept under another name. The menu
        /// is loaded again, so that no screen still shows the old collection.
        /// </summary>
        public static void StartOver(ProgressionRules rules, DeckStorage deck)
        {
            try
            {
                Progress(rules).SetAside();
                deck.SetAside();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"The old collection could not be put away ({e.Message}).");
            }
            Reset(); // What is on disk counts, whether or not that worked.
            OpenMenu();
        }

        /// <summary>False, and no scene change, when the deck breaks the rules.</summary>
        public static bool StartMatch(DeckData deck, int? chapter = null)
        {
            if (!deck.Check().IsValid) return false;
            PlayerDeck = deck;
            Chapter = chapter;
            Load(MatchScene);
            return true;
        }

        public static void OpenMenu(MenuPage page = MenuPage.Start)
        {
            Chapter = null;
            NextPage = page;
            Load(MenuScene);
        }

        /// <summary>Breaks every pot that is waiting, see <see cref="PlayerProgress.PotsWaiting"/>.</summary>
        public static void OpenHatch() => Load(HatchScene);

        /// <summary>The map of the chapters. It leads into the match and gets the player back afterwards.</summary>
        public static void OpenCampaign() => Load(CampaignScene);

        /// <summary>Back to where the match was started from.</summary>
        public static void LeaveMatch()
        {
            if (Chapter != null) OpenCampaign();
            else OpenMenu();
        }

        static void Load(string scene)
        {
            Time.timeScale = 1; // A pause must not leak into the next scene.
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Debug.LogError($"Scene '{scene}' is not in the build list. Run the menu 'Mashed! > 7. Oyun Adını ve Sahne Listesini Uygula'.");
        }
    }
}
