using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The lamp over the match table. There is no sun in the pub, and "Mashed/Stylized" and the grass paint with one main
    /// light: this tells them to take the lamp instead, see Assets/Art/Stylized/MashedKeyLight.hlsl. Scenes without it keep
    /// their sun. Also runs in the editor, so that the scene view shows the same.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Light))]
    public sealed class ArenaKeyLight : MonoBehaviour
    {
        /// <summary>Global shader values.</summary>
        public static readonly int Position = Shader.PropertyToID("_MashedKeyPosition"), Shade = Shader.PropertyToID("_MashedKeyShade");

        [Tooltip("What its light does not reach is multiplied by this: dim and cool.")]
        [SerializeField, ColorUsage(false)] Color shade = new Color(0.54f, 0.58f, 0.76f);
        [Tooltip("How much it trembles, like the candles it is made of.")]
        [SerializeField, Range(0, 0.3f)] float flicker = 0.04f;

        Light _light;
        float _rest = -1;

        /// <summary>0 full light, 1 none. Storm clouds take some of it away.</summary>
        public float Dimmed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearGlobals() => Shader.SetGlobalVector(Position, Vector4.zero);

        void OnEnable()
        {
            _light = GetComponent<Light>();
            if (Application.isPlaying && _rest < 0) _rest = _light.intensity;
            Tell();
        }

        void OnDisable()
        {
            if (_rest >= 0) _light.intensity = _rest;
            ClearGlobals();
        }

        void LateUpdate()
        {
            if (_rest >= 0) _light.intensity = _rest * (1 - Dimmed) * (1 + (Mathf.PerlinNoise(3.7f, Time.time * 2.2f) - 0.5f) * 2 * flicker);
            Tell();
        }

        void Tell()
        {
            var at = transform.position;
            Shader.SetGlobalVector(Position, new Vector4(at.x, at.y, at.z, 1));
            Shader.SetGlobalColor(Shade, shade);
        }
    }
}
