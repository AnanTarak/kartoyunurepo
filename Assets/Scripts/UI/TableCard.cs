using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>A 3D card on the table. The front is the shared <see cref="CardView"/>, the back is part of the mesh.</summary>
    public sealed class TableCard : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_Color");

        [SerializeField] CardView view;
        [Tooltip("Moves for hover, landing and flipping. The root stays in the slot.")]
        [SerializeField] Transform body;
        [Tooltip("Slightly larger plate below the card, shown in the highlight colour.")]
        [SerializeField] Renderer rim;

        MaterialPropertyBlock _block;
        Highlight _highlight;
        float _lift;
        bool _seating;

        public CardView View => view;
        public Highlight Highlight => _highlight;

        public void SetHighlight(Highlight highlight)
        {
            if (_highlight == highlight && _block != null) return;
            _highlight = highlight;
            if (_block == null) _block = new MaterialPropertyBlock();
            rim.enabled = highlight != Highlight.None;
            _block.SetColor(BaseColor, HighlightStyle.ColorOf(highlight));
            rim.SetPropertyBlock(_block);
            // A frame would hide the rim: it grows with it.
            float around = view.Outset * 2;
            rim.transform.localScale = Vector3.Scale(new Vector3(1 + around / view.Rect.rect.width, 1, 1 + around / view.Rect.rect.height),
                Vector3.one * (HighlightStyle.IsStrong(highlight) ? 1.04f : 0.99f));
        }

        /// <summary>Falls into the slot and turns its face up on the way.</summary>
        public IEnumerator Seat()
        {
            _seating = true;
            yield return Tween.Run(0.28f, t =>
            {
                body.localPosition = Vector3.up * (2.2f * (1 - Tween.EaseIn(t)));
                body.localRotation = Quaternion.Euler(0, 0, 180 * (1 - Tween.EaseOut(t)));
            });
            _seating = false;
            _lift = 0;
        }

        void OnEnable() => SetHighlight(_highlight);

        void OnDisable()
        {
            _seating = false; // Its coroutine stops with the object.
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
        }

        void Update()
        {
            if (_seating) return;
            _lift = Mathf.Lerp(_lift, HighlightStyle.LiftOf(_highlight) * 1.4f, 1 - Mathf.Exp(-14 * Time.deltaTime));
            body.localPosition = Vector3.up * _lift;
        }
    }
}
