// Run D, section 4: floors on ground that isn't level. A row of eight down a slope, each as
// deep as its own ground asks, with no gap under any, in one undo step. And where the ground is higher than the floor
//: a first floor lifts itself, a next one uphill is yellow and can be put down with
// the ground showing through, Raise makes it a step, and no line names a pad button. The slope is found, and the depths
// are worked out, with the test's own rays before anything is built.
using System;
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
        /// <summary>The highest solid thing straight under a point, by a thin ray from above it; characters don't count.</summary>
        private static float? RundRay(float x, float z, float from, float down)
        {
            float? best = null;
            foreach (var h in Physics.RaycastAll(new Vector3(x, from, z), Vector3.down, down, _mask, QueryTriggerInteraction.Ignore))
                if (!Ignored(h.collider) && h.normal.y >= 0.3f && (best == null || h.point.y > best)) best = h.point.y;
            return best;
        }

        /// <summary>Highest and lowest ground at <paramref name="n"/> x n points under a 4 x 4 tile; false where a ray finds none.</summary>
        private static bool RundUnder(Vector3 top, Vector3 along, int n, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            var side = Vector3.Cross(Vector3.up, along);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    var at = top + side * (4f * i / (n - 1) - 2f) + along * (4f * j / (n - 1) - 2f);
                    var y = RundRay(at.x, at.z, top.y + 10f, 40f);
                    if (y == null) return false;
                    low = Math.Min(low, y.Value);
                    high = Math.Max(high, y.Value);
                }
            return true;
        }

        private static float RundDepth(float top, float low) =>
            Mathf.Clamp((float)Math.Ceiling((top - low + 0.3f) / 0.25f - 0.001f) * 0.25f, 2.25f, 8.25f);

        /// <summary>
        /// A first tile at <paramref name="c"/> with eight places below it along <paramref name="d"/>: the ground only goes
        /// down, evenly, 2 to 7 m over the row, and rises again at once behind the first tile.
        /// </summary>
        private static bool RundSlope(Vector2 c, Vector3 d, out Vector3 top)
        {
            top = default;
            var at = new Vector3(c.x, 0f, c.y);
            var first = Ground(c.x, c.y);
            var end = Ground(c.x + d.x * 32f, c.y + d.z * 32f);
            if (first == null || end == null) return false;
            float drop = first.Value.y - end.Value.y;
            if (drop < 3f || drop > 6.5f) return false;
            var side = Vector3.Cross(Vector3.up, d);
            float height = first.Value.y + 10f;
            foreach (float off in new[] { -2f, 0f, 2f })
            {
                float? last = null;
                for (float s = -6f; s <= 34f; s += 1f)
                {
                    var q = at + d * s + side * off;
                    var y = RundRay(q.x, q.z, height, 40f);
                    if (y == null || last != null && (y > last + 0.02f || last - y > 0.6f)) return false;
                    last = y;
                }
            }
            if (!RundUnder(new Vector3(c.x, first.Value.y, c.y), d, 3, out _, out float high)) return false;
            top = new Vector3(c.x, high + 0.05f, c.y);
            var behind = RundRay(c.x - d.x * 6f, c.y - d.z * 6f, height, 40f);
            if (behind == null || behind < top.y + 0.1f) return false;
            // The lowest place of the row must still be within a floor's depth.
            return RundUnder(new Vector3(c.x + d.x * 32f, top.y, c.y + d.z * 32f), d, 3, out float low, out _) && top.y - low + 0.3f <= 8f;
        }

        private IEnumerator RundGround()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 4", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var ready = new Outcome();

            // ---- a slope is looked for round a few places ----
            Vector3 top = default, down = default;
            bool found = false;
            foreach (var centre in new[] { new Vector2(625f, -1171.9f), new Vector2(315f, 197f), new Vector2(500f, -800f), new Vector2(200f, -300f), new Vector2(-300f, 200f) })
            {
                if (found) break;
                BuildMode.CameraOf(p)?.Stop();
                var reached = new Outcome();
                yield return Travel(centre.x, centre.y, () => Ground(centre.x, centre.y), reached);
                if (!reached.Ok) { Info($"[rund 4] {centre} isn't reached: {reached.Detail}"); continue; }
                int tried = 0;
                for (float x = -96f; x <= 96f && !found; x += 6f)
                    for (float z = -96f; z <= 96f && !found; z += 6f)
                    {
                        for (int i = 0; i < 4 && !found; i++)
                        {
                            var d = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }[i];
                            if (!RundSlope(centre + new Vector2(x, z), d, out top)) continue;
                            down = d;
                            found = true;
                        }
                        if (++tried % 40 == 0) yield return null;
                    }
                Info($"[rund 4] {tried} places tried round {centre}: {(found ? "a slope at " + top.ToString("F1") + " down " + down : "no slope")}");
            }
            Check("rund 4: there is a slope for a row of eight", found);
            if (found) yield return RundRow(p, top, down);
            bool row = _rundDone;
            _rundDone = false;

            // ---- a tile high over open ground: the place beside it is too deep for a floor ----
            yield return RundOpenGround("rund 4, high", at);
            if (!at.Ok) yield break;
            var under = OnGround(_field + new Vector3(0f, 0f, 12f));
            var high = under + Vector3.up * 9.5f;
            var lines = new System.Text.StringBuilder();
            RundFloorLine(lines, "st-rund4-high", high);
            yield return RundPlant("rund 4, high", lines, at);
            if (!at.Ok) yield break;
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            yield return RundView(p, high + Vector3.right * 4f, high, high.y + 8f);
            yield return RundRefused(p, "Too steep here.", "rund 4, beside a tile 9.5 m up");

            // ---- a loose floor lowered into the ground with D-pad down ----
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return RundOpenGround("rund 4, low", at);
            if (!at.Ok) yield break;
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            var spot = OnGround(_field + new Vector3(0f, 0f, 12f));
            yield return FlyTo(p, spot + new Vector3(0f, 6f, -7f));
            yield return LookAt(p, spot);
            yield return Wait(1f);
            Check("rund 4: before it's lowered the loose floor is fine", RundOutline(p) == "green", $"{RundOutline(p)}, '{RundTitle(p)}'");
            for (int i = 0; i < 10; i++) yield return Tap(p, ModFlyButton.Lower);
            yield return Wait(1f);
            yield return RundLowered(p);
            _rundDone = row && _rundDone;
        }

        private const string RundPokes = "The ground comes through the floor here.";

        /// <summary>Lowered 1 m, the floor stops while one point of the ground still shows, and can be put down.</summary>
        private IEnumerator RundLowered(ModPlayer p)
        {
            _rundDone = false;
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("rund 4: the lowered floor is in the hand", false); yield break; }
            var at = held.GameObject.transform.position;
            if (!RundGroundUnder(at, held.GameObject.transform.forward, held.GameObject, out float low, out float high))
            {
                Check("rund 4: there is ground under the lowered floor", false);
                yield break;
            }
            string outline = RundOutline(p), line = RundTitle(p);
            Check("rund 4: a floor lowered 1 m stops at the ground, not refused", outline != "red" && at.y >= low - 0.01f && at.y <= high + 0.1f,
                $"top {at.y:F3}, ground {low:F3} to {high:F3}, outline {outline}, '{line}'");
            Check("rund 4: yellow there says the ground comes through", outline != "yellow" || line == RundPokes, $"outline {outline}, '{line}'");
            RundNoPadWords(p, "rund 4, lowered");
            var before = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            int added = RunaIds().Count(i => !before.Contains(i));
            Check("rund 4: and it can be put down", added == 1, $"{added} new records");
            _rundDone = added == 1;
        }

        /// <summary><see cref="RundUnder"/> at 9 x 9 points, not counting what is in the hand.</summary>
        private static bool RundGroundUnder(Vector3 top, Vector3 along, GameObject held, out float low, out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            along = Flat(along);
            var side = Vector3.Cross(Vector3.up, along);
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 9; j++)
                {
                    var at = top + side * (0.5f * i - 2f) + along * (0.5f * j - 2f);
                    float? best = null;
                    foreach (var h in Physics.RaycastAll(new Vector3(at.x, top.y + 10f, at.z), Vector3.down, 40f, _mask, QueryTriggerInteraction.Ignore))
                        if (!Ignored(h.collider) && h.normal.y >= 0.3f && !h.collider.transform.IsChildOf(held.transform) && (best == null || h.point.y > best))
                            best = h.point.y;
                    if (best == null) return false;
                    low = Math.Min(low, best.Value);
                    high = Math.Max(high, best.Value);
                }
            return true;
        }

        /// <summary>The player is on keyboard and mouse, and neither the hint bar's line nor the banner names a pad button.</summary>
        private void RundNoPadWords(ModPlayer p, string what)
        {
            var last = LocalPc().GetPlayerControllerInputManager()?.GetRewiredPlayer()?.controllers.GetLastActiveController();
            Check($"{what}: the player is on keyboard and mouse", last == null || last.type != Rewired.ControllerType.Joystick, last?.type.ToString() ?? "no input yet");
            var lines = new[] { RundTitle(p), NotifyText(LocalPc(), "Upper center") ?? "" };
            var pad = lines.Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\b(D-pad|LB|RB|LT|RT|bumper|trigger|stick|Hold A|Press A|Press B)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray();
            Check($"{what}: no line names a pad button", pad.Length == 0, string.Join(" | ", lines));
        }

        /// <summary>A loose first floor aimed at the slope: it lifts itself over the highest ground under it.</summary>
        private IEnumerator RundLift(ModPlayer p, Vector3 top, Vector3 down)
        {
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            var spot = OnGround(top + down * 16f);
            yield return FlyTo(p, spot - down * 6f + Vector3.up * 7f);
            yield return LookAt(p, spot);
            yield return Wait(1f);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("rund 4: the first floor on the slope is in the hand", false); yield break; }
            var at = held.GameObject.transform.position;
            if (!RundGroundUnder(at, held.GameObject.transform.forward, held.GameObject, out float low, out float high))
            {
                Check("rund 4: there is ground under the first floor on the slope", false);
                yield break;
            }
            Check("rund 4: a first floor on a slope lifts itself over its ground, green",
                RundOutline(p) == "green" && at.y >= high - 0.02f && at.y <= high + 0.6f && at.y > spot.y + 0.1f,
                $"top {at.y:F3}, looked at {spot.y:F3}, ground {low:F3} to {high:F3}, outline {RundOutline(p)}, '{RundTitle(p)}'");
            RundNoPadWords(p, "rund 4, the first floor");
            yield return Shot("rund-toohigh-lift");
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var added = RunaIds().Where(i => !before.Contains(i)).Select(RunaItem).ToList();
            var r = added.Count == 1 ? added[0] : null;
            Check("rund 4: it is put down there, deep enough for its lowest ground",
                r != null && r.Pos != null && r.Size != null && Mathf.Abs(r.Pos[1] - at.y) <= 0.05f && r.Pos[1] - r.Size[1] <= low + 0.01f
                    && Overlay.UndoCount(p) == steps + 1,
                $"{added.Count} new, {RundSays(r)}, ground from {low:F3}");
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(2f);
            Check("rund 4: undo takes it away", done.Ok && RunaIds().SetEquals(before), done.Detail);
        }

        /// <summary>
        /// The place uphill of the planted floor, its ground <paramref name="high"/> over it: yellow, a step with Raise, and
        /// flush with the planted one with the ground showing through. Both are put down and taken back.
        /// </summary>
        private IEnumerator RundUphill(ModPlayer p, Vector3 top, Vector3 down, float low, float high)
        {
            var behind = top - down * 4f;
            Check("rund 4: at the place uphill the ground is over the planted floor, not over all of it",
                high >= top.y + 0.02f && low <= top.y - 0.02f, $"floor {top.y:F3}, ground {low:F3} to {high:F3}");
            var from = top + down * 3f + Vector3.up * 8f;
            var there = new Outcome();
            foreach (bool step in new[] { true, false })
            {
                var ready = new Outcome();
                yield return RundHold(p, "floor", ready);
                if (!ready.Ok) yield break;
                yield return FlyTo(p, from);
                yield return LookAt(p, behind);
                var wanted = behind;
                yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, wanted) < 0.01f, 5f, there);
                Check("rund 4: the place uphill is offered, yellow, saying the ground comes through",
                    there.Ok && RundOutline(p) == "yellow" && RundTitle(p) == RundPokes,
                    $"there {there.Ok}, outline {RundOutline(p)}, '{RundTitle(p)}'");
                if (!there.Ok) yield break;
                if (step)
                {
                    RundNoPadWords(p, "rund 4, uphill");
                    yield return Shot("rund-toohigh-words");
                    yield return Tap(p, ModFlyButton.Raise);
                    wanted = behind + Vector3.up * 0.25f;
                    yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, wanted) < 0.01f, 5f, there);
                    var held = BuildMode.HeldBy(p);
                    Check("rund 4: Raise makes that floor a step of 25 cm", there.Ok, $"{held?.GameObject.transform.position:F3}, wanted {wanted:F3}");
                    if (!there.Ok) yield break;
                    yield return Shot("rund-toohigh-step");
                }
                var before = RunaIds();
                int steps = Overlay.UndoCount(p);
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(2f);
                var added = RunaIds().Where(i => !before.Contains(i)).Select(RunaItem).ToList();
                var r = added.Count == 1 ? added[0] : null;
                Check(step ? "rund 4: the step is put down" : "rund 4: flush with the planted floor it is put down, the ground showing through",
                    r != null && r.Pos != null && Vector3.Distance(RundPoint(r.Pos), wanted) <= 0.001f && Overlay.UndoCount(p) == steps + 1
                        && (step || high > r.Pos[1]),
                    $"{added.Count} new, {RundSays(r)}, ground to {high:F3}");
                if (!step) yield return Shot("rund-toohigh-uphill");
                var done = new Outcome();
                yield return RunaStep(p, true, done);
                yield return Wait(2f);
                Check("rund 4: undo takes it away", done.Ok && RunaIds().SetEquals(before), done.Detail);
                // Looked away, so the next aim at the place is a new one.
                yield return LookAt(p, top + down * 12f);
                yield return Wait(0.5f);
            }
        }

        /// <summary>A tile is planted at the head of the slope and a row of eight pulled down from the place below it.</summary>
        private IEnumerator RundRow(ModPlayer p, Vector3 top, Vector3 down)
        {
            var at = new Outcome();
            BuildMode.CameraOf(p)?.Stop();
            yield return OverField(OnGround(top - down * 9f), at);
            if (!at.Ok) yield break;
            // Worked out before anything stands there.
            var places = Enumerable.Range(1, 8).Select(k => top + down * (4f * k)).ToArray();
            var depths = new float[8];
            var lowest = new float[8];
            for (int k = 0; k < 8; k++)
            {
                bool nine = RundUnder(places[k], down, 3, out float low, out _);
                bool many = RundUnder(places[k], down, 9, out float least, out _);
                if (!nine || !many) { Check($"rund 4: there is ground under place {k + 1}", false); yield break; }
                depths[k] = RundDepth(top.y, low);
                lowest[k] = least;
            }
            Info("[rund 4] depths expected: " + string.Join(" ", depths.Select(d => d.ToString("F2")).ToArray()));
            if (!RundUnder(top - down * 4f, down, 9, out float upLow, out float upHigh)) { Check("rund 4: there is ground under the place uphill", false); yield break; }
            yield return RundLift(p, top, down);

            var lines = new System.Text.StringBuilder();
            float yaw = Yaw(down);
            RundFloorLine(lines, "st-rund4-top", top, yaw);
            yield return RundPlant("rund 4, the slope", lines, at);
            if (!at.Ok) yield break;
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;

            // Uphill of the first tile the ground is over its top.
            yield return RundUphill(p, top, down, upLow, upHigh);
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;

            var eye = places[0] - down * 6f + Vector3.up * 7f;
            yield return FlyTo(p, eye);
            yield return LookAt(p, places[0]);
            yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, places[0]) < 0.01f, 5f, at);
            Check("rund 4: the floor in the hand stands below the planted one, outlined green", at.Ok && RundOutline(p) == "green",
                $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            if (!at.Ok) yield break;

            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            yield return Frames(3);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.8f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            var way = places[7] - CameraAt(p);
            var now = BuildMode.CameraOf(p).Aim.direction;
            KitProbe.FlyPress(p, ModFlyButton.Use);
            KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(now), Yaw(way)) / 5f, -(Pitch(way) - Pitch(now)) / 5f));
            yield return null;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            yield return Shot("rund-slope-row");
            KitProbe.FlyPress(p, ModFlyButton.Use);
            yield return Wait(3f);   // let go
            var added = RunaIds().Where(i => !before.Contains(i)).Select(RunaItem).ToList();
            Check("rund 4: holding A and looking down the slope lays eight floors in one undo step", added.Count == 8 && Overlay.UndoCount(p) == steps + 1,
                $"{added.Count} new, {Overlay.UndoCount(p)} steps after {steps}, '{RundTitle(p)}'");
            var wrong = new List<string>();
            var gaps = new List<string>();
            for (int k = 0; k < 8; k++)
            {
                var r = added.FirstOrDefault(a => a.Pos != null && Vector3.Distance(RundPoint(a.Pos), places[k]) <= 0.001f);
                if (r == null || r.Key != "floor" || r.Size == null) { wrong.Add($"place {k + 1} empty"); continue; }
                if (Mathf.Abs(r.Size[0] - 4f) > 0.001f || Mathf.Abs(r.Size[2] - 4f) > 0.001f || Mathf.Abs(r.Size[1] - depths[k]) > 0.001f)
                    wrong.Add($"place {k + 1} {r.Size[1]:F2} deep for {depths[k]:F2}");
                if (r.Pos[1] - r.Size[1] > lowest[k]) gaps.Add($"place {k + 1}: {r.Pos[1] - r.Size[1] - lowest[k]:F2} m");
            }
            Check("rund 4: each floor of the row is in its place and as deep as its ground asks", wrong.Count == 0, string.Join(", ", wrong.ToArray()));
            Check("rund 4: no floor of the row has a gap under it (81 rays each)", added.Count == 8 && wrong.Count == 0 && gaps.Count == 0,
                string.Join(", ", gaps.ToArray()));
            yield return FlyTo(p, places[3] + Vector3.Cross(Vector3.up, down) * 16f + Vector3.up * 3f);
            yield return LookAt(p, places[3] + Vector3.down * 2f);
            yield return Wait(1f);
            yield return Shot("rund-slope-side");
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(2f);
            var left = RunaIds();
            Check("rund 4: one undo takes the whole row", done.Ok && left.SetEquals(before), $"{done.Detail}; {left.Count} records, {before.Count} before the row");
            _rundDone = true;
        }
    }
}
