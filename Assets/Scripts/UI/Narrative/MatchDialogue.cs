using System.Collections;
using System.Collections.Generic;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Lets the rival and Patates Joe speak during a match: listens to <see cref="MatchNarrative.Cue"/> and holds the match
    /// while a line is up. It comes into the match scene by itself, with the remarks from Resources/MatchDialogue, so the
    /// scene knows nothing of it. Whatever it holds it gives back when it goes.
    /// </summary>
    public sealed class MatchDialogue : MonoBehaviour
    {
        const string Asset = "MatchDialogue";

        readonly HashSet<MatchRemark> _said = new HashSet<MatchRemark>();
        DialogueBox _box;
        bool _holds;

        internal MatchDialogueSet Set { get; set; }
        internal DialogueBox Box => _box;
        internal bool Speaks => _holds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Listen()
        {
            SceneManager.sceneLoaded -= Join;
            SceneManager.sceneLoaded += Join;
        }

        static void Join(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameFlow.MatchScene) return;
            var set = Resources.Load<MatchDialogueSet>(Asset);
            if (set == null || set.Remarks.Count == 0) return;
            var dialogue = new GameObject("Match Dialogue").AddComponent<MatchDialogue>();
            SceneManager.MoveGameObjectToScene(dialogue.gameObject, scene);
            dialogue.Set = set;
        }

        void OnEnable() => MatchNarrative.Cue += Hear;

        void OnDisable()
        {
            MatchNarrative.Cue -= Hear;
            if (_holds && _box != null) _box.Close();
            LetGo();
        }

        void Hear(MatchCueInfo info)
        {
            if (info.Cue == MatchCue.Started) _said.Clear(); // A new match in the same scene.
            if (_holds || Set == null) return; // Nobody interrupts, and nothing piles up.
            foreach (var remark in Set.Remarks)
            {
                if (!remark.Fits(info) || remark.OncePerMatch && _said.Contains(remark)) continue;
                // He has no name yet, or the player does not have him.
                if (remark.Speaker != null && remark.Speaker.Who == DialogueSpeaker.Identity.Joe && !SaveSlots.Run.joeKnown) continue;
                if (remark.Chance < 1 && Random.value >= remark.Chance) continue;
                _said.Add(remark);
                StartCoroutine(Say(remark));
                return;
            }
        }

        IEnumerator Say(MatchRemark remark)
        {
            _box = DialogueBox.Get();
            if (_box == null) yield break;
            _holds = true;
            MatchNarrative.Hold();
            var script = DialogueScript.Of(new DialogueLine(remark.Key, remark.Speaker));
            yield return _box.Play(script, null, Set.Stay, pausesWithGame: true);
            Destroy(script);
            LetGo();
        }

        void LetGo()
        {
            if (!_holds) return;
            _holds = false;
            MatchNarrative.Release();
        }
    }
}
