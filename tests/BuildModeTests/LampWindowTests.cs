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

    // The third tab and the two rows: a ceiling lamp's alone.
    [Fact]
    public void TheLightHasATabAndTwoRowsForLampsOnly()
    {
        string window = Read("ColourWindow.cs");
        Assert.Contains("bool light = s.Building == null && Overlay.HasLight(o);", window);
        Assert.Contains("if (light) tabs.Add(new ModWindowTab(Overlay.PartName(o, Overlay.LightPart)", window);
        string rows = Read("FurnitureWindow.cs");
        Assert.Contains("if (Overlay.HasLight(o)) LightRows(page, o);", rows);
        Assert.Contains("page.AddButton(LightColourLabel,", rows);
        Assert.Contains("ColourWindow.Open(player, o, () => Open(player, o), null, Overlay.LightPart);", rows);
        Assert.Contains("page.AddSlider(BrightnessLabel,", rows);
        Assert.Contains("}, 0.1f, 0f, 2f);", rows);
        Assert.Contains("(Overlay.HasLight(o) ? Overlay.LightPart : Overlay.ColourParts(o))", window);
    }

    // Copy and the same-again key keep a lamp's frame colour, light colour and brightness, all three.
    [Fact]
    public void ACopyKeepsFrameLightAndBrightness()
    {
        string mode = Read("BuildMode.cs"), again = Read("Again.cs");
        Assert.Contains("TakeShape(s, key, colour, size, byItself, NoneLine, hole, turn, back, colour2, light, brightness", mode);
        Assert.Contains("Overlay.DressNew(o, colour, colour2, otherSide);", mode);
        Assert.Contains("Overlay.LightNew(o, light, brightness);", mode);
        Assert.Contains("TakeKey(s, last.Key, last.Colour, last.Colour2,", mode);
        Assert.Contains("last.Back, last.Light, last.Brightness);", mode);
        Assert.Contains("TakeKey(s, key, look.Colour, look.Colour2,", mode);
        Assert.Contains("look.Back, look.LightColour, look.Brightness);", mode);
        Assert.Contains("Colour = look.Colour, Colour2 = look.Colour2,", mode);
        Assert.Contains("Light = look.LightColour, Brightness = look.Brightness };", mode);
        Assert.Contains("TakeKey(s, next.Key, next.Colour, next.Colour2,", mode);
        Assert.Contains("next.Back, next.Light, next.Brightness);", mode);
        Assert.Contains("Colour = look?.Colour, Colour2 = look?.Colour2, Back = look?.Back, Light = look?.LightColour, Brightness = look?.Brightness,", again);
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(Folder(), "../../BuildMode", file));

    private static string Folder([CallerFilePath] string file = "") => Path.GetDirectoryName(file);
}
