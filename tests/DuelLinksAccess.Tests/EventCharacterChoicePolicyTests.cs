using Xunit;

namespace DuelLinksAccess.Tests
{
    public class EventCharacterChoicePolicyTests
    {
        [Theory]
        [InlineData("Event.0202.dialog.CharaSelect.9.vals.list.0.btns.0", true)]
        [InlineData("Event.0202.dialog.CharaSelect.9.vals.list.0.btns.1", true)]
        [InlineData("Event.0202.dialog.CharaSelect.9.vals.list.1.btns.0", true)]
        [InlineData("Event.0202.dialog.CharaSelect.9.vals.list.0", false)]
        [InlineData("Event.0202.dialog.CharaSelect.9.vals.list.0.btns.0.name", false)]
        [InlineData("Tutorial.CharaSelect.9.vals.list.0.btns.0", false)]
        [InlineData(null, false)]
        public void OnlyExactEventRowsAreRecognized(string path, bool expected)
            => Assert.Equal(expected, EventCharacterChoicePolicy.IsRow(path));

        [Fact]
        public void SectionComesFromSameBoundGroup()
            => Assert.Equal("Event.0202.dialog.CharaSelect.9.vals.list.1.banner",
                EventCharacterChoicePolicy.SectionPath("Event.0202.dialog.CharaSelect.9.vals.list.1.btns.0"));
    }
}
