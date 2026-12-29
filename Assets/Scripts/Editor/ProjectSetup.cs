using System.Linq;
using PatatesJoe.Audio;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>What a rename and a second scene need outside the scenes: product name, build list, music.</summary>
    public static class ProjectSetup
    {
        public const string GameName = "Mashed!";

        [MenuItem("Mashed!/7. Oyun Adını ve Sahne Listesini Uygula", priority = 7)]
        public static void Apply()
        {
            PlayerSettings.productName = GameName;
            var ours = new[] { MenuSceneBuilder.ScenePath, MatchSceneBuilder.ScenePath, HatchSceneBuilder.ScenePath, CampaignBuilder.ScenePath,
                "Assets/Scenes/Farm.unity", "Assets/Scenes/Hub.unity", "Assets/Scenes/Sandbox.unity" };
            // The menu starts the game. Scenes you added yourself stay in the list, after these.
            EditorBuildSettings.scenes = ours.Where(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null)
                .Select(p => new EditorBuildSettingsScene(p, true))
                .Concat(EditorBuildSettings.scenes.Where(s => !ours.Contains(s.path))).ToArray();
            // The camera stands further back than URP's default shadow distance reaches.
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
            {
                var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid)));
                var distance = pipeline.FindProperty("m_ShadowDistance");
                if (distance.floatValue >= 75) continue;
                distance.floatValue = 75;
                pipeline.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"{GameName}: oyun adı ve sahne listesi uygulandı.");
        }

        static MusicLibrary Music => AssetWriter.GetOrCreate("Assets/Audio/Muzik.asset", ScriptableObject.CreateInstance<MusicLibrary>);

        /// <summary>Puts the music player into the open scene.</summary>
        public static void AddMusic(MusicTrack track) =>
            AssetWriter.Set(new GameObject("Music Manager").AddComponent<MusicManager>(), ("library", Music), ("sceneTrack", track));
    }
}
