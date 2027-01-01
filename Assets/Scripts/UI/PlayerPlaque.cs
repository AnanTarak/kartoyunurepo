using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>A player's name, HP and HP bar. The opponent's plaque is also the target for player attacks.</summary>
    public sealed class PlayerPlaque : MonoBehaviour
    {
        [SerializeField] Text hpLabel;
        [Tooltip("Its right anchor follows the HP.")]
        [SerializeField] RectTransform bar;
        [SerializeField] Graphic highlight;
        [SerializeField] RectTransform content;
        [Tooltip("Account level, only on the player's plaque. Optional.")]
        [SerializeField] Text level;

        public RectTransform Rect => (RectTransform)transform;
        public string HpText => hpLabel.text;

        public void Render(int hp, int maxHp)
        {
            hp = Mathf.Max(0, hp);
            hpLabel.text = hp.ToString();
            bar.anchorMax = new Vector2(maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0, 1);
        }

        public void SetLevel(int accountLevel)
        {
            if (level != null) level.text = "Sv " + accountLevel;
        }

        public void SetHighlight(Highlight state)
        {
            highlight.enabled = state != Highlight.None;
            highlight.color = HighlightStyle.ColorOf(state);
        }

        public void Shake() => StartCoroutine(ShakeRoutine());

        IEnumerator ShakeRoutine() => Tween.Run(0.35f, t =>
            content.anchoredPosition = Vector2.right * (Mathf.Sin(t * 40) * 14 * (1 - t)));
    }
}
