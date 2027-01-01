// s:stack, version 0.4.0: walls on walls. A free wall with a window and a doorway on it; then a 2 by 2 house with a second
// row, its roof, lamp, paint, a menu door, a floor, a move, a deleted lower wall and a trip away. The house and the limits
// are in RunDStackRules.cs. Pictures "rund-stack-1" to "-8" at 1280 x 720.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // The house's middle at its floor's top; the free wall's foot is beside it.
        private Vector3 _skAt, _skFree;
        private bool _skUp;
        private string _skLamp;

        private IEnumerator RundStackSection()
        {
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            try { yield return StackRun(); }
            finally
            {
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private IEnumerator StackRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("stack", at);
            if (!at.Ok) yield break;
            _skAt = RundBare(_field + new Vector3(-6f, 0f, 16f)) + Vector3.up * 0.25f;
            _skFree = RundBare(_field + new Vector3(-6f, 0f, 2f));
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("stack").Clear);
            yield return Wait(8f);
            var p = Player(0);

            yield return Guard("stack 1: a window goes on a free wall", SkFirst(p), 90f);
            yield return Guard("stack 2: a doorway takes the window's place up there", SkSwap(p), 90f);
            yield return Guard("stack 3: past a wall is not on top of it", SkPast(p), 90f);
            _skUp = false;
            yield return Guard("stack 4: the roof goes on the top walls", SkRoof(p), 150f);
            if (!_skUp) { Check("stack: the tall house stands, the steps after it can run", false, "steps 5 to 11 not tried"); yield break; }
            yield return Guard("stack 5: a lamp hangs under the high roof", SkLamp(p), 90f);
            yield return Guard("stack 6: paint from inside and from outside", SkPaint(p), 180f);
            yield return Guard("stack 7: a menu door in an upper wall", SkDoor(p), 150f);
            yield return Guard("stack 8: a floor goes in under the high roof", SkFloor(p), 90f);
            yield return Guard("stack 9: the house moves whole", SkMove(p), 90f);
            yield return Guard("stack 10: a lower wall deleted leaves the upper one", SkDelete(p), 60f);
            yield return Guard("stack 11: away and back", SkAway(), 200f);
            yield return EndCamera();
            _rundDone = true;
        }

        // ------------------------------------------------------------------ the helpers

        private void SkSays(string what, string wrong, string detail = "") =>
            Check(what, wrong == null, wrong == null ? detail : wrong + (detail.Length == 0 ? "" : "; " + detail));

        private Dictionary<string, string> SkLines()
        {
            _store.Flush();
            return RunaRecords().ToDictionary(r => r.Id, r => RunaRecord(r.Id));
        }

        private IEnumerator SkPlant(string tag, Vector3 at, IEnumerable<StackRules.Part> parts, Outcome result)
        {
            var records = new StringBuilder();
            foreach (var x in parts) RundLine(records, x.Id, x.Key, at + new Vector3(x.X, x.Y, x.Z), x.Yaw, x.W, x.H, x.D, x.Colour);
            yield return RundPlant(tag, records, result);
        }

        private IEnumerator SkView(ModPlayer p, Vector3 at, Vector3 from, Vector3 aim, string what)
        {
            var flying = new Outcome();
            yield return RundFly(p, what, flying);
            if (flying.Ok) yield return RundCamera(p, at + from, at + aim, what);
        }

        private IEnumerator SkShot(ModPlayer p, Vector3 at, Vector3 from, Vector3 aim, int n)
        {
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return SkView(p, at, from, aim, $"stack, picture {n}");
            yield return Shot($"rund-stack-{n}");
        }

        /// <summary>The place in the hand against on top or not, its height over <paramref name="at"/> and the outline.</summary>
        private void SkPlace(ModPlayer p, string what, Vector3 at, bool top, float high, string outline)
        {
            var s = NearChosen(p);
            SkSays(what, StackRules.Place(s != null, s != null && s.OnTop, s == null ? 0f : RundPoint(s.Pos).y - at.y,
                RundOutline(p), top, high, outline), $"{RundPlace(s)}, '{RundTitle(p)}'");
        }

        // A press, and the ids it made.
        private IEnumerator SkPress(ModPlayer p, List<string> made)
        {
            var before = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            made.AddRange(RunaIds().Where(i => !before.Contains(i)));
        }

        // ------------------------------------------------------------------ 1 to 3

        private IEnumerator SkFirst(ModPlayer p)
        {
            var ready = new Outcome();
            yield return SkPlant("stack, a free wall", _skFree,
                new[] { new StackRules.Part { Id = StackRules.FreeWall, Key = "wall", Yaw = 180f, W = 4f, H = 4f, D = 0.25f, Colour = "yellow" } }, ready);
            if (ready.Ok) yield return RundHold(p, "wall.window", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skFree, new Vector3(0f, 3.7f, -9f), new Vector3(0f, 3.7f, 0f), "stack 1");
            SkPlace(p, "stack 1: level at 3.7 m the place is on top, green", _skFree, true, StackRules.Row, "green");
            var made = new List<string>();
            yield return SkPress(p, made);
            var rec = made.Count == 1 ? RunaItem(made[0]) : null;
            SkSays("stack 1: one window put down, its foot 4.25 m up",
                rec == null || rec.Key != "wall.window" ? $"{made.Count} new records, {RundSays(rec)}"
                    : StackRules.At(rec.Pos[1] - _skFree.y, StackRules.Row));
            if (rec == null) yield break;
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            Check("stack 1: one undo takes it away", step.Ok && !RunaIds().Contains(rec.Id), step.Detail);
            yield return RunaStep(p, false, step);
            yield return Wait(2f);
            var back = RunaItem(rec.Id);
            SkSays("stack 1: redo brings it back up there",
                !step.Ok || back == null ? "not back: " + step.Detail : StackRules.At(back.Pos[1] - _skFree.y, StackRules.Row));
            yield return SkShot(p, _skFree, new Vector3(5f, 4.5f, -7.5f), new Vector3(0f, 4f, 0f), 1);
        }

        private IEnumerator SkSwap(ModPlayer p)
        {
            var window = RunaRecords().FirstOrDefault(r => r.Key == "wall.window");
            Check("stack 2: step 1's window is there to start from", window != null);
            if (window == null) yield break;
            var ready = new Outcome();
            // Beside the opening, so that the view ends on the wall itself.
            var from = new Vector3(1.6f, 5f, -9f);
            var aim = new Vector3(1.6f, 5f, 0f);
            yield return RundHold(p, "wall.window", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skFree, from, aim, "stack 2, the same kind");
            SkPlace(p, "stack 2: a window at a window up there is red", _skFree, true, StackRules.Row, "red");
            SkSays("stack 2: and it says there's one here", RundTitle(p) == HouseMap.OneHere ? null : $"the line is '{RundTitle(p)}'");
            yield return RundHold(p, "wall.door", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skFree, from, aim, "stack 2, a doorway");
            SkPlace(p, "stack 2: a doorway there takes the window's place, yellow", _skFree, true, StackRules.Row, "yellow");
            SkSays("stack 2: the place names the window", NearChosen(p)?.Taken == window.Id ? null : $"takes '{NearChosen(p)?.Taken}'");
            yield return SkPress(p, new List<string>());
            var now = RunaItem(window.Id);
            SkSays("stack 2: the window's record is a doorway up there",
                now?.Key != "wall.door" ? RundSays(now) : StackRules.At(now.Pos[1] - _skFree.y, StackRules.Row));
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
        }

        private IEnumerator SkPast(ModPlayer p)
        {
            var ready = new Outcome();
            yield return SkPlant("stack, the low house", _skAt, StackRules.Low(), ready);
            if (ready.Ok) yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skAt, new Vector3(-2f, 10f, -8f), new Vector3(-2f, 0f, 0f), "stack 3, over the near wall");
            SkPlace(p, "stack 3: looking over the near wall, the inner edge is chosen", _skAt, false, 0f, "green");
            var s = NearChosen(p);
            SkSays("stack 3: it is the edge in the middle", s != null && Mathf.Abs(s.Pos[2] - _skAt.z) < 0.1f ? null : RundPlace(s));
            yield return SkView(p, _skAt, new Vector3(-2f, 8f, -11f), new Vector3(-2f, 3.7f, -4.1f), "stack 3, the near wall's top");
            SkPlace(p, "stack 3: looking at the near wall's top, the place on top", _skAt, true, StackRules.Row, "green");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
        }

        // ------------------------------------------------------------------ 4: the second row and the roof

        private IEnumerator SkRoof(ModPlayer p)
        {
            var ready = new Outcome();
            yield return SkPlant("stack, six on top", _skAt, StackRules.Tall(false, false), ready);
            if (!ready.Ok) yield break;
            // The other two by hand: a doorway on the south side, a window on the north.
            foreach (var (key, side) in new[] { ("wall.door", -1f), ("wall.window", 1f) })
            {
                yield return RundHold(p, key, ready);
                if (!ready.Ok) yield break;
                float x = side < 0f ? 2f : -2f;
                // From the ground up over the wall into the sky: from above, or down past it, the view means something else.
                yield return SkView(p, _skAt, new Vector3(x, 1.7f, side * 11f), new Vector3(x, 5f, side * 4.1f), "stack 4, " + key);
                SkPlace(p, $"stack 4: a {key} goes on the {(side < 0f ? "south" : "north")} wall", _skAt, true, StackRules.Row, "green");
                var made = new List<string>();
                yield return SkPress(p, made);
                var rec = made.Count == 1 ? RunaItem(made[0]) : null;
                SkSays($"stack 4: the {key} put down by hand is up there",
                    rec?.Key != key ? $"{made.Count} new, {RundSays(rec)}" : StackRules.At(rec.Pos[1] - _skAt.y, StackRules.Row));
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
            }
            yield return RundHold(p, "roof.tile", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skAt, new Vector3(-2f, 15f, -12f), new Vector3(-2f, StackRules.Lid, -2f), "stack 4, the roof");
            var s = NearChosen(p);
            SkSays("stack 4: the roof tile's place is 8.25 m up",
                s == null || s.Kind != SlotKind.Roof ? RundPlace(s) : StackRules.At(RundPoint(s.Pos).y - _skAt.y, StackRules.Lid));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            // All in red, with the four tiles: what the steps from here start from.
            yield return SkPlant("stack, the tall house", _skAt, StackRules.Tall(true, true), ready);
            if (!ready.Ok) yield break;
            _skUp = true;
            yield return SkShot(p, _skAt, new Vector3(-2f, 4.1f, -7f), new Vector3(-2f, 4.1f, -4f), 2);
            yield return SkShot(p, _skAt, new Vector3(-1.2f, 2.8f, -1.5f), new Vector3(-2f, 4.1f, -3.9f), 3);
            yield return SkShot(p, _skAt, new Vector3(5f, 5f, -11f), new Vector3(2f, 5.5f, -4f), 4);
            yield return SkShot(p, _skAt, new Vector3(-12f, 9f, -14f), new Vector3(0f, 5f, 0f), 5);
        }

        // ------------------------------------------------------------------ 5 to 8

        private IEnumerator SkLamp(ModPlayer p)
        {
            var ready = new Outcome();
            yield return RundHold(p, Shapes.LampDome, ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skAt, new Vector3(-3f, 3f, -3f), new Vector3(0.5f, 0f, 0.5f), "stack 5");
            var made = new List<string>();
            yield return SkPress(p, made);
            _skLamp = made.Count == 1 ? made[0] : null;
            SkSays("stack 5: the lamp's top is at the high roof, 8.25 m",
                made.Count != 1 ? $"{made.Count} new records, '{RundTitle(p)}'" : StackRules.At(CeilingTop(made[0]) - _skAt.y, StackRules.Lid, 0.1));
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return SetHour(LampNight);
            yield return SkShot(p, _skAt, new Vector3(-3f, 1.6f, -3f), new Vector3(1f, 5f, 1f), 6);
            yield return SetHour(LampDay);
        }

        private IEnumerator SkPaint(ModPlayer p)
        {
            var ready = new Outcome();
            yield return RundFly(p, "stack 6", ready);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            var walls = RunaRecords().Where(r => r.Key.StartsWith("wall", System.StringComparison.Ordinal)).Select(r => r.Id).ToArray();
            var upper = walls.Where(i => i.StartsWith("sk-up-", System.StringComparison.Ordinal)).ToArray();
            var lower = walls.Except(upper).ToArray();

            yield return RundCamera(p, _skAt + new Vector3(0f, 5.5f, 0f), _skAt + new Vector3(-2f, 6f, -4f), "stack 6, inside");
            yield return PtStep(p, 1);
            yield return PtColour(p, PtBlue);
            var was = SkLines();
            int steps = Overlay.UndoCount(p);
            yield return PtClick(p);
            Check("stack 6: from inside, the room step paints both rows' inner sides",
                walls.Length == 16 && walls.All(i => PtBack(i) == PtBlue) && upper.All(i => PtFront(i) != PtBlue) && lower.All(i => PtFront(i) != PtBlue),
                $"{walls.Length} walls: {PtSides(walls)}");
            yield return PtBuildMode(p);
            yield return SkShot(p, _skAt, new Vector3(2f, 3.5f, 2.5f), new Vector3(-2f, 4.2f, -4f), 8);
            var step = new Outcome();
            yield return RundFly(p, "stack 6", step);
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("stack 6: one undo takes the inside paint off",
                !step.Ok || Overlay.UndoCount(p) != steps ? $"{step.Detail}, {Overlay.UndoCount(p)} steps after {steps}" : StackRules.Same(was, SkLines()));

            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return RundCamera(p, _skAt + new Vector3(-2f, 6f, -11f), _skAt + new Vector3(-2f, 6f, -4f), "stack 6, outside");
            yield return PtStep(p, 0);
            yield return PtStep(p, 1);
            yield return PtColour(p, PtGreen);
            was = SkLines();
            steps = Overlay.UndoCount(p);
            yield return PtClick(p);
            Check("stack 6: from outside, one click paints the upper row and not the lower",
                upper.All(i => PtFront(i) == PtGreen) && lower.All(i => PtFront(i) != PtGreen), PtSides(walls));
            yield return PtBuildMode(p);
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("stack 6: one undo takes the outside paint off",
                !step.Ok || Overlay.UndoCount(p) != steps ? $"{step.Detail}, {Overlay.UndoCount(p)} steps after {steps}" : StackRules.Same(was, SkLines()));
        }

        private IEnumerator SkDoor(ModPlayer p)
        {
            const string what = "stack 7", wall = StackRules.Plain;
            var flying = new Outcome();
            yield return RundFly(p, what, flying);
            if (!flying.Ok) yield break;
            var was = SkLines();
            string before = SkWall(RunaItem(wall));
            var made = new List<string>();
            yield return DoorBackPut(p, wall, made, what);
            _store.Flush();
            var rec = RunaItem(wall);
            SkSays("stack 7: the upper wall is a doorway with the menu door in it",
                made.Count == 1 && rec?.Key == "wall.door" && rec.Was == "wall" ? null : $"{made.Count} doors, the wall '{rec?.Key}', was '{rec?.Was}'");
            if (made.Count != 1) yield break;
            var t = RundLive(wall).GameObject.transform;
            // Looked at from outside, where the wall's front points: from behind it the roof is in the way.
            yield return DoorBackDelete(p, made[0], t.position + Vector3.up * 2.5f, t.forward, what,
                t.position + Vector3.up * 3.5f + t.forward * 7f);
            yield return Wait(2f);
            _store.Flush();
            string after = SkWall(RunaItem(wall));
            SkSays("stack 7: door deleted, the wall's record is as before", before != SkWall(null) && after == before ? null : $"'{after}' for '{before}'");
            SkSays("stack 7: and nothing else is gone or changed", StackRules.Same(was, SkLines(), wall));
        }

        // What a door's coming and going must leave as it was; the line's text differs after it.
        private static string SkWall(MapItem r)
        {
            if (r == null) return "no record";
            string List(float[] v) => v == null ? "-" : Numbers(v);
            return string.Join("|", new[] { r.Key, r.Was, List(r.Hole), r.Colour, r.Colour2, List(r.Pos), List(r.Rot), List(r.Size) });
        }

        private IEnumerator SkFloor(ModPlayer p)
        {
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            yield return SkView(p, _skAt, new Vector3(1f, 1.6f, 1f), new Vector3(-2f, StackRules.Row, -2f), "stack 8");
            var s = NearChosen(p);
            SkSays("stack 8: there is a floor's place at 4.25 m",
                s == null || s.Kind != SlotKind.Upper ? RundPlace(s) : StackRules.At(RundPoint(s.Pos).y - _skAt.y, StackRules.Row));
            var was = SkLines();
            var made = new List<string>();
            yield return SkPress(p, made);
            var rec = made.Count == 1 ? RunaItem(made[0]) : null;
            SkSays("stack 8: the floor goes in at 4.25 m",
                rec?.Key != "floor" ? $"{made.Count} new, {RundSays(rec)}, '{RundTitle(p)}'" : StackRules.At(rec.Pos[1] - _skAt.y, StackRules.Row));
            SkSays("stack 8: and nothing else moves or changes", StackRules.Same(was, SkLines(), made.ToArray()));
            yield return SkShot(p, _skAt, new Vector3(-1.2f, 2.8f, -1.5f), new Vector3(-2f, 4.1f, -3.9f), 7);
        }

        // ------------------------------------------------------------------ 9 to 11

        private IEnumerator SkMove(ModPlayer p)
        {
            var flying = new Outcome();
            yield return RundFly(p, "stack 9", flying);
            if (!flying.Ok) yield break;
            var there = SkLines();
            var lost = new[] { "sk-tilews", "sk-tilewn", "sk-tilees", "sk-tileen", _skLamp ?? "(no lamp made)" }.Where(i => !there.ContainsKey(i)).ToArray();
            SkSays("stack 9: the house has its four roof tiles and its lamp", lost.Length == 0 ? null : "gone: " + string.Join(", ", lost));
            var anchor = RundLive("sk-floorws");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            Check("stack 9: the house is taken", move != null, why ?? "");
            if (move == null) yield break;
            _store.Flush();
            var was = RunaRecords().ToDictionary(r => r.Id, r => (float[])r.Pos.Clone());
            var lines = SkLines();
            var from = move.From;
            var to = from + new Vector3(0f, 0f, -12f);
            move.MoveTo(to, 90f);
            yield return Wait(1f);
            string refused = move.PutDown(x => true);
            yield return Wait(4f);
            if (refused != null) move.Cancel();
            _store.Flush();
            var wrong = was.Select(w => (w.Key, Off: RunaItem(w.Key) is MapItem r
                    ? StackRules.Off(w.Value, r.Pos, new[] { from.x, from.y, from.z }, new[] { to.x, to.y, to.z }, 90) : 999.0))
                .Where(w => w.Off > 0.05).Select(w => $"{w.Key} {w.Off:F2} m off").ToArray();
            SkSays("stack 9: every part went 12 m and turned 90 degrees, upper walls, roof and lamp too",
                refused ?? (wrong.Length == 0 ? null : string.Join(", ", wrong)), $"{was.Count} parts");
            if (refused != null) yield break;
            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(4f);
            SkSays("stack 9: one undo puts the house back", step.Ok ? StackRules.Same(lines, SkLines()) : step.Detail);
        }

        private IEnumerator SkDelete(ModPlayer p)
        {
            var was = SkLines();
            var lower = RundLive(StackRules.Lower);
            Check("stack 10: the lower wall and the one over it stand", lower != null && RundLive(StackRules.OverLower) != null);
            if (lower == null) yield break;
            bool gone;
            using (Overlay.Step(p, "Wall deleted")) gone = Overlay.Delete(lower);
            yield return Wait(3f);
            var now = SkLines();
            SkSays("stack 10: the lower wall is deleted", gone && !now.ContainsKey(StackRules.Lower) ? null : $"deleted {gone}");
            SkSays("stack 10: the upper wall stands, and nothing else changed",
                RundLive(StackRules.OverLower) == null ? "the upper wall doesn't stand" : StackRules.Same(was, now, StackRules.Lower));
        }

        private IEnumerator SkAway()
        {
            var was = SkLines();
            var ids = was.Keys.ToArray();
            int standing = ids.Count(i => RundLive(i) != null);
            yield return DoorOnFoot();
            var away = new Outcome();
            yield return Travel(CouchAt.x, CouchAt.z, () => Ground(CouchAt.x, CouchAt.z), away);
            var gone = new Outcome();
            if (away.Ok) yield return Until(() => ids.All(i => RundLive(i) == null), 40f, gone);
            SkSays("stack 11: far away, the house unloads",
                gone.Ok ? null : away.Ok ? $"{ids.Count(i => RundLive(i) != null)} of {ids.Length} still there after 40 s" : away.Detail);
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) { Check("stack 11: back on the field", false, "not back"); yield break; }
            yield return RunaWait(() => ids.Count(i => RundLive(i) != null) >= standing, 60f, "the tall house again");
            yield return Wait(3f);
            SkSays("stack 11: back, the records are the same", StackRules.Same(was, SkLines()));
            int now = ids.Count(i => RundLive(i) != null);
            SkSays("stack 11: and as many stand", now == standing && standing == ids.Length ? null : $"{now} standing, {standing} before, {ids.Length} records");
        }
    }
}
