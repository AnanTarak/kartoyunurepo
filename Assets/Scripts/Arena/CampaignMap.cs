using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The 3D campaign map. The way leads along +Z, away from the first stop; the camera looks down on it and scrolls.
    /// </summary>
    public sealed class CampaignMap : MonoBehaviour
    {
        [Tooltip("The 20 stops, first to last. Each stands on the ground.")]
        [SerializeField] Transform[] stops = new Transform[0];
        [Tooltip("The way between two stops, in points on the ground: 0 leads from stop 1 to stop 2.")]
        [SerializeField] Transform[] paths = new Transform[0];

        public IReadOnlyList<Transform> Stops => stops;
        /// <summary>One parent per stretch of the way; its children are the points of the dashed line.</summary>
        public IReadOnlyList<Transform> Paths => paths;
    }
}
