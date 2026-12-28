using UnityEngine;

namespace PatatesJoe.Audio
{
    /// <summary>
    /// Loops the music of the current scene and crossfades when the scene asks for another track. Each scene holds one
    /// with its own Scene Track; the first one lives on across scenes and the later ones only hand it their track.
    /// Volume follows <see cref="GameVolume"/> and the library at once, also while a track plays.
    /// </summary>
    public sealed class MusicManager : MonoBehaviour
    {
        sealed class Voice
        {
            public AudioSource Source;
            public MusicTrack Track;
            /// <summary>0 silent, 1 full. Moves towards 1 for the current voice, else towards 0.</summary>
            public float Fade;
        }

        [SerializeField] MusicLibrary library;
        [Tooltip("What this scene plays.")]
        [SerializeField] MusicTrack sceneTrack;

        readonly Voice[] _voices = new Voice[2];
        int _current;

        public static MusicManager Instance { get; private set; }

        public MusicTrack CurrentTrack { get; private set; }
        /// <summary>Volume of the track that is fading in or playing, after all settings.</summary>
        public float CurrentVolume => _voices[_current].Source.volume;
        public AudioClip CurrentClip => _voices[_current].Source.clip;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Instance.Play(sceneTrack);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            for (int i = 0; i < _voices.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.priority = 0; // Never dropped in favour of effects.
                source.volume = 0;
                _voices[i] = new Voice { Source = source };
            }
            Play(sceneTrack);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Crossfades to a track. The track that already plays goes on undisturbed.</summary>
        public void Play(MusicTrack track)
        {
            CurrentTrack = track;
            var clip = library.Clip(track);
            var current = _voices[_current];
            if (current.Source.clip == clip)
            {
                current.Track = track;
                return;
            }

            // Asked twice in one frame (a scene that opens on one of its pages): the voice nobody has heard yet takes the new
            // clip, and the old track can fade out in peace.
            if (current.Fade > 0 || _voices[1 - _current].Source.clip == clip) _current = 1 - _current;
            var next = _voices[_current];
            // Turned back in the middle of a fade: the old voice still has the clip, so it goes on from there.
            if (next.Source.clip != clip || !next.Source.isPlaying)
            {
                next.Source.Stop();
                next.Source.clip = clip;
                next.Fade = 0;
                if (clip != null) next.Source.Play();
            }
            next.Track = track;
        }

        public void Stop() => Play(MusicTrack.None);

        void Update()
        {
            // Unscaled, so hit-stop and the pause menu do not stretch a fade. Capped, so a loading hitch does not skip it.
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < _voices.Length; i++)
            {
                var voice = _voices[i];
                bool on = i == _current;
                float seconds = on ? library.FadeIn : library.FadeOut;
                voice.Fade = seconds > 0 ? Mathf.MoveTowards(voice.Fade, on ? 1 : 0, step / seconds) : on ? 1 : 0;
                // The sine keeps the loudness level through the crossfade.
                voice.Source.volume = Mathf.Sin(voice.Fade * Mathf.PI / 2) * library.Volume(voice.Track) * GameVolume.MusicGain;
                if (on || voice.Fade > 0 || voice.Source.clip == null) continue;
                voice.Source.Stop();
                voice.Source.clip = null;
            }
        }
    }
}
