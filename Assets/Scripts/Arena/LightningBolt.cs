using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>A bolt with branches. One object is used again and again, so a long storm makes no garbage objects.</summary>
    public sealed class LightningBolt : MonoBehaviour
    {
        const int TrunkPoints = 15, BranchPoints = 6;

        [Tooltip("Trunk first, then branches. Of each a wide halo and a thin core.")]
        [SerializeField] LineRenderer[] halos;
        [SerializeField] LineRenderer[] cores;
        [SerializeField, Min(0)] float haloWidth = 1.7f;
        [SerializeField, Min(0)] float coreWidth = 0.34f;

        readonly Vector3[] _trunk = new Vector3[TrunkPoints], _branch = new Vector3[BranchPoints];

        public bool IsOn { get; private set; }

        void Awake() => Hide();

        void OnDisable() => Hide();

        /// <summary>Strikes, and flares up again in another shape as real ones do. size 1 is a bolt of the revival.</summary>
        public IEnumerator Strike(Vector3 from, Vector3 to, float size, float seconds, int flares = 1)
        {
            IsOn = true;
            for (int flare = 0; flare < flares; flare++)
            {
                Draw(from, to, size);
                float weight = size * (1 - 0.25f * flare);
                yield return Tween.Run(seconds / flares, t => Width(weight * (1 - t * t) * (0.8f + 0.2f * Mathf.Sin(t * 40))));
            }
            Hide();
        }

        public void Hide()
        {
            IsOn = false;
            foreach (var line in halos) line.enabled = false;
            foreach (var line in cores) line.enabled = false;
        }

        void Draw(Vector3 from, Vector3 to, float size)
        {
            float length = Vector3.Distance(from, to);
            Crooked(_trunk, from, to, length * 0.075f);
            Show(0, _trunk);
            for (int i = 1; i < halos.Length; i++)
            {
                // Downwards and to the side, from somewhere on the trunk.
                int root = Random.Range(2, TrunkPoints - 4);
                var side = Random.insideUnitSphere;
                side.y = -Mathf.Abs(side.y) - 0.35f;
                Crooked(_branch, _trunk[root], _trunk[root] + side.normalized * (length * Random.Range(0.16f, 0.34f)), length * 0.03f);
                Show(i, _branch);
            }
            Width(size);
        }

        static void Crooked(Vector3[] points, Vector3 from, Vector3 to, float bend)
        {
            int last = points.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                float free = Mathf.Min(1, Mathf.Min(i, last - i) * 0.6f); // Both ends hold.
                points[i] = Vector3.Lerp(from, to, i / (float)last) + Random.insideUnitSphere * (bend * free);
            }
        }

        void Show(int i, Vector3[] points)
        {
            foreach (var line in new[] { halos[i], cores[i] })
            {
                line.positionCount = points.Length;
                line.SetPositions(points);
                line.enabled = true;
            }
        }

        void Width(float weight)
        {
            for (int i = 0; i < halos.Length; i++)
            {
                float own = weight * (i == 0 ? 1 : 0.45f);
                halos[i].widthMultiplier = haloWidth * own;
                cores[i].widthMultiplier = coreWidth * own;
            }
        }
    }
}
