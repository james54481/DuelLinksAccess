using Xunit;
namespace DuelLinksAccess.Tests
{
    public class StoreLabelPolicyTests
    {
        [Theory]
        [InlineData("Store","BackButton","Back",true)]
        [InlineData("Store","FooterButton","Back",true)]
        [InlineData("ShopLineup","BackButton","Back",false)]
        [InlineData("Store","Link Button(Clone)","Link Button(Clone)",false)]
        public void BackIsLocalToStore(string screen,string go,string label,bool expected)
            => Assert.Equal(expected, StoreLabelPolicy.IsBack(screen,go,label));
        [Theory]
        [InlineData("Store","LinkButton(Clone)(Clone)","Link Button(Clone)",true)]
        [InlineData("Store","Link Button(Clone)","Link Button(Clone)",false)]
        [InlineData("Store","LinkButton(Clone)(Clone)","Another link",false)]
        [InlineData("Other","LinkButton(Clone)(Clone)","Link Button(Clone)",false)]
        [InlineData("Store","Link Button(Clone)","Another link",false)]
        [InlineData("Other","Link Button(Clone)","Link Button(Clone)",false)]
        [InlineData("Store","BackButton","Link Button(Clone)",false)]
        public void LegalLinkIsExact(string screen,string go,string label,bool expected)
            => Assert.Equal(expected, StoreLabelPolicy.IsLegalLink(screen,go,label));
        [Theory]
        [InlineData("Store","term","使用條款",true,true)]
        [InlineData("Store","term","使用條款",false,false)]
        [InlineData("Store","btn","使用條款",true,false)]
        [InlineData("ShopLineup","term","使用條款",true,false)]
        [InlineData("Store","term","其他功能",true,false)]
        public void OnlyOmitVerifiedDuplicate(string screen,string nativeName,string label,bool verified,bool expected)
            => Assert.Equal(expected, StoreLabelPolicy.IsRedundantTerm(screen,nativeName,label,verified));
        [Theory]
        [InlineData("Store","Scrollbar",false,true)]
        [InlineData("Store","Handle",true,true)]
        [InlineData("Store","term",false,false)]
        [InlineData("Other","Scrollbar",true,false)]
        public void SkipOnlyStoreScrollbars(string screen,string name,bool component,bool expected)
            => Assert.Equal(expected, StoreLabelPolicy.IsScrollbar(screen,name,component));
    }
}