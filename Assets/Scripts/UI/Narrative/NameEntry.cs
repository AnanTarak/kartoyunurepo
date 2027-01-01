using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// "What is your name?" In the story there is no way around it: it closes only with a valid name. Enter or the button; a
    /// gamepad without a keyboard takes the name that stands there, or the suggestion. The hub opens it with <see cref="Edit"/>,
    /// where the player may also leave the name as it is.
    /// </summary>
    public sealed class NameEntry : MonoBehaviour
    {
        [SerializeField] InputField input;
        [SerializeField] Text placeholder;
        [SerializeField] Text counter;
        [SerializeField] Button confirm;
        [Header("Only where the name may be left as it is")]
        [SerializeField] Button cancel;
        [SerializeField] LocText line;

        Action<string> _done;
        /// <summary>Null: there is no way out without a name.</summary>
        Action _cancelled;
        bool _armed;

        public bool IsOpen => gameObject.activeSelf && _done != null;
        internal InputField Input => input;
        internal Button ConfirmButton => confirm;
        internal Button CancelButton => cancel;
        internal string CounterText => counter.text;
        internal string LineText => line.GetComponent<Text>().text;

        void Awake()
        {
            input.characterLimit = PlayerName.MaxLength;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard;
            // The field would show the letters of a tag as they are, but the name is used in texts later.
            input.onValidateInput = (text, index, c) => PlayerName.IsAllowed(c) ? c : '\0';
            input.onValueChanged.AddListener(_ => Refresh());
            confirm.onClick.AddListener(Confirm);
            if (cancel != null) cancel.onClick.AddListener(Cancel);
        }

        /// <summary>suggested: the name from an earlier try, or empty.</summary>
        public void Open(string suggested, Action<string> done) => Open(suggested, Loc.T("name.suggestion"), done, null);

        /// <summary>Changes a name there is already. Exactly one of the two is called, after the window has closed.</summary>
        public void Edit(string current, string lineKey, Action<string> done, Action cancelled)
        {
            line.Show(lineKey);
            Open(current, Loc.T("hub.name.placeholder"), done, cancelled);
        }

        void Open(string suggested, string whenEmpty, Action<string> done, Action cancelled)
        {
            _armed = false;
            gameObject.SetActive(true);
            _done = done;
            _cancelled = cancelled;
            placeholder.text = whenEmpty;
            input.text = PlayerName.Clean(suggested);
            Refresh();
            Focus();
            input.caretPosition = input.text.Length;
        }

        void Refresh()
        {
            confirm.interactable = PlayerName.IsValid(input.text);
            counter.text = Loc.T("name.count", input.text.Length, PlayerName.MaxLength);
        }

        void Focus()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(input.gameObject);
            input.ActivateInputField();
        }

        void Update()
        {
            if (!IsOpen) return;
            // The key that ended the dialogue has to come up first.
            if (!_armed)
            {
                _armed = !NarrativeInput.AnyHeld;
                return;
            }
            if (cancel != null && IsSelected(cancel)) return; // The keys belong to that button.
            if (NarrativeInput.ConfirmPressed) Confirm();
            else if (NarrativeInput.GamepadConfirmPressed)
            {
                if (_cancelled == null && !PlayerName.IsValid(input.text)) input.text = Loc.T("name.suggestion");
                Confirm();
            }
            else if (!input.isFocused && EventSystem.current != null && !IsSelected(confirm)) Focus();
        }

        static bool IsSelected(Button button) => EventSystem.current != null && EventSystem.current.currentSelectedGameObject == button.gameObject;

        internal void Confirm()
        {
            string name = PlayerName.Clean(input.text);
            if (_done == null || name.Length == 0)
            {
                Focus();
                return;
            }
            var done = _done;
            Close();
            done(name);
        }

        /// <summary>Leaves the name as it is. Does nothing in the story, where one is needed.</summary>
        public void Cancel()
        {
            if (!IsOpen || _cancelled == null) return;
            var cancelled = _cancelled;
            Close();
            cancelled();
        }

        void Close()
        {
            _done = null;
            _cancelled = null;
            input.DeactivateInputField();
            gameObject.SetActive(false);
        }
    }
}
