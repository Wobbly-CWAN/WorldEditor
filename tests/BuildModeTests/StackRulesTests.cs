using System.Collections.Generic;
using System.Linq;
using BuildModeSelfTest;
using Xunit;

namespace BuildModeTests;

/// <summary>s:stack's limits tried against wrong values: each must say what's wrong.</summary>
public class StackRulesTests
{
    [Fact]
    public void AHeightOffByTheSlabFails()
    {
        Assert.Null(StackRules.At(4.255, StackRules.Row));
        Assert.NotNull(StackRules.At(4.0, StackRules.Row));
        Assert.NotNull(StackRules.At(4.0, StackRules.Lid, 0.1));
        Assert.NotNull(StackRules.At(float.NaN, StackRules.Row));
    }

    [Fact]
    public void AWrongPlaceFails()
    {
        Assert.Null(StackRules.Place(true, true, 4.25, "green", true, StackRules.Row, "green"));
        Assert.Equal("no place", StackRules.Place(false, false, 0, "none", true, StackRules.Row, "green"));
        Assert.Equal("not the place on top", StackRules.Place(true, false, 0, "yellow", true, StackRules.Row, "green"));
        Assert.Equal("the place on top of the wall was chosen", StackRules.Place(true, true, 4.25, "green", false, 0, "green"));
        Assert.NotNull(StackRules.Place(true, true, 8.5, "green", true, StackRules.Row, "green"));
        Assert.NotNull(StackRules.Place(true, true, 4.25, "green", true, StackRules.Row, "red"));
    }

    [Fact]
    public void ARecordThatChangedCameOrWentFails()
    {
        var was = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" };
        Assert.Null(StackRules.Same(was, new Dictionary<string, string>(was)));
        Assert.Equal("b changed", StackRules.Same(was, new Dictionary<string, string> { ["a"] = "1", ["b"] = "3" }));
        Assert.Equal("b gone", StackRules.Same(was, new Dictionary<string, string> { ["a"] = "1" }));
        Assert.Equal("c new", StackRules.Same(was, new Dictionary<string, string>(was) { ["c"] = "4" }));
        Assert.Null(StackRules.Same(was, new Dictionary<string, string> { ["a"] = "1", ["c"] = "4" }, "b", "c"));
    }

    [Fact]
    public void APartLeftBehindFails()
    {
        float[] from = { 10, 0, 10 }, to = { 10, 0, -2 }, was = { 12, 4.25f, 11 };
        // Turned 90: east goes south, north goes east.
        Assert.True(StackRules.Off(was, new float[] { 11, 4.25f, -4 }, from, to, 90) < 0.001);
        Assert.True(StackRules.Off(was, was, from, to, 90) > 1);
        Assert.True(StackRules.Off(was, new float[] { 12, 4.25f, -1 }, from, to, 90) > 1);
    }

    [Fact]
    public void ASlowReadingFails()
    {
        Assert.Null(StackRules.Fast(0.15f, StackRules.PickMost));
        Assert.NotNull(StackRules.Fast(0.151, StackRules.PickMost));
        Assert.NotNull(StackRules.Fast(4.01, StackRules.MapMost));
        Assert.NotNull(StackRules.Fast(float.NaN, StackRules.MapMost));
    }

    [Fact]
    public void TheTallHouseHasEightWallsOnEightAndFourTiles()
    {
        var tall = StackRules.Tall(true, true);
        Assert.Equal(8, tall.Count(p => p.Key.StartsWith("wall") && p.Y == StackRules.Row && p.Colour == "red"));
        Assert.Equal(4, tall.Count(p => p.Key == "roof.tile" && p.Y == StackRules.Lid));
        Assert.Equal(6, StackRules.Tall(false, false).Count(p => p.Y == StackRules.Row));
        Assert.Contains(tall, p => p.Id == StackRules.Door && p.Key == "wall.door");
        Assert.Contains(tall, p => p.Id == StackRules.Window && p.Key == "wall.window");
        Assert.Contains(tall, p => p.Id == StackRules.Lower && p.Y == 0);
        Assert.Contains(tall, p => p.Id == StackRules.OverLower);
    }
}
