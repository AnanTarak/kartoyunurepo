using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>Saved: append only. None is what runs from before the tutorial say: they are never led into it.</summary>
    public enum TutorialState
    {
        None = 0,
        /// <summary>Comes right after the first pots, and again whenever the run is continued.</summary>
        Due = 1,
        /// <summary>It was finished, won or lost. Until chapter 1 is won it is still played as the tutorial.</summary>
        Played = 2
    }

    /// <summary>What run.json of a slot holds. Append fields only.</summary>
    [Serializable]
    public sealed class RunInfo
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        /// <summary>Empty until the player has typed one.</summary>
        public string playerName = "";
        /// <summary>Joe has said his name. Until then he is "??".</summary>
        public bool joeKnown;
        /// <summary>The farm is over: Joe is in the deck and the pots may be broken.</summary>
        public bool introDone;
        /// <summary>UTC, round trip format ("o").</summary>
        public string createdAt = "";
        public string lastPlayedAt = "";
        public TutorialState tutorial;
    }

    public enum SlotState
    {
        Empty, Used,
        /// <summary>Its collection.json is broken. It is neither loaded nor written over; the player can put it away.</summary>
        Unreadable
    }

    /// <summary>What the slot screen says about a save. Reading it changes nothing on disk.</summary>
    public sealed class SlotSummary
    {
        public SlotState State;
        /// <summary>Empty until the player has typed one.</summary>
        public string PlayerName = "";
        /// <summary>0 to 100: 60 for the chapters won and 40 for the cards owned. 100 only when nothing is left.</summary>
        public int Percent;
        public int Cards, AllCards;
        public int Level = 1, Xp;
        /// <summary>For the next level. 0 at the highest one.</summary>
        public int XpNeeded;
        public int Medals;
        /// <summary>Local time. Null when the file does not say.</summary>
        public DateTime? LastPlayed;
        public bool IntroDone;
    }

    /// <summary>
    /// The three campaign saves. Each has a folder of its own, saves/slot1 to slot3, with collection.json (cards, XP, medals,
    /// chapters), deck.json and run.json. <see cref="SaveFile.PathOf"/> leads into the folder of the active slot, so that
    /// nothing of one run ever reaches another.
    /// </summary>
    public static class SaveSlots
    {
        public const int Count = 3;
        const string RunFile = "run.json", CollectionFile = "collection.json", DeckFile = "deck.json";

        static RunInfo _run;
        static bool _runUnreadable;

        /// <summary>From 0. Null: no run is loaded.</summary>
        public static int? Active { get; private set; }

        /// <summary>The run that is loaded, never null. Without a slot it lives only in memory. After a change call <see cref="SaveRun"/>.</summary>
        public static RunInfo Run => _run = _run ?? new RunInfo();

        /// <summary>Another number each time a run is loaded, begun or left. Whoever keeps state of a run compares it.</summary>
        public static int Session { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() => Use(null, null);

        static void Use(int? slot, RunInfo run, bool unreadable = false)
        {
            Active = slot;
            _run = run;
            _runUnreadable = unreadable;
            Session++;
        }

        /// <summary>Continues the run of this slot. False, and nothing changes, when it is empty or cannot be read.</summary>
        public static bool Load(int slot)
        {
            if (StateOf(slot) != SlotState.Used) return false;
            var run = ReadRun(slot, out bool unreadable);
            Use(slot, run, unreadable);
            return true;
        }

        /// <summary>Starts a new run in an empty slot. A slot in use has to be cleared first, so that no run is lost by mistake.</summary>
        public static bool Begin(int slot)
        {
            if (StateOf(slot) != SlotState.Empty) return false;
            Use(slot, new RunInfo { createdAt = Now, tutorial = TutorialState.Due });
            if (SaveRun()) return true;
            Unload(); // Better no run than one that is lost when the game closes.
            return false;
        }

        /// <summary>Leaves the run. It is on disk already.</summary>
        public static void Unload() => Use(null, null);

        /// <summary>
        /// Empties a slot. Its folder is kept as slot1.onceki, or with a number if there is one already, so the run can still
        /// be brought back by hand. A run that is loaded is left first.
        /// </summary>
        public static bool Clear(int slot)
        {
            if (Active == slot) Unload();
            string folder = SaveFile.FolderOf(slot);
            if (!Directory.Exists(folder)) return true;
            string kept = folder + ".onceki";
            for (int i = 2; Directory.Exists(kept); i++) kept = $"{folder}.onceki{i}";
            try
            {
                Directory.Move(folder, kept); // In one step: never half a slot.
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Slot {slot + 1} could not be put away ({e.Message}).");
                return false;
            }
        }

        /// <summary>Writes run.json. Without a slot there is nothing to write.</summary>
        public static bool SaveRun()
        {
            if (!(Active is int slot)) return false;
            Run.version = RunInfo.CurrentVersion;
            Run.lastPlayedAt = Now;
            string path = InSlot(slot, RunFile);
            try
            {
                if (_runUnreadable) SaveFile.SetAside(path);
                _runUnreadable = false;
                SaveFile.Write(path, JsonUtility.ToJson(Run, true));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"The run could not be saved ({e.Message}).");
                return false;
            }
        }

        /// <summary>A file was saved. When it belongs to the loaded run, the run was played just now.</summary>
        internal static void Played(string path)
        {
            if (Active is int slot && Path.GetDirectoryName(path) == SaveFile.FolderOf(slot)) SaveRun();
        }

        static string Now => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        static string InSlot(int slot, string file) => Path.Combine(SaveFile.FolderOf(slot), file);

        // ---- What is in a slot ----

        public static SlotState StateOf(int slot)
        {
            if (slot < 0 || slot >= Count) throw new ArgumentOutOfRangeException(nameof(slot));
            string collection = InSlot(slot, CollectionFile);
            if (File.Exists(collection)) return PlayerProgress.CanRead(collection) ? SlotState.Used : SlotState.Unreadable;
            return File.Exists(InSlot(slot, RunFile)) || File.Exists(InSlot(slot, DeckFile)) ? SlotState.Used : SlotState.Empty;
        }

        public static SlotSummary Describe(int slot, ProgressionRules rules)
        {
            var summary = new SlotSummary { State = StateOf(slot), AllCards = rules.Collection.InOrder().Count() };
            if (summary.State != SlotState.Used) return summary;
            var run = ReadRun(slot, out _);
            var progress = new PlayerProgress(rules, InSlot(slot, CollectionFile), new SeededRandom(1));
            summary.PlayerName = run.playerName;
            summary.IntroDone = run.introDone;
            summary.Cards = rules.Collection.InOrder().Count(progress.Unlocks.IsUnlocked);
            summary.Percent = PercentOf(progress.ChaptersWon, rules.Campaign != null ? rules.Campaign.Chapters.Count : 0, summary.Cards, summary.AllCards);
            summary.Level = progress.Level;
            summary.Xp = progress.Xp;
            summary.XpNeeded = progress.Level < rules.Economy.MaxLevel ? rules.Economy.XpToNext(progress.Level) : 0;
            summary.Medals = progress.Medals;
            if (DateTime.TryParse(run.lastPlayedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var played))
                summary.LastPlayed = played.ToLocalTime();
            return summary;
        }

        /// <summary>Rounded down, so that 100 means that nothing is left.</summary>
        internal static int PercentOf(int chapters, int allChapters, int cards, int allCards)
        {
            double won = allChapters > 0 ? Math.Min(1.0, (double)chapters / allChapters) : 1;
            double owned = allCards > 0 ? Math.Min(1.0, (double)cards / allCards) : 1;
            return (int)Math.Floor(60 * won + 40 * owned + 1e-6);
        }

        /// <summary>
        /// Without a readable run.json the cards tell how far the run is: whoever has some is past the farm. Then only the name
        /// is lost.
        /// </summary>
        static RunInfo ReadRun(int slot, out bool unreadable)
        {
            string path = InSlot(slot, RunFile);
            unreadable = false;
            if (File.Exists(path))
            {
                try
                {
                    var run = JsonUtility.FromJson<RunInfo>(File.ReadAllText(path));
                    if (run != null)
                    {
                        run.playerName = run.playerName ?? "";
                        return run;
                    }
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException) { }
                unreadable = true;
            }
            bool past = File.Exists(InSlot(slot, CollectionFile)) || File.Exists(InSlot(slot, DeckFile));
            return new RunInfo { introDone = past, joeKnown = past };
        }

        // ---- The single save from before the slots ----

        /// <summary>
        /// Copies the old save into slot 1, once: when there are no slots yet. The old files stay as they are. The farm counts
        /// as done, so Joe joins right away. Built beside its place and moved there in one step, so that closing the game in
        /// the middle leaves no half slot; the next start begins again.
        /// </summary>
        public static bool Migrate(ProgressionRules rules)
        {
            string saves = Path.Combine(SaveFile.Root, SaveFile.SlotsFolder), fresh = saves + ".new";
            string collection = Path.Combine(SaveFile.Root, CollectionFile), deck = Path.Combine(SaveFile.Root, DeckFile);
            if (Directory.Exists(saves) || !File.Exists(collection)) return false;
            try
            {
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true); // Only ever a copy that was not finished.
                string slot = Path.Combine(fresh, Path.GetFileName(SaveFile.FolderOf(0)));
                Directory.CreateDirectory(slot);
                string copy = Path.Combine(slot, CollectionFile);
                File.Copy(collection, copy);
                if (File.Exists(deck)) File.Copy(deck, Path.Combine(slot, DeckFile));
                if (PlayerProgress.CanRead(copy)) new PlayerProgress(rules, copy, new SeededRandom(1)).JoinStory();
                string played = File.GetLastWriteTimeUtc(collection).ToString("o", CultureInfo.InvariantCulture);
                SaveFile.Write(Path.Combine(slot, RunFile), JsonUtility.ToJson(
                    new RunInfo { introDone = true, joeKnown = true, createdAt = played, lastPlayedAt = played }, true));
                Directory.Move(fresh, saves);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"The old save could not be copied into slot 1 ({e.Message}). It is still where it was.");
                return false;
            }
        }
    }
}
