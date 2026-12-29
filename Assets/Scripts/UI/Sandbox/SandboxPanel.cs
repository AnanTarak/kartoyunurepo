using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Lies over a match of the sandbox: says which side is being played, and changes the level of every unit in hand and on
    /// the board while the match goes on. A result of its own, because nothing is paid here.
    /// </summary>
    public sealed class SandboxPanel : MonoBehaviour
    {
        [SerializeField] Button toggle;
        [SerializeField] GameObject drawer;
        [SerializeField] SandboxUnitRow rowPrefab;
        [SerializeField] RectTransform list;
        [Header("Result")]
        [SerializeField] GameObject result;
        [SerializeField] Text resultText;
        [SerializeField] Button again;
        [SerializeField] Button toSetup;

        readonly List<SandboxUnitRow> _rows = new List<SandboxUnitRow>();
        MatchController _match;

        internal bool DrawerOpen => drawer.activeSelf;
        internal bool ResultShown => result.activeSelf;
        internal string TurnText => _match.Hud.Banner.text;
        internal string ResultText => resultText.text;
        internal Button ToggleButton => toggle;
        internal Button AgainButton => again;
        internal Button SetupButton => toSetup;
        internal IEnumerable<SandboxUnitRow> Rows => _rows.Where(r => r.gameObject.activeSelf);

        internal void Init(MatchController match, Action startAgain)
        {
            _match = match;
            toggle.onClick.AddListener(() => drawer.SetActive(!drawer.activeSelf));
            again.onClick.AddListener(() =>
            {
                result.SetActive(false);
                startAgain();
            });
            toSetup.onClick.AddListener(GameFlow.OpenSandbox);
            drawer.SetActive(false);
            result.SetActive(false);
        }

        /// <summary>Both sides are shown openly: there is no rival to hide anything from.</summary>
        internal void Render(MatchView near, MatchView far, CardCatalog catalog)
        {
            _match.Hud.Banner.text = Loc.T(near.ActiveSide == PlayerSide.One ? "sandbox.turnOne" : "sandbox.turnTwo");
            var units = Units(near).Concat(Units(far)).ToArray();
            while (_rows.Count < units.Length)
            {
                var row = Instantiate(rowPrefab, list, false);
                row.Changed += (unit, side, elite) => _match.SetElite(side, unit, elite);
                _rows.Add(row);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(i < units.Length);
                if (i < units.Length) _rows[i].Show(units[i].unit, units[i].side, units[i].onBoard, catalog.Unit(units[i].unit.DefinitionId));
            }
        }

        /// <summary>Whoever has changed sides keeps the level of the deck it came from.</summary>
        static IEnumerable<(UnitView unit, PlayerSide side, bool onBoard)> Units(MatchView view) =>
            view.Self.Board.Where(u => u != null).Select(u => (u, u.Owner, true)).Concat(view.Hand.Select(u => (u, u.Owner, false)));

        void Update()
        {
            foreach (var row in Rows) row.SetInteractable(_match.CanAct);
        }

        internal void ShowResult(PlayerSide? winner)
        {
            resultText.text = Loc.T(winner == PlayerSide.One ? "sandbox.wonOne" : "sandbox.wonTwo");
            result.SetActive(true);
            EventSystem.current.SetSelectedGameObject(again.gameObject);
        }
    }
}
