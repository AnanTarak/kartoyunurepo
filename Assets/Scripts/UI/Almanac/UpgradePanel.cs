using System;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The upgrade on the page of a unit the player owns: copies, numbers before and after, XP, and the button or the reason
    /// why it does not work yet.
    /// </summary>
    public sealed class UpgradePanel : MonoBehaviour
    {
        [SerializeField] Text copies;
        [Header("Before and after. At the highest level: as printed and now.")]
        [SerializeField] Text attack;
        [SerializeField] Text hp;
        [SerializeField] Text note;
        [SerializeField] Button upgrade;

        PlayerProgress _progress;
        PotatoCardData _card;

        internal Button UpgradeButton => upgrade;
        internal string CopiesText => copies.text;
        internal string NumbersText => attack.text + "\n" + hp.text;
        internal string NoteText => note.text;

        /// <summary>The copies are used up, the card is stronger, and everything is saved.</summary>
        public event Action<XpGain> Upgraded;

        void Awake() => upgrade.onClick.AddListener(() =>
        {
            if (_progress.Upgrade(_card, out var gain) == UpgradeResult.Ok) Upgraded?.Invoke(gain);
        });

        /// <summary>Without the button it is the news that a pot held a copy.</summary>
        public void Show(PlayerProgress progress, PotatoCardData card, bool withButton)
        {
            _progress = progress;
            _card = card;
            var economy = progress.Rules.Economy;
            int elite = progress.EliteOf(card), owned = progress.ExtraCopies(card);
            var result = progress.CheckUpgrade(card);
            var step = economy.StepAfter(elite);

            upgrade.gameObject.SetActive(withButton && step != null);
            upgrade.interactable = result == UpgradeResult.Ok;
            var now = card.ToDefinition(elite, economy.StatMultiplier(elite));
            if (result == UpgradeResult.Story)
            {
                upgrade.gameObject.SetActive(false);
                copies.text = Loc.T("hub.upgrade.story");
                ShowNumbers(now, now);
                note.text = Loc.T("hub.upgrade.storyWhy");
                return;
            }
            if (step == null)
            {
                copies.text = "En yüksek kademe";
                ShowNumbers(card.ToDefinition(), now);
                note.text = TurkishText.Describe(result, 0, 0);
                return;
            }
            copies.text = (withButton ? "Kopya " : "Kopya! ") + TurkishText.Copies(owned, step.copies);
            ShowNumbers(now, card.ToDefinition(elite + 1, economy.StatMultiplier(elite + 1)));
            note.text = result == UpgradeResult.Ok && !withButton ? "Yükseltilebilir! Almanaktaki sayfasını aç."
                : TurkishText.Describe(result, step.copies - owned, step.xp);
        }

        /// <summary>What the upgrade has just paid, until the page is drawn again.</summary>
        internal void Announce(XpGain gain) => note.text = TurkishText.Describe(gain, _progress.Level);

        void ShowNumbers(UnitDefinition before, UnitDefinition after)
        {
            attack.text = Change(before.Attack, after.Attack);
            hp.text = Change(before.MaxHp, after.MaxHp);
        }

        static string Change(int now, int next) => now == next ? TurkishText.Number(now)
            : $"{TurkishText.Number(now)} → {StatColor.Paint(TurkishText.Number(next), CardView.Leaf)}";
    }
}
