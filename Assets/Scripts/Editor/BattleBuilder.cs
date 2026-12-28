using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>Bottle, arena night, card frames and entrance effects: assets of their own, and what the match scene needs for them.</summary>
    static partial class BattleBuilder
    {
        internal const string Art = "Assets/Art/Battle/";

        /// <summary>Card prefab, style assets, effects.</summary>
        internal static void Assets()
        {
            MatchSceneBuilder.CardPrefab();
            UnitVfxArt.FillEmptyPassives();
        }

        // ---- Card frames ----

        /// <summary>Pictures from build_card_frames.py. How far the rails stand out is measured from them.</summary>
        internal static CardFrameStyle Frames() => AssetWriter.GetOrCreate("Assets/Cards/_KartCerceveleri.asset", () =>
        {
            var style = ScriptableObject.CreateInstance<CardFrameStyle>();
            var sheen = AssetWriter.GetOrCreate(Art + "Materials/frame_sheen.mat", () => new Material(Shader.Find("PatatesJoe/UI/FrameSheen")));
            var gem = Picture("Frames/gem");
            AssetWriter.Set(style, ("levels.Array.size", 3),
                ("levels.Array.data[0].frame", Picture("Frames/frame_1")), ("levels.Array.data[0].outset", 7f),
                ("levels.Array.data[1].frame", Picture("Frames/frame_2")), ("levels.Array.data[1].outset", 9f),
                ("levels.Array.data[1].gem", gem), ("levels.Array.data[1].gemHeight", -108f), ("levels.Array.data[1].gemSize", 18.4f),
                ("levels.Array.data[2].frame", Picture("Frames/frame_3")), ("levels.Array.data[2].outset", 9f), ("levels.Array.data[2].material", sheen),
                ("levels.Array.data[2].gem", gem), ("levels.Array.data[2].gemHeight", -109.2f), ("levels.Array.data[2].gemSize", 21.9f));
            return style;
        });

        /// <summary>A drawing of this folder as a sprite. Looks after its import settings the first time.</summary>
        internal static Sprite Picture(string name)
        {
            string path = Art + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return BlenderImport.Load<Sprite>(path);
        }
    }
}
