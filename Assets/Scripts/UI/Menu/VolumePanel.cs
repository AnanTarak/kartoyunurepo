using PatatesJoe.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Sliders and mute switch for <see cref="GameVolume"/>. Used by the main menu and the pause menu.</summary>
    public sealed class VolumePanel : MonoBehaviour
    {
        [Tooltip("In the order of VolumeChannel: master, music, effects.")]
        [SerializeField] Slider[] sliders;
        [SerializeField] Text[] percentages;
        [SerializeField] Toggle mute;

        void Awake()
        {
            for (int i = 0; i < sliders.Length; i++)
            {
                var channel = (VolumeChannel)i;
                sliders[i].onValueChanged.AddListener(value => GameVolume.Set(channel, value));
            }
            mute.onValueChanged.AddListener(GameVolume.SetMuted);
        }

        void OnEnable()
        {
            GameVolume.Changed += Show;
            Show();
        }

        void OnDisable()
        {
            GameVolume.Changed -= Show;
            PlayerPrefs.Save();
        }

        void Show()
        {
            for (int i = 0; i < sliders.Length; i++)
            {
                float value = GameVolume.Get((VolumeChannel)i);
                sliders[i].SetValueWithoutNotify(value);
                percentages[i].text = Mathf.RoundToInt(value * 100) + "%";
                percentages[i].color = GameVolume.Muted ? new Color(1, 0.95f, 0.84f, 0.4f) : new Color(1, 0.95f, 0.84f);
            }
            mute.SetIsOnWithoutNotify(GameVolume.Muted);
        }
    }
}
