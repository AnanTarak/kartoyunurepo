using System.Collections.Generic;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>The player's dead units as 3D cards on the grave, each with the turns left until it rejoins the draw queue.</summary>
    public sealed class GraveyardView : MonoBehaviour
    {
        [SerializeField] TableCard cardPrefab;
        [SerializeField] Transform pile;
        [SerializeField] float cardScale = 0.86f;
        [Tooltip("Largest distance between neighbouring cards on the ground (X, Z).")]
        [SerializeField] Vector2 maxStep = new Vector2(0.4f, -0.34f);
        [Tooltip("Space the whole fan of cards may use (X, Z).")]
        [SerializeField] Vector2 area = new Vector2(0.75f, 0.75f);

        readonly List<TableCard> _cards = new List<TableCard>();

        public int ShownCount { get; private set; }

        public void Render(IReadOnlyList<UnitView> graveyard, CardCatalog catalog)
        {
            ShownCount = graveyard.Count;
            while (_cards.Count < graveyard.Count) _cards.Add(Instantiate(cardPrefab, pile, false));

            // Squeeze the overlap so any number of cards stays on the grave.
            int gaps = Mathf.Max(1, graveyard.Count - 1);
            var step = new Vector2(Mathf.Min(maxStep.x, area.x / gaps), Mathf.Max(maxStep.y, -area.y / gaps));

            for (int i = 0; i < _cards.Count; i++)
            {
                bool used = i < graveyard.Count;
                _cards[i].gameObject.SetActive(used);
                if (!used) continue;

                var unit = graveyard[i];
                _cards[i].View.ShowUnit(catalog.Unit(unit.DefinitionId), unit);
                _cards[i].View.SetCounter(unit.WaitTurns);
                var offset = step * (i - (graveyard.Count - 1) / 2f);
                _cards[i].transform.localScale = Vector3.one * cardScale;
                _cards[i].transform.localPosition = new Vector3(offset.x, i * 0.045f, offset.y);
                _cards[i].transform.localRotation = Quaternion.Euler(0, (i % 3 - 1) * 5, 0);
            }
        }
    }
}
