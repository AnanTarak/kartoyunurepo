using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The player's fan. The toggle switches between unit cards and spell cards.</summary>
    public sealed class HandView : MonoBehaviour
    {
        [SerializeField] CardView cardPrefab;
        [SerializeField] MatchController controller;
        [SerializeField] RectTransform fan;
        [Tooltip("New cards appear here and glide into the fan.")]
        [SerializeField] Transform drawOrigin;
        [SerializeField] ArenaOverlay overlay;
        [Header("Toggle")]
        [SerializeField] Button toggle;
        [SerializeField] RectTransform toggleKnob;
        [SerializeField] Text unitsLabel;
        [SerializeField] Text spellsLabel;
        [Header("Fan shape")]
        [SerializeField] float spacing = 145;
        [SerializeField] float maxWidth = 780;
        [SerializeField] float degreesPerCard = 3;
        [SerializeField] float hoverLift = 62;
        [Tooltip("How far the toggle knob moves to the side.")]
        [SerializeField] float knobTravel = 14;

        readonly Dictionary<int, HandCard> _cards = new Dictionary<int, HandCard>();
        /// <summary>Card ids of the visible mode, left to right.</summary>
        readonly List<int> _visible = new List<int>();
        int _raisedId;
        MatchView _view;
        CardCatalog _catalog;

        internal Button Toggle => toggle;
        public bool ShowingSpells { get; private set; }
        /// <summary>Sandbox: the match as the other side sees it, whose turn it is. Null: whatever <see cref="Render"/> gets.</summary>
        internal MatchView Instead { get; set; }
        public IEnumerable<HandCard> VisibleCards => _visible.Select(id => _cards[id]);

        /// <summary>Zero for none.</summary>
        public void SetSelected(int id)
        {
            foreach (var card in _cards.Values) card.SetSelected(card.Id == id);
        }

        void Awake() => toggle.onClick.AddListener(() => ShowSpells(!ShowingSpells));

        public void ShowSpells(bool spells)
        {
            ShowingSpells = spells;
            toggleKnob.anchoredPosition = new Vector2(spells ? knobTravel : -knobTravel, 0);
            unitsLabel.color = LabelColor(!spells);
            spellsLabel.color = LabelColor(spells);
            if (_view != null) Render(_view, _catalog);
        }

        /// <summary>Ink on the bright knob, cream on the dark back.</summary>
        static Color LabelColor(bool active) => active ? new Color(0.11f, 0.06f, 0.085f) : new Color(1f, 0.95f, 0.84f, 0.75f);

        public void Render(MatchView view, CardCatalog catalog)
        {
            _view = Instead ?? view;
            _catalog = catalog;
            view = _view;
            _visible.Clear();

            if (ShowingSpells)
            {
                foreach (var spell in view.SpellHand) RenderSpell(spell);
                foreach (var spell in view.Self.SpellCooldown) RenderSpell(spell);
            }
            else
            {
                foreach (var unit in view.Hand)
                {
                    var card = CardFor(unit.Id);
                    card.SetContent(unit, null);
                    card.Card.ShowUnit(catalog.Unit(unit.DefinitionId), unit);
                }
            }

            foreach (int id in _cards.Keys.Except(_visible).ToList())
            {
                Destroy(_cards[id].gameObject);
                _cards.Remove(id);
            }
            StackCards(0);
        }

        void RenderSpell(SpellView spell)
        {
            var card = CardFor(spell.Id);
            card.SetContent(null, spell);
            card.Card.ShowSpell(_catalog.Spell(spell.DefinitionId), spell);
            card.Card.SetDimmed(spell.CooldownLeft > 0);
        }

        HandCard CardFor(int id)
        {
            if (!_cards.TryGetValue(id, out var card))
            {
                card = Instantiate(cardPrefab, fan, false).gameObject.AddComponent<HandCard>();
                card.Init(controller, id);
                card.transform.position = overlay.transform.TransformPoint(
                    overlay.ScreenToLocal(overlay.WorldToScreen(drawOrigin.position)));
                _cards[id] = card;
            }
            _visible.Add(id);
            return card;
        }

        /// <summary>Overlaps the fan left to right, with one card on top.</summary>
        void StackCards(int raisedId)
        {
            _raisedId = raisedId;
            foreach (int id in _visible) _cards[id].transform.SetAsLastSibling();
            if (raisedId != 0) _cards[raisedId].transform.SetAsLastSibling();
        }

        void Update()
        {
            int count = _visible.Count;
            if (count == 0) return;

            int hovered = _visible.Find(id => _cards[id].IsHovered || _cards[id].IsSelected); // 0 when none; card ids start at 1.
            if (hovered != _raisedId && !VisibleCards.Any(c => c.IsDragging)) StackCards(hovered);

            float frames = 0;
            foreach (int id in _visible) frames = Mathf.Max(frames, _cards[id].Card.Outset);
            float step = count > 1 ? Mathf.Min(spacing + 2 * frames, maxWidth / (count - 1)) : 0;
            for (int i = 0; i < count; i++)
            {
                var card = _cards[_visible[i]];
                float offset = i - (count - 1) / 2f;
                if (card.IsHovered || card.IsSelected)
                    card.MoveTo(new Vector2(offset * step, hoverLift), 0, card.IsSelected ? 1.16f : 1.08f);
                else
                    card.MoveTo(new Vector2(offset * step, -offset * offset * 5), -offset * degreesPerCard, 1);
            }
        }
    }
}
