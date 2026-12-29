using System;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>One unit of the running match with its level, and a step down and up.</summary>
    public sealed class SandboxUnitRow : MonoBehaviour
    {
        [SerializeField] Graphic band;
        [SerializeField] Image picture;
        [SerializeField] Text title;
        [SerializeField] Text place;
        [SerializeField] Text level;
        [SerializeField] Button less;
        [SerializeField] Button more;
        [SerializeField] Color near = new Color(0.3f, 0.62f, 0.34f);
        [SerializeField] Color far = new Color(0.72f, 0.22f, 0.18f);

        UnitView _unit;
        PlayerSide _side;

        /// <summary>Unit, the side whose deck it is from, and the level that is asked for.</summary>
        internal event Action<UnitView, PlayerSide, int> Changed;

        internal UnitView Unit => _unit;
        internal Button MoreButton => more;
        internal Button LessButton => less;
        internal string LevelText => level.text;

        void Awake()
        {
            less.onClick.AddListener(() => Changed?.Invoke(_unit, _side, _unit.Elite - 1));
            more.onClick.AddListener(() => Changed?.Invoke(_unit, _side, _unit.Elite + 1));
        }

        internal void Show(UnitView unit, PlayerSide side, bool onBoard, PotatoCardData card)
        {
            _unit = unit;
            _side = side;
            band.color = side == PlayerSide.One ? near : far;
            picture.sprite = card.Artwork;
            picture.enabled = card.Artwork != null;
            title.text = card.DisplayName;
            place.text = Loc.T(onBoard ? "sandbox.onBoard" : "sandbox.inHand") + $"  {unit.Attack} / {unit.Hp}";
            level.text = Loc.T("sandbox.elite", unit.Elite);
        }

        internal void SetInteractable(bool on) => less.interactable = more.interactable = on;
    }
}
