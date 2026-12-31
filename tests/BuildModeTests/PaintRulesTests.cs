using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BuildModeMod;
using MapOverlay;
using Xunit;

/// <summary>Paint Mode's bar, brush and words; what runs only in the game is checked in its source.</summary>
public class PaintRulesTests
{
    private static Paint Of(string colour) => Paint.Plain(colour);
    private static string[] Cells(PaintBar bar) => bar.Paints.Select(p => p.Text).ToArray();

    [Fact]
    public void AFreshBarHasTheTenStartColours()
    {
        var bar = PaintBar.From("");
        Assert.Equal(PaintBar.Start, Cells(bar));
        Assert.Equal(10, PaintBar.Start.Distinct().Count());
        Assert.DoesNotContain(true, bar.Pinned);
        Assert.Equal(PaintBar.Start, Cells(PaintBar.From(null)));
    }

    [Fact]
    public void APaintThatsThereIsFoundAndNothingMoves()
    {
        var bar = PaintBar.From("");
        Assert.Equal(3, bar.Take(Of(PaintBar.Start[3])));
        Assert.Equal(PaintBar.Start, Cells(bar));
        Assert.Equal(3, bar.IndexOf(Of(PaintBar.Start[3])));
        Assert.Equal(-1, bar.IndexOf(Of("#010203")));
    }

    [Fact]
    public void ANewPaintTakesThePlaceOfTheOneUsedLongestAgoAndNeverAPinnedOne()
    {
        var bar = PaintBar.From("");
        for (int i = 0; i < 10; i++) bar.Touch(i);
        bar.Touch(0);
        Assert.Equal(1, bar.Take(Of("#010101")));
        Assert.Equal(2, bar.Take(Of("#020202")));
        Assert.Null(bar.Pin(3));   // moves to the left; the next oldest stands after it and the two new ones
        Assert.Equal(PaintBar.Start[3], bar.Paints[0].Text);
        Assert.Equal(4, bar.Take(Of("#030303")));
        Assert.Equal(PaintBar.Start[3], bar.Paints[0].Text);
    }

    [Fact]
    public void TenNewOnesInARowLeaveTheTwoPinsWhereTheyWere()
    {
        var bar = PaintBar.From("");
        bar.Pin(0);
        bar.Pin(7);
        for (int i = 0; i < 10; i++) bar.Take(Of("#0000" + (16 + i).ToString("x2")));
        Assert.Equal(PaintBar.Start[0], bar.Paints[0].Text);
        Assert.Equal(PaintBar.Start[7], bar.Paints[1].Text);
        Assert.Equal(new[] { 0, 1 }, Enumerable.Range(0, 10).Where(i => bar.Pinned[i]));
    }

    [Fact]
    public void PinnedPaintsStandAtTheLeftAndNothingElseMoves()
    {
        var s = PaintBar.Start;
        var bar = PaintBar.From("");
        for (int i = 0; i < 10; i++) bar.Touch(i);
        Assert.Null(bar.Pin(5));
        Assert.Equal(new[] { s[5], s[0], s[1], s[2], s[3], s[4], s[6], s[7], s[8], s[9] }, Cells(bar));
        Assert.Null(bar.Pin(8));   // to the end of the pinned group
        Assert.Equal(new[] { s[5], s[8], s[0], s[1], s[2], s[3], s[4], s[6], s[7], s[9] }, Cells(bar));
        Assert.Null(bar.Pin(0));   // unpinned: the first place after the pinned ones
        Assert.Equal(new[] { s[8], s[5], s[0], s[1], s[2], s[3], s[4], s[6], s[7], s[9] }, Cells(bar));
        Assert.Equal(new[] { 0 }, Enumerable.Range(0, 10).Where(i => bar.Pinned[i]));
        Assert.Equal(6, bar.Used[1]);   // when it was last used moves with it
        string before = bar.Text;
        bar.Take(Of(s[3]));
        bar.Touch(7);
        Assert.Equal(before, bar.Text);
    }

    [Fact]
    public void TheBrushStaysOnItsPaintWhileCellsMove()
    {
        var brush = new Brush(PaintBar.From("")) { At = 1 + 4 };
        var held = brush.Bar.Paints[4];
        Assert.Null(brush.Pin(brush.Cell));
        Assert.Equal(0, brush.Cell);
        Assert.Same(held, brush.Now());
        Assert.Null(brush.PinPaint(Of("#010101")));   // goes in front of nothing of the brush's: after its pin
        Assert.Same(held, brush.Now());
        Assert.Null(brush.Pin(brush.Cell));
        Assert.Equal(1, brush.Cell);
        Assert.Same(held, brush.Now());
        // With the dropper chosen it stays chosen.
        brush.At = 0;
        Assert.Null(brush.Pin(5));
        Assert.Equal(0, brush.At);
    }

    [Fact]
    public void ABarSavedWithPinsApartHasThemTogether()
    {
        var bar = PaintBar.From("#010101,*#020202,#030303,*#040404");
        Assert.Equal(new[] { "#020202", "#040404", "#010101", "#030303" }, Cells(bar).Take(4));
        Assert.Equal(new[] { 0, 1 }, Enumerable.Range(0, 10).Where(i => bar.Pinned[i]));
    }

    [Theory]
    [InlineData(0, 0, 10, 0)]
    [InlineData(2, 0, 10, 2)]
    [InlineData(2, 2, 6, 0)]   // the pinned ones are out of view
    [InlineData(5, 2, 6, 3)]
    [InlineData(8, 0, 4, 0)]   // nothing but pinned ones in view
    public void TheDividerStandsAfterThePinnedPaints(int pins, int first, int cells, int after) =>
        Assert.Equal(after, PaintRules.PinsShown(pins, first, cells));

    [Fact]
    public void ALaterVersionsPaintWithNothingToShowIsPassedOverAndKept()
    {
        var brush = new Brush(PaintBar.From("*||stripes,#010101,||dots,#030303"));
        Assert.Equal(1, brush.Cell);   // not the empty one at the left
        Assert.Equal(Of("#010101"), brush.Now());
        brush.Turn(1);
        Assert.Equal(3, brush.Cell);
        brush.Turn(-1);
        Assert.Equal(1, brush.Cell);
        brush.Turn(-1);
        Assert.Equal(PaintTool.Dropper, brush.Tool);
        brush.Turn(1);
        Assert.Equal(1, brush.Cell);
        brush.Took(Paint.Parse("||waves"));
        Assert.Equal(1, brush.Cell);
        Assert.Equal(-1, brush.Bar.IndexOf(Paint.Parse("||waves")));
        for (int i = 0; i < 12; i++) brush.Took(Of("#0000" + (16 + i).ToString("x2")));
        Assert.Equal("||stripes", brush.Bar.Paints[0].Text);
        Assert.StartsWith("*||stripes,", brush.Bar.Text);
    }

    [Fact]
    public void TheDropperLeavesALaterVersionsPaint()
    {
        string mode = Source("PaintMode.cs");
        Assert.Contains("st.Kept = Overlay.UnshownPaint(o, side);", mode);
        Assert.Contains("BuildMode.Say(p, PaintRules.Keeps(st.Name))", mode);
        Assert.Equal("Wall keeps its colour.", PaintRules.Keeps("Wall"));
    }

    [Theory]
    [InlineData(true, false, true, "ToPaint")]
    [InlineData(false, true, true, "ToBuild")]
    [InlineData(true, false, false, "PutDown")]
    [InlineData(false, false, false, "Nothing")]   // "Build mode" while building
    [InlineData(true, true, true, "Nothing")]
    public void TheMenusEntrySwitchesBetweenBuildingAndPainting(bool wantsPaint, bool painting, bool handFree, string turn) =>
        Assert.Equal(turn, PaintRules.Entry(wantsPaint, painting, handFree).ToString());

    [Fact]
    public void TheSwitchIsWiredToTheMenu()
    {
        Assert.Equal("Put it down first.", PaintRules.HandFull);
        string build = Source("BuildMode.cs");
        Assert.Contains("Switch(running, paint);", build);
        Assert.Contains("PaintRules.Entry(paint, s.Painting, s.Painting || CanPaintNow(s))", build);
        Assert.Contains("Say(s.Player, PaintRules.HandFull)", build);
    }

    [Fact]
    public void PinningAColourThatsNotInTheBarNeverTakesTheBrushsCell()
    {
        var bar = PaintBar.From("");
        var brush = new Brush(bar);   // cell 0, and on a fresh bar also the one unused longest
        var chosen = bar.Paints[brush.Cell];
        Assert.Null(brush.PinPaint(Of("#010101")));
        Assert.Same(chosen, bar.Paints[brush.Cell]);
        Assert.Equal(0, bar.IndexOf(Of("#010101")));   // pinned: at the left
        Assert.Equal(1, brush.Cell);
        Assert.True(bar.Pinned[0]);
        // In the bar already: pinned from where it stands, the brush's own too.
        Assert.Null(brush.PinPaint(chosen));
        Assert.Equal(1, brush.Cell);
        Assert.True(bar.Pinned[1]);
        // The dropper holds no cell.
        brush.At = 0;
        Assert.Null(brush.PinPaint(Of("#020202")));
        Assert.Equal(2, bar.IndexOf(Of("#020202")));
        Assert.Equal(0, brush.At);
    }

    [Fact]
    public void WithEightPinnedAColourThatsNotInTheBarLeavesItAsItWas()
    {
        var bar = PaintBar.From("");
        for (int i = 0; i < 8; i++) Assert.Null(bar.Pin(i));
        string before = bar.Text;
        Assert.Equal(PaintBar.PinsFull, bar.PinPaint(Of("#010101"), 8));
        Assert.Equal(before, bar.Text);
        Assert.Equal(-1, bar.IndexOf(Of("#010101")));
        Assert.Equal(PaintBar.PinsFull, bar.PinPaint(bar.Paints[9], 8));
        Assert.Equal(before, bar.Text);
        var first = bar.Paints[0];
        Assert.Null(bar.PinPaint(first, 8));   // one of the eight is unpinned
        Assert.Equal(7, bar.IndexOf(first));
        Assert.False(bar.Pinned[7]);
    }

    [Fact]
    public void TheHowMuchPlateHidesWithTheDropperAndOverWhatCantBePainted()
    {
        Assert.True(PaintRules.Scoped(PaintTool.Brush, true, true));
        Assert.True(PaintRules.Scoped(PaintTool.Brush, false, false));
        Assert.False(PaintRules.Scoped(PaintTool.Dropper, true, true));
        Assert.False(PaintRules.Scoped(PaintTool.Dropper, false, false));
        Assert.False(PaintRules.Scoped(PaintTool.Brush, true, false));
    }

    [Fact]
    public void PinTogglesAndTheNinthIsRefused()
    {
        var bar = PaintBar.From("");
        for (int i = 0; i < 8; i++) Assert.Null(bar.Pin(i));
        Assert.Equal("The bar needs two free places. Unpin one first.", bar.Pin(8));
        Assert.False(bar.Pinned[8]);
        Assert.Null(bar.Pin(0));
        Assert.False(bar.Pinned[7]);
        Assert.Equal(PaintBar.Start[0], bar.Paints[7].Text);
        Assert.Null(bar.Pin(8));
    }

    [Fact]
    public void TheTextKeepsPlacesPinsAndALaterVersionsFields()
    {
        var bar = PaintBar.From("");
        bar.Take(Paint.Parse("#010101|#020202"));
        bar.Take(Paint.Parse("#030303||scales|7"));
        bar.Pin(0);
        bar.Pin(1);
        var again = PaintBar.From(bar.Text);
        Assert.Equal(bar.Text, again.Text);
        Assert.Equal(Cells(bar), Cells(again));
        Assert.Equal(bar.Pinned, again.Pinned);
        Assert.Contains("#030303||scales|7", again.Text);
        Assert.StartsWith("*", again.Text);
    }

    [Fact]
    public void AShortOrBadTextIsFilledFromTheStartColoursWithoutADouble()
    {
        var bar = PaintBar.From("#e85656,*#010101,#f0ce54");
        Assert.Equal(new[] { "#010101", "#e85656", "#f0ce54" }, Cells(bar).Take(3));
        Assert.Equal(new[] { "#ee9650", "#82d65a", "#54d6c8", "#569ae8", "#ac68e8", "#f678ac", "#ffffff" }, Cells(bar).Skip(3));
        Assert.True(bar.Pinned[0]);
        var bad = PaintBar.From("nonsense,,#010101");
        Assert.Equal("#010101", bad.Paints[2].Text);
        Assert.Equal(10, Cells(bad).Distinct().Count());
        // A text with more pins than the bar allows.
        Assert.Equal(8, PaintBar.From(string.Join(",", PaintBar.Start.Select(c => "*" + c))).Pinned.Count(p => p));
    }

    [Fact]
    public void TheWindowsColoursAreTwentyFourKnownOnesAndTheFirstEightStartTheBar()
    {
        var ids = PaintRules.Colours.Select(c => c.Id).ToArray();
        Assert.Equal(24, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(Colours.Known(id)));
        Assert.Equal(PaintBar.Start.Take(8), ids.Take(8));
        Assert.Equal("Red", PaintRules.NameOf(Of("#e85656")));
        Assert.Equal("Dark green and light pink", PaintRules.NameOf(new Paint("#3c823c", "#ffc8d2")));
        Assert.Equal("Your colour", PaintRules.NameOf(Of("#010203")));
    }

    // The wheel's notch is TurnRight up and TurnLeft down; R and RB are TurnRight, LB TurnLeft.
    [Theory]
    [InlineData(true, true, false, false, -1)]   // wheel up
    [InlineData(false, false, true, true, 1)]    // wheel down
    [InlineData(true, false, false, false, 1)]   // R, RB
    [InlineData(false, false, true, false, -1)]  // LB
    [InlineData(false, false, false, false, 0)]
    [InlineData(true, false, true, true, 1)]     // the wheel down wins over a held R
    [InlineData(true, true, true, false, -1)]    // the wheel up wins over a held LB
    [InlineData(true, false, true, false, 1)]    // both buttons at once: next
    public void TheWheelDownIsTheNextPaint(bool right, bool rightWheel, bool left, bool leftWheel, int turn) =>
        Assert.Equal(turn, PaintRules.BarTurn(right, rightWheel, left, leftWheel));

    [Fact]
    public void TheWheelGoesRoundEleven()
    {
        var brush = new Brush(PaintBar.From(""));
        Assert.Equal(1, brush.At);
        brush.Turn(-1);
        Assert.Equal(PaintTool.Dropper, brush.Tool);
        brush.Turn(-1);
        Assert.Equal(10, brush.At);
        brush.Turn(1);
        Assert.Equal(PaintTool.Dropper, brush.Tool);
        brush.Turn(1);
        Assert.Equal(1, brush.At);
    }

    [Fact]
    public void ConfirmationsOfASweepStandApart()
    {
        var confirm = Confirm.Fresh;
        Assert.True(confirm.Due(0f, PaintRules.ConfirmGap));
        Assert.False(confirm.Due(0.1f, PaintRules.ConfirmGap));
        Assert.False(confirm.Due(0.14f, PaintRules.ConfirmGap));
        Assert.True(confirm.Due(0.16f, PaintRules.ConfirmGap));   // counted from the last one that was due
        Assert.False(confirm.Due(0.3f, PaintRules.ConfirmGap));
    }

    [Fact]
    public void TheSplashOpensForPaintAndClosesForPaintTakenOff()
    {
        Assert.Equal(46f, PaintRules.SplashSize(0f, false), 3);
        Assert.Equal(120f, PaintRules.SplashSize(1f, false), 3);
        Assert.Equal(120f, PaintRules.SplashSize(0f, true), 3);
        Assert.Equal(46f, PaintRules.SplashSize(1f, true), 3);
        for (float t = -0.5f; t <= 1.5f; t += 0.05f)
            foreach (bool off in new[] { false, true })
                Assert.InRange(PaintRules.SplashSize(t, off), 46f, 120f);
        Assert.Equal(1f, PaintRules.SplashAlpha(0f));
        Assert.Equal(0f, PaintRules.SplashAlpha(1f));
        Assert.Equal(0f, PaintRules.SplashAlpha(2f));
    }

    [Fact]
    public void TheShakeStartsAndEndsWhereTheBrushStands()
    {
        Assert.Equal(0f, PaintRules.Shake(0f));
        Assert.Equal(0f, PaintRules.Shake(1f));
        Assert.True(PaintRules.Shake(0.125f) > 3f);
        Assert.True(PaintRules.Shake(0.375f) < -2f);
        for (float t = 0f; t <= 1f; t += 0.01f) Assert.InRange(PaintRules.Shake(t), -4f, 4f);
    }

    // The sounds are Map Overlay's to name.
    [Fact]
    public void PaintModeNamesNoSoundOfTheGame() => Assert.DoesNotContain("event:/", Source("PaintMode.cs"));

    [Fact]
    public void TheBrushPaintsItsCell()
    {
        var brush = new Brush(PaintBar.From(""));
        Assert.Equal(Of(PaintBar.Start[0]), brush.Now());
        brush.Painted(7);
        Assert.Equal(Of(PaintBar.Start[0]), brush.Now());
        brush.At = 0;
        Assert.Null(brush.Now());
    }

    [Fact]
    public void AnOldSavedBarLoadsAndStartsOnItsFirstPaint()
    {
        string text = "*#e85656,*#010101|#020202,#ee9650,#f0ce54,#82d65a,#54d6c8,#569ae8,#ac68e8,#f678ac,#ffffff";
        var brush = new Brush(PaintBar.From(text));
        Assert.Equal(1, brush.At);
        Assert.Equal(PaintTool.Brush, brush.Tool);
        Assert.Equal(Of("#e85656"), brush.Now());
        Assert.Equal(text, brush.Bar.Text);
        // Nothing to show at all: the dropper.
        Assert.Equal(PaintTool.Dropper, new Brush(PaintBar.From(string.Join(",", Enumerable.Repeat("||x", 10)))).Tool);
    }

    [Fact]
    public void APaintThatsTakenGoesIntoTheBarAndTheBrush()
    {
        var brush = new Brush(PaintBar.From(""));
        brush.At = 0;
        brush.Took(Paint.None);
        Assert.Equal(0, brush.At);
        brush.Took(Of(PaintBar.Start[4]));
        Assert.Equal(5, brush.At);
        brush.At = 0;
        brush.Took(Of("#010101"));
        Assert.Equal(Of("#010101"), brush.Now());
    }

    [Theory]
    [InlineData(0, 1, 1, 0)]
    [InlineData(0, 1, 3, 1)]
    [InlineData(2, 1, 3, 2)]
    [InlineData(0, -1, 3, 0)]
    [InlineData(2, -1, 2, 0)]   // the most of a wall, then a fence: from the step that shows there
    [InlineData(2, 1, 2, 1)]
    public void HowMuchStaysWithinTheThingsSteps(int was, int way, int steps, int now)
    {
        var brush = new Brush(PaintBar.From("")) { Step = was };
        Assert.Equal(now, brush.StepTo(way, steps));
        Assert.Equal(now, brush.Step);
    }

    [Fact]
    public void TheStepShownIsTheThingsLastAtMost()
    {
        Assert.Equal(0, PaintRules.Shown(2, 1));
        Assert.Equal(1, PaintRules.Shown(2, 2));
        Assert.Equal(2, PaintRules.Shown(2, 3));
    }

    [Theory]
    [InlineData((int)PaintKind.Thing, 0, "This one", "scope_one")]
    [InlineData((int)PaintKind.Wall, 0, "This tile", "scope_wall_tile")]
    [InlineData((int)PaintKind.Wall, 1, "All walls in this room", "scope_wall_room")]
    [InlineData((int)PaintKind.Wall, 2, "All walls in this building", "scope_wall_building")]
    [InlineData((int)PaintKind.Floor, 0, "This tile", "scope_floor_tile")]
    [InlineData((int)PaintKind.Floor, 1, "All floors in this room", "scope_floor_room")]
    [InlineData((int)PaintKind.Floor, 2, "All floors in this building", "scope_floor_building")]
    [InlineData((int)PaintKind.Roof, 0, "This tile", "scope_roof_tile")]
    [InlineData((int)PaintKind.Roof, 1, "All connected pieces", "scope_roof_joined")]
    [InlineData((int)PaintKind.Roof, 2, "All roofs of this building", "scope_roof_building")]
    [InlineData((int)PaintKind.Rail, 0, "This one", "scope_rail_one")]
    [InlineData((int)PaintKind.Rail, 1, "The whole run", "scope_rail_run")]
    public void EveryStepHasItsWordsAndItsPicture(int kind, int step, string name, string icon)
    {
        Assert.Equal(name, PaintRules.StepName((PaintKind)kind, step));
        Assert.Equal(icon, PaintRules.StepIcon((PaintKind)kind, step));
        Assert.True(File.Exists(Path.Combine(Here(), "../../BuildMode/Icons", icon + ".png")), icon);
        // Each comes in three layers, so the brush's colour can be filled in.
        foreach (string layer in new[] { "_dark", "_mask" })
                Assert.True(File.Exists(Path.Combine(Here(), "../../BuildMode/Icons", icon + layer + ".png")), icon + layer);
        Assert.True(name.Length <= 28);
    }

    [Theory]
    [InlineData(false, false, false)]   // sky, ground, nothing
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void TheSlashIsOnlyForAThingThatCantBePainted(bool aimed, bool canPaint, bool slashed) =>
        Assert.Equal(slashed, PaintRules.Slashed(aimed, canPaint));

    [Fact]
    public void AStrokeIsNamedByWhatItPainted()
    {
        Assert.Equal("Wall painted", PaintRules.StrokeName(1, "Wall", false));
        Assert.Equal("7 things painted", PaintRules.StrokeName(7, "Wall", false));
        Assert.Equal("Wall back to its own colour", PaintRules.StrokeName(1, "Wall", true));
        Assert.Equal("7 things back to their own colour", PaintRules.StrokeName(7, "Wall", true));
    }

    [Theory]
    [InlineData(1534f, false, 10, false)]   // a 1920 view
    [InlineData(1534f, true, 10, false)]    // the top or bottom half
    [InlineData(574f, true, 6, true)]       // a 960 wide half, or a quarter
    [InlineData(1020f, false, 6, false)]
    [InlineData(1040f, false, 8, false)]
    [InlineData(100f, true, 4, true)]
    public void TheBarTakesAsManyPaintsAsFit(float room, bool split, int cells, bool above)
    {
        var lay = PaintRules.Lay(room, split);
        Assert.Equal(cells, lay.Cells);
        Assert.Equal(above, lay.ScopeAbove);
    }

    [Fact]
    public void TheBarIsNeverWiderThanItsRoomExceptTheShortestOne()
    {
        foreach (bool split in new[] { false, true })
            for (int room = 300; room <= 2000; room++)
            {
                var lay = PaintRules.Lay(room, split);
                if (lay.Cells > 4 || !lay.ScopeAbove) Assert.True(lay.Width <= room);
                // The how-much plate is never wider than the bar it stands over.
                if (lay.ScopeAbove) Assert.True(lay.Width >= PaintRules.ScopeWidth * (split ? PaintRules.SplitScale : 1f));
            }
    }

    [Theory]
    [InlineData(1534f, false)]   // a full view
    [InlineData(1534f, true)]    // the top or bottom half
    [InlineData(574f, true)]     // a side by side half, or a quarter
    public void TheHowMuchPlateIsAsHighAsTheBarWithCellsLikeItsCells(float room, bool split)
    {
        float k = split ? PaintRules.SplitScale : 1f, left = 366f, bottom = 138f;
        var lay = PaintRules.Lay(room, split);
        float scopeLeft = PaintRules.ScopeLeft(lay, left, k), scopeBottom = PaintRules.ScopeBottom(lay, bottom, k);
        Assert.Equal(PaintRules.BarHeight, PaintRules.ScopeHeight);
        // Three of the bar's cells, with the bar's padding at both ends.
        Assert.Equal(scopeLeft + PaintRules.ScopeWidth * k,
            PaintRules.CellLeft(scopeLeft, 2, k) + (PaintRules.Cell + PaintRules.PadAcross) * k, 3);
        if (!lay.ScopeAbove)
        {
            // The same top and bottom edge, and the icons on the cells' line.
            Assert.Equal(bottom, scopeBottom);
            Assert.Equal(bottom + PaintRules.BarHeight * k, scopeBottom + PaintRules.ScopeHeight * k);
            Assert.Equal(PaintRules.CellBottom(bottom, k), PaintRules.CellBottom(scopeBottom, k));
        }
        else
        {
            // No room beside: over the bar, their right ends in one line.
            Assert.Equal(left + PaintRules.BarWidth(lay.Cells, k), scopeLeft + PaintRules.ScopeWidth * k, 3);
            Assert.Equal(bottom + (PaintRules.BarHeight + PaintRules.PlatesApart) * k, scopeBottom, 3);
        }
    }

    [Fact]
    public void TheStepsNameStaysOverThePlateAndInTheView()
    {
        var beside = new BarLayout();
        var wide = PaintRules.StepNameBox(1920f, beside, 1366f, 1f);
        Assert.Equal(1366f + PaintRules.ScopeWidth / 2f, wide.Left + wide.Width / 2f, 3);
        Assert.Equal(PaintRules.StepNameWidth, wide.Width);
        float k = PaintRules.SplitScale, scopeLeft = 960f - 46f - PaintRules.ScopeWidth * k;
        var narrow = PaintRules.StepNameBox(960f, beside, scopeLeft, k);
        Assert.Equal(scopeLeft + PaintRules.ScopeWidth * k / 2f, narrow.Left + narrow.Width / 2f, 3);
        Assert.Equal(960f - PaintRules.RightEdge, narrow.Left + narrow.Width, 3);
    }

    [Theory]
    [InlineData(960f, true)]    // a half beside another, and a quarter: the same width in 1080ths of the screen's height
    [InlineData(900f, true)]
    [InlineData(720f, true)]
    public void WhereThePlateIsOverTheBarTheStepsNameStandsLeftOfIt(float view, bool split)
    {
        float k = split ? PaintRules.SplitScale : 1f;
        var lay = PaintRules.Lay(view - PaintRules.ClearOfMap - PaintRules.RightEdge, split);
        Assert.True(lay.ScopeAbove);
        float left = PaintRules.Left(view, lay.Width), scopeLeft = PaintRules.ScopeLeft(lay, left, k);
        var box = PaintRules.StepNameBox(view, lay, scopeLeft, k);
        Assert.Equal(scopeLeft - PaintRules.PlatesApart * k, box.Left + box.Width, 3);
        Assert.True(box.Left >= PaintRules.ClearOfMap);
        Assert.True(box.Width <= PaintRules.StepNameWidth);
        if (view >= 900f) Assert.True(box.Width >= 180f, "too narrow for two words: " + box.Width);
    }

    [Fact]
    public void TwoPaintersInOneFrameAreCountedTogether()
    {
        var cost = new FrameSum();
        cost.Add(7, 4.0);
        cost.Add(7, 0.5);
        Assert.Equal((4.5, 4.5), (cost.Last, cost.Worst));
        cost.Add(8, 0.25);
        Assert.Equal((0.25, 4.5), (cost.Last, cost.Worst));
        cost = default;
        cost.Add(8, 1.0);
        Assert.Equal((1.0, 1.0), (cost.Last, cost.Worst));
    }

    [Fact]
    public void FromOutsideTheMiddleStepOfAWallHasItsOwnName()
    {
        Assert.Equal("The outside of these walls", PaintRules.StepName(PaintKind.Wall, 1, true));
        foreach (var (kind, step) in new[] { (PaintKind.Wall, 0), (PaintKind.Wall, 2), (PaintKind.Floor, 1), (PaintKind.Roof, 1), (PaintKind.Rail, 1) })
            Assert.Equal(PaintRules.StepName(kind, step), PaintRules.StepName(kind, step, true));
    }

    [Fact]
    public void TheStepsNameShowsForThreeSecondsAfterAChange()
    {
        var show = new StepShow();
        Assert.Equal(0f, show.Alpha(10f));
        show.Saw(PaintKind.Wall, 0, false, 10f);
        Assert.Equal(1f, show.Alpha(10f));
        show.Saw(PaintKind.Wall, 0, false, 12f);   // the same again doesn't start it over
        Assert.Equal(1f, show.Alpha(12.5f));
        Assert.InRange(show.Alpha(12.8f), 0.1f, 0.9f);
        Assert.Equal(0f, show.Alpha(13f));
        show.Saw(PaintKind.Wall, 0, false, 20f);
        Assert.Equal(0f, show.Alpha(20f));
        show.Saw(PaintKind.Wall, 1, false, 20f);   // the step
        Assert.Equal(1f, show.Alpha(20f));
        show.Saw(PaintKind.Floor, 1, false, 30f);   // the icons' kind
        Assert.Equal(1f, show.Alpha(30f));
        Assert.Equal(0f, show.Alpha(33f));
        show.Saw(PaintKind.Wall, 1, false, 40f);
        show.Saw(PaintKind.Wall, 1, true, 44f);   // from a room to the outside
        Assert.Equal(1f, show.Alpha(44f));
    }

    [Fact]
    public void TheBarIsCentredAndClearOfTheMinimapInANarrowView()
    {
        Assert.Equal(366f, PaintRules.Left(960f, 548f));
        Assert.Equal(460f, PaintRules.Left(1920f, 1000f));
        Assert.Equal(366f, PaintRules.Left(1920f, 1210f));   // centred would reach the map
    }

    [Fact]
    public void TheChosenPaintIsAlwaysAmongTheShownOnes()
    {
        foreach (int cells in new[] { 4, 6, 8, 10 })
            for (int chosen = -1; chosen < PaintBar.Size; chosen++)
            {
                int first = PaintRules.First(chosen, cells);
                Assert.InRange(first, 0, PaintBar.Size - cells);
                if (chosen >= 0) Assert.InRange(chosen, first, first + cells - 1);
            }
    }

    [Fact]
    public void WhiteAndPaleBrushesDarkenTheIconsUnpaintedParts()
    {
        Assert.True(PaintRules.Pale(0xffffff));
        Assert.True(PaintRules.Pale(0xece8de));
        Assert.False(PaintRules.Pale(0xf678ac));
        Assert.False(PaintRules.Pale(0x1e1e1e));
    }

    [Fact]
    public void WhatsDrawnIsHiddenAndRemovedOnEveryWayOut()
    {
        string mode = Source("PaintMode.cs");
        foreach (var (method, call) in new[] { ("void Drop(BuildMode", "PaintHud.Hide("), ("void Leave(BuildMode", "PaintHud.Remove("),
                     ("void ToBuilding(", "PaintHud.Remove(") })
        {
            int from = mode.IndexOf("static " + method, StringComparison.Ordinal);
            Assert.True(from >= 0, method);
            Assert.Contains(call, mode.Substring(from, mode.IndexOf("\n        }", from, StringComparison.Ordinal) - from));
        }
    }

    private static string Here([CallerFilePath] string here = null) => Path.GetDirectoryName(here);

    private static string Source(string name) => File.ReadAllText(Path.Combine(Here(), "../../BuildMode", name));

    [Fact]
    public void TheClickThatChoseSomethingNeverPaints()
    {
        var press = new PaintPress();
        // The Paint chip or the menu's entry: seen as a press in the first frame, then held.
        Assert.False(press.Step(true, true));
        Assert.False(press.Step(false, true));
        Assert.False(press.Step(false, false));
        // A new one paints, and goes on while held.
        Assert.True(press.Step(true, true));
        Assert.True(press.Step(false, true));
        Assert.False(press.Step(false, false));
        Assert.True(press.Step(true, true));
        // The dropper took a colour: the click still held does nothing until a new one.
        press.Spend();
        Assert.False(press.Step(false, true));
        Assert.False(press.Step(true, true));
        Assert.False(press.Step(false, false));
        Assert.True(press.Step(true, true));
        // A button that's held but was never seen going down (too soon after a change) doesn't start later.
        press.Spend();
        press.Step(false, false);
        Assert.False(press.Step(false, true));
    }

    [Fact]
    public void APressRightAfterTheWindowClosesPaints()
    {
        var press = new PaintPress();
        press.Spend();   // the window was open
        Assert.False(press.Step(false, false));   // one frame with the button up
        Assert.True(press.Step(true, true));      // no wait
    }

    [Fact]
    public void WhateverChoosesSpendsThePress()
    {
        string mode = Source("PaintMode.cs");
        foreach (string method in new[] { "void Forget(State", "void Drop(BuildMode", "void LeaveDropper(" })
        {
            int from = mode.IndexOf("static " + method, StringComparison.Ordinal);
            Assert.True(from >= 0, method);
            Assert.Contains("Press.Spend()", mode.Substring(from, mode.IndexOf("\n        }", from, StringComparison.Ordinal) - from));
        }
        Assert.Contains("Press.Step(pressed, down)", mode);
    }

    // The toolkit closes a window on Tab while the key is still down: asked for in one frame, opened in a later one.
    [Fact]
    public void ThePaintWindowOpensAFrameAfterItWasAskedFor()
    {
        string mode = Source("PaintMode.cs");
        Assert.Single(Regex.Matches(mode, @"PaintWindow\.Open\("));
        int from = mode.IndexOf("if (st.WindowAt is int asked && Time.frameCount > asked)", StringComparison.Ordinal);
        Assert.True(from >= 0);
        int open = mode.IndexOf("PaintWindow.Open(", StringComparison.Ordinal);
        Assert.InRange(open, from, mode.IndexOf("if (camera.AtRange)", from, StringComparison.Ordinal));
        Assert.Contains("MenuKeys.Pressed(camera)) st.WindowAt = Time.frameCount;", mode);
        foreach (string method in new[] { "void Forget(State", "void Drop(BuildMode" })
        {
            int at = mode.IndexOf("static " + method, StringComparison.Ordinal);
            Assert.Contains("st.WindowAt = null;", mode.Substring(at, mode.IndexOf("\n        }", at, StringComparison.Ordinal) - at));
        }
    }

    [Fact]
    public void BuildModeHandsOverToPaintModeAndEveryWayOutEndsIt()
    {
        string build = Source("BuildMode.cs");
        Assert.Contains("if (s.Painting) { PaintMode.Step(s); return; }", build);
        foreach (string method in new[] { "void Interrupted(", "void Leave(Session", "void Ended(", "void Clear()" })
        {
            int from = build.IndexOf("static " + method, StringComparison.Ordinal);
            Assert.True(from >= 0, method);
            string body = build.Substring(from, build.IndexOf("\n        }", from, StringComparison.Ordinal) - from);
            Assert.Matches(@"PaintMode\.(Drop|Leave)\(", body);
        }
        Assert.Contains("\"Paint mode\"", Source("Plugin.cs"));
    }

    [Fact]
    public void NoHintOfPaintModeNamesAKey() =>
        Assert.All(Regex.Matches(Source("PaintMode.cs"), "new ModHint\\([^;]*?\"([^\"]*)\"").Cast<Match>(),
            m => Assert.DoesNotMatch(@"\b(Tab|Ctrl|Shift|Delete|Esc|Click|Wheel|LB|RB|[ABXYFRQEZC])\b", m.Groups[1].Value));
}
