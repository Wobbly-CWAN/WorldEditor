// Run D, the toothed walls and the guide lines, part of s:walls: mixed rows and a corner, a row
// saved before the teeth fitted, and the guide lines for every kind, after the wheel and for two and four players. The
// pictures (rund-walls-*) are to be judged by eye; what a number can say is checked here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string BrickPlain = "f5dda11dcdc220a4581375163cc7d219", BrickDoor = "7f17aa3249e085844ac6f5fa2bd0f099",
            BrickWindow = "865427504a3d0954787b70eeee97d3fd", BrickCorner = "4ebba3ba2bd973141a71bbdd9c81b613";
        private const string YellowPlain = "f6103d1d4f417a449b7b44a5cc643b73", YellowDoor = "4c32ddf5ec3a6364386173d28909ea17",
            YellowWindow = "c0349ccf9daab4146ae9c8edb63abeda";
        private const string YellowFrame = "893e0887883a6b246b7d93dc03b281eb";
        private const string GuideFence = "454fec5f90ffc20449c29616e58545ac", GuideLongFence = "bdde994d5a33a8c4e81bc2d2928dbc14";
        private const string GuideDoor = "3882e005b118e6347a123ef5c487575a";

        // The ends of a place in line: of a corner its two, else its two along the width.
        private static Vector3[] SlotEnds(Slot s, string key)
        {
            var turn = Quaternion.Euler(0f, (float)s.Yaw, 0f);
            var at = RundPoint(s.Pos);
            if (Pieces.Find(key)?.Role == 'C')
                return Pieces.Corner.Select(e => at + turn * new Vector3((float)e[0], 0f, (float)e[1])).ToArray();
            var half = turn * new Vector3(s.Size[0] / 2f, 0f, 0f);
            return new[] { at - half, at + half };
        }

        // The places in line that start at a point.
        private List<Slot> LinesAt(string key, Vector3 point) => RundMap().For(key)
            .Where(s => s.Kind == SlotKind.Line && SlotEnds(s, key).Any(e => Flat2(e, point) < 0.05f)).ToList();

        // Of them the one that goes on furthest from `from`: straight on.
        private Slot LineOn(string key, Vector3 point, Vector3 from) =>
            LinesAt(key, point).OrderByDescending(s => Flat2(RundPoint(s.Pos), from)).FirstOrDefault();

        private IEnumerator TeethPicture(ModPlayer p, List<string> made, string name)
        {
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.7f);
            var places = made.Select(id => PieceAt(RunaItem(id)).At).ToList();
            var middle = places.Aggregate(Vector3.zero, (a, b) => a + b) / places.Count + Vector3.up * 1.7f;
            yield return WallView(p, middle, middle + new Vector3(3f, 3f, -12f));
            yield return Shot("rund-walls-" + name);
            for (int j = 0; j + 1 < made.Count; j++)
            {
                var joint = (places[j] + places[j + 1]) / 2f + Vector3.up * 1.7f;
                yield return WallView(p, joint, joint + new Vector3(1.2f, 1f, -3.4f));
                yield return Shot($"rund-walls-{name}-joint-{j + 1}");
                var a = RundLive(made[j]);
                var b = RundLive(made[j + 1]);
                if (a != null && b != null)
                    Info($"[rund] walls: {name} joint {j + 1}, box to box {Box(b.GameObject).min.x - Box(a.GameObject).max.x:F3} m");
            }
        }

        private IEnumerator TeethRows()
        {
            var p = Player(0);
            foreach (var (name, keys) in new[]
                     {
                         ("mixed-brick", new[] { BrickPlain, BrickDoor, BrickWindow, BrickPlain }),
                         ("mixed-yellow", new[] { YellowPlain, YellowDoor, YellowWindow, YellowPlain }),
                     })
            {
                var flying = new Outcome();
                yield return RundFly(p, "rund walls, " + name, flying);
                if (!flying.Ok) yield break;
                var first = RundBare(_field + new Vector3(-6f, 0f, -10f));
                var records = new StringBuilder();
                PieceLine(records, "teeth-" + name, Pieces.Find(keys[0]), first);
                var ready = new Outcome();
                yield return RundPlant("rund walls, " + name, records, ready);
                if (!ready.Ok) yield break;
                var made = new List<string> { "teeth-" + name };
                var at = first;
                for (int i = 1; i < keys.Length; i++)
                {
                    float before = (float)Pieces.Find(keys[i - 1]).Pitch, own = (float)Pieces.Find(keys[i]).Pitch;
                    var slot = LineOn(keys[i], at + Vector3.right * (before / 2f), at);
                    Check($"rund walls, {name}: there's a place straight on for number {i + 1}", slot != null
                        && Flat2(RundPoint(slot.Pos), at + Vector3.right * ((before + own) / 2f)) < 0.05f);
                    if (slot == null) break;
                    int had = made.Count;
                    yield return PieceInto(p, keys[i], slot, made, $"rund walls, {name} {i + 1}");
                    if (made.Count == had) break;
                    at = PieceAt(RunaItem(made[had])).At;
                }
                yield return TeethPicture(p, made, name);
            }

            // A wall, a corner at its end and a wall at the corner's other end.
            var start = RundBare(_field + new Vector3(-6f, 0f, -10f));
            var lines = new StringBuilder();
            PieceLine(lines, "teeth-corner-wall", Pieces.Find(BrickPlain), start);
            var planted = new Outcome();
            yield return RundPlant("rund walls, the corner piece", lines, planted);
            if (!planted.Ok) yield break;
            var end = start + Vector3.right * (float)(Pieces.Find(BrickPlain).Pitch / 2);
            var corner = LinesAt(BrickCorner, end).OrderBy(s => s.Extra)
                .ThenByDescending(s => SlotEnds(s, BrickCorner).Max(e => e.z)).FirstOrDefault();
            Check("rund walls: the corner piece has a place at the wall's end", corner != null);
            if (corner == null) yield break;
            var built = new List<string> { "teeth-corner-wall" };
            yield return PieceInto(p, BrickCorner, corner, built, "rund walls, the corner piece");
            if (built.Count < 2) yield break;
            var other = SlotEnds(corner, BrickCorner).OrderByDescending(e => Flat2(e, end)).First();
            var next = LineOn(BrickPlain, other, RundPoint(corner.Pos));
            Check("rund walls: a wall goes on at the corner's other end", next != null);
            if (next == null) yield break;
            yield return PieceInto(p, BrickPlain, next, built, "rund walls, the wall after the corner");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.7f);
            var look = end + Vector3.up * 1.7f;
            yield return WallView(p, look, look + new Vector3(-5f, 5f, -7f));
            yield return Shot("rund-walls-corner-piece");
            yield return WallView(p, look, look + new Vector3(3f, 3f, 7f));
            yield return Shot("rund-walls-corner-piece-inside");
        }

        // Three plain walls 4.51 apart, as they could be saved before the teeth fitted.
        private IEnumerator TeethOldRow()
        {
            var p = Player(0);
            var flying = new Outcome();
            yield return RundFly(p, "rund walls, an old row", flying);
            if (!flying.Ok) yield break;
            var wall = Pieces.Find(BrickPlain);
            var first = RundBare(_field + new Vector3(-6f, 0f, -10f));
            var records = new StringBuilder();
            for (int i = 0; i < 3; i++) PieceLine(records, "old-row-" + i, wall, first + Vector3.right * (4.51f * i));
            var ready = new Outcome();
            yield return RundPlant("rund walls, an old row", records, ready);
            if (!ready.Ok) yield break;
            var were = Enumerable.Range(0, 3).Select(i => RundPoint(RunaItem("old-row-" + i).Pos)).ToArray();
            var last = first + Vector3.right * 9.02f;
            var slot = LineOn(BrickPlain, last + Vector3.right * (float)(wall.Pitch / 2), last);
            Check("rund walls, an old row: a place goes on from its end", slot != null
                && Flat2(RundPoint(slot.Pos), last + Vector3.right * (float)wall.Pitch) < 0.05f);
            if (slot == null) yield break;
            var made = new List<string> { "old-row-0", "old-row-1", "old-row-2" };
            yield return PieceInto(p, BrickPlain, slot, made, "rund walls, a new wall after the old row");
            Check("rund walls, an old row: its walls haven't moved",
                Enumerable.Range(0, 3).All(i => Vector3.Distance(RundPoint(RunaItem("old-row-" + i).Pos), were[i]) < 0.001f));
            yield return TeethPicture(p, made, "oldrow");
        }

        // ------------------------------------------------------------------ the guide lines

        private Harmony GuideWatch()
        {
            var harmony = new Harmony("cwan.buildmodeselftest.rundguides");
            harmony.Patch(AccessTools.Method(typeof(SlotLines), "Draw"), new HarmonyMethod(typeof(SelfTest), nameof(RundSawLines)));
            harmony.Patch(AccessTools.Method(typeof(SlotLines), "DrawHints"), new HarmonyMethod(typeof(SelfTest), nameof(RundSawHints)));
            return harmony;
        }

        // alone: the chosen place may be the only one left (a door's, a roof's), and it has no lines of its own. Then nothing
        // drawn is right as long as the hand shows that place.
        private IEnumerator GuideShot(ModPlayer p, string name, bool alone = false)
        {
            yield return Wait(1f);
            var d = RundLinesOf(p.LocalIndex);
            int strokes = d.Hints.Count, outlines = d.Slots.Count;
            Check($"rund walls, guides, {name}: at most 4 places drawn", strokes + outlines <= 4 && (strokes + outlines > 0 || alone && RundOutline(p) != "none"),
                $"{strokes} strokes, {outlines} outlines, outline {RundOutline(p)}, '{RundTitle(p)}'");
            Info($"[rund] walls: guides {name}, player {p.LocalIndex + 1}: {strokes} strokes, {outlines} outlines");
            yield return Shot("rund-walls-guide-" + name);
        }

        // The hand's part, seen from the south and above at a point.
        private IEnumerator GuideLook(ModPlayer p, string key, Vector3 aim, Vector3 back, Outcome result)
        {
            yield return RundHold(p, key, result);
            if (!result.Ok) yield break;
            yield return WallView(p, aim, aim + back);
        }

        private static Vector3 AimOf(Slot s) => new Vector3((float)s.Aims[0][0], (float)s.Aims[0][1], (float)s.Aims[0][2]);

        // A row of three planted fences along x, and its end toward +x.
        private IEnumerator GuideRow(string key, Vector3 at, Outcome result)
        {
            var records = new StringBuilder();
            var fence = Pieces.Find(key);
            for (int i = -1; i <= 1; i++) PieceLine(records, "guide-" + (i + 1), fence, at + Vector3.right * (float)(fence.Pitch * i));
            yield return RundPlant("rund walls, guides, a row", records, result);
        }

        private IEnumerator GuideLines()
        {
            var p = Player(0);
            var flying = new Outcome();
            yield return RundFly(p, "rund walls, guides", flying);
            if (!flying.Ok) yield break;
            var harmony = GuideWatch();
            var c = RundBare(_field + new Vector3(0f, 0f, -20f));
            var back = new Vector3(3f, 7f, -10f);
            var ready = new Outcome();
            float half = (float)Pieces.Find(GuideFence).Pitch / 2f;

            yield return GuideRow(GuideFence, c, ready);
            if (!ready.Ok) { harmony.UnpatchSelf(); yield break; }
            var end = c + Vector3.right * (3f * half);
            int ways = LinesAt(GuideFence, end).Count;
            Check("rund walls, guides: five ways lead on from a free end", ways == 5, $"{ways}");
            var straight = LineOn(GuideFence, end, c);
            if (straight != null)
            {
                yield return GuideLook(p, GuideFence, AimOf(straight), back, ready);
                if (ready.Ok)
                {
                    yield return GuideShot(p, "end");
                    int snow = SnowWeather();
                    if (snow >= 0)
                    {
                        SetWeather(snow);
                        yield return Wait(8f);
                        yield return GuideShot(p, "end-snow");
                        SetWeather(FindWeathers("rund").Clear);
                        yield return Wait(3f);
                    }
                    else Info("[rund] walls: no snow weather; the island's own snow is what the day picture shows");
                    // The wheel, four clicks at the same end.
                    for (int click = 1; click <= 4; click++)
                    {
                        yield return Tap(p, ModFlyButton.TurnRight);
                        yield return GuideShot(p, "wheel-" + click);
                    }
                }
                // Nothing in reach: the four nearest.
                var away = c + new Vector3(0f, 0.2f, -6f);
                yield return GuideLook(p, GuideFence, away, back, ready);
                if (ready.Ok) yield return GuideShot(p, "none-chosen");
                var joint = c + Vector3.right * half;
                var side = LinesAt(GuideFence, joint).OrderByDescending(s => s.Pos[2]).FirstOrDefault();
                if (side != null)
                {
                    yield return GuideLook(p, GuideFence, AimOf(side), back, ready);
                    if (ready.Ok) yield return GuideShot(p, "middle");
                }
            }

            yield return GuideRow(GuideLongFence, c, ready);
            var longEnd = c + Vector3.right * (float)(1.5 * Pieces.Find(GuideLongFence).Pitch);
            var on = ready.Ok ? LineOn(GuideLongFence, longEnd, c) : null;
            if (on != null)
            {
                yield return SetHour(LampNight);
                yield return GuideLook(p, GuideLongFence, AimOf(on), back, ready);
                if (ready.Ok) yield return GuideShot(p, "night");
                yield return SetHour(LampDay);
            }

            // Where the ground falls the most near by.
            Vector3 top = c, way = Vector3.right;
            float most = 0f;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    foreach (var along in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        var from = RundBare(_field + new Vector3(x * 8f, 0f, z * 8f));
                        float fall = from.y - RundBare(from + along * 10f).y;
                        if (fall > most && fall < 8f) (most, top, way) = (fall, from, along);
                    }
            Info($"[rund] walls: the guides' slope falls {most:F1} m over 10 m");
            var lines = new StringBuilder();
            PieceLine(lines, "guide-slope", Pieces.Find(GuideFence), top + Vector3.down * 0.05f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - 90f);
            yield return RundPlant("rund walls, guides, the slope", lines, ready);
            var down = ready.Ok ? LineOn(GuideFence, top + way * half + Vector3.down * 0.05f, top) : null;
            if (down != null)
            {
                yield return GuideLook(p, GuideFence, AimOf(down), new Vector3(way.z, 0f, -way.x) * 10f + Vector3.up * 6f, ready);
                if (ready.Ok) yield return GuideShot(p, "slope");
            }

            yield return GuideHouses(p);
            harmony.UnpatchSelf();
        }

        // On floors and round them: a wall on an edge, a door, a floor beside a floor, a roof.
        private IEnumerator GuideHouses(ModPlayer p)
        {
            var c = RundBare(_field + new Vector3(0f, 0f, -20f)) + Vector3.up * 0.3f;
            var back = new Vector3(3f, 9f, -10f);
            var ready = new Outcome();
            var records = new StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(records, "guide-floor-" + i, c + new Vector3(i % 2 * 4f - 2f, 0f, i / 2 * 4f - 2f));
            yield return RundPlant("rund walls, guides, floors", records, ready);
            if (!ready.Ok) yield break;
            var edge = RundMap().For("wall").FirstOrDefault(s => s.Kind == SlotKind.Edge && s.Taken == null
                && Flat2(RundPoint(s.Pos), c + new Vector3(-2f, 0f, -4f)) < 0.2f);
            if (edge != null)
            {
                yield return GuideLook(p, "wall", AimOf(edge), back, ready);
                if (ready.Ok) yield return GuideShot(p, "edge");
            }
            var beside = RundMap().For("floor").FirstOrDefault(s => s.Kind == SlotKind.Foundation && s.Taken == null && s.Pos[0] > c.x + 2f);
            if (beside != null)
            {
                yield return GuideLook(p, "floor", AimOf(beside), back, ready);
                if (ready.Ok) yield return GuideShot(p, "floor");
            }

            records = new StringBuilder();
            for (int i = 0; i < 3; i++) RundLine(records, "guide-wall-" + i, "wall", c + new Vector3(4f * i - 4f, 0f, 0f), 0f, 4f, 4f, 0.25f);
            yield return RundPlant("rund walls, guides, walls for a door", records, ready);
            var door = !ready.Ok ? null : RundMap().For(GuideDoor).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == "guide-wall-1");
            if (door != null)
            {
                yield return GuideLook(p, GuideDoor, AimOf(door), new Vector3(2f, 4f, -9f), ready);
                if (ready.Ok) yield return GuideShot(p, "door-front", true);
                yield return GuideLook(p, GuideDoor, AimOf(door), new Vector3(2f, 4f, 9f), ready);
                if (ready.Ok) yield return GuideShot(p, "door-behind", true);
            }

            records = new StringBuilder();
            for (int house = 0; house < 3; house++)
            {
                var at = c + new Vector3(8f * house - 8f, 0f, 0f);
                RundFloorLine(records, "guide-house-" + house, at);
                var sides = new[] { (0f, 2f, 0f), (2f, 0f, 90f), (0f, -2f, 180f), (-2f, 0f, 270f) };
                for (int i = 0; i < 4; i++)
                    RundLine(records, $"guide-house-{house}-{i}", "wall", at + new Vector3(sides[i].Item1, 0f, sides[i].Item2), sides[i].Item3, 4f, 4f, 0.25f);
            }
            yield return RundPlant("rund walls, guides, houses", records, ready);
            var roof = !ready.Ok ? null : RundMap().For("roof").OrderBy(s => Flat2(RundPoint(s.Pos), c)).FirstOrDefault();
            if (roof != null)
            {
                yield return GuideLook(p, "roof", AimOf(roof), new Vector3(3f, 7f, -14f), ready);
                if (ready.Ok) yield return GuideShot(p, "roof", true);
            }
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.7f);
        }

        private static int SnowWeather()
        {
            if (!UnitySingleton<WeatherSystem>.InstanceExists) return -1;
            var all = UnitySingleton<WeatherSystem>.Instance.GetAllWeatherData();
            for (int i = 0; i < all.Length; i++)
                if (all[i]?.data != null && all[i].data.name.IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0) return i;
            return -1;
        }

        // Two players, then four, each with a fence at their own row's end; the others are pad players.
        private IEnumerator GuidePlayers()
        {
            var centre = RundBare(_field + new Vector3(0f, 0f, -5f));
            var records = new StringBuilder();
            var fence = Pieces.Find(GuideFence);
            var middles = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                middles[i] = RundBare(_field + new Vector3(12f * i - 18f, 0f, -25f));
                PieceLine(records, "guide-player-" + i, fence, middles[i]);
            }
            var ready = new Outcome();
            yield return RundPlant("rund walls, guides, players", records, ready);
            if (!ready.Ok) yield break;
            var harmony = GuideWatch();
            var players = new List<ModPlayer>();
            foreach (int count in new[] { 2, 4 })
            {
                yield return RunbPlayers(count, centre, players);
                Check($"rund walls, guides: {count} players, all flying", players.Count == count && players.All(Flying), $"{players.Count}");
                if (players.Count < count) break;
                for (int i = 0; i < count; i++)
                {
                    var slot = LineOn(GuideFence, middles[i] + Vector3.right * (float)(fence.Pitch / 2), middles[i]);
                    if (slot == null) continue;
                    yield return GuideLook(players[i], GuideFence, AimOf(slot), new Vector3(3f, 7f, -10f), ready);
                }
                yield return Wait(1.5f);
                for (int i = 0; i < count; i++)
                {
                    var d = RundLinesOf(players[i].LocalIndex);
                    Check($"rund walls, guides, {count} players: player {i + 1} has at most 4 places drawn",
                        d.Hints.Count > 0 && d.Hints.Count + d.Slots.Count <= 4, $"{d.Hints.Count} strokes, {d.Slots.Count} outlines");
                    Info($"[rund] walls: guides for {count}, player {i + 1}: {d.Hints.Count} strokes");
                }
                yield return Shot($"rund-walls-guide-{count}-players");
            }
            harmony.UnpatchSelf();
            while (LocalPcs().Count > 1)
            {
                var left = new Outcome();
                yield return DropLocalPlayer(left);
                if (!left.Ok) break;
                yield return Wait(2f);
            }
        }
    }
}
