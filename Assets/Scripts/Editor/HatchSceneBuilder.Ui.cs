using PatatesJoe.Arena;
using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The UI of the pot scene: counter, prompt and the page of the potato that came out. The page keeps to the right 45
    // percent of the screen, the potato stands in the rest.
    static partial class HatchSceneBuilder
    {
        const float PageScale = 1.25f;

        static HatchController BuildUi(HatchStage stage)
        {
            EventSystem();
            var canvas = ScreenCanvas("Hatch UI");

            var area = Image(canvas, "Pot Target", Center, Vector2.zero, Vector2.zero, null, Color.clear, raycast: true);
            Stretch(area.rectTransform);
            var target = area.gameObject.AddComponent<PotTarget>();
            target.transition = Selectable.Transition.None;

            var leave = Button(canvas, "Leave", new Vector2(0, 1), new Vector2(152, -58), new Vector2(240, 64), "Ana menü", 28);
            var counterPlate = Image(canvas, "Counter", Top, new Vector2(0, -58), new Vector2(400, 68), UiArt.Plate, Coal);
            var counter = Display(counterPlate.transform, "Label", Center, Vector2.zero, new Vector2(380, 60), "", 38, Amber);
            var prompt = Image(canvas, "Prompt", Bottom, new Vector2(0, 104), new Vector2(700, 122), UiArt.Plate, Coal);
            var promptText = Display(prompt.transform, "Label", Center, new Vector2(0, 20), new Vector2(670, 62), "", 42, Cream);
            Label(prompt.transform, "Keys", Center, new Vector2(0, -34), new Vector2(670, 34), "Tıkla ya da Boşluk'a bas", 24, new Color(1, 0.95f, 0.84f, 0.8f));
            var found = BuildFound(canvas);

            var fill = Panel(canvas, "Page", new Vector2(0.775f, 0.5f), new Vector2(0, -8), new Vector2(800, 880));
            var ribbon = Image(fill.transform, "Ribbon", Top, new Vector2(0, -52), new Vector2(768, 84), UiArt.Plate, Color.gray);
            var rarity = Display(ribbon.transform, "Label", Center, Vector2.zero, new Vector2(740, 74), "", 50, Cream);
            var (page, scroll) = AlmanacBuilder.PageIn(fill.transform, below: 0, above: 0);
            var sheet = (RectTransform)scroll.transform; // Larger than in the almanac: here it is all there is to read.
            sheet.anchorMin = sheet.anchorMax = Center;
            sheet.anchoredPosition = new Vector2(0, 14);
            sheet.sizeDelta = new Vector2(768, 636) / PageScale;
            sheet.localScale = Vector3.one * PageScale;
            // The potato itself stands beside the page, so the drawing makes room. In a page that was rearranged by hand it stays.
            var picture = page.transform.Find("Head/Picture");
            var side = (RectTransform)page.transform.Find("Head/Side");
            if (picture != null && side != null)
            {
                picture.gameObject.SetActive(false);
                side.offsetMin = Vector2.zero;
            }
            AssetWriter.Set(page, ("showsMembers", false));
            var next = Button(fill.transform, "Next", Bottom, new Vector2(0, 58), new Vector2(460, 86), "Sıradaki saksı", 38, ButtonStyle.Primary);

            target.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = leave, selectOnLeft = leave };
            leave.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = target, selectOnRight = next };

            var audioManager = canvas.gameObject.AddComponent<AudioManager>();
            AssetWriter.Set(canvas.gameObject.AddComponent<PotSounds>(), ("stage", stage), ("sounds", ShopBuilder.Sounds), ("audioManager", audioManager));
            var hatch = canvas.gameObject.AddComponent<HatchController>();
            AssetWriter.Set(hatch,
                ("progression", ProgressionAssets.Rules()), ("stage", stage), ("target", target), ("counter", counter), ("prompt", prompt.gameObject),
                ("promptText", promptText), ("found", found), ("leave", leave), ("panel", (RectTransform)fill.transform.parent), ("ribbon", ribbon),
                ("rarity", rarity), ("page", page), ("pageScroll", scroll), ("next", next), ("nextLabel", next.GetComponentInChildren<Text>()));
            return hatch;
        }

        /// <summary>A narrow column at the left edge, clear of the potato.</summary>
        static FoundRow BuildFound(Transform canvas)
        {
            const int count = 8;
            const float size = 84;
            var root = Rect(canvas, "Found", new Vector2(0, 0.5f), new Vector2(76, -28), new Vector2(size, count * (size + 8)));
            var column = root.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childControlWidth = column.childControlHeight = column.childForceExpandHeight = false;
            column.spacing = 8;
            column.childAlignment = TextAnchor.UpperCenter;

            var slots = new GameObject[count];
            var papers = new GameObject[count];
            var pictures = new Image[count];
            var badges = new Image[count];
            var letters = new Text[count];
            var unknown = new GameObject[count];
            for (int i = 0; i < count; i++)
            {
                var slot = Image(root, "Slot " + (i + 1), Center, Vector2.zero, new Vector2(size, size), UiArt.Plate, Coal);
                slots[i] = slot.gameObject;
                unknown[i] = Display(slot.transform, "Unknown", Center, Vector2.zero, new Vector2(60, 60), "?", 40, new Color(0.62f, 0.55f, 0.53f)).gameObject;
                var paper = Image(slot.transform, "Paper", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Paper);
                Stretch(paper.rectTransform, 4);
                papers[i] = paper.gameObject;
                pictures[i] = Image(paper.transform, "Picture", Center, new Vector2(0, 2), new Vector2(66, 66), null, Color.white);
                pictures[i].preserveAspect = true;
                var ring = Image(paper.transform, "Rarity", new Vector2(1, 0), new Vector2(-12, 14), new Vector2(32, 32), PlaceholderArt.Circle, Coal);
                badges[i] = Image(ring.transform, "Fill", Center, Vector2.zero, new Vector2(28, 28), PlaceholderArt.Circle, Color.gray);
                letters[i] = Label(badges[i].transform, "Letter", Center, Vector2.zero, new Vector2(26, 22), "S", 15, Color.white);
            }
            var row = root.gameObject.AddComponent<FoundRow>();
            AssetWriter.Set(row, ("slots", slots), ("papers", papers), ("pictures", pictures), ("badges", badges), ("letters", letters), ("unknown", unknown));
            return row;
        }
    }
}
