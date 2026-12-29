using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The set-up of the developer's sandbox: a deck out of all cards for each side, Joe included, and the level of every
    /// unit. Nothing of it is saved.
    /// </summary>
    public sealed class SandboxController : MonoBehaviour
    {
        [SerializeField] ProgressionRules progression;
        [Tooltip("Put over the match that is started from here.")]
        [SerializeField] SandboxPanel panelPrefab;
        [SerializeField] SandboxCard cardPrefab;
        [Header("Whose deck")]
        [SerializeField] Button sideOne;
        [SerializeField] Button sideTwo;
        [SerializeField] Text countOne;
        [SerializeField] Text countTwo;
        [Header("Cards")]
        [SerializeField] RectTransform unitGrid;
        [SerializeField] RectTransform spellGrid;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button unitsTab;
        [SerializeField] Button spellsTab;
        [Header("For the whole side")]
        [SerializeField] Button fill;
        [SerializeField] Button clear;
        [SerializeField] Button allLess;
        [SerializeField] Button allMore;
        [Header("Below")]
        [SerializeField] Text message;
        [SerializeField] Button start;
        [SerializeField] Button back;

        readonly List<SandboxCard> _cards = new List<SandboxCard>();
        SandboxMatch _match;

        internal SandboxMatch Match => _match;
        internal PlayerSide Side { get; private set; } = PlayerSide.One;
        internal IReadOnlyList<SandboxCard> Cards => _cards;
        internal Button SideOneButton => sideOne;
        internal Button SideTwoButton => sideTwo;
        internal Button StartButton => start;
        internal Button ClearButton => clear;
        internal Button AllMoreButton => allMore;
        internal string Message => message.text;

        int Highest => progression.Economy.MaxElite;

        void Awake()
        {
            if (!GameFlow.SandboxAllowed) return;
            _match = GameFlow.EnterSandbox();
            _match.Panel = panelPrefab;
            foreach (var side in new[] { PlayerSide.One, PlayerSide.Two })
                if (_match.UnitCount(side) == 0) Fill(side);

            sideOne.onClick.AddListener(() => ShowSide(PlayerSide.One));
            sideTwo.onClick.AddListener(() => ShowSide(PlayerSide.Two));
            unitsTab.onClick.AddListener(() => ShowTab(false));
            spellsTab.onClick.AddListener(() => ShowTab(true));
            fill.onClick.AddListener(() =>
            {
                Fill(Side);
                Refresh();
            });
            clear.onClick.AddListener(() =>
            {
                _match.SetDeck(Side, new CardData[0]);
                Refresh();
            });
            allLess.onClick.AddListener(() => ChangeAll(-1));
            allMore.onClick.AddListener(() => ChangeAll(1));
            start.onClick.AddListener(() => GameFlow.StartSandboxMatch());
            back.onClick.AddListener(GameFlow.OpenMenu);
        }

        void Start()
        {
            if (_match == null)
            {
                GameFlow.OpenMenu(); // In the build of a player nothing leads here.
                return;
            }
            foreach (var data in progression.Collection.InOrder())
            {
                var card = Instantiate(cardPrefab, data is SpellCardData ? spellGrid : unitGrid, false);
                card.Init(data, Toggle, SetElite);
                _cards.Add(card);
            }
            ShowTab(false);
            ShowSide(PlayerSide.One);
            EventSystem.current.SetSelectedGameObject(start.gameObject);
        }

        void Update()
        {
            if (BackKey.Pressed) GameFlow.OpenMenu();
        }

        /// <summary>As many cards as fit, the rarest first.</summary>
        void Fill(PlayerSide side) => _match.SetDeck(side, progression.Collection.InOrder());

        internal void ShowSide(PlayerSide side)
        {
            Side = side;
            sideOne.interactable = side != PlayerSide.One;
            sideTwo.interactable = side != PlayerSide.Two;
            EventSystem.current.SetSelectedGameObject((side == PlayerSide.One ? sideTwo : sideOne).gameObject);
            Refresh();
        }

        void ShowTab(bool spells)
        {
            unitGrid.gameObject.SetActive(!spells);
            spellGrid.gameObject.SetActive(spells);
            scroll.content = spells ? spellGrid : unitGrid;
            scroll.verticalNormalizedPosition = 1;
            unitsTab.interactable = spells;
            spellsTab.interactable = !spells;
            EventSystem.current.SetSelectedGameObject((spells ? unitsTab : spellsTab).gameObject);
        }

        void Toggle(CardData card)
        {
            bool done = _match.Toggle(Side, card);
            Refresh();
            if (!done) message.text = Loc.T("sandbox.full");
        }

        void SetElite(PotatoCardData card, int elite)
        {
            _match.SetElite(Side, card, Mathf.Clamp(elite, 0, Highest));
            Refresh();
        }

        void ChangeAll(int by)
        {
            foreach (var card in _cards.Select(c => c.Card).OfType<PotatoCardData>())
                _match.SetElite(Side, card, Mathf.Clamp(_match.EliteOf(Side, card) + by, 0, Highest));
            Refresh();
        }

        void Refresh()
        {
            foreach (var card in _cards)
                card.Show(_match.Has(Side, card.Card), card.Card is PotatoCardData unit ? _match.EliteOf(Side, unit) : 0, Highest);
            countOne.text = Loc.T("sandbox.count", _match.UnitCount(PlayerSide.One), _match.SpellCount(PlayerSide.One));
            countTwo.text = Loc.T("sandbox.count", _match.UnitCount(PlayerSide.Two), _match.SpellCount(PlayerSide.Two));
            start.interactable = _match.IsReady;
            message.text = _match.IsReady ? Loc.T("sandbox.note") : Loc.T("sandbox.tooFew");
        }
    }
}
