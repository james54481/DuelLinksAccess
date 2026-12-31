using Xunit;
namespace DuelLinksAccess.Tests
{
    public class DuelQuestPolicyTests
    {
        [Theory]
        [InlineData("SCORE 006",6)]
        [InlineData("SCORE-005",5)]
        [InlineData("SCORE: 000",0)]
        [InlineData("6",6)]
        public void NativeScore(string text, int expected) => Assert.Equal(expected, DuelQuestPolicy.Score(text));
        [Theory]
        [InlineData("B39 > B45",39,45)]
        [InlineData("D39 ＞ D45",39,45)]
        [InlineData("39→45",39,45)]
        public void NativeFloors(string text,int from,int to) => Assert.Equal((from,to),DuelQuestPolicy.Floors(text));
        [Theory]
        [InlineData("")]
        [InlineData("Score unknown")]
        [InlineData("B39 > R45")]
        public void UnknownIsNotZero(string text)
        { Assert.Null(DuelQuestPolicy.Score(text)); Assert.Null(DuelQuestPolicy.Floors(text)); }
        [Theory]
        [InlineData("1",1)]
        [InlineData("×17",17)]
        public void QuantityOnly(string text,int expected) => Assert.Equal(expected,DuelQuestPolicy.Quantity(text));
        [Fact] public void UnknownQuantity() => Assert.Null(DuelQuestPolicy.Quantity("unknown"));
        [Theory]
        [InlineData(true,true,true,true,true)]
        [InlineData(false,true,true,true,false)]
        [InlineData(true,false,true,true,false)]
        [InlineData(true,true,false,true,false)]
        [InlineData(true,true,true,false,false)]
        public void ConfirmOnlyVisibleReadyOwnedButton(bool active,bool interactable,bool sprite,bool hit,bool expected)
            => Assert.Equal(expected,DuelQuestPolicy.CanConfirm(active,interactable,sprite,hit));
    }
}