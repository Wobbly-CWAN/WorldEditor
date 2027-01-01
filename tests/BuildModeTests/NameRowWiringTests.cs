using System;
using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

/// <summary>Every kind of thing's Change window has the Name row, above Delete and not first.</summary>
public class NameRowWiringTests
{
    private static string Method(string from, string to, [CallerFilePath] string here = null)
    {
        string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/FurnitureWindow.cs"));
        int start = source.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        int end = source.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return source.Substring(start, end - start);
    }

    [Theory]
    [InlineData("private static void Build(MenuPage page", "private static void TuneRows(")]
    [InlineData("private static void BuildScenery(", "private static void BuildStanding(")]
    [InlineData("private static void BuildStanding(", "private static void BuildVehicle(")]
    [InlineData("private static void BuildVehicle(", "private const string WaterText")]
    [InlineData("private static void BuildShape(", "private static void BuildingRows(")]
    public void TheNameRowIsAboveDelete(string from, string to)
    {
        string body = Method(from, to);
        int name = body.IndexOf("NameRow(page, o);", StringComparison.Ordinal);
        int delete = body.IndexOf("DeleteRow(page, o", StringComparison.Ordinal);
        Assert.True(name > 0 && delete > name, $"NameRow at {name}, DeleteRow at {delete}");
    }

    [Fact]
    public void TheSpawnPointHasNone()
    {
        string body = Method("private static void NameRow(", "private static MenuRow DeleteRow(");
        int spawn = body.IndexOf("Overlay.ShapeName(BuildMode.SpawnKey)) return;", StringComparison.Ordinal);
        Assert.True(spawn > 0 && spawn < body.IndexOf("page.AddInput(", StringComparison.Ordinal));
    }

    [Fact]
    public void TheGreyRowSaysWhy()
    {
        string body = Method("private static void NameRow(", "private static MenuRow DeleteRow(");
        Assert.Contains("if (!row.Enabled)", body);
        Assert.Contains("o.IsScenery ? \"Move it first.\" : Overlay.HasRecord(o) ? \"Turn Physics off first.\"", body);
    }

    // A named building part is in the list, where it can't be changed or deleted: no button that would do nothing.
    [Fact]
    public void TheListsPageForAPartHasNoButtons()
    {
        string source = File.ReadAllText(Path.Combine(Folder(), "../../BuildMode/FurniturePage.cs"));
        int part = source.IndexOf("if (c.Part)", StringComparison.Ordinal);
        int placed = source.IndexOf("if (c.Placed)\n", StringComparison.Ordinal);
        if (placed < 0) placed = source.IndexOf("if (c.Placed)\r\n", StringComparison.Ordinal);
        Assert.True(part > 0 && part < placed, $"c.Part at {part}, c.Placed at {placed}");
        Assert.DoesNotContain("AddButton", source.Substring(part, placed - part));
    }

    private static string Folder([CallerFilePath] string here = "") => Path.GetDirectoryName(here);
}
