using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Pub;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    // The map lies on a table of the pub: no sun, a lamp over the middle of the picture, candles along both edges and a fire
    // somewhere to the left. What was set by hand under "Atmosphere" and on the lamp stays; delete both to have them built again.
    static partial class CampaignBuilder
    {
        const string LightRoot = "Atmosphere", LampName = "Hanging Candles", MapArt = "Assets/Art/Campaign/";

        /// <summary>Side of the map and Z of the candles that stand there besides those among the props.</summary>
        static readonly (int side, float z)[] Candles =
        {
            (-1, -2), (1, 22), (-1, 36), (1, 50), (1, 69), (-1, 81), (1, 94), (-1, 115), (-1, 130), (1, 143), (1, 165), (-1, 177), (1, 190)
        };

        /// <summary>Scene with the map. False when nothing was missing.</summary>
        internal static bool LightTheMap(Scene scene)
        {
            var view = SceneEdit.Find<CampaignCamera>(scene);
            var root = view.transform.parent;
            bool changed = false;
            foreach (var sun in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true)).Where(l => l.type == LightType.Directional).ToArray())
            {
                Object.DestroyImmediate(sun.gameObject);
                changed = true;
            }
            NightMaterials();
            if (view.transform.Find(LampName) == null)
            {
                HangLamp(view);
                changed = true;
            }
            if (root.Find(LightRoot) == null)
            {
                // Little, and cool: what no flame reaches is blue. No scene fog, see MapHaze.shader.
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.2f, 0.2f, 0.27f);
                RenderSettings.fog = false;
                BuildAtmosphere(root, view);
                changed = true;
            }
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        }

        /// <summary>
        /// River and fog bank had the brightness of a day painted into them, and the boards were so dark that candles would not
        /// show them. Each is changed once.
        /// </summary>
        static void NightMaterials()
        {
            var table = AssetDatabase.LoadAssetAtPath<Material>(Art + "table.mat");
            if (table != null && table.color == new Color(0.3f, 0.19f, 0.14f))
            {
                table.color = new Color(0.8f, 0.52f, 0.36f);
                EditorUtility.SetDirty(table);
            }
            var water = AssetDatabase.LoadAssetAtPath<Material>(MapArt + "Materials/water.mat");
            if (water != null && water.shader.name == "PatatesJoe/ValleyWater")
            {
                water.shader = Shader.Find("Mashed/CampaignWater");
                EditorUtility.SetDirty(water);
            }
            var fog = AssetDatabase.LoadAssetAtPath<Material>(MapArt + "Materials/fog.mat");
            if (fog != null && fog.GetColor("_LightColor") == new Color(0.72f, 0.72f, 0.82f, 1))
            {
                fog.SetColor("_DarkColor", new Color(0.13f, 0.12f, 0.17f));
                fog.SetColor("_LightColor", new Color(0.36f, 0.33f, 0.38f));
                EditorUtility.SetDirty(fog);
            }
        }

        /// <summary>
        /// One warm spot from where the sun stood, over the middle of the picture. It hangs on the camera, so every stop is lit
        /// the same when it is looked at. The only light with shadows; the shaders of the map take it for their sun.
        /// </summary>
        static void HangLamp(CampaignCamera view)
        {
            var camera = view.transform;
            // The ground in the middle of the picture, and a little beyond: what lies ahead counts more.
            var aim = camera.position + camera.forward * (camera.position.y / -camera.forward.y) + new Vector3(0, 1, 1.5f);
            var turn = Quaternion.Euler(56, -34, 0);
            var lamp = new GameObject(LampName) { layer = IgnoreRaycast }.AddComponent<Light>();
            lamp.transform.SetPositionAndRotation(aim - turn * Vector3.forward * 32, turn);
            lamp.transform.SetParent(camera, true);
            lamp.type = LightType.Spot;
            lamp.color = new Color(1, 0.82f, 0.56f);
            lamp.intensity = 1150;
            lamp.range = 70;
            lamp.spotAngle = 66;
            lamp.innerSpotAngle = 20;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = 1;
            lamp.shadowNearPlane = 8;
            var data = lamp.gameObject.AddComponent<UniversalAdditionalLightData>();
            AssetWriter.Set(data, ("m_AdditionalLightsShadowResolutionTier", UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom));
            AssetWriter.Set(lamp, ("m_Shadows.m_Resolution", 2048));
            var key = new SerializedObject(lamp.gameObject.AddComponent<ArenaKeyLight>());
            key.FindProperty("shade").colorValue = new Color(0.4f, 0.42f, 0.6f);
            key.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildAtmosphere(Transform parent, CampaignCamera view)
        {
            var root = Point(parent, LightRoot, Vector3.zero);
            var stops = root.parent.GetComponentInChildren<CampaignMap>().Stops;
            // The map climbs while the table stays level: the light has to climb with it.
            float Ground(float z) => stops.OrderBy(s => Mathf.Abs(s.position.z - z)).First().position.y;

            var flames = new List<(Light light, Transform wick)>();
            var candles = Point(root, "Candles", Vector3.zero);
            foreach (var (side, z) in Candles)
            {
                var candle = PotArt.Piece("pot_candles", candles, new Vector3(side * (HalfWidth + 2.6f), TableTop, z));
                candle.transform.localScale *= 1.7f;
                candle.transform.localRotation = Quaternion.Euler(0, z * 29, 0) * candle.transform.localRotation;
                Burn(candle.transform);
            }
            var props = root.parent.Find("Table/Props");
            if (props != null)
                foreach (Transform prop in props)
                    if (prop.name.StartsWith("pot_candles")) Burn(prop);

            void Burn(Transform candle)
            {
                foreach (var renderer in candle.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(BurningCopy).ToArray();
                // The taller one of the two stands on the pivot, 1.5 high, see pot_candles in build_pot.py.
                var foot = candle.position;
                var wick = Point(candles, "Wick", foot + Vector3.up * (1.75f * candle.lossyScale.y));
                // Inwards and up, or it would only light the table.
                var at = new Vector3(Mathf.Sign(foot.x) * (HalfWidth + 0.8f), Ground(foot.z) + 5.2f, foot.z);
                flames.Add((Flame(candles, "Candle Light", at, new Color(1, 0.58f, 0.24f), 20, 62), wick));
            }

            var fire = Point(root, "Fire", Vector3.zero);
            for (int i = 0; i < 6; i++)
                flames.Add((Flame(fire, "Hearth Light", new Vector3(-27, 13, 4 + i * 38), new Color(1, 0.36f, 0.13f), 34, 105), null));

            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            var haze = HazeSheet(root);
            var lights = root.gameObject.AddComponent<CampaignLights>();
            AssetWriter.Set(lights, ("view", view), ("haze", haze));
            var serialized = new SerializedObject(lights);
            var list = serialized.FindProperty("flames");
            list.arraySize = flames.Count;
            for (int i = 0; i < flames.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("light").objectReferenceValue = flames[i].light;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("wick").objectReferenceValue = flames[i].wick;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var volume = Point(root, "Tone", Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = Tone();
            var data = view.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = view.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            view.GetComponent<Camera>().backgroundColor = new Color(0.02f, 0.014f, 0.018f);
        }

        /// <summary>
        /// The candles of the pot scene are drawn for bright light. Here the flames have to shine by themselves, and the wax a
        /// little with them: copies, so that the pots keep theirs.
        /// </summary>
        static Material BurningCopy(Material material)
        {
            switch (material.name)
            {
                case "flame_out": return Own(() => Shine(new Color(1.25f, 0.5f, 0.12f)));
                case "flame_in": return Own(() => Shine(new Color(1.5f, 1.12f, 0.5f)));
                case "wax":
                    return Own(() =>
                    {
                        var wax = new Material(material);
                        wax.SetColor("_Emissive_Color", new Color(0.36f, 0.25f, 0.13f));
                        return wax;
                    });
                default: return material;
            }

            Material Own(System.Func<Material> create) => AssetWriter.GetOrCreate($"{MapArt}Materials/candle_{material.name}.mat", create);
            Material Shine(Color color)
            {
                var flame = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                flame.SetColor("_BaseColor", color);
                return flame;
            }
        }

        static Light Flame(Transform parent, string name, Vector3 position, Color color, float range, float intensity)
        {
            var light = Point(parent, name, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<FireFlicker>();
            return light;
        }

        static MeshRenderer HazeSheet(Transform root)
        {
            var sheet = Point(root, "Haze", Vector3.zero).gameObject;
            sheet.AddComponent<MeshFilter>().sharedMesh = AssetWriter.GetOrCreate(MapArt + "Models/map_haze_quad.asset", () => new Mesh
            {
                name = "map_haze_quad",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 1000) // It fills the picture wherever the camera looks.
            });
            var renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetWriter.GetOrCreate(MapArt + "Materials/map_haze.mat", () => new Material(Shader.Find("Mashed/MapHaze")));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>As over the match table, with less glow: there is more light paint on the map.</summary>
        static VolumeProfile Tone()
        {
            const string path = MapArt + "CampaignTone.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            Add<Tonemapping>().mode.Override(TonemappingMode.None); // Colours are painted; nothing may shift them.
            var color = Add<ColorAdjustments>();
            color.contrast.Override(8);
            color.saturation.Override(4);
            var split = Add<SplitToning>();
            split.shadows.Override(new Color(0.36f, 0.42f, 0.66f));
            split.highlights.Override(new Color(0.62f, 0.52f, 0.4f));
            split.balance.Override(-12);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.55f);
            var vignette = Add<Vignette>();
            vignette.color.Override(new Color(0.02f, 0.012f, 0.03f));
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            return profile;

            T Add<T>() where T : VolumeComponent
            {
                var part = profile.Add<T>();
                part.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(part, profile);
                return part;
            }
        }
    }
}
