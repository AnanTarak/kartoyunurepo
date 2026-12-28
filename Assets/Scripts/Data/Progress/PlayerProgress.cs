using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    // Shown to the player through TurkishText.
    public enum BuyResult { Ok, NotEnoughMedals, AlreadyOwned, PotOnly }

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
            _save = Read();
            Unlocks = new UnlockState(rules.Unlocks, _save);
            Settle(); // The rules or the cards may have changed since the last time.
        }

        /// <summary>Medals, pots or cards changed.</summary>
        public event Action Changed;

        public ProgressionRules Rules => _rules;
        public UnlockState Unlocks { get; }
        public int Medals => _save.medals;

        /// <summary>Units that can still come out of a pot, exclusives included.</summary>
        public IEnumerable<PotatoCardData> UnitsInPots => _rules.Collection.Units.Where(u => u != null && !Unlocks.IsUnlocked(u));

        /// <summary>
        /// Pots that nobody paid for: the rest of the first run. Afterwards none, unless cards were taken out of the project
        /// and the player no longer owns enough units for a deck. Without a deck there would be no way to earn medals.
        /// </summary>
        int FreePots => Mathf.Max(0, _save.starterDone ? 0 : _rules.Pots.StarterPots - _save.starterPotsOpened,
            DeckRules.MinUnits - _rules.Collection.Units.Count(u => u != null && Unlocks.IsUnlocked(u)));

        /// <summary>The first run is over: the player has enough units for a deck.</summary>
        public bool StarterDone => FreePots == 0 || !UnitsInPots.Any();

        /// <summary>Pots to break now. Never more than there are units left to find.</summary>
        public int PotsWaiting => Mathf.Min(FreePots + _save.boughtPots, UnitsInPots.Count());

        /// <summary>Draws a new unit and hands it to the player. Null when no pot is waiting.</summary>
        public PotatoCardData OpenPot()
        {
            if (PotsWaiting == 0) return null;
            var card = _rules.Pots.Roll(_random, UnitsInPots);
            if (FreePots > 0) _save.starterPotsOpened++;
            else _save.boughtPots--;
            Unlocks.Unlock(card);
            Commit();
            return card;
        }

        /// <summary>What <see cref="Buy"/> would answer. The shop asks this to draw its buttons.</summary>
        public BuyResult Check(CardData card)
        {
            if (Unlocks.IsUnlocked(card)) return BuyResult.AlreadyOwned;
            if (_rules.Shop.SourceOf(card) == UnlockSource.PotOnly) return BuyResult.PotOnly;
            return _save.medals < _rules.Shop.PriceOf(card) ? BuyResult.NotEnoughMedals : BuyResult.Ok;
        }

        /// <summary>A pot that has no unit left to give after this is paid back at once.</summary>
        public BuyResult Buy(CardData card)
        {
            var result = Check(card);
            if (result != BuyResult.Ok) return result;
            _save.medals -= _rules.Shop.PriceOf(card);
            Unlocks.Unlock(card);
            Commit();
            return result;
        }

        /// <summary>AlreadyOwned: every unit is owned or waits in a pot that is paid for.</summary>
        public BuyResult CheckPot() => PotsWaiting >= UnitsInPots.Count() ? BuyResult.AlreadyOwned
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

        /// <summary>Pays for a match that was played to its end. Returns the medals earned.</summary>
        public int RewardMatch(bool won)
        {
            int medals = _rules.Shop.MedalsFor(won);
            Earn(medals);
            Commit();
            return medals;
        }

        /// <summary>
        /// Puts the file away as collection.onceki.json, so that the next progress is a new player's. This one is over then.
        /// </summary>
        public void SetAside() => SaveFile.SetAside(_path, "onceki");

        void Earn(long medals) => _save.medals = (int)Math.Min(Most, _save.medals + medals);

        /// <summary>
        /// Brings the save in line with what is left to find: ends the first run, and pays back bought pots that no unit is
        /// left for. Never while every card is open for testing, because that must leave no trace in the file.
        /// </summary>
        void Settle()
        {
            if (Unlocks.Everything) return;
            int left = UnitsInPots.Count();
            if (left == 0 || _save.starterPotsOpened >= _rules.Pots.StarterPots) _save.starterDone = true;
            int empty = Mathf.Clamp(FreePots + _save.boughtPots - left, 0, _save.boughtPots);
            _save.boughtPots -= empty;
            Earn((long)empty * _rules.Shop.PotPrice);
        }

        void Commit()
        {
            Settle();
            _save.version = SaveData.CurrentVersion;
            try
            {
                if (_unreadable) SaveFile.SetAside(_path);
                _unreadable = false;
                SaveFile.Write(_path, JsonUtility.ToJson(_save, true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Play on. The file still holds the state before, complete, and the next change tries again.
                Debug.LogError($"The card collection could not be saved ({e.Message}).");
            }
            Changed?.Invoke();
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
        static SaveData Repaired(SaveData save)
        {
            save.unlocked = (save.unlocked ?? new List<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            save.medals = Mathf.Clamp(save.medals, 0, Most);
            save.starterPotsOpened = Mathf.Clamp(save.starterPotsOpened, 0, Most);
            save.boughtPots = Mathf.Clamp(save.boughtPots, 0, Most);
            return save;
        }
    }
}
