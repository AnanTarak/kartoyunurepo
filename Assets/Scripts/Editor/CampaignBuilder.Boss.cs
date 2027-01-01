using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // What tells a boss from the others on the map and in the chapter's window: red, spikes and a crown.
    static partial class CampaignBuilder
    {
        static readonly Color BossRed = new Color(0.86f, 0.13f, 0.1f), BossDark = new Color(0.36f, 0.05f, 0.07f);

        /// <summary>To the prefab of the stops. False when it was there.</summary>
        static bool AddBossTo(string prefab)
        {
            if (SceneEdit.IsSet(AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponent<CampaignStop>(), "bossMark")) return false;
            var root = PrefabUtility.LoadPrefabContents(prefab);
            var stop = root.GetComponent<CampaignStop>();
            var body = root.transform.Find("Body");
            // Above the rim, so that the number stays free.
            var crown = Image(body, "Crown", Top, new Vector2(0, 7), new Vector2(66, 52), Crown, Color.white);
            crown.gameObject.SetActive(false);
            var coins = new[] { "Focus", "Edge", "Rim" }.Select(name => body.Find(name).GetComponent<Image>()).ToArray();
            AssetWriter.Set(stop, ("bossMark", crown), ("bossCoin", Spikes), ("coins", coins));
            var looks = new SerializedObject(stop);
            // Locked: darker and greyer, but red. Next: burning. Won: deep red with gold, as the others are rust with gold.
            SetLook(0, new Color(0.52f, 0.23f, 0.23f), new Color(0.3f, 0.12f, 0.14f), new Color(0.88f, 0.68f, 0.66f));
            SetLook(1, Amber, BossRed, Cream);
            SetLook(2, new Color(0.72f, 0.11f, 0.09f), BossDark, Amber);
            looks.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
            PrefabUtility.UnloadPrefabContents(root);
            return true;

            void SetLook(int state, Color rim, Color face, Color number)
            {
                var list = looks.FindProperty("bossLooks");
                if (list.arraySize < 3) list.arraySize = 3;
                var look = list.GetArrayElementAtIndex(state);
                look.FindPropertyRelative("rim").colorValue = rim;
                look.FindPropertyRelative("face").colorValue = face;
                look.FindPropertyRelative("number").colorValue = number;
            }
        }

        /// <summary>A red sign on the upper edge of the chapter's window.</summary>
        static bool AddBossTo(ChapterPanel panel)
        {
            if (SceneEdit.IsSet(panel, "bossSign")) return false;
            var window = panel.transform.Find("Window");
            var sign = Image(window, "Boss Sign", Top, new Vector2(0, 14), new Vector2(400, 76), UiArt.Plate, Coal);
            Stretch(Image(sign.transform, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Amber).rectTransform, 4);
            Stretch(Image(sign.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(0.7f, 0.09f, 0.08f)).rectTransform, 8);
            foreach (int side in new[] { -1, 1 })
                Image(sign.transform, "Crown", Center, new Vector2(side * 158, 2), new Vector2(56, 44), Crown, Color.white);
            var label = Display(sign.transform, "Label", Center, Vector2.zero, new Vector2(250, 60), "", 40, Cream);
            sign.gameObject.SetActive(false);
            AssetWriter.Set(panel, ("bossSign", sign.gameObject), ("bossLabel", label));
            EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            return true;
        }

        /// <summary>The coin of a boss: sixteen points instead of waves.</summary>
        static Sprite Spikes => Drawn("boss_coin", 256, 256, (u, v) =>
        {
            const int points = 16;
            float turn = Mathf.Atan2(v, u) / (2 * Mathf.PI) * points;
            float point = 1 - Mathf.Abs(Mathf.Repeat(turn, 1) - 0.5f) * 2;
            return (Mathf.Sqrt(u * u + v * v) - Mathf.Lerp(0.84f, 0.99f, point), Color.white, 1f);
        });

        /// <summary>Gold with three jewels and the ink line of the other pictures.</summary>
        static Sprite Crown => Drawn("crown", 256, 200, (u, v) =>
        {
            // u from -1 to 1, v from -0.78 to 0.78.
            float across = Mathf.Abs(u);
            // Three points: a low valley at 0.4, the middle one higher than those at the sides.
            float top = across < 0.4f ? Mathf.Lerp(0.42f, -0.12f, across / 0.4f) : Mathf.Lerp(-0.12f, 0.3f, (across - 0.4f) / 0.36f);
            float side = across - (0.62f + (v + 0.6f) * 0.17f);
            float body = Mathf.Max(Mathf.Max(side, -0.58f - v), (v - top) * 0.62f);
            float balls = Mathf.Min(Ball(u, v, 0, 0.52f, 0.12f), Ball(across, v, 0.77f, 0.36f, 0.1f));
            float shape = Mathf.Min(body, balls);
            var gold = v < -0.32f ? new Color(0.93f, 0.62f, 0.16f) : Color.Lerp(new Color(0.98f, 0.7f, 0.2f), new Color(1, 0.87f, 0.42f), v + 0.4f);
            float jewel = Mathf.Min(Ball(u, v, 0, -0.45f, 0.085f), Ball(across, v, 0.4f, -0.45f, 0.07f));
            float line = Mathf.Min(Mathf.Abs(v + 0.3f) - 0.022f, Mathf.Abs(jewel) - 0.02f);
            var color = Color.Lerp(gold, new Color(0.86f, 0.13f, 0.1f), Mathf.Clamp01(0.5f - jewel * 100));
            color = Color.Lerp(color, Coal, body < 0 ? Mathf.Clamp01(0.5f - line * 100) : 0);
            color = Color.Lerp(color, Coal, Mathf.Clamp01(0.5f + (shape + 0.01f) * 100)); // The ink around it.
            return (shape - 0.075f, color, 1f);

            float Ball(float x, float y, float atX, float atY, float radius) => Mathf.Sqrt((x - atX) * (x - atX) + (y - atY) * (y - atY)) - radius;
        });

        /// <summary>Drawn point by point: distance to the edge, colour and alpha at a place, x from -1 to 1.</summary>
        static Sprite Drawn(string name, int width, int height, System.Func<float, float, (float distance, Color color, float alpha)> at)
        {
            string path = $"{Art}{name}.png";
            AssetWriter.GetOrCreatePng(path, () =>
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        var (distance, color, alpha) = at((x + 0.5f) / width * 2 - 1, ((y + 0.5f) * 2 - height) / width);
                        color.a = alpha * Mathf.Clamp01(0.5f - distance * width / 2);
                        texture.SetPixel(x, y, color);
                    }
                texture.Apply();
                return texture;
            }, importer =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            });
            return BlenderImport.Load<Sprite>(path);
        }
    }
}
