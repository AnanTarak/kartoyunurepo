using System.Collections;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Something thrown, in the air: its model, ribbon and particles on a curved path.</summary>
    public sealed class SpellProjectile : MonoBehaviour
    {
        const float GrowPart = 0.18f;
        const float FadeSeconds = 1.6f;

        Flight _flight;
        Transform _model;
        Quaternion _modelRotation;
        Vector3 _from, _apex, _to;
        float _progress;

        public Vector3 Target => _to;

        public static SpellProjectile Launch(GameObject prefab, Flight flight, Vector3 from, Vector3 to,
            Transform parent, Material trailMaterial, float scale = 1)
        {
            var projectile = new GameObject("Projectile " + prefab.name).AddComponent<SpellProjectile>();
            projectile.transform.SetParent(parent, false);
            projectile.transform.localScale = Vector3.one * scale;
            projectile.Init(prefab, flight, from, to, trailMaterial);
            return projectile;
        }

        void Init(GameObject prefab, Flight flight, Vector3 from, Vector3 to, Material trailMaterial)
        {
            _flight = flight;
            _from = from;
            _to = to;
            _apex = Vector3.Lerp(from, to, 0.45f) + Vector3.up * (flight.ArcHeight * 2); // A curve reaches half its handle.
            transform.position = from;

            _model = Instantiate(prefab, transform, false).transform;
            _modelRotation = _model.localRotation;
            if (flight.Effect != null) Instantiate(flight.Effect, transform, false);

            if (flight.TrailWidth > 0)
            {
                var trail = gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMaterial;
                trail.time = flight.TrailTime;
                trail.widthCurve = AnimationCurve.EaseInOut(0, flight.TrailWidth, 1, 0);
                trail.colorGradient = flight.TrailColor;
                trail.minVertexDistance = 0.05f;
                trail.numCapVertices = 4;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Place(0);
        }

        /// <summary>Flies up to this share of the path. The time is taken from the spell's flight time.</summary>
        public IEnumerator FlyTo(float progress)
        {
            float start = _progress;
            yield return Tween.Run((progress - start) * _flight.Seconds, t => Place(Mathf.Lerp(start, progress, t)));
        }

        void Place(float t)
        {
            _progress = t;
            transform.position = Point(t);
            _model.localScale = Vector3.one * Tween.EaseOutBack(Mathf.Clamp01(t / GrowPart));

            float turn = _flight.Spin * _flight.Seconds * t;
            if (_flight.AlignToPath)
                _model.rotation = Quaternion.LookRotation(Point(t + 0.02f) - Point(t)) * Quaternion.AngleAxis(turn, _flight.SpinAxis);
            else
                _model.localRotation = _modelRotation * Quaternion.AngleAxis(turn, _flight.SpinAxis) * Quaternion.Euler(0, 0, Mathf.Sin(t * 14) * 9);
        }

        Vector3 Point(float t) =>
            Vector3.LerpUnclamped(Vector3.LerpUnclamped(_from, _apex, t), Vector3.LerpUnclamped(_apex, _to, t), t);

        /// <summary>Removes the model at once and lets ribbon and particles burn out.</summary>
        public void Finish()
        {
            Destroy(_model.gameObject);
            foreach (var particles in GetComponentsInChildren<ParticleSystem>())
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, FadeSeconds);
        }
    }
}
