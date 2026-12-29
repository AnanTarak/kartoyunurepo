using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The UI's own drawings in Assets/Art/UI, made by build_logo.py, build_ui_icons.py, build_frames.py and build_font.py in
    /// BlenderSource. Asking for one also makes sure it is imported as it should be.
    /// </summary>
    static class UiArt
    {
        const string Root = "Assets/Art/UI/";
        static readonly string[] Synergies =
            { "yaratiklar", "mutfak", "yakin_dovus", "futuristik", "nisancilar", "eski_cag", "buyulu", "ekstrem_ikili" };

        public static Sprite Logo => Load("logo");
        /// <summary>Plain shape with cut corners, for panels and frames.</summary>
        public static Sprite Plate => Load("plate", Corner, SharpPixels);
        /// <summary>The same shape with a bright upper edge and a dark lower lip.</summary>
        public static Sprite Key => Load("button", Corner, SharpPixels);
        public static Sprite Shield => Load("Status/shield");
        public static Sprite Poison => Load("Status/poison");
        public static Sprite Burn => Load("Status/burn");
        /// <summary>White, like the status icons.</summary>
        public static Sprite Lock => Load("Shop/lock");
        /// <summary>Medal and pot have colours of their own.</summary>
        public static Sprite Medal => Load("Shop/medal");
        public static Sprite Pot => Load("Shop/pot");

        /// <summary>Letters in the shapes of the logo, capitals only. For titles, buttons and big numbers.</summary>
        public static Font Display => BlenderImport.Load<Font>(Root + "Mashed.ttf");

        /// <summary>Corner size in pixels, and pixels per unit: the shapes are drawn at twice their size on screen.</summary>
        const int Corner = 50, SharpPixels = 200;

        /// <summary>Icons that only the synergy assets refer to.</summary>
        public static void ImportSynergyIcons()
        {
            foreach (string group in Synergies) Load("Synergy/" + group);
        }

        /// <summary>tiles: a pattern that repeats without a seam.</summary>
        internal static Sprite Load(string name, int border = 0, int pixelsPerUnit = 100, bool tiles = false)
        {
            string path = Root + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var edge = Vector4.one * border;
            var wrap = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || importer.spriteBorder != edge || importer.spritePixelsPerUnit != pixelsPerUnit || tiles && importer.wrapMode != wrap)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = edge;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = wrap;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return BlenderImport.Load<Sprite>(path);
        }
    }
}
