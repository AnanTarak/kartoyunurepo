using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Attack and HP under a figure, and above it the change the current target would bring.</summary>
    public sealed class UnitBadge : MonoBehaviour
    {
        [SerializeField] Text attack;
        [SerializeField] Text hp;
        [Tooltip("Shown while the unit still has its attack this turn.")]
        [SerializeField] GameObject readyMark;
        [SerializeField] Text forecast;

        public string ForecastText => forecast.text;

        public void Show(int attackValue, int hpValue, bool ready)
        {
            attack.text = attackValue.ToString();
            hp.text = Mathf.Max(0, hpValue).ToString();
            readyMark.SetActive(ready);
        }

        public void SetForecast(string text)
        {
            forecast.text = text;
            forecast.color = text.StartsWith("+") ? new Color(0.6f, 1, 0.45f) : new Color(1, 0.42f, 0.32f);
        }
    }
}
