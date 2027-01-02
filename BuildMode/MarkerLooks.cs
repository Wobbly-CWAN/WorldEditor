// What "Look in play" and "Look colour" offer for a marker, what each choice writes and what the window says about it. Build
// Mode and the Map Editor both compile it; no game or Unity types.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MapOverlay;

namespace BuildModeMod
{
    internal static partial class MarkerHand
    {
        internal const int ColumnChoice = 3, RaceRingChoice = 4;

        /// <summary>What "Look in play" offers, in the order of <see cref="LookTexts"/>: "look", and "gameLook" for the game's own.</summary>
        internal static readonly (string Look, string Game)[] Looks =
        {
            (MarkerSpec.Hidden, null), (MarkerSpec.Ring, null), (MarkerSpec.Beam, null),
            (MarkerSpec.Beam, MarkerSpec.Green), (MarkerSpec.Ring, MarkerSpec.Ring),
        };

        private static readonly string[] ColumnColours = { MarkerSpec.Green, MarkerSpec.Yellow, MarkerSpec.Red, MarkerSpec.Finish };
        private static readonly string[] ColumnTexts = { "Green", "Yellow", "Red", "Chequered" };

        internal const string LookNote = "Only players on this PC see it.",
            SharedNote = "Everybody sees it, vanilla players too.";

        /// <summary>A box has a frame on the ground where the others have a ring.</summary>
        internal static string[] LookTexts(bool box) => new[] { "Nothing", box ? "Frame" : "Ring", "Beam", "Column", "Race ring" };

        /// <summary>The icon of a choice of "Look in play".</summary>
        internal static string LookIcon(int choice) =>
            choice == 1 ? "look_ring" : choice == 2 ? "look_beam" : choice == ColumnChoice ? "look_column"
            : choice == RaceRingChoice ? "look_race_ring" : "look_none";

        /// <summary>The line at the bottom for the game's two looks; null for the others (<see cref="LookHelp"/>).</summary>
        internal static string GameHelp(int choice) =>
            choice == ColumnChoice ? "A light column, 24 m wide and 26 m high."
            : choice == RaceRingChoice ? "The game's green ring, 29 m across." : null;

        /// <summary>Which of <see cref="Looks"/> the marker has; -1: one from a newer version.</summary>
        internal static int LookChosen(MapItem m)
        {
            string look = MarkerSpec.Look(m);
            if (look == null) return -1;
            string game = MarkerSpec.GameLook(m);
            if (game != null) return game == MarkerSpec.Ring ? RaceRingChoice : ColumnChoice;
            return look == MarkerSpec.Hidden ? 0 : look == MarkerSpec.Ring ? 1 : 2;
        }

        /// <summary>Writes the choice; the colour stays when the new look has it, else it's green. False: nothing was written.</summary>
        internal static bool SetLookChoice(MapItem m, int choice)
        {
            if (choice < ColumnChoice) return MarkerSpec.SetLook(m, Looks[choice].Look);
            if (choice == RaceRingChoice) return MarkerSpec.SetGameLook(m, MarkerSpec.Ring);
            string now = LookChosen(m) == ColumnChoice ? MarkerSpec.GameLook(m) : MarkerSpec.LookColour(m);
            return MarkerSpec.SetGameLook(m, ColumnColours.Contains(now) ? now : MarkerSpec.Green);
        }

        /// <summary>The colours' names with a large first letter.</summary>
        internal static string[] ColourTexts() =>
            MarkerSpec.LookColours.Select(c => char.ToUpperInvariant(c[0]) + c.Substring(1)).ToArray();

        /// <summary>What "Look colour" offers with this look.</summary>
        internal static string[] ColourTexts(int choice) =>
            choice == ColumnChoice ? ColumnTexts : choice == RaceRingChoice ? new[] { "Green" } : ColourTexts();

        /// <summary>What each of <see cref="ColourTexts(int)"/> stands for.</summary>
        internal static string[] ColourValues(int choice) =>
            choice == ColumnChoice ? ColumnColours : choice == RaceRingChoice ? new[] { MarkerSpec.Green } : MarkerSpec.LookColours.ToArray();

        internal static string ColourOf(MapItem m)
        {
            int choice = LookChosen(m);
            return choice == ColumnChoice ? MarkerSpec.GameLook(m) : choice == RaceRingChoice ? MarkerSpec.Green : MarkerSpec.LookColour(m);
        }

        internal static bool SetColour(MapItem m, string value)
        {
            int choice = LookChosen(m);
            if (choice == ColumnChoice) return ColumnColours.Contains(value) && MarkerSpec.SetGameLook(m, value);
            return choice != RaceRingChoice && MarkerSpec.SetLookColour(m, value);
        }

        /// <summary>Nothing to choose: no look, or the race ring, which is always green.</summary>
        internal static bool ColourLocked(int choice) => choice == 0 || choice == RaceRingChoice;

        /// <summary>The icon of the colour row: the chequered column has its own.</summary>
        internal static string ColourIcon(string value) => value == MarkerSpec.Finish ? "look_finish" : "colour_pick";

        /// <summary>The picture of one colour in a list of them.</summary>
        internal static string ColourDot(string value) => value == MarkerSpec.Finish ? "look_finish" : "dot_" + value;

        /// <summary>
        /// The lines under the two rows. <paramref name="why"/>: Map Overlay's reason the marker has no column or ring yet;
        /// <paramref name="most"/>: how many there can be at once.
        /// </summary>
        internal static List<string> LookNotes(MapItem m, ModRaceMarkerResult? why, int most)
        {
            var notes = new List<string>();
            int choice = LookChosen(m);
            if (choice <= 0) return notes;
            if (choice < ColumnChoice)
            {
                notes.Add(LookNote);
                return notes;
            }
            bool ring = choice == RaceRingChoice;
            string ours = ring ? "ring" : "beam";
            if (why == ModRaceMarkerResult.TooMany) notes.Add($"This map has more than {most} of these. This one shows a {ours} on this PC only.");
            else if (why == ModRaceMarkerResult.Unavailable) notes.Add($"This version of the game doesn't have it. A {ours} is shown instead.");
            else if (why == null) notes.Add(SharedNote);
            if (!SharedLookRules.Fits(ring ? ModRaceMarkerKind.Ring : ModRaceMarkerKind.Column, m.Key, m.Size))
            {
                float wide = ring ? SharedLookRules.RingWide : SharedLookRules.ColumnWide;
                notes.Add($"The marker is {Metres(m.Size[0])} m wide, the {(ring ? "ring" : "column")} {Metres(wide)} m. Only the marker counts.");
            }
            return notes;
        }

        private static string Metres(float m) => m.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
