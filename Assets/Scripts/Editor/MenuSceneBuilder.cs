using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>Builds the main menu scene: battle in the valley, title, deck builder and settings.</summary>
    public static partial class MenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string Prefabs = "Assets/Prefabs/UI/";
        static readonly Color Dark = new Color(0.13f, 0.085f, 0.06f, 0.94f);

        [MenuItem("Mashed!/6. Ana Menü Sahnesini Kur", priority = 6)]
        public static void Build()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Ana menü sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            SampleCardGenerator.Generate();
            WorldArt.Connect();
            ValleyArt.Connect();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildStage();
            BuildUi();
            ProjectSetup.AddMusic(MusicTrack.Menu);
            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: {ScenePath} hazır.");
        }

        // ---- 3D ----

        const float FighterScale = 1.5f;

        /// <summary>
        /// Card, team and place. The left 40 percent of the picture belong to title and buttons, so the battle keeps to
        /// the right. The camera looks along Z from -13.
        /// </summary>
        static readonly (string card, int team, float x, float z)[] Fighters =
        {
            ("buyucu", 0, -0.6f, 8.6f), ("keskin_nisanci", 0, 1.4f, 13.4f), ("ninja", 0, 2.6f, 2.6f),
            ("viking", 0, 0.3f, 4), ("sovalye", 0, 2.4f, 7), ("kovboy", 0, 4.7f, 9.6f),
            ("kurt_adam", 1, 5.2f, 2.8f), ("vampir", 1, 7.6f, 2), ("frankenstein", 1, 10.1f, 4.8f),
            ("zombi", 1, 7.5f, 5.6f), ("korsan", 1, 6.9f, 10.6f), ("cyborg", 1, 11.2f, 10.6f)
        };

        static void BuildStage()
        {
            var camera = new GameObject("Menu Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            // The mountains and the sky are drawn for this place.
            camera.transform.SetPositionAndRotation(new Vector3(0, 3.6f, -13), Quaternion.Euler(4, 0, 0));
            camera.farClipPlane = 600;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.91f, 0.79f, 0.6f);
            var arenaCamera = camera.gameObject.AddComponent<ArenaCamera>();
            AssetWriter.Set(arenaCamera, ("designFov", 40f));
            var drift = new SerializedObject(arenaCamera);
            drift.FindProperty("drift").vector2Value = new Vector2(0.35f, 0.12f);
            drift.ApplyModifiedPropertiesWithoutUndo();

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, 0.93f, 0.79f);
            light.intensity = 1.85f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.LookRotation(-ValleyArt.Sun);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.61f, 0.64f);

            BuildBattle(ValleyArt.Place(), arenaCamera);
        }

        /// <summary>The fight never ends. Cards that are not in the project yet simply stay away.</summary>
        static void BuildBattle(GameObject valley, ArenaCamera arenaCamera)
        {
            var root = Point(null, "Battle", Vector3.zero);
            var effects = BuildEffects(root);
            var heights = ValleyArt.HeightsAt(valley, Fighters.Select(f => new Vector2(f.x, f.z)));

            var showcase = root.gameObject.AddComponent<BattleShowcase>();
            AssetWriter.Set(showcase, ("effects", effects), ("arenaCamera", arenaCamera), ("unitScale", FighterScale));
            var serialized = new SerializedObject(showcase);
            serialized.FindProperty("pause").vector2Value = new Vector2(0.2f, 0.7f);
            var fighters = serialized.FindProperty("fighters");
            for (int i = 0; i < Fighters.Length; i++)
            {
                var (id, team, x, z) = Fighters[i];
                var card = AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset");
                if (card == null) continue;
                fighters.arraySize++;
                var fighter = fighters.GetArrayElementAtIndex(fighters.arraySize - 1);
                fighter.FindPropertyRelative("card").objectReferenceValue = card;
                fighter.FindPropertyRelative("stand").objectReferenceValue = Point(root, "Stand " + id, new Vector3(x, heights[i], z));
                fighter.FindPropertyRelative("team").intValue = team;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
