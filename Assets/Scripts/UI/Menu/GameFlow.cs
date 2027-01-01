using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PatatesJoe.UI
{
    /// <summary>Where the hub of a run opens.</summary>
    public enum HubPage { Home, DeckBuilder, Shop, Modes }

    /// <summary>The way between menu, field, hub, map, pots and match, and what the player owns on that way. Nobody else loads scenes.</summary>
    public static class GameFlow
    {
        public const string MenuScene = "MainMenu", MatchScene = "Match", HatchScene = "Hatch", CampaignScene = "Campaign",
            FarmScene = "Farm", HubScene = "Hub", SandboxScene = "Sandbox";

        /// <summary>What the session knows about the run that is loaded. Another run gets a new one, so nothing of the old is left.</summary>
        sealed class RunState
        {
            public int Session;
            public PlayerProgress Progress;
            public DeckData PlayerDeck;
            public int? Chapter, ChaptersShown;
        }

        static RunState _run;

        static RunState Run => _run = _run != null && _run.Session == SaveSlots.Session ? _run : new RunState { Session = SaveSlots.Session };

        /// <summary>Deck chosen in the menu. Null when the match scene was opened directly: it then uses its own deck.</summary>
        public static DeckData PlayerDeck => Sandbox != null ? Sandbox.DeckOf(PlayerSide.One) : Run.PlayerDeck;

        /// <summary>Chapter of the campaign the match is about, from 0. Null: a match outside of it.</summary>
        public static int? Chapter => Sandbox != null ? null : Run.Chapter;

        /// <summary>Chapters won that the map has shown in this session. Null before its first visit.</summary>
        internal static int? ChaptersShown
        {
            get => Run.ChaptersShown;
            set => Run.ChaptersShown = value;
        }

        /// <summary>One for as long as a run is loaded, so that hub, shop, pots and match never work on different copies.</summary>
        public static PlayerProgress Progress(ProgressionRules rules) =>
            Sandbox != null ? Sandbox.Progress(rules) : Run.Progress = Run.Progress ?? new PlayerProgress(rules);

        /// <summary>Set while the developer's sandbox is open. Nothing of a run is read or written meanwhile.</summary>
        internal static SandboxMatch Sandbox { get; private set; }

        /// <summary>The scene that was asked for last, also when it is missing. For the tests.</summary>
        internal static string LastScene { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _run = null;
            Sandbox = null;
            LastScene = null;
            NextHubPage = HubPage.Home;
        }

        // ---- Runs ----

        /// <summary>A save slot is loaded. Without one, e.g. when a scene is started from the editor, everything goes by the old single save.</summary>
        public static bool HasRun => SaveSlots.Active != null;

        /// <summary>Starts a run in an empty slot. It begins in the field.</summary>
        public static bool NewRun(int slot)
        {
            if (!SaveSlots.Begin(slot)) return false;
            OpenFarm();
            return true;
        }

        /// <summary>Loads the run of a slot and goes on where it was left. False when there is none that can be read.</summary>
        public static bool ContinueRun(int slot, ProgressionRules rules)
        {
            if (!SaveSlots.Load(slot)) return false;
            if (!SaveSlots.Run.introDone)
            {
                OpenFarm();
                return true;
            }
            var progress = Progress(rules);
            progress.JoinStory(); // Closing the game right after the field must not cost the player Joe.
            if (progress.StarterDone)
            {
                if (!StartTutorial(rules)) OpenHub();
            }
            else
            {
                new DeckStorage().KeepCopy(); // A deck from before the collection. The one built from the pots replaces it.
                OpenHatch();
            }
            return true;
        }

        /// <summary>
        /// The end of the first talk: Joe joins, and the first pots are broken. Calling it again gives nothing twice. The card
        /// is saved before the field counts as done, so that no run can end up without him.
        /// </summary>
        public static void FinishIntro(ProgressionRules rules)
        {
            Progress(rules).JoinStory();
            if (!SaveSlots.Run.introDone)
            {
                SaveSlots.Run.introDone = true;
                SaveSlots.SaveRun();
            }
            OpenHatch();
        }

        // ---- The first match ----

        /// <summary>How the first chapter is played by a new run until it is won. Null: like any other match, or as before the tutorial.</summary>
        internal static TutorialRules Tutorial(ProgressionRules rules)
        {
            if (Sandbox != null || !HasRun || SaveSlots.Run.tutorial == TutorialState.None || rules.Campaign == null) return null;
            var tutorial = rules.Campaign.Tutorial;
            return tutorial != null && tutorial.IsReady && Progress(rules).ChaptersWon == 0 ? tutorial : null;
        }

        /// <summary>The run has not finished it yet, neither won nor lost.</summary>
        internal static bool TutorialDue(ProgressionRules rules) =>
            Tutorial(rules) != null && SaveSlots.Run.tutorial == TutorialState.Due && Progress(rules).StarterDone;

        /// <summary>Straight into the first chapter, with the deck of the tutorial. False, and no scene change, when none is due.</summary>
        internal static bool StartTutorial(ProgressionRules rules)
        {
            if (!TutorialDue(rules)) return false;
            Run.PlayerDeck = new DeckStorage().Current(Progress(rules), out _); // For the match after it: the tutorial lends its own.
            Run.Chapter = 0;
            Load(MatchScene);
            return true;
        }

        /// <summary>Won or lost: nobody is led into it any more.</summary>
        internal static void FinishTutorial()
        {
            SaveSlots.Run.tutorial = TutorialState.Played;
            SaveSlots.SaveRun();
        }

        // ---- Matches ----

        /// <summary>False, and no scene change, when the deck breaks the rules.</summary>
        public static bool StartMatch(DeckData deck, int? chapter = null)
        {
            if (!deck.Check().IsValid) return false;
            Sandbox = null;
            Run.PlayerDeck = deck;
            Run.Chapter = chapter;
            Load(MatchScene);
            return true;
        }

        /// <summary>Back to where the match was started from.</summary>
        public static void LeaveMatch()
        {
            if (Sandbox != null) OpenSandbox();
            else if (Chapter != null) OpenCampaign();
            else GoHome(HasRun ? HubPage.Modes : HubPage.Home);
        }

        // ---- Sandbox ----

        /// <summary>Only while developing: in the editor and in development builds.</summary>
        public static bool SandboxAllowed => Application.isEditor || Debug.isDebugBuild;

        /// <summary>The set-up of the sandbox. Decks and levels stay while the player goes back and forth between it and the match.</summary>
        internal static void OpenSandbox()
        {
            if (!SandboxAllowed) return;
            EnterSandbox();
            Load(SandboxScene);
        }

        /// <summary>For the scene itself, which may have been opened directly.</summary>
        internal static SandboxMatch EnterSandbox() => Sandbox = Sandbox ?? new SandboxMatch();

        /// <summary>False, and no scene change, when one of the decks breaks the rules.</summary>
        internal static bool StartSandboxMatch()
        {
            if (Sandbox == null || !Sandbox.IsReady) return false;
            Load(MatchScene);
            return true;
        }

        // ---- Places ----

        public static void OpenMenu()
        {
            Run.Chapter = null;
            Load(MenuScene);
        }

        /// <summary>Breaks every pot that is waiting, see <see cref="PlayerProgress.PotsWaiting"/>.</summary>
        public static void OpenHatch() => Load(HatchScene);

        /// <summary>The map of the chapters. It leads into the match and gets the player back afterwards.</summary>
        public static void OpenCampaign() => Load(CampaignScene);

        public static HubPage NextHubPage { get; private set; }

        /// <summary>The home of a run: deck, shop, field, map and modes.</summary>
        public static void OpenHub(HubPage page = HubPage.Home)
        {
            Run.Chapter = null;
            NextHubPage = page;
            Load(HubScene);
        }

        /// <summary>
        /// Back from the map, the pots or a match: into the hub of the run. Without a run it is the main menu, unless a page is
        /// asked for that only the hub has.
        /// </summary>
        public static void GoHome(HubPage page = HubPage.Home)
        {
            if (HasRun || page != HubPage.Home) OpenHub(page);
            else OpenMenu();
        }

        /// <summary>The field. With <see cref="RunInfo.introDone"/> it is only a place to walk around in.</summary>
        public static void OpenFarm() => Load(FarmScene);

        static void Load(string scene)
        {
            Time.timeScale = 1; // A pause must not leak into the next scene.
            if (scene != MatchScene && scene != SandboxScene) Sandbox = null;
            LastScene = scene;
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Debug.LogError($"Scene '{scene}' is not in the build list. Run the menu 'Mashed! > 7. Oyun Adını ve Sahne Listesini Uygula'.");
        }
    }
}
