using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using MapOverlay;
using Xunit;

// Build Mode's own pictures and the source that names them.
public class PictureTests
{
    [Fact]
    public void EveryTabHasAnEmbeddedPicture()
    {
        string mod = Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "BuildMode");
        Assert.All(Recent.Pictures, id => Assert.True(PictureFiles.There(id), id));
        Assert.Contains("<EmbeddedResource Include=\"Icons/*.png\" LogicalName=\"%(Filename)%(Extension)\" />",
            File.ReadAllText(Path.Combine(mod, "BuildMode.csproj")));
        Assert.Contains("<EmbeddedResource Include=\"Pictures/*.png\" LogicalName=\"MapOverlay.Pictures.%(Filename)%(Extension)\" />",
            File.ReadAllText(Path.Combine(PictureFiles.Shared, "..", "MapOverlay.csproj")));
    }

    // The tabs are Recent, Everything, the catalogue's categories and My objects.
    [Fact]
    public void EveryTabIsInTheListOfPictures() =>
        Assert.All(new[] { Catalogue.Recent, Catalogue.Everything, Catalogue.Mine }.Concat(Catalogue.Categories()), id => Assert.Contains(id, Recent.Pictures));

    [Theory]
    [InlineData("colour_original")]
    [InlineData("colour_more")]
    [InlineData("colour_pick")]
    [InlineData("colour_same")]
    public void EveryButtonHasAPicture(string name)
    {
        string mod = Path.Combine(Path.GetDirectoryName(Here()), "..", "..", "BuildMode");
        Assert.True(PictureFiles.There(name), name);
        Assert.Contains("\"" + name + "\"", File.ReadAllText(Path.Combine(mod, "ColourWindow.cs")));
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
