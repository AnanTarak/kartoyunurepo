using System;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>Generated stand-in sprites, meshes and materials. Replace freely with real art.</summary>
    static class PlaceholderArt
    {
        const string Root = "Assets/Art/Placeholder/";

        // ---- Sprites ----

        public static Sprite Rounded => ShapeSprite("Rounded", 22, (x, y) =>
        {
            // Signed distance to a rounded square.
            float dx = Mathf.Max(Mathf.Abs(x) - 0.65f, 0), dy = Mathf.Max(Mathf.Abs(y) - 0.65f, 0);
            return Mathf.Sqrt(dx * dx + dy * dy) - 0.33f;
        });

        public static Sprite Circle => ShapeSprite("Circle", 0, (x, y) => Mathf.Sqrt(x * x + y * y) - 0.96f);

        public static Sprite Heart => ShapeSprite("Heart", 0, (x, y) =>
        {
            x *= 1.2f;
            y = y * 1.2f + 0.1f;
            float a = x * x + y * y - 1;
            return (a * a * a - x * x * y * y * y) * 0.6f;
        });

        public static Sprite Sword => ShapeSprite("Sword", 0, (x, y) =>
        {
            // Blade up and to the right, like on the drawn card.
            float u = (x - y) * 0.7071f, v = (x + y) * 0.7071f;
            float blade = Mathf.Max(Box(u, v - 0.35f, 0.13f, 0.72f), (Mathf.Abs(u) + (v - 1.17f)) * 0.7071f);
            float guard = Box(u, v + 0.42f, 0.42f, 0.09f);
            float grip = Box(u, v + 0.72f, 0.08f, 0.25f);
            float pommel = Mathf.Sqrt(u * u + (v + 1.02f) * (v + 1.02f)) - 0.16f;
            return Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel));
        }, 128);

        public static Sprite Hourglass => ShapeSprite("Hourglass", 0, (x, y) =>
        {
            float caps = Box(x, Mathf.Abs(y) - 0.82f, 0.62f, 0.1f);
            float glass = Mathf.Max(Mathf.Abs(x) - 0.08f - Mathf.Abs(y) * 0.55f, Mathf.Abs(y) - 0.8f);
            return Mathf.Min(caps, glass);
        }, 128);

        static float Box(float x, float y, float halfWidth, float halfHeight) =>
            Mathf.Max(Mathf.Abs(x) - halfWidth, Mathf.Abs(y) - halfHeight);

        /// <summary>White shape with soft edges. The distance function works in -1..1 and is negative inside.</summary>
        static Sprite ShapeSprite(string name, int border, Func<float, float, float> distance, int size = 64)
        {
            string path = Root + "Sprites/" + name + ".png";
            AssetWriter.GetOrCreatePng(path, () => Draw(size, (x, y) =>
            {
                float d = distance((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - d * size / 2));
            }), importer =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = Vector4.one * border;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
            });
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static Texture2D Draw(int size, Func<int, int, Color> pixel)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, pixel(x, y));
            texture.Apply();
            return texture;
        }

        // ---- Materials ----

        public static Material Solid(Color color) =>
            AssetWriter.GetOrCreate($"{Root}Materials/{ColorUtility.ToHtmlStringRGB(color)}.mat", () =>
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", 0.25f);
                return material;
            });

        /// <summary>Unlit and tinted by vertex colour, for particles and lines.</summary>
        public static Material VertexColor => AssetWriter.GetOrCreate(Root + "Materials/VertexColor.mat",
            () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));

        public static Material Wood => Textured("Wood", new Vector2(3, 3), (x, y) =>
        {
            const int plank = 64;
            float offset = y / plank * 37.7f;
            float grain = Mathf.PerlinNoise(x * 0.012f + offset, y * 0.22f + offset) * 0.6f
                        + Mathf.PerlinNoise(x * 0.05f + offset, y * 0.7f) * 0.4f;
            var color = Color.Lerp(new Color(0.33f, 0.2f, 0.11f), new Color(0.55f, 0.37f, 0.22f), grain);
            return y % plank < 2 ? color * 0.45f : color;
        });

        public static Material Grass => Textured("Grass", new Vector2(2, 1), (x, y) =>
        {
            float patches = Mathf.PerlinNoise(x * 0.025f, y * 0.025f);
            float blades = Mathf.PerlinNoise(x * 0.5f + 90, y * 0.25f + 90);
            return Color.Lerp(new Color(0.2f, 0.38f, 0.1f), new Color(0.47f, 0.62f, 0.2f), patches * 0.6f + blades * 0.4f);
        });

        static Material Textured(string name, Vector2 tiling, Func<int, int, Color> pixel)
        {
            var texture = AssetWriter.GetOrCreatePng($"{Root}Textures/{name}.png", () => Draw(256, (x, y) =>
            {
                var color = pixel(x, y);
                color.a = 1;
                return color;
            }), importer => importer.wrapMode = TextureWrapMode.Mirror);

            return AssetWriter.GetOrCreate($"{Root}Materials/{name}.mat", () =>
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap", texture);
                material.SetTextureScale("_BaseMap", tiling);
                material.SetFloat("_Smoothness", 0.1f);
                return material;
            });
        }

        // ---- Meshes ----

        /// <summary>Base radius 0.5, height 1, standing on the origin.</summary>
        public static Mesh Cone => AssetWriter.GetOrCreate(Root + "Meshes/Cone.asset", () =>
        {
            const int sides = 20;
            var vertices = new Vector3[sides * 3];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                var a = OnCircle(i, sides) * 0.5f;
                var b = OnCircle(i + 1, sides) * 0.5f;
                vertices[i * 3] = a;
                vertices[i * 3 + 1] = Vector3.up;
                vertices[i * 3 + 2] = b;
                int t = i * 6;
                triangles[t] = i * 3; triangles[t + 1] = i * 3 + 2; triangles[t + 2] = i * 3 + 1;
                // Underside, fanned from the first vertex.
                triangles[t + 3] = 0; triangles[t + 4] = i * 3 + 2; triangles[t + 5] = i * 3;
            }
            return BuildMesh(vertices, triangles);
        });

        /// <summary>Flat ring on the ground, outer radius 1.</summary>
        public static Mesh Ring => AssetWriter.GetOrCreate(Root + "Meshes/Ring.asset", () =>
        {
            const int sides = 48;
            var vertices = new Vector3[(sides + 1) * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                vertices[i * 2] = OnCircle(i, sides) * 0.9f;
                vertices[i * 2 + 1] = OnCircle(i, sides);
                if (i == sides) break;
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            return BuildMesh(vertices, triangles);
        });

        static Vector3 OnCircle(int i, int sides)
        {
            float angle = i * Mathf.PI * 2 / sides;
            return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }

        static Mesh BuildMesh(Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Shapes ----

        public static GameObject Shape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale,
            Material material, Vector3 rotation = default)
        {
            var shape = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            Place(shape, type.ToString(), parent, position, scale, rotation);
            shape.GetComponent<Renderer>().sharedMaterial = material;
            return shape;
        }

        public static GameObject Shape(Transform parent, Mesh mesh, Vector3 position, Vector3 scale,
            Material material, Vector3 rotation = default)
        {
            var shape = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            Place(shape, mesh.name, parent, position, scale, rotation);
            return shape;
        }

        static void Place(GameObject shape, string name, Transform parent, Vector3 position, Vector3 scale, Vector3 rotation)
        {
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.transform.localRotation = Quaternion.Euler(rotation);
        }
    }
}
