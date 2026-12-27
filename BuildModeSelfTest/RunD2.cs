// Run D, section 2: a first house, by the Build menu and A alone: a tile on open ground, three
// more beside it, a wall or a doorway on each of its eight edges, a window over a painted wall, a roof over all of it, and
// B after a wall was picked up. Where each part must stand is worked out here from the first tile's record.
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
        /// <summary>The first tile of a house: its top middle and the ways it's turned. Everything else is worked out from it.</summary>
        private sealed class RundFrame
        {
            internal Vector3 P, R, F;
            internal float Yaw;

            internal Vector3 At(float right, float front, float up = 0f) => P + R * right + F * front + Vector3.up * up;

            internal RundPart Tile(float i, float j) => new RundPart
            {
                Key = "floor", Pos = At(4f * i, 4f * j), Aim = At(4f * i, 4f * j), SizeX = 4f, SizeZ = 4f, Yaw = Yaw, Period = 90f,
            };

            /// <summary>A wall-like part on an edge: <paramref name="right"/> and <paramref name="front"/> are its middle.</summary>
            internal RundPart Edge(string key, float right, float front, bool side) => new RundPart
            {
                Key = key, Pos = At(right, front), Aim = At(right, front, 1f), SizeX = 4f, SizeY = 4f, SizeZ = 0.25f,
                Yaw = Yaw + (side ? 90f : 0f), Period = 180f,
            };
        }

        /// <summary>
        /// The first tile, taken in the menu and put on the open ground away from every slot, lifted two D-pad steps so that
        /// the tiles beside it clear the ground.
        /// </summary>
        private IEnumerator RundFirstTile(ModPlayer p, string what, RundFrame[] made)
        {
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            var spot = OnGround(_field + new Vector3(0f, 0f, 14f));
            yield return FlyTo(p, spot + new Vector3(0f, 6f, -7f));
            yield return LookAt(p, spot);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Raise);
            yield return Tap(p, ModFlyButton.Raise);
            yield return Wait(1f);
            Check($"{what}: on open ground the tile in the hand is outlined green", RundOutline(p) == "green", $"{RundOutline(p)}, '{RundTitle(p)}'");
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return RunaWait(() => RunaIds().Count > before.Count, 10f, "a record of the first tile");
            yield return Wait(1f);
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var r = added.Count == 1 ? RunaItem(added[0]) : null;
            bool right = r != null && r.Key == "floor" && r.Size != null && Mathf.Abs(r.Size[0] - 4f) <= 0.001f && Mathf.Abs(r.Size[2] - 4f) <= 0.001f
                && Overlay.UndoCount(p) == steps + 1;
            Check($"{what}: one new floor of 4 x 4, one undo step", right, $"{added.Count} new, {RundSays(r)}; line '{RundTitle(p)}'");
            if (!right) yield break;
            var rot = RundRot(r.Rot);
            made[0] = new RundFrame { P = RundPoint(r.Pos), R = rot * Vector3.right, F = rot * Vector3.forward, Yaw = rot.eulerAngles.y };
        }

        private IEnumerator RundFirstHouse()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 2", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var sky = SaveSky();
            try
            {
                var made = new RundFrame[1];
                yield return RundFirstTile(p, "rund 2, the first tile", made);
                var h = made[0];
                if (h == null) yield break;
                var middle = h.At(2f, 2f);
                float high = h.P.y + 10f;
                Check("rund 2: the next floor came by itself", BuildMode.HeldBy(p) is ModWorldObject next && Overlay.CopyKey(next) == "floor",
                    Named(BuildMode.HeldBy(p)));

                var tiles = new List<string>();
                foreach (var part in new[] { h.Tile(1, 0), h.Tile(0, 1), h.Tile(1, 1) })
                    yield return RundBuild(p, part, middle, high, tiles, "rund 2, a tile more");
                if (tiles.Count != 3) yield break;

                // The eight edges of the 8 x 8: back and front first, then the sides. The seventh is painted before it's put down.
                var edges = new[]
                {
                    h.Edge("wall", 0, -2, false), h.Edge("wall", 4, -2, false), h.Edge("wall", 0, 6, false), h.Edge("wall", 4, 6, false),
                    h.Edge("wall", -2, 0, true), h.Edge("wall", -2, 4, true), h.Edge("wall", 6, 0, true),
                };
                var walls = new List<string>();
                for (int i = 0; i < 6; i++) yield return RundBuild(p, edges[i], middle, high, walls, "rund 2, wall " + (i + 1));
                var ready = new Outcome();
                yield return RundHold(p, "wall", ready);
                if (!ready.Ok) yield break;
                yield return Tap(p, ModFlyButton.Extra1);
                yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "the colour window");
                yield return Frames(10);
                int swatch = Colours.Swatches.ToList().IndexOf(RunbRed);
                bool pressed = ColourWindow.IsOpen(p) && swatch >= 0 && KitProbe.Swatch(p, "all", swatch, true);
                yield return Wait(0.5f);
                KitProbe.Window(p)?.Close();
                yield return Wait(0.5f);
                Check("rund 2: a red square is pressed in the colour window", pressed, $"swatch {swatch}");
                var painted = new List<string>();
                yield return RundBuild(p, edges[6], middle, high, painted, "rund 2, the painted wall");
                var door = new List<string>();
                yield return RundBuild(p, h.Edge("wall.door", 6, 4, true), middle, high, door, "rund 2, the doorway");
                if (walls.Count != 6 || painted.Count != 1 || door.Count != 1) yield break;

                // ---- a window over the painted wall ----
                var over = h.Edge("wall.window", 6, 0, true);
                var was = RunaItem(painted[0]);
                Check("rund 2: the painted wall is red in the file", was?.Colour == RunbRed, was?.Colour ?? "no colour");
                yield return RundHold(p, "wall.window", ready);
                if (!ready.Ok) yield break;
                yield return RundView(p, over.Aim, middle, high);
                yield return RundSnaps(p, over, ready);
                Check("rund 2: a window over a wall stands in its place, outlined yellow", ready.Ok && RundOutline(p) == "yellow",
                    $"{ready.Detail}, outline {RundOutline(p)}");
                yield return Shot("rund-outline-yellow");
                var before = RunaIds();
                int steps = Overlay.UndoCount(p);
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(2f);
                var now = RunaItem(painted[0]);
                var ids = RunaIds();
                Check("rund 2: the window keeps the wall's id and colour, no record more or less, one undo step",
                    RundIs(now, over) && now.Colour == RunbRed && ids.SetEquals(before) && Overlay.UndoCount(p) == steps + 1,
                    $"{RundSays(now)}, colour {now?.Colour}, {before.Count} records before and {ids.Count} after, {Overlay.UndoCount(p)} steps after {steps}");

                // ---- the roof ----
                var roof = new RundPart
                {
                    Key = "roof", Pos = h.At(2f, 2f, 4f), Aim = h.At(0f, 0f, 5.5f), SizeX = 8f, SizeY = 3f, SizeZ = 8f, Yaw = h.Yaw, Period = 90f,
                };
                var top = new List<string>();
                yield return RundBuild(p, roof, middle, h.P.y + 14f, top, "rund 2, the roof");
                if (top.Count == 0) yield break;
                var all = RunaRecords();
                Check("rund 2: the house is 4 tiles, 6 walls, a window, a doorway and a roof", all.Count == 13
                    && all.Count(r => r.Key == "floor") == 4 && all.Count(r => r.Key == "wall") == 6 && all.Count(r => r.Key == "wall.window") == 1
                    && all.Count(r => r.Key == "wall.door") == 1 && all.Count(r => r.Key == "roof") == 1,
                    string.Join(" ", all.GroupBy(r => r.Key).Select(g => g.Key + " " + g.Count()).ToArray()));

                // ---- B after picking up a wall ----
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                var wall = RunaBuilt().Get(walls[0]);
                if (wall == null || !wall.IsValid) { Check("rund 2: the first wall stands", false); yield break; }
                var bytes = RundBytes();
                var place = wall.GameObject.transform.position;
                yield return RundView(p, edges[0].Aim + Vector3.up, middle, high);
                var up = new Outcome();
                yield return PickUp(LocalPc(), p, wall, up);
                Check("rund 2: a wall is picked up", up.Ok, Named(BuildMode.HeldBy(p)));
                if (!up.Ok) yield break;
                // Looked somewhere else, so that it really leaves its place.
                yield return LookAt(p, h.At(0f, -8f));
                yield return Wait(1f);
                var away = BuildMode.HeldBy(p);
                float moved = away == null ? 0f : Vector3.Distance(away.GameObject.transform.position, place);
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(2f);
                var back = RunaBuilt().Get(walls[0]);
                var after = RundBytes();
                Check("rund 2: B puts the picked up wall back: the file has the same bytes and it stands where it did",
                    moved > 1f && after.SequenceEqual(bytes) && BuildMode.HeldBy(p) == null && Flying(p)
                    && back != null && back.IsValid && Vector3.Distance(back.GameObject.transform.position, place) <= 0.001f,
                    $"carried {moved:F2} m away; {after.Length} bytes against {bytes.Length}; held {Named(BuildMode.HeldBy(p))}; {(back == null || !back.IsValid ? "gone" : Vector3.Distance(back.GameObject.transform.position, place).ToString("F4") + " m off")}");

                // ---- the pictures: a floor in the hand beside the house, so that the lines show ----
                yield return RundHold(p, "floor", ready);
                if (!ready.Ok) yield break;
                var view = h.At(-9f, -12f, 9f);
                yield return FlyTo(p, new Vector3(view.x, high, view.z));
                yield return FlyTo(p, view);
                yield return LookAt(p, h.At(-1f, 2f, 1f));
                yield return SetHour(90f);
                yield return Shot("rund-house-day");
                yield return SetHour(270f);
                yield return Shot("rund-house-night");
                _rundDone = true;
            }
            finally { RestoreSky(sky); }
        }
    }
}
