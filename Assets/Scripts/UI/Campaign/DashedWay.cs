using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>The dashed line from stop to stop, flat on the ground. Dashes behind the player are filled, those ahead pale.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DashedWay : MonoBehaviour
    {
        /// <summary>Points along a dash, from its round front to its round end.</summary>
        const int Rows = 10;

        [SerializeField, Min(0.1f)] float dash = 0.95f;
        [SerializeField, Min(0.1f)] float gap = 0.55f;
        [SerializeField, Min(0.05f)] float width = 0.42f;
        [Tooltip("Of the ink around each dash.")]
        [SerializeField, Min(0)] float outline = 0.11f;
        [Tooltip("Free space around a stop.")]
        [SerializeField, Min(0)] float clear = 1.25f;
        [Tooltip("Above the ground.")]
        [SerializeField] float lift = 0.12f;
        [SerializeField] Color done = new Color(1, 0.72f, 0.2f);
        [SerializeField] Color ahead = new Color(1, 0.95f, 0.84f, 0.5f);
        [SerializeField] Color doneInk = new Color(0.11f, 0.06f, 0.085f, 0.95f);
        [SerializeField] Color aheadInk = new Color(0.11f, 0.06f, 0.085f, 0.35f);

        readonly List<Vector3[]> _stretches = new List<Vector3[]>();
        /// <summary>Where each dash is: 2.5 is half way from the third stop to the fourth.</summary>
        readonly List<float> _dashes = new List<float>();
        Mesh _mesh;
        Color[] _colors;

        internal int DashCount => _dashes.Count;
        internal int DoneCount { get; private set; }

        /// <summary>One list of points per stretch, both stops included.</summary>
        public void Build(IEnumerable<Vector3[]> stretches)
        {
            _stretches.Clear();
            _stretches.AddRange(stretches);
            _dashes.Clear();
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < _stretches.Count; i++)
            {
                float length = Length(_stretches[i]);
                int count = Mathf.Max(1, Mathf.RoundToInt((length - 2 * clear + gap) / (dash + gap)));
                float rest = (length - count * dash - (count - 1) * gap) / 2; // The same at both stops.
                for (int d = 0; d < count; d++)
                {
                    float from = rest + d * (dash + gap);
                    _dashes.Add(i + (from + dash / 2) / length);
                    AddDash(vertices, triangles, _stretches[i], from - outline, from + dash + outline, width / 2 + outline, lift);
                    AddDash(vertices, triangles, _stretches[i], from, from + dash, width / 2, lift + 0.02f);
                }
            }
            if (_mesh == null) _mesh = new Mesh { name = "Way", hideFlags = HideFlags.DontSave };
            _mesh.Clear();
            _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            _mesh.SetVertices(vertices);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
            _colors = new Color[vertices.Count];
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            Fill(0);
        }

        /// <summary>The player has come this far, counted in stops.</summary>
        public void Fill(float stops)
        {
            DoneCount = 0;
            for (int i = 0; i < _dashes.Count; i++)
            {
                bool isDone = _dashes[i] <= stops;
                if (isDone) DoneCount++;
                Paint(i * 2, isDone ? doneInk : aheadInk);
                Paint(i * 2 + 1, isDone ? done : ahead);
            }
            _mesh.SetColors(_colors);
        }

        void Paint(int shape, Color color)
        {
            color = color.linear; // The shader takes vertex colours as they are.
            for (int v = shape * Rows * 2; v < (shape + 1) * Rows * 2; v++) _colors[v] = color;
        }

        /// <summary>A place on the way, counted in stops.</summary>
        public Vector3 PointAt(float stops)
        {
            int stretch = Mathf.Clamp((int)stops, 0, _stretches.Count - 1);
            return At(_stretches[stretch], (stops - stretch) * Length(_stretches[stretch]));
        }

        static void AddDash(List<Vector3> vertices, List<int> triangles, Vector3[] line, float from, float to, float half, float up)
        {
            float middle = (from + to) / 2, straight = Mathf.Max(0, (to - from) / 2 - half);
            for (int row = 0; row < Rows; row++)
            {
                // A quarter circle, the straight part, another quarter.
                bool front = row < Rows / 2;
                float angle = Mathf.PI / 2 * (front ? row / (Rows / 2 - 1f) : 1 + (row - Rows / 2) / (Rows / 2 - 1f));
                float along = middle - Mathf.Cos(angle) * half + (front ? -straight : straight);
                var at = At(line, along);
                var onwards = At(line, along + 0.1f) - At(line, along - 0.1f);
                var side = new Vector3(onwards.z, 0, -onwards.x).normalized * (Mathf.Sin(angle) * half);
                int first = vertices.Count;
                vertices.Add(at - side + Vector3.up * up);
                vertices.Add(at + side + Vector3.up * up);
                if (row > 0) triangles.AddRange(new[] { first - 2, first, first - 1, first - 1, first, first + 1 });
            }
        }

        static float Length(Vector3[] line)
        {
            float length = 0;
            for (int i = 1; i < line.Length; i++) length += Vector3.Distance(line[i - 1], line[i]);
            return length;
        }

        static Vector3 At(Vector3[] line, float way)
        {
            way = Mathf.Max(0, way);
            for (int i = 1; i < line.Length; i++)
            {
                float piece = Vector3.Distance(line[i - 1], line[i]);
                if (way <= piece && piece > 0) return Vector3.Lerp(line[i - 1], line[i], way / piece);
                way -= piece;
            }
            return line[line.Length - 1];
        }

        void OnDestroy() => Destroy(_mesh);
    }
}
