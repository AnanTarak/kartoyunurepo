using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>Keeps a screen label at a point of the 3D table, at any resolution.</summary>
    public sealed class WorldLabel : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] ArenaOverlay overlay;

        void LateUpdate() =>
            ((RectTransform)transform).anchoredPosition = overlay.ScreenToLocal(overlay.WorldToScreen(target.position));
    }
}
