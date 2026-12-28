using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>The mark of an upgraded unit: stays on the ground below it, also while it jumps, and turns slowly.</summary>
    public sealed class GroundRing : MonoBehaviour
    {
        [SerializeField] float height = 0.03f;
        [SerializeField] float degreesPerSecond = 14;

        PotatoFigure _figure;
        float _turn;

        void Awake() => _figure = GetComponentInParent<PotatoFigure>();

        void LateUpdate()
        {
            if (_figure == null) return;
            var place = _figure.transform.position;
            place.y = _figure.Home.y + height;
            _turn = Mathf.Repeat(_turn + degreesPerSecond * Time.deltaTime, 360);
            transform.SetPositionAndRotation(place, Quaternion.Euler(0, _turn, 0));
        }
    }
}
