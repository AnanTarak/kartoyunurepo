using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>One place in the arena, with a marker on the ground that shows its <see cref="Highlight"/>.</summary>
    public sealed class ArenaSlot : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int Fill = Shader.PropertyToID("_Fill");
        static readonly int Thickness = Shader.PropertyToID("_Thickness");
        static readonly int Dashes = Shader.PropertyToID("_Dashes");

        [Tooltip("Flat quad with the GroundMarker shader.")]
        [SerializeField] Renderer marker;

        MaterialPropertyBlock _block;
        Vector3 _markerScale;
        Highlight _highlight;
        bool _incoming;

        public Highlight Highlight => _highlight;

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            _markerScale = marker.transform.localScale;
            Apply();
        }

        public void SetHighlight(Highlight highlight)
        {
            if (_highlight == highlight) return;
            _highlight = highlight;
            Apply();
        }

        /// <summary>Marks the slot while a projectile is on its way to it, whoever threw it.</summary>
        public void SetIncoming(bool incoming)
        {
            _incoming = incoming;
            Apply();
        }

        Highlight Shown => _incoming ? Highlight.Target : _highlight;

        void Apply()
        {
            marker.enabled = Shown != Highlight.None;
            if (!marker.enabled) return;
            bool strong = HighlightStyle.IsStrong(Shown);
            _block.SetColor(ColorId, HighlightStyle.ColorOf(Shown));
            _block.SetFloat(Fill, strong ? 0.4f : 0.1f);
            _block.SetFloat(Thickness, strong ? 0.13f : 0.06f);
            _block.SetFloat(Dashes, HighlightStyle.DashesOf(Shown));
            marker.SetPropertyBlock(_block);
        }

        void Update()
        {
            if (!marker.enabled) return;
            float pulse = HighlightStyle.IsStrong(Shown) ? 1 + Mathf.Sin(Time.unscaledTime * 6) * 0.04f : 1;
            marker.transform.localScale = _markerScale * pulse;
        }
    }
}
