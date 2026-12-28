using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// One almanac page: drawing, rarity, numbers, passive, text, synergy groups and the cards that share them. Almanac, shop,
    /// pot scene and the inspect drawer of the match show the same prefab; only the match adds the state of a unit.
    /// </summary>
    public sealed class CardPage : MonoBehaviour
    {
        [Tooltip("Only asked for its icons.")]
        [SerializeField] CardView cardPrefab;
        [Header("Head")]
        [SerializeField] Image artwork;
        [SerializeField] Text title;
        [SerializeField] Image rarityBadge;
        [SerializeField] Text rarityLetter;
        [SerializeField] Text rarityName;
        [SerializeField] GameObject stats;
        [SerializeField] Image leftIcon;
        [SerializeField] Text leftValue;
        [SerializeField] Image rightIcon;
        [SerializeField] Text rightValue;
        [Header("Text")]
        [Tooltip("Where the card is and what is on it. Match only.")]
        [SerializeField] Text state;
        [SerializeField] Text passiveTitle;
        [SerializeField] Text passive;
        [SerializeField] Text description;
        [Header("Synergies")]
        [SerializeField] GameObject synergies;
        [SerializeField] SynergyTag tagPrefab;
        [SerializeField] RectTransform tags;
        [SerializeField] Text tiers;
        [SerializeField] Text membersTitle;
        [SerializeField] CardThumb thumbPrefab;
        [SerializeField] RectTransform members;
        [Tooltip("Off: only the groups themselves, not the cards that share them.")]
        [SerializeField] bool showsMembers = true;
        [Header("Locked card: how to get it")]
        [SerializeField] GameObject source;
        [SerializeField] Image sourceIcon;
        [SerializeField] Text sourceText;
        [SerializeField] Sprite medal;
        [SerializeField] Sprite pot;

        readonly List<SynergyTag> _tags = new List<SynergyTag>();
        readonly List<CardThumb> _thumbs = new List<CardThumb>();
        ProgressionRules _rules;
        Predicate<CardData> _isLocked;

        public CardData Card { get; private set; }
        /// <summary>Shows the silhouette and the name only.</summary>
        public bool IsLocked { get; private set; }

        internal IEnumerable<SynergyTag> Tags => _tags.Where(t => t.gameObject.activeSelf);
        internal IEnumerable<CardThumb> Thumbs => _thumbs.Where(t => t.gameObject.activeSelf);
        internal string StateText => state.text;
        /// <summary>Everything that can be read on the page.</summary>
        internal string Text => string.Join("\n", GetComponentsInChildren<Text>().Select(t => t.text));

        /// <summary>A related card was clicked.</summary>
        public event Action<CardData> CardChosen;

        /// <summary>Cards the player does not own are locked, unless the owner of the page has a rule of its own.</summary>
        public void Init(PlayerProgress progress, Predicate<CardData> isLocked = null)
        {
            _rules = progress.Rules;
            _isLocked = isLocked ?? (card => !progress.Unlocks.IsUnlocked(card));
            Card = null; // Drawn anew next time: other cards may be open now.
        }

        /// <summary>The card as printed. Locked cards keep their secrets.</summary>
        public void Show(CardData card) => Show(card, _isLocked(card));

        /// <summary>A unit of the match with its numbers of this moment. It lies face up, so it is never locked.</summary>
        public void Show(PotatoCardData card, UnitView unit, string place)
        {
            Show(card, false);
            leftValue.text = unit.Attack.ToString();
            leftValue.color = unit.Attack > card.Attack ? CardView.Leaf : CardView.Ink;
            rightValue.text = $"{Mathf.Max(0, unit.Hp)}<size=24> / {unit.MaxHp}</size>";
            rightValue.color = unit.Hp < unit.MaxHp ? CardView.Blood : unit.MaxHp > card.MaxHp ? CardView.Leaf : CardView.Ink;
            ShowState(StateOf(card, unit).Prepend(place));
        }

        /// <summary>A spell in the player's hand.</summary>
        public void Show(SpellCardData card, SpellView spell)
        {
            Show(card, false);
            ShowState(new[] { spell.CooldownLeft > 0 ? $"{spell.CooldownLeft} tur sonra yeniden hazır" : "Elinde, kullanıma hazır" });
        }

        internal void Show(CardData card, bool locked)
        {
            state.gameObject.SetActive(false);
            state.text = "";
            bool samePage = Card == card && IsLocked == locked;
            Card = card;
            IsLocked = locked;

            title.text = card.DisplayName;
            artwork.sprite = card.Artwork;
            artwork.enabled = card.Artwork != null;
            artwork.color = locked ? CardView.Silhouette : Color.white;
            rarityBadge.color = locked ? Color.gray : CardView.RarityColor(card.Rarity);
            rarityLetter.text = locked ? "?" : CardView.RarityLetter(card.Rarity);
            rarityName.text = locked ? "Kilitli" : TurkishText.Describe(card.Rarity);
            stats.SetActive(!locked);
            passiveTitle.gameObject.SetActive(!locked);
            description.gameObject.SetActive(!locked);
            source.SetActive(locked);
            if (locked) ShowSource(card);
            else ShowText(card);
            if (samePage) return; // Keeps the open synergy group while the match goes on.
            ShowSynergies(locked ? new SynergyGroupSO[0] : (card as PotatoCardData)?.SynergyGroups.Where(g => g != null).Distinct().ToArray() ?? new SynergyGroupSO[0]);
        }

        void ShowSource(CardData card)
        {
            bool potOnly = _rules.Shop.SourceOf(card) == UnlockSource.PotOnly;
            sourceIcon.sprite = potOnly ? pot : medal;
            sourceText.text = TurkishText.HowToGet(card, _rules.Shop);
            passive.text = potOnly ? "Bu patates mağazada satılmaz. Kırdığın her saksıdan çıkabilir."
                : card is SpellCardData ? "Henüz koleksiyonunda yok. Mağazadan alabilirsin."
                : "Henüz koleksiyonunda yok. Mağazadan alabilirsin, saksıdan da çıkabilir.";
        }

        void ShowText(CardData card)
        {
            var (left, right) = cardPrefab.StatIcons(card);
            (leftIcon.sprite, leftIcon.color) = left;
            (rightIcon.sprite, rightIcon.color) = right;
            leftValue.color = rightValue.color = CardView.Ink;
            if (card is PotatoCardData unit)
            {
                leftValue.text = unit.Attack.ToString();
                rightValue.text = unit.MaxHp.ToString();
                passiveTitle.text = "Pasif";
                passive.text = TurkishText.Describe(unit.ToDefinition().Passive);
            }
            else if (card is SpellCardData spell)
            {
                leftValue.text = spell.Amount.ToString();
                rightValue.text = spell.CooldownTurns + "<size=24> tur</size>";
                passiveTitle.text = "Etkisi";
                passive.text = TurkishText.Describe(spell.ToDefinition());
            }
            var lines = new[] { card.Description, card.FlavorQuote }.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct();
            description.text = "<i>" + string.Join("\n", lines) + "</i>";
            description.gameObject.SetActive(description.text != "<i></i>");
        }

        // ---- State of a unit in the match ----

        void ShowState(IEnumerable<string> lines)
        {
            state.text = string.Join("\n", lines);
            state.gameObject.SetActive(true);
        }

        static IEnumerable<string> StateOf(PotatoCardData card, UnitView unit)
        {
            if (unit.Shield > 0) yield return StatColor.Paint($"Kalkan: {unit.Shield}", CardView.Steel);
            if (unit.PoisonTurns > 0) yield return StatColor.Paint($"Zehir: {unit.PoisonTurns} tur daha, her tur {unit.PoisonDamage} hasar", CardView.Venom);
            if (unit.BurnTurns > 0) yield return StatColor.Paint($"Yanıyor: {unit.BurnTurns} tur daha", CardView.Blood);
            if (unit.Attack != card.Attack) yield return StatColor.Paint($"Saldırı {unit.Attack - card.Attack:+#;-#} (kartta {card.Attack})", CardView.Leaf);
            if (unit.MaxHp != card.MaxHp) yield return StatColor.Paint($"Azami can {unit.MaxHp - card.MaxHp:+#;-#} (kartta {card.MaxHp})", CardView.Leaf);
        }

        // ---- Synergies ----

        void ShowSynergies(IReadOnlyList<SynergyGroupSO> groups)
        {
            synergies.SetActive(groups.Count > 0);
            while (_tags.Count < groups.Count)
            {
                var tag = Instantiate(tagPrefab, tags, false);
                tag.Opened += Open;
                _tags.Add(tag);
            }
            for (int i = 0; i < _tags.Count; i++)
            {
                _tags[i].gameObject.SetActive(i < groups.Count);
                if (i < groups.Count) _tags[i].Show(groups[i]);
            }
            if (groups.Count > 0) Open(_tags[0]);
        }

        /// <summary>Shows what the group does and who else belongs to it.</summary>
        void Open(SynergyTag tag)
        {
            foreach (var other in _tags) other.SetOpen(other == tag);
            tiers.text = string.Join("\n", tag.Group.Tiers.Select(t => $"<b>{t.requiredUnits} birim</b>  {TurkishText.Describe(t)}"));

            membersTitle.gameObject.SetActive(showsMembers);
            members.gameObject.SetActive(showsMembers);
            if (!showsMembers) return;
            var others = _rules.Collection.Members(tag.Group).Where(u => u != Card)
                .OrderBy(u => u.DisplayName, StringComparer.Create(TurkishText.Culture, true)).ToList();
            membersTitle.text = others.Count > 0 ? "Bu sinerjiyi paylaşanlar" : "Bu sinerjide başka kart yok.";
            members.gameObject.SetActive(others.Count > 0);
            while (_thumbs.Count < others.Count)
            {
                var thumb = Instantiate(thumbPrefab, members, false);
                thumb.Clicked += card => CardChosen?.Invoke(card);
                _thumbs.Add(thumb);
            }
            for (int i = 0; i < _thumbs.Count; i++)
            {
                _thumbs[i].gameObject.SetActive(i < others.Count);
                if (i < others.Count) _thumbs[i].Show(others[i], _isLocked(others[i]));
            }
        }
    }
}
