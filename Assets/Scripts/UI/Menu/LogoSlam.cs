using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>The title comes down like a hammer whenever the start screen opens, and shakes from the blow.</summary>
    public sealed class LogoSlam : MonoBehaviour
    {
        [SerializeField] float fall = 0.2f;
        [SerializeField] float shake = 14;

        Vector2 _home;

        void Awake() => _home = ((RectTransform)transform).anchoredPosition;

        void OnEnable() => StartCoroutine(Slam());

        void OnDisable() => Rest();

        IEnumerator Slam()
        {
            yield return Tween.Run(fall, t => transform.localScale = Vector3.one * Mathf.Lerp(1.7f, 0.94f, Tween.EaseIn(t)));
            yield return Tween.Run(0.45f, t =>
            {
                transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1, Tween.EaseOutBack(t));
                ((RectTransform)transform).anchoredPosition = _home + new Vector2(Mathf.Sin(t * 47), Mathf.Cos(t * 61)) * (shake * (1 - t) * (1 - t));
            });
            Rest();
        }

        void Rest()
        {
            transform.localScale = Vector3.one;
            ((RectTransform)transform).anchoredPosition = _home;
        }
    }
}
