using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The shop's page for a pot: what is in it, the odds of this moment, and the pots that still wait to be broken.</summary>
    public sealed class PotOffer : MonoBehaviour
    {
        [SerializeField] Text text;
        [SerializeField] GameObject odds;
        [Tooltip("In the order of Rarity: common, rare, very rare, legendary.")]
        [SerializeField] Text[] chances;
        [SerializeField] Text[] left;
        [Header("Potatoes that are not for sale")]
        [SerializeField] GameObject exclusives;
        [SerializeField] CardThumb thumbPrefab;
        [SerializeField] RectTransform thumbs;
        [Header("Paid for and still whole")]
        [SerializeField] GameObject waiting;
        [SerializeField] Text waitingText;
        [SerializeField] Button breakWaiting;

        readonly List<CardThumb> _thumbs = new List<CardThumb>();

        internal Button BreakButton => breakWaiting;
        internal bool OffersToBreak => waiting.activeSelf;
        internal IEnumerable<CardThumb> Exclusives => _thumbs.Where(t => t.gameObject.activeSelf);
        internal string ChanceText(Rarity rarity) => chances[(int)rarity].text;

        /// <summary>The player wants to break the pots that wait.</summary>
        public event Action BreakAsked;

        /// <summary>One of the potatoes on the page was clicked.</summary>
        public event Action<CardData> CardChosen;

        void Awake() => breakWaiting.onClick.AddListener(() => BreakAsked?.Invoke());

        public void Show(PlayerProgress progress)
        {
            var units = progress.UnitsInPots.ToArray();
            text.text = units.Length > 0 ? "İçinden bir patates çıkar. Sende olan bir daha çıkarsa yükseltme için kopya olur." : "Bütün kopyalar tamam,\nsaksıların içi boş kaldı!";
            odds.SetActive(units.Length > 0);
            for (int i = 0; i < chances.Length; i++)
            {
                int count = units.Count(u => u.Rarity == (Rarity)i);
                chances[i].text = Percent(progress.Rules.Pots.ChanceOf((Rarity)i, units));
                left[i].text = count > 0 ? count + " patates" : "hepsi tamam";
            }
            ShowExclusives(progress, units.Where(u => progress.Rules.Shop.SourceOf(u) == UnlockSource.PotOnly).ToArray());
            int pots = progress.PotsWaiting;
            waiting.SetActive(pots > 0);
            waitingText.text = pots == 1 ? "Bir saksın kırılmayı bekliyor." : pots + " saksın kırılmayı bekliyor.";
        }

        void ShowExclusives(PlayerProgress progress, PotatoCardData[] units)
        {
            exclusives.SetActive(units.Length > 0);
            while (_thumbs.Count < units.Length)
            {
                var thumb = Instantiate(thumbPrefab, thumbs, false);
                thumb.Clicked += card => CardChosen?.Invoke(card);
                _thumbs.Add(thumb);
            }
            for (int i = 0; i < _thumbs.Count; i++)
            {
                _thumbs[i].gameObject.SetActive(i < units.Length);
                if (i < units.Length) _thumbs[i].Show(units[i], !progress.Unlocks.IsUnlocked(units[i]));
            }
        }

        /// <summary>One decimal at most, e.g. %66,7.</summary>
        static string Percent(float chance) => "%" + (chance * 100).ToString("0.#", TurkishText.Culture);
    }
}
