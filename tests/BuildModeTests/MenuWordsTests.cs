using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BuildModeMod;
using MapOverlay;
using Xunit;

// What the Build window says of a thing.
public class MenuWordsTests
{
    private static CatalogueItem Thing(string oldName) => Catalogue.All.SelectMany(p => p.Items).Single(i => i.OldName == oldName);

    private static CatalogueItem Sized(float w, float h, float d, string turn = "0") =>
        new CatalogueItem { Width = w, Height = h, Depth = d, Turn = turn, Kind = 'L', OldName = "x", OldGroup = "x", Name = "x" };

    [Theory]
    [InlineData(0.5f, "0.5 m")]
    [InlineData(1.96f, "2 m")]
    [InlineData(2.04f, "2 m")]
    [InlineData(2.5f, "2.5 m")]
    [InlineData(6.3f, "6 m")]
    [InlineData(36.4f, "36 m")]
    [InlineData(0f, null)]
    public void TheCornerHasTheLargestSide(float largest, string says)
    {
        Assert.Equal(says, MenuWords.Size(Sized(largest, 0f, 0f)));
        Assert.Equal(says, MenuWords.Size(Sized(0f, largest, 0f)));
        Assert.Equal(says, MenuWords.Size(Sized(0f, 0f, largest)));
    }

    [Fact]
    public void TheMeasuresSwapForAQuarterTurnAndAFlatSideStillHasSome()
    {
        Assert.Equal("3.4 m wide, 3.4 m high, 3 m deep", MenuWords.Measures(Sized(3.4f, 3.4f, 3f)));
        Assert.Equal("3 m wide, 3.4 m high, 0.5 m deep", MenuWords.Measures(Sized(0.5f, 3.4f, 3f, "90")));
        Assert.Equal("16.1 m wide, 16.1 m high, 0.1 m deep", MenuWords.Measures(Sized(16.1f, 16.1f, 0f)));
        Assert.Null(MenuWords.Measures(Sized(0f, 0f, 0f)));
        Assert.Null(MenuWords.Help(Sized(0f, 0f, 0f)));
        Assert.Equal("1 m wide, 1 m high, 1 m deep", MenuWords.Help(Sized(1f, 1f, 1f)));
        var car = Thing("Hatchback");
        Assert.Equal(MenuWords.Measures(car) + ". You can drive it. Next time you play, it's back here.", MenuWords.Help(car));
    }

    [Fact]
    public void TheSpawnPointSaysWhenItIsSeen() =>
        Assert.Equal("You only see it while building.", MenuWords.About(MapOverlay.Catalogue.Find("spawn")));

    // By the name before the menu's, one for each row of the table of sentences.
    [Theory]
    [InlineData("Pull Lever", "Doesn't work: pulling it does nothing.")]
    [InlineData("Temple Wheel Turner", "Doesn't work: turning it does nothing.")]
    [InlineData("Keyhole", "Doesn't work: using it does nothing.")]
    public void WhatDoesntWorkSaysSo(string name, string says)
    {
        var item = Thing(Catalogue.All.SelectMany(p => p.Items).Single(i => i.Name == name).OldName);
        item = Copy(item);
        item.Tags |= Catalogue.TagBit("doesn't work");
        Assert.Equal(says, MenuWords.About(item));
    }

    [Theory]
    [InlineData("buttons", "Buttons", "Temple Symbol Button", 'S', "Doesn't work: pressing it does nothing.")]
    [InlineData("vehicles", "Trains", "Train", 'V', "You can't drive this one.")]
    [InlineData("house", "House and shop doors", "Lab Door", 'S', "Doesn't open.")]
    [InlineData("house", "Big and special doors", "Gate", 'S', "Doesn't open.")]
    [InlineData("house", "Garages", "Garage", 'S', "Doesn't open.")]
    [InlineData("machines", "Machines", "Pump", 'S', "Doesn't move or do anything.")]
    [InlineData("furniture", "Chairs", "Throne", 'S', "Doesn't work, it's only decoration.")]
    public void EachKindOfDeadThingHasItsSentence(string tab, string group, string name, char kind, string says) =>
        Assert.Equal(says, MenuWords.About(new CatalogueItem
        {
            Tab = tab, Group = group, Name = name, Kind = kind, Looks = true, Tags = Catalogue.TagBit("doesn't work"),
        }));

    [Fact]
    public void ACopyThatWorksAsItIsSaysNothing()
    {
        var silent = Catalogue.All.SelectMany(p => p.Items)
            .Where(i => Catalogue.Offered(i.Key) && i.Looks && (i.Tags & Catalogue.TagBit("doesn't work")) == 0).ToList();
        Assert.Equal(75, silent.Count);
        Assert.All(silent, i => Assert.Null(MenuWords.About(i)));
    }

    [Fact]
    public void NoTextOfTheWindowSaysWhatItShouldnt()
    {
        var bad = new Regex("\"[^\"\\n]*(D-pad|\\bLB\\b|[Cc]lick|[Ss]tays where|[Ff]or looks|[Yy]ou die)[^\"\\n]*\"");
        var found = new List<string>();
        // The click log is a developer's: no player reads it.
        foreach (string file in Directory.GetFiles(Mod(), "*.cs").Where(f => Path.GetFileName(f) != "ClickLog.cs"))
            found.AddRange(bad.Matches(File.ReadAllText(file)).Select(m => Path.GetFileName(file) + ": " + m.Value));
        Assert.Empty(found);
    }

    [Fact]
    public void TheWindowsNewTexts()
    {
        Assert.Contains("\"Off: nobody can push it.\"", Source("FurnitureWindow.cs"));
        Assert.Contains("\"On: it can be pushed. When you're far away, it goes back.\"", Source("FurnitureWindow.cs"));
        Assert.Contains("\"Then it can be pushed again. When you're far away, it goes back to its old place.\"", Source("FurniturePage.cs"));
        Assert.Contains("c.Placed ? BuildMenu.UnknownLine", Source("FurniturePage.cs"));
        Assert.Contains("\"If you get knocked out near here, you come back here.\"", Source("BuildMode.cs"));
        Assert.Contains("page.AddNote(BuildMode.SpawnPutLine)", Source("FurnitureWindow.cs"));
        Assert.Contains("MenuWords.About(item) is string about) page.AddNote(about);", Source("FurnitureWindow.cs"));
    }

    // The window itself is too much the game's to compile here.
    [Fact]
    public void TheMenuTakesItsTabsWordsAndCornersFromHere()
    {
        string menu = Source("BuildMenu.cs");
        Assert.Contains("Concat(Catalogue.Categories()).Concat(new[] { Catalogue.Mine })", menu);
        Assert.Contains("cell.Help = known ? MenuWords.Help(item) : UnknownLine;", menu);
        Assert.Contains("cell.Badge = known ? MenuWords.Size(item) : null;", menu);
        Assert.Contains("new Color(0.18f, 0.12f, 0.05f, 0.75f)", menu);
        Assert.Contains("new MenuChip(SettingsChip, SettingsLabel)", menu);
        Assert.Contains("cell.CrossMark = known && MenuWords.Broken(item);", menu);
        Assert.DoesNotContain("\"special\"", menu);
    }

    // The small cross: the things with the tag "doesn't work", and no wall or statue, which are only copies.
    [Fact]
    public void TheCrossIsForTheTagAlone()
    {
        var all = Catalogue.All.SelectMany(p => p.Items).Where(i => Catalogue.Offered(i.Key)).ToList();
        ulong tag = Catalogue.TagBit("doesn't work");
        Assert.All(all, i => Assert.Equal((i.Tags & tag) != 0, MenuWords.Broken(i)));
        Assert.Contains(all, MenuWords.Broken);
        Assert.Contains(all, i => i.Looks && !MenuWords.Broken(i));
    }

    // Only the fine tuning has that button for something else.
    [Fact]
    public void TheMenusKeyIsNamedInOnePlace() =>
        Assert.Equal(new[] { "FineTune.cs", "MenuKeys.cs" }, Directory.GetFiles(Mod(), "*.cs")
            .Where(f => File.ReadAllText(f).Contains("ModFlyButton.Extra2")).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));

    [Fact]
    public void TabIsNamedInOnePlace() =>
        Assert.Equal(new[] { "MenuKeys.cs" }, Directory.GetFiles(Mod(), "*.cs")
            .Where(f => File.ReadAllText(f).Contains("ModFlyButton.Menu")).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));

    // The delete key and the window's row ask and say the same: there is one body.
    [Fact]
    public void TheDeleteRowAndTheKeyHaveOneSource()
    {
        string source = Source("FurnitureWindow.cs");
        Assert.Contains("Action press = () => Delete(player, o, window.Close);", source);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"Overlay\.Delete\("));
    }

    private static CatalogueItem Copy(CatalogueItem i) =>
        new CatalogueItem { Tab = i.Tab, Group = i.Group, Name = i.Name, Kind = i.Kind, Tags = i.Tags, OldName = i.OldName, OldGroup = i.OldGroup };

    private static string Source(string file) => File.ReadAllText(Path.Combine(Mod(), file));

    private static string Mod() => Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "BuildMode");

    private static string Here([CallerFilePath] string path = "") => path;
}
