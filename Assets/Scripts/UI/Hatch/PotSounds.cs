using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>Gives every moment of the pot scene its sound, in the frame of its picture.</summary>
    public sealed class PotSounds : MonoBehaviour
    {
        [SerializeField] HatchStage stage;
        [SerializeField] HatchSounds sounds;
        [SerializeField] AudioManager audioManager;

        int _blows;

        void OnEnable() => stage.Moment += Play;

        void OnDisable() => stage.Moment -= Play;

        void Play(PotMoment moment, Rarity rarity)
        {
            switch (moment)
            {
                case PotMoment.Landed:
                    _blows = 0;
                    audioManager.Play(sounds.Landing);
                    break;
                case PotMoment.Tapped:
                    audioManager.Play(sounds.Tap(), sounds.TapPitch(stage.Damage));
                    audioManager.Play(sounds.Crack(++_blows));
                    break;
                case PotMoment.Charging: audioManager.Play(sounds.Charge(rarity)); break;
                case PotMoment.Shattered: audioManager.Play(sounds.Shatter(rarity)); break;
                case PotMoment.Revealed: audioManager.Play(sounds.Reveal(rarity)); break;
            }
        }
    }
}
