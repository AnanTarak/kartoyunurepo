using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// A synergy group on an almanac page, with the icon and colours it has in the match. Hovering, clicking or focusing
    /// it opens the group.
    /// </summary>
    public sealed class SynergyTag : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField] Button button;
        [SerializeField] Image plate;
        [SerializeField] Image icon;
        [SerializeField] Text title;
        [Tooltip("Frame around the open group.")]
        [SerializeField] Graphic frame;

        public SynergyGroupSO Group { get; private set; }
        public bool IsOpen => frame.enabled;
        internal Button Button => button;

        public event Action<SynergyTag> Opened;

        void Awake() => button.onClick.AddListener(Open);

        public void Show(SynergyGroupSO group)
        {
            Group = group;
            plate.color = group.Color;
            icon.sprite = group.Icon;
            icon.enabled = group.Icon != null;
            icon.color = SynergyRow.IconColor(group);
            title.text = group.DisplayName;
        }

        public void SetOpen(bool open) => frame.enabled = open;

        void Open() => Opened?.Invoke(this);

        public void OnPointerEnter(PointerEventData eventData) => Open();
        public void OnSelect(BaseEventData eventData) => Open();
    }
}
