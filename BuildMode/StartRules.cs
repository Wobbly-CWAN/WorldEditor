// Which of Map Overlay's reasons against building are said to the player as they are. No game, Unity or toolkit types.
using System;

namespace BuildModeMod
{
    internal static class StartRules
    {
        // Map Overlay's reason while a game has loaded a map starts like this and goes on with the map's name. Read as text:
        // the released Map Overlay has nothing to ask.
        internal const string LoadedMapStart = "A game has loaded the map ";

        internal static bool ForLoadedMap(string why) => why != null && why.StartsWith(LoadedMapStart, StringComparison.Ordinal);

        // Offline, not here and a loaded map say what to do; the others are over in a moment.
        internal static string Refusal(string why, string offline, string notHere, string cant) =>
            why != null && (why == offline || why == notHere || ForLoadedMap(why)) ? why : cant;
    }
}
