using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The coins with the letter of the rarity: a dark ring for light paper, a light rim for dark drawings, the colour inside.
    /// Puts the rim on the coins that have none, in the prefabs of card and page and in the scenes with coins of their own, and
    /// around the gem of an upgraded card. Changes nothing the second time.
    /// </summary>
    static class RarityBadges
    {
        const string Prefabs = "Assets/Prefabs/UI/", RimName = "Rim";

        [MenuItem("Mashed!/19. Nadirlik Rozetlerini Belirginleştir", priority = 19)]
        public static void Install()
        {
            InPrefab(Prefabs + "Card.prefab", root =>
            {
                bool changed = Coin(Part(root, "Rarity"), new Vector2(-18, -18), 32, 28);
                // The longest names end where the larger ring begins.
                if (changed) root.GetComponentsInChildren<Text>(true).First(t => t.name == "Title").rectTransform.anchoredPosition += Vector2.left * 3;
                return Gem(root.GetComponent<CardView>()) | changed;
            });
            InPrefab(Prefabs + "CardPage.prefab", root => Coin(Part(root, "Rarity"), new Vector2(21, -96), 44, 39.5f));
            InScene("Assets/Scenes/Hatch.unity", scene => SceneEdit.Find<FoundRow>(scene).GetComponentsInChildren<Image>(true)
                .Where(i => i.name == "Rarity").Aggregate(false, (changed, ring) => Coin(ring, ring.rectTransform.anchoredPosition, 36, 32) | changed));
            InScene("Assets/Scenes/Hub.unity", scene => SceneEdit.Find<PotOffer>(scene).GetComponentsInChildren<Image>(true)
                .Where(i => i.name == "Badge").Aggregate(false, (changed, fill) => Ringed(fill) | changed));
        }

        /// <summary>The fill keeps its size, so that the letter does too.</summary>
        static bool Coin(Image ring, Vector2 position, float outer, float rim)
        {
            if (ring.transform.Find(RimName) != null) return false;
            ring.color = Coal;
            ring.rectTransform.anchoredPosition = position;
            ring.rectTransform.sizeDelta = Vector2.one * outer;
            Image(ring.transform, RimName, Center, Vector2.zero, Vector2.one * rim, ring.sprite, Cream).transform.SetAsFirstSibling();
            return true;
        }

        /// <summary>For a coin without a ring: it becomes smaller and gets both below it.</summary>
        static bool Ringed(Image fill)
        {
            if (fill.transform.parent.Find("Rarity") != null) return false;
            var place = fill.rectTransform;
            var ring = Image(place.parent, "Rarity", place.anchorMin, place.anchoredPosition, Vector2.one * 44, fill.sprite, Coal);
            ring.transform.SetSiblingIndex(place.GetSiblingIndex());
            Image(ring.transform, RimName, Center, Vector2.zero, Vector2.one * 39.5f, fill.sprite, Cream);
            place.sizeDelta = Vector2.one * 34;
            return true;
        }

        static bool Gem(CardView view)
        {
            if (SceneEdit.IsSet(view, "gemRim")) return false;
            var gem = (Image)new SerializedObject(view).FindProperty("gem").objectReferenceValue;
            var rim = Image(gem.transform.parent, "Gem Rim", Center, Vector2.zero, Vector2.zero, null, Color.white);
            rim.transform.SetSiblingIndex(gem.transform.GetSiblingIndex());
            rim.enabled = false;
            AssetWriter.Set(view, ("gemRim", rim));
            return true;
        }

        static Image Part(GameObject root, string name) => root.GetComponentsInChildren<Image>(true).First(i => i.name == name);

        static void InPrefab(string path, System.Func<GameObject, bool> change)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            if (change(root)) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void InScene(string path, System.Func<UnityEngine.SceneManagement.Scene, bool> change) => SceneEdit.InScene(path, scene =>
        {
            bool changed = change(scene);
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        });
    }
}
