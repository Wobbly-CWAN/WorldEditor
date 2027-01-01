using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

/// <summary>Build Mode calls things that an older Map Overlay doesn't have, so it has to ask for the one it is built with.</summary>
public class VersionTests
{
    private static string Read(string file, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../..", file));

    [Fact]
    public void Build_Mode_asks_for_the_Map_Overlay_it_is_built_with()
    {
        string dir = typeof(VersionTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "MapOverlayDir").Value;
        string version = Regex.Match(File.ReadAllText(Path.Combine(dir, "MapOverlay.csproj")), "<Version>([^<]+)</Version>").Groups[1].Value;
        var asked = Regex.Matches(Read("BuildMode/Plugin.cs"), "BepInDependency\\(\"cwan\\.mapoverlay\", \"(?:>=)?([^\"]+)\"");
        Assert.Equal(new[] { version, version }, asked.Cast<Match>().Select(m => m.Groups[1].Value));
        Assert.Equal(version, Regex.Match(Read("BuildMode.netkan"), "name: MapOverlay\\s+min_version: (\\S+)").Groups[1].Value);
    }
}
