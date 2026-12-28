using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Settings of Unity Toon Shader (com.unity.toonshader) for pub, table, valley and pot. Potatoes and arena start with the
    /// same colours and move on to <see cref="StylizedMaterials"/>.
    /// </summary>
    static class ToonMaterials
    {
        const string ShaderName = "Toon/Toon";
        const string OutlinePass = "SRPDefaultUnlit";

        public static bool IsToon(Material material) => material.shader.name == ShaderName;

        /// <summary>Back to this shader with everything the material had before.</summary>
        internal static void PutBack(Material material) => material.shader = Shader.Find(ShaderName);

        /// <summary>
        /// Lit colour, then two flat shades. outline is the shader's own ink line in world units, roughly; leave it at
        /// zero for the Blender models, which have their line in the mesh.
        /// </summary>
        public static void Apply(Material material, Color color, Texture texture, float glow = 0, float outline = 0)
        {
            Reset(material);
            material.SetTexture("_MainTex", texture);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Use_BaseAs1st", 1);
            material.SetFloat("_Use_1stAs2nd", 1);

            // Shades lean towards a warm brown, like a second layer of pencil.
            SetColors(material, color, color * new Color(0.74f, 0.64f, 0.62f), color * new Color(0.52f, 0.42f, 0.44f));
            material.SetFloat("_BaseColor_Step", 0.68f);
            material.SetFloat("_BaseShade_Feather", 0.03f);
            material.SetFloat("_ShadeColor_Step", 0.3f);
            material.SetFloat("_1st2nd_Shades_Feather", 0.03f);

            if (glow > 0)
            {
                material.SetColor("_Emissive_Color", color * (glow * 0.35f)); // The toon base is already bright.
                material.SetTexture("_Emissive_Tex", texture);
            }
            if (outline > 0)
            {
                material.SetShaderPassEnabled(OutlinePass, true);
                material.SetFloat("_Outline_Width", outline * 3000);
                material.SetColor("_Outline_Color", new Color(0.09f, 0.07f, 0.06f));
                material.SetFloat("_Is_LightColor_Outline", 0);
            }
        }

        /// <summary>One flat colour that ignores light: pen lines.</summary>
        public static void ApplyInk(Material material, Color color)
        {
            Reset(material);
            SetColors(material, color, color, color);
            foreach (string layer in new[] { "Base", "1st_Shade", "2nd_Shade" })
                material.SetFloat("_Is_LightColor_" + layer, 0);
            material.SetShaderPassEnabled("ShadowCaster", false);
        }

        static void Reset(Material material)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new MissingReferenceException("Install com.unity.toonshader first.");
            material.shader = shader;
            // Drops everything left over from the previous shader.
            var clean = new Material(shader);
            material.CopyPropertiesFromMaterial(clean);
            Object.DestroyImmediate(clean);
            material.shaderKeywords = new[] { "_IS_CLIPPING_OFF", "_IS_TRANSCLIPPING_OFF", "_EMISSIVE_SIMPLE", "_OUTLINE_NML" };
            material.renderQueue = -1;
            material.SetShaderPassEnabled(OutlinePass, false);
        }

        static void SetColors(Material material, Color lit, Color shade, Color deepShade)
        {
            material.SetColor("_BaseColor", Opaque(lit));
            material.SetColor("_1st_ShadeColor", Opaque(shade));
            material.SetColor("_2nd_ShadeColor", Opaque(deepShade));
        }

        static Color Opaque(Color color) => new Color(color.r, color.g, color.b, 1);
    }
}
