using System;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The candles along the campaign map. Only those near the picture burn, so that the map may have as many as it likes, and
    /// the haze over the picture gets their halos and travels along. The lamp that lights the middle hangs on the camera.
    /// </summary>
    [DefaultExecutionOrder(5)] // After the camera and the flicker.
    public sealed class CampaignLights : MonoBehaviour
    {
        const int Most = 8; // As in MapHaze.shader.
        static readonly int Places = Shader.PropertyToID("_Flames"), Colors = Shader.PropertyToID("_FlameColors"),
            Count = Shader.PropertyToID("_FlameCount"), Middle = Shader.PropertyToID("_Middle");

        [Serializable]
        public struct Flame
        {
            [Tooltip("Hangs higher than the flame, so that it reaches over the map.")]
            public Light light;
            [Tooltip("Where one sees the flame: here is its halo. Empty: no halo.")]
            public Transform wick;
        }

        [SerializeField] CampaignCamera view;
        [Tooltip("The sheet with the material map_haze.")]
        [SerializeField] MeshRenderer haze;
        [SerializeField] Flame[] flames = new Flame[0];
        [Tooltip("Flames burn up to this far north and south of the middle of the picture. More than the picture shows plus their range.")]
        [SerializeField, Min(1)] float reach = 45;

        readonly Vector4[] _places = new Vector4[Most], _colors = new Vector4[Most];
        MaterialPropertyBlock _block;

        void Awake() => _block = new MaterialPropertyBlock();

        void LateUpdate()
        {
            int halos = 0;
            foreach (var flame in flames)
            {
                if (flame.light == null) continue;
                var at = flame.light.transform.position;
                bool burns = Mathf.Abs(at.z - view.Focus) < reach;
                if (flame.light.enabled != burns) flame.light.enabled = burns;
                if (!burns || flame.wick == null || halos == Most) continue;
                _places[halos] = flame.wick.position;
                _colors[halos++] = flame.light.color.linear * Mathf.Sqrt(flame.light.intensity * 0.01f);
            }
            _block.SetVectorArray(Places, _places);
            _block.SetVectorArray(Colors, _colors);
            _block.SetFloat(Count, halos);
            _block.SetFloat(Middle, view.Focus);
            haze.SetPropertyBlock(_block);
        }
    }
}
