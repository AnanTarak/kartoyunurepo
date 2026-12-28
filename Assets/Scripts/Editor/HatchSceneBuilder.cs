using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.MatchSceneBuilder;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Builds the scene in which pots are broken: a stump on the pub's table, late, with only a lamp and the fire left. The
    /// UI is in HatchSceneBuilder.Ui.cs. X to the right, Z away from the camera, the table top at 0.
    /// </summary>
    static partial class HatchSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Hatch.unity";
        const string PubRoom = "Assets/Prefabs/Pub/PubRoom.prefab";
        const int IgnoreRaycast = 2;

        internal static void BuildIfMissing()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Build();
        }

        [MenuItem("Mashed!/14. Saksı Sahnesini Baştan Kur", priority = 14)]
        static void Rebuild()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Saksı sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }
            Build();
            ProjectSetup.Apply();
        }

        static void Build()
        {
            PotArt.Connect();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PubRoom) == null) PubArt.Connect();
            var before = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EconomyBuilder.AddTo(BuildUi(BuildStage()));
            ProjectSetup.AddMusic(MusicTrack.Hatch);
            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
            Debug.Log($"Mashed!: {ScenePath} hazır.");
        }

        static HatchStage BuildStage()
        {
            var root = new GameObject("Hatch Stage").transform;
            var stage = root.gameObject.AddComponent<HatchStage>();
            var clock = root.gameObject.AddComponent<HatchClock>();
            var view = BuildCamera(root, clock);
            var room = BuildRoom(root);
            var lights = BuildLights(root, clock, view.View, room);

            var pot = (GameObject)PrefabUtility.InstantiatePrefab(PotArt.Pot, root);
            pot.transform.localPosition = Vector3.up * PotArt.StumpTop;
            AssetWriter.Set(pot.GetComponent<PotView>(), ("clock", clock));
            // On the earth that is left, a little sunk in.
            var stand = Point(root, "Stand", Vector3.up * (PotArt.StumpTop + 0.12f));
            // Figures ask it for flames, poison and shield. None of that is needed here, so it stays empty.
            var effects = Point(root, "Effects", Vector3.zero).gameObject.AddComponent<ArenaEffects>();

            AssetWriter.Set(stage, ("style", PotArt.Style), ("clock", clock), ("pot", pot.GetComponent<PotView>()), ("view", view), ("lights", lights),
                ("effects", effects), ("defaultRig", PotatoPrefabs.BaseRig), ("stand", stand));
            return stage;
        }

        static HatchCamera BuildCamera(Transform root, HatchClock clock)
        {
            var rig = Point(root, "Camera Rig", new Vector3(0, 2.75f, -7.6f));
            rig.localRotation = Quaternion.Euler(8.5f, 0, 0);
            var camera = new GameObject("Hatch Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.SetParent(rig, false);
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 120;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.028f, 0.025f);
            var arenaCamera = camera.gameObject.AddComponent<ArenaCamera>();
            AssetWriter.Set(arenaCamera, ("designFov", 34f));
            var view = rig.gameObject.AddComponent<HatchCamera>();
            AssetWriter.Set(view, ("clock", clock), ("arenaCamera", arenaCamera), ("view", camera));
            return view;
        }

        // ---- The room ----

        /// <summary>The pub around the match, moved so that its fire burns to the left behind the pot. Everybody has gone home.</summary>
        static Light[] BuildRoom(Transform root)
        {
            var scenery = Point(root, "Scenery", Vector3.zero);
            WorldModel("tavern_table", scenery, Vector3.up * 0.35f);
            PotArt.Piece("pot_stump", scenery, Vector3.zero);
            var candles = PotArt.Piece("pot_candles", scenery, new Vector3(-4.6f, 0, 4.4f)).transform;

            var pub = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>(PubRoom), scenery);
            pub.name = "Pub";
            pub.transform.localPosition += new Vector3(5, 0.35f, -6);
            pub.transform.Find("Guests").gameObject.SetActive(false);
            var fire = pub.GetComponentsInChildren<Light>();
            foreach (var light in fire)
            {
                // HatchLights lets them flicker, and takes them down with the darkness.
                foreach (var flicker in light.GetComponents<PatatesJoe.Pub.FireFlicker>()) flicker.enabled = false;
                light.intensity *= light.name == "Hearth Fire" ? 0.5f : 0.16f;
            }
            foreach (var part in scenery.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            return fire.Append(Bulb(candles, "Candle Light", new Vector3(0.4f, 2.6f, 0.4f), new Color(1, 0.66f, 0.3f), 7, 9)).ToArray();
        }

        static Light Bulb(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var light = Point(parent, name, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            (light.color, light.range, light.intensity, light.shadows) = (color, range, intensity, LightShadows.None);
            return light;
        }

        // ---- Light ----

        static HatchLights BuildLights(Transform root, HatchClock clock, Camera camera, Light[] room)
        {
            var group = Point(root, "Lights", Vector3.zero);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.165f, 0.16f);

            var key = new GameObject("Lamp").AddComponent<Light>();
            key.transform.SetParent(group, false);
            key.type = LightType.Directional;
            key.color = new Color(1, 0.84f, 0.62f);
            key.intensity = 0.95f;
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(48, 34, 0);

            var portrait = Point(group, "Portrait Light", new Vector3(-2.2f, 4.6f, -5.2f)).gameObject.AddComponent<Light>();
            portrait.type = LightType.Spot;
            portrait.transform.rotation = Quaternion.LookRotation(new Vector3(0, 1.9f, 0) - portrait.transform.position);
            (portrait.color, portrait.range, portrait.intensity) = (new Color(1, 0.95f, 0.86f), 12, 31);
            (portrait.spotAngle, portrait.innerSpotAngle, portrait.shadows) = (34, 20, LightShadows.None);

            var inner = Bulb(group, "Light From The Pot", new Vector3(0, 1.9f, -0.2f), Color.white, 9, 0);
            var rim = Bulb(group, "Rim Light", new Vector3(0.6f, 3.6f, 2.4f), Color.white, 7, 0);

            var painted = Point(group, "Painted Light", Vector3.zero);
            var middle = new Vector3(0, 1.55f, 0);
            var glow = PotArt.Quad("Glow", painted, middle, Vector2.one * 5.2f, PotArt.Picture("glow"));
            glow.transform.rotation = camera.transform.rotation;
            var rays = PotArt.Quad("Rays", painted, middle, Vector2.one * 30, PotArt.Picture("rays"));
            var otherRays = PotArt.Quad("Other Rays", painted, middle, Vector2.one * 36, PotArt.Picture("rays"));
            var column = PotArt.Quad("Column", painted, new Vector3(0, 5.3f, 0.7f), new Vector2(3.4f, 9.4f), PotArt.Picture("column"));

            // In front of everything. HatchLights makes them as large as the picture.
            var flash = PotArt.Quad("Flash", camera.transform, Vector3.forward * 0.3f, Vector2.one * 0.4f, PotArt.Ink("pot_flash"));
            var vignette = PotArt.Quad("Vignette", camera.transform, Vector3.forward * 0.32f, Vector2.one * 0.4f, PotArt.Picture("vignette"));
            flash.sortingOrder = 2;
            vignette.sortingOrder = 1;

            var lights = group.gameObject.AddComponent<HatchLights>();
            AssetWriter.Set(lights, ("clock", clock), ("view", camera), ("key", key), ("portrait", portrait), ("room", room), ("inner", inner), ("rim", rim),
                ("glow", glow), ("rays", rays), ("otherRays", otherRays), ("column", column), ("flash", flash), ("vignette", vignette));
            foreach (var part in group.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            return lights;
        }
    }
}
