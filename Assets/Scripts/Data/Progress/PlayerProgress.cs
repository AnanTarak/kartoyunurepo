using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    // Shown to the player through TurkishText.
    public enum BuyResult
    {
        Ok, NotEnoughMedals,
        /// <summary>A spell the player has. Also said of everything while every card is open for testing.</summary>
        AlreadyOwned,
        PotOnly,
        /// <summary>A card of the story, see <see cref="PotatoCardData.IsStoryCard"/>.</summary>
        StoryOnly,
        /// <summary>The player has all copies that the upgrades of this unit need, or of all units when asked about a pot.</summary>
        CopiesFull
    }

    /// <summary>
    /// What the player owns: cards, medals and pots that wait to be broken. Every change that costs or gives something is on
    /// disk before the method returns, so closing the game in the middle of an animation neither loses nor repeats it.
    /// </summary>
    public sealed class PlayerProgress
    {
        /// <summary>No number in the file gets higher, so that no sum of two can overflow.</summary>
        const int Most = 1000000000;

        readonly ProgressionRules _rules;
        readonly IRandom _random;
        readonly string _path;
        readonly SaveData _save;
        bool _unreadable;

        public PlayerProgress(ProgressionRules rules) : this(rules, SaveFile.PathOf("collection.json"), new SeededRandom((ulong)DateTime.Now.Ticks)) { }

        /// <summary>Tests use their own file and seed.</summary>
        public PlayerProgress(ProgressionRules rules, string path, IRandom random)
        {
            _rules = rules;
            _path = path;
            _random = random;
            _save = path != null ? Read() : new SaveData();
            Unlocks = new UnlockState(rules.Unlocks, _save);
            AddXp(0); // The rules or the cards may have changed since the last time.
            Settle();
        }

        /// <summary>Lives only in memory, with every card open. The sandbox uses it: whatever happens there reaches no file.</summary>
        public static PlayerProgress Everything(ProgressionRules rules)
        {
            var progress = new PlayerProgress(rules, null, new SeededRandom(1));
            progress._save.unlockEverything = true;
            return progress;
        }

        /// <summary>Medals, pots, cards, copies, upgrades or the level changed.</summary>
        public event Action Changed;

        public ProgressionRules Rules => _rules;
        public UnlockState Unlocks { get; }
        public int Medals => _save.medals;

        IEnumerable<PotatoCardData> Units => _rules.Collection.Units.Where(u => u != null);
        /// <summary>Those of the story come to the player there, never out of a pot or the shop.</summary>
        IEnumerable<PotatoCardData> Findable => Units.Where(u => !u.IsStoryCard);
        int Missing => Findable.Count(u => !Unlocks.IsUnlocked(u));

        /// <summary>
        /// Units the next pot can hold, exclusives included. The pots of the first run hold only what the player does not own.
        /// After that everything comes again, as an extra copy, until a unit has all copies its upgrades need.
        /// </summary>
        public IEnumerable<PotatoCardData> UnitsInPots => FreePots > 0 ? Findable.Where(u => !Unlocks.IsUnlocked(u)) : Findable.Where(u => RoomFor(u) > 0);

        /// <summary>How often the player can still get this unit: once to own it, then as a copy.</summary>
        int RoomFor(PotatoCardData card) => Unlocks.Everything || card.IsStoryCard ? 0
            : (Unlocks.IsUnlocked(card) ? 0 : 1) + Mathf.Max(0, _rules.Economy.CopiesToTop(EliteOf(card)) - ExtraCopies(card));

        /// <summary>Pots that can still be filled, all units together.</summary>
        int Room => Units.Sum(RoomFor);

        /// <summary>
        /// Pots that nobody paid for: the rest of the first run. Whoever still owns too few units for a deck then gets the
        /// missing ones on top: a player without Joe, or one whose cards were taken out of the project. Without a deck there would be no way to earn medals. Never
        /// more than there are units left to find, because none of them repeats a card.
        /// </summary>
        int FreePots => Mathf.Min(Missing, Mathf.Max(0, _save.starterDone ? 0 : _rules.Pots.StarterPots - _save.starterPotsOpened,
            DeckRules.MinUnits - Units.Count(Unlocks.IsUnlocked)));

        /// <summary>The first run is over: the player has enough units for a deck.</summary>
        public bool StarterDone => FreePots == 0;

        /// <summary>Pots to break now. Never more than can be filled.</summary>
        public int PotsWaiting => Mathf.Min(FreePots + _save.boughtPots, Room);

        /// <summary>
        /// Draws a unit and hands it to the player, as a copy if they own it: then <see cref="ExtraCopies"/> is above zero.
        /// Null when no pot is waiting.
        /// </summary>
        public PotatoCardData OpenPot()
        {
            if (PotsWaiting == 0) return null;
            var card = _rules.Pots.Roll(_random, UnitsInPots);
            if (FreePots > 0) _save.starterPotsOpened++;
            else _save.boughtPots--;
            Give(card);
            Commit();
            return card;
        }

        /// <summary>The cards of the story join, i.e. Patates Joe. Once: false when the player has them.</summary>
        public bool JoinStory()
        {
            var joining = Units.Where(u => u.IsStoryCard && !_save.unlocked.Contains(u.Id)).ToArray();
            if (joining.Length == 0) return false;
            foreach (var card in joining) _save.unlocked.Add(card.Id);
            Commit();
            return true;
        }

        void Give(CardData card)
        {
            if (!Unlocks.IsUnlocked(card))
            {
                Unlocks.Unlock(card);
                return;
            }
            var copies = CopiesOf(card);
            if (copies == null) _save.copies.Add(copies = new CardCopies { id = card.Id });
            copies.extra++;
        }

        /// <summary>
        /// What <see cref="Buy"/> would answer. The shop asks this to draw its buttons. Units stay on sale as copies after the
        /// first one; a spell has no upgrades and is sold once.
        /// </summary>
        public BuyResult Check(CardData card)
        {
            if (Unlocks.Everything) return BuyResult.AlreadyOwned;
            var source = _rules.Shop.SourceOf(card);
            if (source == UnlockSource.Story) return BuyResult.StoryOnly;
            if (source == UnlockSource.PotOnly) return BuyResult.PotOnly;
            if (card is PotatoCardData unit)
            {
                if (RoomFor(unit) == 0) return BuyResult.CopiesFull;
            }
            else if (Unlocks.IsUnlocked(card)) return BuyResult.AlreadyOwned;
            return _save.medals < _rules.Shop.PriceOf(card) ? BuyResult.NotEnoughMedals : BuyResult.Ok;
        }

        /// <summary>A pot that has nothing left to give after this is paid back at once.</summary>
        public BuyResult Buy(CardData card)
        {
            var result = Check(card);
            if (result != BuyResult.Ok) return result;
            _save.medals -= _rules.Shop.PriceOf(card);
            Give(card);
            Commit();
            return result;
        }

        /// <summary>CopiesFull: the pots that wait already hold everything that is left to get.</summary>
        public BuyResult CheckPot() => Unlocks.Everything ? BuyResult.AlreadyOwned
            : PotsWaiting >= Room ? BuyResult.CopiesFull
            : _save.medals < _rules.Shop.PotPrice ? BuyResult.NotEnoughMedals : BuyResult.Ok;

        /// <summary>Pays for a pot. It waits until <see cref="OpenPot"/>.</summary>
        public BuyResult BuyPot()
        {
            var result = CheckPot();
            if (result != BuyResult.Ok) return result;
            _save.medals -= _rules.Shop.PotPrice;
            _save.boughtPots++;
            Commit();
            return result;
        }

        /// <summary>
        /// Pays for a match that was played to its end. With a chapter of the campaign, counted from 0, a win also opens the
        /// next one.
        /// </summary>
        public MatchReward RewardMatch(bool won, int? chapter = null)
        {
            int medals = _rules.Shop.MedalsFor(won);
            Earn(medals);
            if (won && chapter == _save.chaptersWon) _save.chaptersWon++;
            var gain = AddXp(_rules.Economy.XpFor(won));
            Commit();
            return new MatchReward(medals, gain);
        }

        // ---- Account level ----

        public int Level => _save.level;
        /// <summary>Within the level, see <see cref="EconomyConfig.XpToNext"/>.</summary>
        public int Xp => _save.xp;
        public int PlayerHp => _rules.Economy.PlayerHp(Level);
        /// <summary>Chapters of the campaign the player has won. The one with this index is the next.</summary>
        public int ChaptersWon => _save.chaptersWon;

        XpGain AddXp(int xp)
        {
            int before = _save.level, medals = 0;
            _save.xp = Mathf.Min(Most, _save.xp + xp);
            while (_save.level < _rules.Economy.MaxLevel && _save.xp >= _rules.Economy.XpToNext(_save.level))
            {
                _save.xp -= _rules.Economy.XpToNext(_save.level);
                medals += _rules.Economy.MedalsForLevel(_save.level);
                _save.level++;
            }
            if (_save.level >= _rules.Economy.MaxLevel) _save.xp = 0;
            int gained = _save.level - before;
            Earn(medals);
            _save.boughtPots = Mathf.Min(Most, _save.boughtPots + gained * _rules.Economy.PotsPerLevel);
            return new XpGain(xp, gained, medals, gained * _rules.Economy.PotsPerLevel);
        }

        // ---- Upgrades ----

        /// <summary>A card of the story has none, whatever a file from before says.</summary>
        public int EliteOf(PotatoCardData card) => card.IsStoryCard ? 0 : CopiesOf(card)?.elite ?? 0;
        /// <summary>Copies on top of the card itself, not used up yet.</summary>
        public int ExtraCopies(PotatoCardData card) => card.IsStoryCard ? 0 : CopiesOf(card)?.extra ?? 0;

        CardCopies CopiesOf(CardData card) => _save.copies.Find(c => c.id == card.Id);

        public UpgradeResult CheckUpgrade(PotatoCardData card)
        {
            if (!Unlocks.IsUnlocked(card)) return UpgradeResult.NotOwned;
            if (card.IsStoryCard) return UpgradeResult.Story;
            var step = _rules.Economy.StepAfter(EliteOf(card));
            if (step == null) return UpgradeResult.Highest;
            return ExtraCopies(card) < step.copies ? UpgradeResult.NotEnoughCopies : UpgradeResult.Ok;
        }

        /// <summary>Uses up the copies and pays the XP. Does nothing unless <see cref="CheckUpgrade"/> says Ok.</summary>
        public UpgradeResult Upgrade(PotatoCardData card, out XpGain gain)
        {
            gain = default;
            var result = CheckUpgrade(card);
            if (result != UpgradeResult.Ok) return result;
            var copies = CopiesOf(card);
            var step = _rules.Economy.StepAfter(copies.elite);
            copies.extra -= step.copies;
            copies.elite++;
            gain = AddXp(step.xp);
            Commit();
            return result;
        }

        void Earn(long medals) => _save.medals = (int)Math.Min(Most, _save.medals + medals);

        /// <summary>
        /// Brings the save in line with what is left to find: ends the first run, and pays back pots that nothing is left for
        /// at the price of the shop, those of a new level too: whoever has every copy can use medals, but no empty pot. Never
        /// while every card is open for testing, because that must leave no trace in the file.
        /// </summary>
        void Settle()
        {
            if (Unlocks.Everything) return;
            if (Missing == 0 || _save.starterPotsOpened >= _rules.Pots.StarterPots) _save.starterDone = true;
            int empty = Mathf.Clamp(FreePots + _save.boughtPots - Room, 0, _save.boughtPots);
            _save.boughtPots -= empty;
            Earn((long)empty * _rules.Shop.PotPrice);
        }

        void Commit()
        {
            Settle();
            _save.version = SaveData.CurrentVersion;
            if (_path != null) Write();
            Changed?.Invoke();
        }

        void Write()
        {
            try
            {
                if (_unreadable) SaveFile.SetAside(_path);
                _unreadable = false;
                SaveFile.Write(_path, JsonUtility.ToJson(_save, true));
                SaveSlots.Played(_path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Play on. The file still holds the state before, complete, and the next change tries again.
                Debug.LogError($"The card collection could not be saved ({e.Message}).");
            }
        }

        /// <summary>True as well when there is no file: that is a new player.</summary>
        internal static bool CanRead(string path)
        {
            try
            {
                return !File.Exists(path) || JsonUtility.FromJson<SaveData>(File.ReadAllText(path)) != null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>A file that cannot be read stays where it is until something is saved, and then under another name.</summary>
        SaveData Read()
        {
            if (!File.Exists(_path)) return new SaveData();
            string problem = "it is empty";
            try
            {
                var save = JsonUtility.FromJson<SaveData>(File.ReadAllText(_path));
                if (save != null) return Repaired(save);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                problem = e.Message;
            }
            _unreadable = true;
            Debug.LogWarning($"The card collection could not be read ({problem}). The player starts over; the file is kept.");
            return new SaveData();
        }

        /// <summary>
        /// A file written by hand can hold anything. Ids of cards that are not in the project stay: the card may come back.
        /// </summary>
        SaveData Repaired(SaveData save)
        {
            var economy = _rules.Economy;
            save.unlocked = (save.unlocked ?? new List<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            save.medals = Mathf.Clamp(save.medals, 0, Most);
            save.starterPotsOpened = Mathf.Clamp(save.starterPotsOpened, 0, Most);
            save.boughtPots = Mathf.Clamp(save.boughtPots, 0, Most);
            save.copies = (save.copies ?? new List<CardCopies>()).Where(c => c != null && !string.IsNullOrEmpty(c.id)).GroupBy(c => c.id)
                .Select(lines => new CardCopies
                {
                    id = lines.Key,
                    extra = Mathf.Clamp(lines.Max(c => c.extra), 0, Most),
                    elite = Mathf.Clamp(lines.Max(c => c.elite), 0, economy.MaxElite)
                }).ToList();
            save.level = Mathf.Clamp(save.level, 1, economy.MaxLevel);
            save.xp = Mathf.Clamp(save.xp, 0, Most);
            save.chaptersWon = Mathf.Clamp(save.chaptersWon, 0, Most);
            return save;
        }
    }
}
