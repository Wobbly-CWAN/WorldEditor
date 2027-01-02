// The shared round's timing rows T01 to T04: the friend is gone, one player, own world.
// Times are only logged; the round's scripts say whether the PC was quiet enough for them to count.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using Round;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const float CostSlow = 30f;

        private static readonly List<(string What, double Ms)> CostCalls = new List<(string, double)>();

        private static void CostBefore(out Stopwatch __state) => __state = Stopwatch.StartNew();

        private static void CostAfter(MethodBase __originalMethod, Stopwatch __state) =>
            CostCalls.Add((__originalMethod.DeclaringType.Name + "." + __originalMethod.Name, __state.Elapsed.TotalMilliseconds));

        // The frames' times until done() says so (at most limit seconds) and one second more.
        private IEnumerator CostFrames(Func<bool> done, float limit, List<float> into)
        {
            float from = Time.realtimeSinceStartup, over = float.MaxValue;
            while (Time.realtimeSinceStartup - from < limit && Time.realtimeSinceStartup < over)
            {
                yield return null;
                into.Add(Time.unscaledDeltaTime * 1000f);
                if (over == float.MaxValue && done()) over = Time.realtimeSinceStartup + 1f;
            }
        }

        private static string CostSays(List<float> frames)
        {
            var slow = frames.Where(ms => ms > CostSlow).Select(ms => ms.ToString("F0")).ToArray();
            return $"{frames.Count} frames, longest {(frames.Count == 0 ? -1f : frames.Max()):F1} ms, over {CostSlow:F0} ms: {(slow.Length == 0 ? "none" : string.Join(" ", slow))}";
        }

        private static bool CostStands(Layer layer) => layer != null && Overlay.Ready(layer, null).Why == null;

        private IEnumerator Row_T01(Outcome o)
        {
            var on = new Outcome();
            yield return FrPack("T01", on);
            if (!on.Ok) yield break;
            var there = new Outcome();
            yield return FrWorld("T01", WorldKind.Island, there);
            if (!there.Ok) yield break;
            if (FrIsland("T01", "n500", "t01-n500") == null) yield break;

            var assembly = typeof(Overlay).Assembly;
            var targets = new List<MethodBase>
            {
                AccessTools.Method(typeof(Overlay), "LoadLayer"),
                assembly.GetTypes().Where(t => t.Name == "PackMaps").Select(t => (MethodBase)AccessTools.Method(t, "Read")).FirstOrDefault(),
            };
            // The module's load is this Load of the script bridge, with the read before it.
            targets.AddRange(assembly.GetTypes().Where(t => !t.IsAbstract && t.GetInterfaces().Any(i => i.Name == "IMaps"))
                .Select(t => (MethodBase)AccessTools.Method(t, "Load")));
            var harmony = new Harmony("cwan.buildmodeselftest.cost");
            var frames = new List<float>();
            CostCalls.Clear();
            try
            {
                foreach (var target in targets.Where(t => t != null))
                    harmony.Patch(target, new HarmonyMethod(typeof(SelfTest), nameof(CostBefore)), new HarmonyMethod(typeof(SelfTest), nameof(CostAfter)));
                bool started = FrStart(this, "round:walk", "file:t01-n500", out var why);
                RoundCheck("T01a", "the pack starts a map of 500", started, why);
                if (!started) yield break;
                yield return CostFrames(() => CostStands(Overlay.Loaded as Layer), 90f, frames);
            }
            finally { harmony.UnpatchSelf(); }
            foreach (var call in CostCalls) Info($"T01: {call.What} took {call.Ms:F1} ms");
            Info("T01: at the load, " + CostSays(frames));
            RoundCheck("T01b", "reading, loading and the module's load were timed",
                CostCalls.Any(c => c.What.EndsWith("Read")) && CostCalls.Any(c => c.What.EndsWith("LoadLayer")) && CostCalls.Any(c => c.What.EndsWith(".Load")),
                string.Join(", ", CostCalls.Select(c => c.What).ToArray()));
            yield return FrStop("T01");
        }

        private IEnumerator Row_T02(Outcome o)
        {
            var there = new Outcome();
            yield return FrWorld("T02", WorldKind.Island, there);
            if (!there.Ok) yield break;
            foreach (var name in new[] { "n500", "n2000" })
            {
                var map = FrIsland("T02", name, "t02-" + name);
                if (map == null) continue;
                var frames = new List<float>();
                var why = Overlay.LoadLayer(map, name, out var layer);
                if (why != null) { RoundCheck("T02a", name + " loads", false, why); continue; }
                yield return CostFrames(() => CostStands(layer), 90f, frames);
                Info($"T02: {name} at the load, {CostSays(frames)}");
                var after = new List<float>();
                yield return CostFrames(() => false, 10f, after);
                Info($"T02: {name} afterwards, {after.Average():F1} ms a frame on average, {CostSays(after)}");
                var gone = new List<float>();
                Overlay.UnloadLayer(layer, "the row");
                yield return CostFrames(() => Overlay.Loaded == null, 30f, gone);
                Info($"T02: {name} at the unload, {CostSays(gone)}");
                RoundCheck("T02b", name + " was loaded, measured and taken away", Overlay.Loaded == null && after.Count > 0);
                yield return Wait(5f);
            }
        }

        private IEnumerator Row_T03(Outcome o)
        {
            var other = PluginInstance("cwan.mapeditorselftest");
            var run = other?.GetType().GetMethod("RoundTagCost", BindingFlags.Instance | BindingFlags.NonPublic);
            if (run == null) { Skip("T03", "not built: the Map Editor test isn't there"); yield break; }
            yield return (IEnumerator)run.Invoke(other, null);
        }

        private IEnumerator Row_T04(Outcome o)
        {
            var only = _only.Value;
            _only.Value = "rund s:linkcost";
            try { yield return RwSection("T04", "eight outlines and the looks a frame cost little enough", RundLinkSection(), 900f, "linking cost"); }
            finally { _only.Value = only; }
        }
    }
}
