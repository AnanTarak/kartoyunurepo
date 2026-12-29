using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>Save slots, farm, hub, sandbox, new passives and the dark arena for a project that exists. Safe to run again.</summary>
    static class StoryInstaller
    {
        [MenuItem("Mashed!/17. Kayıt, Çiftlik, Merkez, Sandbox ve Atmosferi Ekle", priority = 17)]
        public static void Add()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ZeldaUi.Install();
            CombatTweaks.Install();
            SlotHubBuilder.Install();
            FarmSceneBuilder.Install();
            AtmosphereBuilder.Install();
            ProjectSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Kayıt slotları, çiftlik, merkez, sandbox ve atmosfer hazır.");
        }
    }
}
