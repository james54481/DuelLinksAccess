using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class RoomNameSearchTests
{
    [Fact]
    public void NativeSharedSearchDialogGetsRoomSpecificLabelsOnTheRoomPage()
    {
        var purpose = TextEditorPolicy.SearchPurpose(true, false);
        Assert.Equal(TextEditPurpose.RoomNameSearch, purpose);
        Assert.Equal("room_name_search_title", TextEditorPolicy.TitleKey(purpose));
        Assert.Equal("room_name_search_field", TextEditorPolicy.FieldKey(purpose));
        Assert.Equal("room_name_search_input", TextEditorPolicy.SearchInputKey(purpose));
    }

    [Theory]
    [InlineData(false, true, TextEditPurpose.DeckSearch, "deck_search_deck_title", "deck_search_deck_input")]
    [InlineData(false, false, TextEditPurpose.CardSearch, "deck_search_editor_title", "deck_search_input")]
    public void CardAndDeckSearchKeepTheirOwnLabels(bool room, bool deck, TextEditPurpose expected, string title, string input)
    {
        var purpose = TextEditorPolicy.SearchPurpose(room, deck);
        Assert.Equal(expected, purpose);
        Assert.Equal(title, TextEditorPolicy.TitleKey(purpose));
        Assert.Equal(input, TextEditorPolicy.SearchInputKey(purpose));
    }

    [Fact]
    public void NameSearchIsSeparateFromNumericRoomId()
    {
        Assert.NotEqual(TextEditorPolicy.TitleKey(TextEditPurpose.RoomId), TextEditorPolicy.TitleKey(TextEditPurpose.RoomNameSearch));
        Assert.NotEqual(TextEditorPolicy.FieldKey(TextEditPurpose.RoomId), TextEditorPolicy.FieldKey(TextEditPurpose.RoomNameSearch));
        Assert.True(TextEditorPolicy.CanApply("", true, true));
        Assert.False(TextEditorPolicy.CanApply(null, true, true));
        Assert.False(TextEditorPolicy.CanApply("房間甲", false, true));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("zh-TW")]
    public void RoomCaptionKeysExistInBothCatalogs(string locale)
    {
        var catalog = LocalizationCatalog.ReadCatalog(locale);
        foreach (var key in new[] { TextEditorPolicy.TitleKey(TextEditPurpose.RoomNameSearch),
            TextEditorPolicy.FieldKey(TextEditPurpose.RoomNameSearch), TextEditorPolicy.SearchInputKey(TextEditPurpose.RoomNameSearch) })
            Assert.True(catalog.ContainsKey(key));
    }
}
