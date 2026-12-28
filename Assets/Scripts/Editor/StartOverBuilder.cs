using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>The button in the settings that takes the player back to the first pots, and the question before it.</summary>
    static class StartOverBuilder
    {
        /// <summary>Adds what is missing and leaves everything else where it is. False when nothing was.</summary>
        internal static bool AddTo(MainMenu menu)
        {
            if (IsSet(menu, "startOver")) return false;
            var fields = new SerializedObject(menu);
            var settings = ((GameObject)fields.FindProperty("settingsScreen").objectReferenceValue).transform;
            // Below the window, away from the volume and from "back".
            var button = Button(settings, "Start Over", Center, new Vector2(0, -366), new Vector2(340, 72), "Baştan Başla", 30);

            var screen = MenuSceneBuilder.Dim(menu.transform, "Start Over Screen", 0.62f);
            var window = Panel(screen, "Window", Center, Vector2.zero, new Vector2(860, 430)).transform;
            Display(window, "Title", Top, new Vector2(0, -66), new Vector2(780, 70), "Baştan başlansın mı?", 46, Amber);
            Label(window, "Text", Top, new Vector2(0, -196), new Vector2(760, 170),
                "Kartların, madalyaların ve kaydettiğin deste sıfırlanır.\nİlk 8 saksıyı yeniden kırarsın.", 30, Cream);
            var yes = Button(window, "Yes", Bottom, new Vector2(-185, 80), new Vector2(340, 80), "Sıfırla", 32, ButtonStyle.Primary);
            var no = Button(window, "No", Bottom, new Vector2(185, 80), new Vector2(340, 80), "Vazgeç", 32);
            screen.gameObject.SetActive(false);

            AssetWriter.Set(menu, ("startOver", button), ("startOverScreen", screen.gameObject), ("confirmStartOver", yes), ("cancelStartOver", no));

            // The way there has to say that there is more than sound. A label changed by hand stays.
            var open = (Button)fields.FindProperty("settings").objectReferenceValue;
            foreach (var label in settings.GetComponentsInChildren<Text>(true).Append(open.GetComponentInChildren<Text>(true)))
                if (label.text == "Ses Ayarları") AssetWriter.Set(label, ("m_Text", "Ayarlar"));
            return true;
        }
    }
}
