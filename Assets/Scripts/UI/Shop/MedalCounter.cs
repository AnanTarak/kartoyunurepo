using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The player's medals beside their icon. Knows no rules: whoever shows it tells it the number.</summary>
    public sealed class MedalCounter : MonoBehaviour
    {
        [SerializeField] Text label;
        [Tooltip("Jumps while the number runs.")]
        [SerializeField] RectTransform icon;
        [SerializeField, Min(0)] float countTime = 0.6f;

        int _medals;

        internal string Text => label.text;

        public void Show(int medals)
        {
            StopAllCoroutines();
            Rest(medals);
        }

        /// <summary>Runs up or down to the new number. The object must be active.</summary>
        public Coroutine CountTo(int medals)
        {
            StopAllCoroutines();
            int from = _medals;
            _medals = medals;
            return StartCoroutine(Tween.Run(countTime, t =>
            {
                label.text = TurkishText.Number(Mathf.RoundToInt(Mathf.Lerp(from, medals, Tween.EaseOut(t))));
                icon.localScale = Vector3.one * (1 + 0.25f * Tween.Arc(t));
            }));
        }

        void OnDisable() => Rest(_medals); // The screen may close half way.

        void Rest(int medals)
        {
            _medals = medals;
            label.text = TurkishText.Number(medals);
            icon.localScale = Vector3.one;
        }
    }
}
