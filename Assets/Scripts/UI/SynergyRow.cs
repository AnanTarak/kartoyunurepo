using System;
using System.Collections;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// One synergy group: its icon, how many members stand and how many the next tier needs. Lit once a tier is reached.
    /// The opponent's small version has neither name nor pips.
    /// </summary>
    public sealed class SynergyRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        static readonly Color Dull = new Color(0.62f, 0.56f, 0.54f), DullPlate = new Color(0.2f, 0.14f, 0.16f), DullPip = new Color(0.32f, 0.24f, 0.27f);
        static readonly Color Cream = new Color(1, 0.95f, 0.84f), Coal = new Color(0.11f, 0.06f, 0.085f);

        [SerializeField] Image plate;
        [SerializeField] Image icon;
        [SerializeField] Text count;
        [Tooltip("Optional.")]
        [SerializeField] Text title;
        [Tooltip("Optional. One child per tier; more are copied from the first.")]
        [SerializeField] RectTransform pips;
        [Tooltip("Frame that shows hovering and focus, and flashes when a tier is reached.")]
        [SerializeField] Graphic frame;

        bool _marked;
        Coroutine _pop;

        public string CountText => count.text;
        public SynergyView View { get; private set; }
        public SynergyGroupSO Group { get; private set; }

        /// <summary>Hovered or focused, and no longer so.</summary>
        public event Action<SynergyRow> Entered, Left;

        public void Show(SynergyView view, SynergyGroupSO group)
        {
            View = view;
            Group = group;
            bool active = view.IsActive;
            plate.color = active ? group.Color : DullPlate;
            icon.sprite = group.Icon;
            icon.enabled = group.Icon != null;
            icon.color = active ? IconColor(group) : Dull;
            count.text = title == null || view.Required == 0 ? view.Count.ToString() : view.Count + "/" + view.Required;
            count.color = active ? Cream : Dull;
            if (title != null)
            {
                title.text = group.DisplayName;
                title.color = active ? Cream : Dull;
            }
            if (pips != null) ShowPips(view.Tier, group.Tiers.Count, group.Color);
            frame.enabled = _marked;
        }

        /// <summary>Dark on light group colours, light on dark ones.</summary>
        internal static Color IconColor(SynergyGroupSO group) => group.Color.grayscale > 0.5f ? Coal : Color.white;

        void ShowPips(int reached, int tiers, Color color)
        {
            while (pips.childCount < tiers) Instantiate(pips.GetChild(0), pips, false);
            for (int i = 0; i < pips.childCount; i++)
            {
                var pip = pips.GetChild(i);
                pip.gameObject.SetActive(i < tiers);
                pip.GetComponent<Graphic>().color = i <= reached ? Color.Lerp(color, Color.white, 0.25f) : DullPip;
            }
        }

        /// <summary>A tier was just reached.</summary>
        public void Pop()
        {
            if (_pop != null) StopCoroutine(_pop);
            _pop = StartCoroutine(PopRoutine());
        }

        IEnumerator PopRoutine()
        {
            yield return Tween.Run(0.7f, t =>
            {
                transform.localScale = Vector3.one * (1 + 0.28f * Tween.Arc(Mathf.Min(1, t * 1.6f)));
                frame.enabled = true;
                frame.color = new Color(1, 1, 1, 1 - Tween.EaseIn(t));
            });
            _pop = null;
            Mark(_marked);
        }

        void Mark(bool marked)
        {
            _marked = marked;
            if (_pop != null) return;
            frame.enabled = marked;
            frame.color = HighlightStyle.ColorOf(Highlight.Hover);
        }

        void Enter()
        {
            Mark(true);
            Entered?.Invoke(this);
        }

        void Leave()
        {
            Mark(false);
            Left?.Invoke(this);
        }

        public void OnPointerEnter(PointerEventData eventData) => Enter();
        public void OnPointerExit(PointerEventData eventData) => Leave();
        public void OnSelect(BaseEventData eventData) => Enter();
        public void OnDeselect(BaseEventData eventData) => Leave();

        void OnDisable()
        {
            _pop = null; // Its coroutine stops with the object.
            transform.localScale = Vector3.one;
            Leave();
        }
    }
}
