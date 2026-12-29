// Run D, section 11: 500 parts within 25 m, a house of
// 440 and a building of 60 beside it. The parts of the mod that run while a part is in the hand are timed where they are
// called; moving the building and putting it down are timed by calling BuildingMove.MoveTo and PutDown directly. Frame
// time as in Run C: the same view with and without, and "not measurable" when the two without differ by more than 2 ms.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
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
        private static readonly List<float> RundMapMs = new List<float>(), RundPickMs = new List<float>(),
            RundDrawMs = new List<float>(), RundRayMs = new List<float>();
        private static int _rundMostLines, _rundOutlines;

        private static void RundTimedMap(long __state) => RundMapMs.Add((float)RunaTickMs(__state));

        private static void RundTimedPick(long __state) => RundPickMs.Add((float)RunaTickMs(__state));

        private static void RundTimedDraw(long __state, IReadOnlyList<Slot> __1)
        {
            RundDrawMs.Add((float)RunaTickMs(__state));
            _rundOutlines = __1?.Count ?? 0;
        }

        // The strokes are drawn right after the outlines, and count with them.
        private static void RundTimedHints(long __state, IReadOnlyList<SlotLines.Hint> __1)
        {
            if (RundDrawMs.Count > 0) RundDrawMs[RundDrawMs.Count - 1] += (float)RunaTickMs(__state);
            _rundMostLines = Math.Max(_rundMostLines, _rundOutlines + (__1?.Count ?? 0));
        }

        private static void RundTimedRays(long __state) => RundRayMs.Add((float)RunaTickMs(__state));

        // The SlotPick.Pick that Build Mode calls (Snapping.cs); the one without a Sight only forwards to it.
        private static Type[] RundPickTypes() => new[] { typeof(IReadOnlyList<Slot>), typeof(float[]), typeof(float[]), typeof(int), typeof(Sight).MakeByRefType() };

        private static void RundTime(Harmony harmony, Type type, string method, string record, Type[] parameters = null)
        {
            var found = AccessTools.Method(type, method, parameters);
            if (found == null) { Check($"rund 11: {type.Name}.{method} is there to time", false); return; }
            harmony.Patch(found, new HarmonyMethod(typeof(SelfTest), nameof(RunaTickStart)), new HarmonyMethod(typeof(SelfTest), record));
        }

        private static void RundCostClear()
        {
            RundMapMs.Clear();
            RundPickMs.Clear();
            RundDrawMs.Clear();
            RundRayMs.Clear();
            _rundMostLines = 0;
        }

        // As timed to the log; judged by the times scaled to the section's fixed sum.
        private void RundScaledRow(string what, List<(double ms, double sum)> times, float steam, float gamePass)
        {
            if (times.Count > 0) Info($"[rund] cost: {what}, as timed (ms, median/95th): {RundAt50(times.Select(t => t.ms).ToList()):F3}/{RundAt95(times.Select(t => t.ms).ToList()):F3}, clock share {RundShare(times):F2}");
            RundCostRow(what + ", corrected", RundCorrected(times).Select(v => (float)v).ToList(), steam, gamePass, _rundBestSum <= RundSlowSum);
        }

        /// <summary>A row of the plan's table: the 95th percentile against the edition's number.</summary>
        private static void RundCostRow(string what, List<float> ms, float steam, float gamePass, bool judged = true)
        {
            float limit = GameInfo.Flavour == BuildFlavour.GamePass ? gamePass : steam;
            if (ms.Count == 0) { Check($"rund 11: {what} was timed", false, "none happened"); return; }
            var sorted = ms.OrderBy(v => v).ToList();
            float p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
            Info($"[rund] cost: {what}: median {sorted[sorted.Count / 2]:F3}, 95th percentile {p95:F3}, max {sorted[sorted.Count - 1]:F3} ms, "
                + $"{sorted.Count} times (limit {limit:F2})");
            if (judged) Check($"rund 11: {what} takes at most {limit:0.##} ms at the 95th percentile", p95 <= limit, $"{p95:F3} ms of {sorted.Count}");
        }

        private static double _rundSummed;

        // A fixed piece of arithmetic: how long it takes says how fast the clock runs just now.
        private static double RundSum()
        {
            var watch = Stopwatch.StartNew();
            double sum = 0;
            for (int i = 1; i <= 300000; i++) sum += Math.Sqrt(i);
            _rundSummed = sum;   // used, so it isn't left out
            return watch.Elapsed.TotalMilliseconds;
        }

        private static float RundAt95(List<double> values) =>
            (float)values.OrderBy(v => v).ElementAt(Mathf.Clamp(Mathf.CeilToInt(values.Count * 0.95f) - 1, 0, values.Count - 1));

        private static float RundAt50(List<double> values) => (float)values.OrderBy(v => v).ElementAt(values.Count / 2);

        /// <summary>
        /// A refresh of the slot map apart: gathering the parts, building the map and listing the slots for what is held, on
        /// the main thread and, but for the gathering, on a worker. Each round has a fixed sum beside it, and its times are
        /// scaled to the fastest sum seen.
        /// </summary>
        private void RundCostSplit(ModPlayer p, Vector3 at, float limit, bool judged = true)
        {
            var gather = AccessTools.Method(typeof(Overlay), "PartsNear");
            if (gather == null) { Check("rund 11: Overlay.PartsNear is there to time", false); return; }
            const int Rounds = 30;
            var keys = new[] { "floor", "wall", "roof" };
            // [key][round]: gather, build, list, sum; on the worker: build, list, sum.
            var raw = keys.Select(_ => new List<double[]>()).ToArray();
            var watch = new Stopwatch();
            double Timed(Action what)
            {
                watch.Restart();
                what();
                return watch.Elapsed.TotalMilliseconds;
            }
            for (int round = 0; round < Rounds; round++)
                for (int k = 0; k < keys.Length; k++)
                {
                    var key = keys[k];
                    var parts = new List<PartIn>();
                    var busy = new Dictionary<string, string>(StringComparer.Ordinal);
                    var arguments = new object[] { at, HandRules.MapRadius, p, parts, busy };
                    var t = new double[7];
                    t[3] = RundSum();
                    t[0] = Timed(() => gather.Invoke(null, arguments));
                    HouseMap map = null;
                    t[1] = Timed(() => map = HouseMap.Build(parts));
                    t[2] = Timed(() => map.For(key));
                    var job = System.Threading.Tasks.Task.Run(() =>
                    {
                        var own = new Stopwatch();
                        double sum = RundSum();
                        own.Restart();
                        var built = HouseMap.Build(parts);
                        double build = own.Elapsed.TotalMilliseconds;
                        own.Restart();
                        built.For(key);
                        return new[] { build, own.Elapsed.TotalMilliseconds, sum };
                    });
                    var on = job.Result;
                    (t[4], t[5], t[6]) = (on[0], on[1], on[2]);
                    raw[k].Add(t);
                }
            _rundBestSum = Math.Min(_rundBestSum, raw.SelectMany(r => r).Min(t => Math.Min(t[3], t[6])));
            double best = _rundBestSum;   // one reference for the section, not each call's own
            for (int k = 0; k < keys.Length; k++)
            {
                var rows = raw[k];
                List<double> Column(int c, int sum) => rows.Select(t => t[c] * best / t[sum]).ToList();
                var total = rows.Select(t => (t[0] + t[1] + t[2]) * best / t[3]).ToList();
                Info($"[rund] cost split, {keys[k]} (ms corrected, median/95th): PartsNear {RundAt50(Column(0, 3)):F2}/{RundAt95(Column(0, 3)):F2}, "
                    + $"Build {RundAt50(Column(1, 3)):F2}/{RundAt95(Column(1, 3)):F2}, For {RundAt50(Column(2, 3)):F2}/{RundAt95(Column(2, 3)):F2}; "
                    + $"on a worker Build {RundAt50(Column(4, 6)):F2}/{RundAt95(Column(4, 6)):F2}, For {RundAt50(Column(5, 6)):F2}/{RundAt95(Column(5, 6)):F2}; "
                    + $"all three {RundAt50(total):F2}/{RundAt95(total):F2}, max {total.Max():F2}; sum {best:F2} at best, median {RundAt50(rows.Select(t => t[3]).ToList()):F2}");
                var asTimed = rows.Select(t => t[0] + t[1] + t[2]).ToList();
                Info($"[rund] cost split, {keys[k]}: all three as timed {RundAt50(asTimed):F2}/{RundAt95(asTimed):F2}, max {asTimed.Max():F2}");
                if (judged) RundTimeCheck($"rund 11: a slot map refresh with a {keys[k]} takes at most {limit} ms on the main thread at the median, corrected for the clock",
                    RundAt50(total) <= limit, $"median {RundAt50(total):F2}, 95th percentile {RundAt95(total):F2} ms of {total.Count}");
            }
        }

        /// <summary>
        /// Floors and the walls on their edges for a square of cells, one storey; stops at <paramref name="most"/> parts.
        /// Returns how many it added.
        /// </summary>
        private static int RundStorey(StringBuilder to, string name, Vector3 first, int side, float up, float depth, int most)
        {
            int n = 0;
            for (int j = 0; j < side; j++)
                for (int i = 0; i < side; i++)
                    if (n < most) RundLine(to, name + "-f" + n++, "floor", first + new Vector3(4f * i, up, 4f * j), 0f, 4f, depth, 4f);
            for (int j = 0; j <= side; j++)
                for (int i = 0; i < side; i++)
                {
                    if (n < most) RundLine(to, name + "-a" + n++, "wall", first + new Vector3(4f * i, up, 4f * j - 2f), 0f, 4f, 4f, 0.25f);
                    if (n < most) RundLine(to, name + "-b" + n++, "wall", first + new Vector3(4f * j - 2f, up, 4f * i), 90f, 4f, 4f, 0.25f);
                }
            return n;
        }

        // The fastest fixed sum seen in this section: times are scaled to it, as the test PC's clock changes within a run.
        private double _rundBestSum = double.MaxValue;

        private double RundSumSeen()
        {
            double sum = RundSum();
            _rundBestSum = Math.Min(_rundBestSum, sum);
            return sum;
        }

        private List<double> RundCorrected(List<(double ms, double sum)> times) => times.Select(t => t.ms * _rundBestSum / t.sum).ToList();

        /// <summary>How near its best the clock ran while these were timed, at the median: 1 is the best.</summary>
        private double RundShare(List<(double ms, double sum)> times) => RundAt50(times.Select(t => _rundBestSum / t.sum).ToList());

        /// <summary>
        /// The nine ground rays of a floor, called directly, one call a frame at 40 places; a refusal is a time too. Each has
        /// a fixed sum beside it.
        /// </summary>
        private IEnumerator RundRays(string where, Func<int, Vector3> place, List<(double ms, double sum)> into)
        {
            var watch = new Stopwatch();
            var size = new[] { 4f, 2.25f, 4f };
            int refused = 0;
            for (int i = 0; i < 40; i++)
            {
                var pos = place(i);
                double sum = RundSumSeen();
                watch.Restart();
                string no = Overlay.GroundUnder(pos, Quaternion.identity, size, out _, out _);
                watch.Stop();
                into.Add((watch.Elapsed.TotalMilliseconds, sum));
                if (no != null) refused++;
                yield return null;
            }
            Info($"[rund] cost: ground rays {where}: {refused} of 40 places refused");
        }

        private void RundRaysRow(string where, List<(double ms, double sum)> times)
        {
            if (times.Count == 0) { Check($"rund 11: the ground rays {where} were measured", false, "none happened"); return; }
            var raw = times.Select(t => t.ms).ToList();
            var fixedUp = RundCorrected(times);
            Info($"[rund] cost: ground rays {where} (ms, median/95th/max): as timed {RundAt50(raw):F3}/{RundAt95(raw):F3}/{raw.Max():F3}, "
                + $"corrected {RundAt50(fixedUp):F3}/{RundAt95(fixedUp):F3}/{fixedUp.Max():F3}, clock share {RundShare(times):F2}");
            float limit = GameInfo.Flavour == BuildFlavour.GamePass ? 1.5f : 1f;
            Check($"rund 11: the nine ground rays {where} take at most {limit:0.##} ms at the 95th percentile, corrected for the clock",
                RundAt95(fixedUp) <= limit, $"{RundAt95(fixedUp):F3} ms of {fixedUp.Count}");
        }

        private IEnumerator RundCost()
        {
            var at = new Outcome();
            var p = Player(0);
            _rundBestSum = double.MaxValue;
            for (int i = 0; i < 10; i++) RundSumSeen();

            // ---- the ground rays on land first, before anything that can fail: beside the open ground ----
            var land = new List<(double ms, double sum)>();
            yield return RunaField(at);
            if (at.Ok) yield return RundRays("on land", i => OnGround(_field + new Vector3(-10f + 3f * (i % 8), 0f, 8f + 3f * (i / 8))) + Vector3.up * 0.5f, land);
            RundRaysRow("on land", land);

            yield return RundOpenGround("rund 11", at);
            if (!at.Ok) { Check("rund 11: the slot map and the deck's ground rays were measured", false, "no site at sea"); yield break; }
            var first = OnGround(_field + new Vector3(-24f, 0f, -10f));
            if (!RundLevel("rund 11", ref first, -2f, 50f, -2f, 22f, out _, out float top))
            {
                Check("rund 11: the slot map and the deck's ground rays were measured", false, "no level deck");
                yield break;
            }
            first.y = top + 0.5f;

            // The house: 6 x 6 cells, three whole storeys of 120 and 80 of the fourth. The building: 4 x 4 cells, 56 and 4.
            var records = new StringBuilder();
            int house = 0;
            for (int s = 0; s < 4; s++)
                house += RundStorey(records, "rund11-h" + s, first, 6, 4.25f * s, s == 0 ? 2.25f : 0.25f, Math.Min(120, 440 - house));
            var other = first + new Vector3(28f, 0f, 2f);
            int building = RundStorey(records, "rund11-b0", other, 4, 0f, 2.25f, 56);
            for (int i = 0; i < 4; i++) RundLine(records, "rund11-b1-" + i, "floor", other + new Vector3(4f * i, 4.25f, 0f), 0f, 4f, 0.25f, 4f);
            building += 4;

            bool written = UseFile(WithRecords(RundBaseText(), records));
            var ids = RundOwnIds();
            var built = RunaBuilt();
            var loaded = new Outcome();
            yield return RunaWait(() => ids.All(built.Has), 150f, "500 planted shapes", loaded);
            Check("rund 11: 500 parts stand, 440 of the house and 60 of the building",
                written && house == 440 && building == 60 && ids.Count == 500 && ids.All(built.Has),
                $"{house} + {building}, {ids.Count} records, {ids.Count(built.Has)} standing after {loaded.Seconds:F0} s");
            yield return Wait(5f);

            // ---- the slot map and the deck's rays at once: a later step that fails can't cost these numbers ----
            Info("[rund] cost: the site's 35 decks are in the slot map too");
            RundCostSplit(p, first + new Vector3(8f, 0f, -4f), 9f);
            var deck = new List<(double ms, double sum)>();
            yield return RundRays("on the deck", i => first + new Vector3(4f * (i % 8) - 2f, 0f, 4f * (i / 8) - 1f), deck);
            RundRaysRow("on the deck", deck);
            if (!ids.All(built.Has)) yield break;

            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var harmony = new Harmony("cwan.buildmodeselftest.rundcost");
            BuildingMove move = null;
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                RundTime(harmony, typeof(Overlay), "MapNear", nameof(RundTimedMap));
                RundTime(harmony, typeof(SlotPick), "Pick", nameof(RundTimedPick), RundPickTypes());
                RundTime(harmony, typeof(SlotLines), "Draw", nameof(RundTimedDraw));
                RundTime(harmony, typeof(SlotLines), "DrawHints", nameof(RundTimedHints));
                RundTime(harmony, typeof(Overlay), "GroundUnder", nameof(RundTimedRays));

                // ---- frame time: empty hands, a floor in the hand, a wall in the hand, empty hands, three times over ----
                var middle = first + new Vector3(10f, 0f, 10f);
                var eye = middle + new Vector3(0f, 22f, -26f);
                var holds = new[] { null, "floor", "wall", null };
                var medians = holds.Select(_ => new List<float>()).ToArray();
                const int Rounds = 3;
                int withoutPart = 0;
                var ready = new Outcome();
                for (int round = 0; round < Rounds; round++)
                {
                    for (int i = 0; i < holds.Length; i++)
                    {
                        if (holds[i] == null)
                        {
                            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                        }
                        else
                        {
                            yield return RundHold(p, holds[i], ready);
                            if (!ready.Ok) yield break;
                        }
                        yield return FlyTo(p, eye);
                        // Outside the house's near side, where foundation slots are.
                        yield return LookAt(p, first + new Vector3(8f, 0f, -4f));
                        yield return Wait(2f);
                        RundCostClear();
                        yield return RuncFrames(medians[i]);
                        if (holds[i] == null) withoutPart += RundMapMs.Count + RundPickMs.Count + RundDrawMs.Count + RundRayMs.Count;
                    }
                    Info($"[rund] frame round {round + 1}: none {medians[0].Last():F1}, floor {medians[1].Last():F1}, wall {medians[2].Last():F1}, none {medians[3].Last():F1} ms");
                }
                float noise = RunaMedian(Enumerable.Range(0, Rounds).Select(r => Mathf.Abs(medians[3][r] - medians[0][r])).ToList());
                float Added(int i) => RunaMedian(Enumerable.Range(0, Rounds).Select(r => medians[i][r] - (medians[0][r] + medians[3][r]) / 2f).ToList());
                Info($"[rund] cost: ms a frame more with a part in the hand: floor {Added(1):F2}, wall {Added(2):F2}; none against none {noise:F2}"
                    + (noise > 2f ? " -> NOT MEASURABLE here" : ""));
                Check("rund 11: with empty hands nothing of the slots runs", withoutPart == 0, $"{withoutPart} calls");

                // ---- the calls, with the view going from place to place, so that slots and maps change ----
                RundCostClear();
                int most = 0;
                var picks = new List<(double ms, double sum)>();
                var draws = new List<(double ms, double sum)>();
                foreach (var key in new[] { "floor", "wall" })
                {
                    yield return RundHold(p, key, ready);
                    if (!ready.Ok) yield break;
                    yield return FlyTo(p, eye);
                    for (int i = 0; i < 16; i++)
                    {
                        // Along the near side, outside the house and in it, more than 5 m from the last.
                        var look = first + new Vector3(i % 2 == 0 ? i : 20f - i, 0f, i % 4 < 2 ? -4f : 8f);
                        double beside = RundSumSeen();
                        int hadPick = RundPickMs.Count, hadDraw = RundDrawMs.Count;
                        yield return LookAt(p, look);
                        yield return Wait(0.6f);
                        picks.AddRange(RundPickMs.Skip(hadPick).Select(v => ((double)v, beside)));
                        draws.AddRange(RundDrawMs.Skip(hadDraw).Select(v => ((double)v, beside)));
                    }
                    most = Math.Max(most, _rundMostLines);
                }
                RundCostRow("HouseMap.Build (MapOverlay's MapNear), by this clock", RundMapMs, 4f, 4f, false);
                RundScaledRow("choosing a slot (SlotPick.Pick)", picks, 0.15f, 0.15f);
                RundScaledRow("the lines (SlotLines.Draw and DrawHints)", draws, 0.25f, 0.25f);
                Check("rund 11: a player has at most 4 places and an old one drawn", most > 0 && most <= 5, $"{most}");
                // Judged by the direct calls above, corrected for the clock.
                RundCostRow("the nine ground rays (Overlay.GroundUnder) while aiming, by this clock", RundRayMs, 1f, 1f, false);
                harmony.UnpatchSelf();

                // ---- the building of 60: MoveTo every frame, PutDown five times, both called here and timed here ----
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                var anchor = built.Get("rund11-b0-f0");
                var moveMs = new List<(double ms, double sum)>();
                var putMs = new List<(double ms, double sum)>();
                var watch = new Stopwatch();
                // Five, so that two spikes of the machine can't decide the median.
                for (int turn = 0; turn < 5; turn++)
                {
                    var info = anchor == null || !anchor.IsValid ? null : Overlay.BuildingOf(anchor);
                    int members = info == null ? 0 : info.Parts.Count() + info.Things.Count();
                    string why = "no building";
                    move = info == null ? null : BuildingMove.Begin(info, p, out why);
                    Check($"rund 11, move {turn + 1}: the building of 60 is taken", move != null && members == 60 && move.Members.Count == 60,
                        $"{members} in the building, {(move == null ? why : move.Members.Count + " in the hand")}");
                    if (move == null) yield break;
                    // Away from the house, lifted clear of the ground; there and back by turns.
                    var to = move.From + new Vector3(turn % 2 == 0 ? 8f : -8f, 0f, 0f);
                    double sum = RundSumSeen();
                    for (int f = 0; f < 90; f++)
                    {
                        if (f % 10 == 9) sum = RundSumSeen();
                        var pos = Vector3.Lerp(move.From, to, f / 89f) + Vector3.up * (f < 89 ? 0.5f : 0f);
                        watch.Restart();
                        move.MoveTo(pos, 0f);
                        watch.Stop();
                        moveMs.Add((watch.Elapsed.TotalMilliseconds, sum));
                        yield return null;
                    }
                    double before = RundSumSeen();
                    watch.Restart();
                    string no = move.PutDown(BuildMode.Idle);
                    watch.Stop();
                    putMs.Add((watch.Elapsed.TotalMilliseconds, (before + RundSumSeen()) / 2));
                    Check($"rund 11, move {turn + 1}: it is put down", no == null, no ?? $"{watch.Elapsed.TotalMilliseconds:F1} ms");
                    if (no != null) yield break;
                    yield return Wait(2f);
                    anchor = built.Get("rund11-b0-f0");
                }
                RundScaledRow("moving 60: BuildingMove.MoveTo, called directly", moveMs, 1f, 1.5f);
                // Five of them: the 95th percentile would be the longest.
                var put = RundCorrected(putMs);
                Info($"[rund] cost: putting 60 down, as timed {string.Join(", ", putMs.Select(t => t.ms.ToString("F1")).ToArray())} ms, "
                    + $"corrected {string.Join(", ", put.Select(v => v.ToString("F1")).ToArray())} ms");
                RundTimeCheck("rund 11: putting 60 down takes at most 25 ms at the median, corrected for the clock",
                    put.Count > 0 && RundAt50(put) <= 25f, put.Count > 0 ? $"{RundAt50(put):F1} ms of {put.Count}" : "none happened");

                UseFile(RundBaseText());
                var gone = new Outcome();
                yield return RunaWait(() => !ids.Any(built.Has), 90f, "the 500 shapes to go", gone);
                _rundDone = true;
            }
            finally
            {
                move?.Cancel();   // nothing to do once it was put down
                harmony.UnpatchSelf();
                RundCostClear();
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
            }
        }
    }
}
