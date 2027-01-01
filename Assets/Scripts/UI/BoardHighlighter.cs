using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Shows a <see cref="TargetingPreview"/>: slot rings, figure outlines, table cards, player plaques and the damage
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
            bool near = _view.Self.Side == PlayerSide.One; // In the sandbox the far side plays as well.
            (near ? hud.PlayerPlaque : hud.OpponentPlaque).SetHighlight(Preview.MyPlayer);
            (near ? hud.OpponentPlaque : hud.PlayerPlaque).SetHighlight(Preview.TheirPlayer);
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
                overlay.SetForecast(unit.Id, Forecast(marks[i], unit));
            }
        }

        /// <summary>
        /// Change the unit would see, e.g. "-300". The part its shield takes comes first and in blue. Empty when nothing
        /// would happen to it.
        /// </summary>
        string Forecast(Highlight mark, UnitView unit)
        {
            if (_selection == null) return "";
            if (_selection.IsAttack)
            {
                var attacker = _view.Self.Board[_selection.AttackerSlot];
                return mark == Highlight.Target ? Loss(attacker.Attack, unit) : mark == Highlight.Splash ? Loss(attacker.SplashDamage, unit) : "";
            }
            if (_selection.Spell == null) return mark == Highlight.Splash ? StatColor.Paint("YOK OLUR", StatColor.Damage) : ""; // Board wipe.

            var spell = _catalog.Spell(_selection.Spell.DefinitionId);
            switch (mark)
            {
                case Highlight.Target: return Loss(spell.Amount, unit);
                case Highlight.Splash: return Loss(_selection.Spell.Effect == SpellEffect.PoisonArea ? spell.Amount : spell.SplashDamage, unit);
                case Highlight.Friendly:
                    return StatColor.Paint("+" + spell.Amount, _selection.Spell.Effect == SpellEffect.ShieldUnit ? StatColor.Shield : StatColor.Heal);
                default: return "";
            }
        }

        static string Loss(int damage, UnitView unit)
        {
            damage = unit.Taken(damage); // A unit that is new on the board is spared a share.
            int absorbed = Mathf.Min(damage, unit.Shield);
            string shield = absorbed > 0 ? StatColor.Paint("-" + absorbed, StatColor.Shield) : "";
            string hp = damage > absorbed ? StatColor.Paint("-" + (damage - absorbed), StatColor.Damage) : "";
            return shield != "" && hp != "" ? shield + " " + hp : shield + hp;
        }
    }
}
