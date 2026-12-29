using System.Collections;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>A potato that lies in the field and can be picked up once.</summary>
    public sealed class FarmPotato : MonoBehaviour
    {
        [Tooltip("Seconds of the way to the middle of the view.")]
        [SerializeField, Min(0.05f)] float flight = 0.42f;
        [SerializeField, Min(0)] float look = 0.3f;
        [Tooltip("In front of the eye, and slightly below the middle.")]
        [SerializeField] Vector3 before = new Vector3(0, -0.05f, 0.85f);

        public bool Taken { get; private set; }
        /// <summary>It has reached the eye.</summary>
        public bool Shown { get; private set; }

        /// <summary>Comes to the eye, turns there for a moment, and is gone.</summary>
        public IEnumerator Collect(Transform eye)
        {
            Taken = true;
            var from = transform.position;
            var turn = transform.rotation;
            var size = transform.localScale;
            float time = 0;
            for (; time < flight; time += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, time / flight);
                // The end moves with the player. Up first, so that it does not cut through the plants.
                transform.position = Vector3.Lerp(from, eye.TransformPoint(before), t) + Vector3.up * (0.25f * Mathf.Sin(t * Mathf.PI));
                transform.rotation = Quaternion.Slerp(turn, eye.rotation * Quaternion.Euler(-20, 200, 12), t);
                yield return null;
            }
            Shown = true;
            for (time = 0; time < look; time += Time.deltaTime)
            {
                transform.SetPositionAndRotation(eye.TransformPoint(before), eye.rotation * Quaternion.Euler(-20, 200 + time * 160, 12));
                yield return null;
            }
            for (time = 0; time < 0.16f; time += Time.deltaTime)
            {
                transform.position = eye.TransformPoint(before + Vector3.down * (time * 1.6f));
                transform.localScale = size * (1 - time / 0.16f);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
