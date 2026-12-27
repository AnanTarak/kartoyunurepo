using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>A potato that stands on the menu's table, breathes and hops now and then.</summary>
    public sealed class MenuPotato : MonoBehaviour
    {
        [SerializeField] float phase;
        [Tooltip("Seconds between two hops.")]
        [SerializeField, Min(1)] float hopEvery = 6;

        Vector3 _home, _scale;

        void Awake()
        {
            _home = transform.localPosition;
            _scale = transform.localScale;
        }

        void Update()
        {
            float time = Time.time + phase;
            float hop = Mathf.Repeat(time, hopEvery) / 0.5f; // The first half second of each round.
            float air = hop < 1 ? Mathf.Sin(hop * Mathf.PI) : 0;
            float breathe = Mathf.Sin(time * 2.5f) * 0.025f + air * 0.06f;
            transform.localPosition = _home + Vector3.up * (air * 0.35f * _scale.y);
            transform.localScale = Vector3.Scale(_scale, new Vector3(1 - breathe, 1 + breathe, 1 - breathe));
        }
    }
}
