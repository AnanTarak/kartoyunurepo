using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Breaks the waiting pots one after the other. After the first run a pot may hold a copy of a unit the player owns. The potato is drawn and saved with the last blow, so whoever leaves in
    /// the middle of the show already owns it.
    /// </summary>
    public sealed class HatchController : MonoBehaviour
    {
        /// <summary>
        /// Seconds the page is up, and seconds without a press, before the button takes one: nobody who is still hammering
        /// away at the pot skips the potato that came out.
        /// </summary>
        const float LookTime = 0.6f, QuietTime = 0.35f;

        [SerializeField] ProgressionRules progression;
        [SerializeField] HatchStage stage;
        [Header("While a pot stands there")]
        [SerializeField] PotTarget target;
        [SerializeField] Text counter;
        [SerializeField] GameObject prompt;
        [SerializeField] Text promptText;
        [SerializeField] FoundRow found;
        [SerializeField] Button leave;
        [Header("When it is broken")]
        [SerializeField] RectTransform panel;
        [SerializeField] Graphic ribbon;
        [SerializeField] Text rarity;
        [SerializeField] CardPage page;
        [SerializeField] ScrollRect pageScroll;
        [SerializeField] Button next;
        [SerializeField] Text nextLabel;

        bool _broken, _goOn, _left, _starter;
        float _lastPress;

        internal HatchStage Stage => stage;
        internal PotTarget Target => target;
        internal CardPage Page => page;
        internal bool PageOpen => panel.gameObject.activeSelf;
        internal Button NextButton => next;
        internal Button LeaveButton => leave;
        internal string NextText => nextLabel.text;
        internal string CounterText => counter.text;
        internal string RarityText => rarity.text;
        internal int FoundCount => found.Filled;

        void Awake()
        {
            target.Pressed += Press;
            next.onClick.AddListener(() => _goOn = true);
            leave.onClick.AddListener(() => Leave());
            if (GameFlow.HasRun) leave.GetComponentInChildren<Text>(true).text = Loc.T("hub.back");
            panel.gameObject.SetActive(false);
            prompt.SetActive(false);
        }

        IEnumerator Start()
        {
            var progress = GameFlow.Progress(progression);
            if (progress.PotsWaiting == 0)
            {
                Leave();
                yield break;
            }

            page.Init(progress, offer: UpgradeOffer.Notice);
            bool starter = _starter = !progress.StarterDone;
            // From an earlier visit. The first pots are the only way to units so far, so all of them came out of one, except Joe.
            var units = starter ? progression.Collection.Units.Where(u => u != null && !u.IsStoryCard && progress.Unlocks.IsUnlocked(u)).ToList() : new List<PotatoCardData>();
            int total = units.Count + progress.PotsWaiting;

            while (progress.PotsWaiting > 0)
            {
                counter.text = starter ? $"Saksı {total - progress.PotsWaiting + 1} / {total}" : $"Kalan saksı: {progress.PotsWaiting}";
                found.Show(units, total);
                yield return BreakPot();

                var card = progress.OpenPot();
                yield return stage.Reveal(card);
                units.Add(card);
                found.Show(units, total);
                yield return ShowPage(card, progress.ExtraCopies(card) > 0, progress.PotsWaiting > 0 ? "Sıradaki saksı" : starter ? Loc.T(GameFlow.TutorialDue(progression) ? "hatch.tutorial" : "hatch.home") : "Mağazaya dön");
            }
            Leave(starter ? HubPage.Home : HubPage.Shop); // The first cards are exactly one deck: nothing to choose yet.
        }

        IEnumerator BreakPot()
        {
            _broken = false;
            promptText.text = "Kırmak için saksıya vur!";
            prompt.SetActive(true);
            Focus(target);
            stage.NewPot();
            while (!_broken) yield return null;
            prompt.SetActive(false);
        }

        IEnumerator ShowPage(PotatoCardData card, bool isCopy, string onwards)
        {
            _goOn = false;
            next.interactable = false;
            nextLabel.text = onwards;
            ribbon.color = CardView.RarityColor(card.Rarity);
            rarity.text = TurkishText.Describe(card.Rarity) + (isCopy ? " kopya" : "");
            page.Show(card);
            pageScroll.verticalNormalizedPosition = 1;
            panel.gameObject.SetActive(true);
            float opened = Time.unscaledTime;
            yield return Tween.Run(0.2f, t => panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1, Tween.EaseOutBack(t)));

            while (Time.unscaledTime < Mathf.Max(opened + LookTime, _lastPress + QuietTime)) yield return null;
            next.interactable = true;
            Focus(next);
            while (!_goOn) yield return null;
            panel.gameObject.SetActive(false);
        }

        void Press(Vector2? at)
        {
            _lastPress = Time.unscaledTime;
            if (next.interactable && PageOpen) Focus(next); // A click beside the page must not take the focus away from it.
            if (!stage.CanTap || at != null && !stage.IsPotAt(at.Value)) return;
            _broken = stage.Tap();
            promptText.text = "Çatlıyor, devam et!";
        }

        void Update()
        {
            if (Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame) Leave();
            else if (Keyboard.current.spaceKey.wasPressedThisFrame) Submit();
        }

        void LateUpdate()
        {
            // A click on the paper takes the focus away, and then keyboard and gamepad would be dead.
            if (EventSystem.current.currentSelectedGameObject == null) Focus(PageOpen && next.interactable ? next : target);
        }

        /// <summary>Space does what Enter does.</summary>
        internal static void Submit()
        {
            var events = EventSystem.current;
            ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
        }

        internal void Leave(HubPage to = HubPage.Home)
        {
            if (_left) return;
            _left = true;
            StopAllCoroutines(); // No pot opens while the scene changes.
            // From the first pots straight to the table. From any other pot, and with pots left, back home.
            if (!_starter || !GameFlow.StartTutorial(progression)) GameFlow.GoHome(to);
        }

        static void Focus(Selectable control) => EventSystem.current.SetSelectedGameObject(control.gameObject);
    }
}
