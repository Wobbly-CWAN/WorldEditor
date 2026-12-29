using System;
using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

/// <summary>What runs only in the game: where link mode and its lines are wired in.</summary>
public class LinkWiringTests
{
    private static string Source(string file, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", file));

    private static string Body(string file, string from, string to)
    {
        string source = Source(file);
        int start = source.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        return source.Substring(start, source.IndexOf(to, start, StringComparison.Ordinal) - start);
    }

    private static int At(string body, string text)
    {
        int at = body.IndexOf(text, StringComparison.Ordinal);
        Assert.True(at >= 0, text);
        return at;
    }

    // Under a button's window the buttons are the window's, and link mode reads undo itself.
    [Fact]
    public void LinkModeStepsAfterTheWindowAndBeforeUndo()
    {
        string step = Body("BuildMode.cs", "private static void Step(Session s)", "private static readonly Dictionary<ModHint[], ModHint[]> WithoutPut");
        int link = At(step, "if (Linking.Step(s)) return;");
        Assert.True(At(step, "FurnitureWindow.IsOpen(s.Player)") < link);
        Assert.True(link < At(step, "camera.Pressed(ModFlyButton.Undo)"));
        Assert.DoesNotContain("ModWorldObjects.Highlight(s.Player, shown", step);
    }

    [Fact]
    public void LinkModeEndsWithEverythingElseAndCountsAsBusy()
    {
        Assert.Contains("Linking.Drop(s);", Body("BuildMode.cs", "private static void PutBack(Session s)", "private static UnderWindows Windows"));
        Assert.Contains("Linking.Busy(s)", Body("BuildMode.cs", "internal static bool AnyoneBusy()", "internal static bool IsBuilding"));
    }

    [Fact]
    public void TheRowComesBeforeTheStandingThingsRows()
    {
        string build = Body("FurnitureWindow.cs", "private static void Build(MenuPage page, ModWorldObject o)", "private static void BuildScenery");
        Assert.True(At(build, "Linking.Row(page, o);") < At(build, "o.IsStanding"));
    }

    [Fact]
    public void TheRowHasItsPicture() => Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(Here()), "../../BuildMode/Icons/link.png")));

    private static string Here([CallerFilePath] string here = null) => here;
}
