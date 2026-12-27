using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Title screen. Shows one of three screens at a time: start, deck builder, settings.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Header("Decks")]
        [SerializeField] CardCollection collection;
        [Tooltip("Played until the player saves a deck of their own.")]
        [SerializeField] DeckData defaultDeck;
        [Tooltip("Which cards start locked. Empty: none.")]
        [SerializeField] UnlockRules unlockRules;
        [Header("Screens")]
        [SerializeField] GameObject startScreen;
        [SerializeField] DeckBuilderView deckBuilder;
        [SerializeField] GameObject settingsScreen;
        [Header("Start screen")]
        [SerializeField] Button play;
        [SerializeField] Button buildDeck;
        [SerializeField] Button settings;
        [SerializeField] Button quit;
        [SerializeField] Text deckStatus;
        [Header("Settings screen")]
        [SerializeField] Button closeSettings;

        /// <summary>Replaced by tests, so they never touch the player's file.</summary>
        internal DeckStorage Storage { get; set; }
        /// <summary>The same goes for this one.</summary>
        internal UnlockState Unlocks { get; set; }
        internal DeckBuilderView DeckBuilder => deckBuilder;
        internal Button PlayButton => play;
        internal string DeckStatus => deckStatus.text;

        void Awake()
        {
            Storage = new DeckStorage();
            Unlocks = new UnlockState(unlockRules);
            play.onClick.AddListener(Play);
            buildDeck.onClick.AddListener(OpenDeckBuilder);
            settings.onClick.AddListener(() => Show(settingsScreen, closeSettings));
            closeSettings.onClick.AddListener(ShowStart);
            quit.onClick.AddListener(Application.Quit);
            quit.gameObject.SetActive(!Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer);
            deckBuilder.Closed += ShowStart;
        }

        void Start()
        {
            if (GameFlow.DeckNeedsWork) OpenDeckBuilder();
            else ShowStart();
        }

        /// <summary>The player's deck, or the default one while there is no saved deck.</summary>
        internal DeckData CurrentDeck()
        {
            var saved = Storage.Load(collection);
            return saved != null ? saved : defaultDeck;
        }

        internal void Play()
        {
            if (!GameFlow.StartMatch(CurrentDeck())) OpenDeckBuilder(); // The builder says what is wrong.
        }

        internal void OpenDeckBuilder()
        {
            Show(deckBuilder.gameObject, null);
            deckBuilder.Open(collection, CurrentDeck(), defaultDeck, Storage, Unlocks);
        }

        internal void ShowStart()
        {
            var deck = CurrentDeck();
            var check = deck.Check();
            string name = deck == defaultDeck ? "Hazır deste" : "Kendi desten";
            deckStatus.text = $"{name}: {check.Units} birim, {check.Spells} büyü" + (check.IsValid ? "" : "\n" + TurkishText.Describe(check));
            deckStatus.color = check.IsValid ? new Color(1, 0.95f, 0.84f) : new Color(1, 0.72f, 0.55f);
            Show(startScreen, play);
        }

        void Show(GameObject screen, Selectable first)
        {
            startScreen.SetActive(screen == startScreen);
            deckBuilder.gameObject.SetActive(screen == deckBuilder.gameObject);
            settingsScreen.SetActive(screen == settingsScreen);
            if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }
}
