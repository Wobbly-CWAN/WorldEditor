// What the Build window says of a thing (no game or Unity types: the offline tests compile it).
using System;
using System.Globalization;
using System.Linq;
using MapOverlay;

namespace BuildModeMod
{
    internal static class MenuWords
    {
        internal const string MissionLine = "For playing. Missions don't count it.";
        internal const string CantDriveLine = "You can't drive this one.";
        internal const string ShutLine = "Doesn't open.";
        internal const string DeadMachineLine = "Doesn't move or do anything.";
        internal const string DecorationLine = "Doesn't work, it's only decoration.";
        internal const string MakeAllLabel = "Make them all now";
        internal const string StopLabel = "Stop";
        internal const string CountingPictures = "Counting the pictures...";
        internal const string StoppedPictures = "Making pictures ahead has stopped until the game is started again.";

        internal const string SaveAsMapLabel = "Save this world as a map";
        internal const string MapTitleLabel = "Title";
        internal const string MapAuthorLabel = "Author";
        internal const string SaveMapLabel = "Save";
        internal const string OpenFolderLabel = "Open the folder";

        /// <summary>What goes into the map.</summary>
        internal static string MapCounts(int objects, int islandChanges) =>
            Count(objects, "object") + "." + (islandChanges == 0 ? "" : " " + Count(islandChanges, "change") + " to the island's own objects.");

        internal static string SavedAs(string file) => "Saved as " + file + ".";

        private static string Count(int n, string one) => n.ToString("N0", CultureInfo.InvariantCulture) + " " + one + (n == 1 ? "" : "s");

        /// <summary>How far the pictures of the menu's things are.</summary>
        internal static string Pictures(int have, int total) =>
            "Pictures: " + have.ToString("N0", CultureInfo.InvariantCulture) + " of " + total.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>
        /// The two picture rows of Settings: the note, the button's words and whether it can be pressed. A
        /// <paramref name="total"/> of 0: not counted yet. <paramref name="stopped"/>: nothing more is made ahead.
        /// </summary>
        internal static (string Note, string Button, bool Enabled) PictureRows(int have, int total, bool stopped, bool making) =>
            (stopped ? StoppedPictures : total == 0 ? CountingPictures : Pictures(have, total),
                making && !stopped ? StopLabel : MakeAllLabel, !stopped && total > 0);

        /// <summary>For the corner of a picture: the largest side. Null when no size is known.</summary>
        internal static string Size(CatalogueItem item)
        {
            float largest = Math.Max(item.Width, Math.Max(item.Height, item.Depth));
            if (largest <= 0f) return null;
            return (largest < 3f ? Metres(largest) : Math.Round(largest, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)) + " m";
        }

        /// <summary>As the picture shows it: a quarter turn swaps width and depth. Null when unknown.</summary>
        internal static string Measures(CatalogueItem item)
        {
            if (Math.Max(item.Width, Math.Max(item.Height, item.Depth)) <= 0f) return null;
            bool turned = item.Turn == "90";
            float wide = turned ? item.Depth : item.Width, deep = turned ? item.Width : item.Depth;
            return $"{Metres(wide)} m wide, {Metres(item.Height)} m high, {Metres(deep)} m deep";
        }

        /// <summary>It gets the small cross: the tag "doesn't work", which walls and statues don't have.</summary>
        internal static bool Broken(CatalogueItem item) => (item.Tags & Catalogue.TagBit("doesn't work")) != 0;

        internal const string SpawnLine = "You only see it while building.";

        /// <summary>One sentence, the first that fits; null when there's nothing to say.</summary>
        internal static string About(CatalogueItem item)
        {
            if (item.Key == "spawn") return SpawnLine;
            if (Broken(item)) return Dead(item);
            if (item.Kind == 'V') return item.Looks ? null : VehicleText.DriveLine;
            return HandRules.SaysNoMission(item.Kind, item.Mission, item.OldGroup, item.OldName) ? MissionLine : null;
        }

        /// <summary>Under the grid, after the name: the measures, then the sentence.</summary>
        internal static string Help(CatalogueItem item)
        {
            string measures = Measures(item), about = About(item);
            return measures == null ? about : about == null ? measures : measures + ". " + about;
        }

        private static string Dead(CatalogueItem item)
        {
            if (item.Tab == "buttons")
            {
                var words = item.Name.Split(' ');
                string doing = words.Contains("Lever") ? "pulling" : words.Any(w => w == "Wheel" || w == "Turner" || w == "Tap") ? "turning"
                    : item.Group == "Buttons" ? "pressing" : "using";
                return $"Doesn't work: {doing} it does nothing.";
            }
            if (item.Tab == "vehicles") return CantDriveLine;
            if (item.Group == "House and shop doors" || item.Group == "Big and special doors" || item.Group == "Garages") return ShutLine;
            return item.Tab == "machines" ? DeadMachineLine : DecorationLine;
        }

        // One decimal without a trailing zero; a thin side still has some.
        private static string Metres(float m) => Math.Max(0.1f, m).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
