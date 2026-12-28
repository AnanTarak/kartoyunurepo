using System.Linq;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Title screen. Shows one of four screens at a time: start, deck builder, shop, settings, and the
    /// question before starting over. A new player breaks the first
    /// pots before anything else.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        static readonly Color Plain = new Color(1, 0.95f, 0.84f);

        [SerializeField] ProgressionRules progression;
        [Header("Screens")]
        [SerializeField] GameObject startScreen;
        [SerializeField] DeckBuilderView deckBuilder;
        [SerializeField] ShopView shop;
        [SerializeField] GameObject settingsScreen;
        [Header("Start screen")]
        [SerializeField] Button play;
        [SerializeField] Button buildDeck;
        [SerializeField] Button openShop;
        [SerializeField] Button settings;
        [SerializeField] Button quit;
        [SerializeField] Text deckStatus;
        [SerializeField] MedalCounter medals;
        [Tooltip("Padlocks on the buttons that wait for the first pots.")]
        [SerializeField] GameObject[] locks;
        [Header("Settings screen")]
        [SerializeField] Button closeSettings;
        [SerializeField] Button startOver;
        [Header("Question before starting over")]
        [SerializeField] GameObject startOverScreen;
        [SerializeField] Button confirmStartOver;
        [SerializeField] Button cancelStartOver;

        /// <summary>Replaced by tests, so they never touch the player's file.</summary>
        internal DeckStorage Storage { get; set; }
        internal PlayerProgress Progress => GameFlow.Progress(progression);
        internal DeckBuilderView DeckBuilder => deckBuilder;
        internal ShopView Shop => shop;
        internal Button PlayButton => play;
        internal Button DeckButton => buildDeck;
        internal Button ShopButton => openShop;
        internal Button SettingsButton => settings;
        internal Button StartOverButton => startOver;
        internal Button ConfirmStartOverButton => confirmStartOver;
        internal Button CancelStartOverButton => cancelStartOver;
        internal string MedalText => medals.Text;
        internal string DeckStatus => deckStatus.text;

        void Awake()
        {
            Storage = new DeckStorage();
            play.onClick.AddListener(Play);
            buildDeck.onClick.AddListener(OpenDeckBuilder);
            openShop.onClick.AddListener(OpenShop);
            settings.onClick.AddListener(() => Show(settingsScreen, closeSettings));
            closeSettings.onClick.AddListener(ShowStart);
            startOver.onClick.AddListener(() => Show(startOverScreen, cancelStartOver)); // A second Enter must not delete anything.
            cancelStartOver.onClick.AddListener(() => Show(settingsScreen, startOver));
            confirmStartOver.onClick.AddListener(() => GameFlow.StartOver(progression, Storage));
            quit.onClick.AddListener(Application.Quit);
            quit.gameObject.SetActive(!Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer);
            deckBuilder.Closed += ShowStart;
            shop.Closed += ShowStart;
        }

        void Start()
        {
            var page = Progress.StarterDone ? GameFlow.NextPage : MenuPage.Start;
            if (page == MenuPage.DeckBuilder) OpenDeckBuilder();
            else if (page == MenuPage.Shop) OpenShop();
            else ShowStart();
        }

        /// <summary>
        /// The saved deck. Without one, or with one from before the collection that holds cards the player does not own, the
        /// ready deck.
        /// </summary>
        internal DeckData CurrentDeck(out bool isOwn)
        {
            var saved = Storage.Load(progression.Collection);
            isOwn = saved != null && saved.Units.Cast<CardData>().Concat(saved.Spells).All(Progress.Unlocks.IsUnlocked);
            return isOwn ? saved : DeckData.Ready(progression.Collection, Progress.Unlocks);
        }

        internal DeckData CurrentDeck() => CurrentDeck(out _);

        internal void Play()
        {
            if (!Progress.StarterDone)
            {
                Storage.KeepCopy(); // A deck from before the collection. The one built from the pots replaces it.
                GameFlow.OpenHatch();
                return;
            }
            if (!GameFlow.StartMatch(CurrentDeck())) OpenDeckBuilder(); // The builder says what is wrong.
        }

        internal void OpenDeckBuilder()
        {
            Show(deckBuilder.gameObject, null);
            var deck = CurrentDeck(out bool isOwn);
            deckBuilder.Open(deck, !isOwn, Storage, Progress);
        }

        internal void OpenShop()
        {
            Show(shop.gameObject, null);
            shop.Open(Progress);
        }

        internal void ShowStart()
        {
            bool ready = Progress.StarterDone;
            play.GetComponentInChildren<Text>().text = ready ? "Oyna" : "<size=46>Saksıları Kır</size>";
            buildDeck.interactable = openShop.interactable = ready;
            foreach (var padlock in locks) padlock.SetActive(!ready);
            medals.Show(Progress.Medals);
            if (ready) ShowDeck();
            else
            {
                deckStatus.text = $"Önce {Progress.PotsWaiting} saksını kır:\ndeste ve mağaza sonra açılır.";
                deckStatus.color = Plain;
            }
            Show(startScreen, play);
        }

        void ShowDeck()
        {
            var deck = CurrentDeck(out bool isOwn);
            var check = deck.Check();
            string name = isOwn ? "Kendi desten" : "Hazır deste";
            deckStatus.text = $"{name}: {check.Units} birim, {check.Spells} büyü" + (check.IsValid ? "" : "\n" + TurkishText.Describe(check));
            deckStatus.color = check.IsValid ? Plain : new Color(1, 0.72f, 0.55f);
        }

        void Show(GameObject screen, Selectable first)
        {
            startScreen.SetActive(screen == startScreen);
            deckBuilder.gameObject.SetActive(screen == deckBuilder.gameObject);
            shop.gameObject.SetActive(screen == shop.gameObject);
            settingsScreen.SetActive(screen == settingsScreen);
            startOverScreen.SetActive(screen == startOverScreen);
            if (MusicManager.Instance != null) MusicManager.Instance.Play(screen == shop.gameObject ? MusicTrack.Shop : MusicTrack.Menu);
            if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }
}
