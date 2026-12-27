using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Bubble around a shielded figure. Pops up, breathes, flashes when hit and bursts when it is gone. It only follows
    /// the state it is told, so moves that overlap cannot leave it half shown.
    /// </summary>
    public sealed class ShieldBubble : MonoBehaviour
    {
        const float GrowSeconds = 0.3f, BurstSeconds = 0.14f, FlashSeconds = 0.3f;
        static readonly int[] Colors =
        {
            Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("_Color"), Shader.PropertyToID("_TintColor")
        };

        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        Vector3 _size;
        /// <summary>0 hidden, 1 fully there.</summary>
        float _grown;
        float _flash;
        bool _on;

        public bool IsOn => _on;

        /// <summary>Starts hidden. Without a prefab there is no bubble: returns null.</summary>
        public static ShieldBubble Create(GameObject prefab, Transform figure)
        {
            if (prefab == null) return null;
            var bubble = Instantiate(prefab, figure, false).AddComponent<ShieldBubble>();
            bubble._renderers = bubble.GetComponentsInChildren<MeshRenderer>(true);
            bubble._block = new MaterialPropertyBlock();
            bubble._size = bubble.transform.localScale;
            bubble.gameObject.SetActive(false);
            return bubble;
        }

        public void Set(bool on)
        {
            if (_on == on) return;
            _on = on;
            if (!on) return; // Update hides it once the burst is over.
            _grown = 0;
            _flash = 0;
            gameObject.SetActive(true);
            Apply();
        }

        public void Flash() => _flash = 1;

        void Update()
        {
            _grown = Mathf.MoveTowards(_grown, _on ? 1 : 0, Time.deltaTime / (_on ? GrowSeconds : BurstSeconds));
            _flash = Mathf.MoveTowards(_flash, 0, Time.deltaTime / FlashSeconds);
            if (!_on && _grown <= 0) gameObject.SetActive(false);
            else Apply();
        }

        void Apply()
        {
            float size = _on
                ? Tween.EaseOutBack(_grown) * (1 + 0.015f * Mathf.Sin(Time.time * 2.2f) + 0.1f * _flash)
                : 1 + 0.35f * (1 - _grown);
            transform.localScale = _size * size;

            float light = _on ? _flash * 0.7f : 1 - _grown; // It turns white as it bursts.
            foreach (var part in _renderers)
            {
                part.GetPropertyBlock(_block);
                foreach (int id in Colors)
                {
                    if (!part.sharedMaterial.HasProperty(id)) continue;
                    var color = part.sharedMaterial.GetColor(id);
                    var lit = Color.Lerp(color, Color.white, light);
                    lit.a = _on ? Mathf.Lerp(color.a, 1, light * 0.5f) : color.a * _grown;
                    _block.SetColor(id, lit);
                }
                part.SetPropertyBlock(_block);
            }
        }
    }
}
