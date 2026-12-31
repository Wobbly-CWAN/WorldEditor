using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

/// <summary>The paint window runs only in the game: what it draws with and how it is wired, read from the sources.</summary>
public class PaintWindowTests
{
    private static string Folder([CallerFilePath] string here = null) => Path.Combine(Path.GetDirectoryName(here), "../../BuildMode");

    private static string Source(string name) => File.ReadAllText(Path.Combine(Folder(), name));

    private static void Has(string file, params string[] calls)
    {
        string source = Source(file);
        Assert.All(calls, call => Assert.Contains(call, source));
    }

    [Fact]
    public void EveryPictureItNamesIsThere()
    {
        var named = Regex.Matches(Source("PaintWindow.cs"), @"TabIcon\(""(\w+)""\)").Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(named);
        Assert.All(named, name => Assert.True(File.Exists(Path.Combine(Folder(), "Icons", name + ".png")), name));
    }

    [Fact]
    public void NoTabIsTiedToAKindOfPart()
    {
        var titles = Regex.Matches(Source("PaintWindow.cs"), @"new ModIconTab\(""\w+"", ""([^""]*)""").Select(m => m.Groups[1].Value.ToLowerInvariant()).ToList();
        Assert.NotEmpty(titles);
        Assert.All(titles, title => Assert.DoesNotMatch("wall|roof|floor", title));
    }

    [Fact]
    public void TheModKnowsWhenItIsOpen()
    {
        Has("Again.cs", "|| PaintWindow.IsOpen(player)");
        Has("Plugin.cs", "PaintWindow.CloseAll();", "PaintWindow.Tick();", "|| PaintWindow.AnyOpen ||");
    }

    [Fact]
    public void PaintingWaitsWhileItIsOpenAndLeavingClosesIt()
    {
        Has("PaintMode.cs", "if (PaintWindow.IsOpen(p))", "PaintWindow.Open(s);", "PaintWindow.Close(s.Player);");
        Has("BuildMode.cs", "PaintWindow.Close(s.Player);");
    }

    // PaintPressTests says what a spent press does: here, that the window spends it.
    [Fact]
    public void TheButtonThatClosesItNeverPaints()
    {
        Assert.Matches(@"if \(PaintWindow\.IsOpen\(p\)\)\s*\{\s*Drop\(s\);", Source("PaintMode.cs"));
        Assert.Matches(@"internal static void Drop\([\s\S]*?st\.Press\.Spend\(\);", Source("PaintMode.cs"));
        Has("PaintWindow.cs", "BuildMode.Settle(player);");
    }
}
