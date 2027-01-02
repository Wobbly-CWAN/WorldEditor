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

    [Fact]
    public void Build_Mode_is_built_with_0_9_0_and_asks_CWAN_for_0_10_1() // F2 doesn't open in the empty world before it
    {
        string project = Read("BuildMode/BuildMode.csproj");
        Assert.Equal("0.10.1", Regex.Match(project, "<ToolkitVersion>([^<]+)</ToolkitVersion>").Groups[1].Value);
        Assert.Equal("0.9.0", Regex.Match(project, "<ToolkitPackageVersion>([^<]+)</ToolkitPackageVersion>").Groups[1].Value);
        Assert.Equal("0.10.1", Regex.Match(Read("BuildMode.netkan"), "name: ModdingToolkit\\s+(?:#.*\\s+)*min_version: (\\S+)").Groups[1].Value);
    }

    private static string Asked(string netkan, string mod) =>
        Regex.Match(Read(netkan), $"name: {mod}\\s+(?:#.*\\s+)*min_version: (\\S+)").Groups[1].Value;

    [Fact]
    public void The_release_build_packs_Build_Mode_against_the_Map_Overlay_it_asks_for()
    {
        string build = Read(".github/workflows/build.yml");
        Assert.Contains("-p:CwanModId=BuildMode ", build);
        Assert.DoesNotContain("MapEditor", build);
        Assert.Equal("v" + Asked("BuildMode.netkan", "MapOverlay"), Regex.Match(build, "MAPOVERLAY_REF: (\\S+)").Groups[1].Value);
    }
}
