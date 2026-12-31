using Xunit;
namespace DuelLinksAccess.Tests;
public class PackListPolicyTests
{
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 2)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 0)]
    public void NativeToggleStateControlsMode(bool remaining, bool owned, int expected)
        => Assert.Equal(expected, (int)PackListPolicy.Mode(remaining, owned));

    [Fact]
    public void CardCountNeverMixesRemainingAndOwned()
    {
        Assert.Equal(0, PackListPolicy.Count(PackListMode.Remaining, 0, 3));
        Assert.Equal(3, PackListPolicy.Count(PackListMode.Owned, 0, 3));
        Assert.Null(PackListPolicy.Count(PackListMode.Unknown, 2, 3));
        Assert.Null(PackListPolicy.Count(PackListMode.Remaining, -1, 3));
    }
}