using System.Linq;
using System;
using System.Collections.Generic;
using BuildModeMod;
using Xunit;

public class HandRulesTests
{
    [Fact]
    public void The_banner_is_silent_when_the_line_says_the_same()
    {
        Assert.Null(HandRules.Banner("Too steep here.", "Too steep here."));
        Assert.Equal("Too steep here.", HandRules.Banner(null, "Too steep here."));
        Assert.Equal("Too steep here.", HandRules.Banner("Something is in the way there.", "Too steep here."));
        Assert.Null(HandRules.Banner(null, null));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(0, -1, 0)]
    [InlineData(3, -1, 2)]
    [InlineData(12, 1, 12)]
    public void AStepGoesUpAndDownFromWhatShows(int shown, int by, int steps) => Assert.Equal(steps, HandRules.Stepped(shown, by, 12));

    [Theory]
    [InlineData(0, 1, 2, 2, 0)]   // lifted by itself to 2, Lower stopped: what was stored stays
    [InlineData(3, 2, 3, 2, 2)]   // Lower that shows
    [InlineData(0, 3, 2, 3, 3)]   // Raise from what shows
    public void ALowerTheGroundStoppedIsNotStored(int was, int asked, int showed, int shows, int kept) =>
        Assert.Equal(kept, HandRules.Kept(was, asked, showed, shows));

    [Fact]
    public void ALooseFloorIsLoweredNoFurtherThanItShows()
    {
        const float stop = -0.25f;
        float raise = 0f;
        for (int i = 0; i < 8; i++) raise = HandRules.Stopped(Aim.Raised(raise, -1, Aim.MinRaise), stop);
        Assert.Equal(stop, raise, 3);
        Assert.True(Aim.Raised(raise, 1, Aim.MinRaise) > stop);
        // On flat ground it stops over 0, and is stored under it: at 0 the floor would go up by itself.
        Assert.Equal(-0.002f, HandRules.Stopped(-0.1f, 0.02f), 4);
        Assert.Equal(0.3f, HandRules.Stopped(0.3f, float.MinValue), 4);
    }

    // The hand's own code is too much the game's to compile here: it has to ask these two.
    [Fact]
    public void TheHandStoresNoLoweringPastTheStop()
    {
        string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Here(), "..", "..", "BuildMode", "Snapping.cs"));
        Assert.Contains("st.StepUp = HandRules.Kept(", source);
        Assert.Contains("if (up || down) s.Raise = HandRules.Stopped(s.Raise, st.Stop);", source);
        Assert.Contains("if (down) s.Raise = HandRules.Stopped(s.Raise, st.Stop);", source);
    }

    [Fact]
    public void OneInItsPlaceGoesUpAndDownByTenCentimetresWithinTheLimits()
    {
        float up = 0f;
        for (int i = 0; i < 3; i++) up = HandRules.Lifted(up, true, true, 1);
        Assert.Equal(0.3f, up);
        for (int i = 0; i < 3; i++) up = HandRules.Lifted(up, true, true, -1);
        Assert.Equal(0f, up);
        for (int i = 0; i < 80; i++) up = HandRules.Lifted(up, true, true, 1);
        Assert.Equal(5f, up);
        for (int i = 0; i < 80; i++) up = HandRules.Lifted(up, true, true, -1);
        Assert.Equal(-1f, up);
        Assert.Equal(-1f, HandRules.Lifted(up, true, true, 0));
    }

    [Fact]
    public void AnotherPlaceStartsAtItsNormalHeight()
    {
        Assert.Equal(0f, HandRules.Lifted(0.4f, false, true, 0));
        Assert.Equal(0.1f, HandRules.Lifted(0.4f, false, true, 1));
        Assert.Equal(0f, HandRules.Lifted(0.4f, true, false, 0));
    }

    [Theory]
    [InlineData("wall", false, false, true)]
    [InlineData("wall.window", false, false, true)]
    [InlineData("wall.door", false, false, true)]
    [InlineData("rail", false, false, true)]
    [InlineData("stairs", false, false, true)]
    [InlineData("steps", false, false, true)]
    [InlineData("ramp", false, false, true)]
    [InlineData("wall", false, true, false)]   // something would be swapped there
    [InlineData("wall", true, false, false)]   // one of the game's
    [InlineData("floor", false, false, false)]
    [InlineData("roof", false, false, false)]
    [InlineData("roof.tile", false, false, false)]
    public void OursInAFreePlaceLiftButNotFloorsAndRoofs(string key, bool piece, bool swaps, bool lifts) =>
        Assert.Equal(lifts, HandRules.Lifts(key, piece, swaps));

    // A new piece: the hand's state goes, its height with it.
    [Fact]
    public void ANewPieceStartsAtItsNormalHeight()
    {
        string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Here(), "..", "..", "BuildMode", "Snapping.cs"));
        int forget = source.IndexOf("internal void Forget()", System.StringComparison.Ordinal);
        Assert.Contains("Lifted = 0f;", source.Substring(forget, source.IndexOf("internal void Quiet()", System.StringComparison.Ordinal) - forget));
        Assert.Contains("slot.Taken != null || slot.Replaces != null);", source);
        Assert.Contains("PutFree(s, goes, turned, Overlay.FloorAt(slot)", source);
    }

    [Theory]
    [InlineData('L', true, "Museum", "Cave Jade", true)]
    [InlineData('L', false, "Museum", "Cave Jade", false)]
    [InlineData('V', true, "Cars", "Hatchback", false)]   // vehicles stay free for everything
    [InlineData('S', true, "Museum", "Cave Jade", false)]
    [InlineData('L', true, "Tools", "Woodland Axe", false)]
    [InlineData('L', true, "House roofs", "Roof 1", false)]
    [InlineData('L', true, "Lamps", "Flashlight", false)]
    public void OnlyWhatAMissionAsksForIsSaidNotToCount(char kind, bool asked, string group, string name, bool said) =>
        Assert.Equal(said, HandRules.SaysNoMission(kind, asked, group, name));

    // The whole of the game's table: a new tool or building piece a mission asks for shows up here.
    [Fact]
    public void TheMenusLineIsOffExactlyTheToolsAndTheBuildingPieces()
    {
        var off = MapOverlay.ObjectData.Lines.Split('\n').Select(l => l.TrimEnd('\r').Split('|'))
            .Where(f => f.Length == 7 && f[1] == "L" && f[5].Contains('m') && !HandRules.SaysNoMission('L', true, f[3], f[4])).ToList();
        Assert.Equal(new[] { "Art and film 3", "Boxes and baskets 2", "Building site 3", "House ceilings 16", "House roofs 34",
                "House walls 23", "Knights and swords 1", "Lamps 1", "Shop 3", "Tools 14" },
            off.GroupBy(f => f[3]).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count()));
    }

    // The lists above are ObjectData's words: the menu has new names and groups, and hands over the old ones. 133 is what
    // it said before them.
    [Fact]
    public void TheNewNamesChangeNothingAboutMissions()
    {
        var game = MapOverlay.Catalogue.All.Single(p => p.Id == MapOverlay.Catalogue.Game).Items;
        Assert.Equal(133, game.Count(i => HandRules.SaysNoMission(i.Kind, i.Mission, i.OldGroup, i.OldName)));
        Assert.All(game, i => Assert.Equal(HandRules.SaysNoMission(i.Kind, i.Mission, i.OldGroup, i.OldName),
            MenuWords.About(new MapOverlay.CatalogueItem { Kind = i.Kind, Mission = i.Mission, OldGroup = i.OldGroup, OldName = i.OldName }) == MenuWords.MissionLine));
    }

    // Both mods' texts, read from the source: a hint names its button through ModHint.
    [Fact]
    public void NoTextNamesAButtonOfOneDevice()
    {
        var named = new System.Text.RegularExpressions.Regex("\"[^\"\\n]*(D-pad|\\bLB\\b|\\bRB\\b|\\bLT\\b|\\bRT\\b|[Mm]ouse|[Cc]lick|\\bCtrl\\b|\\bEsc\\b)[^\"\\n]*\"");
        // Not hints: the Map Editor is for mouse and keyboard only, and its way in says so; the other two are
        // Unity's names of the mouse's axes.
        var allowed = new[] { "\"The Map Editor needs you alone in the game, with mouse and keyboard.\"", "\"Mouse X\"", "\"Mouse Y\"" };
        var found = new List<string>();
        foreach (string mod in new[] { "BuildMode", "MapEditor" })
            foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(Here(), "..", "..", mod), "*.cs"))
                // The click log is a developer's: no player reads it.
                foreach (System.Text.RegularExpressions.Match m in named.Matches(
                    System.IO.Path.GetFileName(file) == "ClickLog.cs" ? "" : System.IO.File.ReadAllText(file)))
                    if (System.Array.IndexOf(allowed, m.Value) < 0) found.Add(System.IO.Path.GetFileName(file) + ": " + m.Value);
        Assert.Empty(found);
    }

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string here = null) => System.IO.Path.GetDirectoryName(here);

    private static HoldA Pressed()
    {
        var press = new HoldA();
        press.Start();
        return press;
    }

    [Fact]
    public void LetGoBeforeTheLimitIsATap()
    {
        var press = Pressed();
        Assert.Equal(HoldEvent.None, press.Step(0.1f, 0f));
        Assert.Equal(HoldEvent.Tap, press.Step(0f, 0.2f));
        Assert.False(press.On);
        Assert.Equal(HoldEvent.None, press.Step(0f, 0f));
    }

    [Fact]
    public void AHoldIsSaidOnceAndThenItsRelease()
    {
        var press = Pressed();
        Assert.Equal(HoldEvent.None, press.Step(0.34f, 0f));
        Assert.Equal(HoldEvent.Long, press.Step(0.36f, 0f));
        Assert.Equal(HoldEvent.None, press.Step(2f, 0f));
        Assert.True(press.On);
        Assert.Equal(HoldEvent.LongRelease, press.Step(0f, 2.1f));
        Assert.False(press.On);
    }

    [Fact]
    public void TheFineTuningWindowWantsALongerHoldThanARow()
    {
        var press = new HoldA();
        press.Start(HoldA.WindowLimit);
        Assert.Equal(HoldEvent.None, press.Step(0.5f, 0f));
        Assert.Equal(HoldEvent.Tap, press.Step(0f, 0.55f));
        press.Start(HoldA.WindowLimit);
        Assert.Equal(HoldEvent.Long, press.Step(0.61f, 0f));
        press.Start();   // a row again
        Assert.Equal(HoldEvent.Long, press.Step(0.36f, 0f));
        Assert.Equal(0.6f, HoldA.WindowLimit);
    }

    [Theory]
    [InlineData(false, false, false, false, "Step")]
    [InlineData(true, false, true, true, "PutBack")]
    [InlineData(true, false, true, false, "Wait")]
    [InlineData(true, false, false, false, "Wait")]
    [InlineData(false, true, false, false, "Wait")]
    [InlineData(true, true, true, true, "PutBack")]
    public void OnlyWhoOpenedThePauseMenuGetsTheirThingsPutBack(bool pause, bool options, bool known, bool opener, string does) =>
        Assert.Equal(does, HandRules.Under(pause, options, known, opener).ToString());

    [Fact]
    public void ALongFrameStillCountsAsAHold() => Assert.Equal(HoldEvent.LongRelease, Pressed().Step(0f, 0.5f));

    [Fact]
    public void AWindowTakingTheInputLosesThePress()
    {
        var press = Pressed();
        press.Step(0.1f, 0f);
        Assert.Equal(HoldEvent.Lost, press.Step(0f, 0f));
        Assert.False(press.On);
    }

    [Fact]
    public void AStoppedPressSaysNothing()
    {
        var press = Pressed();
        press.Stop();
        Assert.Equal(HoldEvent.None, press.Step(1f, 0f));
    }

    [Theory]
    [InlineData("floor", "Stands")]
    [InlineData("wall", "Upright")]
    [InlineData("wall.door", "Upright")]
    [InlineData("wall.window", "Upright")]
    [InlineData("roof", "Hangs")]
    [InlineData("roof.tile", "Hangs")]
    [InlineData("stairs", "AsToday")]
    [InlineData("steps", "AsToday")]
    [InlineData("rail", "AsToday")]
    [InlineData("deck", "NotAPart")]
    [InlineData("deck.pool", "NotAPart")]
    [InlineData("spawn", "NotAPart")]
    [InlineData("kit.house", "NotAPart")]
    [InlineData("ramp", "AsToday")]
    [InlineData(null, "NotAPart")]
    public void WhatEachPartDoesAwayFromASlot(string key, string way) => Assert.Equal(way, HandRules.WayOf(key).ToString());

    // One of the game's walls, fences or gates has no shape's key, and may stand anywhere as it always could.
    [Fact]
    public void OneOfTheGamesInTheHandIsCarriedAsItAlwaysWas() =>
        Assert.Equal(LooseWay.AsToday, HandRules.WayOf("454fec5f90ffc20449c29616e58545ac", true));

    [Fact]
    public void WhatAHangingPartSays() => Assert.Equal("A roof goes on walls. Build some first.", HandRules.RoofLine);

    [Fact]
    public void WhatATileAwayFromARoofSays() => Assert.Equal("A roof goes on walls or beside another roof tile.", HandRules.TileLine);

    [Fact]
    public void OnlyAFloorInASlotWaitsForTheRelease()
    {
        Assert.False(HandRules.PutsAtPress("floor", true));
        Assert.False(HandRules.PutsAtPress("roof.tile", true));   // it lays a row, as a floor does
        Assert.True(HandRules.PutsAtPress("roof.tile", false));
        Assert.True(HandRules.LaysRows("floor") && HandRules.LaysRows("roof.tile") && !HandRules.LaysRows("roof"));
        Assert.True(HandRules.PutsAtPress("floor", false));
        Assert.True(HandRules.PutsAtPress("wall", true));
        Assert.True(HandRules.PutsAtPress(null, false));
    }

    [Fact]
    public void LeftIsThePlaceBeforeAndRightTheNext()
    {
        Assert.Equal(-1, HandRules.PlaceStep(true, false));
        Assert.Equal(1, HandRules.PlaceStep(false, true));
        Assert.Equal(0, HandRules.PlaceStep(false, false));
        Assert.Equal(0, HandRules.PlaceStep(true, true));
    }

    [Fact]
    public void TheFirstReasonWinsAndSetsTheColour()
    {
        Assert.Equal("slot", HandRules.FirstReason("slot", "ground", "spot", "sea"));
        Assert.Equal("ground", HandRules.FirstReason(null, "ground", "spot", "sea"));
        Assert.Equal("spot", HandRules.FirstReason(null, null, "spot", "sea"));
        Assert.Equal("sea", HandRules.FirstReason(null, null, null, "sea"));
        Assert.Null(HandRules.FirstReason(null, null, null, null));
        Assert.Equal(SlotLook.Free, HandRules.LookOf(null, false));
        Assert.Equal(SlotLook.TakesPlace, HandRules.LookOf(null, true));
        Assert.Equal(SlotLook.Refused, HandRules.LookOf("no", true));
    }

    [Fact]
    public void WhenTheSlotsAreWorkedOutAgain()
    {
        Assert.True(HandRules.Stale(false, false, 0, 0, 0f));
        Assert.False(HandRules.Stale(true, false, 3, 3, 24f));
        Assert.True(HandRules.Stale(true, false, 3, 4, 0f));
        Assert.True(HandRules.Stale(true, false, 3, 3, 26f));
        Assert.False(HandRules.Stale(true, true, 3, 4, 100f));   // a row holds on to its map
    }

    [Fact]
    public void TheNearestComeFirstAndEqualsKeepTheirOrder()
    {
        var into = new List<string> { "old" };
        HandRules.Nearest(new[] { "cccc", "bb", "a", "dd" }, s => (float)s.Length, 3, into);
        Assert.Equal(new[] { "old", "a", "bb", "dd" }, into);
    }

    [Fact]
    public void AKeptAnswerIsForOneSizeOfPart()
    {
        // An 8 m roof asked about before it takes a 16 m slot's size mustn't answer for the 16 m one.
        Assert.NotEqual(HandRules.BoxKey(new[] { 8f, 3f, 8f }), HandRules.BoxKey(new[] { 16f, 3f, 8f }));
        Assert.NotEqual(HandRules.BoxKey(new[] { 8f, 3f, 8f }), HandRules.BoxKey(new[] { 8f, 3f, 4f }));
        Assert.Equal(HandRules.BoxKey(new[] { 8f, 3f, 8f }), HandRules.BoxKey(new[] { 8f, 6f, 8.001f }));
        Assert.Equal((0, 0), HandRules.BoxKey(null));
    }

    [Fact]
    public void A_red_outline_offers_no_put_down()
    {
        var hints = new[] { "A put down", "A hold", "B cancel" };
        var made = new System.Collections.Generic.Dictionary<string[], string[]>();
        System.Func<string, bool> puts = h => h.StartsWith("A");
        Assert.Same(hints, HandRules.Offered(hints, puts, false, made));
        var red = HandRules.Offered(hints, puts, true, made);
        Assert.Equal(new[] { "B cancel" }, red);
        Assert.Same(red, HandRules.Offered(hints, puts, true, made));
    }

    [Fact]
    public void What_a_slot_would_replace_is_left_unseen_only_while_it_can_be_put_there()
    {
        Assert.Equal(new[] { "wall", "roof" }, HandRules.Replaced("wall", new[] { "roof" }, null, null));
        Assert.Empty(HandRules.Replaced("wall", new[] { "roof" }, null, "Something is in the way."));
        Assert.Empty(HandRules.Replaced(null, null, null, null));
    }

    [Fact]
    public void A_door_hides_its_wall_once_also_when_what_it_takes_is_another_door()
    {
        Assert.Equal(new[] { "wall" }, HandRules.Replaced("wall", null, "wall", null));
        Assert.Equal(new[] { "door", "lamp", "wall" }, HandRules.Replaced("door", new[] { "lamp" }, "wall", null));
        Assert.Empty(HandRules.Replaced("door", null, "wall", "There's one here already."));
    }

    [Theory]
    [InlineData(true, "w", false, "w", "wall", false)]          // a plain wall: the door is added
    [InlineData(true, "w", false, "w", "wall.door", false)]     // an empty doorway
    [InlineData(true, "w", false, "w", "wall.window", true)]    // the window goes
    [InlineData(true, "d", false, "w", "wall.door", true)]      // another door goes
    [InlineData(true, "w", true, "w", "wall", true)]            // something hung goes
    [InlineData(true, null, false, null, null, false)]          // a bare edge
    [InlineData(false, "w", false, null, null, true)]           // anything but a door takes the place
    [InlineData(false, null, true, null, null, true)]
    public void A_door_that_only_adds_is_not_shown_as_taking_a_place(bool door, string taken, bool hung, string wall, string key, bool takes)
    {
        Assert.Equal(takes, HandRules.TakesPlace(door, taken, hung ? new[] { "lamp" } : null, wall, key));
    }

    // The four listed places don't change for one that's only a little cheaper.
    [Theory]
    [InlineData(0.3, "abcd")]
    [InlineData(0.5, "abce")]
    public void AListedPlaceStaysUntilAnotherIsClearlyCheaper(double cheaper, string kept)
    {
        var cost = new Dictionary<char, double> { { 'a', 1 }, { 'b', 2 }, { 'c', 3 }, { 'd', 5 }, { 'e', 5 - cheaper } };
        var now = HandRules.Keep("abcd".ToCharArray(), "abced".ToCharArray(), c => cost[c], 4, 0.4);
        Assert.Equal(kept, new string(now.OrderBy(c => c).ToArray()));
    }

    [Fact]
    public void APlaceThatIsGoneLeavesAndTheFirstListIsTheWantedOne()
    {
        Assert.Equal("acde", new string(HandRules.Keep("abcd".ToCharArray(), "acde".ToCharArray(), c => c, 4, 0.4).OrderBy(c => c).ToArray()));
        Assert.Equal("dcba", new string(HandRules.Keep(new char[0], "dcbae".ToCharArray(), c => c, 4, 0.4).ToArray()));
    }

    [Fact]
    public void FourPlacesHaveLines() => Assert.Equal(4, HandRules.LinesMost);
}
