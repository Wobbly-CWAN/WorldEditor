using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

/// <summary>
/// The self-test finds Map Overlay's internal types by name, and only the game would tell of a wrong one: a name has to be
/// a type's, not its file's (MarkerGame.cs holds a part of MarkerWatch).
/// </summary>
public class TypeNamesTests
{
    private static string Folder(string key) => typeof(TypeNamesTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value;

    private static IEnumerable<string> Sources(string folder) => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
        .Where(f => !Regex.IsMatch(Path.GetRelativePath(folder, f), @"^(bin|obj)[\\/]")).Select(File.ReadAllText);

    [Fact]
    public void EveryTypeOfMapOverlayAskedForByNameIsThere()
    {
        var there = new HashSet<string>();
        foreach (var source in Sources(Folder("MapOverlayDir")))
        {
            var space = Regex.Match(source, @"^namespace\s+([\w.]+)", RegexOptions.Multiline).Groups[1].Value;
            foreach (Match type in Regex.Matches(source, @"^\s*(?:\w+\s+)*(?:class|struct|enum|interface)\s+(\w+)", RegexOptions.Multiline))
                there.Add(space + "." + type.Groups[1].Value);
        }
        var asked = Sources(Folder("SelfTestDir")).SelectMany(s => Regex.Matches(s, @"GetType\(""(MapOverlay\.[\w.]+)""").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.NotEmpty(asked);
        Assert.Empty(asked.Where(name => !there.Contains(name)));
    }
}
