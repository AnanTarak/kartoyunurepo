using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Colours a renderer that uses the PotGlow shader, without a material of its own. Black light is switched off.</summary>
    static class PotGlow
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static MaterialPropertyBlock _block;

        /// <summary>Adds this much light. Cover is how much of the background it hides.</summary>
        public static void Set(Renderer part, Color light, float amount, float cover = 0)
        {
            part.enabled = amount > 0.002f || cover > 0.002f;
            if (!part.enabled) return;
            _block = _block ?? new MaterialPropertyBlock();
            Vector4 color = light.linear * amount;
            color.w = cover;
            _block.SetVector(ColorId, color);
            part.SetPropertyBlock(_block);
        }
    }
}
