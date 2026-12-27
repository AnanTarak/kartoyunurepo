using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Face-down 3D cards shown only as a number: the stacked draw queue, or the opponent's hidden hand.
    /// It receives a count, never card data, so it has nothing to leak.
    /// </summary>
    public sealed class CardPileView : MonoBehaviour
    {
        [Tooltip("Cards with their backs to the camera. As many as the count are visible.")]
        [SerializeField] GameObject[] backs;
        [SerializeField] Text label;

        public int Count { get; private set; }

        public void Render(int count)
        {
            Count = count;
            for (int i = 0; i < backs.Length; i++) backs[i].SetActive(i < count);
            label.text = count + " kart";
        }
    }
}
