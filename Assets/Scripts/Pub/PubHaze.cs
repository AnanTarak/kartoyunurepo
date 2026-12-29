using UnityEngine;

namespace PatatesJoe.Pub
{
    /// <summary>
    /// Thin smoke in the room behind the table, and the halo every flame has in it. Scene fog is no way to do this: Unity Toon
    /// Shader paints a whole object in the fog colour. This is one sheet over the picture that reads the depth instead, drawn
    /// before all other glass and glow, so it needs no material of the pub to know about it.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshRenderer))]
    public sealed class PubHaze : MonoBehaviour
    {
        const int Most = 8; // As in PubHaze.shader.
        static readonly int Places = Shader.PropertyToID("_Flames"), Colors = Shader.PropertyToID("_FlameColors"), Count = Shader.PropertyToID("_FlameCount");

        [Tooltip("Lights that glow in the smoke, up to 8. They flicker along.")]
        [SerializeField] Light[] flames = new Light[0];
        [Tooltip("How strong the halos are.")]
        [SerializeField, Min(0)] float glow = 1;

        readonly Vector4[] _places = new Vector4[Most], _colors = new Vector4[Most];
        MaterialPropertyBlock _block;
        MeshRenderer _renderer;

        void LateUpdate()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            int count = 0;
            foreach (var flame in flames)
            {
                if (flame == null || !flame.isActiveAndEnabled || count == Most) continue;
                _places[count] = flame.transform.position;
                // A light of 100 is a torch. Roots, or the hearth would outshine everything.
                _colors[count++] = flame.color.linear * (glow * Mathf.Sqrt(flame.intensity * 0.01f));
            }
            _block.SetVectorArray(Places, _places);
            _block.SetVectorArray(Colors, _colors);
            _block.SetFloat(Count, count);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
