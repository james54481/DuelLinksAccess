using Xunit;

namespace DuelLinksAccess.Tests;

public sealed class DuelRoomModePolicyTests
{
    [Fact]
    public void AGenericRadioListOutsideRoomCreationIsNotRebound()
    {
        var rules = new[] { "飛速決鬥", "超速決鬥", "飆風決鬥", "角色牌組對戰" };
        Assert.Null(DuelRoomModePolicy.Kind(rules, false));
        Assert.Equal("rules", DuelRoomModePolicy.Kind(rules, true));
    }

    [Fact]
    public void MissingOrDuplicatedRowsDoNotShiftChoiceNames()
    {
        Assert.Null(DuelRoomModePolicy.Kind(new[] { "普通", "普通" }, true));
        Assert.Null(DuelRoomModePolicy.Kind(new[] { "普通" }, true));
        Assert.Equal("types", DuelRoomModePolicy.Kind(new[] { "普通", "分數戰鬥" }, true));
    }

    [Fact]
    public void MultipleTitlesInOneSubtreeMustNotLabelOneRadio()
    {
        Assert.Null(DuelRoomModePolicy.Title(new[] { "普通", "分數戰鬥" }));
        Assert.Equal("普通", DuelRoomModePolicy.Title(new[] { "普通", "不按特殊規則決鬥。", "普通" }));
    }

    [Fact]
    public void SelectionFeedbackDoesNotRepeatTheDescription()
    {
        const string description = "使用OCG卡牌對戰";
        Assert.Contains(description, DuelRoomModePolicy.Label("飛速決鬥", description, true, true));
        Assert.DoesNotContain(description, DuelRoomModePolicy.Label("飛速決鬥", description, true, false));
        Assert.NotEqual(DuelRoomModePolicy.Label("普通", null, true, false),
            DuelRoomModePolicy.Label("普通", null, false, false));
    }
}
