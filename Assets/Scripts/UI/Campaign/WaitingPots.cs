using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The way to pots that are paid for or came with a new level. Only there while one is waiting.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class WaitingPots : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Text label;

        internal Button Button => button;
        internal string Text => label.text;

        void Awake() => button.onClick.AddListener(GameFlow.OpenHatch);

        /// <summary>The first pots have the large button of the start screen.</summary>
        public void Show(PlayerProgress progress)
        {
            int waiting = progress.StarterDone ? progress.PotsWaiting : 0;
            gameObject.SetActive(waiting > 0);
            label.text = waiting + " Saksı Kır";
        }
    }
}
