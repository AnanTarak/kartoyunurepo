using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static PatatesJoe.EditorTools.SceneEdit;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Levels, upgrades, campaign, bottle and arena night for a project that exists: creates what is missing and adds it to
    /// the scenes as they are. Running it again changes nothing.
    /// </summary>
    static class ExpansionInstaller
    {
        [MenuItem("Mashed!/15. Macera, Seviye ve Yükseltmeleri Ekle", priority = 15)]
        public static void Add()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PassiveUpdate.Run(); // First: prices follow the rarity.
            ProgressionAssets.Rules();
            StylizedMaterials.Apply();
            CampaignArt.Connect();
            BattleBuilder.Assets();
            InScene(MenuSceneBuilder.ScenePath, scene => CampaignBuilder.AddTo(Find<MainMenu>(scene)) | EconomyBuilder.AddTo(Find<MainMenu>(scene)));
            InScene(MatchSceneBuilder.ScenePath, scene => BattleBuilder.AddTo(Find<MatchController>(scene)) | ResultBuilder.AddTo(Find<MatchHud>(scene)));
            InScene(HatchSceneBuilder.ScenePath, scene => EconomyBuilder.AddTo(Find<HatchController>(scene)));
            CampaignBuilder.BuildIfMissing();
            ProjectSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Macera, hesap seviyesi, kart yükseltme, şişe ve dolunay hazır.");
        }
    }
}
