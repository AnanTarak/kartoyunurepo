using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static PatatesJoe.EditorTools.SceneEdit;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Collection, shop, pots and changing rivals for a project that exists: creates what is missing and adds it to the two
    /// scenes as they are. Running it again changes nothing.
    /// </summary>
    static class ProgressionInstaller
    {
        [MenuItem("Mashed!/12. Koleksiyon, Mağaza ve Saksıları Ekle", priority = 12)]
        public static void Add()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ProgressionAssets.Rules();
            InScene(MenuSceneBuilder.ScenePath, scene => ShopBuilder.AddTo(Find<MainMenu>(scene)) | StartOverBuilder.AddTo(Find<MainMenu>(scene)));
            InScene(MatchSceneBuilder.ScenePath, scene => RivalBuilder.AddTo(Find<MatchController>(scene), Find<MatchHud>(scene)));
            HatchSceneBuilder.BuildIfMissing();
            ProjectSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Koleksiyon, mağaza, saksılar ve değişen rakip desteleri hazır.");
        }
    }
}
