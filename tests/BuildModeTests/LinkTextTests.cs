using System.Linq;
using System.Reflection;
using BuildModeMod;
using Xunit;

public class LinkTextTests
{
    [Theory]
    [InlineData(null, false, false, null, "Pick a door or a lamp.", null)]
    [InlineData("Posh Gate 2", true, true, null, "Posh Gate 2", false)]
    [InlineData("Posh Gate 2", true, false, "This door lies too flat to use with a button.", "This door lies too flat to use with a button.", false)]
    [InlineData("Posh Gate 2", false, true, null, "Posh Gate 2", true)]
    [InlineData("Chair 1", false, false, null, "That doesn't work with buttons.", null)]
    [InlineData("Jelly Bridge", false, false, "The Jelly Bridge doesn't work with buttons yet.", "The Jelly Bridge doesn't work with buttons yet.", null)]
    public void TheBottomLineSaysWhatAClickDoes(string name, bool linked, bool can, string why, string title, bool? link)
    {
        Assert.Equal(title, LinkText.Title(name, linked, can, why, out bool? offered));
        Assert.Equal(link, offered);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "1 thing")]
    [InlineData(2, "2 things")]
    [InlineData(16, "16 things")]
    public void TheRowCountsTheThings(int n, string text) => Assert.Equal(text, LinkText.Things(n));

    [Fact]
    public void NoTextIsLongOrNamesAKey()
    {
        var texts = typeof(LinkText).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Select(f => (string)f.GetRawConstantValue()).Append(LinkText.Things(16)).ToList();
        Assert.True(texts.Count > 5);
        Assert.All(texts, t =>
        {
            Assert.True(t.Length <= 40, t);
            Assert.DoesNotMatch(@"\b(F|X|A|B|E|Q|Tab|Ctrl|Shift|Esc)\b|(?i)click", t);
        });
    }
}
