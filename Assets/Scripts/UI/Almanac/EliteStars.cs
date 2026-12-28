using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>One star per upgrade a card can have. The ones it has are bright.</summary>
    public sealed class EliteStars : MonoBehaviour
    {
        [Tooltip("The first star. The others are copies of it.")]
        [SerializeField] Image star;
        [SerializeField] Color reached = Color.white;
        [SerializeField] Color missing = new Color(0.2f, 0.13f, 0.08f, 0.3f);

        readonly List<Image> _stars = new List<Image>();

        internal int Reached => _stars.Count(s => s.gameObject.activeSelf && s.color == reached);

        public void Show(int elite, int highest)
        {
            if (_stars.Count == 0) _stars.Add(star);
            while (_stars.Count < highest) _stars.Add(Instantiate(star, star.transform.parent, false));
            for (int i = 0; i < _stars.Count; i++)
            {
                _stars[i].gameObject.SetActive(i < highest);
                _stars[i].color = i < elite ? reached : missing;
            }
        }

        /// <summary>The newest star jumps into its place. The object must be active.</summary>
        public void Pop(int elite)
        {
            StopAllCoroutines();
            Rest();
            var newest = _stars[elite - 1].rectTransform;
            StartCoroutine(Tween.Run(0.45f, t => newest.localScale = Vector3.one * Mathf.LerpUnclamped(2.6f, 1, Tween.EaseOutBack(t))));
        }

        void OnDisable() => Rest(); // The page may close half way.

        void Rest()
        {
            foreach (var image in _stars) image.rectTransform.localScale = Vector3.one;
        }
    }
}
