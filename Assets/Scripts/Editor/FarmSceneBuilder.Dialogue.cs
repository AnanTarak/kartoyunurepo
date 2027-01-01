using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static PatatesJoe.EditorTools.BlenderImport;

namespace PatatesJoe.EditorTools
{
    // Who speaks and what. The texts themselves are in the text tables.
    static partial class FarmSceneBuilder
    {
        const string Talks = "Assets/Cards/Diyalog/";

        static DialogueSpeaker PlayerSpeaker => Speaker("oyuncu", DialogueSpeaker.Identity.Player, "name.player", null, 1, 0.34f);
        static DialogueSpeaker JoeSpeaker => Speaker("patates_joe", DialogueSpeaker.Identity.Joe, "name.joe", "Assets/Art/Cards/patates_joe.png", 1, 0.5f);
        static DialogueSpeaker RivalSpeaker => Speaker("rakip", DialogueSpeaker.Identity.Named, "name.rival", null, 1, 0.45f);

        static void Dialogues()
        {
            _ = FirstSight;
            _ = Talk;
            _ = AfterName;
            _ = VisitTalks;
            _ = RivalSpeaker;
            // One line at the start of the first chapter. More of them: add rows to the asset.
            AssetWriter.GetOrCreate(Talks + "Resources/MatchDialogue.asset", () => MatchDialogueSet.Of(2.4f,
                new MatchRemark("dialogue.match.first", JoeSpeaker, MatchCue.Started, chapter: 1)));
        }

        static DialogueScript FirstSight => Script("ciftlik_ilk_bakis", ("dialogue.farm.first_sight", PlayerSpeaker, null));

        static DialogueScript Talk => Script("ciftlik_tanisma",
            ("dialogue.farm.talk_1", PlayerSpeaker, FarmController.JoeUp),
            ("dialogue.farm.talk_2", JoeSpeaker, FarmController.JoeDown),
            ("dialogue.farm.talk_3", PlayerSpeaker, null),
            ("dialogue.farm.talk_4", JoeSpeaker, null),
            ("dialogue.farm.talk_5", PlayerSpeaker, null),
            ("dialogue.farm.talk_6", JoeSpeaker, FarmController.JoeHop),
            ("dialogue.farm.talk_7", PlayerSpeaker, null),
            ("dialogue.farm.talk_8", JoeSpeaker, FarmController.JoeKnown));

        static DialogueScript AfterName => Script("ciftlik_isimden_sonra",
            ("dialogue.farm.after_1", JoeSpeaker, null),
            ("dialogue.farm.after_2", PlayerSpeaker, null),
            ("dialogue.farm.after_3", JoeSpeaker, FarmController.JoeHop));

        /// <summary>
        /// Who speaks in the talks after the story, J for Joe and P for the player; * lets Joe hop. Talk n has the keys
        /// dialogue.farm.visit_n_1, _2 and so on. The first three are from before that and have one line and one key each.
        /// </summary>
        static readonly string[] LaterTalks = { "J", "JJ*", "PJ", "J", "PJJ", "JPJ", "PJJ", "J*", "JJ", "JPJ*", "PJ", "J*" };

        static DialogueScript[] VisitTalks => Enumerable.Range(1, 3)
            .Select(i => Script("ciftlik_ziyaret_" + i, ("dialogue.farm.visit_" + i, JoeSpeaker, null)))
            .Concat(LaterTalks.Select((who, i) => Script("ciftlik_ziyaret_" + (i + 4), Lines(who, "dialogue.farm.visit_" + (i + 4) + "_")))).ToArray();

        static (string, DialogueSpeaker, string)[] Lines(string who, string key)
        {
            string voices = who.TrimEnd('*');
            return voices.Select((v, i) => (key + (i + 1), v == 'J' ? JoeSpeaker : PlayerSpeaker,
                who != voices && i == voices.Length - 1 ? FarmController.JoeHop : null)).ToArray();
        }

        /// <summary>
        /// Creates the talks that are missing and adds them to the list in the scene, behind those that are there. Changes
        /// nothing else, and nothing at all the second time. For -executeMethod.
        /// </summary>
        public static void AddVisits()
        {
            var talks = VisitTalks;
            AssetDatabase.SaveAssets();
            SceneEdit.InScene(ScenePath, scene =>
            {
                var controller = new SerializedObject(SceneEdit.Find<FarmController>(scene));
                var list = controller.FindProperty("visits");
                var there = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var missing = talks.Except(there).ToArray();
                foreach (var talk in missing) list.GetArrayElementAtIndex(list.arraySize++).objectReferenceValue = talk;
                controller.ApplyModifiedPropertiesWithoutUndo();
                if (missing.Length > 0) EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"Mashed!: {missing.Length} yeni tarla sohbeti eklendi, listede {list.arraySize}.");
                return missing.Length > 0;
            });
        }

        static DialogueScript Script(string name, params (string key, DialogueSpeaker speaker, string signal)[] lines) =>
            AssetWriter.GetOrCreate($"{Talks}{name}.asset", () => DialogueScript.Of(lines.Select(l => new DialogueLine(l.key, l.speaker, l.signal)).ToArray()));

        static DialogueSpeaker Speaker(string name, DialogueSpeaker.Identity identity, string nameKey, string portrait, float pitch, float volume) =>
            AssetWriter.GetOrCreate($"{Talks}Konusmacilar/{name}.asset", () =>
            {
                var speaker = ScriptableObject.CreateInstance<DialogueSpeaker>();
                string voice = identity == DialogueSpeaker.Identity.Joe ? "joe" : name;
                AssetWriter.Set(speaker, ("identity", identity), ("nameKey", nameKey), ("portrait", portrait != null ? Load<Sprite>(portrait) : null), ("pitch", pitch), ("volume", volume),
                    ("blips", Enumerable.Range(1, 3).Select(i => Load<AudioClip>($"{Talks}Ses/{voice}_{i}.wav")).ToArray()));
                return speaker;
            });
    }
}
