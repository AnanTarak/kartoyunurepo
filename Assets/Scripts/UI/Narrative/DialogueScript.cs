using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.UI
{
    [Serializable]
    public sealed class DialogueLine
    {
        [Tooltip("Key in the text tables. {0} in the text is the player's name.")]
        [SerializeField] string key;
        [SerializeField] DialogueSpeaker speaker;
        [Tooltip("Empty: that of the speaker.")]
        [SerializeField] Sprite portrait;
        [Tooltip("Times the speed of the speaker. 0 counts as 1.")]
        [SerializeField, Range(0, 3)] float speed = 1;
        [Tooltip("Said when the line stands there in full, and also when it is skipped. Who plays the script knows what it means.")]
        [SerializeField] string signal;

        public string Key => key;
        public DialogueSpeaker Speaker => speaker;
        public Sprite Portrait => portrait != null || speaker == null ? portrait : speaker.Portrait;
        public float Speed => (speed > 0 ? speed : 1) * (speaker != null ? speaker.Speed : 1);
        public string Signal => signal;

        public DialogueLine() { }

        public DialogueLine(string key, DialogueSpeaker speaker, string signal = null)
        {
            this.key = key;
            this.speaker = speaker;
            this.signal = signal;
        }
    }

    /// <summary>Lines that are spoken one after the other. Skipping leads to its end and never beyond: what must happen comes between two scripts.</summary>
    [CreateAssetMenu(menuName = "Mashed!/Diyalog", fileName = "Diyalog")]
    public sealed class DialogueScript : ScriptableObject
    {
        [SerializeField] DialogueLine[] lines = new DialogueLine[0];

        public IReadOnlyList<DialogueLine> Lines => lines;

        /// <summary>For lines that are chosen at runtime.</summary>
        public static DialogueScript Of(params DialogueLine[] lines)
        {
            var script = CreateInstance<DialogueScript>();
            script.lines = lines;
            return script;
        }
    }
}
