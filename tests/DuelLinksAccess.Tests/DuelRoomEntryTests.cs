using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomEntryTests
{
    [Fact]
    public void InformationIconIsNotTheRoomCard() =>
        Assert.False(DuelRoomSearchPolicy.CardRectangle(20, 20, 20, 20, 1, true));

    [Fact]
    public void NarrowFooterBesideTheIconIsNotTheRoomCard() =>
        Assert.False(DuelRoomSearchPolicy.CardRectangle(260, 24, 20, 20, 1, true));

    [Fact]
    public void WholeCardCanOwnTheEntryAction() =>
        Assert.True(DuelRoomSearchPolicy.CardRectangle(260, 68, 20, 20, 1, true));

    [Fact]
    public void EntireRoomListCannotBeUsedAsOneRoomTarget() =>
        Assert.False(DuelRoomSearchPolicy.CardRectangle(260, 800, 20, 20, 24, true));

    [Fact]
    public void AnotherRoomsRectangleIsNeverAccepted() =>
        Assert.False(DuelRoomSearchPolicy.CardRectangle(260, 68, 20, 20, 1, false));

    [Fact]
    public void MissingIconGeometryDoesNotTriggerAnUnverifiedClick() =>
        Assert.False(DuelRoomSearchPolicy.CardRectangle(260, 68, 0, 0, 1, true));
}
