using System;
using System.IO;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>Placeholder Patates Joe rig, the accessories that dress it, and card portraits.</summary>
    static class PotatoPrefabs
    {
        const string Root = "Assets/Prefabs/Potato/";

        static readonly Color Skin = Hex("D9A860");
        static readonly Color Steel = Hex("9AA0A8");
        static readonly Color Iron = Hex("3A3D42");
        static readonly Color Brown = Hex("6B4423");
        static readonly Color Red = Hex("B5302A");
        static readonly Color Gray = Hex("5E6470");

        public static Color Hex(string rgb) => ColorUtility.TryParseHtmlString("#" + rgb, out var color)
            ? color : throw new ArgumentException(rgb);

        /// <summary>Feet on the origin, about 1.1 tall, looking along +Z.</summary>
        public static PotatoRig BaseRig => AssetWriter.GetOrCreatePrefab(Root + "PatatesJoe.prefab", () =>
        {
            var root = new GameObject("PatatesJoe");
            var limb = PlaceholderArt.Solid(Hex("8A6232"));
            var white = PlaceholderArt.Solid(Color.white);
            var black = PlaceholderArt.Solid(Hex("15110E"));

            var body = Part(PrimitiveType.Sphere, 0, 0.62f, 0, 0.86f, 0.98f, 0.8f, PlaceholderArt.Solid(Skin));
            body.name = "Body";
            foreach (int side in new[] { -1, 1 })
            {
                Part(PrimitiveType.Sphere, side * 0.16f, 0.74f, 0.33f, 0.26f, 0.28f, 0.16f, white);
                Part(PrimitiveType.Sphere, side * 0.14f, 0.74f, 0.41f, 0.1f, 0.11f, 0.05f, black);
                Part(PrimitiveType.Capsule, side * 0.18f, 0.1f, 0, 0.09f, 0.12f, 0.09f, limb);
                Part(PrimitiveType.Sphere, side * 0.18f, 0.03f, 0.05f, 0.16f, 0.08f, 0.22f, limb);
                Part(PrimitiveType.Capsule, side * 0.47f, 0.52f, 0.06f, 0.08f, 0.15f, 0.08f, limb, side * 35);
            }

            Bone("Head", 0, 1.02f, 0);
            Bone("Face", 0, 0.74f, 0.4f);
            Bone("Chest", 0, 0.5f, 0);
            Bone("RightHand", 0.55f, 0.42f, 0.1f);
            Bone("LeftHand", -0.55f, 0.42f, 0.1f);

            AssetWriter.Set(root.AddComponent<PotatoRig>(), ("body", body.GetComponent<Renderer>()));
            return root;

            GameObject Part(PrimitiveType type, float x, float y, float z, float sx, float sy, float sz,
                Material material, float roll = 0) => PlaceholderArt.Shape(root.transform, type,
                new Vector3(x, y, z), new Vector3(sx, sy, sz), material, new Vector3(0, 0, roll));

            void Bone(string name, float x, float y, float z)
            {
                var bone = new GameObject(name).transform;
                bone.SetParent(root.transform, false);
                bone.localPosition = new Vector3(x, y, z);
            }
        }).GetComponent<PotatoRig>();

        /// <summary>Accessories by name. The bone is part of the design, so it lives here too.</summary>
        public static PotatoSkin.Accessory Accessory(string name)
        {
            switch (name)
            {
                case "WizardHat": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, -0.08f, 0, 1.05f, 0.03f, 1.05f, Gray);
                    b.Add(PlaceholderArt.Cone, 0, -0.06f, 0, 0.72f, 0.75f, 0.72f, Gray, -10);
                });
                case "Staff": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.15f, 0, 0.07f, 0.6f, 0.07f, Brown);
                    b.Add(PrimitiveType.Sphere, 0, 0.8f, 0, 0.2f, 0.2f, 0.2f, Hex("59B7E8"));
                });
                case "Helmet": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, -0.16f, -0.05f, 0.95f, 0.72f, 0.88f, Steel);
                    b.Add(PrimitiveType.Capsule, 0, 0.25f, -0.12f, 0.12f, 0.2f, 0.3f, Red, 25);
                });
                case "Spear": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.25f, 0, 0.05f, 0.75f, 0.05f, Brown);
                    b.Add(PlaceholderArt.Cone, 0, 1, 0, 0.15f, 0.3f, 0.15f, Steel);
                });
                case "FullArmor": return Make(name, "Chest", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, 0.05f, -0.04f, 0.98f, 0.9f, 0.86f, Iron);
                    b.Add(PrimitiveType.Sphere, 0, 0.42f, -0.06f, 0.88f, 0.55f, 0.82f, Iron);
                    b.Add(PrimitiveType.Sphere, -0.46f, 0.18f, 0, 0.32f, 0.26f, 0.34f, Gray);
                    b.Add(PrimitiveType.Sphere, 0.46f, 0.18f, 0, 0.32f, 0.26f, 0.34f, Gray);
                });
                case "Shield": return Make(name, "LeftHand", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0, 0.12f, 0.6f, 0.04f, 0.6f, Steel, 90);
                    b.Add(PrimitiveType.Sphere, 0, 0, 0.18f, 0.18f, 0.18f, 0.1f, Red);
                });
                case "BrimHat": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, -0.06f, 0, 1.15f, 0.025f, 1.15f, Brown);
                    b.Add(PrimitiveType.Cylinder, 0, 0.08f, 0, 0.6f, 0.14f, 0.6f, Brown);
                    b.Add(PrimitiveType.Cylinder, 0, 0, 0, 0.62f, 0.03f, 0.62f, Red);
                });
                case "Rifle": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.1f, 0.35f, 0.06f, 0.45f, 0.06f, Iron, 90);
                    b.Add(PrimitiveType.Cube, 0, 0.05f, -0.05f, 0.08f, 0.16f, 0.35f, Brown);
                });
                case "Bandana": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, -0.14f, -0.02f, 0.82f, 0.4f, 0.78f, Red);
                    b.Add(PrimitiveType.Sphere, 0.36f, -0.12f, -0.2f, 0.18f, 0.12f, 0.12f, Red);
                });
                case "EyePatch": return Make(name, "Face", b =>
                    b.Add(PrimitiveType.Sphere, 0.16f, 0, 0.01f, 0.27f, 0.27f, 0.1f, Iron));
                case "Fryer": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.02f, 0, 0.6f, 0.12f, 0.6f, Steel);
                    for (int i = 0; i < 7; i++)
                        b.Add(PrimitiveType.Cube, Mathf.Sin(i * 0.9f) * 0.17f, 0.2f, Mathf.Cos(i * 0.9f) * 0.17f,
                            0.07f, 0.36f, 0.07f, Hex("F2C230"), i * 7 - 20);
                });
                case "Dynamite": return Make(name, "Chest", b =>
                {
                    for (int i = -1; i <= 1; i++)
                        b.Add(PrimitiveType.Cylinder, i * 0.17f, -0.08f, 0.42f, 0.14f, 0.16f, 0.14f, Red);
                    b.Add(PrimitiveType.Cube, 0, -0.08f, 0.47f, 0.52f, 0.06f, 0.08f, Iron);
                });
                case "Fuse": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.12f, 0, 0.05f, 0.14f, 0.05f, Iron);
                    b.Add(PrimitiveType.Sphere, 0, 0.3f, 0, 0.15f, 0.15f, 0.15f, Hex("FFB627"));
                });
                case "Bow": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, -0.17f, 0.06f, 0.1f, 0.3f, 0.2f, 0.1f, Hex("F06FA8"), 0);
                    b.Add(PrimitiveType.Sphere, 0.17f, 0.06f, 0.1f, 0.3f, 0.2f, 0.1f, Hex("F06FA8"), 0);
                    b.Add(PrimitiveType.Sphere, 0, 0.06f, 0.14f, 0.12f, 0.12f, 0.12f, Hex("C93F7E"));
                });
                case "Horns": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, -0.14f, 0, 0.88f, 0.5f, 0.84f, Steel);
                    b.Add(PlaceholderArt.Cone, -0.36f, 0, 0, 0.16f, 0.4f, 0.16f, Hex("EFE3C2"), 0, 35);
                    b.Add(PlaceholderArt.Cone, 0.36f, 0, 0, 0.16f, 0.4f, 0.16f, Hex("EFE3C2"), 0, -35);
                });
                case "Club": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.1f, 0, 0.08f, 0.3f, 0.08f, Brown);
                    b.Add(PrimitiveType.Capsule, 0, 0.48f, 0, 0.26f, 0.24f, 0.26f, Brown);
                });
                case "Hair": return Make(name, "Head", b =>
                {
                    for (int i = 0; i < 7; i++)
                        b.Add(PlaceholderArt.Cone, Mathf.Sin(i * 0.9f) * 0.2f, -0.12f, Mathf.Cos(i * 0.9f) * 0.2f,
                            0.3f, 0.32f, 0.3f, Hex("2B1C12"), Mathf.Cos(i * 0.9f) * 30, -Mathf.Sin(i * 0.9f) * 30);
                });
                case "ClownKit": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, -0.42f, -0.16f, 0, 0.36f, 0.36f, 0.36f, Hex("E8603C"));
                    b.Add(PrimitiveType.Sphere, 0.42f, -0.16f, 0, 0.36f, 0.36f, 0.36f, Hex("E8603C"));
                    b.Add(PrimitiveType.Sphere, 0, -0.42f, 0.45f, 0.18f, 0.18f, 0.18f, Red);
                });
                case "RobotEye": return Make(name, "Face", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0.2f, 0.02f, -0.08f, 0.46f, 0.52f, 0.28f, Steel);
                    b.Add(PrimitiveType.Sphere, 0.18f, 0, 0.05f, 0.14f, 0.14f, 0.08f, Hex("FF3B30"));
                });
                case "ChefHat": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Cylinder, 0, 0.05f, 0, 0.55f, 0.13f, 0.55f, Color.white);
                    b.Add(PrimitiveType.Sphere, 0, 0.28f, 0, 0.75f, 0.4f, 0.75f, Color.white);
                });
                case "SpaceHelmet": return Make(name, "Head", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, -0.22f, -0.12f, 1.05f, 0.95f, 0.9f, Color.white);
                    b.Add(PrimitiveType.Cylinder, 0.3f, 0.3f, -0.1f, 0.04f, 0.14f, 0.04f, Steel);
                });
                case "NinjaMask": return Make(name, "Chest", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, -0.04f, 0, 0.92f, 0.6f, 0.88f, Hex("20242E"));
                    b.Add(PrimitiveType.Sphere, 0, 0.45f, -0.02f, 0.84f, 0.42f, 0.78f, Hex("20242E"));
                });
                case "Gloves": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Sphere, 0, 0, 0.08f, 0.34f, 0.32f, 0.36f, Red);
                    b.Add(PrimitiveType.Sphere, -1.1f, 0, 0.08f, 0.34f, 0.32f, 0.36f, Red);
                });
                case "LaserGun": return Make(name, "RightHand", b =>
                {
                    b.Add(PrimitiveType.Cube, 0, 0.02f, 0.02f, 0.08f, 0.2f, 0.1f, Iron, -15); // Grip.
                    b.Add(PrimitiveType.Capsule, 0, 0.16f, 0.12f, 0.17f, 0.23f, 0.19f, Hex("F2F4F8"), 90);
                    b.Add(PrimitiveType.Cylinder, 0, 0.16f, 0.4f, 0.08f, 0.1f, 0.08f, Steel, 90);
                    for (int i = 0; i < 3; i++) // Cooling rings.
                        b.Add(PrimitiveType.Cylinder, 0, 0.16f, 0.34f + i * 0.07f, 0.17f - i * 0.03f, 0.012f, 0.17f - i * 0.03f, Hex("5AF0E0"), 90);
                    b.Add(PrimitiveType.Sphere, 0, 0.16f, 0.53f, 0.11f, 0.11f, 0.11f, Hex("5AF0E0"));
                    b.Add(PrimitiveType.Cube, 0, 0.29f, 0.05f, 0.03f, 0.1f, 0.18f, Red, -20); // Fin.
                });
                default: throw new ArgumentException("Unknown accessory " + name);
            }
        }

        static PotatoSkin.Accessory Make(string name, string bone, Action<PartList> build) =>
            new PotatoSkin.Accessory
            {
                boneName = bone,
                prefab = AssetWriter.GetOrCreatePrefab($"{Root}Accessories/{name}.prefab", () =>
                {
                    var root = new GameObject(name);
                    build(new PartList(root.transform));
                    return root;
                })
            };

        sealed class PartList
        {
            readonly Transform _root;
            public PartList(Transform root) => _root = root;

            public void Add(PrimitiveType type, float x, float y, float z, float sx, float sy, float sz,
                Color color, float pitch = 0, float roll = 0) => PlaceholderArt.Shape(_root, type,
                new Vector3(x, y, z), new Vector3(sx, sy, sz), PlaceholderArt.Solid(color), new Vector3(pitch, 0, roll));

            public void Add(Mesh mesh, float x, float y, float z, float sx, float sy, float sz,
                Color color, float pitch = 0, float roll = 0) => PlaceholderArt.Shape(_root, mesh,
                new Vector3(x, y, z), new Vector3(sx, sy, sz), PlaceholderArt.Solid(color), new Vector3(pitch, 0, roll));
        }

        // ---- Portraits ----

        const string Portraits = "Assets/Art/Placeholder/Portraits/";

        /// <summary>True for a generated picture, not a drawing.</summary>
        public static bool IsPortrait(Sprite artwork) => AssetDatabase.GetAssetPath(artwork).StartsWith(Portraits);

        /// <summary>Photographs a model in a private preview scene, so the open scene is untouched.</summary>
        public static Sprite Portrait(string cardId, Func<GameObject> createModel)
        {
            string path = $"{Portraits}{cardId}.png";
            AssetWriter.GetOrCreatePng(path, () => Photograph(createModel), importer =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
            });
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// New picture in the same file, so cards keep their reference. Each version is taken once, and only if the file exists.
        /// </summary>
        public static void RetakePortrait(string cardId, string version, Func<GameObject> createModel)
        {
            string path = $"{Portraits}{cardId}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.userData == version) return;
            // Otherwise the first picture is taken while its shader still compiles, and comes out black.
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            Object.DestroyImmediate(Photograph(createModel, 64, clear: true));
            var picture = Photograph(createModel, 512, clear: true);
            ShaderUtil.allowAsyncCompilation = async;
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            importer.alphaIsTransparency = true;
            importer.userData = version;
            importer.SaveAndReimport();
        }

        /// <summary>Transparent background when clear is set, else card paper.</summary>
        public static Texture2D Photograph(Func<GameObject> createModel, int size = 256, bool clear = false)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previous = RenderTexture.active;
            try
            {
                var model = createModel();
                EditorSceneManager.MoveGameObjectToScene(model, scene);
                model.transform.rotation = Quaternion.Euler(0, 18, 0);

                var light = new GameObject("Light").AddComponent<Light>();
                EditorSceneManager.MoveGameObjectToScene(light.gameObject, scene);
                light.type = LightType.Directional;
                light.intensity = 1.6f;
                light.transform.rotation = Quaternion.Euler(35, 155, 0);

                var camera = new GameObject("Camera").AddComponent<Camera>();
                EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.transform.position = new Vector3(0, 1.15f, 5);
                camera.transform.LookAt(new Vector3(0, 0.75f, 0));
                camera.fieldOfView = 22;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = clear ? Color.clear : Hex("EADFC4"); // Card paper.
                camera.targetTexture = target;
                camera.Render();

                RenderTexture.active = target;
                var texture = new Texture2D(size, size, clear ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                texture.Apply();
                camera.targetTexture = null;
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(target);
            }
        }
    }
}
