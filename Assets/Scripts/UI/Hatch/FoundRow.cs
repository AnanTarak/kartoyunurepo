using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The potatoes found so far, one small picture each, and a question mark for every pot that is still whole.</summary>
    public sealed class FoundRow : MonoBehaviour
    {
        [SerializeField] GameObject[] slots;
        [Tooltip("Picture and rarity. Hidden while the pot is whole.")]
        [SerializeField] GameObject[] papers;
        [SerializeField] Image[] pictures;
        [SerializeField] Image[] badges;
        [SerializeField] Text[] letters;
        [SerializeField] GameObject[] unknown;

        internal int Filled => papers.Count(p => p.activeInHierarchy);

        /// <summary>Total: pots of this visit, broken or not. When there are more than places, the last ones show.</summary>
        public void Show(IReadOnlyList<PotatoCardData> found, int total)
        {
            int end = Mathf.Min(total, Mathf.Max(slots.Length, found.Count + 1)); // The next pot is always in sight.
            int skip = Mathf.Max(0, end - slots.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                var card = skip + i < found.Count ? found[skip + i] : null;
                slots[i].SetActive(skip + i < total);
                unknown[i].SetActive(card == null);
                papers[i].SetActive(card != null);
                if (card == null) continue;
                pictures[i].sprite = card.Artwork;
                pictures[i].enabled = card.Artwork != null;
                badges[i].color = CardView.RarityColor(card.Rarity);
                letters[i].text = CardView.RarityLetter(card.Rarity);
            }
        }
    }
}
