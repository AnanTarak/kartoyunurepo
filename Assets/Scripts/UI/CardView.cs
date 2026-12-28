using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The printed side of a card: name and rarity letter, drawing, attack and HP band, quote. The hand shows it on
    /// screen; <see cref="TableCard"/> prints the same prefab on a 3D card.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] Text title;
        [SerializeField] Image rarityBadge;
        [SerializeField] Text rarityLabel;
        [SerializeField] Image artwork;
        [Header("Stat band. Units: attack and HP. Spells: amount and cooldown.")]
        [SerializeField] Image leftIcon;
        [SerializeField] Text leftValue;
        [SerializeField] Image rightIcon;
        [SerializeField] Text rightValue;
        [SerializeField] Sprite sword;
        [SerializeField] Sprite heart;
        [SerializeField] Sprite hourglass;
        [SerializeField] Sprite shield;
        [SerializeField] Sprite poison;
        [SerializeField] Text description;
        [Header("Turn counter: graveyard wait or spell cooldown")]
        [SerializeField] GameObject counter;
        [SerializeField] Text counterLabel;
        [Tooltip("Darkens a card that cannot be used yet.")]
        [SerializeField] GameObject shade;
        [Tooltip("Coloured edge behind the card.")]
        [SerializeField] Image glow;
        [SerializeField] CanvasGroup group;

        // Print colours, readable on paper. The almanac page is paper too.
        internal static readonly Color Ink = new Color(0.12f, 0.09f, 0.07f);
        internal static readonly Color Blood = new Color(0.8f, 0.13f, 0.12f);
        internal static readonly Color Leaf = new Color(0.25f, 0.55f, 0.2f);
        internal static readonly Color Steel = new Color(0.1f, 0.42f, 0.78f);
        internal static readonly Color Venom = new Color(0.72f, 0.07f, 0.32f);
        internal static readonly Color Silhouette = new Color(0.13f, 0.1f, 0.12f);

        public RectTransform Rect => (RectTransform)transform;
        public string RarityText => rarityLabel.text;
        public string AttackText => leftValue.text;
        public string HpText => rightValue.text;
        public string DescriptionText => description.text;
        internal Sprite LeftIcon => leftIcon.sprite;

        public void ShowUnit(PotatoCardData card, UnitView unit)
        {
            ShowFace(card);
            SetStat(leftIcon, leftValue, sword, Ink, unit.Attack, unit.Attack > card.Attack ? Leaf : Ink);
            SetStat(rightIcon, rightValue, heart, Blood, Mathf.Max(0, unit.Hp), unit.Hp < unit.MaxHp ? Blood : unit.MaxHp > card.MaxHp ? Leaf : Ink);
            description.text = UnitText(card);
            SetCounter(0);
        }

        /// <summary>The card as printed, outside a match.</summary>
        public void ShowCard(CardData card)
        {
            if (card is SpellCardData spell)
            {
                ShowSpell(spell, 0);
                return;
            }
            var unit = (PotatoCardData)card;
            ShowFace(unit);
            SetStat(leftIcon, leftValue, sword, Ink, unit.Attack, Ink);
            SetStat(rightIcon, rightValue, heart, Blood, unit.MaxHp, Ink);
            description.text = UnitText(unit);
            SetCounter(0);
        }

        /// <summary>A card the player does not own: its shape, its name and how to get it, nothing else.</summary>
        public void ShowLocked(CardData card, string hint)
        {
            ShowFace(card);
            artwork.color = Silhouette;
            rarityLabel.text = "?";
            rarityBadge.color = Color.gray;
            leftIcon.enabled = rightIcon.enabled = false;
            leftValue.text = rightValue.text = "";
            description.text = hint;
            SetCounter(0);
        }

        public void ShowSpell(SpellCardData card, SpellView spell) => ShowSpell(card, spell.CooldownLeft);

        void ShowSpell(SpellCardData card, int cooldownLeft)
        {
            ShowFace(card);
            var (left, right) = StatIcons(card);
            SetStat(leftIcon, leftValue, left.sprite, left.tint, card.Amount, Ink);
            SetStat(rightIcon, rightValue, right.sprite, right.tint, card.CooldownTurns, Ink);
            description.text = Join(card.Description, card.FlavorQuote);
            SetCounter(cooldownLeft);
        }

        /// <summary>What the two numbers on this card stand for.</summary>
        internal ((Sprite sprite, Color tint) left, (Sprite sprite, Color tint) right) StatIcons(CardData card) =>
            card is SpellCardData spell ? (IconOf(spell), (hourglass, Ink)) : ((sword, Ink), (heart, Blood));

        (Sprite, Color) IconOf(SpellCardData card)
        {
            if (card.Type == CardType.ProjectileSpell) return (sword, Ink);
            switch (card.Effect)
            {
                case SpellEffect.BuffAttack: return (sword, Ink);
                case SpellEffect.ShieldUnit: return (shield, Steel);
                case SpellEffect.PoisonArea: return (poison, Venom);
                default: return (heart, Leaf);
            }
        }

        static void SetStat(Image icon, Text label, Sprite sprite, Color tint, int value, Color textColor)
        {
            icon.sprite = sprite;
            icon.enabled = true;
            icon.color = tint;
            label.text = value.ToString();
            label.color = textColor;
        }

        /// <summary>A plain fighter has nothing to explain, so its card carries just the quote.</summary>
        static string UnitText(PotatoCardData card)
        {
            if (card.PassiveType != PassiveType.None) return Join(card.Description, card.FlavorQuote);
            return Quote(string.IsNullOrWhiteSpace(card.FlavorQuote) ? card.Description : card.FlavorQuote);
        }

        static string Join(string text, string quote) =>
            string.IsNullOrWhiteSpace(quote) ? text : text + "\n" + Quote(quote);

        static string Quote(string text) => string.IsNullOrWhiteSpace(text) ? "" : "<i>“" + text + "”</i>";

        /// <summary>Zero hides the counter.</summary>
        public void SetCounter(int turns)
        {
            counter.SetActive(turns > 0);
            counterLabel.text = turns + "\n<size=13>TUR</size>";
        }

        public void SetDimmed(bool dimmed) => shade.SetActive(dimmed);

        public void SetRaycastTarget(bool value) => group.blocksRaycasts = value;

        /// <summary>Clear hides the coloured edge.</summary>
        public void SetGlow(Color color, float width)
        {
            glow.enabled = color.a > 0;
            glow.color = color;
            glow.rectTransform.offsetMin = Vector2.one * -width;
            glow.rectTransform.offsetMax = Vector2.one * width;
        }

        void ShowFace(CardData card)
        {
            title.text = card.DisplayName;
            artwork.sprite = card.Artwork;
            artwork.enabled = card.Artwork != null;
            artwork.color = Color.white;
            rarityLabel.text = RarityLetter(card.Rarity);
            rarityBadge.color = RarityColor(card.Rarity);
        }

        public static string RarityLetter(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Rare: return "N";
                case Rarity.VeryRare: return "ÇN";
                case Rarity.Legendary: return "E";
                default: return "S";
            }
        }

        public static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Rare: return new Color(0.13f, 0.4f, 0.7f);
                case Rarity.VeryRare: return new Color(0.5f, 0.2f, 0.65f);
                case Rarity.Legendary: return new Color(0.8f, 0.45f, 0.02f);
                default: return new Color(0.3f, 0.27f, 0.24f);
            }
        }
    }
}
