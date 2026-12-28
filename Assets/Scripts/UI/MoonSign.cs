using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Beside a player's plaque while the full moon hangs there for them. Says more under the pointer.</summary>
    public sealed class MoonSign : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] GameObject tip;
        [SerializeField] Text tipLabel;

        public bool IsShown => gameObject.activeSelf;
        internal string TipText => tipLabel.text;

        public void Render(PlayerView player, bool isMine, CardCatalog catalog)
        {
            var source = player.Board.FirstOrDefault(unit => unit != null && unit.MoonLit);
            if (source == null)
            {
                Hide();
                return;
            }
            var wolf = catalog.Unit(source.DefinitionId);
            var pack = wolf.MoonGroup;
            tipLabel.text = (isMine ? "Dolunay senden yana." : "Dolunay rakipten yana.")
                + $"\n{wolf.DisplayName}" + (pack != null ? $" ve {pack.DisplayName} sinerjisindeki dostları güçlendi." : " güçlendi.")
                + "\nO gidince gün doğar.";
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            tip.SetActive(false);
            gameObject.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => tip.SetActive(true);
        public void OnPointerExit(PointerEventData eventData) => tip.SetActive(false);
    }
}
