using System;
using System.IO;
using System.Runtime.CompilerServices;
using BuildModeMod;
using Xunit;

/// <summary>Build mode's side of the pictures runs only in the game: what it has to hand over, and the two rows' words.</summary>
public class PictureWiringTests
{
    private static string Source(string name, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", name));

    private static void Has(string file, params string[] calls)
    {
        string source = Source(file);
        Assert.All(calls, call => Assert.Contains(call, source));
    }

    [Fact]
    public void ThePicturesAreToldWhoIsBusyAndWhenAWorldLoads() =>
        Has("Plugin.cs", "Icons.Busy = BuildMode.AnyoneBusy;", "Icons.SettingsOpen = FurniturePage.PicturesShown;",
            "ModWorld.Loaded += _ => Icons.StartAhead(BuildMenu.RecentKeys());");

    [Fact]
    public void BusyIsSomethingInHandOnItsWayBeingTunedOrAPressJustNow() =>
        Has("BuildMode.cs", "internal static bool AnyoneBusy()", "s.Held != null || s.Taking || s.Next != null", "s.Fine.Busy",
            "s.Camera.MoveInput", "s.Camera.Pressed(button)", "< IconPace.ActedFor");

    // The hand itself runs only in the game: a rolled poster picked up again must be told its roll after it's forgotten.
    [Fact]
    public void ARolledPosterPickedUpAgainKeepsItsRoll() =>
        Assert.Matches(@"Forget\(\);\s+// A rolled poster[^\n]*\s+if \(!o\.IsPlain[^{]+\{[^}]+Roll = \(float\)Hanging\.RollOf\(", Source("Snapping.cs"));

    // Where it hangs is MapOverlay's and tested there; the hand has to ask it, and put a lamp down as a shape.
    [Fact]
    public void ALampAndAHangingThingGoUnderTheCeilingInTheHand() =>
        Has("Hang.cs", "if (Hanging.FromCeiling(key)) return Ceiling(", "Hanging.UnderCeiling(map, top.Value,", "Snapping.PutFree(s, position, rotation);",
            "st.Hints = BuildMode.FlatHints(s);");

    [Fact]
    public void SettingsHasTheTwoPictureRows()
    {
        Has("FurniturePage.cs", "Pictures(page);", "Icons.Progress(", "MenuWords.PictureRows(have, total, Icons.AheadStopped, Icons.MakeAll)",
            "rows.Button.Enabled = enabled;", "Icons.MakeAll = !Icons.MakeAll;");
        // Both rows are there from the start, counted or not.
        Assert.DoesNotContain("if (!Icons.Progress(", Source("FurniturePage.cs"));
        Has("BuildMenu.cs", "FurniturePage.TickPictures();");
        Assert.DoesNotContain("Icons.Rest(", Source("BuildMenu.cs"));
        Assert.Equal("Pictures: 640 of 1,280", MenuWords.Pictures(640, 1280));
        Assert.Equal(("Make them all now", "Stop"), (MenuWords.MakeAllLabel, MenuWords.StopLabel));
    }

    [Theory]
    // have, total, stopped, making
    [InlineData(0, 0, false, false, "Counting the pictures...", "Make them all now", false)]   // not counted yet
    [InlineData(640, 1280, false, false, "Pictures: 640 of 1,280", "Make them all now", true)]
    [InlineData(640, 1280, false, true, "Pictures: 640 of 1,280", "Stop", true)]
    [InlineData(640, 1280, true, false, "Making pictures ahead has stopped until the game is started again.", "Make them all now", false)]
    [InlineData(0, 0, true, true, "Making pictures ahead has stopped until the game is started again.", "Make them all now", false)]
    public void ThePictureRowsSayWhyTheButtonIsOff(int have, int total, bool stopped, bool making, string note, string button, bool enabled) =>
        Assert.Equal((note, button, enabled), MenuWords.PictureRows(have, total, stopped, making));

    // An old game version lacks hundreds of things: the warm-up finds one in nearly every frame.
    [Fact]
    public void TheWarmUpRebuildsTheWindowsTwiceASecondAtMostAndOnceAtItsEnd()
    {
        var refresh = new WarmRefresh();
        Assert.False(refresh.Due(false, false, 10));
        int done = 0;
        for (int i = 0; i < 60; i++)
            if (refresh.Due(true, false, 10 + i / 60.0)) done++;
        Assert.InRange(done, 1, 3);
        // What was found since the last one shows as the warm-up ends, without waiting.
        Assert.True(refresh.Due(false, true, 11.0));
        Assert.False(refresh.Due(false, true, 12));
    }

    // The first build draws cells before the window is kept: a cell of something this version lacks must not throw.
    [Fact]
    public void ADrawnCellRefreshesThePagesOwnWindow()
    {
        string menu = Source("BuildMenu.cs");
        int from = menu.IndexOf("Icon = cell =>", StringComparison.Ordinal), to = menu.IndexOf("// colour: X on the cell", StringComparison.Ordinal);
        string callback = menu.Substring(from, to - from);
        Assert.DoesNotContain("state.Window", callback);
        Assert.Contains("page.Window?.Refresh()", callback);
    }

    [Fact]
    public void TheWarmUpAsksWhenToRebuild() => Has("BuildMenu.cs", "_warmRefresh.Due(changed, View.Warmed, Time.realtimeSinceStartup)");

    // Map Overlay draws its own pieces by itself: the Map Editor has no Build Mode to set the hook.
    [Fact]
    public void BuildModeLeavesTheHookForOurPiecesAlone() => Assert.DoesNotContain("Icons.OwnParts", Source("BuildMenu.cs"));
}
