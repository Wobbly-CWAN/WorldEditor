// What a run's words (the Only setting) need before a world loads. No game and no Unity here: tests/BuildModeTests
// compiles this file too.
using System;
using System.Linq;

namespace BuildModeSelfTest
{
    internal static class RunWords
    {
        internal static string[] Split(string only) => (only ?? "").Split(' ', ',');

        /// <summary>A Run list (runa, runa2, runb, runb2 and whatever comes next): the spawn gate. By the start of the word,
        /// so a new list can't be forgotten.</summary>
        internal static bool Gated(string only) => Split(only).Any(w => w.StartsWith("run", StringComparison.OrdinalIgnoreCase));

        /// <summary>A world of the run's own, achievements blocked: every Run list, and the catalogue probe. The other words
        /// play the world that's in the slot.</summary>
        internal static bool NewWorld(string only) => Gated(only) || Split(only).Contains("catalogue");
    }
}
