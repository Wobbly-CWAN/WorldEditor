// s:paint, part 5: time per frame with a 500-part house, against fixed limits. A miss is a FAIL to
// report. Times are PaintMode.Cost (the mode's own step), the hud's and TargetsOf's own stopwatches, and the frame time.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
        private static readonly List<(int Step, float Ms, bool Gc)> PcSets = new List<(int, float, bool)>();
        private static int _pcSetGc;
        private static double _pcHudMs;
        private static bool _pcHudDrew;

        private static void PcSetStart(out long __state)
        {
            _pcSetGc = GC.CollectionCount(0);
            __state = Stopwatch.GetTimestamp();
        }

        private static void PcSetEnd(long __state, int __1) => PcSets.Add((__1, PcMs(__state), GC.CollectionCount(0) != _pcSetGc));

        private static void PcHudStart(out long __state) => __state = Stopwatch.GetTimestamp();

        private static void PcHudEnd(long __state) => _pcHudMs += PcMs(__state);

        private static void PcHudPlaced() => _pcHudDrew = true;

        private static float PcMs(long since) => (float)((Stopwatch.GetTimestamp() - since) * 1000.0 / Stopwatch.Frequency);

        /// <summary>Times, and which of them had a garbage collection in them.</summary>
        private sealed class PcList : List<float>
        {
            internal readonly List<bool> Gc = new List<bool>();

            internal void Add(float ms, bool gc)
            {
                Add(ms);
                Gc.Add(gc);
            }
        }

        /// <summary>One entry per frame sampled.</summary>
        private sealed class PcRun
        {
            internal readonly PcList Mode = new PcList(), Recolour = new PcList(), Frame = new PcList(),
                HudDrawn = new PcList(), HudSame = new PcList(), Moved = new PcList(), Wrote = new PcList();
        }

        private static PcList PcSetsOf(int step)
        {
            var ms = new PcList();
            foreach (var set in PcSets)
                if (set.Step == step) ms.Add(set.Ms, set.Gc);
            return ms;
        }

        // Before a measured block: what was made getting here is collected now, not in the block.
        private IEnumerator PcClean()
        {
            GC.Collect();
            yield return Frames(3);
        }

        private IEnumerator PcSample(ModPlayer p, PcRun run, float seconds, int frames, Action<float> input = null, Func<bool> done = null)
        {
            float began = Time.unscaledTime;
            var last = PtSession(p)?.Paint.Aimed;
            for (int n = 0; n < frames || Time.unscaledTime - began < seconds; n++)
            {
                input?.Invoke(Time.unscaledTime - began);
                _pcHudMs = 0;
                _pcHudDrew = false;
                int saves = _ptSaves, collected = GC.CollectionCount(0);
                yield return null;
                float ms = (float)PaintMode.Cost.Last;
                bool gc = GC.CollectionCount(0) != collected;
                run.Mode.Add(ms, gc);
                run.Recolour.Add((float)FrameCost.Last[FrameCost.Recolour], gc);
                run.Frame.Add(Time.unscaledDeltaTime * 1000f, gc);
                (_pcHudDrew ? run.HudDrawn : run.HudSame).Add((float)_pcHudMs, gc);
                var aimed = PtSession(p)?.Paint.Aimed;
                if (aimed != last) run.Moved.Add(ms, gc);
                last = aimed;
                if (_ptSaves != saves) run.Wrote.Add(ms, gc);
                if (done != null && done()) break;
            }
        }

        private static string PcSpread(PcList ms)
        {
            if (ms.Count == 0) return "no frames";
            var s = ms.OrderBy(x => x).ToList();
            int collected = ms.Gc.Count(x => x);
            bool worst = ms.Gc[ms.IndexOf(s[s.Count - 1])];
            return $"median {s[s.Count / 2]:F3}, 95th {s[(int)((s.Count - 1) * 0.95f)]:F3}, worst {s[s.Count - 1]:F3} ms of {s.Count}"
                + (collected == 0 ? "" : $", {collected} with a collection{(worst ? ", the worst one of them" : "")}");
        }

        private void PcRow(string what, PcList ms, float limit, float at = 1f)
        {
            float got = ms.Count == 0 ? -1f : ms.OrderBy(x => x).ElementAt((int)((ms.Count - 1) * at));
            string which = at >= 1f ? "worst" : at > 0.6f ? "95th" : "median";
            Check($"paint 5: {what}: {which} within {limit} ms", ms.Count > 0 && got <= limit, PcSpread(ms));
        }

        /// <summary>A "from nothing" row's single samples in the order taken; * marks one with a garbage collection in it.</summary>
        private void PcSamples(string what, PcList ms) =>
            Info($"[paint] 5 samples, {what}, ms in order (* a collection): "
                + string.Join(" ", ms.Select((m, i) => m.ToString("F2") + (ms.Gc[i] ? "*" : "")).ToArray()));

        // The PC's load, to tell a loaded run from a slow mod. Under Proton the host's /proc is on drive Z:.
        private void PcLoad(string when)
        {
            string load = "not readable";
            foreach (var path in new[] { "/proc/loadavg", @"Z:\proc\loadavg" })
                try
                {
                    string read = File.ReadAllText(path).Trim();
                    if (read.Length == 0) continue;
                    load = read;
                    break;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            Info($"[paint] 5 load average at the {when} of the cost part, {DateTime.Now:HH:mm:ss}: {load}");
        }

        private IEnumerator PaintCost(ModPlayer p)
        {
            // The cost is the mode's alone: a second player's painting would be in the same frames.
            for (int i = 0; i < 3 && LocalPcs().Count > 1; i++)
            {
                var left = new Outcome();
                yield return DropLocalPlayer(left);
                yield return Wait(2f);
            }
            bool alone = LocalPcs().Count == 1 && BuildMode.All.Count() <= 1;
            Check("paint 5: one player, one painting session", alone, $"{LocalPcs().Count} players, {BuildMode.All.Count()} sessions");
            if (!alone) yield break;
            PcLoad("begin");
            var harmony = new Harmony("cwan.buildmodeselftest.paintcost");
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            try
            {
                var clock = new HarmonyMethod(typeof(SelfTest), nameof(PcSetStart));
                harmony.Patch(AccessTools.Method(typeof(Overlay), "TargetsOf"), prefix: clock,
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(PcSetEnd)));
                var hud = typeof(BuildMode).Assembly.GetType("BuildModeMod.PaintHud");
                harmony.Patch(AccessTools.Method(hud, "Show"), prefix: new HarmonyMethod(typeof(SelfTest), nameof(PcHudStart)),
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(PcHudEnd)));
                harmony.Patch(AccessTools.Method(hud, "Place"), prefix: new HarmonyMethod(typeof(SelfTest), nameof(PcHudPlaced)));
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Info("[paint] bypass: the cost part moves the camera by writing its position every frame");

                yield return Guard("paint 5: a small house", PcSmall(p), 90f);
                var ready = new Outcome();
                yield return PcHouse(p, "paint 5", ready);
                if (!ready.Ok) yield break;
                yield return Guard("paint 5: idle and the aim moving", PcIdle(p), 420f);
                yield return Guard("paint 5: the whole building", PcBuilding(p), 180f);
                yield return Guard("paint 5: one tile's click and a sweep", PcSweeps(p), 420f);
                yield return Guard("paint 5: two-sided against plain", PcTwoSided(p), 240f);
            }
            finally
            {
                harmony.UnpatchSelf();
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
                PcLoad("end");
            }
        }

        // ------------------------------------------------------------------ the houses

        // 40 by 40 m, three storeys of 100 floors and 60 walls (the outer 40, and a cross of 20 inside), 20 roofs: 500.
        private static float PcAt(int i) => -18f + 4f * i;

        private IEnumerator PcHouse(ModPlayer p, string tag, Outcome result)
        {
            result.Ok = false;
            yield return PtBuildMode(p);
            if (!UseFile(RundEmpty())) yield break;
            yield return Wait(2f);
            // North of the character, who stands at the field: the camera stays within 80 m of it.
            _ptAt = RundBare(_field + new Vector3(0f, 0f, 26f)) + Vector3.up * 0.3f;
            var records = new StringBuilder();
            for (int s = 0; s < 3; s++)
            {
                float y = 4f * s;
                for (int i = 0; i < 10; i++)
                {
                    for (int j = 0; j < 10; j++) RundFloorLine(records, $"pc-f{s}-{i}-{j}", _ptAt + new Vector3(PcAt(i), y, PcAt(j)));
                    void Wall(string side, float x, float z, float yaw) =>
                        RundLine(records, $"pc-{side}{s}-{i}", "wall", _ptAt + new Vector3(x, y, z), yaw, 4f, 4f, 0.25f);
                    Wall("s", PcAt(i), -20f, 180f);
                    Wall("n", PcAt(i), 20f, 0f);
                    Wall("w", -20f, PcAt(i), 270f);
                    Wall("e", 20f, PcAt(i), 90f);
                    Wall("mx", 0f, PcAt(i), 90f);
                    Wall("mz", PcAt(i), 0f, 0f);
                }
            }
            for (int i = 0; i < 20; i++)
                RundLine(records, "pc-r" + i, "roof", _ptAt + new Vector3(PcAt(i % 10), 12f, PcAt(i / 10)), 0f, 4f, 3f, 4f);
            float began = Time.unscaledTime;
            if (!UseFile(WithRecords(RundBaseText(), records))) yield break;
            var ids = RunaRecords().Select(r => r.Id).ToList();
            int stand = 0;
            yield return RunaWait(() =>
            {
                while (stand < ids.Count && RundLive(ids[stand]) != null) stand++;
                return stand == ids.Count;
            }, 180f, "the 500 parts");
            yield return Wait(3f);
            result.Ok = ids.Count == 500 && stand == ids.Count;
            Check($"{tag}: the 500-part house stands", result.Ok, $"{stand} of {ids.Count} after {Time.unscaledTime - began:F0} s");
        }

        /// <summary>The camera 5 m south of the house's south face, at this place along it.</summary>
        private void PcSouth(ModPlayer p, float x, float y)
        {
            if (BuildMode.CameraOf(p) != null) PtPlace(p, _ptAt + new Vector3(x, y, -25f));
        }

        private IEnumerator PcFaceSouth(ModPlayer p, float x, float y)
        {
            yield return RundCamera(p, _ptAt + new Vector3(x, y, -25f), _ptAt + new Vector3(x, y, -20f), "paint 5, the south face");
        }

        private IEnumerator PcSky(ModPlayer p)
        {
            yield return LookAt(p, BuildMode.CameraOf(p).Aim.origin + new Vector3(0f, 10f, -3f));
        }

        // ------------------------------------------------------------------ the measures

        private IEnumerator PcSmall(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtHouse("paint 5, small", ready);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtLook(p, new Vector3(-4f, 2f, 0f), new Vector3(-8f, 2f, -2f), "the small house's room");
            yield return PtCell(p, 1);
            foreach (int step in new[] { 1, 2 })
            {
                yield return PtStep(p, 0);
                PcSets.Clear();
                yield return PtStep(p, step);
                yield return Wait(1f);
                var small = PcSetsOf(step);
                string row = $"a small house, {(step == 1 ? "room" : "building")} worked out";
                PcSamples(row, small);
                PcRow(row, small, 2f);
            }
        }

        private IEnumerator PcIdle(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtCell(p, 1);
            Info("[paint] 5 the room rows are taken from outside: the set is the outside of the joined walls on the pointed storey");
            foreach (int step in new[] { 0, 1, 2 })
            {
                string name = step == 0 ? "this tile" : step == 1 ? "room" : "building";
                yield return PcFaceSouth(p, PcAt(3), 2f);
                yield return PtStep(p, step);
                yield return Wait(2f);
                yield return PcClean();
                var idle = new PcRun();
                yield return PcSample(p, idle, 0f, 300);
                PcRow($"pointing, nothing changes, {name}", idle.Mode, 0.15f, 0.95f);
                if (idle.HudSame.Count > 0) PcRow($"the hud in frames without a redraw, {name}", idle.HudSame, 0.05f, 0.95f);
                Info($"[paint] 5 idle {name}: frame {PcSpread(idle.Frame)}; {RundOutlined(p)} outlined");

                // The aim goes wall by wall along the face, resting on each; the map of the house is kept.
                PcSets.Clear();
                yield return PcClean();
                var moving = new PcRun();
                int builds = Overlay.PaintMapBuilds;
                for (int i = 0; i < 10; i++)
                {
                    PcSouth(p, PcAt(i), 2f);
                    yield return PcSample(p, moving, 0.6f, 20);
                }
                builds = Overlay.PaintMapBuilds - builds;
                Info($"[paint] 5 aim moving, {name}: all frames {PcSpread(moving.Mode)}; frames where the aim moved {PcSpread(moving.Moved)}");
                if (step == 0) PcRow("the aim moves to a new thing, this tile", moving.Moved, 1f);
                else
                {
                    Info($"[paint] 5 {name} along one face, map kept: worked out {PcSpread(PcSetsOf(step))}; {builds} maps built");
                    // A map is good for 10 m round where it was made: one for every 10 m of the face begun, and one more.
                    int most = (int)Math.Ceiling((PcAt(9) - PcAt(0)) / 10f) + 1;
                    Check($"paint 5: {name} along one face: at most {most} maps are built", builds <= most, $"{builds} built");
                }
                if (moving.HudDrawn.Count > 0) PcRow($"a frame in which the hud is redrawn, {name}", moving.HudDrawn, 1.5f);
                if (step == 0) continue;

                // Every wall of the face, three storeys, each worked out from nothing.
                Info("[paint] bypass: the kept map and Paint Mode's sets are forgotten by a call before each move");
                PcSets.Clear();
                yield return PcClean();
                var fresh = new PcRun();
                for (int s = 0; s < 3; s++)
                    for (int i = 0; i < 10; i++)
                    {
                        Overlay.ForgetPaintMap();
                        PaintMode.Changed();
                        PcSouth(p, PcAt(i), 2f + 4f * s);
                        yield return PcSample(p, fresh, 0.6f, 20);
                    }
                var sets = PcSetsOf(step);
                Check($"paint 5: {name} from nothing: worked out at every wall", sets.Count >= 25, $"{sets.Count} times");
                PcSamples($"{name} from nothing", sets);
                // The worst-case limit: one frame, so that no stutter shows.
                PcRow($"{name} worked out from nothing, 500 parts (worst case allowed: 16 ms, one frame)", sets, 16f);
            }
        }

        // Step "building": worked out once, colours filling in, the outline held, the click, the previews taken off.
        private IEnumerator PcBuilding(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtCell(p, 1);
            yield return PcFaceSouth(p, PcAt(4), 2f);
            PcSets.Clear();
            yield return PtStep(p, 2);
            yield return PcSky(p);
            yield return Wait(3f);
            var st = PtSession(p).Paint;
            yield return LookAt(p, _ptAt + new Vector3(PcAt(4), 2f, -20f));
            yield return PcClean();
            var filling = new PcRun();
            yield return PcSample(p, filling, 3f, 300);
            PcRow("building worked out, 500 parts", PcSetsOf(2), 8f);
            Info($"[paint] 5 filling in: {st.Set?.Targets.Count ?? -1} targets, {st.Shown.Count} shown, {RundOutlined(p)} outlined; "
                + $"mode {PcSpread(filling.Mode)}; recolour {PcSpread(filling.Recolour)}; frame {PcSpread(filling.Frame)}");
            PcRow("colours filling in on a big set", filling.Mode, 2.5f);

            yield return PcClean();
            var held = new PcRun();
            yield return PcSample(p, held, 0f, 300);
            Info($"[paint] 5 the outline of the whole building held, {RundOutlined(p)} outlined: mode {PcSpread(held.Mode)}; frame {PcSpread(held.Frame)}");

            yield return PtColour(p, PtGreen);
            yield return Wait(3f);
            yield return PcClean();
            var click = new PcRun();
            yield return PcSample(p, click, 2f, 60, t => { if (t < 0.1f) KitProbe.FlyPress(p, ModFlyButton.Use); });
            Info($"[paint] 5 the click on building: mode {PcSpread(click.Mode)}; with the file write {PcSpread(click.Wrote)}; frame {PcSpread(click.Frame)}");
            PcRow("one click on building, 500 parts", click.Mode, 30f);
            Check("paint 5: the click on building painted the house's outside", click.Wrote.Count >= 1 && PtFront("pc-s0-0") == PtGreen,
                $"{click.Wrote.Count} frames wrote, {PtSides("pc-s0-0", "pc-n2-9")}");

            // The room step from outside paints the outside too.
            yield return PtStep(p, 1);
            yield return PtColour(p, PtRed);
            yield return Wait(3f);
            yield return PcClean();
            var outside = new PcRun();
            yield return PcSample(p, outside, 2f, 60, t => { if (t < 0.1f) KitProbe.FlyPress(p, ModFlyButton.Use); });
            PcRow("one click on room from outside, 500 parts", outside.Mode, 30f);
            Check("paint 5: the click on room from outside painted this storey's outside, no inside and no other storey",
                outside.Wrote.Count >= 1 && PtFront("pc-s0-0") == PtRed && PtBack("pc-s0-0") != PtRed && PtFront("pc-s1-0") == PtGreen,
                $"{outside.Wrote.Count} frames wrote, {PtSides("pc-s0-0", "pc-s1-0", "pc-n2-9")}");
            // The row cleans up: left red, storey 0 would take nothing from the thirty red clicks further on.
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            _store.Flush();
            int left = RunaRecords().Count(r => r.Paint.Colour == PtRed);
            int back = Enumerable.Range(0, 10).Count(i => PtFront($"pc-s0-{i}") == PtGreen);
            Check("paint 5: undo takes the room click off again", left == 0 && back == 10,
                $"{left} records still red, {back} of 10 south walls of storey 0 green");

            yield return PtStep(p, 2);
            yield return PtColour(p, PtBlue);
            yield return Wait(3f);
            int shown = st.Shown.Count;
            yield return PcSky(p);
            yield return PcClean();
            var off = new PcRun();
            yield return PcSample(p, off, 0f, 600, null, () => st.Shown.Count == 0);
            Info($"[paint] 5 previews off: {shown} shown before, {st.Shown.Count} after; mode {PcSpread(off.Mode)}; recolour {PcSpread(off.Recolour)}");
            PcRow("previews taken off after a big set", off.Mode, 2.5f);
        }

        private IEnumerator PcSweeps(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PcFaceSouth(p, PcAt(0), 2f);
            yield return PtStep(p, 0);
            // The first click of its kind is slower: one that isn't measured.
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            yield return PtColour(p, PtRed);

            yield return PcClean();
            var clicks = new PcRun();
            for (int s = 0; s < 3; s++)
                for (int i = 0; i < 10; i++)
                {
                    yield return PcFaceSouth(p, PcAt(i), 2f + 4f * s);
                    yield return PcSample(p, clicks, 0.6f, 30, t => { if (t < 0.1f) KitProbe.FlyPress(p, ModFlyButton.Use); });
                }
            _store.Flush();
            int red = Enumerable.Range(0, 3).Sum(s => Enumerable.Range(0, 10).Count(i => RunaItem($"pc-s{s}-{i}")?.Paint.Colour == PtRed));
            Check("paint 5: thirty clicks paint the south face's thirty walls and no other", clicks.Wrote.Count == 30 && red == 30 && PtFront("pc-n2-9") != PtRed,
                $"{clicks.Wrote.Count} frames wrote, {red} red, {PtSides("pc-n2-9")}");
            if (clicks.Wrote.Count >= 25)
            {
                PcRow("one click, this tile, with the file write, usual", clicks.Wrote, 2f, 0.5f);
                PcRow("one click, this tile, with the file write, slowest", clicks.Wrote, 4f);
            }
            else Info($"[paint] 5 clicks: too few writes to judge: {PcSpread(clicks.Wrote)}");

            // Held all the way along three storeys, back and forth.
            yield return PtColour(p, PtBlue);
            var sweep = new PcRun();
            _ptSaves = 0;
            yield return PcFaceSouth(p, -19f, 2f);
            yield return PcClean();
            for (int s = 0; s < 3; s++)
            {
                int storey = s;
                yield return PcSample(p, sweep, 6f, 200, t =>
                {
                    float along = Mathf.Lerp(-19f, 19f, t / 6f);
                    PcSouth(p, storey % 2 == 0 ? along : -along, 2f + 4f * storey);
                    KitProbe.FlyPress(p, ModFlyButton.Use);
                });
            }
            yield return Wait(1f);
            _store.Flush();
            int painted = Enumerable.Range(0, 3).Sum(s => Enumerable.Range(0, 10).Count(i => RunaItem($"pc-s{s}-{i}")?.Paint.Colour == PtBlue));
            Check("paint 5: the sweep paints most of the face's 30 walls", painted >= 25, $"{painted} painted, {sweep.Wrote.Count} frames wrote");
            Info($"[paint] 5 sweep: all frames {PcSpread(sweep.Mode)}; frame {PcSpread(sweep.Frame)}");
            Check("paint 5: the sweep writes once for each wall", sweep.Wrote.Count >= 25, $"{sweep.Wrote.Count} frames wrote");
            if (sweep.Wrote.Count >= 25) PcRow("a sweep frame that paints one more thing, 500 parts", sweep.Wrote, 4f);
        }

        // The south and west faces seen from the south-west corner: 60 walls, plain against two colours each, in turns.
        private IEnumerator PcTwoSided(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PcHouse(p, "paint 5, plain", ready);
            if (!ready.Ok) yield break;
            yield return PtLook(p, new Vector3(-34f, 14f, -34f), new Vector3(-10f, 6f, -10f), "60 walls from the corner");
            var targets = new List<Overlay.PaintTarget>();
            foreach (var face in new[] { "s", "w" })
                for (int s = 0; s < 3; s++)
                    for (int i = 0; i < 10; i++)
                        foreach (int side in new[] { 1, -1 })
                            targets.Add(new Overlay.PaintTarget { Id = $"pc-{face}{s}-{i}", Side = side });
            Info("[paint] bypass: the 60 walls get their two colours by Overlay.PaintAll and lose them by Overlay.Undo");
            var plain = new List<float>();
            var two = new List<float>();   // medians
            for (int round = 0; round < 3; round++)
            {
                var run = new PcRun();
                yield return Wait(3f);
                yield return PcClean();
                yield return PcSample(p, run, 0f, 300);
                plain.Add(RunaMedian(run.Frame));
                Info($"[paint] 5 round {round}, plain: frame {PcSpread(run.Frame)}");
                Overlay.PaintAll(targets, i => MapOverlay.Paint.Plain(targets[i].Side > 0 ? PtRed : PtBlue), p);
                yield return Wait(3f);
                run = new PcRun();
                yield return PcClean();
                yield return PcSample(p, run, 0f, 300);
                two.Add(RunaMedian(run.Frame));
                Info($"[paint] 5 round {round}, two-sided: frame {PcSpread(run.Frame)}");
                if (round == 0)
                {
                    yield return Shot("paint-cost-60-two-sided");
                    Check("paint 5: the 60 walls are two-sided", PtFront("pc-w2-9") == PtRed && PtBack("pc-w2-9") == PtBlue, PtSides("pc-s0-0", "pc-w2-9"));
                }
                Overlay.Undo(p);
                yield return Wait(1f);
            }
            float added = two.Average() - plain.Average(), noise = plain.Max() - plain.Min();
            Check("paint 5: 60 two-sided walls in view add at most 0.3 ms to the frame", added <= 0.3f,
                $"added {added:F3} ms (medians plain {string.Join(" ", plain.Select(m => m.ToString("F2")))}, two-sided {string.Join(" ", two.Select(m => m.ToString("F2")))}; plain's own spread {noise:F3})");
        }
    }
}
