using System;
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
    /// Deck builder: the collection on the left, the deck on the right. Every card is in the deck once or not at all.
    /// The deck may break <see cref="DeckRules"/> while it is being edited; it can only be saved when it does not.
    /// </summary>
    public sealed class DeckBuilderView : MonoBehaviour
    {
        static readonly Color Good = new Color(0.62f, 0.95f, 0.5f), Bad = new Color(1, 0.62f, 0.45f);

        [Header("Collection")]
        [SerializeField] DeckCard cardPrefab;
        [SerializeField] RectTransform unitGrid;
        [SerializeField] RectTransform spellGrid;
        [SerializeField] ScrollRect collectionScroll;
        [SerializeField] Button unitsTab;
        [SerializeField] Button spellsTab;
        [Header("Deck")]
        [Tooltip("Button with a label. One per card in the deck, a click takes the card out.")]
        [SerializeField] Button rowPrefab;
        [SerializeField] RectTransform rows;
        [SerializeField] Text unitCount;
        [SerializeField] Text spellCount;
        [SerializeField] Text message;
        [Header("Buttons")]
        [SerializeField] Button save;
        [SerializeField] Button clear;
        [SerializeField] Button useDefault;
        [SerializeField] Button back;
        [Header("Almanac")]
        [SerializeField] AlmanacController almanac;
        [SerializeField] Button openAlmanac;
        [Header("Leaving with unsaved changes")]
        [Tooltip("Everything but the question and the almanac. Switched off while one of them is open.")]
        [SerializeField] CanvasGroup content;
        [SerializeField] GameObject confirmPanel;
        [SerializeField] Button confirmLeave;
        [SerializeField] Button confirmStay;

        readonly List<CardData> _deck = new List<CardData>();
        readonly List<DeckCard> _cards = new List<DeckCard>();
        readonly List<Button> _rows = new List<Button>();
        CardCollection _collection;
        DeckStorage _storage;
        PlayerProgress _progress;
        /// <summary>A ready deck was put together for the player and is not on the disk yet. Leaving loses nothing.</summary>
        bool _isNew;
        bool _changed;

        /// <summary>The player left the builder.</summary>
        public event Action Closed;

        internal IReadOnlyList<DeckCard> Cards => _cards;
        internal IReadOnlyList<CardData> Deck => _deck;
        internal Button SaveButton => save;
        internal Button BackButton => back;
        internal bool AsksBeforeLeaving => confirmPanel.activeSelf;
        internal AlmanacController Almanac => almanac;
        internal Button AlmanacButton => openAlmanac;
        internal string Message => message.text;
        internal string UnitCountText => unitCount.text;

        void Awake()
        {
            unitsTab.onClick.AddListener(() => ShowTab(false));
            spellsTab.onClick.AddListener(() => ShowTab(true));
            save.onClick.AddListener(Save);
            clear.onClick.AddListener(() => Replace(Enumerable.Empty<CardData>()));
            useDefault.onClick.AddListener(() => Replace(CardsOf(DeckData.Ready(_collection, _progress.Unlocks))));
            back.onClick.AddListener(Leave);
            confirmLeave.onClick.AddListener(() => Closed?.Invoke());
            openAlmanac.onClick.AddListener(() => OpenAlmanac(null));
            almanac.Closed += () =>
            {
                ShowContent(true);
                DrawCards(); // One may have been upgraded there.
                Refresh();
                Focus(openAlmanac);
            };
            confirmStay.onClick.AddListener(() =>
            {
                ShowConfirm(false);
                Focus(back);
            });
        }

        /// <summary>isNew: the deck is a ready one that the player has never saved.</summary>
        public void Open(DeckData deck, bool isNew, DeckStorage storage, PlayerProgress progress)
        {
            _storage = storage;
            _progress = progress;
            _isNew = isNew;
            if (_collection != progress.Rules.Collection) BuildCollection(progress.Rules.Collection);
            DrawCards();
            almanac.gameObject.SetActive(false);
            ShowContent(true);
            _deck.Clear();
            _deck.AddRange(CardsOf(deck));
            _changed = false;
            ShowConfirm(false);
            ShowTab(false);
            Refresh();
            if (save.interactable) Focus(save);
        }

        void DrawCards()
        {
            foreach (var card in _cards)
                card.SetLocked(!_progress.Unlocks.IsUnlocked(card.Card), TurkishText.HowToGet(card.Card, _progress.Rules.Shop),
                    card.Card is PotatoCardData unit ? _progress.EliteOf(unit) : 0);
        }

        static IEnumerable<CardData> CardsOf(DeckData deck) => deck.Units.Cast<CardData>().Concat(deck.Spells).Distinct();

        void BuildCollection(CardCollection collection)
        {
            _collection = collection;
            foreach (var card in _cards) Destroy(card.gameObject);
            _cards.Clear();
            foreach (var card in collection.InOrder())
            {
                var item = Instantiate(cardPrefab, card is SpellCardData ? spellGrid : unitGrid, false);
                item.Init(card, Click);
                item.Inspected += OpenAlmanac;
                _cards.Add(item);
            }
        }

        void ShowTab(bool spells)
        {
            unitGrid.gameObject.SetActive(!spells);
            spellGrid.gameObject.SetActive(spells);
            collectionScroll.content = spells ? spellGrid : unitGrid;
            collectionScroll.verticalNormalizedPosition = 1;
            unitsTab.interactable = spells;
            spellsTab.interactable = !spells;
            Focus(_cards.FirstOrDefault(c => c.Card.Type != CardType.Unit == spells)?.Button);
        }

        static void Focus(Selectable target)
        {
            if (target != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        void Click(CardData card)
        {
            if (_progress.Unlocks.IsUnlocked(card))
            {
                Toggle(card);
                return;
            }
            message.text = $"{card.DisplayName} kilitli. {TurkishText.HowToGet(card, _progress.Rules.Shop)}.";
            message.color = Bad;
        }

        /// <summary>The deck stays as it is meanwhile, saved or not.</summary>
        internal void OpenAlmanac(CardData card)
        {
            ShowContent(false);
            almanac.Open(_progress, card);
        }

        void ShowContent(bool show)
        {
            content.alpha = show ? 1 : 0;
            content.interactable = show;
        }

        internal void Toggle(CardData card)
        {
            if (!_deck.Remove(card)) _deck.Add(card);
            _changed = true;
            Refresh();
        }

        void Replace(IEnumerable<CardData> cards)
        {
            _deck.Clear();
            _deck.AddRange(cards);
            _changed = true;
            Refresh();
        }

        DeckCheck Check() => DeckRules.Check(_deck.Count(c => c is PotatoCardData), _deck.Count(c => c is SpellCardData));

        void Refresh()
        {
            foreach (var card in _cards) card.SetInDeck(_deck.Contains(card.Card));
            RefreshRows();

            var check = Check();
            unitCount.text = $"{(check.UnitsValid ? "✓" : "!")}  Birim: {check.Units}  <size=22>({DeckRules.MinUnits}–{DeckRules.MaxUnits})</size>";
            unitCount.color = check.UnitsValid ? Good : Bad;
            spellCount.text = $"{(check.SpellsValid ? "✓" : "!")}  Büyü: {check.Spells}  <size=22>({DeckRules.MinSpells}–{DeckRules.MaxSpells})</size>";
            spellCount.color = check.SpellsValid ? Good : Bad;
            save.interactable = check.IsValid && (_changed || _isNew);
            message.text = !check.IsValid ? TurkishText.Describe(check)
                : _changed ? "Deste hazır, kaydedebilirsin."
                : _isNew ? "İlk desten hazır! Kaydet ya da değiştir." : "Deste geçerli.";
            message.color = check.IsValid ? Good : Bad;
        }

        void RefreshRows()
        {
            var sorted = _deck.OrderBy(c => c is SpellCardData).ThenBy(c => c.DisplayName, StringComparer.Create(TurkishText.Culture, true)).ToList();
            while (_rows.Count < sorted.Count) _rows.Add(Instantiate(rowPrefab, rows, false));
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(i < sorted.Count);
                if (i >= sorted.Count) continue;
                var card = sorted[i];
                _rows[i].GetComponentInChildren<Text>().text = card is SpellCardData ? card.DisplayName + "  <size=18>(büyü)</size>" : card.DisplayName;
                _rows[i].onClick.RemoveAllListeners();
                _rows[i].onClick.AddListener(() => Toggle(card));
            }
        }

        void Save()
        {
            var deck = DeckData.Create(_deck.OfType<PotatoCardData>(), _deck.OfType<SpellCardData>());
            bool saved;
            try
            {
                saved = _storage.Save(deck);
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
                message.text = "Deste diske yazılamadı.";
                message.color = Bad;
                return;
            }
            finally
            {
                Destroy(deck);
            }
            if (!saved) return;
            _changed = _isNew = false;
            Refresh();
            Focus(back);
        }

        void Leave()
        {
            if (!_changed)
            {
                Closed?.Invoke();
                return;
            }
            ShowConfirm(true);
            Focus(confirmStay);
        }

        void ShowConfirm(bool show)
        {
            confirmPanel.SetActive(show);
            content.interactable = !show;
        }
    }
}
