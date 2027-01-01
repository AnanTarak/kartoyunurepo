using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Attack and HP under a figure, and above it the change the current target would bring. Shield, poison and burn
    /// appear next to it only while the unit has them.
    /// </summary>
    public sealed class UnitBadge : MonoBehaviour
    {
        [SerializeField] Text attack;
        [SerializeField] Text hp;
        [Tooltip("Shown while the unit still has its attack this turn.")]
        [SerializeField] GameObject readyMark;
        [SerializeField] Text forecast;
        [Header("Status, on the side of the badge that is free")]
        [SerializeField] VerticalLayoutGroup status;
        [Tooltip("HP and, right after it, the shield. Their anchors follow the values.")]
        [SerializeField] GameObject bar;
        [SerializeField] RectTransform hpPart;
        [SerializeField] RectTransform shieldPart;
        [Tooltip("Icon with a number: shield points, rounds of poison left, turns of burn left.")]
        [SerializeField] Text shield;
        [SerializeField] Text poison;
        [SerializeField] Text burn;
        [Tooltip("New on the board: how much less damage it takes. Inside a plate that is only there meanwhile.")]
        [SerializeField] Text protection;

        public string ForecastText => forecast.text;
        /// <summary>Empty while there is none.</summary>
        public string ShieldText => TextOf(shield);
        public string PoisonText => TextOf(poison);
        public string BurnText => TextOf(burn);
        public string ProtectionText => protection != null ? TextOf(protection) : "";
        public bool BarShown => bar.activeSelf;

        /// <summary>The far row has free grass below its badges, the near row has its cards there.</summary>
        public void Show(UnitView unit, bool ready, bool statusBelow)
        {
            int left = Mathf.Max(0, unit.Hp);
            attack.text = unit.Attack.ToString();
            hp.text = left.ToString();
            readyMark.SetActive(ready);

            ShowChip(shield, unit.Shield);
            ShowChip(poison, unit.PoisonTurns);
            ShowChip(burn, unit.BurnTurns);
            bar.SetActive(unit.Shield > 0);
            if (protection != null)
            {
                protection.transform.parent.gameObject.SetActive(unit.Protection > 0);
                protection.text = Loc.T("badge.protection", Mathf.RoundToInt((float)unit.Protection * 100));
            }
            float whole = Mathf.Max(unit.MaxHp, left + unit.Shield);
            hpPart.anchorMax = new Vector2(left / whole, 1);
            shieldPart.anchorMin = new Vector2(left / whole, 0);
            shieldPart.anchorMax = new Vector2((left + unit.Shield) / whole, 1);

            var rect = (RectTransform)status.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, statusBelow ? 0 : 1);
            rect.pivot = new Vector2(0.5f, statusBelow ? 1 : 0);
            rect.anchoredPosition = new Vector2(0, statusBelow ? -4 : 1);
            status.childAlignment = statusBelow ? TextAnchor.UpperCenter : TextAnchor.LowerCenter;
            status.reverseArrangement = statusBelow;
        }

        /// <summary>Rich text. Empty hides it.</summary>
        public void SetForecast(string text) => forecast.text = text;

        static void ShowChip(Text value, int amount)
        {
            value.transform.parent.gameObject.SetActive(amount > 0);
            value.text = amount.ToString();
        }

        static string TextOf(Text value) => value.transform.parent.gameObject.activeSelf ? value.text : "";
    }
}
