using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>One side's 3D cards on their stands. Index 0 is leftmost, like the rules and the arena.</summary>
    public sealed class BoardRowView : MonoBehaviour
    {
        [Tooltip("Where cards rest. The card lies in the slot's XZ plane.")]
        [SerializeField] Transform[] slots;
        [SerializeField] TableCard[] cards;
        [SerializeField] Vector2 slotSize = new Vector2(1.7f, 2.3f);
        [Tooltip("Rims on empty stands: where a unit may be placed.")]
        [SerializeField] Renderer[] emptyMarks;

        int[] _shownIds;

        public int SlotCount => slots.Length;
        public Transform Slot(int index) => slots[index];
        public TableCard Card(int index) => cards[index];

        public void Render(PlayerView player, CardCatalog catalog)
        {
            if (_shownIds == null) _shownIds = new int[slots.Length];

            for (int i = 0; i < slots.Length; i++)
            {
                var unit = player.Board[i];
                cards[i].gameObject.SetActive(unit != null);
                int id = unit?.Id ?? 0;
                if (unit != null)
                {
                    cards[i].View.ShowUnit(catalog.Unit(unit.DefinitionId), unit);
                    if (id != _shownIds[i]) cards[i].StartCoroutine(cards[i].Seat());
                }
                _shownIds[i] = id;
            }
        }

        public void SetHighlight(int slot, Highlight highlight)
        {
            cards[slot].SetHighlight(highlight);
            bool showMark = highlight != Highlight.None && !cards[slot].gameObject.activeSelf;
            emptyMarks[slot].enabled = showMark;
            if (!showMark) return;
            var block = new MaterialPropertyBlock();
            var color = HighlightStyle.ColorOf(highlight);
            color.a = highlight == Highlight.Available ? 0.22f : 0.6f; // The wood shows through.
            block.SetColor("_Color", color);
            emptyMarks[slot].SetPropertyBlock(block);
        }

        public bool TryPick(Ray ray, out int slot)
        {
            for (slot = 0; slot < slots.Length; slot++)
            {
                var plane = new Plane(slots[slot].up, slots[slot].position);
                if (!plane.Raycast(ray, out float distance)) continue;
                var local = slots[slot].InverseTransformPoint(ray.GetPoint(distance));
                if (Mathf.Abs(local.x) <= slotSize.x / 2 && Mathf.Abs(local.z) <= slotSize.y / 2) return true;
            }
            slot = -1;
            return false;
        }
    }
}
