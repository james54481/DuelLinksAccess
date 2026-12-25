using Xunit;

namespace DuelLinksAccess.Tests
{
    public class ListBoundaryPolicyTests
    {
        [Theory]
        [InlineData(0, false, -1)]
        [InlineData(0, true, -1)]
        [InlineData(-1, true, -1)]
        [InlineData(1, false, 0)]
        [InlineData(1, true, 0)]
        [InlineData(43, false, 0)]
        [InlineData(43, true, 42)]
        [InlineData(205, true, 204)]
        [InlineData(int.MaxValue, true, int.MaxValue - 1)]
        public void DestinationStaysWithinTheCurrentList(int count, bool end, int expected)
            => Assert.Equal(expected, ListBoundaryPolicy.Destination(count, end));

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void TextEditingAndModifiedKeysAreNotListNavigation(bool modified, bool editing)
        {
            Assert.Equal(-1, ListBoundaryPolicy.Destination(43, false, modified, editing));
            Assert.Equal(-1, ListBoundaryPolicy.Destination(43, true, modified, editing));
        }
    }
}
