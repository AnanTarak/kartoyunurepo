using PatatesJoe.Data;

namespace PatatesJoe.UI
{
    /// <summary>How to get a card the player does not own. A card of the story is neither sold nor in a pot.</summary>
    static class CardSource
    {
        public static bool IsStory(CardData card) => card is PotatoCardData unit && unit.IsStoryCard;

        public static string HowToGet(CardData card, ShopRules shop) =>
            IsStory(card) ? Loc.T("hub.card.story") : TurkishText.HowToGet(card, shop);
    }
}
