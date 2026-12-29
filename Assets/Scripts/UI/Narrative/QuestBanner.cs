using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>What there is to do right now. One quest at a time, shown until it is done; nothing is saved.</summary>
    public sealed class QuestBanner : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform plate;
        [SerializeField] Text label;

        float _home;

        /// <summary>Key of the quest, or null.</summary>
        public string Current { get; private set; }
        internal string Shown => label.text;

        void Awake()
        {
            _home = plate.anchoredPosition.x;
            group.alpha = 0;
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;

        public void Give(string key)
        {
            Current = key;
            Refresh();
        }

        public void Complete() => Current = null;

        void Refresh()
        {
            if (Current != null) label.text = Loc.T(Current);
        }

        void Update()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, Current != null ? 1 : 0, Time.unscaledDeltaTime * 3);
            float t = 1 - group.alpha;
            plate.anchoredPosition = new Vector2(_home - 60 * t * t, plate.anchoredPosition.y);
        }
    }
}
