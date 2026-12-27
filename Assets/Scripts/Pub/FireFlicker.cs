using UnityEngine;

namespace PatatesJoe.Pub
{
    /// <summary>Makes a light burn like a flame.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class FireFlicker : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] float strength = 0.25f;
        [SerializeField, Min(0)] float speed = 5;

        Light _light;
        float _rest;
        float _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _rest = _light.intensity;
            _seed = Random.value * 100;
        }

        void Update() =>
            _light.intensity = _rest * (1 + (Mathf.PerlinNoise(_seed, Time.time * speed) - 0.5f) * 2 * strength);
    }
}
