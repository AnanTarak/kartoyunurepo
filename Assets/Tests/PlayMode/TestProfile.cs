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
            SaveSlots.Reset();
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
            SaveSlots.Reset();
            GameFlow.Reset();
        }

        /// <summary>The same with save slots: this run is in slot 1 and loaded, the others are empty. Null: only the farm is done.</summary>
        internal static void UseSlot(SaveData save, RunInfo run = null)
        {
            UseNothing();
            Put(0, save, run ?? new RunInfo { playerName = "Ada", joeKnown = true, introDone = true });
            Assert.IsTrue(SaveSlots.Load(0));
        }

        /// <summary>The first start of the game: no save at all.</summary>
        internal static void UseNothing()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            SaveSlots.Reset();
            GameFlow.Reset();
        }

        /// <summary>Writes a run into a slot without loading it.</summary>
        internal static void Put(int slot, SaveData save, RunInfo run)
        {
            SaveFile.Write(Path.Combine(SaveFile.FolderOf(slot), "collection.json"), UnityEngine.JsonUtility.ToJson(save));
            SaveFile.Write(Path.Combine(SaveFile.FolderOf(slot), "run.json"), UnityEngine.JsonUtility.ToJson(run));
        }

        /// <summary>As after closing the game and loading the same slot again.</summary>
        internal static void Restart()
        {
            int? slot = SaveSlots.Active;
            SaveSlots.Reset();
            GameFlow.Reset();
            if (slot is int loaded) Assert.IsTrue(SaveSlots.Load(loaded));
        }
    }
}
