using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BuildModeMod;
using Xunit;

/// <summary>"Save this world as a map": its words, and that Settings' pages stay out of an open map.</summary>
public class SaveAsMapTests
{
    private static string Source([CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/FurniturePage.cs"));

    [Theory]
    [InlineData(212, 3, "212 objects. 3 changes to the island's own objects.")]
    [InlineData(1, 1, "1 object. 1 change to the island's own objects.")]
    [InlineData(5000, 0, "5,000 objects.")]
    [InlineData(0, 0, "0 objects.")]
    public void It_says_what_goes_in(int objects, int island, string says) => Assert.Equal(says, MenuWords.MapCounts(objects, island));

    // The pages that list or change the file: with a map open that would be the map.
    [Theory]
    [InlineData("internal static void Build(MenuPage page)")]
    [InlineData("private static void BuildProtect(MenuPage page)")]
    [InlineData("private static void BuildList(MenuPage page)")]
    [InlineData("private static OverlayChange BuildOne(MenuPage page, OverlayChange last)")]
    [InlineData("private static void BuildSaveAs(MenuPage page, MapDraft draft)")]
    public void An_open_map_leaves_only_its_reason(string page)
    {
        string source = Source();
        int at = source.IndexOf(page);
        Assert.True(at >= 0, page);
        // The first thing that draws or reads is after the question.
        var first = Regex.Match(source.Substring(at + page.Length), @"OpenMap\(page\)|Status\(page\)|page\.(Add|Info)|Overlay\.");
        Assert.Equal("OpenMap(page)", first.Value);
    }
}
