using System;
using System.Text;
using Xunit;
namespace DuelLinksAccess.Tests
{
    public class TextEditorResultTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("青眼白龍")]
        [InlineData("name' ; $x = `text`\n換行")]
        public void TextRoundTripsWithoutBeingExecuted(string text)
        {
            string line = "OK:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
            Assert.True(TextEditorResult.TryRead(line, out var value));
            Assert.Equal(text, value);
        }
        [Theory]
        [InlineData(null)]
        [InlineData("STATE:CANCELLED")]
        [InlineData("STATE:SHOWN")]
        [InlineData("OK:???")]
        [InlineData("OK:/w==")]
        public void StatusOrMalformedResultsNeverOverwriteText(string line)
            => Assert.False(TextEditorResult.TryRead(line, out _));
        [Fact]
        public void ScriptEncodesUserTextAndRetainsOwnedModalAndFocusProtocol()
        {
            string input = "' ; Write-Output secret";
            string script = TextEditorWindowScript.Build("title", "field", input, "apply", "cancel", "", 0, 100, 1234);
            Assert.DoesNotContain(input, script);
            Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(input)), script);
            Assert.Contains("ShowDialog([DLAEditorOwner]", script);
            Assert.Contains("STATE:SHOWN", script);
            Assert.Contains("STATE:FOCUSED", script);
            Assert.DoesNotContain("$form.TopMost = $true", script);
        }
    }
}
