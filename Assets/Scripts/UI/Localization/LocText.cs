using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Writes the text of a key into the label it sits on, and again when the language changes.</summary>
    [RequireComponent(typeof(Text)), DisallowMultipleComponent]
    public sealed class LocText : MonoBehaviour
    {
        [Tooltip("Row in Resources/Localization. Empty leaves the label as it is.")]
        [SerializeField] string key = "";

        object[] _args;

        public string Key => key;

        /// <summary>Another text, or other values for its {0}, {1}...</summary>
        public void Show(string newKey, params object[] args)
        {
            key = newKey;
            _args = args;
            Write();
        }

        void OnEnable()
        {
            Loc.LanguageChanged += Write;
            Write();
        }

        void OnDisable() => Loc.LanguageChanged -= Write;

        void Write()
        {
            if (!string.IsNullOrEmpty(key)) GetComponent<Text>().text = Loc.T(key, _args);
        }
    }
}
