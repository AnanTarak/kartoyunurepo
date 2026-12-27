using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The almanac page of a card in the match, as a drawer at the right edge. It pauses nothing and only its own area
    /// takes the pointer. While it is open it follows the unit: damage, shield and poison show as they happen.
    /// </summary>
    public sealed class CardInspectPopup : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] CardPage page;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button close;
        [Header("Data")]
        [SerializeField] CardCollection collection;
        [SerializeField] UnlockRules unlockRules;

        CardCatalog _catalog;
        MatchView _view;
        /// <summary>The unit or spell of the match that is shown. 0: just a card.</summary>
        int _unitId, _spellId;

        public bool IsOpen => panel.activeSelf;
        internal CardPage Page => page;
        internal Button CloseButton => close;

        void Awake()
        {
            close.onClick.AddListener(Close);
            page.CardChosen += ShowCard;
            SetUnlocks(new UnlockState(unlockRules));
            panel.SetActive(false);
        }

        /// <summary>Tests bring their own, so they never read the player's file.</summary>
        internal void SetUnlocks(UnlockState unlocks)
        {
            // What is in the deck is owned, also in a file from before the almanac.
            if (GameFlow.PlayerDeck != null) unlocks.Unlock(GameFlow.PlayerDeck.Units.Cast<CardData>().Concat(GameFlow.PlayerDeck.Spells));
            page.Init(collection, unlocks);
        }

        /// <summary>The match as it is on the screen now.</summary>
        public void Render(MatchView view, CardCatalog catalog)
        {
            _view = view;
            _catalog = catalog;
            if (IsOpen) Refresh();
        }

        public void ShowUnit(int id) => Open(id, 0);

        public void ShowSpell(int id) => Open(0, id);

        void Open(int unitId, int spellId)
        {
            _unitId = unitId;
            _spellId = spellId;
            Refresh();
            panel.SetActive(true);
            scroll.verticalNormalizedPosition = 1;
        }

        void ShowCard(CardData card)
        {
            _unitId = _spellId = 0;
            page.Show(card);
            scroll.verticalNormalizedPosition = 1;
        }

        public void Close() => panel.SetActive(false);

        void Refresh()
        {
            if (_unitId != 0)
            {
                var (unit, place) = Find(_unitId);
                if (unit != null) page.Show(_catalog.Unit(unit.DefinitionId), unit, place);
                else page.Show(page.Card, false); // Back in the draw queue, where nobody can see it.
            }
            else if (_spellId != 0)
            {
                var spell = _view.SpellHand.Concat(_view.Self.SpellCooldown).FirstOrDefault(s => s.Id == _spellId);
                if (spell != null) page.Show(_catalog.Spell(spell.DefinitionId), spell);
            }
        }

        (UnitView unit, string place) Find(int id)
        {
            UnitView In(System.Collections.Generic.IEnumerable<UnitView> units) => units.FirstOrDefault(u => u != null && u.Id == id);

            var unit = In(_view.Self.Board);
            if (unit != null) return (unit, "Senin sahanda");
            unit = In(_view.Opponent.Board);
            if (unit != null) return (unit, "Rakibin sahasında");
            unit = In(_view.Hand);
            if (unit != null) return (unit, "Elinde");
            unit = In(_view.Self.Graveyard);
            if (unit != null) return (unit, $"Mezarlığında, {unit.WaitTurns} tur sonra destene döner");
            unit = In(_view.Opponent.Graveyard);
            return (unit, "Rakibin mezarlığında");
        }
    }
}
