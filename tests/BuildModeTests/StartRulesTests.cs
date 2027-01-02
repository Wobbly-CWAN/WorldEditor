using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BuildModeMod;
using Xunit;

/// <summary>What the player is told when building can't start, or ends.</summary>
public class StartRulesTests
{
    private const string Offline = "Building only works offline for now.", NotHere = "Furniture can only be changed on the island.",
        Cant = "You can't build right now.", Loaded = "A game has loaded the map \"Foam Arena\". End it in F2, Maps.";

    [Theory]
    [InlineData(Offline, Offline)]
    [InlineData(NotHere, NotHere)]
    [InlineData(Loaded, Loaded)]
    [InlineData("The world is still loading.", Cant)]
    [InlineData("You're playing this map.", Cant)]
    [InlineData(null, Cant)]
    public void WhatIsSaidAtTheStart(string why, string said) => Assert.Equal(said, StartRules.Refusal(why, Offline, NotHere, Cant));

    // The reason is Map Overlay's own text: reworded there, it would be swallowed here again. Released versions have no maps
    // loaded by games, and so no such file.
    [Fact]
    public void MapOverlayStillSaysItThatWay()
    {
        string dir = typeof(StartRulesTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "MapOverlayDir").Value;
        string file = Path.Combine(dir, "Overlay.Layer.cs");
        if (File.Exists(file)) Assert.Contains("layerSays = \"" + StartRules.LoadedMapStart, File.ReadAllText(file));
    }

    private static string Source(string from, string to, [CallerFilePath] string here = null)
    {
        string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/BuildMode.cs"));
        int start = source.IndexOf(from, StringComparison.Ordinal);
        return source.Substring(start, source.IndexOf(to, start, StringComparison.Ordinal) - start);
    }

    [Fact]
    public void TheStartAsksTheRule() => Assert.Contains("Say(player, StartRules.Refusal(Overlay.WhyNot, OfflineLine, Overlay.NotHere, CantLine));",
        Source("internal static void Start(ModPlayer player", "var session = new Session"));

    [Fact]
    public void ASessionThatEndsSaysWhyForALoadedMapToo() => Assert.Contains("if (why == OfflineLine || StartRules.ForLoadedMap(why)) Say(s.Player, why);",
        Source("internal static void Tick()", "private static void StartWaiting()"));
}
