using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>
    /// Every play mode test runs on a profile in the temp folder, so none can touch the player's decks, medals or cards.
    /// Unless a test says otherwise it is a player who owns everything.
    /// </summary>
    [SetUpFixture]
    public sealed class TestProfile
    {
        /// <summary>One per editor: two that test at the same time must not share it.</summary>
        static readonly string Folder = Path.Combine(Path.GetTempPath(), "mashed_test_profile_" + Process.GetCurrentProcess().Id);

        [OneTimeSetUp]
        public void Begin()
        {
            SaveFile.TestFolder = Folder;
            MatchController.FixedFirst = PatatesJoe.Core.PlayerSide.One;
            Use(new SaveData { unlockEverything = true });
        }

        [OneTimeTearDown]
        public void End()
        {
            GameFlow.Reset();
            SaveFile.TestFolder = null;
            MatchController.FixedFirst = null;
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        }

        /// <summary>Starts over with this collection and no saved deck. Call it before the scene loads.</summary>
        internal static void Use(SaveData save)
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "collection.json"), UnityEngine.JsonUtility.ToJson(save));
            GameFlow.Reset();
        }
    }
}
