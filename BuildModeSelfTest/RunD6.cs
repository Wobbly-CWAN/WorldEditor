// Run D, section 6: roofs that fit themselves. Rooms are planted (floors with walls all
// round) and the roof is put on by hand: two cells by three, four by four, an L that takes two, and a room that grew,
// whose new roof takes the old one's place. The sizes are the plan's.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>Floors in these cells (right, front) from <paramref name="p"/>, and a wall on every edge of the outline.</summary>
        private static System.Text.StringBuilder RundRoomLines(Vector3 p, IList<Vector2Int> cells)
        {
            var lines = new System.Text.StringBuilder();
            var taken = new HashSet<Vector2Int>(cells);
            int n = 0;
            foreach (var c in cells)
            {
                var middle = p + new Vector3(4f * c.x, 0f, 4f * c.y);
                RundFloorLine(lines, $"st-rund6-f{n++}", middle);
                foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                    if (!taken.Contains(c + d))
                        RundLine(lines, $"st-rund6-w{n++}", "wall", middle + new Vector3(2f * d.x, 0f, 2f * d.y), d.x != 0 ? 90f : 0f, 4f, 4f, 0.25f);
            }
            return lines;
        }

        private static List<Vector2Int> RundBlock(int wide, int deep) =>
            Enumerable.Range(0, wide).SelectMany(x => Enumerable.Range(0, deep).Select(y => new Vector2Int(x, y))).ToList();

        /// <summary>A roof as the plan sizes it: its middle in cells, the longer side first, turned when that runs front to back.</summary>
        private static RundPart RundRoof(Vector3 p, float x, float z, float longer, float height, float shorter, bool turned, Vector2Int aim) => new RundPart
        {
            Key = "roof", Pos = p + new Vector3(4f * x, 4f, 4f * z), Aim = p + new Vector3(4f * aim.x, 5.5f, 4f * aim.y),
            SizeX = longer, SizeY = height, SizeZ = shorter, Yaw = turned ? 90f : 0f, Period = longer == shorter ? 90f : 180f,
        };

        private IEnumerator RundRoofs()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 6", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var first = OnGround(_field + new Vector3(-6f, 0f, 16f)) + Vector3.up * 0.5f;
            float high = first.y + 16f;
            bool all = true;

            var rooms = new (string Name, List<Vector2Int> Cells, RundPart[] Roofs)[]
            {
                ("2 x 3", RundBlock(2, 3), new[] { RundRoof(first, 0.5f, 1f, 12f, 3f, 8f, true, new Vector2Int(0, 0)) }),
                ("4 x 4", RundBlock(4, 4), new[] { RundRoof(first, 1.5f, 1.5f, 16f, 6f, 16f, false, new Vector2Int(0, 0)) }),
                ("L", new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(0, 2) },
                    new[]
                    {
                        RundRoof(first, 1f, 0f, 12f, 3f, 4f, false, new Vector2Int(2, 0)),
                        RundRoof(first, 0f, 1.5f, 8f, 3f, 4f, true, new Vector2Int(0, 2)),
                    }),
            };
            foreach (var room in rooms)
            {
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return RundPlant("rund 6, " + room.Name, RundRoomLines(first, room.Cells), at);
                if (!at.Ok) { all = false; continue; }
                var middle = first + new Vector3(2f * room.Cells.Max(c => c.x), 0f, 2f * room.Cells.Max(c => c.y));
                var made = new List<string>();
                foreach (var roof in room.Roofs) yield return RundBuild(p, roof, middle, high, made, $"rund 6, the {room.Name} room");
                all &= made.Count == room.Roofs.Length;
                Check($"rund 6: the {room.Name} room has {room.Roofs.Length} roof(s) and no other",
                    RunaRecords().Count(r => r.Key == "roof") == room.Roofs.Length, $"{RunaRecords().Count(r => r.Key == "roof")}");
                if (room.Name != "L") continue;
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                yield return Look6(p, first + new Vector3(16f, 16f, -10f), first + new Vector3(3f, 4f, 3f), high);
                yield return Shot("rund-lroof-above");
                yield return Look6(p, first + new Vector3(12f, 6f, 14f), first + new Vector3(1f, 4.5f, 2f), high);
                yield return Shot("rund-lroof-corner");
            }

            // ---- a 2 x 2 room with its roof grows by a row: the new roof takes the old one's place ----
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            var lines = RundRoomLines(first, RundBlock(2, 3));
            RundLine(lines, "st-rund6-old", "roof", first + new Vector3(2f, 4f, 2f), 0f, 8f, 3f, 8f);
            yield return RundPlant("rund 6, the grown room", lines, at);
            if (!at.Ok) yield break;
            var ready = new Outcome();
            yield return RundHold(p, "roof", ready);
            if (!ready.Ok) yield break;
            // Aimed over the old roof: a cell without one gets a roof for the cells without one (plan 4.4, rule 3).
            var grown = RundRoof(first, 0.5f, 1f, 12f, 3f, 8f, true, new Vector2Int(0, 0));
            yield return RundView(p, grown.Aim, first + new Vector3(2f, 0f, 4f), high);
            yield return RundSnaps(p, grown, ready);
            Check("rund 6: over the grown room the roof in the hand covers all of it, outlined yellow", ready.Ok && RundOutline(p) == "yellow",
                $"{ready.Detail}, outline {RundOutline(p)}");
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var roofs = RunaRecords().Where(r => r.Key == "roof").ToList();
            var after = RunaIds();
            Check("rund 6: the bigger roof takes the old one's place in one undo step",
                roofs.Count == 1 && RundIs(roofs[0], grown) && after.Count == before.Count && Overlay.UndoCount(p) == steps + 1,
                $"{roofs.Count} roofs, {RundSays(roofs.FirstOrDefault())}, {before.Count} records before and {after.Count} after, {Overlay.UndoCount(p)} steps after {steps}");
            _rundDone = all;
        }

        private IEnumerator Look6(ModPlayer p, Vector3 from, Vector3 at, float high)
        {
            var now = CameraAt(p);
            yield return FlyTo(p, new Vector3(now.x, high, now.z));
            yield return FlyTo(p, new Vector3(from.x, high, from.z));
            yield return FlyTo(p, from);
            yield return LookAt(p, at);
            yield return Wait(1f);
        }
    }
}
