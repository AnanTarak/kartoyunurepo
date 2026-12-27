using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>What a synergy group does: description, every tier with the reached one marked, and its members.</summary>
    public sealed class SynergyTooltip : MonoBehaviour
    {
        const float Gap = 12;
        static readonly Color Cream = new Color(1, 0.95f, 0.84f), Quiet = new Color(0.76f, 0.7f, 0.66f);

        [SerializeField] Image icon;
        [SerializeField] Text title;
        [SerializeField] Text description;
        [Tooltip("One child per tier, each with a text for the number and one for the effect; more are copied from the first.")]
        [SerializeField] RectTransform tiers;
        [SerializeField] Text members;

        public bool IsShown => gameObject.activeSelf;
        /// <summary>Everything it says, with its rich text tags.</summary>
        public string Text => string.Join("\n", title.text, description.text,
            string.Join("\n", tiers.GetComponentsInChildren<Text>().Select(t => t.text)), members.text);

        public void Hide() => gameObject.SetActive(false);

        public void Show(SynergyGroupSO group, SynergyView view, IEnumerable<(string name, bool standing)> units, RectTransform beside, bool below)
        {
            var color = Color.Lerp(group.Color, Color.white, 0.25f); // Some group colours are dark, the paper is too.
            icon.sprite = group.Icon;
            icon.enabled = group.Icon != null;
            icon.color = title.color = color;
            title.text = group.DisplayName;
            description.text = group.Description;
            description.gameObject.SetActive(!string.IsNullOrWhiteSpace(group.Description));
            ShowTiers(group, view.Tier, color);
            members.text = "Üyeler: " + string.Join(", ", units.Select(u => u.standing ? StatColor.Paint("<b>" + u.name + "</b>", Cream) : u.name));

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Place(beside, below);
        }

        void ShowTiers(SynergyGroupSO group, int reached, Color color)
        {
            tiers.gameObject.SetActive(group.Tiers.Count > 0);
            while (tiers.childCount < group.Tiers.Count) Instantiate(tiers.GetChild(0), tiers, false);
            for (int i = 0; i < tiers.childCount; i++)
            {
                var line = tiers.GetChild(i);
                line.gameObject.SetActive(i < group.Tiers.Count);
                if (i >= group.Tiers.Count) continue;
                var texts = line.GetComponentsInChildren<Text>();
                texts[0].text = (i == reached ? "► " : "") + group.Tiers[i].requiredUnits;
                texts[1].text = TurkishText.Describe(group.Tiers[i]);
                foreach (var text in texts) text.color = i == reached ? color : Quiet;
            }
        }

        /// <summary>Next to the row, moved up as far as it takes to stay on the screen.</summary>
        void Place(RectTransform beside, bool below)
        {
            var rect = (RectTransform)transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            var parent = (RectTransform)rect.parent;
            var row = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, beside);
            var corner = below ? new Vector2(row.min.x, row.min.y - Gap) : new Vector2(row.max.x + Gap, row.max.y);
            corner.y = Mathf.Max(corner.y, parent.rect.yMin + rect.rect.height + Gap);
            rect.localPosition = corner; // Pivot: top left.
        }
    }
}
