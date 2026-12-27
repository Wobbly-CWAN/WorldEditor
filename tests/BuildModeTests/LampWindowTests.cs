using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

/// <summary>The colour window's tabs ask MapOverlay what a part is called: a lamp's are its shade and its frame.</summary>
public class LampWindowTests
{
    [Fact]
    public void TheColourTabsTakeThePartsNames()
    {
        string source = File.ReadAllText(Path.Combine(Folder(), "../../BuildMode/ColourWindow.cs"));
        Assert.Contains("Overlay.PartName(o, 1) ?? MainTab", source);
        Assert.Contains("Overlay.PartName(o, 2) ?? SecondTab", source);
    }

    private static string Folder([CallerFilePath] string file = "") => Path.GetDirectoryName(file);
}
