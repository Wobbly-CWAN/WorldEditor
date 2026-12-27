// Run D, section 7: a whole building. A planted house of 24 parts (9 floors, 12 walls, 3
// roofs) with 8 things in it (a lamp, a loose ball, one of the game's own chairs, a car and four pieces of furniture) is
// moved 30 m and turned 45 degrees by the X window's row and the building's own buttons. Where everything must end up is
// worked out from one wall's record. Then undo and redo, a move a character refuses, someone inside (moving and undo),
// the floor's question, the colour and the delete; last, a window in an 8 m wall. The
// game's chair is put back after the section (RundPutBack).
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
        private const float RundWay = 30f;
        private const string RundSomeoneLine = "Someone is in the house.";

        private const string RundBeachBall = "699aa1bdd52eb604c8d90e10550c36ec";
        private const string RundBalloonCannon = "cfbf22b0632c0834a922df86bf7969e3";

        private sealed class RundSite
        {
            internal ModWorldObject Chair;
            internal Vector3 Centre, Way = Vector3.right;
            internal string Detail = "none loaded";
        }

        private const float RundLevelRange = 1.5f;

        /// <summary>The ground over a rectangle round a place, every metre; false where it is missing or not level.</summary>
        private static bool RundFlat(Vector3 at, float x0, float x1, float z0, float z1, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            for (float x = x0; x <= x1; x += 1f)
                for (float z = z0; z <= z1; z += 1f)
                {
                    if (!(Ground(at.x + x, at.z + z) is Vector3 g)) return false;
                    low = Mathf.Min(low, g.y);
                    high = Mathf.Max(high, g.y);
                    if (high - low > RundLevelRange) return false;
                }
            return true;
        }

        // In steps of 4 m round the start, always in this order.
        private static readonly Vector2[] RundShifts =
        {
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 1),
            new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1), new Vector2(2, 0), new Vector2(-2, 0), new Vector2(0, 2),
        };

        /// <summary>
        /// The start, or the first place round it where the rectangle is level; also at <paramref name="other"/> from there,
        /// when given. None is one FAIL, "no level ground".
        /// </summary>
        private bool RundLevel(string tag, ref Vector3 at, float x0, float x1, float z0, float z1, out float low, out float high,
            Vector3? other = null)
        {
            foreach (var shift in RundShifts)
            {
                var c = at + new Vector3(4f * shift.x, 0f, 4f * shift.y);
                if (!RundFlat(c, x0, x1, z0, z1, out low, out high)) continue;
                if (other != null && !RundFlat(c + other.Value, x0, x1, z0, z1, out _, out _)) continue;
                at = c;
                return true;
            }
            low = high = 0f;
            Check($"{tag}: no level ground", false, $"{x1 - x0} x {z1 - z0} m within {RundLevelRange} m, {RundShifts.Length} places round {at:F0}");
            return false;
        }

        private static float RundDeep(float top, float low) => Mathf.Clamp(Mathf.Ceil((top - low + 0.3f) / 0.25f) * 0.25f, 2.25f, 8.25f);

        /// <summary>Floors in these cells and a wall on every edge of the outline, with the section's own ids.</summary>
        private static void RundRoom(StringBuilder lines, string prefix, Vector3 first, IList<Vector2Int> cells, float depth)
        {
            var taken = new HashSet<Vector2Int>(cells);
            int walls = 0;
            foreach (var c in cells)
            {
                var middle = first + new Vector3(4f * c.x, 0f, 4f * c.y);
                RundFloorLine(lines, $"{prefix}-f{c.x}{c.y}", middle, 0f, depth);
                foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                    if (!taken.Contains(c + d))
                        RundLine(lines, $"{prefix}-w{walls++}", "wall", middle + new Vector3(2f * d.x, 0f, 2f * d.y), d.x != 0 ? 90f : 0f, 4f, 4f, 0.25f);
            }
        }

        private IEnumerator RundCarLog(string id, string when)
        {
            if (id == null) yield break;
            float done = 0f;
            foreach (float at in new[] { 0f, 3f, 10f })
            {
                if (at > done) yield return Wait(at - done);
                done = at;
                var car = RundLive(id);
                Info($"[rund] the car {when}, {at:F0} s: {(car == null ? "gone" : car.GameObject.transform.position.ToString("F3"))}");
            }
        }

        private bool RundRecordedAs(Dictionary<string, string> lines, out string detail)
        {
            bool same = RunaSame(lines, RunaSnapshot());
            detail = same ? $"{lines.Count} records the same" : RunaDiff(lines);
            return same;
        }

        private bool RundStands(IList<RundPose> before, out string detail)
        {
            var now = RundPoses(before.Select(p => p.Id)).ToDictionary(p => p.Id);
            var off = before.Where(b => !now[b.Id].Made || Vector3.Distance(now[b.Id].Live, b.Live) > (b.Car ? 1.5f : b.Loose ? 0.5f : 0.001f)
                || b.Car && Vector3.Distance(now[b.Id].Pos, b.Pos) > 0.001f
                || !b.Car && !b.Loose && Quaternion.Angle(now[b.Id].LiveRot, b.LiveRot) > 0.1f).Select(b => b.Name).ToArray();
            detail = $"{before.Count} things, {off.Length} not where they were: {string.Join(", ", off.Take(6).ToArray())}";
            return off.Length == 0;
        }

        /// <summary>X on a wall of the building, then the row that takes all of it in the hand.</summary>
        private IEnumerator RundTakeBuilding(ModPlayer p, string wallId, Vector3 middle, float high, int parts, string what, Outcome result)
        {
            result.Ok = false;
            var wall = RundLive(wallId);
            if (wall == null) { Check($"{what}: the wall to press X on is there", false); yield break; }
            var open = new Outcome();
            yield return RundChange(p, Box(wall.GameObject).center, middle, high, what, open);
            if (!open.Ok || !RundPressRow(p, $"Move whole building ({parts} parts)", what)) yield break;
            yield return RunaWait(() => BuildMode.SessionOf(p)?.Building.Move != null, 5f, what + ": the building in the hand", result);
            yield return Wait(0.3f);   // the notice is drawn a frame later
            result.Detail = $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}";
        }

        /// <summary>The building in the hand aimed so that its middle is over <paramref name="to"/>.</summary>
        private IEnumerator RundAimBuilding(ModPlayer p, Vector3 to)
        {
            var point = OnGround(to);
            var now = CameraAt(p);
            float high = point.y + 16f;
            yield return FlyTo(p, new Vector3(now.x, high, now.z));
            yield return FlyTo(p, point + new Vector3(0f, 9f, -8f));
            yield return LookAt(p, point);
            yield return Wait(1f);
        }

        private sealed class RundHouseMade
        {
            internal Vector3 First, Centre;
            internal float High;
            internal List<string> Ids;
            internal string CarId;
            internal bool Whole;
        }

        private static Vector3 RundHouseHome => RundSite0 + new Vector3(-15f, 0f, 6f);

        private bool _rundPickedSeven;

        /// <summary>24 parts and 8 things on the site at sea, the same place every time.</summary>
        private IEnumerator RundHouse(ModPlayer p, string tag, RundHouseMade made, bool cannonToo = false)
        {
            made.Whole = false;
            var at = new Outcome();
            var site = RundHouseHome;
            if (!RundFlat(site, -8f, 8f, -8f, 8f, out float lowest, out float highest))
            {
                Check($"{tag}: no level ground", false, $"at {site:F1}");
                yield break;
            }
            var first = new Vector3(site.x - 4f, highest + 0.5f, site.z - 4f);
            made.First = first;
            made.Centre = first + new Vector3(4f, 0f, 4f);
            made.High = first.y + 16f;

            // ---- 24 parts ----
            var lines = new StringBuilder();
            RundRoom(lines, "st-rund7", first, RundBlock(3, 3), RundDeep(first.y, lowest));
            for (int row = 0; row < 3; row++)
                RundLine(lines, $"st-rund7-r{row}", "roof", first + new Vector3(4f, 4f, 4f * row), 0f, 12f, 3f, 4f);
            yield return RundPlant(tag, lines, at);
            if (!at.Ok) yield break;
            var ids = RundOwnIds();
            made.Ids = ids;
            Check($"{tag}: 24 parts are planted", ids.Count == 24, $"{ids.Count}");

            if (cannonToo)
            {
                // ---- a Balloon Cannon let loose doesn't burst; taken away again ----
                var cannon = new List<ModWorldObject>();
                var cannonItem = Catalogue.Find(RundBalloonCannon);
                if (cannonItem != null) yield return RunaPut(p, cannonItem.Key, first + new Vector3(4f, 0f, 4f), cannon);
                bool loosed = cannon.Count == 1 && Overlay.Loosen(cannon[0]);
                if (loosed) yield return Wait(5f);
                Check("rund 7: a Balloon Cannon let loose on the floor is still there after 5 s", loosed && cannon[0].IsValid,
                    $"arrived {cannon.Count}, let loose {loosed}");
                if (cannon.Count == 1 && cannon[0].IsValid) Overlay.Delete(cannon[0]);
                yield return Wait(1f);
            }

            // ---- 8 things, each in the middle of a cell; the second chair stands where the game's own was ----
            var things = new (string Word, string Key, float X, float Z)[]
            {
                ("lamp", RundTableLamp, 0f, 0f), ("ball", RundBeachBall, 1f, 0f), ("chair", RundHutChair, 0f, 1f),
                ("table", RundHutTable, 2f, 1f), ("couch", RundCornerSofa, 0f, 2f), ("chair", RundHutChair, 2f, 2f),
                ("chair", RundHutChair, 2f, 0f), ("Hatchback", RundHatchback, 1f, 1.45f),
            };
            foreach (var thing in things)
            {
                var item = RundByKey(thing.Key);
                if (item == null) { Check($"{tag}: the Build menu has a {thing.Word}", false); continue; }
                var got = new List<ModWorldObject>();
                yield return RunaPut(p, item.Key, first + new Vector3(4f * thing.X, 0f, 4f * thing.Z), got);
                if (got.Count != 1) continue;
                if (thing.Word == "ball") Check($"{tag}: the ball is let loose", Overlay.Loosen(got[0]), Named(got[0]));
                yield return Wait(0.5f);
                var id = Overlay.IdFor(got[0]);
                if (id == null) { Check($"{tag}: the {item.Name} has a record", false); continue; }
                ids.Add(id);
                if (thing.Key == RundHatchback) made.CarId = id;
            }
            var car = made.CarId == null ? null : RundLive(made.CarId);
            if (car != null) yield return RuncRested(car, 10f);
            yield return Wait(2f);
            var building = Overlay.BuildingOf(RundLive("st-rund7-w0"));
            made.Whole = ids.Count == 32 && building != null && building.Parts.Count == 24 && building.Things.Count == 8;
            Check($"{tag}: the set-up is a building of 24 parts and 8 things", made.Whole,
                $"{ids.Count} made, the mod counts {building?.Parts.Count} and {building?.Things.Count}");
            if (made.Whole && !_rundPickedSeven)
            {
                // What picking up a furnished house costs, once.
                _rundPickedSeven = true;
                var picked = new RundPicked();
                yield return RundPick("the house of 24 parts and 8 things", RundLive("st-rund7-w0"), p, picked);
                ModWorldObjects.Highlight(p, (ModWorldObject)null);
                Check($"{tag}: the house is taken for its timing", picked.Move != null, picked.Why);
                picked.Move?.Cancel();
                yield return Wait(1f);
            }
        }

        private IEnumerator RundBuilding()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 7", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var house = new RundHouseMade();
            yield return RundHouse(p, "rund 7", house, true);
            if (house.Ids == null) yield break;
            var first = house.First;
            var centre = house.Centre;
            float high = house.High;
            var ids = house.Ids;
            string carId = house.CarId;
            var car = carId == null ? null : RundLive(carId);
            var way = Vector3.right;
            const string anchorId = "st-rund7-w0";
            bool whole = house.Whole;
            yield return Shot("rund-building-before");

            var before = RunaSnapshot();
            var was = RundPoses(ids);
            var anchor = was.First(x => x.Id == anchorId);
            int steps = Overlay.UndoCount(p);

            // ---- moved 30 m and turned 45 degrees by the buttons ----
            var held = new Outcome();
            yield return RundTakeBuilding(p, anchorId, centre, high, 24, "rund 7", held);
            Check("rund 7: the row puts the building in the hand", held.Ok, held.Detail);
            if (!held.Ok) yield break;
            Check("rund 7: and says the furniture comes along", (NotifyText(LocalPc(), "Upper center") ?? "").Contains("Your furniture comes along."),
                NotifyText(LocalPc(), "Upper center") ?? "nothing said");
            RundFramesStart("in the hand, turning and aiming");
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return RundAimBuilding(p, centre + way * RundWay);
            yield return Shot("rund-building-hand");
            Check("rund 7: over the other place it is 'Your building'", RundTitle(p) == "Your building", RundTitle(p));
            _rundStep = "A";
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            bool down = BuildMode.SessionOf(p)?.Building.Move == null;
            RundFramesStop("rund 7, the move");
            Check("rund 7: A puts it down as one step", down && Overlay.UndoCount(p) == steps + 1,
                $"down {down}, {Overlay.UndoCount(p)} steps after {steps}, '{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
            if (!down) yield break;
            yield return RundCarLog(carId, "after the move");
            if (car != null && car.IsValid) yield return RuncRested(car, 10f);
            yield return Wait(2f);
            var stands = RundPoses(new[] { anchorId }).First();
            var expected = RundCarried(was, anchor.Pos, stands.Pos, 45f);
            var middleNow = stands.Pos + Quaternion.Euler(0f, 45f, 0f) * (centre - anchor.Pos);
            float far = new Vector2(middleNow.x - centre.x, middleNow.z - centre.z).magnitude;
            Check("rund 7: the middle went 30 m and the wall turned 45 degrees", Mathf.Abs(far - RundWay) <= 1f
                && Quaternion.Angle(stands.Rot, Quaternion.Euler(0f, 45f, 0f) * anchor.Rot) <= 0.1f,
                $"{far:F2} m, {Quaternion.Angle(anchor.Rot, stands.Rot):F2} deg");
            RundCompare("rund 7: every one of the 32 keeps its offset and turn within 1 mm (the car's record exact, the car within 1.5 m)", expected);
            yield return Shot("rund-building-moved");

            // ---- undo, redo ----
            var after = RunaSnapshot();
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(before, RunaSnapshot()), 20f, "the undo");
            yield return RundCarLog(carId, "after the undo");
            Check("rund 7: undo puts the records back", RundRecordedAs(before, out var said), said);
            RundCompare("rund 7: after the undo everything stands where it was", was);
            yield return Tap(p, ModFlyButton.Redo);
            yield return RunaWait(() => RunaSame(after, RunaSnapshot()), 20f, "the redo");
            yield return RundCarLog(carId, "after the redo");
            Check("rund 7: redo writes the moved records again", RundRecordedAs(after, out said), said);
            RundCompare("rund 7: after the redo everything stands at the other place", expected);

            // Where the house is now, asked at the start of each part: an undo that wrongly goes through must not spoil the rest.
            Func<Vector3> middle = () => RundMiddle(anchorId, anchor, centre, middleNow);
            yield return RundBlockedAndInside(p, ids, anchorId, middle, centre, high);
            yield return RundOwnInside(p, anchorId, middle(), high);
            yield return RundFloorAsks(p, middle(), high);
            yield return RundColourAll(p, anchorId, middle(), high);
            yield return RundDeleteAll(p, ids, anchorId, middle(), high);
            yield return RundLongWall(p, first, high);
            _rundDone = whole;
        }

        /// <summary>The house's middle by its first wall as it stands, however it was moved or turned.</summary>
        private static Vector3 RundMiddle(string anchorId, RundPose anchor, Vector3 centre, Vector3 last)
        {
            var wall = RundLive(anchorId);
            if (wall == null) return last;
            var t = wall.GameObject.transform;
            return t.position + t.rotation * Quaternion.Inverse(anchor.Rot) * (centre - anchor.Pos);
        }

        // A second player, who isn't building and so doesn't step aside, first stands where a wall would come down, then in
        // the house.
        private IEnumerator RundBlockedAndInside(ModPlayer p, List<string> ids, string anchorId, Func<Vector3> where, Vector3 back, float high)
        {
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check("rund 7: a second player joins to stand in the way", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var wall = RundPoses(new[] { anchorId }).First();
            var middle = where();
            var spot = OnGround(back + (wall.Pos - middle));
            yield return StandUp(LastJoined, spot, spot + Vector3.forward);
            var lines = RunaSnapshot();
            var bytes = RundBytes();
            var was = RundPoses(ids);
            int steps = Overlay.UndoCount(p);
            var held = new Outcome();
            yield return RundTakeBuilding(p, anchorId, middle, high, 24, "rund 7, blocked", held);
            Check("rund 7, blocked: the building is in the hand", held.Ok, held.Detail);
            if (held.Ok)
            {
                ModCost.On();
                RundFramesStart("in the hand, aiming");
                yield return RundAimBuilding(p, back);
                string title = RundTitle(p);
                _rundStep = "A, refused";
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(1.5f);
                bool kept = BuildMode.SessionOf(p)?.Building.Move != null;
                string refusal = NotifyText(LocalPc(), "Upper center") ?? "";
                string line = RundTitle(p);
                Check("rund 7, blocked: with a character where a wall would come, A doesn't put it down and says why",
                    kept && (refusal.Length > 0 || line.Length > 0 && line != "Your building"),
                    $"still in the hand {kept}, title '{title}', then '{line}', banner '{refusal}'");
                _rundStep = "B";
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(3f);
                _rundStep = "empty hand";   // the control in the same minute
                yield return Wait(5f);
                RundFramesStop("rund 7, the blocked move");
                RundFrameSteps("rund 7, the blocked move");
                var held3 = _rundFrames.Where(f => f.step != "empty hand").ToList();
                double mods = held3.Count == 0 ? -1.0 : held3.Max(f => Math.Max(f.mod.BuildMs, f.mod.MoveMs));
                Check("rund 7, the blocked move: the mod's own part of a frame is at most 10 ms", mods >= 0.0 && mods <= 10.0,
                    $"{mods:F1} ms in {held3.Count} frames of aiming, refused and B");
                ModCost.Off();
                Check("rund 7, blocked: the file has the same bytes and the undo list is as long", RundBytes().SequenceEqual(bytes)
                    && Overlay.UndoCount(p) == steps && RunaSame(lines, RunaSnapshot()), $"{Overlay.UndoCount(p)} steps after {steps}; {RunaDiff(lines)}");
                Check("rund 7, blocked: everything stands where it was", RundStands(was, out var detail), detail);
            }

            // ---- the same player in the house: no move, and no undo of the move ----
            var floor = RundLive("st-rund7-f10");
            if (floor == null) Check("rund 7, inside: the floor is there", false);
            else
            {
                middle = where();
                var t = floor.GameObject.transform;
                var inside = t.position + t.rotation * new Vector3(-1.2f, 0.05f, 1.2f);
                yield return StandUp(LastJoined, inside, inside + Vector3.forward);
                yield return Wait(1f);
                var open = new Outcome();
                yield return RundChange(p, Box(RundLive(anchorId).GameObject).center, middle, high, "rund 7, inside", open);
                if (open.Ok && RundPressRow(p, "Move whole building (24 parts)", "rund 7, inside"))
                {
                    yield return Wait(1.5f);
                    string said = NotifyText(LocalPc(), "Upper center") ?? "";
                    Check("rund 7: with another character in the house it isn't taken: 'Someone is in the house.'",
                        BuildMode.SessionOf(p)?.Building.Move == null && said == RundSomeoneLine && RunaSame(lines, RunaSnapshot()),
                        $"says '{said}', in the hand {BuildMode.SessionOf(p)?.Building.Move != null}");
                }
                KitProbe.Window(p)?.Close();
                yield return Wait(4f);   // the same line isn't said twice within its time
                Info($"[rund] before the undo: {Overlay.BuildingOf(RundLive("st-rund7-f00"))?.Inside.Count} inside, player 2 at {LastJoined.GetPlayerTransform().position:F2}");
                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(1f);   // the banner is gone after 3 s
                string refused = NotifyText(LocalPc(), "Upper center") ?? "";
                yield return Wait(2f);
                Check("rund 7: undo of the move is refused while that character is inside, with the same words",
                    refused == RundSomeoneLine && Overlay.UndoCount(p) == steps && RunaSame(lines, RunaSnapshot()),
                    $"says '{refused}', {Overlay.UndoCount(p)} steps after {steps}; {RunaDiff(lines)}");
                Check("rund 7: and everything stands where it was", RundStands(was, out var off), off);
                if (!RunaSame(lines, RunaSnapshot()))
                {
                    yield return Tap(p, ModFlyButton.Redo);
                    yield return RunaWait(() => RunaSame(lines, RunaSnapshot()), 20f, "the redo after an undo that wasn't refused");
                    yield return Wait(3f);
                }
            }
            yield return DropJoinedPlayers();
            yield return Wait(2f);
        }

        // the builder's own character in the house is told so.
        private IEnumerator RundOwnInside(ModPlayer p, string anchorId, Vector3 middle, float high)
        {
            var floor = RundLive("st-rund7-f10");
            if (floor == null) { Check("rund 7, own character inside: the floor is there", false); yield break; }
            var lines = RunaSnapshot();
            var t = floor.GameObject.transform;
            var inside = t.position + t.rotation * new Vector3(-1.2f, 0.05f, 1.2f);
            yield return StandUp(LocalPc(), inside, inside + Vector3.forward);
            yield return Wait(1f);
            var open = new Outcome();
            yield return RundChange(p, Box(RundLive(anchorId).GameObject).center, middle, high, "rund 7, own character inside", open);
            if (open.Ok && RundPressRow(p, "Move whole building (24 parts)", "rund 7, own character inside"))
            {
                yield return Wait(1.5f);
                string said = NotifyText(LocalPc(), "Upper center") ?? "";
                Check("rund 7: with the builder's own character in the house: 'You are standing in the house.'",
                    BuildMode.SessionOf(p)?.Building.Move == null && said == "You are standing in the house." && RunaSame(lines, RunaSnapshot()),
                    $"says '{said}'");
            }
            KitProbe.Window(p)?.Close();
            var outside = OnGround(middle + new Vector3(0f, 0f, -18f));
            yield return StandUp(LocalPc(), outside, middle);
            yield return Wait(1f);
        }

        private IEnumerator RundFloorAsks(ModPlayer p, Vector3 middle, float high)
        {
            const string id = "st-rund7-f10";
            var answers = new[] { "Move the whole building", "Only this tile", "Cancel" };
            var lines = RunaSnapshot();
            foreach (int pick in new[] { 2, 1, 0 })
            {
                var floor = RundLive(id);
                if (floor == null) { Check("rund 7, the floor's question: the floor is there", false); yield break; }
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                var at = floor.GameObject.transform.position;
                var outward = Flat(at - middle);
                var face = at + outward * 2f + Vector3.down * 0.1f;
                yield return RundView(p, face, middle, high);
                yield return FlyTo(p, face + outward * 4f + Vector3.up * 3f);
                yield return LookAt(p, face);
                yield return Wait(1f);
                yield return Tap(p, ModFlyButton.Use);
                var asked = new Outcome();
                yield return RundAnswerPrompt(answers, pick, asked, "Walls stand on this.");
                Check($"rund 7: A on a floor with walls asks, with the three answers, and '{answers[pick]}' is pressed", asked.Ok, asked.Detail);
                if (!asked.Ok)
                {
                    // A may have picked something up: left in the hand, X would colour it in all that follows.
                    Info($"[rund] the floor's question: held {Named(BuildMode.HeldBy(p))}, title '{RundTitle(p)}', camera {CameraAt(p):F2}, face {face:F2}");
                    if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                    continue;
                }
                var inHand = BuildMode.HeldBy(p);
                bool building = BuildMode.SessionOf(p)?.Building.Move != null;
                bool right = pick == 2 ? inHand == null && !building
                    : pick == 1 ? inHand != null && Overlay.IdFor(inHand) == id && !building
                    : building;
                Check($"rund 7: '{answers[pick]}' does that", right, $"held {Named(inHand)}, building in the hand {building}");
                if (pick == 1) yield return Shot("rund-building-onetile");
                if (inHand != null || building) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(2f);
                Check($"rund 7: after '{answers[pick]}' and B the records are as before", RundRecordedAs(lines, out var said), said);
            }
        }

        private IEnumerator RundColourAll(ModPlayer p, string anchorId, Vector3 middle, float high)
        {
            var open = new Outcome();
            yield return RundChange(p, Box(RundLive(anchorId).GameObject).center, middle, high, "rund 7, colour", open);
            if (!open.Ok || !RundPressRow(p, "Colour whole building", "rund 7, colour")) yield break;
            yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "the colour window");
            yield return Wait(0.5f);
            var labels = KitProbe.Labels(p);
            Check("rund 7: the colour window is headed 'Whole building', without 'Use on all the same ones'",
                ColourWindow.IsOpen(p) && labels.Contains("Whole building") && !labels.Contains(ColourWindow.SameLabel), Rows(p));
            _store.Flush();
            var others = RunaRecords().Where(r => r.Key != "wall").ToDictionary(r => r.Id, r => r.Line.Trim().TrimEnd(','));
            int steps = Overlay.UndoCount(p);
            yield return RunbSwatch(p, RunbRed, true);
            yield return Wait(1f);
            KitProbe.Window(p)?.Close();
            yield return Wait(1f);
            KitProbe.Window(p)?.Close();   // the window it was opened from comes back
            yield return Wait(1f);
            _store.Flush();
            var records = RunaRecords().ToList();
            int red = records.Count(r => r.Key == "wall" && r.Colour == RunbRed);
            bool untouched = others.All(o => records.Any(r => r.Id == o.Key && r.Line.Trim().TrimEnd(',') == o.Value));
            Check("rund 7: all 12 walls take the colour in one step, and nothing else changes", red == 12 && untouched && Overlay.UndoCount(p) == steps + 1,
                $"{red} walls red, others unchanged {untouched}, {Overlay.UndoCount(p)} steps after {steps}");
            yield return Shot("rund-building-colour");
        }

        private IEnumerator RundDeleteQuestion(ModPlayer p, string anchorId, Vector3 middle, float high, int pick, Outcome result)
        {
            result.Ok = false;
            var wall = RundLive(anchorId);
            if (wall == null) { result.Detail = "no wall"; yield break; }
            var open = new Outcome();
            yield return RundChange(p, Box(wall.GameObject).center, middle, high, "rund 7, delete", open);
            if (!open.Ok || !RundPressRow(p, "Delete whole building", "rund 7, delete")) { result.Detail = "no row"; yield break; }
            // The sentence about the game's own things went with the two steps.
            yield return RundAnswerPrompt(new[] { "Keep it", "Building and furniture", "Only the building" }, pick, result,
                "All 24 parts go.", "can't be put back with undo");
        }

        private IEnumerator RundDeleteAll(ModPlayer p, List<string> ids, string anchorId, Vector3 middle, float high)
        {
            var parts = ids.Where(i => i.StartsWith("st-rund7-", StringComparison.Ordinal)).ToList();
            var things = ids.Except(parts).ToList();
            var game = _rundGames.FirstOrDefault(g => g.Id != null && ids.Contains(g.Id));
            var ours = ids.Where(i => i != game?.Id).ToList();
            // A loose ball rolls off once 'Only the building' has taken its floor, and is then no part of the house.
            foreach (var o in ours.Select(RundLive))
                if (o != null && !o.IsVehicle && !o.IsFixed)
                    Info($"[rund] fixed before the delete questions: {Named(o)}, {Overlay.Fix(o)}");
            yield return Wait(1f);
            var lines = RunaSnapshot();
            var was = RundPoses(ids);
            var asked = new Outcome();

            yield return RundDeleteQuestion(p, anchorId, middle, high, 0, asked);
            Check("rund 7: the delete question has its three answers and says all 24 parts go", asked.Ok, asked.Detail);
            Check("rund 7: 'Keep it' changes nothing", asked.Ok && RunaSame(lines, RunaSnapshot()) && RundStands(was, out var detail), RunaDiff(lines));
            KitProbe.Window(p)?.Close();

            yield return RundDeleteQuestion(p, anchorId, middle, high, 2, asked);
            yield return Wait(2f);
            var left = RunaIds();
            bool stay = things.All(i => left.Contains(i) && RundLive(i) != null);
            Check("rund 7: 'Only the building' takes the 24 parts and leaves the 8 things",
                asked.Ok && parts.All(i => !left.Contains(i) && RundLive(i) == null) && stay && things.Count == 8 && NotifyFeed(LocalPc()).Contains("Building deleted."),
                $"{asked.Detail}; {parts.Count(left.Contains)} parts left, {things.Count(left.Contains)} of {things.Count} things");
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return RunaWait(() => RunaSame(lines, RunaSnapshot()), 30f, "the building to come back");
            yield return Wait(3f);
            Check("rund 7: one undo brings the 24 parts back", done.Ok && RunaSame(lines, RunaSnapshot()), $"{done.Detail}; {RunaDiff(lines)}");

            yield return RundDeleteQuestion(p, anchorId, middle, high, 1, asked);
            yield return Wait(3f);
            _store.Flush();
            var records = RunaRecords().ToDictionary(r => r.Id);
            var gameRecord = game != null && records.TryGetValue(game.Id, out var rec) ? rec : null;
            Check("rund 7: 'Building and furniture' takes all 32",
                asked.Ok && ids.All(i => RundLive(i) == null) && ours.All(i => !records.ContainsKey(i))
                    && (game == null || gameRecord != null && gameRecord.Deleted && RundGameObject(game) == null),
                $"{asked.Detail}; {ids.Count(i => RundLive(i) != null)} still stand, {ids.Count(records.ContainsKey)} records");

            // The first undo brings the house and our things back, the next one the game's.
            yield return RunaStep(p, true, done);
            yield return Wait(8f);
            Check("rund 7: the first undo brings back all of ours, and not yet the game's own chair",
                done.Ok && ours.All(i => RundLive(i) != null) && (game == null || RundGameObject(game) == null),
                $"{done.Detail}; {ours.Count(i => RundLive(i) != null)} of {ours.Count}, chair {(game == null ? "none" : Named(RundGameObject(game)))}");
            if (game == null)
            {
                RundCompare("rund 7: after the undo all 32 stand where they did", was);
                yield break;
            }
            yield return RunaStep(p, true, done);
            yield return RunaWait(() => RundGameObject(game) != null, 30f, "the game's chair");
            yield return Wait(3f);
            Check("rund 7: the second undo brings the game's own chair back", done.Ok && RundGameObject(game) != null,
                $"{done.Detail}; {Named(RundGameObject(game))}");
            RundCompare("rund 7: after the two undos all 32 stand where they did", was);
        }

        // an 8 m wall over two edges must not be taken over by a 4 m window.
        private IEnumerator RundLongWall(ModPlayer p, Vector3 first, float high)
        {
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            KitProbe.Window(p)?.Close();
            var lines = new StringBuilder();
            RundFloorLine(lines, "st-rund7-long-a", first);
            RundFloorLine(lines, "st-rund7-long-b", first + new Vector3(4f, 0f, 0f));
            RundLine(lines, "st-rund7-long-w", "wall", first + new Vector3(2f, 0f, -2f), 0f, 8f, 4f, 0.25f);
            var at = new Outcome();
            yield return RundPlant("rund 7, the long wall", lines, at);
            if (!at.Ok) yield break;
            yield return RundHold(p, "wall.window", at);
            if (!at.Ok) yield break;
            yield return RundView(p, first + new Vector3(0f, 1f, -2f), first + new Vector3(2f, 0f, 0f), high);
            yield return RundRefused(p, "A longer wall is here. Take it away first.", "rund 7, a window into an 8 m wall");
            yield return Tap(p, ModFlyButton.Back);
        }
    }
}
