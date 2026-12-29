using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Menu button and Escape during a match: volume, continue, leave. The match stands still meanwhile.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] Button open;
        [SerializeField] GameObject panel;
        [SerializeField] Button resume;
        [SerializeField] Button leave;
        [Tooltip("The match UI. Switched off while the menu is open, so that focus cannot leave the menu.")]
        [SerializeField] CanvasGroup behind;
        [Tooltip("Escape closes this one first.")]
        [SerializeField] CardInspectPopup inspect;

        float _before = 1;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            open.onClick.AddListener(Open);
            resume.onClick.AddListener(Close);
            leave.onClick.AddListener(() => GameFlow.LeaveMatch());
            if (GameFlow.Chapter != null) leave.GetComponentInChildren<Text>(true).text = "Haritaya dön";
            else if (GameFlow.Sandbox != null || GameFlow.HasRun) leave.GetComponentInChildren<Text>(true).text = Loc.T(GameFlow.Sandbox != null ? "sandbox.back" : "hub.back");
            panel.SetActive(false);
        }

        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            Escape();
        }

        internal void Escape()
        {
            if (IsOpen) Close();
            else if (inspect != null && inspect.IsOpen) inspect.Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            // Opened in the middle of a hit-stop: that one must not become the speed to return to.
            _before = Time.timeScale < 0.1f ? 1 : Time.timeScale;
            Time.timeScale = 0;
            behind.interactable = false;
            panel.SetActive(true);
            EventSystem.current.SetSelectedGameObject(resume.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            behind.interactable = true;
            Time.timeScale = _before;
            EventSystem.current.SetSelectedGameObject(null);
        }

        void OnDestroy()
        {
            if (IsOpen) Time.timeScale = _before;
        }
    }
}
