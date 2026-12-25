using Xunit;
namespace DuelLinksAccess.Tests;
public class ClaimRewardPolicyTests
{
    [Theory]
    [InlineData("DialogGet.get_data.item.0","DialogGet.get_data.item.0","item",true)]
    [InlineData("DialogGet.get_data.item.1","DialogGet.get_data.item.0","item",false)]
    [InlineData("DialogGet.get_data.item.0","DialogGet.get_data.item.0","card",false)]
    [InlineData("DialogGet.get_data.item.0","DialogGet.get_data.item.0","skill",false)]
    [InlineData("Shop.state.item.0","Shop.state.item.0","item",false)]
    [InlineData(null,null,"item",false)]
    public void RequiresTheSameAlreadyGrantedNativeItem(string row, string icon, string kind, bool expected)
        => Assert.Equal(expected, ClaimRewardPolicy.SameNativeItem(row, icon, kind));

    [Theory]
    [InlineData("白門鑰匙 ×14","白門鑰匙\u00a0×14","白門鑰匙 ×14")]
    [InlineData("白門鑰匙 ×14","白門鑰匙 ×4",null)]
    [InlineData("白門鑰匙 ×14","寶石 ×14",null)]
    [InlineData("白門鑰匙","×14",null)]
    public void CollapsesOnlyMatchingNameAndQuantity(string row, string icon, string expected)
        => Assert.Equal(expected, ClaimRewardPolicy.SingleLabel(row, icon));

    [Theory]
    [InlineData("綠門鑰匙 ×14",true)]
    [InlineData("綠門鑰匙 ×4",false)]
    [InlineData("紅門鑰匙 ×14",false)]
    [InlineData("選擇其他獎勵",false)]
    public void MatchesTheObservedFinalListDuplicateWithoutHidingOtherRows(string thirdEntry, bool expected)
        => Assert.Equal(expected, ClaimRewardPolicy.RemainingEntriesMatch("綠門鑰匙 ×14", new[]{thirdEntry}));

    [Fact]
    public void PreservesObservedMissionFlagAndNativeWarningWithoutMultiplying()
    {
        const string reward = "AP回復藥水（小） ×1";
        Assert.True(ClaimRewardPolicy.TryReadExtras(reward,
            new[]{("AP回復藥水（小）\u00a0×1",true),("2",true)}, out var printed));
        Assert.Equal("2", printed);
        Assert.False(ClaimRewardPolicy.TryReadExtras(reward, new[]{("2",false)}, out _));
        Assert.False(ClaimRewardPolicy.TryReadExtras(reward, new[]{("2",true),("3",true)}, out _));
        Assert.False(ClaimRewardPolicy.TryReadExtras(reward, new[]{("綠門鑰匙 ×14",true)}, out _));
        Assert.Equal("你無法同時獲得1個道具。請分別領取它們。",
            ClaimRewardPolicy.ClaimWarning("已領取以下道具。。AP回復藥水（小） ×1。2。你無法同時獲得1個道具。請分別領取它們。。接收獎勵。確定"));
    }

    [Theory]
    [InlineData("金幣 ×3000","1","金幣 ×3000")]
    [InlineData("圖示 ×0","1","圖示 ×1")]
    [InlineData("卡墊：青眼白龍 ×0","1","卡墊：青眼白龍 ×1")]
    [InlineData("圖示 ×0","圖示","圖示")]
    [InlineData("AP回復藥水（小） ×1","2","AP回復藥水（小） ×1 | 2")]
    public void ReadsEachNativeBulkRowWithoutInventingZeroOrMultiplying(string label, string value, string expected)
        => Assert.Equal(expected, ClaimRewardPolicy.BulkRowLabel(label, new[]{value,value}, (a,b) => a + " | " + b));

    [Theory]
    [InlineData("已領取以下道具。。金幣 ×3000。接收獎勵。確定",true)]
    [InlineData("已領取道具。綠門鑰匙 ×14。確定",false)]
    [InlineData("任務。全部接收。",false)]
    public void DoesNotChangeNormalGiftsOrMissionList(string text,bool expected)
        => Assert.Equal(expected, ClaimRewardPolicy.IsBulkResult(text));

    [Theory]
    [InlineData(7402,"圖示 ×0","claim_icon_mokuba_dsod")]
    [InlineData(7402,"圖示 ×1","claim_icon_mokuba_dsod")]
    [InlineData(7320,"圖示 ×0",null)]
    [InlineData(7402,"卡墊：青眼白龍 ×0",null)]
    public void UsesOnlyTheVerifiedMokubaIconIdentity(int id, string label, string expected)
        => Assert.Equal(expected, ClaimRewardPolicy.ProfileIconKey(id, label));

    [Theory]
    [InlineData("圖示 ×0","個人圖示：海馬圭平（DSOD）")]
    [InlineData("圖示 ×1","個人圖示：海馬圭平（DSOD） ×1")]
    public void OmitsTheZeroSentinelWithoutInventingAnAmount(string label,string expected)
        => Assert.Equal(expected, ClaimRewardPolicy.KnownProfileIconLabel("個人圖示：海馬圭平（DSOD）",label));

    [Theory]
    [InlineData("HtjsonDialog",true,false,true,false,true)]
    [InlineData("HtjsonDialog",true,false,false,true,true)]
    [InlineData("HtjsonDialog",true,false,false,false,false)]
    [InlineData("HtjsonDialog",true,true,true,true,false)]
    [InlineData("HtjsonDialog",false,false,true,true,false)]
    [InlineData("Mission",true,false,true,true,false)]
    public void LegacyPathOnlyAppliesToNativeMissionReceipts(string root,bool bound,bool lottery,bool recent,bool bulk,bool expected)
        => Assert.Equal(expected, ClaimRewardPolicy.UseLegacyMissionReceipt(root,bound,lottery,recent,bulk));

    [Theory]
    [InlineData("HtjsonDialog",true,1,1,false,false,true)]
    [InlineData("HtjsonDialog",false,1,1,false,false,false)]
    [InlineData("HtjsonDialog",true,2,1,false,false,false)]
    [InlineData("HtjsonDialog",true,1,2,false,false,false)]
    [InlineData("HtjsonDialog",true,1,1,true,false,false)]
    [InlineData("HtjsonDialog",true,1,1,false,true,false)]
    [InlineData("CommonDialog",true,1,1,false,false,false)]
    public void PreservesOtherDialogs(string root, bool status, int rows,int confirms,bool other,bool lottery,bool expected)
        => Assert.Equal(expected, ClaimRewardPolicy.CanCompact(root,status,rows,confirms,other,lottery));
}
