// Run C, sections 7 and 8: what 50 and 100 parked vehicles cost, and a pretend guest. Frame
// time as in Run A's: the same view with and without, and "not measurable" when the two without differ by more than 2 ms.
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
        private static readonly string[] RuncParked = { "Hatchback", "Convertible", "Dump Truck", "Scooter", "Tractor" };

        /// <summary>Rows of ten from 10 m ahead, and as many again from 100 m.</summary>
        private string RuncRowsText(int count)
        {
            var records = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                int n = i % 50;
                var at = OnGround(_field + new Vector3((n % 10 - 4.5f) * 6f, 0f, (i < 50 ? 10f : 100f) + n / 10 * 7f)) + Vector3.up * 0.6f;
                var item = Item(RuncParked[i % RuncParked.Length]);
                if (records.Length > 0) records.Append(',');
                records.Append(RunaLine("st-parked-" + i, item.Key, item.Name, at));
            }
            return WithRecords(CleanText(), records);
        }

        private IEnumerator RuncLoad(int count, Outcome result)
        {
            result.Ok = false;
            yield return RunbEmpty();
            if (count > 0)
            {
                Check($"runc cost: {count} records are written", UseFile(RuncRowsText(count)));
                yield return RunaWait(() => NewOnes().Count(o => o.IsValid && o.IsReady) == count, 90f, $"{count} parked vehicles");
                int there = NewOnes().Count(o => o.IsValid);
                if (there != count) { Check($"runc cost: all {count} parked vehicles are there", false, $"{there}"); yield break; }
            }
            yield return Wait(count > 0 ? 6f : 2f);   // settled
            RuncSafe($"loading {count} parked vehicles");
            result.Ok = _catStop == null;
        }

        private static IEnumerator RuncFrames(List<float> median)
        {
            var frames = new List<float>();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            median.Add(RunaMedian(frames));
        }

        private static float RuncHigh(List<float> ms) => ms.Count == 0 ? 0f : ms.OrderBy(v => v).ElementAt((int)((ms.Count - 1) * 0.95f));

        private IEnumerator RuncCost()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var harmony = new Harmony("cwan.buildmodeselftest.runcparked");
            try
            {
                var feature = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true);
                RunbTime(harmony, feature, "MakeCopy", nameof(LoopCopied));
                RunbTime(harmony, feature, "MakeReal", nameof(LoopMadeReal));
                _loopCopy.Clear();
                _loopReal.Clear();
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                BuildMode.CameraOf(Player(0))?.Stop();
                var counts = new[] { 0, 50, 100, 0 };
                var medians = counts.Select(_ => new List<float>()).ToArray();
                long before = 0, after = 0;
                const int Rounds = 3;
                for (int round = 0; round < Rounds; round++)
                {
                    for (int i = 0; i < counts.Length; i++)
                    {
                        var loaded = new Outcome();
                        yield return RuncLoad(counts[i], loaded);
                        if (!loaded.Ok) yield break;
                        yield return Look("runc", _field + new Vector3(0f, 7f, -6f), _field + new Vector3(0f, 0f, 45f), 2f);
                        yield return RuncFrames(medians[i]);
                        if (round == 0 && i == 0) before = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                        if (round == 0 && i == 2) after = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    }
                    Info($"[runc] frame round {round + 1}: none {medians[0].Last():F1}, 50 {medians[1].Last():F1}, 100 {medians[2].Last():F1}, none {medians[3].Last():F1} ms");
                }
                float noise = RunaMedian(Enumerable.Range(0, Rounds).Select(r => Mathf.Abs(medians[3][r] - medians[0][r])).ToList());
                float Added(int i) => RunaMedian(Enumerable.Range(0, Rounds).Select(r => medians[i][r] - (medians[0][r] + medians[3][r]) / 2f).ToList());
                Info($"[runc] parked vehicles, ms a frame more: 50 {Added(1):F2}, 100 {Added(2):F2}; none against none {noise:F2}"
                    + (noise > 2f ? " -> NOT MEASURABLE here" : ""));
                Info($"[runc] to make one, ms (95th percentile, most): copy {RuncHigh(_loopCopy):F1} and {_loopCopy.DefaultIfEmpty(0f).Max():F1} of {_loopCopy.Count},"
                    + $" real {RuncHigh(_loopReal):F1} and {_loopReal.DefaultIfEmpty(0f).Max():F1} of {_loopReal.Count} (over 15 is worth a change)");
                Info($"[runc] memory in use: {before / 1048576} MB without, {after / 1048576} MB with 100 ({(after - before) / 1048576} more)");
                Check("runc cost: the vehicles were timed", _loopCopy.Count + _loopReal.Count > 0, $"{_loopCopy.Count} copies, {_loopReal.Count} real");

                // For the eye: all of them, every other one painted.
                var all = new Outcome();
                yield return RuncLoad(100, all);
                if (!all.Ok) yield break;
                var parked = NewOnes().Where(o => o.IsValid && o.IsVehicle).OrderBy(o => o.GameObject.transform.position.z)
                    .ThenBy(o => o.GameObject.transform.position.x).ToList();
                for (int i = 0; i < parked.Count; i += 2) Overlay.SetColour(parked[i], 1, RuncPaint);
                yield return Wait(2f);
                yield return Look("runc", _field + new Vector3(0f, 22f, -14f), _field + new Vector3(0f, 0f, 30f), 2f);
                yield return Shot("runc-parked-near");
                yield return Look("runc", _field + new Vector3(0f, 40f, 40f), _field + new Vector3(0f, 0f, 110f), 2f);
                yield return Shot("runc-parked-all");
                RuncSafe("painting the parked ones");
                _runcDone = _catStop == null;
            }
            finally
            {
                harmony.UnpatchSelf();
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
            }
            yield return EndCamera();
        }

        // ------------------------------------------------------------------ 8. a guest

        private IEnumerator RuncGuest()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Hatchback", OnGround(_field + new Vector3(0f, 0f, 8f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            string line = RunaRecord(car.Id);
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return LookAt(p, Box(car.Object.GameObject).center);
            var gone = new Outcome();
            yield return Guest(p, gone);
            Check("runc guest: with a guest the builder is out of build mode", gone.Ok && !Flying(p), Overlay.WhyNot ?? "no reason");
            yield return Shot("runc-guest");
            RuncCount("guest, joined", car, 1);
            string why = Overlay.ParkHere(car.Object, p);
            bool back = Overlay.BackToSpot(car.Id), painted = Overlay.SetColour(car.Object, 1, RuncPaint), deleted = Overlay.Delete(car.Object);
            yield return Wait(1f);
            Check("runc guest: it can't be parked, sent back, painted or deleted", why != null && !back && !painted && !deleted,
                $"park '{why ?? "taken"}', back {back}, painted {painted}, deleted {deleted}");
            Check("runc guest: it stays, its record as it was", car.Object.IsValid && RunaRecord(car.Id) == line, RunaRecord(car.Id));
            RuncCount("guest, after trying", car, 1);
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);
            RuncSafe("the guest");
            _runcDone = true;
        }
    }
}
