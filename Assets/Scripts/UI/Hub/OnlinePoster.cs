using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The picture on the online button: with a padlock across it until a run is loaded.</summary>
    public sealed class OnlinePoster : MonoBehaviour
    {
        [SerializeField] GameObject sign;
        [SerializeField] Text signText;
        [SerializeField] Graphic[] potatoes;
        [SerializeField] Color faded = new Color(0.5f, 0.45f, 0.5f);

        internal bool IsLocked => sign.activeSelf;

        public void Show(bool playable)
        {
            sign.SetActive(!playable);
            signText.text = Loc.T("online.locked");
            foreach (var potato in potatoes) potato.color = playable ? Color.white : faded;
        }
    }
}
