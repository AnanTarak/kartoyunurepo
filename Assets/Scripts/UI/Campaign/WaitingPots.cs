using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The way to pots that are left of the first run, paid for or came with a new level. Only there while one is waiting.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class WaitingPots : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Text label;

        internal Button Button => button;
        internal string Text => label.text;

        void Awake() => button.onClick.AddListener(GameFlow.OpenHatch);

        public void Show(PlayerProgress progress)
        {
            int waiting = progress.PotsWaiting;
            gameObject.SetActive(waiting > 0);
            label.text = waiting + " Saksı Kır";
        }
    }
}
