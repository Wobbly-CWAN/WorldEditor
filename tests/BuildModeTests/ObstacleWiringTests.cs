using System;
using System.IO;
using System.Runtime.CompilerServices;
using BuildModeMod;
using Xunit;

/// <summary>The moving obstacles in Build Mode: the raise, and what only runs in the game.</summary>
public class ObstacleWiringTests
{
    private static string Source(string file, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", file));

    [Theory]
    [InlineData(0f, 1, 0.5f)]
    [InlineData(9.5f, 1, 10f)]
    [InlineData(10f, 1, 12f)]
    [InlineData(12f, -1, 10f)]
    [InlineData(10f, -1, 9.5f)]
    [InlineData(0f, -1, -0.5f)]
    [InlineData(-9.5f, -1, -10f)]
    [InlineData(-10f, -1, -12f)]
    [InlineData(-12f, 1, -10f)]
    [InlineData(-10f, 1, -9.5f)]
    [InlineData(49f, 1, 50f)]
    [InlineData(50f, 1, 50f)]
    [InlineData(-31f, -1, -31f)]
    public void AnObstacleIsRaisedInStepsThatFitIt(float from, int step, float to) =>
        Assert.Equal(to, Aim.RaisedObstacle(from, step, -31f));

    [Fact]
    public void ItIsCarriedByItsBoxWithoutThePipe()
    {
        string mode = Source("BuildMode.cs");
        Assert.Contains("Aim.StandBox(camera.Aim, Aim.BigReach(Overlay.BoxFor(held)), Overlay.BoxFor(held), rotation, s.Raise,", mode);
        Assert.Contains("var box = Overlay.BoxFor(o);\n            s.Big = o.IsStanding && Aim.IsBig(box);", mode.Replace("\r", ""));
        Assert.Contains("Obstacle(o) ? -height : Aim.LowestRaise(height);", mode);
        Assert.Contains("if (Obstacle(s.Held)) s.Raise = Aim.RaisedObstacle(s.Raise, step, s.Lowest);", mode);
        string fine = Source("FineTune.cs");
        Assert.DoesNotContain("o.LocalBox", fine);
        Assert.DoesNotContain("tune.Object.LocalBox", fine);
    }

    // Take puts the prefab's own turn on, so what "the same again" reads has to be without it.
    [Fact]
    public void ItsOwnTurnIsPutOnOnce()
    {
        Assert.Contains("* Overlay.OwnTurn(prefabId);", Source("BuildMode.cs"));
        string again = Source("Again.cs");
        Assert.Contains("o.GameObject.transform.rotation * Quaternion.Inverse(Own(o));", again);
        Assert.Contains("var plain = rotation * Quaternion.Inverse(Own(held));", again);
        Assert.Contains("AgainRules.Yaw(plain.x, plain.y, plain.z, plain.w)", again);
        Assert.Contains("Overlay.OwnTurn(o.Origin.PrefabId)", again);
    }

    [Fact]
    public void TheModSaysItCanPlaceThemAndTellsAboutMany()
    {
        string plugin = Source("Plugin.cs");
        int says = plugin.IndexOf("Catalogue.Obstacles = true;", StringComparison.Ordinal);
        Assert.True(says > 0 && says < plugin.IndexOf("Overlay.Register(", StringComparison.Ordinal));
        Assert.Contains("Overlay.TooManyObstacles(held.Origin.PrefabId) is string many) Say(s.Player, many);", Source("BuildMode.cs"));
    }

    private static string Here([CallerFilePath] string here = null) => here;
}
