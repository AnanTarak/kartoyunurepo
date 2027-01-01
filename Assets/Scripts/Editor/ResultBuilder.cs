using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// XP bar and reward for a new level on the result of the match, and the account level on the player's plaque.
    /// MatchSceneBuilder calls it too, so a rebuilt scene has them as well.
    /// </summary>
    static class ResultBuilder
    {
        /// <summary>Adds only the parts that are missing. False when the scene already has everything.</summary>
        internal static bool AddTo(MatchHud hud)
        {
            bool changed = false;
            if (!SceneEdit.IsSet(hud, "progression"))
            {
                AssetWriter.Set(hud, ("progression", ProgressionAssets.Rules()));
                changed = true;
            }
            if (!SceneEdit.IsSet(hud, "levelProgress"))
            {
                AssetWriter.Set(hud, ("levelProgress", BuildProgress(hud.transform.Find("Result"))));
                changed = true;
            }
            if (!SceneEdit.IsSet(hud.PlayerPlaque, "level"))
            {
                AssetWriter.Set(hud.PlayerPlaque, ("level", BuildLevelTag(hud.PlayerPlaque.transform.Find("Content"))));
                changed = true;
            }
            return changed;
        }

        /// <summary>The bar goes below the medals, the reward for a new level above the big word.</summary>
        static LevelProgress BuildProgress(Transform result)
        {
            var plate = Panel(result, "Level", Center, new Vector2(0, -350), new Vector2(640, 112)).transform;
            var level = Display(plate, "Level", new Vector2(0, 1), new Vector2(112, -32), new Vector2(180, 40), "", 30, Amber, TextAnchor.MiddleLeft);
            var gained = Display(plate, "Gained", Top, new Vector2(0, -32), new Vector2(170, 40), "", 30, new Color(0.72f, 1, 0.55f));
            var amount = Display(plate, "Amount", Vector2.one, new Vector2(-122, -32), new Vector2(200, 34), "", 22, Cream, TextAnchor.MiddleRight);
            var track = Image(plate, "Track", Bottom, new Vector2(0, 28), new Vector2(580, 20), null, new Color(0, 0, 0, 0.55f));
            var bar = Image(track.transform, "Bar", Center, Vector2.zero, Vector2.zero, null, Ember);
            Stretch(bar.rectTransform);

            var window = Panel(result, "New Level", Center, new Vector2(0, 296), new Vector2(860, 180));
            var title = Display(window.transform, "Title", Top, new Vector2(0, -54), new Vector2(700, 80), "", 64, Amber);
            var row = Rect(window.transform, "Reward", Bottom, new Vector2(0, 42), new Vector2(800, 52));
            var line = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.childControlWidth = line.childControlHeight = line.childForceExpandWidth = line.childForceExpandHeight = false;
            line.childAlignment = TextAnchor.MiddleCenter;
            line.spacing = 16;
            var pots = Reward(row, "Pots", UiArt.Pot, Color.white, 170);
            var medals = Reward(row, "Medals", UiArt.Medal, Color.white, 268);
            var playerHp = Reward(row, "Player HP", PlaceholderArt.Heart, new Color(1, 0.35f, 0.32f), 290);
            var newLevel = (RectTransform)window.transform.parent;
            newLevel.gameObject.SetActive(false);

            var progress = plate.parent.gameObject.AddComponent<LevelProgress>();
            AssetWriter.Set(progress, ("level", level), ("gained", gained), ("amount", amount), ("bar", bar.rectTransform),
                ("newLevel", newLevel), ("newLevelTitle", title), ("pots", pots), ("medals", medals), ("playerHp", playerHp));
            return progress;
        }

        static Text Reward(Transform row, string name, Sprite icon, Color tint, float width)
        {
            var part = Rect(row, name, Center, Vector2.zero, new Vector2(width, 52));
            Image(part, "Icon", new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(42, 42), icon, tint).preserveAspect = true;
            return Display(part, "Label", new Vector2(0, 0.5f), new Vector2(26 + width / 2, 0), new Vector2(width - 56, 40), "", 25, Cream, TextAnchor.MiddleLeft);
        }

        /// <summary>Between the name and the heart.</summary>
        static Text BuildLevelTag(Transform content)
        {
            var tag = Image(content, "Level", new Vector2(0, 1), new Vector2(111, -29), new Vector2(62, 28), UiArt.Plate, Rust);
            return Display(tag.transform, "Label", Center, Vector2.zero, new Vector2(54, 22), "", 18, Cream);
        }
    }
}
