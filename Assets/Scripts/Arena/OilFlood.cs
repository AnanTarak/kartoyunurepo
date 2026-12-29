using System;
using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Fritöz: hot oil runs over one side of the arena, from left to right on the screen, over the units and their cards.
    /// <see cref="Flow"/> lasts until everything is covered; after that the oil shrinks on its own while the match goes on.
    /// </summary>
    public sealed class OilFlood : MonoBehaviour
    {
        static readonly int Front = Shader.PropertyToID("_Front"), Level = Shader.PropertyToID("_Level"), Seed = Shader.PropertyToID("_Seed");

        /// <summary>One side of the arena: its sheet follows the ground, the edge of the arena and the card stands.</summary>
        [Serializable]
        public sealed class Side
        {
            public Renderer sheet;
            [Tooltip("Along the front.")]
            public ParticleSystem spray;
            public ParticleSystem smoke;
            [Tooltip("Over the whole side.")]
            public ParticleSystem bubbles;
            public Light glow;

            [NonSerialized] public float Front, Level;
            [NonSerialized] public Coroutine Running;
        }

        [Tooltip("The player's side, then the rival's.")]
        [SerializeField] Side[] sides;
        [SerializeField] ArenaCamera arenaCamera;
        [Tooltip("Where the front starts and where it has covered everything.")]
        [SerializeField] Vector2 way = new Vector2(-9.6f, 10.4f);
        [SerializeField, Min(0.1f)] float flowSeconds = 1.75f;
        [Tooltip("Stays full for this long, then shrinks. The match goes on meanwhile.")]
        [SerializeField, Min(0)] float staySeconds = 0.35f;
        [SerializeField, Min(0.1f)] float shrinkSeconds = 3;
        [Tooltip("The front swings back and forth by about this much: what it takes has to lie this far behind.")]
        [SerializeField, Min(0)] float margin = 0.5f;
        [SerializeField, Min(0)] float rumble = 0.05f;
        [SerializeField, Min(1)] float hurry = 4;

        MaterialPropertyBlock _block;
        float _pace = 1;

        /// <summary>The front is on its way. <see cref="Skip"/> shortens it.</summary>
        public bool IsFlowing { get; private set; }
        /// <summary>No oil on any side.</summary>
        public bool IsClear => Array.TrueForAll(sides, s => s.Level <= 0);

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            Clear();
        }

        void OnDisable() => Clear();

        public void Skip() => _pace = IsFlowing ? hurry : 1;

        /// <summary>reached: called every frame with the place up to which everything is under the oil.</summary>
        public IEnumerator Flow(int side, Action<float> reached)
        {
            var oil = sides[side];
            if (oil.Running != null) StopCoroutine(oil.Running); // Another one while the first still dries.
            oil.Running = null;
            _pace = 1;
            IsFlowing = true;
            oil.Level = 1;
            oil.sheet.gameObject.SetActive(true);
            _block.Clear();
            _block.SetFloat(Seed, UnityEngine.Random.value * 50);
            oil.sheet.SetPropertyBlock(_block);
            Play(oil, true);
            for (float t = 0; t < flowSeconds; t += Time.deltaTime * _pace)
            {
                float k = t / flowSeconds;
                Pose(oil, Mathf.Lerp(way.x, way.y, 0.35f * k * k + 0.65f * k)); // It gathers speed.
                arenaCamera.Shake(rumble);
                reached(oil.Front - margin);
                yield return null;
            }
            Pose(oil, way.y);
            reached(float.MaxValue);
            oil.spray.Stop();
            oil.smoke.Stop();
            IsFlowing = false;
            oil.Running = StartCoroutine(Shrink(oil));
        }

        IEnumerator Shrink(Side oil)
        {
            yield return new WaitForSeconds(staySeconds);
            yield return Tween.Run(shrinkSeconds, t =>
            {
                oil.Level = 1 - t;
                if (t > 0.45f) oil.bubbles.Stop();
                Pose(oil, way.y);
            });
            oil.Running = null;
            Hide(oil);
        }

        void Pose(Side oil, float front)
        {
            oil.Front = front;
            oil.sheet.GetPropertyBlock(_block);
            _block.SetFloat(Front, front);
            _block.SetFloat(Level, oil.Level);
            oil.sheet.SetPropertyBlock(_block);

            // Spray and smoke ride on the front, bubbles rise everywhere behind it.
            float at = Mathf.Clamp(front, -8, 8);
            Move(oil.spray, at);
            Move(oil.smoke, at - 0.8f);
            var shape = oil.bubbles.shape;
            shape.scale = new Vector3(Mathf.Max(0.1f, at + 8), shape.scale.y, shape.scale.z);
            Move(oil.bubbles, (at - 8) / 2);
            oil.glow.transform.localPosition = new Vector3(at - 1.5f, oil.glow.transform.localPosition.y, oil.glow.transform.localPosition.z);
            oil.glow.intensity = 60 * oil.Level;
        }

        static void Move(ParticleSystem particles, float x)
        {
            var at = particles.transform.localPosition;
            particles.transform.localPosition = new Vector3(x, at.y, at.z);
        }

        static void Play(Side oil, bool on)
        {
            foreach (var particles in new[] { oil.spray, oil.smoke, oil.bubbles })
            {
                particles.gameObject.SetActive(on);
                if (on) particles.Play();
            }
            oil.glow.enabled = on;
        }

        static void Hide(Side oil)
        {
            oil.Level = 0;
            Play(oil, false);
            oil.sheet.gameObject.SetActive(false);
        }

        /// <summary>At once, for a new match.</summary>
        public void Clear()
        {
            StopAllCoroutines();
            IsFlowing = false;
            foreach (var side in sides)
            {
                side.Running = null;
                Hide(side);
            }
        }
    }
}
