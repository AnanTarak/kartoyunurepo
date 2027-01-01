using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The field as whoever strolls in it needs it: how high the modelled earth is, and where nothing stands. The floor the
    /// player walks on is level and knows neither. Written by FarmSceneBuilder from the scene.
    /// </summary>
    public sealed class FarmGround : ScriptableObject
    {
        const float Lowest = -4, Step = 0.0002f;

        [SerializeField] Rect area;
        [SerializeField, Min(0.05f)] float cell = 0.25f;
        [SerializeField] int width;
        [SerializeField] int depth;
        [Tooltip("Of the middle of each cell, row by row, in steps of 0.2 mm from 4 m below zero.")]
        [SerializeField] ushort[] heights = new ushort[0];
        [Tooltip("1: a potato can stand here and get to everywhere else that is free.")]
        [SerializeField] byte[] free = new byte[0];

        public Rect Area => area;
        public float Cell => cell;
        public int Width => width;
        public int Depth => depth;
        public bool IsEmpty => heights.Length == 0 || heights.Length != width * depth || free.Length != heights.Length;

        public void Write(Rect newArea, float newCell, int newWidth, int newDepth, float[] newHeights, bool[] newFree)
        {
            (area, cell, width, depth) = (newArea, newCell, newWidth, newDepth);
            heights = System.Array.ConvertAll(newHeights, h => (ushort)Mathf.Clamp(Mathf.RoundToInt((h - Lowest) / Step), 0, ushort.MaxValue));
            free = System.Array.ConvertAll(newFree, f => (byte)(f ? 1 : 0));
        }

        public Vector2 MiddleOf(int x, int z) => new Vector2(area.xMin + (x + 0.5f) * cell, area.yMin + (z + 0.5f) * cell);

        /// <summary>x and z as x and y.</summary>
        public bool IsFree(Vector2 at)
        {
            int x = Mathf.FloorToInt((at.x - area.xMin) / cell), z = Mathf.FloorToInt((at.y - area.yMin) / cell);
            return x >= 0 && z >= 0 && x < width && z < depth && free[z * width + x] != 0;
        }

        /// <summary>Whether one can walk there straight on.</summary>
        public bool IsClear(Vector2 from, Vector2 to)
        {
            float length = Vector2.Distance(from, to);
            int steps = Mathf.CeilToInt(length / (cell * 0.4f));
            for (int i = 0; i <= steps; i++)
                if (!IsFree(Vector2.Lerp(from, to, steps == 0 ? 1 : (float)i / steps))) return false;
            return true;
        }

        /// <summary>Of the earth, between the four cells around the point.</summary>
        public float HeightAt(Vector2 at)
        {
            float x = Mathf.Clamp((at.x - area.xMin) / cell - 0.5f, 0, width - 1.001f), z = Mathf.Clamp((at.y - area.yMin) / cell - 0.5f, 0, depth - 1.001f);
            int i = (int)x, k = (int)z;
            return Mathf.Lerp(Mathf.Lerp(Of(i, k), Of(i + 1, k), x - i), Mathf.Lerp(Of(i, k + 1), Of(i + 1, k + 1), x - i), z - k);

            float Of(int a, int b) => heights[b * width + a] * Step + Lowest;
        }
    }
}
