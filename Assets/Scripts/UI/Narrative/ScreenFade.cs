using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Black over everything. Runs on unscaled time.</summary>
    public sealed class ScreenFade : MonoBehaviour
    {
        [SerializeField] Image cover;

        public float Darkness => cover.color.a;

        public void Set(float darkness)
        {
            cover.color = new Color(0, 0, 0, darkness);
            cover.raycastTarget = darkness > 0.5f;
        }

        public IEnumerator To(float darkness, float seconds)
        {
            float from = Darkness;
            for (float t = 0; t < 1; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, seconds))
            {
                Set(Mathf.Lerp(from, darkness, t));
                yield return null;
            }
            Set(darkness);
        }
    }
}
