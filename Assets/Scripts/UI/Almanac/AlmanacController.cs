using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The almanac over the deck builder: every card of the game on the left, the page of the chosen one on the right.
    /// Only reads: neither the deck nor the collection changes here.
    /// </summary>
    public sealed class AlmanacController : MonoBehaviour
    {
        [SerializeField] DeckCard cardPrefab;
        [SerializeField] RectTransform unitGrid;
        [SerializeField] RectTransform spellGrid;
        [SerializeField] ScrollRect listScroll;
        [SerializeField] Button unitsTab;
        [SerializeField] Button spellsTab;
        [Tooltip("How many cards are open.")]
        [SerializeField] Text count;
        [SerializeField] CardPage page;
        [SerializeField] ScrollRect pageScroll;
        [SerializeField] Button back;

        readonly List<DeckCard> _cards = new List<DeckCard>();
        CardCollection _collection;

        public event Action Closed;

        public bool IsOpen => gameObject.activeSelf;
        internal IReadOnlyList<DeckCard> Cards => _cards;
        internal CardPage Page => page;
        internal Button BackButton => back;
        internal string CountText => count.text;

        void Awake()
        {
            unitsTab.onClick.AddListener(() => Choose(First(false)));
            spellsTab.onClick.AddListener(() => Choose(First(true)));
            back.onClick.AddListener(Close);
            page.CardChosen += Choose;
        }

        /// <summary>Opens on this card, or on the first one.</summary>
        public void Open(PlayerProgress progress, CardData card = null)
        {
            gameObject.SetActive(true);
            page.Init(progress);
            var collection = progress.Rules.Collection;
            if (_collection != collection) BuildList(collection);
            foreach (var item in _cards) item.SetLocked(!progress.Unlocks.IsUnlocked(item.Card), TurkishText.HowToGet(item.Card, progress.Rules.Shop));
            count.text = $"{_cards.Count(c => !c.IsLocked)} / {_cards.Count} kart açık";
            Choose(card != null ? card : First(false));
        }

        void BuildList(CardCollection collection)
        {
            _collection = collection;
            foreach (var item in _cards) Destroy(item.gameObject);
            _cards.Clear();
            foreach (var card in collection.InOrder())
            {
                var item = Instantiate(cardPrefab, card is SpellCardData ? spellGrid : unitGrid, false);
                item.Init(card, Choose);
                item.Inspected += Choose;
                _cards.Add(item);
            }
        }

        CardData First(bool spells) => _cards.First(c => c.Card is SpellCardData == spells).Card;

        internal void Choose(CardData card)
        {
            bool spells = card is SpellCardData;
            if (unitGrid.gameObject.activeSelf == spells || listScroll.content != (spells ? spellGrid : unitGrid))
            {
                unitGrid.gameObject.SetActive(!spells);
                spellGrid.gameObject.SetActive(spells);
                listScroll.content = spells ? spellGrid : unitGrid;
                listScroll.verticalNormalizedPosition = 1;
            }
            unitsTab.interactable = spells;
            spellsTab.interactable = !spells;

            page.Show(card);
            pageScroll.verticalNormalizedPosition = 1;
            foreach (var item in _cards) item.SetOpen(item.Card == card);
            // Also scrolls the list to the card when it was chosen on the page. That needs its final place.
            Canvas.ForceUpdateCanvases();
            EventSystem.current.SetSelectedGameObject(_cards.First(c => c.Card == card).Button.gameObject);
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        public void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
