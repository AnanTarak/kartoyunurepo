using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>Who has which name in a dialogue. Normally that of the loaded run; the farm keeps its own while names are still being told.</summary>
    public sealed class DialogueCast
    {
        /// <summary>Empty: not typed yet.</summary>
        public string PlayerName = "";
        public bool JoeKnown;

        public static DialogueCast OfRun => new DialogueCast { PlayerName = SaveSlots.Run.playerName, JoeKnown = SaveSlots.Run.joeKnown };

        /// <summary>For texts. A save may have been written by hand, so it is cleaned once more.</summary>
        public string Player
        {
            get
            {
                string name = UI.PlayerName.Clean(PlayerName);
                return name.Length > 0 ? name : Loc.T("name.player");
            }
        }
    }

    /// <summary>Somebody who speaks: name, face and voice.</summary>
    [CreateAssetMenu(menuName = "Mashed!/Diyalog Konuşmacısı", fileName = "Konusmaci")]
    public sealed class DialogueSpeaker : ScriptableObject
    {
        public enum Identity { Named, Player, Joe }

        [Tooltip("Player: the name that was typed. Joe: ?? until he has said his name. Named: the text of the key below.")]
        [SerializeField] Identity identity;
        [SerializeField] string nameKey;
        [Tooltip("Empty: no portrait, and the text takes its place.")]
        [SerializeField] Sprite portrait;
        [Tooltip("Looks to the left in the drawing: turned round, so that everybody looks at the text.")]
        [SerializeField] bool mirrored;
        [Header("Voice")]
        [Tooltip("One of them for every few letters. Empty: silent.")]
        [SerializeField] AudioClip[] blips = new AudioClip[0];
        [SerializeField, Range(0.4f, 2)] float pitch = 1;
        [SerializeField, Range(0, 0.4f)] float pitchSpread = 0.08f;
        [SerializeField, Range(0, 1)] float volume = 0.5f;
        [Tooltip("Times the speed of the box.")]
        [SerializeField, Range(0.3f, 3)] float speed = 1;

        public Identity Who => identity;
        public Sprite Portrait => portrait;
        public bool Mirrored => mirrored;
        public AudioClip[] Blips => blips;
        public float Pitch => pitch;
        public float PitchSpread => pitchSpread;
        public float Volume => volume;
        public float Speed => speed;

        public string NameIn(DialogueCast cast) =>
            identity == Identity.Player ? cast.Player : identity == Identity.Joe && !cast.JoeKnown ? Loc.T("name.unknown") : Loc.T(nameKey);
    }
}
