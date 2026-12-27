using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The synergy groups on one side of the board, active ones first. A row under the pointer or in focus explains
    /// itself in the tooltip. Only the rows take the pointer; with no group on the board nothing is there at all.
    /// </summary>
    public sealed class SynergyPanel : MonoBehaviour
    {
        [SerializeField] SynergyRow rowPrefab;
        [SerializeField] SynergyTooltip tooltip;
        [Tooltip("Off: the tooltip opens to the right of the row.")]
        [SerializeField] bool tooltipBelow;

        readonly Dictionary<string, SynergyRow> _rows = new Dictionary<string, SynergyRow>();
        PlayerView _player;
        CardCatalog _catalog;
        SynergyRow _explained;

        /// <summary>From top to bottom.</summary>
        public IEnumerable<SynergyRow> Rows => _rows.Values.OrderBy(r => r.transform.GetSiblingIndex());

        public void Render(PlayerView player, CardCatalog catalog)
        {
            _player = player;
            _catalog = catalog;
            foreach (string id in _rows.Keys.Except(player.Synergies.Select(s => s.GroupId)).ToList())
            {
                _rows[id].gameObject.SetActive(false); // Closes its tooltip.
                Destroy(_rows[id].gameObject);
                _rows.Remove(id);
            }
            for (int i = 0; i < player.Synergies.Count; i++)
            {
                var view = player.Synergies[i];
                var row = RowFor(view.GroupId);
                row.Show(view, catalog.Synergy(view.GroupId));
                row.transform.SetSiblingIndex(i);
            }
            if (_explained != null) Explain(_explained);
        }

        SynergyRow RowFor(string id)
        {
            if (_rows.TryGetValue(id, out var row)) return row;
            row = Instantiate(rowPrefab, transform, false);
            row.Entered += Explain;
            row.Left += r =>
            {
                if (_explained != r) return;
                _explained = null;
                if (tooltip != null) tooltip.Hide(); // Gone first when the scene closes.
            };
            return _rows[id] = row;
        }

        void Explain(SynergyRow row)
        {
            _explained = row;
            var standing = new HashSet<string>(_player.Board.Where(u => u != null).Select(u => u.DefinitionId));
            var members = _catalog.Members(row.Group.Id).OrderBy(m => m.DisplayName, System.StringComparer.Create(TurkishText.Culture, true));
            tooltip.Show(row.Group, row.View, members.Select(m => (m.DisplayName, standing.Contains(m.Id))), (RectTransform)row.transform, tooltipBelow);
        }

        /// <summary>The group just reached a higher tier.</summary>
        public void Pop(string groupId)
        {
            if (_rows.TryGetValue(groupId, out var row)) row.Pop();
        }
    }
}
