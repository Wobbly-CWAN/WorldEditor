// Run D, the pace of a whole building: picking it up and putting it down apart, the fixed sum
// times are scaled to, and a building with many of the game's own things in it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // Over this the test PC is at well under its speed: time limits are then logged, not judged.
        private const double RundSlowSum = 4.5;

        private void RundTimeCheck(string what, bool ok, string detail)
        {
            if (_rundBestSum > RundSlowSum) Info($"[rund] slow clock: {_rundBestSum:F2} ms for the fixed sum, not judged: {what} ({detail})");
            else Check(what, ok, detail);
        }

        // ---- T1: picking up ----

        private sealed class RundPicked
        {
            public BuildingMove Move;
            public BuildingInfo Info;
            public string Why = "no building";
            public double Total;
            /// <summary>The fixed sum taken just before, for the clock.</summary>
            public double Sum;
        }

        /// <summary>
        /// Takes the building of a part into the hand, in a frame of its own, each step timed; the outline as the window
        /// shows it. The caller ends the move and the outline.
        /// </summary>
        private IEnumerator RundPick(string what, ModWorldObject anchor, ModPlayer p, RundPicked got)
        {
            yield return null;
            yield return null;
            if (anchor == null || !anchor.IsValid) { got.Why = "no anchor"; yield break; }
            var watch = new Stopwatch();
            double Timed(Action work)
            {
                watch.Restart();
                work();
                return watch.Elapsed.TotalMilliseconds;
            }
            got.Sum = RundSumSeen();
            double of = Timed(() => got.Info = Overlay.BuildingOf(anchor));
            if (got.Info == null) yield break;
            double begin = Timed(() => got.Move = BuildingMove.Begin(got.Info, p, out got.Why, justAsked: true));
            var members = new List<ModWorldObject>();
            double live = Timed(() => Overlay.LiveMembers(got.Info, members));
            double outline = Timed(() => ModWorldObjects.Highlight(p, members, null));
            got.Total = of + begin + live + outline;
            int games = got.Info.Things.Count(id => RundLive(id) is ModWorldObject o && !o.IsSpawned);
            Info($"[rund] cost: picking up {what}: BuildingOf {of:F1}, Begin {begin:F1}, LiveMembers {live:F1}, outline {outline:F1} ms, "
                + $"{got.Total:F1} in all as timed (fixed sum {got.Sum:F2}); {got.Info.Parts.Count} parts, {got.Info.Things.Count} things, "
                + (games == 0 ? "none of them the game's own" : $"{games} of them the game's own"));
            yield return null;
            yield return null;
        }

        // ---- T2: putting down ----

        private static readonly Dictionary<string, double> RundPutMs = new Dictionary<string, double>(StringComparer.Ordinal);

        private static void RundPutTimed(long __state, System.Reflection.MethodBase __originalMethod)
        {
            RundPutMs.TryGetValue(__originalMethod.Name, out double had);
            RundPutMs[__originalMethod.Name] = had + RunaTickMs(__state);
        }

        /// <summary>PutDown with the mod's steps timed inside it, scaled by the fixed sums before and after.</summary>
        private string RundPutApart(BuildingMove move, int size, out double ms, out double fixedUp)
        {
            var harmony = new Harmony("cwan.buildmodeselftest.rundput");
            var watch = new Stopwatch();
            string no;
            double before, after;
            try
            {
                foreach (var name in new[] { "Commit", "Carry", "Record", "Store" }) RundTime(harmony, typeof(Overlay), name, nameof(RundPutTimed));
                before = RundSumSeen();
                RundPutMs.Clear();
                watch.Restart();
                no = move.PutDown(BuildMode.Idle);
                watch.Stop();
                after = RundSumSeen();
            }
            finally { harmony.UnpatchSelf(); }
            ms = watch.Elapsed.TotalMilliseconds;
            fixedUp = ms * _rundBestSum / ((before + after) / 2);
            double Of(string name) => RundPutMs.TryGetValue(name, out double v) ? v : 0;
            Info($"[rund] cost: putting {size} down: {ms:F1} ms as timed, {fixedUp:F1} corrected (sums {before:F2} before, {after:F2} after)");
            Info($"[rund] cost: putting {size} down: ground (PutDown - Commit) {ms - Of("Commit"):F1}, checks (Commit - Carry - Record) "
                + $"{Of("Commit") - Of("Carry") - Of("Record"):F1}, into the world (Carry) {Of("Carry"):F1}, records (Record - Store) "
                + $"{Of("Record") - Of("Store"):F1}, save and list (Store) {Of("Store"):F1} ms as timed");
            return no;
        }

        // ---- 100 loose walls beside the 500: each a slot of its own, no floor under any ----

        private IEnumerator RundLooseWalls(ModPlayer p, Vector3 first, StringBuilder house)
        {
            var records = new StringBuilder(house.ToString());
            for (int i = 0; i < 100; i++)
                RundLine(records, "rund11-loose-" + i, "wall", first + new Vector3(5f * (i % 10) - 8f, 0f, -10f - 3f * (i / 10)), 0f, 4f, 4f, 0.25f);
            UseFile(WithRecords(RundBaseText(), records));
            var ids = RundOwnIds();
            var built = RunaBuilt();
            yield return RunaWait(() => ids.All(built.Has), 150f, "500 and 100 loose walls");
            yield return Wait(3f);
            Check("rund 11: 100 loose walls stand beside the 500", ids.Count == 600 && ids.All(built.Has), $"{ids.Count(built.Has)} of {ids.Count}");
            Info("[rund] cost: the slot map with 100 loose walls beside the 500");
            RundCostSplit(p, first + new Vector3(8f, 0f, -4f), 10f, false);
        }

        // ---- a house with many of the game's own things (the AnyLive weak spot) ----

        private const int RundGamesMost = 16;

        private IEnumerator RundGamesHouse(ModPlayer p, Vector3 first)
        {
            var records = new StringBuilder();
            int parts = RundStorey(records, "rund11-g0", first, 4, 0f, 2.25f, 56);
            UseFile(RundBaseText());
            yield return Wait(2f);
            UseFile(WithRecords(RundBaseText(), records));
            var ids = RundOwnIds();
            var built = RunaBuilt();
            yield return RunaWait(() => ids.All(built.Has), 150f, "the house for the things");
            yield return Wait(3f);
            Check("rund 11: a house for the things stands", ids.Count == parts && ids.All(built.Has), $"{ids.Count(built.Has)} of {parts}");
            // What a player's house might hold: working things from the Build menu, the smallest, planted by the test itself (the game's
            // own that happen to lie about here were none).
            var working = RunaItems().Where(i => i.Kind == 'S' && !i.Looks && ModWorldObjects.IsKnown(i.Key)).ToList();
            var chosen = working.OrderBy(i => i.Width <= 0f ? float.MaxValue : Mathf.Max(i.Width, i.Depth) + i.Height).Take(RundGamesMost).ToList();
            var things = chosen.Select((item, n) => "rund11-thing" + n).ToList();
            for (int n = 0; n < chosen.Count; n++)
                records.Append(',').Append(RunaLine(things[n], chosen[n].Key, chosen[n].Key, first + new Vector3(4f * (n % 4), 0.1f, 4f * (n / 4))));
            UseFile(WithRecords(RundBaseText(), records));
            yield return RunaWait(() => things.All(id => RundLive(id) != null), 60f, "the things in the house");
            yield return Wait(3f);
            int there = things.Count(id => RundLive(id) != null);
            var picked = new RundPicked();
            try
            {
                yield return RundPick($"a house of 56 parts with {there} working things in it", built.Get("rund11-g0-f0"), p, picked);
                int held = picked.Info == null ? 0 : picked.Info.Things.Count(things.Contains);
                Info($"[rund] cost: the things for the house: {working.Count} working ones in the menu, {there} of {chosen.Count} planted stand, {held} counted in it"
                    + (held < 8 ? " (fewer than 8: the time says little)" : ""));
                Check("rund 11: a house holding working things is taken", picked.Move != null && held >= 1,
                    $"{there} stand, {held} counted in it; {(picked.Move == null ? picked.Why : "taken")}");
                if (picked.Move != null)
                    Check("rund 11: picking that house up takes at most 150 ms", picked.Total <= 150, $"{picked.Total:F1} ms");
            }
            finally
            {
                ModWorldObjects.Highlight(p, (ModWorldObject)null);
                picked.Move?.Cancel();
            }
            yield return Wait(2f);
        }
    }
}
