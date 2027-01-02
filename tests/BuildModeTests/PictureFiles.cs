using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

/// <summary>A picture is Build Mode's own, or Map Overlay's when the Map Editor shows it too (SharedPictures). Never both.</summary>
internal static class PictureFiles
{
    internal static string Shared => Path.Combine(typeof(PictureFiles).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "MapOverlayDir").Value, "Pictures");

    private static string Own([CallerFilePath] string here = null) => Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/Icons");

    internal static bool There(string name) => File.Exists(Path.Combine(Own(), name + ".png")) != File.Exists(Path.Combine(Shared, name + ".png"));
}
