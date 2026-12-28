using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The economy asset, and copies, stars and upgrades on the card page and the shop's cards. All of it sits in prefabs, which
    /// menu, match and pot scene share. What was changed in them by hand stays.
    /// </summary>
    static class EconomyBuilder
    {
        const string PagePath = "Assets/Prefabs/UI/CardPage.prefab", ShopCardPath = "Assets/Prefabs/UI/ShopCard.prefab";
        static readonly Color Shelf = new Color(0.83f, 0.77f, 0.64f);

        internal static EconomyConfig Config() =>
            AssetWriter.GetOrCreate("Assets/Cards/_Ekonomi.asset", ScriptableObject.CreateInstance<EconomyConfig>);

        /// <summary>Menu scene. Always false: only prefabs change, never the scene itself.</summary>
        internal static bool AddTo(MainMenu menu)
        {
            AlmanacBuilder.PagePrefab();
            ShopBuilder.CardPrefab();
            return false;
        }

        /// <summary>Pot scene. Its page is the same prefab.</summary>
        internal static bool AddTo(HatchController hatch)
        {
            AlmanacBuilder.PagePrefab();
            return false;
        }

        // ---- Card page ----

        internal static void AddUpgrades()
        {
            if (IsSet(AssetDatabase.LoadAssetAtPath<CardPage>(PagePath), "upgrade")) return;
            var root = PrefabUtility.LoadPrefabContents(PagePath);
            var page = new SerializedObject(root.GetComponent<CardPage>());
            // Beside the name of the rarity, at the right edge.
            var rarity = (Component)page.FindProperty("rarityName").objectReferenceValue;
            var stars = Stars(rarity.transform.parent, Vector2.one, new Vector2(-62, -96), new Vector2(124, 36), new Color(0.2f, 0.13f, 0.08f, 0.32f));
            var passive = (Component)page.FindProperty("passiveTitle").objectReferenceValue;
            var upgrade = UpgradePanel(root.transform);
            upgrade.transform.SetSiblingIndex(passive.transform.GetSiblingIndex());
            AssetWriter.Set(root.GetComponent<CardPage>(), ("stars", stars), ("upgrade", upgrade));
            Save(root, PagePath);
        }

        static UpgradePanel UpgradePanel(Transform page)
        {
            var root = Rect(page, "Upgrade", Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Height(root, 124);
            Stretch(Image(root, "Shelf", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Shelf).rectTransform);
            var left = new Vector2(0, 1);
            var copies = Display(root, "Copies", left, new Vector2(184, -28), new Vector2(336, 36), "", 26, Rust, TextAnchor.MiddleLeft);
            var numbers = Rect(root, "Numbers", left, new Vector2(184, -64), new Vector2(336, 34));
            var attack = Number("Attack", PlaceholderArt.Sword, Ink, 0);
            var hp = Number("Hp", PlaceholderArt.Heart, Blood, 160);
            var note = Label(root, "Note", left, new Vector2(184, -99), new Vector2(336, 28), "", 19, Ink, TextAnchor.MiddleLeft);
            var button = Button(root, "Button", new Vector2(1, 0.5f), new Vector2(-104, 0), new Vector2(188, 76), "Yükselt", 28, ButtonStyle.Primary);
            root.gameObject.SetActive(false);

            var panel = root.gameObject.AddComponent<UpgradePanel>();
            AssetWriter.Set(panel, ("copies", copies), ("attack", attack), ("hp", hp), ("note", note), ("upgrade", button));
            return panel;

            Text Number(string name, Sprite icon, Color color, float x)
            {
                Image(numbers, name + " Icon", new Vector2(0, 0.5f), new Vector2(x + 13, 0), new Vector2(26, 26), icon, color);
                return Label(numbers, name, new Vector2(0, 0.5f), new Vector2(x + 94, 0), new Vector2(128, 32), "", 23, Ink, TextAnchor.MiddleLeft);
            }
        }

        // ---- Shop card ----

        internal static void AddCopies()
        {
            if (IsSet(AssetDatabase.LoadAssetAtPath<ShopCard>(ShopCardPath), "strip")) return;
            var root = PrefabUtility.LoadPrefabContents(ShopCardPath);
            // In the gap between card and tag.
            var strip = Image(root.transform, "Copies", Bottom, new Vector2(0, 54), new Vector2(140, 25), UiArt.Plate, Coal);
            var stars = Stars(strip.transform, new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(66, 20), new Color(1, 0.95f, 0.84f, 0.24f));
            var copies = Label(strip.transform, "Label", new Vector2(1, 0.5f), new Vector2(-32, 0), new Vector2(50, 22), "", 18, Cream);
            var card = root.GetComponent<ShopCard>();
            AssetWriter.Set(card, ("strip", strip.gameObject), ("stars", stars), ("copies", copies));
            var colors = new SerializedObject(card);
            colors.FindProperty("copiesMissing").colorValue = Cream;
            colors.FindProperty("copiesReady").colorValue = new Color(0.62f, 0.95f, 0.5f);
            colors.ApplyModifiedPropertiesWithoutUndo();
            Save(root, ShopCardPath);
        }

        // ---- Parts ----

        /// <summary>A row around the middle of its place. There are as many stars as the economy asset has upgrades.</summary>
        static EliteStars Stars(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color missing)
        {
            var root = Rect(parent, "Stars", anchor, position, size);
            var row = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 2;
            var star = Image(root, "Star", Center, Vector2.zero, Vector2.one * size.y, Star, Color.white);
            var stars = root.gameObject.AddComponent<EliteStars>();
            AssetWriter.Set(stars, ("star", star));
            var colors = new SerializedObject(stars);
            colors.FindProperty("missing").colorValue = missing;
            colors.ApplyModifiedPropertiesWithoutUndo();
            return stars;
        }

        static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Five points in the gold of the medal, with an ink line.</summary>
        static Sprite Star
        {
            get
            {
                const string path = "Assets/Art/UI/Elite/star.png";
                const int size = 128;
                AssetWriter.GetOrCreatePng(path, () => PlaceholderArt.Draw(size, (px, py) =>
                {
                    float x = (px + 0.5f) / size * 2 - 1, y = (py + 0.5f) / size * 2 - 1 + 0.06f;
                    float line = StarDistance(x, y, 0.98f, 0.52f), gold = StarDistance(x, y, 0.74f, 0.37f);
                    var fill = Color.Lerp(new Color(1, 0.55f, 0.13f), new Color(1, 0.88f, 0.42f), Mathf.InverseLerp(-0.5f, 0.45f, y - x * 0.35f));
                    var color = Color.Lerp(fill, Coal, Cover(-gold));
                    color.a = Cover(line);
                    return color;
                }), importer =>
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                });
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);

                float Cover(float distance) => Mathf.Clamp01(0.5f - distance * size / 2);
            }
        }

        /// <summary>Below zero inside. Outer is the radius of the points, inner that of the notches.</summary>
        static float StarDistance(float x, float y, float outer, float inner)
        {
            const float half = Mathf.PI / 5;
            float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + half, 2 * half) - half), radius = Mathf.Sqrt(x * x + y * y);
            var tip = new Vector2(outer, 0);
            var edge = (new Vector2(Mathf.Cos(half), Mathf.Sin(half)) * inner - tip).normalized;
            var from = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius - tip;
            return from.y * -edge.x + from.x * edge.y;
        }
    }
}
