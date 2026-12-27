// Roof tiles against a higher wall, s:roofsc: a porch on a two-storey house, a walk along the
// joint, the wall deleted and undone, the house moved and back, a fitted roof against a higher wall. And what s:roofs
// lacks: four players' hands at one roof, and a roof of four colours. Each point plants its own things and looks them up
// by key or by ids of its own. Pictures are rund-roofs-high-* and rund-roofs-four-*.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const float TileUpper = 4.25f;   // the upper floor's top over the ground floor's: the walls and the slab

        private static readonly Vector2Int[] TilePorch = TileCells("0,-1 1,-1 2,-1");
        private static readonly Vector2Int[] TileSideOf = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        private IEnumerator TileHighPoints(Vector3 p)
        {
            yield return TilePoint("c1 a porch on a two-storey house, before and after the press", TileHighPorch(p), 150f);
            yield return TilePoint("c2 along the joint at the wall", TileHighWalk(p), 120f);
            yield return TilePoint("c3 the wall deleted and undone", TileHighDeleted(p), 150f);
            yield return TilePoint("c4 the house moved and back", TileHighMoved(p), 150f);
            yield return TilePoint("c5 a fitted roof against a higher wall", TileHighFitted(p), 150f);
            yield return TilePoint("c6 four colours", TileColours(p), 90f);
            yield return TilePoint("c7 four hands at one roof", TileFourHands(p), 300f);
        }

        private static string TileWallId(Vector2Int c, Vector2Int side) => $"st-up-w{c.x}_{c.y}_{Array.IndexOf(TileSideOf, side)}";

        // An upper storey over these cells: floors, and walls round them but the one left out.
        private static void TileUpperLines(StringBuilder lines, Vector3 p, IList<Vector2Int> cells, string without)
        {
            foreach (var c in cells)
            {
                var middle = TileAt(p, c.x, c.y, TileUpper);
                RundFloorLine(lines, $"st-up-f{c.x}_{c.y}", middle, 0f, 0.25f);
                foreach (var d in TileSideOf)
                    if (!cells.Contains(c + d) && TileWallId(c, d) != without)
                        RundLine(lines, TileWallId(c, d), "wall", middle + new Vector3(2f * d.x, 0f, 2f * d.y), d.x != 0 ? 90f : 0f, 4f, 4f, 0.25f);
            }
        }

        /// <summary>A two-storey house of 3 x 2 cells with a porch floor in front, and these porch tiles.</summary>
        private static StringBuilder TileTall(Vector3 p, IEnumerable<Vector2Int> tiles, string without = null)
        {
            var lines = RundRoomLines(p, TileSix);
            foreach (var c in TilePorch) RundFloorLine(lines, $"st-porch-f{c.x}", TileAt(p, c.x, c.y));
            TileUpperLines(lines, p, TileSix, without);
            foreach (var c in tiles) TileLineRecord(lines, TileId(c), TileAt(p, c.x, c.y, TileWalls));
            return lines;
        }

        /// <summary>How many of the tiles lean on a wall on their +z side, drawn and solid alike.</summary>
        private int TileLeaning(IEnumerable<Vector2Int> cells, out string detail)
        {
            var sides = cells.Select(c => RundLive(TileId(c)) is ModWorldObject o ? ShapeBuilder.SolidOf(o.GameObject)?.Side[2] : null).ToList();
            detail = "+z sides: " + string.Join(" ", sides.Select(s => s == null ? "-" : s.ToString()).ToArray());
            return sides.Count(s => s == 'w');
        }

        private Dictionary<string, string> TileSolids() => TileObjects(TileRecords()).Where(o => !o.IsHeld)
            .ToDictionary(o => TilePlace(o.GameObject.transform.position), o => ShapeBuilder.SolidOf(o.GameObject)?.Text ?? "none");

        // ------------------------------------------------------------------ c1

        private IEnumerator TileHighPorch(Vector3 p)
        {
            var mock = TileMockCamera(p);
            var pl = Player(0);
            var ready = new Outcome();
            const string what = "rund roofs c1";
            var place = TileAt(p, 0f, -1f, TileWalls);
            var other = TilePorch.Skip(1).ToArray();
            yield return TilePlant(what + ", the whole porch", TileTall(p, TilePorch), ready);
            if (!ready.Ok) yield break;
            var whole = TileLooks();
            Check($"{what}: the three porch tiles lean on the upper storey's wall", TileLeaning(TilePorch, out string detail) == 3, detail);
            yield return TilePlant(what + ", two tiles of it", TileTall(p, other), ready);
            if (!ready.Ok) yield break;

            yield return TileInHand(mock.From, TileAim(place), what, ready);
            if (!ready.Ok) yield break;
            yield return TileSnaps(place, what, ready);
            if (!ready.Ok) yield break;
            yield return Wait(0.5f);
            var seen = TileLooks();
            seen[TilePlace(place)] = TilePrint(BuildMode.HeldBy(pl).GameObject);
            Check($"{what}: before the press the porch shows leaning on the wall", TileSame(whole, seen), TileDiff(whole, seen));
            yield return Shot("rund-roofs-high-before");
            var added = new List<string>();
            yield return TilePress(added);
            yield return TilePutAway();
            Check($"{what}: the press puts the tile", added.Count == 1, $"{added.Count} new, '{RundTitle(pl)}'");
            Check($"{what}: after the press the porch is as it showed", TileSame(seen, TileLooks()), TileDiff(seen, TileLooks()));
            // The same camera as before the press.
            yield return TilePicture("rund-roofs-high-after", mock.From, mock.At);
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c2

        private IEnumerator TileHighWalk(Vector3 p)
        {
            var ready = new Outcome();
            yield return TilePlant("rund roofs c2", TileTall(p, TilePorch), ready);
            if (!ready.Ok) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();   // the stick is the character's
            yield return Wait(1f);
            var tiles = TileObjects(TileRecords());
            Check("rund roofs c2: the porch stands", tiles.Count == TilePorch.Length, $"{tiles.Count} of {TilePorch.Length}");
            // 0.6 m in front of the upper wall, from one end of the porch to the other.
            var left = TileAt(p, -0.1f, -0.65f, TileWalls);
            var right = TileAt(p, 2.1f, -0.65f, TileWalls);
            yield return TileWalk(tiles, left, right, p, "rund roofs c2, along the joint");
            yield return TileWalk(tiles, right, left, p, "rund roofs c2, back along the joint");
            yield return StandUp(LocalPc(), OnGround(_field), _field + Vector3.forward);
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c3

        private IEnumerator TileHighDeleted(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            const string what = "rund roofs c3";
            var front = TileWallId(new Vector2Int(1, 0), new Vector2Int(0, -1));
            var far = new[] { new Vector2Int(0, 3) };   // a tile of its own behind the house
            var tiles = TilePorch.Concat(far).ToArray();
            yield return TilePlant(what + ", without that wall", TileTall(p, tiles, front), ready);
            if (!ready.Ok) yield break;
            var without = TileLooks();
            var withoutSolids = TileSolids();
            yield return TilePlant(what, TileTall(p, tiles), ready);
            if (!ready.Ok) yield break;
            var full = TileLooks();
            var fullSolids = TileSolids();
            Check($"{what}: the wall changes what is beside it", !TileSame(without, full), TileDiff(without, full));

            yield return RundFly(pl, what, ready);
            if (!ready.Ok) yield break;
            var wall = RundLive(front);
            if (wall == null) { _tileWhy = "the wall isn't there"; yield break; }
            // Over the porch roof, which reaches 3 m up the wall.
            yield return RundCamera(pl, TileAt(p, 1f, -3f, 10.5f), new Vector3(TileAt(p, 1f, 0f).x, p.y + 7.7f, p.z - 2f), what);
            yield return Tap(pl, ModFlyButton.Extra1);
            yield return RunaWait(() => KitProbe.Window(pl) != null, 5f, "the wall's window");
            yield return Wait(0.5f);
            if (!RundPressRow(pl, "Delete", what)) { _tileWhy = "no Delete row"; yield break; }
            yield return Wait(2f);
            KitProbe.Window(pl)?.Close();
            Check($"{what}: the upper wall over the middle tile is deleted", RunaItem(front) == null, $"'{RundTitle(pl)}'");
            Check($"{what}: the tiles beside it are drawn as without it, the others as before", TileSame(without, TileLooks()), TileDiff(without, TileLooks()));
            Check($"{what}: and solid so", TileSame(withoutSolids, TileSolids()), TileDiff(withoutSolids, TileSolids()));
            yield return Shot("rund-roofs-high-wall-gone");
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            Check($"{what}: undone, the wall is back", RunaItem(front) != null);
            Check($"{what}: and the tiles lean on it again, drawn and solid", TileSame(full, TileLooks()) && TileSame(fullSolids, TileSolids()),
                TileDiff(full, TileLooks()));
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c4

        private IEnumerator TileHighMoved(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            yield return RundFly(pl, "rund roofs c4", ready);
            if (!ready.Ok) yield break;
            yield return TilePlant("rund roofs c4", TileTall(p, TilePorch), ready);
            if (!ready.Ok) yield break;
            var ids = RunaRecords().Select(r => r.Id).ToList();
            var anchor = TileId(TilePorch[0]);
            var looks = TileLooksFrom(anchor);
            var start = RundLive(anchor).GameObject.transform.position;
            var middle = TileAt(p, 1f, 0.5f);
            var wall = TileWallId(new Vector2Int(0, 1), new Vector2Int(0, 1));   // an upper one at the back
            int n = 0;
            foreach (var to in new[] { middle + new Vector3(0f, 0f, 8f), middle })
            {
                string what = n++ == 0 ? "rund roofs c4, moved" : "rund roofs c4, moved back";
                var held = new Outcome();
                yield return RundTakeBuilding(pl, wall, middle, p.y + 18f, ids.Count, what, held);
                if (!held.Ok) { _tileWhy = what + ": the house isn't in the hand"; yield break; }
                yield return RundAimBuilding(pl, to);
                yield return Tap(pl, ModFlyButton.Use);
                yield return Wait(3f);
                var a = RundLive(anchor);
                float way = a == null ? 0f : Vector3.Distance(a.GameObject.transform.position, start);
                Check($"{what}: the house is put down {(n == 1 ? "elsewhere" : "near where it was")}", BuildMode.SessionOf(pl)?.Building.Move == null
                    && (n == 1 ? way > 4f : way < 4f), $"{way:F1} m from where it was, '{RundTitle(pl)}'");
                var now = TileLooksFrom(anchor);
                Check($"{what}: the same looks", TileSame(looks, now), TileDiff(looks, now));
                Check($"{what}: the porch still leans on the wall", TileLeaning(TilePorch, out string detail) == 3, detail);
            }
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c5

        // A fitted roof over the front 2 x 2 cells, and a two-storey part behind it.
        private static StringBuilder TileFittedHigh(Vector3 p, IEnumerable<Vector2Int> tiles = null)
        {
            var lines = RundRoomLines(p, TileCells("0,0 1,0 0,1 1,1 0,2 1,2"));
            TileUpperLines(lines, p, TileCells("0,2 1,2"), null);
            if (tiles == null) RundLine(lines, "st-fitted", "roof", TileAt(p, 0.5f, 0.5f, TileWalls), 0f, 8f, 3f, 8f);
            else foreach (var c in tiles) TileLineRecord(lines, TileId(c), TileAt(p, c.x, c.y, TileWalls), "yellow");   // the held one too takes the fitted roof's colour
            return lines;
        }

        private IEnumerator TileHighFitted(Vector3 p)
        {
            var mock = TileMockCamera(p);
            var pl = Player(0);
            var ready = new Outcome();
            const string what = "rund roofs c5";
            var place = TileAt(p, 0f, 0f, TileWalls);
            yield return TilePlant(what + ", as tiles", TileFittedHigh(p, TileFour), ready);
            if (!ready.Ok) yield break;
            var whole = TileLooks();
            var back = TileCells("0,1 1,1");
            Check($"{what}: the back tiles lean on the upper storey's wall", TileLeaning(back, out string detail) == 2, detail);
            yield return TilePlant(what, TileFittedHigh(p), ready);
            if (!ready.Ok) yield break;

            yield return TileInHand(mock.From, TileAim(place), what, ready);
            if (!ready.Ok) yield break;
            yield return TileSnaps(place, what, ready);
            if (!ready.Ok) yield break;
            yield return Wait(0.5f);
            var ghosts = TileGhosts();
            Check($"{what}: the fitted roof is hidden and 3 further tiles stand", !TileRoofShown(out string roof) && ghosts.Count == 3, $"{roof}, {ghosts.Count} ghosts");
            var seen = ghosts.ToDictionary(g => TilePlace(g.transform.position), g => TilePrint(g.gameObject));
            seen[TilePlace(place)] = TilePrint(BuildMode.HeldBy(pl).GameObject);
            Check($"{what}: before the press the roof shows as tiles that lean on the wall", TileSame(whole, seen), TileDiff(whole, seen));
            yield return Shot("rund-roofs-high-convert-before");
            var added = new List<string>();
            yield return TilePress(added);
            yield return TilePutAway();
            Check($"{what}: 4 tiles instead of the fitted roof", added.Count == 4 && RunaItem("st-fitted") == null, $"{added.Count} new, '{RundTitle(pl)}'");
            Check($"{what}: after the press the roof is as it showed", TileSame(seen, TileLooks()), TileDiff(seen, TileLooks()));
            yield return TilePicture("rund-roofs-high-convert-after", mock.From, mock.At);
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c6

        private static readonly string[] TileFourColours = { "red", "yellow", "blue", "green" };

        private static StringBuilder TileColoured(Vector3 p, IList<Vector2Int> cells, IList<string> colours)
        {
            var lines = RundRoomLines(p, TileFour);
            for (int i = 0; i < cells.Count; i++)
                TileLineRecord(lines, TileId(cells[i]), TileAt(p, cells[i].x, cells[i].y, TileWalls), i < colours.Count ? colours[i] : "red");
            return lines;
        }

        private IEnumerator TileColours(Vector3 p)
        {
            var ready = new Outcome();
            const string what = "rund roofs c6";
            yield return TilePlant(what + ", all red", TileColoured(p, TileFour, new string[0]), ready);
            if (!ready.Ok) yield break;
            var red = TileLooks();
            var shapes = TileSolids();
            yield return TilePlant(what, TileColoured(p, TileFour, TileFourColours), ready);
            if (!ready.Ok) yield break;
            var four = TileLooks();
            Check($"{what}: in four colours the four tiles are shaped as in one", TileSame(shapes, TileSolids()), TileDiff(shapes, TileSolids()));
            int other = four.Count(x => red.TryGetValue(x.Key, out var v) && v != x.Value);
            Check($"{what}: the three that aren't red are drawn another way, each its own", other == 3 && four.Values.Distinct().Count() == 4,
                $"{other} differ from the red roof, {four.Values.Distinct().Count()} different drawings");
            var mock = TileMockCamera(p);
            yield return TilePicture("rund-roofs-four-colours", mock.From, mock.At);
            _tileDone = true;
        }

        // ------------------------------------------------------------------ c7

        private IEnumerator TileFourHands(Vector3 p)
        {
            var ready = new Outcome();
            const string what = "rund roofs c7";
            // Two places on each side of a 2 x 2 roof of four colours, and where each player's camera sees theirs from.
            var cells = TileCells("2,0 2,1 -1,0 -1,1");
            var from = cells.Select(c => TileAt(p, c.x, c.y) + new Vector3(c.x > 0 ? 7f : -7f, 10f, c.y == 0 ? -6f : 6f)).ToArray();
            var all = TileFour.Concat(cells).ToArray();
            yield return TilePlant(what + ", all eight", TileColoured(p, all, TileFourColours), ready);
            if (!ready.Ok) yield break;
            var whole = TileLooks();
            yield return TilePlant(what + ", four of them", TileColoured(p, TileFour, TileFourColours), ready);
            if (!ready.Ok) yield break;
            var solids = TileSolids();

            for (int i = 1; i < 4; i++)
            {
                var joined = new Outcome();
                yield return JoinLocalPlayer(joined);
                if (!joined.Ok) { _tileWhy = $"player {i + 1} didn't join"; yield break; }
                yield return Wait(4f);
                var spot = OnGround(p + new Vector3(-10f, 0f, -3f - 2f * i));
                yield return StandUp(LastJoined, spot, spot + Vector3.forward);
            }
            yield return Wait(2f);
            var seen = TileLooks();
            for (int i = 0; i < 4; i++)
            {
                var pl = Player(i);
                var place = TileAt(p, cells[i].x, cells[i].y, TileWalls);
                string who = $"{what}, player {i + 1}";
                yield return RundHold(pl, TileKey, ready);
                if (!ready.Ok) { _tileWhy = who + " has no tile"; yield break; }
                yield return TileCamera(pl, i == 0 ? LocalPc() : JoinedPlayers[i - 1], from[i], TileAim(place), who, ready);
                var held = BuildMode.HeldBy(pl);
                bool there = held != null && Vector3.Distance(held.GameObject.transform.position, place) < 0.05f;
                Check($"{who}: the tile in the hand stands in that place", there,
                    held == null ? "nothing held" : $"{Vector3.Distance(held.GameObject.transform.position, place):F3} m off, '{RundTitle(pl)}'");
                if (!there) { _tileWhy = who + ": not snapped"; yield break; }
            }
            yield return Wait(1f);
            seen = TileLooks();
            for (int i = 0; i < 4; i++)
                if (BuildMode.HeldBy(Player(i)) is ModWorldObject h) seen[TilePlace(h.GameObject.transform.position)] = TilePrint(h.GameObject);
            TileOnce($"{what}: four hands at one roof, every place is drawn once", 4, false);
            Check($"{what}: the eight show as the finished roof", TileSame(whole, seen), TileDiff(whole, seen));
            Check($"{what}: no collider changes while they are in the hands", TileSame(solids, TileSolids()), TileDiff(solids, TileSolids()));
            yield return Shot("rund-roofs-four-hands");

            for (int i = 0; i < 4; i++)
            {
                var pl = Player(i);
                var before = RunaIds();
                yield return PressHold(pl, ModFlyButton.Use, 0.1f);
                yield return RunaWait(() => RunaIds().Count > before.Count, 8f, $"player {i + 1}'s tile");
                yield return Wait(1f);
                Check($"{what}, player {i + 1}: the press puts one tile", RunaIds().Count == before.Count + 1, $"{RunaIds().Count - before.Count} new, '{RundTitle(pl)}'");
                if (BuildMode.HeldBy(pl) != null) yield return Tap(pl, ModFlyButton.Back);
                yield return Wait(0.5f);
            }
            yield return Wait(1f);
            Check($"{what}: after the four presses the roof is as it showed", TileSame(whole, TileLooks()), TileDiff(whole, TileLooks()));
            yield return DropJoinedPlayers();
            _tileDone = true;
        }
    }
}
