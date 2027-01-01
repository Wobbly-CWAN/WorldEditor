// s:near, version 0.2.0: which place a view means. The first one it goes through, nothing through a wall, and what's in the
// hand hides nothing from itself.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private bool _nearBlind;

        private IEnumerator RundNearSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("near", at);
            if (!at.Ok) yield break;
            _nearBlind = false;
            if (RunDWords.OnlyNearCost(Words))
            {
                yield return Guard("near 8: choosing a slot at 1000 parts", NearCost(Player(0)), 400f);
                yield return EndCamera();
                _rundDone = true;
                yield break;
            }
            var ground = RundBare(_field + new Vector3(-8f, 0f, 14f));
            var top = ground + Vector3.up * 0.25f;

            var bare = new StringBuilder();
            NearFloors(bare, top);
            var ready = new Outcome();
            yield return RundPlant("near, a bare floor", bare, ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            yield return Guard("near 1: the thing in the hand hides nothing", NearSees(p, top), 120f);
            // Else nothing behind it can be picked, and what follows says nothing.
            if (!_nearBlind)
            {
                yield return Guard("near 2: a bare floor", NearBare(p, top, "near, a bare floor"), 200f);
                yield return Guard("near 3: open ground", NearOpen(p, top), 60f);
                yield return Guard("near 4: a second player with a pad", NearSecond(top), 260f);
                yield return Guard("near 5: a walled house", NearWalled(p, top), 160f);
                yield return Guard("near 6: upstairs, stairs and a ramp", NearRooms(p, top), 240f);
            }
            yield return Guard("near 7: Ctrl + wheel and the height", NearHeights(p, top), 200f);
            yield return Guard("near 8: choosing a slot at 1000 parts", NearCost(p), 400f);
            yield return EndCamera();
            _rundDone = !_nearBlind;
        }

        // Two by two floors, the first one's middle at `top`: the house spans -2 to 6 both ways from there.
        private static void NearFloors(StringBuilder to, Vector3 top)
        {
            foreach (var (x, z) in new[] { (0, 0), (4, 0), (0, 4), (4, 4) }) RundFloorLine(to, $"near-floor-{x}-{z}", top + new Vector3(x, 0f, z));
        }

        // Walls on the eight outer edges; the one at the first cell's near edge is "near-wall", or a doorway.
        private static void NearWalls(StringBuilder to, Vector3 top, string near)
        {
            RundLine(to, near == "wall" ? "near-wall" : "near-door", near, top + new Vector3(0f, 0f, -2f), 180f, 4f, 4f, 0.25f);
            int n = 0;
            foreach (var (x, z, yaw) in new[] { (4f, -2f, 180f), (0f, 6f, 0f), (4f, 6f, 0f), (-2f, 0f, 270f), (-2f, 4f, 270f), (6f, 0f, 90f), (6f, 4f, 90f) })
                RundLine(to, "near-wall-" + n++, "wall", top + new Vector3(x, 0f, z), yaw, 4f, 4f, 0.25f);
        }

        /// <summary>The place the hand is at, as its own state has it; null: none.</summary>
        private static Slot NearChosen(ModPlayer p) => BuildMode.SessionOf(p)?.Slots.LinesFor;

        private static string RundPlace(Slot s) => s == null ? "no place"
            : $"{s.Kind} {RundPoint(s.Pos):F2} yaw {s.Yaw:F0}{(s.Taken == null ? "" : " taking " + s.Taken)}{(s.Why == null ? "" : " refused")}";

        private static bool NearIs(Slot s, SlotKind kind, Vector3 pos) => s != null && s.Kind == kind && Vector3.Distance(RundPoint(s.Pos), pos) < 0.1f;

        private void NearCheck(ModPlayer p, string what, bool right) =>
            Check(what, right, $"{RundPlace(NearChosen(p))}, '{RundTitle(p)}', outline {RundOutline(p)}");

        // Sixty frames of what the view hits while a wall is held in its place: never the wall or the lines themselves.
        private IEnumerator NearSees(ModPlayer p, Vector3 top)
        {
            var ready = new Outcome();
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) { _nearBlind = true; yield break; }
            var views = new[]
            {
                // Level through the held wall, with nothing behind it; and down through it from inside the house.
                (Name: "level", From: top + new Vector3(0f, 2f, -10f), Aim: top + new Vector3(0f, 2f, -2f)),
                (Name: "from above and behind", From: top + new Vector3(0f, 8f, 4f), Aim: top + new Vector3(0f, 0.6f, -2f)),
            };
            foreach (var view in views)
            {
                yield return RundCamera(p, view.From, view.Aim, "near, " + view.Name);
                yield return Wait(0.5f);
                var chosen = NearChosen(p);
                float to = Vector3.Distance(view.From, view.Aim), least = float.MaxValue;
                for (int i = 0; i < 60; i++)
                {
                    var session = BuildMode.SessionOf(p);
                    if (session != null) least = Mathf.Min(least, (float)System.Math.Min(session.Slots.Seen.Far, 1000.0));
                    yield return null;
                }
                bool clear = chosen != null && least > to + 0.5f;
                Check($"near, {view.Name}: what's in the hand is not what the view hits", clear,
                    $"nearest hit {least:F2} m over 60 frames, the place at {to:F2} m, {RundPlace(chosen)}");
                if (!clear) _nearBlind = true;
            }
        }

        private IEnumerator NearBare(ModPlayer p, Vector3 top, string what)
        {
            var ready = new Outcome();
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            var near = top + new Vector3(0f, 0f, -2f);
            var from = top + new Vector3(0f, 1.7f, -10f);
            foreach (float high in new[] { 0.5f, 2f, 3.5f })
            {
                yield return RundCamera(p, from, near + Vector3.up * high, what);
                NearCheck(p, $"{what}: {high} m up the near edge is the near edge", NearIs(NearChosen(p), SlotKind.Edge, near));
            }
            yield return RundCamera(p, from, near + Vector3.up * 2f, what);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return Wait(0.5f);
            NearCheck(p, $"{what}: one notch goes to the edge behind", NearIs(NearChosen(p), SlotKind.Edge, top + new Vector3(0f, 0f, 2f)));
            foreach (var (name, x, z, outX, outZ) in new[] { ("south", 0f, -2f, 0f, -1f), ("east", 6f, 0f, 1f, 0f), ("north", 4f, 6f, 0f, 1f), ("west", -2f, 4f, -1f, 0f) })
            {
                var foot = top + new Vector3(x, 0f, z);
                yield return RundCamera(p, foot + new Vector3(outX * 6f, 8f, outZ * 6f), foot + Vector3.up * 0.05f, what);
                NearCheck(p, $"{what}: from above, the {name} edge by its foot", NearIs(NearChosen(p), SlotKind.Edge, foot));
            }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        // Three metres beside a floor with no walls: nothing is within the margin of a wall.
        private IEnumerator NearOpen(ModPlayer p, Vector3 top)
        {
            var ready = new Outcome();
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            var spot = RundBare(top + new Vector3(0f, 0f, -4f));
            // 6.4 m off: a thing in the hand is carried at most 8 m away.
            yield return RundCamera(p, spot + new Vector3(0f, 5f, -4f), spot, "near, open ground");
            var held = BuildMode.HeldBy(p);
            float away = held == null ? float.NaN : Flat2(held.GameObject.transform.position, spot);
            Check("near: open ground beside the floor, the wall stands loose where it's pointed at",
                NearChosen(p) == null && held != null && away < 1f,
                $"{RundPlace(NearChosen(p))}, '{RundTitle(p)}', outline {RundOutline(p)}, {away:F2} m from the spot on the ground");
            float yaw = held == null ? float.NaN : held.GameObject.transform.eulerAngles.y;
            KitProbe.FlyWheel(p, 1f, false, false);
            yield return Wait(0.7f);
            held = BuildMode.HeldBy(p);
            NearCheck(p, "near: a notch turns the loose wall and leaves it loose", NearChosen(p) == null && held != null
                && Mathf.Abs(Mathf.DeltaAngle(yaw, held.GameObject.transform.eulerAngles.y)) > 2f);
        }

        private IEnumerator NearSecond(Vector3 top)
        {
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("near, a second player: tried (they join)", false, "not tried"); yield break; }
            var two = Player(1);
            yield return Wait(4f);
            // Their character starts in town, and the camera is held within 80 m of it.
            yield return StandUp(LocalPcs()[1], OnGround(_field + new Vector3(3f, 0f, -6f)), top);
            var flying = new Outcome();
            yield return Begin(two, flying);
            if (!flying.Ok) yield break;
            KitProbe.ForcePad(true);
            yield return NearBare(two, top, "near, a second player");
            KitProbe.ForcePad(null);
            BuildMode.CameraOf(two)?.Stop();
        }

        private IEnumerator NearWalled(ModPlayer p, Vector3 top)
        {
            var house = new StringBuilder();
            NearFloors(house, top);
            NearWalls(house, top, "wall");
            var ready = new Outcome();
            yield return RundPlant("near, a walled house", house, ready);
            if (!ready.Ok) yield break;
            var near = top + new Vector3(0f, 0f, -2f);
            var from = top + new Vector3(0f, 1.7f, -10f);
            yield return RundHold(p, "wall.window", ready);
            if (!ready.Ok) yield break;
            foreach (float high in new[] { 0.7f, 3.5f })
            {
                yield return RundCamera(p, from, near + Vector3.up * high, "near, a window");
                NearCheck(p, $"near: a window {high} m up a wall swaps that wall", NearChosen(p)?.Taken == "near-wall" && RundOutline(p) == "yellow");
            }
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return RundCamera(p, from, near + Vector3.up * 2f, "near, the same wall");
            NearCheck(p, "near: the same wall there is red, the far side isn't taken instead",
                NearChosen(p)?.Taken == "near-wall" && NearChosen(p).Why == HouseMap.OneHere && RundOutline(p) == "red");
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return Wait(0.5f);
            NearCheck(p, "near: one notch from the red wall gives a free place",
                NearChosen(p) != null && NearChosen(p).Why == null && RundOutline(p) == "green");
            // Line places go out from a house's walls all round it: what a wall 3 m beside one gets is only written down.
            var spot = RundBare(top + new Vector3(0f, 0f, -5f));
            yield return RundCamera(p, spot + new Vector3(0f, 8f, -6f), spot, "near, beside the house");
            Info($"[rund] near: a wall held 3 m beside the walled house gets {RundPlace(NearChosen(p))}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        private IEnumerator NearRooms(ModPlayer p, Vector3 top)
        {
            var records = new StringBuilder();
            NearFloors(records, top);
            NearWalls(records, top, "wall.door");
            var up = top + Vector3.up * 4.25f;
            foreach (var (x, z) in new[] { (0, 0), (4, 0), (0, 4), (4, 4) })
                RundFloorLine(records, $"near-up-{x}-{z}", up + new Vector3(x, 0f, z), 0f, 0.25f);
            RundLine(records, "near-up-wall", "wall", up + new Vector3(0f, 0f, -2f), 180f, 4f, 4f, 0.25f);
            // Two cells on their own, for stairs: no floor over them.
            var two = top + new Vector3(20f, 0f, 0f);
            RundFloorLine(records, "near-pair-a", two);
            RundFloorLine(records, "near-pair-b", two + new Vector3(4f, 0f, 0f));
            var ready = new Outcome();
            yield return RundPlant("near, two storeys", records, ready);
            if (!ready.Ok) yield break;

            var door = Pieces.Find("3882e005b118e6347a123ef5c487575a");   // the House Front Door
            yield return RundHold(p, door.Key, ready);
            if (ready.Ok)
            {
                var middle = up + new Vector3(0f, 1.6f, -2f);
                yield return RundCamera(p, middle + new Vector3(0f, 0f, -8f), middle, "near, the door upstairs");
                NearCheck(p, "near: a door goes into the wall upstairs", NearChosen(p)?.Kind == SlotKind.Door && NearChosen(p).Wall == "near-up-wall");
            }

            yield return RundHold(p, "stairs", ready);
            if (ready.Ok)
                foreach (var (side, x, end) in new[] { (-1f, 1f, -2f), (1f, 3f, 6f) })
                {
                    var strip = two + new Vector3(x, 0.05f, 0f);
                    yield return RundCamera(p, strip + new Vector3(0f, 6f, side * 7f), strip, "near, stairs");
                    var chosen = NearChosen(p);
                    NearCheck(p, $"near: stairs seen from side {side}, rising away from the end at {end}",
                        NearIs(chosen, SlotKind.Stairs, two + new Vector3(end, 0f, 0f)));
                }

            yield return RundHold(p, "ramp", ready);
            if (ready.Ok)
            {
                var edge = top + new Vector3(0f, 0f, -2f);
                var out_ = edge + new Vector3(0f, 0f, -1.5f);
                yield return RundCamera(p, out_ + new Vector3(0f, 6f, -7f), out_, "near, a ramp");
                NearCheck(p, "near: a ramp goes to the door", NearIs(NearChosen(p), SlotKind.Garden, edge));
            }
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        // Where Ctrl + wheel moves what's in the hand up or down and where it does nothing: written down, not judged, but for
        // the wall in a place, which has to go up and down there.
        private IEnumerator NearHeights(ModPlayer p, Vector3 top)
        {
            var records = new StringBuilder();
            NearFloors(records, top);
            var ready = new Outcome();
            yield return RundPlant("near, heights", records, ready);
            if (!ready.Ok) yield break;
            var chair = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Name.IndexOf("chair", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (chair == null) Info("[rund] height: no chair in the Build menu");
            var edge = top + new Vector3(0f, 0f, -2f);
            var outside = edge + new Vector3(0f, 0f, -1.5f);
            var open = RundBare(top + new Vector3(0f, 0f, -12f));
            var high = new Vector3(0f, 6f, -7f);
            var cases = new[]
            {
                (What: "a loose chair", Key: chair?.Key, From: open + high, Aim: open),
                (What: "a wall in its place", Key: "wall", From: edge + new Vector3(0f, 1.7f, -8f), Aim: edge + Vector3.up * 2f),
                (What: "a wall on open ground", Key: "wall", From: open + high, Aim: open),
                (What: "a floor beside a floor", Key: "floor", From: outside + high, Aim: outside),
                (What: "a floor on open ground", Key: "floor", From: open + high, Aim: open),
                (What: "steps at a floor's edge", Key: "steps", From: outside + high, Aim: outside),
                (What: "steps on open ground", Key: "steps", From: open + high, Aim: open),
            };
            foreach (var one in cases)
            {
                if (one.Key == null) continue;
                yield return RundHold(p, one.Key, ready);
                if (!ready.Ok) continue;
                yield return RundCamera(p, one.From, one.Aim, "near, height");
                if (one.What == "a wall in its place")
                {
                    yield return NearLifted(p);
                    continue;
                }
                NearHeight(p, one.What, "at first");
                yield return NearNotches(p, 1f, 3);
                NearHeight(p, one.What, "after 3 notches up");
                yield return NearNotches(p, -1f, 6);
                NearHeight(p, one.What, "after 6 notches down");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
            }
        }

        // The wall held at a floor's edge: 3 notches up, 6 down, put down there, moved with its house, and undone.
        private IEnumerator NearLifted(ModPlayer p)
        {
            NearCheck(p, "near: the wall is in a place before the wheel turns", NearChosen(p) != null);
            var held = BuildMode.HeldBy(p);
            if (held == null || NearChosen(p) == null) yield break;
            float At() => BuildMode.HeldBy(p)?.GameObject.transform.position.y ?? float.NaN;
            float place = At();
            yield return NearNotches(p, 1f, 3);
            Check("near: 3 notches lift the wall 0.30 m over its place", Mathf.Abs(At() - place - 0.3f) <= 0.01f,
                $"{At() - place:F3} m, {RundPlace(NearChosen(p))}, '{RundTitle(p)}'");
            yield return NearNotches(p, -1f, 6);
            float low = At();
            Check("near: 6 notches down take it 0.30 m under its place", Mathf.Abs(low - place + 0.3f) <= 0.01f,
                $"{low - place:F3} m, {RundPlace(NearChosen(p))}, '{RundTitle(p)}'");

            var before = RunaIds();
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(2f);
            var made = RunaIds().Where(id => !before.Contains(id)).ToList();
            var rec = made.Count == 1 ? RunaItem(made[0]) : null;
            float off = rec == null ? float.NaN : RundPoint(rec.Pos).y - place;
            Check("near: the lowered wall is put down at that height, with its floor's name",
                Mathf.Abs(off + 0.3f) <= 0.01f && (rec.With?.StartsWith("near-floor-", System.StringComparison.Ordinal) ?? false),
                $"{made.Count} new, {off:F3} m from its place, with {rec?.With ?? "nothing"}");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            if (rec == null) yield break;

            string wall = made[0];
            Vector3 From() => RundPoint(RunaItem(wall).Pos) - RundPoint(RunaItem("near-floor-0-0").Pos);
            var was = From();
            var floorWas = RundPoint(RunaItem("near-floor-0-0").Pos);
            var floor = RundLive("near-floor-0-0");
            var info = floor == null ? null : Overlay.BuildingOf(floor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            string refused = why;
            if (move != null)
            {
                move.MoveTo(move.From + new Vector3(0f, 0f, -8f), 0f);
                yield return Wait(1f);
                refused = move.PutDown(x => true);
                yield return Wait(3f);
                if (refused != null) move.Cancel();
            }
            float went = Flat2(RundPoint(RunaItem("near-floor-0-0").Pos), floorWas), apart = Vector3.Distance(From(), was);
            Check("near: the lowered wall moves with its house", move != null && refused == null && went > 7f && apart <= 0.01f,
                $"{refused ?? "moved"}, the floor {went:F2} m, the wall {apart:F3} m off against it");

            var done = new Outcome();
            if (move != null && refused == null)
            {
                yield return RunaStep(p, true, done);
                yield return Wait(3f);
            }
            yield return RunaStep(p, true, done);
            yield return Wait(2f);
            Check("near: one undo takes the lowered wall away", done.Ok && !RunaIds().Contains(wall), done.Detail);
        }

        private IEnumerator NearNotches(ModPlayer p, float way, int notches)
        {
            for (int i = 0; i < notches; i++)
            {
                KitProbe.FlyWheel(p, way, false, true);
                yield return Wait(0.3f);
            }
            yield return Wait(0.7f);
        }

        private void NearHeight(ModPlayer p, string what, string when)
        {
            var held = BuildMode.HeldBy(p);
            var s = BuildMode.SessionOf(p);
            if (held == null || s == null) { Info($"[rund] height, {what}, {when}: nothing in the hand"); return; }
            Info($"[rund] height, {what}, {when}: y {held.GameObject.transform.position.y:F3}, raise {s.Raise:F2}, step {s.Slots.StepUp}, "
                + $"{RundPlace(NearChosen(p))}, '{RundTitle(p)}'");
        }

        // What choosing a slot costs with 1000 parts round about: the pace run's deck and its timing, with two
        // houses of 4 storeys and 40 parts more.
        private IEnumerator NearCost(ModPlayer p)
        {
            var first = OnGround(_field + new Vector3(-24f, 0f, -10f));
            if (!RundLevel("near, cost", ref first, -2f, 50f, -2f, 22f, out _, out float top))
            {
                Check("near: choosing a slot was timed at 1000 parts", false, "no level deck");
                yield break;
            }
            first.y = top + 0.5f;
            var records = new StringBuilder();
            int parts = 0;
            for (int house = 0; house < 2; house++)
                for (int s = 0; s < 4; s++)
                    parts += RundStorey(records, $"near-cost-{house}-{s}", first + new Vector3(24f * house + 4f * house, 0f, 0f), 6, 4.25f * s, s == 0 ? 2.25f : 0.25f, 120);
            parts += RundStorey(records, "near-cost-top", first, 6, 4.25f * 4, 0.25f, 40);
            bool written = UseFile(WithRecords(RundBaseText(), records));
            var ids = RundOwnIds();
            var built = RunaBuilt();
            var loaded = new Outcome();
            yield return RunaWait(() => ids.All(built.Has), 200f, "1000 planted shapes", loaded);
            Check("near: 1000 parts stand", written && parts == 1000 && ids.Count == 1000 && ids.All(built.Has),
                $"{parts} planted, {ids.Count} records, {ids.Count(built.Has)} standing after {loaded.Seconds:F0} s");
            yield return Wait(5f);

            var harmony = new Harmony("cwan.buildmodeselftest.nearcost");
            try
            {
                _rundBestSum = double.MaxValue;
                for (int i = 0; i < 10; i++) RundSumSeen();
                RundCostClear();
                RundTime(harmony, typeof(Overlay), "MapNear", nameof(RundTimedMap));
                RundTime(harmony, typeof(SlotPick), "Pick", nameof(RundTimedPick), RundPickTypes());
                var eye = first + new Vector3(10f, 22f, -16f);
                var rows = new List<(string Key, List<(double ms, double sum)>[] Times)>();
                var ready = new Outcome();
                foreach (var key in new[] { "floor", "wall" })
                {
                    yield return RundHold(p, key, ready);
                    if (!ready.Ok) yield break;
                    yield return RundCamera(p, eye, first + new Vector3(10f, 0f, 0f), "near, cost");
                    var camera = BuildMode.CameraOf(p);
                    if (camera == null || Vector3.Distance(camera.Aim.origin, eye) >= 0.3f) yield break;
                    var twice = new[] { new List<(double ms, double sum)>(), new List<(double ms, double sum)>() };
                    foreach (var picks in twice)
                        for (int i = 0; i < 16; i++)
                        {
                            // Along the near side, outside the house and in it, more than 5 m from the last.
                            var look = first + new Vector3(i % 2 == 0 ? i : 20f - i, 0f, i % 4 < 2 ? -4f : 8f);
                            double beside = RundSumSeen();
                            int had = RundPickMs.Count;
                            yield return LookAt(p, look);
                            yield return Wait(0.6f);
                            picks.AddRange(RundPickMs.Skip(had).Select(v => ((double)v, beside)));
                        }
                    rows.Add((key, twice));
                    var session = BuildMode.SessionOf(p);
                    var map = session == null ? null : session.Slots.Map;
                    Info($"[rund] near, cost: {(map == null ? "no map" : $"{map.For(key).Count} places for a {key}")}");
                }
                // The two limits: MapNear by this clock, so it is judged only when the choosing was.
                bool quiet = rows.Count == 2;
                foreach (var (key, twice) in rows) quiet &= NearCostRow(key, twice);
                RundCostRow("HouseMap.Build (MapOverlay's MapNear) at 1000 parts, by this clock", RundMapMs, StackRules.MapMost, StackRules.MapMost, quiet);
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                UseFile(RundBaseText());
                var gone = new Outcome();
                yield return RunaWait(() => !ids.Any(built.Has), 120f, "the 1000 shapes to go", gone);
            }
            finally
            {
                harmony.UnpatchSelf();
                RundCostClear();
            }
        }

        // One part's choosing, timed twice. Judged only when the two agree and the clock ran near its best.
        private bool NearCostRow(string key, List<(double ms, double sum)>[] twice)
        {
            string what = $"choosing a slot (SlotPick.Pick) for a {key} at 1000 parts";
            if (twice.Any(t => t.Count == 0)) { Check($"near: {what} was timed", false, "none happened"); return false; }
            var p95 = new float[2];
            double share = 1;
            for (int i = 0; i < 2; i++)
            {
                var fixedUp = RundCorrected(twice[i]);
                p95[i] = RundAt95(fixedUp);
                share = System.Math.Min(share, RundShare(twice[i]));
                RundCostRow($"{what}, reading {i + 1}, corrected", fixedUp.Select(v => (float)v).ToList(), StackRules.PickMost, StackRules.PickMost, false);
            }
            string says = $"95th percentiles {p95[0]:F3} and {p95[1]:F3} ms, clock share {share:F2}";
            if (Mathf.Max(p95) > 1.15f * Mathf.Min(p95) || share < 0.9 || _rundBestSum > RundSlowSum)
            {
                Info($"[rund] near, cost: PC not quiet, not judged: {what}, {says}");
                return false;
            }
            string slow = StackRules.Fast(Mathf.Max(p95), StackRules.PickMost);
            Check($"near: {what} takes at most 0.15 ms at the 95th percentile", slow == null, says);
            return true;
        }
    }
}
