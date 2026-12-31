using Xunit;
namespace DuelLinksAccess.Tests
{
 public class AnniversaryLotteryPolicyTests
 {
    [Theory]
    [InlineData("Event.CpLottery.data.mission_list.body.list.0", true)]
    [InlineData("Event.CpLottery.data.mission_list.body.list.12", true)]
    [InlineData("Event.CpLottery.data.mission_list.body2.box.0.element.2", false)]
    [InlineData("Event.CpLottery.data.mission_list.body.list.0.iid", false)]
    public void MissionRowsAreExactlyBound(string path, bool expected)
        => Assert.Equal(expected, AnniversaryLotteryPolicy.IsMissionRow(path));
    [Fact]
    public void DialogsRequireVerifiedNativeBindingsAndTitles()
    {
        Assert.True(AnniversaryLotteryPolicy.IsMissionDialog("HtjsonDialog", "任務清單。※完成任務時自動發送獎勵", true));
        Assert.False(AnniversaryLotteryPolicy.IsMissionDialog("HtjsonDialog", "任務清單。※完成任務時自動發送獎勵", false));
        Assert.False(AnniversaryLotteryPolicy.IsMissionDialog("HtjsonDialog", "遊戲玩法", true));
        Assert.True(AnniversaryLotteryPolicy.IsRewardDialog("HtjsonDialog", "出現機率。獎勵清單。福引抽獎獎勵", true));
        Assert.False(AnniversaryLotteryPolicy.IsRewardDialog("HtjsonDialog", "出現機率。獎勵清單。福引抽獎獎勵", false));
    }
    [Theory]
    [InlineData("0.01％", true)]
    [InlineData("33.99%", true)]
    [InlineData("寶石x10000", false)]
    [InlineData("※同種類彩球出現的各項獎勵獲得機率均相同", false)]
    public void ProbabilityOnlyMatchesNativeRate(string text, bool expected)
        => Assert.Equal(expected, AnniversaryLotteryPolicy.IsProbability(text));
    [Fact]
    public void MissionQuantityReadsOnlyUniqueVisibleNumber()
    {
        Assert.Equal("10", AnniversaryLotteryPolicy.UniqueQuantity(new[]{"(0/10)", "10", "10", "×2"}));
        Assert.Null(AnniversaryLotteryPolicy.UniqueQuantity(new[]{"10", "20"}));
        Assert.Null(AnniversaryLotteryPolicy.UniqueQuantity(new[]{"(7/10)", "×2"}));
    }

    [Theory]
    [InlineData("Event.CpLottery.data.top","img","Event.CpLottery.data.top.reward.data.0",0)]
    [InlineData("Event.CpLottery.data.top","img","Event.CpLottery.data.top.reward.data.6",6)]
    [InlineData("Event.Other.data.top","img","Event.CpLottery.data.top.reward.data.0",null)]
    [InlineData("Event.CpLottery.data.top","Scrollbar Horizontal","Event.CpLottery.data.top.reward.data.6",null)]
    [InlineData("Event.CpLottery.data.top","img","Event.CpLottery.data.top.reward.data.0.iid",null)]
    public void ExactNativeRowOnly(string page,string node,string row,int? expected)
        => Assert.Equal(expected, AnniversaryLotteryPolicy.RewardIndex(page,node,row));
    [Theory]
    [InlineData(true,"Back",true)]
    [InlineData(true,"返回",false)]
    [InlineData(false,"Back",false)]
    [InlineData(true,"Back to Home",false)]
    public void OnlyLotteryBackUsesExistingTranslation(bool page,string label,bool expected)
        => Assert.Equal(expected, AnniversaryLotteryPolicy.IsBackLabel(page,label));
    [Theory]
    [InlineData("寶石x300","寶石x300")]
    [InlineData("全星暴加工（10週年）","全星暴加工（10週年）")]
    [InlineData("圖章：10週年LOGO","圖章：10週年LOGO")]
    [InlineData("Button",null)]
    [InlineData("",null)]
    public void UsesNativeBalloon(string raw,string expected)
        => Assert.Equal(expected, AnniversaryLotteryPolicy.NativeReward(raw));
 }
}
