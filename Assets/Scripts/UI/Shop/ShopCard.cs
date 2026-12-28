using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// A card in the shop with a tag below it: price, price and what is missing, owned, or only from pots. Each tag has its own
    /// words and icon, so nobody has to tell them apart by colour.
    /// </summary>
    public sealed class ShopCard : MonoBehaviour
    {
        [SerializeField] DeckCard card;
        [SerializeField] Image plate;
        [SerializeField] Image icon;
        [SerializeField] Text label;
        [SerializeField] Sprite medal;
        [SerializeField] Sprite pot;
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

        public void Init(CardData data, Action<CardData> chosen)
        {
            card.Init(data, chosen);
            card.Inspected += chosen;
        }

        /// <summary>Everything on sale is shown openly: the player must see what the medals are for.</summary>
        public void Show(BuyResult state, int price, int medals)
        {
            State = state;
            card.SetLocked(state == BuyResult.PotOnly);
            card.SetDimmed(state == BuyResult.AlreadyOwned);
            plate.color = state == BuyResult.Ok ? affordable : other;
            label.color = state == BuyResult.Ok ? affordableText : otherText;
            icon.enabled = state != BuyResult.AlreadyOwned;
            icon.sprite = state == BuyResult.PotOnly ? pot : medal;
            label.rectTransform.offsetMin = new Vector2(icon.enabled ? 44 : 6, label.rectTransform.offsetMin.y);
            switch (state)
            {
                case BuyResult.AlreadyOwned: label.text = "✓ Sende"; break;
                case BuyResult.PotOnly: label.text = $"<size=17>{TurkishText.PotOnly}</size>"; break;
                case BuyResult.NotEnoughMedals: label.text = $"{TurkishText.Number(price)}\n<size=16>{TurkishText.Number(price - medals)} eksik</size>"; break;
                default: label.text = TurkishText.Number(price); break;
            }
        }

        public void SetOpen(bool open) => card.SetOpen(open);
    }
}
