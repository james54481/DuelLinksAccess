using Xunit;
namespace DuelLinksAccess.Tests
{
 public class AnniversaryLotteryPolicyTests
 {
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
