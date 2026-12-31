// The click log of Paint Mode: a hidden setting, for a play session in which clicks seem to get lost. Its words are a
// developer's, not the player's, so the tests of the player's texts leave this file out.
using BepInEx.Configuration;

namespace BuildModeMod
{
    internal static class ClickLog
    {
        private const int Most = 200;   // lines in one session

        internal static ConfigEntry<bool> Entry;
        internal static int Lines;

        internal static bool On => Entry != null && Entry.Value;

        internal static void Init(ConfigFile config) =>
            Entry = config.Bind("Build menu", "Log paint clicks", false,
                new ConfigDescription("Writes a line to the log for every click in Paint Mode.", null,
                    new BuildMenu.ConfigurationManagerAttributes { Browsable = false }));

        internal static void Line(string said)
        {
            if (Lines > Most) return;
            Lines++;
            Plugin.L.LogInfo("[paint click] " + (Lines > Most ? "no more this session" : said));
        }
    }
}
