using System;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEngine;
using static PatatesJoe.EditorTools.UiFactory;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Rival decks that change and medals after the match, in the match scene. MatchSceneBuilder calls it too, so a rebuilt
    /// scene has them as well.
    /// </summary>
    static class RivalBuilder
    {
        /// <summary>Adds only the parts that are missing. False when the scene already has everything.</summary>
        internal static bool AddTo(MatchController controller, MatchHud hud)
        {
            bool changed = Fill(hud.Inspect, "progression", ProgressionAssets.Rules);
            changed |= Fill(controller, "progression", ProgressionAssets.Rules);
            changed |= Fill(controller, "rivalRules", Rules);
            changed |= Fill(controller, "sounds", () => ShopBuilder.Sounds);
            changed |= Fill(hud, "medalsEarned", () => Display(MedalPlate(hud), "Earned", Center, new Vector2(0, 21), new Vector2(400, 58), "", 48, Amber));
            changed |= Fill(hud, "medalsTotal", () => Display(MedalPlate(hud), "Total", Center, new Vector2(0, -31), new Vector2(400, 38), "", 28, Cream));
            return changed;
        }

        /// <summary>In the free place below the two buttons of the result.</summary>
        static Transform MedalPlate(MatchHud hud)
        {
            var result = hud.transform.Find("Result");
            var plate = result.Find("Medals/Fill");
            return plate != null ? plate : Panel(result, "Medals", Center, new Vector2(0, -212), new Vector2(440, 136)).transform;
        }

        static bool Fill(Object target, string field, Func<Object> make)
        {
            if (SceneEdit.IsSet(target, field)) return false;
            AssetWriter.Set(target, (field, make()));
            return true;
        }

        /// <summary>Created once; every value in it is yours to change.</summary>
        static RivalDeckRules Rules()
        {
            var rules = AssetWriter.GetOrCreate("Assets/Cards/_Rakip.asset", ScriptableObject.CreateInstance<RivalDeckRules>);
            Fill(rules, "collection", CardCollectionUpdater.Refresh);
            return rules;
        }
    }
}
