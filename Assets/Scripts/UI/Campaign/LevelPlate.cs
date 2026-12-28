using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Account level, the way to the next one and the player's Nexus HP. In the menu and on the campaign map.</summary>
    public sealed class LevelPlate : MonoBehaviour
    {
        [SerializeField] Text level;
        [SerializeField] Text nexusHp;
        [SerializeField] Text xp;
        [Tooltip("Its right anchor moves with the XP.")]
        [SerializeField] RectTransform fill;

        internal string LevelText => level.text;
        internal string XpText => xp.text;
        internal string NexusText => nexusHp.text;

        public void Show(PlayerProgress progress)
        {
            int needed = progress.Rules.Economy.XpToNext(progress.Level); // 0 at the highest level.
            level.text = "Seviye " + progress.Level;
            nexusHp.text = TurkishText.Number(progress.NexusHp);
            xp.text = needed > 0 ? $"{TurkishText.Number(progress.Xp)} / {TurkishText.Number(needed)} XP" : "En yüksek seviye";
            fill.anchorMax = new Vector2(needed > 0 ? Mathf.Clamp01((float)progress.Xp / needed) : 1, fill.anchorMax.y);
        }
    }
}
