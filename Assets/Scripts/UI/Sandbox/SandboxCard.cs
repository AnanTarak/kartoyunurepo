using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>A card in the set-up of the sandbox: in the deck or not, and at which level.</summary>
    public sealed class SandboxCard : MonoBehaviour
    {
        [SerializeField] DeckCard card;
        [Tooltip("Level of a unit. A spell has none.")]
        [SerializeField] GameObject levels;
        [SerializeField] Text level;
        [SerializeField] Button less;
        [SerializeField] Button more;

        int _elite;

        public CardData Card => card.Card;
        internal Button Button => card.Button;
        internal Button MoreButton => more;
        internal Button LessButton => less;
        internal string LevelText => level.text;

        /// <summary>Clicked: into the deck or out of it. Changed: another level.</summary>
        internal void Init(CardData data, Action<CardData> clicked, Action<PotatoCardData, int> changed)
        {
            card.Init(data, clicked);
            levels.SetActive(data is PotatoCardData);
            less.onClick.AddListener(() => changed((PotatoCardData)data, _elite - 1));
            more.onClick.AddListener(() => changed((PotatoCardData)data, _elite + 1));
        }

        internal void Show(bool inDeck, int elite, int highest)
        {
            _elite = elite;
            card.SetLocked(false, elite: elite);
            card.SetInDeck(inDeck);
            level.text = Loc.T("sandbox.elite", elite);
            less.interactable = elite > 0;
            more.interactable = elite < highest;
        }
    }
}
