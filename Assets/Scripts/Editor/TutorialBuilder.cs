using System.Linq;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The tutorial: two fixed decks, what Joe says before and after, and the guide beside the table. Everything is written once;
    /// afterwards the assets in Assets/Cards/Egitim and Assets/Cards/Diyalog/egitim_* are yours to change. No scene is touched.
    /// </summary>
    static class TutorialBuilder
    {
        const string Folder = "Assets/Cards/Egitim/", Talks = "Assets/Cards/Diyalog/egitim_", GuidePath = Folder + "Resources/TutorialGuide.prefab";
        /// <summary>Above the match, below the pause menu (10).</summary>
        const int Order = 4;

        /// <summary>
        /// The opening hand: a guard, a pair that makes a synergy, and one more. All of them are cards that do something without
        /// being asked to.
        /// </summary>
        static readonly string[] PlayerUnits = { "canli_kalkan", "vampir", "zombi", "kovboy", "frankenstein", "astronot", "asci", "ciftci" };
        static readonly string[] PlayerSpells = { "ketcap_roketi", "koruma_kalkani", "alev_topu" };
        static readonly string[] RivalUnits = { "korsan", "palyaco", "boksor", "asci", "korsan", "palyaco", "boksor", "palyaco" };

        [MenuItem("Mashed!/21. Eğitim Maçını Ekle", priority = 21)]
        public static void Add()
        {
            var campaign = CampaignChapters.Rules();
            var serialized = new SerializedObject(campaign).FindProperty("tutorial");
            if (serialized.objectReferenceValue == null) AssetWriter.Set(campaign, ("tutorial", Rules()));
            Guide();
            MatchSceneBuilder.BadgePrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Eğitim maçı hazır. Desteler ve sıra Assets/Cards/Egitim içinde.");
        }

        static TutorialRules Rules() => AssetWriter.GetOrCreate(Folder + "TutorialRules.asset", () =>
        {
            var rules = ScriptableObject.CreateInstance<TutorialRules>();
            AssetWriter.Set(rules, ("playerDeck", Deck("Odunc_Deste", PlayerUnits, PlayerSpells)), ("rivalDeck", Deck("Rakip_Deste", RivalUnits)), ("rivalHp", 600));
            return rules;
        });

        static DeckData Deck(string name, string[] units, params string[] spells) => AssetWriter.GetOrCreate(Folder + name + ".asset", () =>
        {
            var cards = CardCollectionUpdater.Refresh();
            var deck = ScriptableObject.CreateInstance<DeckData>();
            AssetWriter.Set(deck, ("units", units.Select(cards.Unit).ToArray()), ("spells", spells.Select(cards.Spell).ToArray()));
            return deck;
        });

        static DialogueScript Talk(string name, params string[] keys) => AssetWriter.GetOrCreate(Talks + name + ".asset",
            () => DialogueScript.Of(keys.Select(k => new DialogueLine("tutorial.talk." + k, Joe)).ToArray()));

        static DialogueSpeaker Joe => AssetDatabase.LoadAssetAtPath<DialogueSpeaker>("Assets/Cards/Diyalog/Konusmacilar/patates_joe.asset");

        static void Guide() => AssetWriter.GetOrCreatePrefab(GuidePath, () =>
        {
            var canvas = ScreenCanvas("TutorialGuide", Order);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();

            var marker = Rect(canvas, "Marker", Center, Vector2.zero, new Vector2(200, 200));
            const float thick = 7, corner = 46;
            foreach (int x in new[] { 0, 1 })
                foreach (int y in new[] { 0, 1 })
                {
                    var at = new Vector2(x, y);
                    var inward = new Vector2(x == 0 ? 1 : -1, y == 0 ? 1 : -1);
                    Bar(at, new Vector2(corner, thick), inward);
                    Bar(at, new Vector2(thick, corner), inward);
                }

            const float width = 500, height = 262;
            var bubble = Rect(canvas, "Bubble", new Vector2(1, 0.5f), new Vector2(-26 - width / 2, 118), new Vector2(width, height));
            var inside = ZeldaUi.Frame(bubble, "Frame", Center, Vector2.zero, new Vector2(width, height));
            foreach (var graphic in bubble.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false; // Only the buttons take clicks.

            var face = Image(inside.transform, "Face", new Vector2(0, 1), new Vector2(62, -62), new Vector2(92, 92), UiArt.Plate, new Color(0.45f, 0.6f, 0.34f));
            face.gameObject.AddComponent<Mask>();
            Image(face.transform, "Picture", Center, new Vector2(0, -3), new Vector2(92, 92), null, Color.white).sprite = Joe.Portrait;
            var body = Label(inside.transform, "Text", Center, Vector2.zero, Vector2.zero, "", 24, Cream, TextAnchor.UpperLeft);
            Stretch(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(122, 66);
            body.rectTransform.offsetMax = new Vector2(-18, -14);
            body.fontStyle = FontStyle.Normal;
            body.supportRichText = true;
            body.resizeTextMinSize = 17;
            var counter = Label(inside.transform, "Counter", new Vector2(0, 1), new Vector2(62, -124), new Vector2(92, 26), "", 18, Amber);

            var next = Button(inside.transform, "Next", new Vector2(1, 0), new Vector2(-92, 36), new Vector2(152, 46), "", 22, ButtonStyle.Primary);
            var skip = Button(inside.transform, "Skip", new Vector2(0, 0), new Vector2(116, 36), new Vector2(200, 46), "", 20);
            ZeldaUi.Localize(next.GetComponentInChildren<Text>(), "tutorial.next");
            ZeldaUi.Localize(skip.GetComponentInChildren<Text>(), "tutorial.skip");

            var guide = canvas.gameObject.AddComponent<TutorialGuide>();
            AssetWriter.Set(guide, ("group", group), ("bubble", bubble), ("body", body), ("counter", counter), ("next", next), ("skip", skip), ("marker", marker),
                ("before", Talk("once", "borrowed_1", "borrowed_2", "borrowed_3", "borrowed_4")), ("again", Talk("tekrar", "again_1", "again_2")),
                ("won", Talk("kazandi", "won_1", "won_2")), ("lost", Talk("kaybetti", "lost_1", "lost_2")));
            return canvas.gameObject;

            void Bar(Vector2 at, Vector2 size, Vector2 inward)
            {
                var edge = Image(marker, "Edge", at, inward * (size / 2 - Vector2.one * 2), size + Vector2.one * 4, null, Coal);
                Stretch(Image(edge.transform, "Line", Center, Vector2.zero, Vector2.zero, null, Amber).rectTransform, 2);
            }
        });
    }
}
