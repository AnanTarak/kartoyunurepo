using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The shop: every card on the left, the chosen one or the pot on the right. Units the player owns are sold again as copies,
    /// and can be upgraded on their page. It asks before it pays. What something costs
    /// and whether it may be bought is up to <see cref="PlayerProgress"/>.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        static readonly Color Good = new Color(0.62f, 0.95f, 0.5f), Bad = new Color(1, 0.62f, 0.45f), Plain = new Color(1, 0.95f, 0.84f);

        [SerializeField] MedalCounter medals;
        [Header("Goods")]
        [SerializeField] ShopCard cardPrefab;
        [SerializeField] RectTransform unitGrid;
        [SerializeField] RectTransform spellGrid;
        [SerializeField] ScrollRect listScroll;
        [SerializeField] Button unitsTab;
        [SerializeField] Button spellsTab;
        [SerializeField] Button potButton;
        [SerializeField] Text potLabel;
        [SerializeField] Text potPrice;
        [Tooltip("Frame around the pot while its page is open.")]
        [SerializeField] Graphic potFrame;
        [Header("What is chosen")]
        [SerializeField] ScrollRect pageScroll;
        [SerializeField] CardPage page;
        [SerializeField] PotOffer pot;
        [SerializeField] Image statusIcon;
        [SerializeField] Text status;
        [SerializeField] Sprite medalIcon;
        [SerializeField] Sprite potIcon;
        [SerializeField] Button buy;
        [SerializeField] Button back;
        [Header("Question before paying")]
        [Tooltip("Everything but the question. Switched off while it is open.")]
        [SerializeField] CanvasGroup content;
        [SerializeField] GameObject question;
        [SerializeField] Text questionText;
        [SerializeField] Button yes;
        [SerializeField] Button no;
        [Header("Sound")]
        [SerializeField] AudioManager audioManager;
        [SerializeField] HatchSounds sounds;

        readonly List<ShopCard> _cards = new List<ShopCard>();
        PlayerProgress _progress;
        /// <summary>Null: the pot.</summary>
        CardData _chosen;
        Vector2 _statusHome;
        bool _leaving;

        /// <summary>The player left the shop.</summary>
        public event Action Closed;

        internal IReadOnlyList<ShopCard> Cards => _cards;
        internal CardPage Page => page;
        internal PotOffer Pot => pot;
        internal Button PotButton => potButton;
        internal Button BuyButton => buy;
        internal Button BackButton => back;
        internal Button YesButton => yes;
        internal Button NoButton => no;
        internal bool Asks => question.activeSelf;
        internal string Status => status.text;
        internal string MedalText => medals.Text;
        ShopRules Rules => _progress.Rules.Shop;
        int Price => _chosen != null ? Rules.PriceOf(_chosen) : Rules.PotPrice;

        void Awake()
        {
            _statusHome = status.rectTransform.anchoredPosition;
            unitsTab.onClick.AddListener(() => ShowTab(false));
            spellsTab.onClick.AddListener(() => ShowTab(true));
            potButton.onClick.AddListener(() => Choose(null));
            page.CardChosen += Choose;
            page.Upgraded += _ => ShowUpgraded();
            pot.CardChosen += Choose;
            pot.BreakAsked += GameFlow.OpenHatch;
            buy.onClick.AddListener(AskToBuy);
            yes.onClick.AddListener(Pay);
            no.onClick.AddListener(() => Ask(false));
            back.onClick.AddListener(() => Closed?.Invoke());
        }

        /// <summary>Opens on the pot, with the focus on the first card.</summary>
        public void Open(PlayerProgress progress)
        {
            gameObject.SetActive(true);
            if (_progress != progress) BuildList(progress);
            Ask(false);
            medals.Show(progress.Medals);
            // Cards on sale have nothing to hide.
            page.Init(progress, card => progress.Check(card) == BuyResult.PotOnly && !progress.Unlocks.IsUnlocked(card));
            Refresh();
            Choose(null);
            ShowTab(false);
        }

        void BuildList(PlayerProgress progress)
        {
            _progress = progress;
            foreach (var card in _cards) Destroy(card.gameObject);
            _cards.Clear();
            foreach (var card in progress.Rules.Collection.InOrder().Where(c => !CardSource.IsStory(c)))
            {
                var item = Instantiate(cardPrefab, card is SpellCardData ? spellGrid : unitGrid, false);
                item.Init(card, Choose);
                _cards.Add(item);
            }
        }

        /// <summary>
        /// What is new comes first, then copies, and what cannot be bought last. Sorted here only, so that nothing jumps after a
        /// purchase.
        /// </summary>
        void ShowTab(bool spells)
        {
            var sorted = _cards.Where(c => c.Card is SpellCardData == spells)
                .OrderBy(Place).ToArray();
            foreach (var card in sorted) card.transform.SetAsLastSibling();
            ShowGrid(spells);
            listScroll.verticalNormalizedPosition = 1;
            Focus(sorted[0].Button);
        }

        static int Place(ShopCard card)
        {
            switch (card.State)
            {
                case BuyResult.AlreadyOwned:
                case BuyResult.CopiesFull: return 3;
                case BuyResult.PotOnly: return 2;
                default: return card.ShowsCopies ? 1 : 0;
            }
        }

        void ShowGrid(bool spells)
        {
            unitGrid.gameObject.SetActive(!spells);
            spellGrid.gameObject.SetActive(spells);
            listScroll.content = spells ? spellGrid : unitGrid;
            unitsTab.interactable = spells;
            spellsTab.interactable = !spells;
        }

        /// <summary>Null chooses the pot. Choosing the same card again goes on to the button, the short way for the keyboard.</summary>
        internal void Choose(CardData card)
        {
            if (card != null && CardSource.IsStory(card)) return; // Seen among the members of a group, but not sold.
            bool again = card == _chosen;
            _chosen = card;
            page.gameObject.SetActive(card != null);
            pot.gameObject.SetActive(card == null);
            pageScroll.content = (RectTransform)(card != null ? page.transform : pot.transform);
            pageScroll.verticalNormalizedPosition = 1;
            if (card != null) ShowGrid(card is SpellCardData);
            potFrame.enabled = card == null;
            foreach (var item in _cards) item.SetOpen(item.Card == card);
            ShowChosen();
            Canvas.ForceUpdateCanvases(); // The list scrolls to the card, which needs its final place.
            Focus(again && buy.interactable ? buy : card != null ? Item(card).Button : potButton);
        }

        ShopCard Item(CardData card) => _cards.First(c => c.Card == card);

        void Refresh()
        {
            foreach (var card in _cards) card.Show(_progress);
            int waiting = _progress.PotsWaiting;
            string line = waiting > 0 ? waiting + " tanesi kırılmayı bekliyor"
                : _progress.UnitsInPots.Any() ? "içinden bir patates ya da kopyası çıkar" : "bütün kopyalar tamam";
            potLabel.text = $"Saksı  <size=23>{line}</size>";
            potPrice.text = TurkishText.Number(Rules.PotPrice);
            pot.Show(_progress);
        }

        BuyResult CheckChosen() => _chosen != null ? _progress.Check(_chosen) : _progress.CheckPot();

        void ShowChosen()
        {
            if (_chosen != null) page.Show(_chosen);
            ShowStatus();
        }

        void ShowStatus()
        {
            var result = CheckChosen();
            buy.interactable = result == BuyResult.Ok || result == BuyResult.NotEnoughMedals; // The latter says what is missing.
            bool done = result == BuyResult.AlreadyOwned || result == BuyResult.CopiesFull;
            statusIcon.enabled = !done;
            statusIcon.sprite = result == BuyResult.PotOnly ? potIcon : medalIcon;
            status.rectTransform.anchoredPosition = _statusHome;
            status.color = result == BuyResult.NotEnoughMedals ? Bad : done ? Good : Plain;
            switch (result)
            {
                case BuyResult.PotOnly: status.text = TurkishText.PotOnly; break;
                case BuyResult.NotEnoughMedals: status.text = $"{TurkishText.Medals(Price)}, {TurkishText.Number(Price - _progress.Medals)} eksik"; break;
                case BuyResult.AlreadyOwned:
                    status.text = _chosen != null ? "✓ Koleksiyonunda" : "✓ Bütün patatesler sende";
                    break;
                case BuyResult.CopiesFull:
                    status.text = _chosen != null ? "✓ Alınacak kopya kalmadı"
                        : _progress.PotsWaiting > 0 ? "Kalanların hepsi bekleyen saksılarda" : "✓ Bütün kopyalar tamam";
                    break;
                default: status.text = TurkishText.Medals(Price); break;
            }
        }

        // ---- Buying ----

        void AskToBuy()
        {
            if (CheckChosen() == BuyResult.NotEnoughMedals)
            {
                audioManager.Play(sounds.Refused);
                status.text = $"{TurkishText.Number(Price - _progress.Medals)} eksik. Maç oynadıkça kazanırsın.";
                StopAllCoroutines();
                StartCoroutine(Tween.Run(0.3f, t => status.rectTransform.anchoredPosition = _statusHome + Vector2.right * (Mathf.Sin(t * 30) * 10 * (1 - t))));
                return;
            }
            string name = _chosen == null ? "Bir saksı" : _progress.Unlocks.IsUnlocked(_chosen) ? _chosen.DisplayName + " kopyası" : _chosen.DisplayName;
            questionText.text = $"{name} alınsın mı?\n<size=26>{TurkishText.Medals(Price)} ödersin, {TurkishText.Number(_progress.Medals - Price)} kalır.</size>";
            Ask(true);
        }

        /// <summary>The focus starts on "no", so that a double click or a second Enter buys nothing.</summary>
        void Ask(bool open)
        {
            question.SetActive(open);
            content.interactable = !open;
            Focus(open ? no : buy);
        }

        void Pay()
        {
            Ask(false);
            if ((_chosen != null ? _progress.Buy(_chosen) : _progress.BuyPot()) != BuyResult.Ok) return;
            audioManager.Play(sounds.Purchase);
            var counting = medals.CountTo(_progress.Medals);
            Refresh();
            ShowChosen();
            if (_chosen != null) Focus(Item(_chosen).Button); // One more Enter must not start on the next copy.
            else StartCoroutine(GoToPot(counting));
        }

        /// <summary>A new level may have paid medals and a pot. The page is drawn already and says so.</summary>
        void ShowUpgraded()
        {
            medals.CountTo(_progress.Medals);
            Refresh();
            ShowStatus();
            Focus(Item(_chosen).Button); // The button may be gone or asleep now.
        }

        /// <summary>The pot is paid for and saved. Whoever quits now finds it waiting.</summary>
        IEnumerator GoToPot(Coroutine counting)
        {
            _leaving = true;
            content.interactable = false;
            yield return counting;
            GameFlow.OpenHatch();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
        }

        internal void Escape()
        {
            if (_leaving) return;
            if (Asks) Ask(false);
            else Closed?.Invoke();
        }

        static void Focus(Selectable target) => EventSystem.current.SetSelectedGameObject(target.gameObject);
    }
}
