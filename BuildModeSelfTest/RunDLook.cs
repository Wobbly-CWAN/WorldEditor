// s:look, version 0.4.0: what's seen of a marker while playing (ring and beam, by day and by night, near and far), its foam
// blocks, the rows of its window, its height up to 300 m and the course lines. Pictures "rund-look-<sheet>-<label>". The
// football map comes from the folder named by [SelfTest] TestMaps, as for s:testmaps.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string LkFlag = "24120db022d720948a0feb1e501c09b1";

        private Vector3 _lkAt;

        private IEnumerator RundLookSection()
        {
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            bool noAgain = BuildMode.NoAgain;
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            try { yield return LkRun(); }
            finally
            {
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                BuildMode.NoAgain = noAgain;
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private IEnumerator LkRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("look", at);
            if (!at.Ok) yield break;
            _lkAt = OnGround(_field + new Vector3(0f, 0f, -8f));
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("look").Clear);
            yield return Wait(8f);
            var p = Player(0);
            BuildMode.NoAgain = true;

            yield return Guard("look 1: ring and beam, near and far, by day and by night", LkLooks(p), 240f);
            yield return Guard("look 2: behind a wall", LkHidden(p), 60f);
            yield return Guard("look 3: the cost of 32 looks", LkCost(p), 90f);
            yield return Guard("look 4: foam blocks, one undo and a copy", LkBlocks(p), 240f);
            yield return Guard("look 5: the window's rows at 720p and 1080p", LkWindowRows(p), 120f);
            yield return Guard("look 6: height by the slider, found again far off", LkHigh(p), 300f);
            yield return Guard("look 7: course lines of rings", LkCourse(p), 90f);
            yield return Guard("look 8: the football map has no lines", LkFootball(p), 150f);
            yield return EndCamera();
            _rundDone = true;
        }

        // ------------------------------------------------------------------ the helpers

        // A marker to plant, with its "marker" member and name when given.
        private static void LkLine(StringBuilder to, string id, string key, Vector3 pos, Vector3 size, string marker = null, string label = null)
        {
            RundLine(to, id, key, pos, 0f, size.x, size.y, size.z, "blue");
            to.Length--;
            if (label != null) to.Append(",\"label\":\"").Append(label).Append('"');
            if (marker != null) to.Append(",\"marker\":{").Append(marker).Append('}');
            to.Append('}');
        }

        private static string LkLookAs(string look, string colour) => "\"look\":\"" + look + "\",\"lookColour\":\"" + colour + "\"";

        // The game's own camera there, outside Build Mode: markers are hidden and only their looks are drawn.
        private IEnumerator LkView(ModPlayer p, Vector3 from, Vector3 aim, string name)
        {
            KitProbe.Window(p)?.Close();
            BuildMode.CameraOf(p)?.Stop();
            yield return Look("look", from, aim, 1.5f);
            if (name != null) yield return Shot("rund-look-" + name);
        }

        private IEnumerator LkBuild(ModPlayer p, string what, Outcome result)
        {
            yield return EndCamera();
            yield return RundFly(p, what, result);
        }

        private int LkBlocksInFile() => RunaRecords().Count(r => r.Key == Overlay.FoamBlock);

        private string[] LkSides(string id) => RunaItem(id) is MapItem r ? MarkerSpec.Sides(r) ?? new string[0] : new string[0];

        // ------------------------------------------------------------------ 1: the looks

        private IEnumerator LkLooks(ModPlayer p)
        {
            var records = new StringBuilder();
            var hoop = new Vector3(4f, 4f, 0.5f);
            var flat = new Vector3(3f, 2f, 3f);
            // At the back the hoops and beams, in front what a box and a round marker have with "Ring": yellow left, blue right.
            foreach (var (colour, side) in new[] { ("yellow", -1f), ("blue", 1f) })
            {
                LkLine(records, "lk-hoop-" + colour, Shapes.MarkerRing, _lkAt + new Vector3(side * 7.5f, -1f, 0f), hoop, LkLookAs("ring", colour));
                LkLine(records, "lk-beam-" + colour, Shapes.MarkerRound, _lkAt + new Vector3(side * 2.5f, 0f, 2f), flat, LkLookAs("beam", colour));
                LkLine(records, "lk-frame-" + colour, Shapes.MarkerBox, _lkAt + new Vector3(side * 6f, 0f, -5f), flat, LkLookAs("ring", colour));
                LkLine(records, "lk-round-" + colour, Shapes.MarkerRound, _lkAt + new Vector3(side * 2f, 0f, -5f), flat, LkLookAs("ring", colour));
            }
            var ready = new Outcome();
            yield return RundPlant("look 1", records, ready);
            if (!ready.Ok) yield break;
            var aim = _lkAt + new Vector3(0f, 2f, 0f);
            foreach (var (hour, when) in new[] { (LampDay, "day"), (LampNight, "night") })
            {
                yield return SetHour(hour);
                // The far ones a little short of the reach: rings 300 m, beams 600 m.
                foreach (int far in new[] { 10, 20, 150, 290, 590 })
                    yield return LkView(p, _lkAt + new Vector3(0f, 3f + far * 0.1f, -far), far > 100 ? aim + Vector3.up * 10f : aim, $"1-{when}-{far}m");
                yield return LkView(p, _lkAt + new Vector3(-2.5f, 1.6f, 2f), _lkAt + new Vector3(-2.5f, 3f, 12f), $"1-{when}-inside-a-beam");
            }
            yield return SetHour(LampDay);
            SkSays("look 1: a mesh is made for each of the eight", MarkerLook.MeshCount >= 8 ? null : $"{MarkerLook.MeshCount} meshes", $"{MarkerLook.MeshCount}");
        }

        // ------------------------------------------------------------------ 2: behind a wall

        private IEnumerator LkHidden(ModPlayer p)
        {
            var records = new StringBuilder();
            LkLine(records, "lk-behind", Shapes.MarkerRound, _lkAt + new Vector3(0f, 0f, 8f), new Vector3(3f, 2f, 3f), LkLookAs("beam", "red"));
            RundLine(records, "lk-wall", "wall", _lkAt, 0f, 12f, 8f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("look 2", records, ready);
            if (!ready.Ok) yield break;
            yield return LkView(p, _lkAt + new Vector3(0f, 3f, -14f), _lkAt + new Vector3(0f, 7f, 0f), "2-behind-a-wall");
        }

        // ------------------------------------------------------------------ 3: cost

        private IEnumerator LkMean(List<double> into)
        {
            var times = new List<double>();
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                times.Add(FrameCost.Last[FrameCost.Markers]);
            }
            into.Add(times.Average());
        }

        private IEnumerator LkCost(ModPlayer p)
        {
            var means = new List<double>();
            // The same markers hidden and as beams: the difference is what drawing them costs.
            foreach (string look in new[] { "hidden", "beam" })
            {
                var records = new StringBuilder();
                for (int i = 0; i < 32; i++)
                    LkLine(records, "lk-cost-" + i, Shapes.MarkerRound, _lkAt + new Vector3((i % 8 - 3.5f) * 5f, 0f, i / 8 * 5f), new Vector3(3f, 2f, 3f),
                        LkLookAs(look, "green"));
                var ready = new Outcome();
                yield return RundPlant("look 3, " + look, records, ready);
                if (!ready.Ok) yield break;
                yield return LkView(p, _lkAt + new Vector3(0f, 10f, -20f), _lkAt + new Vector3(0f, 4f, 8f), look == "beam" ? "3-32-beams" : null);
                yield return Wait(2f);
                yield return LkMean(means);
            }
            double cost = means[1] - means[0];
            SkSays("look 3: drawing 32 looks takes under 0.1 ms a frame", cost < 0.1 ? null : $"{cost:F3} ms",
                $"{means[0]:F3} ms hidden, {means[1]:F3} ms as beams");
        }

        // ------------------------------------------------------------------ 4: foam blocks

        private IEnumerator LkTick(ModPlayer p, string id, float high, string what)
        {
            var at = RundPoint(RunaItem(id).Pos);
            var aim = at + Vector3.up * high;
            yield return MkWindow(p, id, aim + new Vector3(0f, 2f, -8f), aim, what);
            Check($"{what}: 'Foam blocks for vanilla' is pressed", KitProbe.Press(p, MarkerRows.SidesLabel), Rows(p));
            yield return Wait(2f);
            yield return MkClose(p);
            _store.Flush();
        }

        private IEnumerator LkBlocks(ModPlayer p)
        {
            var records = new StringBuilder();
            Vector3 ring = _lkAt + new Vector3(-7f, -1f, 0f), box = _lkAt + new Vector3(7f, 0f, 0f);
            LkLine(records, "lk-ring", Shapes.MarkerRing, ring, new Vector3(4f, 4f, 0.5f));
            LkLine(records, "lk-box", Shapes.MarkerBox, box, new Vector3(3f, 2f, 3f));
            records.Append(',').Append(RunaLine("lk-flag", LkFlag, "Flag", _lkAt));
            var ready = new Outcome();
            yield return LkBuild(p, "look 4", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("look 4", records, ready);
            if (!ready.Ok) yield break;

            // Through the ring's middle, which picks it.
            yield return LkTick(p, "lk-ring", 2f, "look 4, the ring");
            SkSays("look 4: two blocks beside the ring, both in its record", LkBlocksInFile() == 2 && LkSides("lk-ring").Length == 2 ? null
                : $"{LkBlocksInFile()} blocks, {LkSides("lk-ring").Length} in the record");
            yield return LkTick(p, "lk-box", 1f, "look 4, the box");
            var ids = LkSides("lk-box");
            SkSays("look 4: two more beside the box", LkBlocksInFile() == 4 && ids.Length == 2 ? null : $"{LkBlocksInFile()} blocks, {ids.Length} in the record");
            SkSays("look 4: they are fixed", RunaRecords().Where(r => r.Key == Overlay.FoamBlock).All(r => r.Physics == false) ? null : "one is loose");

            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("look 4: one undo takes both of the box's away", step.Ok && LkBlocksInFile() == 2 && LkSides("lk-box").Length == 0 ? null
                : $"{step.Detail}, {LkBlocksInFile()} blocks");
            yield return RunaStep(p, false, step);
            yield return Wait(2f);
            SkSays("look 4: redo brings the same two back", step.Ok && LkSides("lk-box").SequenceEqual(ids) ? null
                : $"{step.Detail}, {string.Join(", ", LkSides("lk-box"))}");

            foreach (int far in new[] { 20, 150 })
                yield return LkView(p, _lkAt + new Vector3(0f, 3f + far * 0.1f, -far), _lkAt + Vector3.up, $"4-blocks-and-flag-{far}m");

            yield return LkBuild(p, "look 4, the copy", ready);
            if (!ready.Ok) yield break;
            var aim = box + Vector3.up;
            yield return RundCamera(p, aim + new Vector3(0f, 2f, -8f), aim, "look 4, the copy");
            yield return Wait(1f);
            yield return AgainClick();
            yield return AgainArrives(p, "look 4, the copy");
            var spot = _lkAt + new Vector3(7f, 0f, 12f);
            yield return RundCamera(p, spot + new Vector3(0f, 6f, -9f), spot, "look 4, the copy put down");
            yield return Wait(1f);
            var before = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            _store.Flush();
            var copy = RunaIds().Where(i => !before.Contains(i)).Select(RunaItem).FirstOrDefault(r => r.Key == Shapes.MarkerBox);
            var own = copy == null ? new string[0] : LkSides(copy.Id);
            SkSays("look 4: the copy has two blocks of its own", own.Length == 2 && !own.Intersect(ids).Any() && LkBlocksInFile() == 6
                && LkSides("lk-box").SequenceEqual(ids) ? null : $"{own.Length} of its own, {LkBlocksInFile()} blocks in all");
            yield return MkHandEmpty(p);
            yield return RundCamera(p, _lkAt + new Vector3(0f, 10f, -18f), _lkAt + new Vector3(0f, 0f, 6f), "look 4, all");
            yield return Wait(1.5f);
            yield return Shot("rund-look-4-in-build-mode");
        }

        // ------------------------------------------------------------------ 5: the window

        private IEnumerator LkWindowRows(ModPlayer p)
        {
            var records = new StringBuilder();
            LkLine(records, "lk-rows", Shapes.MarkerBox, _lkAt, new Vector3(3f, 2f, 3f), LkLookAs("beam", "orange"));
            var ready = new Outcome();
            yield return LkBuild(p, "look 5", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("look 5", records, ready);
            if (!ready.Ok) yield break;
            var aim = _lkAt + Vector3.up;
            foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
            {
                Screen.SetResolution(w, h, h > 720 ? FullScreenMode.FullScreenWindow : Screen.fullScreenMode);
                yield return Wait(3f);
                yield return MkWindow(p, "lk-rows", aim + new Vector3(0f, 2f, -8f), aim, $"look 5, {h}p");
                MkRows(p, $"look 5, {h}p: the rows", new[] { "Height", MarkerRows.HeightLabel, MarkerRows.LookLabel, MarkerRows.LookColourLabel, MarkerRows.SidesLabel },
                    new string[0]);
                yield return Wait(1f);
                yield return Shot($"rund-look-5-rows-{h}p-top");
                var offered = new List<string>();
                for (int i = 0; i < 5; i++)
                {
                    offered.Add(KitProbe.Rows(p).FirstOrDefault(r => r.Label == MarkerRows.LookLabel)?.Value ?? "");
                    KitProbe.Move(p, MarkerRows.LookLabel, 1);
                    yield return Wait(0.5f);
                }
                SkSays($"look 5, {h}p: 'Column' and 'Race ring' are offered", offered.Contains("Column") && offered.Contains("Race ring") ? null
                    : "not among them", string.Join(", ", offered.ToArray()));
                // Further down the list, should the window not hold them all.
                Check($"look 5, {h}p: the last rows are reached", KitProbe.Focus(p, MarkerRows.SidesLabel), Rows(p));
                yield return Wait(1f);
                yield return Shot($"rund-look-5-rows-{h}p-end");
                yield return MkClose(p);
            }
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return Wait(3f);
        }

        // ------------------------------------------------------------------ 6: height

        private IEnumerator LkHigh(ModPlayer p)
        {
            var records = new StringBuilder();
            Vector3 ring = _lkAt + new Vector3(-6f, 0f, 0f), start = OnGround(_lkAt + new Vector3(6f, 0f, 0f));
            LkLine(records, "lk-high-ring", Shapes.MarkerRing, ring, new Vector3(4f, 4f, 0.5f));
            LkLine(records, "lk-high-start", Shapes.MarkerStart, start + Vector3.up * 0.02f, new Vector3(1.5f, 0.1f, 1.5f));
            var ready = new Outcome();
            yield return LkBuild(p, "look 6", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("look 6", records, ready);
            if (!ready.Ok) yield break;

            foreach (var (id, middle, what) in new[] { ("lk-high-ring", 2f, "ring"), ("lk-high-start", 0.05f, "start place") })
            {
                var ground = RundPoint(RunaItem(id).Pos);
                var near = ground + Vector3.up * middle;
                yield return MkWindow(p, id, near + new Vector3(0f, 4f, -7f), near, $"look 6, the {what} on the ground");
                int steps = Overlay.UndoCount(p);
                Check($"look 6: the {what}'s slider takes 150", KitProbe.Slide(p, MarkerRows.HeightLabel, 150f), Rows(p));
                yield return Wait(2f);
                yield return MkClose(p);
                _store.Flush();
                float? high = RundLive(id) is ModWorldObject o ? Overlay.HeightOf(o) : null;
                SkSays($"look 6: the {what} is 150 m up, as one step", high is float h && Mathf.Abs(h - 150f) < 0.5f && Overlay.UndoCount(p) == steps + 1
                    ? null : $"{high} m, {Overlay.UndoCount(p) - steps} steps", $"{high} m");

                foreach (float up in new[] { 150f, 300f })
                {
                    var aim = RundPoint(RunaItem(id).Pos) + Vector3.up * middle;
                    var eye = OnGround(new Vector3(aim.x, ground.y, aim.z - 50f)) + Vector3.up * 1.7f;
                    yield return MkWindow(p, id, eye, aim, $"look 6, the {what} {up} m up, found from the ground");
                    if (up < 300f)
                    {
                        Check($"look 6: the far {what}'s slider takes 300", KitProbe.Slide(p, MarkerRows.HeightLabel, 300f), Rows(p));
                        yield return Wait(2f);
                    }
                    yield return MkClose(p);
                    _store.Flush();
                }
                high = RundLive(id) is ModWorldObject top ? Overlay.HeightOf(top) : null;
                SkSays($"look 6: the {what} is 300 m up", high is float t && Mathf.Abs(t - 300f) < 0.5f ? null : $"{high} m", $"{high} m");

                var at = RundPoint(RunaItem(id).Pos) + Vector3.up * middle;
                yield return RundCamera(p, OnGround(new Vector3(at.x, ground.y, at.z - 50f)) + Vector3.up * 1.7f, at, $"look 6, the {what} at 300 m");
                yield return Wait(1f);
                yield return Shot("rund-look-6-" + what.Replace(' ', '-') + "-300m-from-the-ground");
                string was = RunaRecord(id);
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(1f);
                string said = NotifyText(LocalPc(), "Upper center") ?? "";
                SkSays($"look 6: the far {what} isn't picked up, and it says why",
                    said.Contains("Too far to carry") && BuildMode.HeldBy(p) == null && RunaRecord(id) == was ? null
                        : $"'{said}', held {Named(BuildMode.HeldBy(p))}");
            }
        }

        // ------------------------------------------------------------------ 7 and 8: course lines

        private IEnumerator LkCourse(ModPlayer p)
        {
            var records = new StringBuilder();
            for (int i = 0; i < 3; i++)
                LkLine(records, "lk-gate-" + (i + 1), Shapes.MarkerRing, _lkAt + new Vector3((i - 1) * 8f, -1f, i == 1 ? 6f : 0f), new Vector3(4f, 4f, 0.5f),
                    "\"number\":" + (i + 1), "Gate");
            var ready = new Outcome();
            yield return LkBuild(p, "look 7", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("look 7", records, ready);
            if (!ready.Ok) yield break;
            int lines = MarkerHand.Lines(MarkerShow.Points(null)).Count;
            SkSays("look 7: rings 1 to 3 without a tag have two lines", lines == 2 ? null : $"{lines} lines");
            yield return RundCamera(p, _lkAt + new Vector3(0f, 12f, -18f), _lkAt + new Vector3(0f, 1f, 3f), "look 7");
            yield return Wait(1.5f);
            yield return Shot("rund-look-7-rings-1-to-3");
        }

        private IEnumerator LkFootball(ModPlayer p)
        {
            string folder = BindConfig("SelfTest", "TestMaps", "", "s:testmaps: the folder with football.wobblymap, hide-and-seek.wobblymap and roleplaying.wobblymap.").Value.Trim();
            if (folder.Length == 0) { Skip("look 8: the football map", "[SelfTest] TestMaps isn't set, so nothing of look 8 was checked"); yield break; }
            string path = Path.Combine(folder, "football.wobblymap");
            Check("look 8: the football map is in the folder named by TestMaps", File.Exists(path), $"'{folder}'");
            if (!File.Exists(path)) yield break;
            var ready = new Outcome();
            yield return LkBuild(p, "look 8", ready);
            if (!ready.Ok) yield break;
            var text = File.ReadAllText(path);
            var ids = MapFile.Parse(text).Items.Select(r => r.Id).ToList();
            bool used = UseFile(text);
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 60f, "the objects of the football map");
            Check("look 8: the football map stands", used && ids.All(i => RundLive(i) != null), $"{ids.Count(i => RundLive(i) != null)} of {ids.Count}");
            int markers = RunaRecords().Count(r => Shapes.IsMarker(r.Key)), lines = MarkerHand.Lines(MarkerShow.Points(null)).Count;
            SkSays("look 8: its markers have no lines between them", markers > 0 && lines == 0 ? null : $"{markers} markers, {lines} lines", $"{markers} markers");
            yield return RundCamera(p, new Vector3(623f, 46f, -1216f), new Vector3(623f, 13.6f, -1172f), "look 8");
            yield return Wait(1.5f);
            yield return Shot("rund-look-8-football");
        }
    }
}
