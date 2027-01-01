using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>What waits at a stop: the rival, the player's own strength beside it, the reward, and the way into the match.</summary>
    public sealed class ChapterPanel : MonoBehaviour
    {
        static readonly Color Good = new Color(0.62f, 0.95f, 0.5f), Bad = new Color(1, 0.62f, 0.45f), Plain = new Color(1, 0.95f, 0.84f);

        [SerializeField] Text heading;
        [SerializeField] Text title;
        [SerializeField] GameObject wonMark;
        [Tooltip("The sign on the upper edge of the window when a boss waits.")]
        [SerializeField] GameObject bossSign;
        [SerializeField] Text bossLabel;
        [Header("Both sides")]
        [SerializeField] Text playerLevel;
        [SerializeField] Text playerHp;
        [SerializeField] Text rivalLevel;
        [SerializeField] Text rivalHp;
        [Header("The rival's strength")]
        [Tooltip("Lit one after the other from the first chapter to the last.")]
        [SerializeField] Graphic[] pips;
        [SerializeField] Color pipOn = new Color(1, 0.52f, 0.13f);
        [SerializeField] Color pipOff = new Color(0.27f, 0.13f, 0.2f);
        [SerializeField] Text hint;
        [Header("Reward")]
        [SerializeField] Text medals;
        [SerializeField] Text xp;
        [Header("Buttons")]
        [SerializeField] Button fight;
        [SerializeField] Button back;

        public event Action FightAsked, Closed;

        public bool IsOpen => gameObject.activeSelf;
        internal Button FightButton => fight;
        internal Button BackButton => back;
        internal bool ShowsBoss => bossSign != null && bossSign.activeSelf;
        internal string BossText => ShowsBoss ? bossLabel.text : "";
        internal string Text => string.Join("\n", heading.text, title.text, playerLevel.text, playerHp.text, rivalLevel.text, rivalHp.text, hint.text, medals.text, xp.text);

        void Awake()
        {
            fight.onClick.AddListener(() => FightAsked?.Invoke());
            back.onClick.AddListener(Close);
        }

        public void Open(PlayerProgress progress, int index)
        {
            var rules = progress.Rules;
            var chapter = rules.Campaign.Chapters[index];
            heading.text = $"Bölüm {index + 1}  •  {Describe(chapter.biome)}";
            title.text = chapter.title;
            wonMark.SetActive(index < progress.ChaptersWon);
            if (bossSign != null)
            {
                bossSign.SetActive(chapter.boss);
                bossLabel.text = Loc.T("campaign.boss");
            }

            playerLevel.text = "Seviye " + progress.Level;
            playerHp.text = TurkishText.Number(progress.PlayerHp);
            rivalLevel.text = "Seviye " + chapter.rivalLevel;
            rivalHp.text = TurkishText.Number(chapter.rivalHp);
            rivalHp.color = chapter.rivalHp > progress.PlayerHp ? Bad : chapter.rivalHp < progress.PlayerHp ? Good : Plain;

            int lit = Mathf.CeilToInt((index + 1f) / rules.Campaign.Chapters.Count * pips.Length);
            for (int i = 0; i < pips.Length; i++) pips[i].color = i < lit ? pipOn : pipOff;
            hint.text = chapter.hint + (chapter.highestElite > 0 && chapter.eliteChance > 0
                ? $"\n<color=#FFD35C>Birimleri yükseltilmiş olabilir, en çok {chapter.highestElite}. kademe.</color>" : "");

            medals.text = TurkishText.Number(rules.Shop.MedalsFor(true));
            xp.text = $"+{TurkishText.Number(rules.Economy.XpFor(true))} XP";
            gameObject.SetActive(true);
            EventSystem.current.SetSelectedGameObject(fight.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        static string Describe(Biome biome)
        {
            switch (biome)
            {
                case Biome.Forest: return "Orman";
                case Biome.Bridge: return "Köprü";
                case Biome.Valley: return "Vadi";
                default: return "Yaylalar";
            }
        }
    }
}
