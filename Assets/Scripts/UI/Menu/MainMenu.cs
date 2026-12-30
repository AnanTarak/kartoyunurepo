using PatatesJoe.Audio;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Title screen. Shows one screen at a time: start, choice of a mode, the save slots and the settings. Everything that
    /// belongs to a run, such as deck and shop, is in the hub.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] ProgressionRules progression;
        [Header("Screens")]
        [SerializeField] GameObject startScreen;
        [SerializeField] SlotScreen slots;
        [SerializeField] GameObject settingsScreen;
        [Header("Start screen")]
        [SerializeField] Button play;
        [SerializeField] Button settings;
        [SerializeField] Button quit;
        [Tooltip("Which run is loaded.")]
        [FormerlySerializedAs("deckStatus")]
        [SerializeField] Text runStatus;
        [SerializeField] MedalCounter medals;
        [SerializeField] LevelPlate level;
        [SerializeField] WaitingPots pots;
        [Header("Choice of a mode")]
        [SerializeField] GameObject modeScreen;
        [SerializeField] Button campaign;
        [SerializeField] Button online;
        [SerializeField] OnlinePoster onlinePoster;
        [SerializeField] OnlinePanel onlinePanel;
        [Tooltip("Everything of this screen but the online window. Switched off while that is open.")]
        [SerializeField] CanvasGroup posters;
        [Tooltip("For developers. Only there in the editor and in development builds.")]
        [SerializeField] Button sandbox;
        [SerializeField] Button closeModes;
        [Header("Settings screen")]
        [SerializeField] Button closeSettings;
        [Tooltip("Leads to the save slots, where a run can be put away.")]
        [SerializeField] Button startOver;

        internal SlotScreen Slots => slots;
        internal OnlinePanel Online => onlinePanel;
        internal OnlinePoster Poster => onlinePoster;
        internal Button PlayButton => play;
        internal Button SettingsButton => settings;
        internal Button StartOverButton => startOver;
        internal GameObject StartScreen => startScreen;
        internal GameObject ModeScreen => modeScreen;
        internal Button CampaignButton => campaign;
        internal Button OnlineButton => online;
        internal Button SandboxButton => sandbox;
        internal Button CloseModesButton => closeModes;
        internal LevelPlate Level => level;
        internal WaitingPots Pots => pots;
        internal string MedalText => medals.Text;
        internal string RunStatus => runStatus.text;

        void Awake()
        {
            SaveSlots.Migrate(progression);
            play.onClick.AddListener(OpenSlots); // The modes of a run are in the hub.
            campaign.onClick.AddListener(OpenSlots);
            online.onClick.AddListener(OpenOnline);
            sandbox.onClick.AddListener(GameFlow.OpenSandbox);
            sandbox.gameObject.SetActive(GameFlow.SandboxAllowed);
            closeModes.onClick.AddListener(ShowStart);
            onlinePanel.RunAsked += OpenSlots;
            onlinePanel.Closed += () =>
            {
                posters.interactable = true;
                Focus(online);
            };
            onlinePanel.gameObject.SetActive(false);
            slots.Closed += ShowStart;
            settings.onClick.AddListener(() => Show(settingsScreen, closeSettings));
            closeSettings.onClick.AddListener(ShowStart);
            startOver.onClick.AddListener(OpenSlots);
            quit.onClick.AddListener(Application.Quit);
            quit.gameObject.SetActive(!Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer);
        }

        void Start() => ShowStart();

        void Update()
        {
            if (BackKey.Pressed) Escape();
        }

        internal void Escape()
        {
            if (slots.gameObject.activeSelf) slots.Escape();
            else if (onlinePanel.IsOpen) onlinePanel.Close();
            else if (modeScreen.activeSelf || settingsScreen.activeSelf) ShowStart();
        }

        internal void OpenModes()
        {
            onlinePanel.gameObject.SetActive(false);
            posters.interactable = true;
            onlinePoster.Show(OnlinePanel.IsPlayable(progression));
            Show(modeScreen, campaign);
        }

        internal void OpenSlots()
        {
            Show(slots.gameObject, null);
            slots.Open(progression);
        }

        void OpenOnline()
        {
            posters.interactable = false;
            onlinePanel.Open(progression);
        }

        /// <summary>The run that was played last in this session stays loaded: online is played with it.</summary>
        internal void ShowStart()
        {
            bool hasRun = GameFlow.HasRun;
            medals.gameObject.SetActive(hasRun);
            level.gameObject.SetActive(hasRun);
            pots.gameObject.SetActive(false);
            if (hasRun)
            {
                var progress = GameFlow.Progress(progression);
                medals.Show(progress.Medals);
                level.Show(progress);
                if (SaveSlots.Run.introDone) pots.Show(progress);
            }
            runStatus.text = hasRun ? Loc.T("slot.loaded", SaveSlots.Active + 1, SlotCard.NameOf(SaveSlots.Run.playerName)) : Loc.T("slot.none");
            Show(startScreen, play);
        }

        void Show(GameObject screen, Selectable first)
        {
            startScreen.SetActive(screen == startScreen);
            modeScreen.SetActive(screen == modeScreen);
            slots.gameObject.SetActive(screen == slots.gameObject);
            settingsScreen.SetActive(screen == settingsScreen);
            if (MusicManager.Instance != null) MusicManager.Instance.Play(MusicTrack.Menu);
            if (first != null) Focus(first);
        }

        static void Focus(Selectable target) => EventSystem.current.SetSelectedGameObject(target.gameObject);
    }
}
