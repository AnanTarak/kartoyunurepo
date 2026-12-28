using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// A card in the shop with a tag below it: price, price and what is missing, nothing left to buy, or only from pots. Each tag
    /// has its own words and icon, so nobody has to tell them apart by colour. A unit the player owns shows its upgrades and
    /// copies on a strip.
    /// </summary>
    public sealed class ShopCard : MonoBehaviour
    {
        [SerializeField] DeckCard card;
        [SerializeField] Image plate;
        [SerializeField] Image icon;
        [SerializeField] Text label;
        [SerializeField] Sprite medal;
        [SerializeField] Sprite pot;
        [Header("Units the player owns")]
        [SerializeField] GameObject strip;
        [SerializeField] EliteStars stars;
        [Tooltip("Copies for the next upgrade.")]
        [SerializeField] Text copies;
        [SerializeField] Color copiesMissing;
        [SerializeField] Color copiesReady;
        [Header("Tag colours")]
        [SerializeField] Color affordable;
        [SerializeField] Color affordableText;
        [SerializeField] Color other;
        [SerializeField] Color otherText;

        public CardData Card => card.Card;
        public Button Button => card.Button;
        /// <summary>What the shop would answer now.</summary>
        public BuyResult State { get; private set; }
        internal bool IsSilhouette => card.IsLocked;
        internal string TagText => label.text;
        internal bool ShowsCopies => strip.activeSelf;
        internal string CopiesText => copies.text;
        internal int Elite => stars.Reached;

        public void Init(CardData data, Action<CardData> chosen)
        {
            card.Init(data, chosen);
            card.Inspected += chosen;
        }

        /// <summary>Everything on sale is shown openly: the player must see what the medals are for.</summary>
        public void Show(PlayerProgress progress)
        {
            State = progress.Check(Card);
            bool owned = progress.Unlocks.IsUnlocked(Card), done = State == BuyResult.AlreadyOwned || State == BuyResult.CopiesFull;
            card.SetLocked(State == BuyResult.PotOnly && !owned, elite: Card is PotatoCardData unit ? progress.EliteOf(unit) : 0);
            card.SetDimmed(done);
            ShowCopies(progress, owned ? Card as PotatoCardData : null);
            plate.color = State == BuyResult.Ok ? affordable : other;
            label.color = State == BuyResult.Ok ? affordableText : otherText;
            icon.enabled = !done;
            icon.sprite = State == BuyResult.PotOnly ? pot : medal;
            label.rectTransform.offsetMin = new Vector2(icon.enabled ? 44 : 6, label.rectTransform.offsetMin.y);
            int price = progress.Rules.Shop.PriceOf(Card);
            switch (State)
            {
                case BuyResult.AlreadyOwned: label.text = "✓ Sende"; break;
                case BuyResult.CopiesFull: label.text = "✓ Kopyalar tam"; break;
                case BuyResult.PotOnly: label.text = $"<size=17>{TurkishText.PotOnly}</size>"; break;
                case BuyResult.NotEnoughMedals: label.text = $"{TurkishText.Number(price)}\n<size=16>{TurkishText.Number(price - progress.Medals)} eksik</size>"; break;
                default: label.text = TurkishText.Number(price); break;
            }
        }

        void ShowCopies(PlayerProgress progress, PotatoCardData unit)
        {
            var economy = progress.Rules.Economy;
            strip.SetActive(unit != null && economy.MaxElite > 0);
            if (unit == null) return;
            int elite = progress.EliteOf(unit);
            stars.Show(elite, economy.MaxElite);
            var step = economy.StepAfter(elite);
            copies.gameObject.SetActive(step != null);
            if (step == null) return;
            copies.text = TurkishText.Copies(progress.ExtraCopies(unit), step.copies);
            copies.color = progress.CheckUpgrade(unit) == UpgradeResult.Ok ? copiesReady : copiesMissing;
        }

        public void SetOpen(bool open) => card.SetOpen(open);
    }
}
