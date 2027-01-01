using PatatesJoe.Audio;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Home of a run: from here to the field, the map, the modes, the deck and the shop. While pots of the first run wait,
    /// only they and the field are open. Started without a slot it shows the old single save.
    /// </summary>
    public sealed class HubController : MonoBehaviour
    {
        static readonly Color Plain = new Color(1, 0.95f, 0.84f), Warning = new Color(1, 0.72f, 0.55f);

        [SerializeField] ProgressionRules progression;
        [Header("Screens, one at a time")]
        [SerializeField] GameObject homeScreen;
        [SerializeField] GameObject modeScreen;
        [SerializeField] DeckBuilderView deckBuilder;
        [SerializeField] ShopView shop;
        [Header("Home")]
        [SerializeField] Text playerName;
        [SerializeField] MedalCounter medals;
        [SerializeField] LevelPlate level;
        [SerializeField] WaitingPots pots;
        [SerializeField] Text deckStatus;
        [SerializeField] Button map;
        [SerializeField] Button modes;
        [SerializeField] Button deck;
        [SerializeField] Button openShop;
        [SerializeField] Button field;
        [SerializeField] Button toMenu;
        [Tooltip("Padlocks on the buttons that wait for the first pots.")]
        [SerializeField] GameObject[] locks;
        [Header("Modes")]
        [SerializeField] Button campaign;
        [SerializeField] Button online;
        [SerializeField] OnlinePoster onlinePoster;
        [SerializeField] Button closeModes;
        [SerializeField] OnlinePanel onlinePanel;
        [Tooltip("The two posters. Switched off while the online window is open.")]
        [SerializeField] CanvasGroup posters;
        [Header("Name")]
        [Tooltip("The pencil beside the name. Only there when a save slot is loaded, for only then can a name be saved.")]
        [SerializeField] Button editName;
        [SerializeField] NameEntry nameEntry;
        [Tooltip("The home screen. Switched off while the name is being changed.")]
        [SerializeField] CanvasGroup home;

        /// <summary>The frame in which a window or screen last gave way to this one.</summary>
        int _shownAt;

        /// <summary>Replaced by tests, so they never touch the player's file.</summary>
        internal DeckStorage Storage { get; set; }
        internal PlayerProgress Progress => GameFlow.Progress(progression);
        internal DeckBuilderView DeckBuilder => deckBuilder;
        internal ShopView Shop => shop;
        internal OnlinePanel Online => onlinePanel;
        internal GameObject HomeScreen => homeScreen;
        internal GameObject ModeScreen => modeScreen;
        internal WaitingPots Pots => pots;
        internal LevelPlate Level => level;
        internal Button MapButton => map;
        internal Button ModesButton => modes;
        internal Button DeckButton => deck;
        internal Button ShopButton => openShop;
        internal Button FieldButton => field;
        internal Button MenuButton => toMenu;
        internal Button CampaignButton => campaign;
        internal Button OnlineButton => online;
        internal Button CloseModesButton => closeModes;
        internal Button EditNameButton => editName;
        internal NameEntry NameEntry => nameEntry;
        internal string NameText => playerName.text;
        internal string MedalText => medals.Text;
        internal string DeckStatus => deckStatus.text;

        void Awake()
        {
            Storage = new DeckStorage();
            map.onClick.AddListener(GameFlow.OpenCampaign);
            campaign.onClick.AddListener(GameFlow.OpenCampaign);
            field.onClick.AddListener(GameFlow.OpenFarm);
            toMenu.onClick.AddListener(GameFlow.OpenMenu);
            modes.onClick.AddListener(OpenModes);
            closeModes.onClick.AddListener(CloseModes);
            deck.onClick.AddListener(OpenDeckBuilder);
            openShop.onClick.AddListener(OpenShop);
            online.onClick.AddListener(OpenOnline);
            onlinePanel.Closed += () =>
            {
                posters.interactable = true;
                Focus(online);
            };
            deckBuilder.Closed += () => ShowHome(deck);
            shop.Closed += () => ShowHome(openShop);
            onlinePanel.gameObject.SetActive(false);
            editName.onClick.AddListener(EditName);
        }

        void Start()
        {
            var page = Progress.StarterDone ? GameFlow.NextHubPage : HubPage.Home;
            if (page == HubPage.DeckBuilder) OpenDeckBuilder();
            else if (page == HubPage.Shop) OpenShop();
            else if (page == HubPage.Modes) OpenModes();
            else ShowHome();
        }

        void Update()
        {
            if (BackKey.Pressed && _shownAt != Time.frameCount) Escape();
        }

        /// <summary>Deck and shop have an Escape of their own. The one that has just led out of them must not lead on to the menu.</summary>
        internal void Escape()
        {
            if (nameEntry.IsOpen) nameEntry.Cancel();
            else if (onlinePanel.IsOpen) onlinePanel.Close();
            else if (modeScreen.activeSelf) CloseModes();
            else if (homeScreen.activeSelf) GameFlow.OpenMenu();
        }

        internal DeckData CurrentDeck(out bool isOwn) => Storage.Current(Progress, out isOwn);

        internal DeckData CurrentDeck() => CurrentDeck(out _);

        void CloseModes() => ShowHome(modes);

        /// <summary>The focus goes back to the way the player came from. Without one it is on the map.</summary>
        internal void ShowHome(Button from = null)
        {
            bool ready = Progress.StarterDone;
            ShowName();
            medals.Show(Progress.Medals);
            level.Show(Progress);
            pots.Show(Progress);
            map.interactable = modes.interactable = deck.interactable = openShop.interactable = ready;
            foreach (var padlock in locks) padlock.SetActive(!ready);
            ShowDeck(ready);
            Show(homeScreen, !ready ? pots.Button : from != null ? from : map);
        }

        // ---- The name ----

        void ShowName()
        {
            playerName.text = SlotCard.NameOf(SaveSlots.Run.playerName);
            editName.gameObject.SetActive(GameFlow.HasRun);
        }

        void EditName()
        {
            // The Enter that has just closed the window can still reach the pencil behind it.
            if (_shownAt != Time.frameCount) AskName(SaveSlots.Run.playerName, "hub.name.line");
        }

        void AskName(string name, string lineKey)
        {
            home.interactable = false;
            nameEntry.Edit(name, lineKey, Rename, CloseName);
        }

        void Rename(string name)
        {
            string before = SaveSlots.Run.playerName;
            SaveSlots.Run.playerName = name;
            if (SaveSlots.SaveRun())
            {
                CloseName();
                return;
            }
            SaveSlots.Run.playerName = before; // Never show a name that is gone after the next start.
            AskName(name, "hub.name.failed");
        }

        void CloseName()
        {
            _shownAt = Time.frameCount;
            home.interactable = true;
            ShowName();
            Focus(editName);
        }

        void ShowDeck(bool ready)
        {
            deckStatus.color = Plain;
            if (!ready)
            {
                deckStatus.text = Loc.T("hub.firstPots", Progress.PotsWaiting);
                return;
            }
            var current = CurrentDeck(out bool isOwn);
            var check = current.Check();
            deckStatus.text = Loc.T(isOwn ? "hub.deck.own" : "hub.deck.ready", check.Units, check.Spells);
            if (check.IsValid) return;
            deckStatus.text += "\n" + TurkishText.Describe(check);
            deckStatus.color = Warning;
        }

        internal void OpenModes()
        {
            onlinePanel.gameObject.SetActive(false);
            posters.interactable = true;
            onlinePoster.Show(OnlinePanel.IsPlayable(progression));
            Show(modeScreen, campaign);
        }

        void OpenOnline()
        {
            posters.interactable = false;
            onlinePanel.Open(progression);
        }

        internal void OpenDeckBuilder()
        {
            Show(deckBuilder.gameObject, null);
            var current = CurrentDeck(out bool isOwn);
            deckBuilder.Open(current, !isOwn, Storage, Progress);
        }

        internal void OpenShop()
        {
            Show(shop.gameObject, null);
            shop.Open(Progress);
        }

        void Show(GameObject screen, Selectable first)
        {
            _shownAt = Time.frameCount;
            homeScreen.SetActive(screen == homeScreen);
            modeScreen.SetActive(screen == modeScreen);
            deckBuilder.gameObject.SetActive(screen == deckBuilder.gameObject);
            shop.gameObject.SetActive(screen == shop.gameObject);
            if (MusicManager.Instance != null) MusicManager.Instance.Play(screen == shop.gameObject ? MusicTrack.Shop : MusicTrack.Menu);
            if (first != null) Focus(first);
        }

        static void Focus(Selectable target) => EventSystem.current.SetSelectedGameObject(target.gameObject);
    }
}
