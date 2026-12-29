using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// "What is your name?" There is no way around it: it closes only with a valid name. Enter or the button; a gamepad without
    /// a keyboard takes the name that stands there, or the suggestion.
    /// </summary>
    public sealed class NameEntry : MonoBehaviour
    {
        [SerializeField] InputField input;
        [SerializeField] Text placeholder;
        [SerializeField] Text counter;
        [SerializeField] Button confirm;

        Action<string> _done;
        bool _armed;

        public bool IsOpen => gameObject.activeSelf && _done != null;
        internal InputField Input => input;
        internal Button ConfirmButton => confirm;

        void Awake()
        {
            input.characterLimit = PlayerName.MaxLength;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard;
            // The field would show the letters of a tag as they are, but the name is used in texts later.
            input.onValidateInput = (text, index, c) => PlayerName.IsAllowed(c) ? c : '\0';
            input.onValueChanged.AddListener(_ => Refresh());
            confirm.onClick.AddListener(Confirm);
        }

        /// <summary>suggested: the name from an earlier try, or empty.</summary>
        public void Open(string suggested, Action<string> done)
        {
            _armed = false;
            gameObject.SetActive(true);
            _done = done;
            placeholder.text = Loc.T("name.suggestion");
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
            if (NarrativeInput.ConfirmPressed) Confirm();
            else if (NarrativeInput.GamepadConfirmPressed)
            {
                if (!PlayerName.IsValid(input.text)) input.text = Loc.T("name.suggestion");
                Confirm();
            }
            else if (!input.isFocused && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != confirm.gameObject) Focus();
        }

        internal void Confirm()
        {
            string name = PlayerName.Clean(input.text);
            if (_done == null || name.Length == 0)
            {
                Focus();
                return;
            }
            var done = _done;
            _done = null;
            input.DeactivateInputField();
            gameObject.SetActive(false);
            done(name);
        }
    }
}
