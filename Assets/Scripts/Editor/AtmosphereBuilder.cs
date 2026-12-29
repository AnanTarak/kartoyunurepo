using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Pub;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static PatatesJoe.EditorTools.MatchSceneBuilder;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Light of the match scene, the wizard's storm and the hot oil. Adds what is missing; running it again changes nothing. What
    /// was set by hand under "Atmosphere" stays; delete that object to have the light built again.
    /// </summary>
    static partial class AtmosphereBuilder
    {
        const string Art = "Assets/Art/Atmosphere/";
        const string Prefabs = "Assets/Prefabs/Atmosphere/";
        const string RootName = "Atmosphere";

        internal static void Install()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MatchSceneBuilder.ScenePath) == null) return;
            UnitVfxArt.FillEmptyPassives();
            SceneEdit.InScene(MatchSceneBuilder.ScenePath, AddTo);
            AssetDatabase.SaveAssets();
        }

        /// <summary>For a scene with the match in it. False when nothing was missing.</summary>
        internal static bool AddTo(Scene scene)
        {
            bool changed = RemoveSun(scene);
            var arena = SceneEdit.Find<ArenaView>(scene);
            if (scene.GetRootGameObjects().All(o => o.name != RootName))
            {
                BuildLight(scene);
                changed = true;
            }
            changed |= AddStorm(scene, arena);
            changed |= AddOil(scene, arena);
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        }

        static Object Reference(Object target, string field) => new SerializedObject(target).FindProperty(field).objectReferenceValue;

        // ---- Light ----

        static bool RemoveSun(Scene scene)
        {
            var suns = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true)).Where(l => l.type == LightType.Directional).ToArray();
            foreach (var sun in suns) Object.DestroyImmediate(sun.gameObject);
            return suns.Length > 0;
        }

        static void BuildLight(Scene scene)
        {
            // Little, and cool: what no flame reaches is blue.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.23f, 0.24f, 0.31f);
            RenderSettings.fog = false; // Unity Toon Shader paints whole objects in its colour. See PubHaze.

            var root = new GameObject(RootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            Lamp(root);

            var candles = Point(root, "Candles", Vector3.zero);
            // The flames of table_props in build_world.py.
            Candle(candles, "Left Candles", new Vector3(-12.7f, 2.7f, 7.7f), 11, 15);
            Candle(candles, "Right Candle", new Vector3(13.4f, 2.6f, 7.7f), 11, 13);
            Candle(candles, "Grave Candle", new Vector3(13.6f, 1.7f, -1.3f), 9, 9);

            // And of pub_table in build_pub.py, in front of the flame: the guests around it get their faces back.
            var guests = new[] { new Vector3(-15.6f, 7.7f, 10.6f), new Vector3(1.1f, 7.7f, 16.2f), new Vector3(15.8f, 7.7f, 9.5f) }
                .Select((at, i) => Candle(candles, "Guest Candle " + i, PubArt.Origin + at * PubArt.Scale, 21, 95)).ToArray();

            var pub = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Pub");
            var flames = pub != null ? pub.GetComponentsInChildren<Light>(true).Where(l => l.name.EndsWith("Fire")).ToArray() : new Light[0];
            AddHaze(root, flames.Concat(guests).ToArray());
            AddTone(root);

            var camera = SceneEdit.Find<ArenaCamera>(scene).GetComponent<Camera>();
            camera.backgroundColor = new Color(0.03f, 0.028f, 0.045f);
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
        }

        /// <summary>
        /// The candles that hang over the table, out of the picture: one warm spot from where the sun stood, so units keep
        /// their light from the player's side. The only light with shadows; it has the whole shadow map for itself.
        /// </summary>
        static void Lamp(Transform root)
        {
            var aim = new Vector3(0, 0, -0.6f);
            var turn = Quaternion.Euler(57, -32, 0);
            var lamp = Point(root, "Hanging Candles", aim - turn * Vector3.forward * 30).gameObject.AddComponent<Light>();
            lamp.transform.rotation = turn;
            lamp.type = LightType.Spot;
            lamp.color = new Color(1, 0.84f, 0.6f);
            lamp.intensity = 1350;
            lamp.range = 75;
            lamp.spotAngle = 88;
            lamp.innerSpotAngle = 46;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = 1;
            lamp.shadowNearPlane = 6;
            var data = lamp.gameObject.AddComponent<UniversalAdditionalLightData>();
            AssetWriter.Set(data, ("m_AdditionalLightsShadowResolutionTier", UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom));
            AssetWriter.Set(lamp, ("m_Shadows.m_Resolution", 2048)); // In pixels with the custom tier: all there is.
            lamp.gameObject.AddComponent<ArenaKeyLight>();
        }

        static Light Candle(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var light = Point(parent, name, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, 0.6f, 0.26f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<FireFlicker>();
            return light;
        }

        static void AddHaze(Transform root, Light[] flames)
        {
            var material = AssetWriter.GetOrCreate(Art + "Materials/pub_haze.mat", () => new Material(Shader.Find("PatatesJoe/Atmosphere/PubHaze")));
            var sheet = Point(root, "Pub Haze", Vector3.zero).gameObject;
            sheet.AddComponent<MeshFilter>().sharedMesh = AssetWriter.GetOrCreate(Art + "Models/picture_quad.asset", () => new Mesh
            {
                name = "picture_quad",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 1000) // It fills the picture wherever the camera looks.
            });
            var renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Quiet(renderer);
            AssetWriter.Set(sheet.AddComponent<PubHaze>(), ("flames", flames));
        }

        /// <summary>Warm lights, cool shadows, a little glow around the flames.</summary>
        static void AddTone(Transform root)
        {
            string path = Art + "ArenaTone.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                AssetWriter.EnsureFolder(path);
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                Add<Tonemapping>().mode.Override(TonemappingMode.None); // Colours are painted; nothing may shift them.
                var color = Add<ColorAdjustments>();
                color.contrast.Override(10);
                color.saturation.Override(6);
                var split = Add<SplitToning>();
                split.shadows.Override(new Color(0.36f, 0.42f, 0.66f));
                split.highlights.Override(new Color(0.62f, 0.52f, 0.4f));
                split.balance.Override(-12);
                var bloom = Add<Bloom>();
                bloom.threshold.Override(0.98f);
                bloom.intensity.Override(0.55f);
                bloom.scatter.Override(0.6f);
                bloom.highQualityFiltering.Override(false);
                var vignette = Add<Vignette>();
                vignette.color.Override(new Color(0.02f, 0.015f, 0.05f));
                vignette.intensity.Override(0.25f);
                vignette.smoothness.Override(0.45f);
                EditorUtility.SetDirty(profile);
            }
            var volume = Point(root, "Tone", Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = profile;

            T Add<T>() where T : VolumeComponent
            {
                var part = profile.Add<T>();
                part.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(part, profile);
                return part;
            }
        }

        static void Quiet(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
