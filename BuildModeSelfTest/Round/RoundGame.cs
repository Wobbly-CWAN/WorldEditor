// What both tests' glue needs of the game for the shared round: the test's maps folder, what may not be left over after a
// row, and WobblyScript's modes. The same file, byte for byte, in both test projects. Map Overlay's internals and
// WobblyScript are reached by name: the Map Editor's test can't see the former, and neither test references the latter.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;

namespace Round
{
    internal static class RoundGame
    {
        private const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Rows "" : no round. Maps "": this folder; never the player's shared CWAN/Maps.</summary>
        internal static string DefaultMaps => Path.Combine(BepInEx.Paths.GameRootPath, "CWAN", "maps-e-round");

        /// <summary>Points Map Overlay at the test's folder; null: taken, else why not.</summary>
        internal static string TakeOverlayFolder(string folder)
        {
            if (folder == null || !folder.Contains("maps-e")) return "not a folder of the test's: " + folder;
            Directory.CreateDirectory(folder);
            var property = typeof(Overlay).GetProperty("MapsFolder", Statics);
            if (property == null) return "Map Overlay has no MapsFolder";
            property.SetValue(null, folder, null);
            return (string)property.GetValue(null, null) == folder ? null : "Map Overlay kept " + property.GetValue(null, null);
        }

        /// <summary>The map a game or a row has loaded, or null.</summary>
        internal static object Loaded => typeof(Overlay).GetProperty("Loaded", Statics)?.GetValue(null, null);

        internal static void Unload(string why)
        {
            var layer = Loaded;
            if (layer != null) typeof(Overlay).GetMethod("UnloadLayer", Statics).Invoke(null, new[] { layer, why });
        }

        /// <summary>A type of WobblyScript's; null when it isn't installed.</summary>
        internal static Type Script(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "WobblyScript")?.GetType(name);

        /// <summary>The mode that runs, or null.</summary>
        internal static object Running => Script("WobblyScript.ScriptModes")?.GetProperty("Running", Statics)?.GetValue(null, null);

        internal static void StopMode(object mod, string why)
        {
            if (Running != null) Script("WobblyScript.ScriptModes").GetMethod("Stop", Statics).Invoke(null, new[] { mod, why });
        }

        /// <summary>Why the game isn't as a row expects it, or null.</summary>
        internal static string Unclean()
        {
            if (Running != null) return "a mode runs";
            if (Loaded != null) return "a map is loaded";
            var players = Net.LocalPlayers.ToList();
            if (ModWorld.Kind == WorldKind.MainMenu) return null;
            if (players.Count == 0) return "no player";
            foreach (var p in players)
            {
                if (p.Position == null) return "no character";
                if (p.IsDead == true) return "a player is dead";
                if (p.IsKnockedOut == true) return "a player is knocked out";
                if (p.IsSeated == true) return "a player is still in a seat";
            }
            return null;
        }
    }
}
