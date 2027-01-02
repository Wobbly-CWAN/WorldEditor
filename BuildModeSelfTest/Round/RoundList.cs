// The rows of the shared round. This file is the same, byte for byte, in both test projects. Rows are found by name
// through reflection, so one project's part never touches the other's files.
// The order here is the order they run in. No game, Unity or toolkit types.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Round
{
    internal sealed class RoundRow
    {
        internal readonly string Id, World;
        /// <summary>The usual time, an estimate.</summary>
        internal readonly int Seconds;
        internal readonly string[] Launches;
        /// <summary>Multiplayer's row: their test runs it.</summary>
        internal readonly bool Theirs;

        /// <summary>The test's method: private IEnumerator Row_M14(Outcome o). One that isn't there is SKIP not built.</summary>
        internal string Method => "Row_" + Id;

        internal RoundRow(string id, int seconds, string world, string launches, bool theirs = false)
        {
            Id = id;
            Seconds = seconds;
            World = world;
            Launches = launches.Split(' ');
            Theirs = theirs;
        }
    }

    internal static class RoundList
    {
        internal static readonly RoundRow[] All =
        {
            new RoundRow("S01", 10, "island", "S P M V"),
            new RoundRow("S02", 10, "island", "S P"),
            new RoundRow("S03", 20, "island", "S"),
            new RoundRow("S04", 90, "island", "S P M V"),
            new RoundRow("S05", 70, "lawn", "S P"),
            new RoundRow("S06", 60, "island", "S"),
            new RoundRow("S07", 75, "lawn", "S"),
            new RoundRow("S08", 5, "island", "S"),
            new RoundRow("S10", 90, "lawn", "S"),
            new RoundRow("S11", 60, "lawn", "S"),
            new RoundRow("S12", 90, "lawn", "S"),
            new RoundRow("S13", 60, "lawn", "S"),
            new RoundRow("S14", 180, "island", "S", true),
            new RoundRow("S15", 60, "island", "S", true),
            new RoundRow("M06", 420, "island", "M"),
            new RoundRow("M41", 240, "island", "M"),
            new RoundRow("M42", 300, "island", "M"),
            new RoundRow("M43", 150, "island", "M"),
            new RoundRow("M07", 240, "island", "M"),
            new RoundRow("M44", 240, "island", "M"),
            new RoundRow("M08", 180, "island", "M"),
            new RoundRow("M47", 420, "island", "M"),
            new RoundRow("M58", 210, "island", "M"),
            new RoundRow("M48", 240, "island", "M"),
            new RoundRow("M09", 360, "island", "M"),
            new RoundRow("M10", 60, "island", "M"),
            new RoundRow("M11", 180, "island", "M"),
            new RoundRow("M51", 150, "island", "M"),
            new RoundRow("M52", 360, "island", "M"),
            new RoundRow("M33", 240, "island", "M"),
            new RoundRow("M34", 150, "island", "M"),
            new RoundRow("M35", 150, "island", "M"),
            new RoundRow("M36", 240, "island", "M"),
            new RoundRow("M37", 180, "island", "M"),
            new RoundRow("M45", 120, "island", "M"),
            new RoundRow("M13", 420, "island", "M"),
            new RoundRow("M12", 150, "menu", "M"),
            new RoundRow("M01", 1140, "lawn", "M"),
            new RoundRow("M02", 300, "lawn", "M"),
            new RoundRow("M03", 270, "lawn", "M"),
            new RoundRow("M04", 240, "lawn", "M"),
            new RoundRow("M05", 180, "lawn", "M"),
            new RoundRow("M53", 180, "lawn", "M"),
            new RoundRow("M54", 300, "lawn", "M"),
            new RoundRow("M46", 420, "lawn", "M"),
            new RoundRow("M50", 210, "lawn", "M"),
            new RoundRow("M80", 150, "lawn", "M"),
            new RoundRow("M49", 150, "menu", "M"),
            new RoundRow("M14", 240, "island", "M"),
            new RoundRow("M15", 90, "island", "M"),
            new RoundRow("M16", 180, "island", "M"),
            new RoundRow("M19", 120, "island", "M"),
            new RoundRow("M20", 300, "island", "M"),
            new RoundRow("M21", 300, "island", "M"),
            new RoundRow("M59", 150, "island", "M"),
            new RoundRow("M22", 300, "island", "M", true),
            new RoundRow("M23", 60, "island", "M"),
            new RoundRow("M79", 360, "island", "M", true),
            new RoundRow("M17", 150, "island", "M"),
            new RoundRow("M18", 150, "island", "M"),
            new RoundRow("M24", 240, "island", "M"),
            new RoundRow("M25", 120, "island", "M"),
            new RoundRow("M26", 90, "island", "M"),
            new RoundRow("M27", 180, "island", "M"),
            new RoundRow("M28", 270, "island", "M"),
            new RoundRow("M55", 120, "island", "M"),
            new RoundRow("M56", 90, "island", "M"),
            new RoundRow("M57", 120, "island", "M"),
            new RoundRow("M60", 110, "island", "M"),
            new RoundRow("M29", 480, "island", "M"),
            new RoundRow("M30", 90, "island", "M"),
            new RoundRow("M31", 1180, "island", "M"),
            new RoundRow("M32", 210, "island", "M"),
            new RoundRow("M70", 170, "island", "M"),
            new RoundRow("M71", 90, "island", "M"),
            new RoundRow("M72", 90, "island", "M"),
            new RoundRow("M73", 130, "island", "M"),
            new RoundRow("M74", 240, "island", "M"),
            new RoundRow("M75", 150, "island", "M"),
            new RoundRow("M77", 90, "island", "M"),
            new RoundRow("V01", 150, "island", "V"),
            new RoundRow("V02", 350, "island", "V", true),
            new RoundRow("V03", 360, "island", "V", true),
            new RoundRow("V04", 840, "island", "V", true),
            new RoundRow("V05", 210, "island", "V", true),
            new RoundRow("V06", 720, "island", "V", true),
            new RoundRow("V07", 540, "island", "V", true),
            new RoundRow("V08", 420, "island", "V"),
            new RoundRow("V09", 960, "island", "V", true),
            new RoundRow("V10", 540, "island", "V", true),
            new RoundRow("V11", 420, "island", "V"),
            new RoundRow("V12", 180, "island", "V", true),
            new RoundRow("V13", 480, "lawn", "V"),
            new RoundRow("V14", 360, "island", "V"),
            new RoundRow("V15", 180, "island", "V"),
            new RoundRow("V17", 720, "island", "V", true),
            new RoundRow("V18", 360, "island", "V", true),
            new RoundRow("V19", 180, "island", "V"),
            new RoundRow("V16", 300, "island", "V"),
            new RoundRow("T01", 240, "island", "V"),
            new RoundRow("T02", 180, "island", "V"),
            new RoundRow("T03", 120, "island", "V"),
            new RoundRow("T04", 180, "island", "V"),
            new RoundRow("P01", 300, "island", "P"),
            new RoundRow("P02", 150, "lawn", "P"),
            new RoundRow("P08", 240, "lawn", "P"),
            new RoundRow("P09", 150, "lawn", "P"),
            new RoundRow("P03", 300, "island", "P"),
            new RoundRow("P06", 210, "island", "P"),
            new RoundRow("P07", 210, "island", "P"),
            new RoundRow("P04", 420, "island", "P"),
            new RoundRow("P05", 420, "island", "P", true),
        };

        /// <summary>
        /// Rows = "launch:M", or "M14,M15" for a repeat; without: the rows that are left out, as after a crash. An unknown
        /// name is an error, so a typing mistake never passes as a run with nothing red.
        /// </summary>
        internal static List<RoundRow> Pick(string rows, string without = "")
        {
            var left = Names(without);
            var wanted = Names(rows);
            var known = new HashSet<string>(All.Select(r => r.Id), StringComparer.Ordinal);
            if (wanted.Count == 1 && wanted[0].StartsWith("launch:", StringComparison.Ordinal))
            {
                var launch = wanted[0].Substring("launch:".Length);
                var of = All.Where(r => r.Launches.Contains(launch)).ToList();
                if (of.Count == 0) throw new ArgumentException("no such launch: " + launch);
                return of.Where(r => !left.Contains(r.Id)).ToList();
            }
            var wrong = wanted.Concat(left).Where(n => !known.Contains(n)).ToList();
            if (wrong.Count > 0) throw new ArgumentException("no such row: " + string.Join(", ", wrong.ToArray()));
            return All.Where(r => wanted.Contains(r.Id) && !left.Contains(r.Id)).ToList();
        }

        private static List<string> Names(string list) =>
            (list ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
    }
}
