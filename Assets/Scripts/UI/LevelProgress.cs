using System.Collections;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The account level on the result of a match: the XP run into the bar, and a new level shows what it brought. Only a
    /// show: everything is paid and saved before it starts.
    /// </summary>
    public sealed class LevelProgress : MonoBehaviour
    {
        [SerializeField] Text level;
        [SerializeField] Text gained;
        [SerializeField] Text amount;
        [Tooltip("Its right anchor follows the XP.")]
        [SerializeField] RectTransform bar;
        [SerializeField, Min(0)] float fillTime = 0.9f;
        [Header("New level")]
        [SerializeField] RectTransform newLevel;
        [SerializeField] Text newLevelTitle;
        [Tooltip("Each hides with its parent when there is nothing to tell.")]
        [SerializeField] Text pots;
        [SerializeField] Text medals;
        [SerializeField] Text playerHp;

        EconomyConfig _economy;
        PlayerPlaque _plaque;

        internal string LevelText => level.text;
        internal string AmountText => amount.text;
        internal string GainedText => gained.text;
        internal float Filled => bar.anchorMax.x;
        internal bool NewLevelShown => newLevel.gameObject.activeSelf;
        internal string RewardText => string.Join(" / ", newLevelTitle.text, pots.text, medals.text, playerHp.text);

        /// <summary>The progress already contains the gain. The object must be active. The plaque follows the level of the bar.</summary>
        public void Show(XpGain gain, PlayerProgress progress, PlayerPlaque plaque)
        {
            StopAllCoroutines();
            _economy = progress.Rules.Economy;
            _plaque = plaque;
            int before = progress.Level - gain.LevelsGained;
            gained.text = before < _economy.MaxLevel ? $"+{TurkishText.Number(gain.Xp)} XP" : "";
            newLevel.gameObject.SetActive(false);
            newLevelTitle.text = $"Seviye {progress.Level}!";
            Tell(pots, gain.Pots > 0, $"+{gain.Pots} saksı");
            Tell(medals, gain.Medals > 0, "+" + TurkishText.Medals(gain.Medals));
            Tell(playerHp, progress.PlayerHp > _economy.PlayerHp(before), "Oyuncu Canı " + TurkishText.Number(progress.PlayerHp));
            StartCoroutine(Fill(before, XpBefore(gain, progress, before), progress));
        }

        int XpBefore(XpGain gain, PlayerProgress progress, int before)
        {
            int xp = progress.Xp - gain.Xp;
            for (int i = before; i < progress.Level; i++) xp += _economy.XpToNext(i);
            return Mathf.Max(0, xp); // XP beyond the highest level are lost.
        }

        static void Tell(Text label, bool has, string text)
        {
            label.text = has ? text : "";
            label.transform.parent.gameObject.SetActive(has);
        }

        IEnumerator Fill(int now, int xp, PlayerProgress progress)
        {
            for (; now < progress.Level; now++)
            {
                yield return Run(now, xp, _economy.XpToNext(now));
                xp = 0;
                if (now + 1 < progress.Level) continue;
                Draw(progress.Level, 0);
                newLevel.gameObject.SetActive(true);
                yield return Tween.Run(0.35f, t => newLevel.localScale = Vector3.one * Tween.EaseOutBack(t));
            }
            yield return Run(now, xp, progress.Xp);
        }

        IEnumerator Run(int now, int from, int to) =>
            Tween.Run(fillTime, t => Draw(now, Mathf.RoundToInt(Mathf.Lerp(from, to, Tween.EaseOut(t)))));

        void Draw(int now, int xp)
        {
            int needed = _economy.XpToNext(now);
            level.text = "Seviye " + now;
            _plaque.SetLevel(now);
            amount.text = needed > 0 ? $"{TurkishText.Number(xp)} / {TurkishText.Number(needed)} XP" : "En yüksek seviye";
            bar.anchorMax = new Vector2(needed > 0 ? Mathf.Clamp01((float)xp / needed) : 1, 1);
        }
    }
}
