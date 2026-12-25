namespace DuelLinksAccess
{
    public enum TextEditPurpose { PlayerName, FriendSearch, CardSearch, DeckSearch, RoomId, RoomNameSearch, RoomSpectatorId, ShopSearch, ShopCardTextSearch }

    public static class TextEditorPolicy
    {
        public static TextEditPurpose SearchPurpose(bool roomSearchPage, bool deckPage) =>
            roomSearchPage ? TextEditPurpose.RoomNameSearch : deckPage ? TextEditPurpose.DeckSearch : TextEditPurpose.CardSearch;

        public static string TitleKey(TextEditPurpose purpose) => purpose switch
        {
            TextEditPurpose.ShopCardTextSearch => "shop_lineup_text_search_label",
            TextEditPurpose.ShopSearch => "shop_search_title",
            TextEditPurpose.RoomNameSearch => "room_name_search_title",
            TextEditPurpose.RoomId => "room_editor_title",
            TextEditPurpose.RoomSpectatorId => "room_spectator_editor_title",
            TextEditPurpose.DeckSearch => "deck_search_deck_title",
            TextEditPurpose.CardSearch => "deck_search_editor_title",
            TextEditPurpose.PlayerName => "editor_player_title",
            _ => "editor_friend_title"
        };

        public static string FieldKey(TextEditPurpose purpose) => purpose switch
        {
            TextEditPurpose.ShopCardTextSearch => "shop_lineup_text_search_field",
            TextEditPurpose.ShopSearch => "shop_search_field",
            TextEditPurpose.RoomNameSearch => "room_name_search_field",
            TextEditPurpose.RoomId => "room_editor_field",
            TextEditPurpose.RoomSpectatorId => "room_spectator_editor_field",
            TextEditPurpose.DeckSearch => "deck_search_deck_field",
            TextEditPurpose.CardSearch => "deck_search_editor_field",
            TextEditPurpose.PlayerName => "editor_player_field",
            _ => "editor_friend_field"
        };

        public static string SearchInputKey(TextEditPurpose purpose) => purpose switch
        {
            TextEditPurpose.RoomNameSearch => "room_name_search_input",
            TextEditPurpose.ShopCardTextSearch => "shop_lineup_text_search_value",
            TextEditPurpose.DeckSearch => "deck_search_deck_input",
            _ => "deck_search_input"
        };

        public static int MinimumLength(TextEditPurpose purpose) => purpose == TextEditPurpose.PlayerName ? 3 : 0;
        public static int MaximumLength(TextEditPurpose purpose, int nativeLimit) => nativeLimit > 0
            ? nativeLimit : purpose == TextEditPurpose.PlayerName ? 12 : 32767;
        // Empty text clears a search; null represents Cancel and must never be committed.
        public static bool CanApply(string result, bool sameDialog, bool inputActive) =>
            result != null && sameDialog && inputActive;
    }
}
