using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Shows a <see cref="TargetingPreview"/>: slot rings, figure outlines, table cards, Nexus plaques and the damage
    /// each unit would take. Hover, selection and target preview all go through here.
    /// </summary>
    public sealed class BoardHighlighter : MonoBehaviour
    {
        [SerializeField] ArenaView arena;
        [SerializeField] MatchHud hud;
        [SerializeField] ArenaOverlay overlay;

        MatchView _view;
        CardCatalog _catalog;
        Selection _selection;
        HoverTarget _hover = HoverTarget.Nothing;
        bool _dirty;

        public TargetingPreview Preview { get; private set; }
        public HoverTarget Hover => _hover;

        public void SetView(MatchView view, CardCatalog catalog)
        {
            _view = view;
            _catalog = catalog;
            _dirty = true;
        }

        public void SetSelection(Selection selection)
        {
            _selection = selection;
            _dirty = true;
        }

        public void SetHover(HoverTarget hover)
        {
            if (_hover.Equals(hover)) return;
            _hover = hover;
            _dirty = true;
        }

        void LateUpdate()
        {
            if (_dirty) Refresh();
        }

        public void Refresh()
        {
            if (_view == null) return;
            _dirty = false;
            Preview = TargetingPreview.Compute(_view, _selection, _hover);
            Show(_view.Self, Preview.Mine);
            Show(_view.Opponent, Preview.Theirs);
            hud.PlayerPlaque.SetHighlight(Preview.MyNexus);
            hud.OpponentPlaque.SetHighlight(Preview.TheirNexus);
        }

        void Show(PlayerView player, Highlight[] marks)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                arena.Slot(player.Side, i).SetHighlight(marks[i]);
                hud.Row(player.Side).SetHighlight(i, marks[i]);
                var unit = player.Board[i];
                if (unit == null) continue;
                if (arena.Figures.TryGetValue(unit.Id, out var figure)) figure.SetHighlight(marks[i]);
                overlay.SetForecast(unit.Id, Forecast(marks[i]));
            }
        }

        /// <summary>Change the unit would see, e.g. "-300". Empty when nothing would happen to it.</summary>
        string Forecast(Highlight mark)
        {
            if (_selection == null) return "";
            if (_selection.IsAttack)
                return mark == Highlight.Target ? "-" + _view.Self.Board[_selection.AttackerSlot].Attack : "";
            if (_selection.Spell == null) return mark == Highlight.Splash ? "YOK OLUR" : ""; // Board wipe.

            var spell = _catalog.Spell(_selection.Spell.DefinitionId);
            switch (mark)
            {
                case Highlight.Target: return "-" + spell.Amount;
                case Highlight.Splash: return "-" + spell.SplashDamage;
                case Highlight.Friendly: return "+" + spell.Amount;
                default: return "";
            }
        }
    }
}
