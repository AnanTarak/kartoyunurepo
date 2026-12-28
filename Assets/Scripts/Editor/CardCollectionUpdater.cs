using System.Linq;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>Keeps the deck builder's list of cards complete: a new card asset shows up there by itself.</summary>
    sealed class CardCollectionUpdater : AssetPostprocessor
    {
        const string CardFolder = "Assets/Cards/";
        public const string Path = CardFolder + "_Koleksiyon.asset";

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool cardsChanged = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(p => p.StartsWith(CardFolder) && p != Path);
            // Only once the menu exists: before that nobody needs the list.
            if (cardsChanged && AssetDatabase.LoadAssetAtPath<CardCollection>(Path) != null)
                EditorApplication.delayCall += () => Refresh();
        }

        /// <summary>
        /// A list emptied by hand in the inspector would leave the game without cards, and looks like a broken save. Put
        /// right on the way into play mode.
        /// </summary>
        [InitializeOnLoadMethod]
        static void CheckBeforePlaying() => EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.ExitingEditMode && AssetDatabase.LoadAssetAtPath<CardCollection>(Path) != null) Refresh();
        };

        /// <summary>Writes the asset only if the list really differs.</summary>
        public static CardCollection Refresh()
        {
            var collection = AssetWriter.GetOrCreate(Path, ScriptableObject.CreateInstance<CardCollection>);
            var units = Find<PotatoCardData>().OrderBy(c => c.Id, System.StringComparer.Ordinal).ToArray();
            var spells = Find<SpellCardData>().OrderBy(c => c.Id, System.StringComparer.Ordinal).ToArray();
            if (units.SequenceEqual(collection.Units) && spells.SequenceEqual(collection.Spells)) return collection;
            AssetWriter.Set(collection, ("units", units), ("spells", spells));
            EditorUtility.SetDirty(collection);
            AssetDatabase.SaveAssetIfDirty(collection);
            return collection;
        }

        static T[] Find<T>() where T : CardData => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid))).Where(c => c != null).ToArray();
    }
}
