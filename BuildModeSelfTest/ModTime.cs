// How many milliseconds of each frame the mod's own named parts take, by Harmony timers put on for the parts of the run that
// ask. The sums are kept by frame: a frame's length is told in the one after it, and by then the mod's
// Update has already run for the new one, so Take gives the finished frame's sums only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static class ModCost
        {
            internal const int Move = 0, Map = 1, Press = 2, Roof = 3, Build = 4;
            private static readonly string[] Names = { "move", "map", "press", "roof", "build" };

            /// <summary>One frame's sums. They overlap, so they aren't to be added up: "press" holds a "map", "build" holds
            /// "move".</summary>
            internal struct Sums
            {
                internal double MoveMs, MapMs, PressMs, RoofMs, BuildMs;
                internal int Reshapes, MapNears;
            }

            private const string Id = "cwan.buildmodeselftest.modtime";
            private static readonly Dictionary<MethodBase, int> Timed = new Dictionary<MethodBase, int>();
            private static readonly long[] Ticks = new long[5];
            private static readonly int[] Depth = new int[5];
            private static int reshapes, mapNears, frame;
            private static Sums finished;
            private static MethodBase reshape, mapNear;
            private static Harmony harmony;

            internal static bool Active => harmony != null;

            internal static void On()
            {
                Off();
                harmony = new Harmony(Id);
                var aside = typeof(Func<ModPlayer, bool>);
                var moving = typeof(Overlay.Moving);
                Patch(Move, typeof(Overlay), "Shift", moving, typeof(Vector3), typeof(float));
                Patch(Move, typeof(BuildingMove), "Problem");
                Patch(Move, typeof(Overlay), "EndMove", moving, aside);
                Patch(Move, typeof(Overlay), "DropMove", moving);
                mapNear = Patch(Map, typeof(Overlay), "MapNear", typeof(Vector3), typeof(float), typeof(ModPlayer));
                Patch(Press, typeof(Overlay), "PutRow", typeof(ModWorldObject), typeof(IReadOnlyList<Slot>), typeof(float), aside, typeof(ModPlayer));
                Patch(Press, typeof(Overlay), "PutIn", typeof(ModWorldObject), typeof(Slot), typeof(float), typeof(bool), aside, typeof(ModPlayer));
                Patch(Roof, typeof(Overlay), "RoofHand", typeof(ModPlayer), typeof(ModWorldObject), typeof(Slot), typeof(IReadOnlyList<Slot>));
                Patch(Roof, typeof(Overlay), "RoofsDown", typeof(IEnumerable<ModWorldObject>), typeof(bool));
                Patch(Roof, typeof(Overlay), "RoofsNow", typeof(float));
                Patch(Build, typeof(BuildingHand), "Step", typeof(BuildMode.Session));
                reshape = Find(typeof(ShapeBuilder), "Reshape", typeof(GameObject), typeof(ShapeSpec), typeof(RoofLook));
                if (reshape != null) harmony.Patch(reshape, prefix: new HarmonyMethod(typeof(ModCost), nameof(CountReshape)));
                Clear();
            }

            internal static void Off()
            {
                harmony?.UnpatchSelf();
                harmony = null;
                Timed.Clear();
                Clear();
            }

            /// <summary>The sums of the frame before this one, the one whose length Time.unscaledDeltaTime now tells.</summary>
            internal static Sums Take()
            {
                Roll();
                var got = finished;
                finished = default;
                return got;
            }

            private static void Clear()
            {
                Array.Clear(Ticks, 0, Ticks.Length);
                Array.Clear(Depth, 0, Depth.Length);
                reshapes = mapNears = 0;
                finished = default;
                frame = Time.frameCount;
            }

            private static void Roll()
            {
                int now = Time.frameCount;
                if (now == frame) return;
                double Ms(int i) => Ticks[i] * 1000.0 / Stopwatch.Frequency;
                finished = now == frame + 1
                    ? new Sums { MoveMs = Ms(Move), MapMs = Ms(Map), PressMs = Ms(Press), RoofMs = Ms(Roof), BuildMs = Ms(Build), Reshapes = reshapes, MapNears = mapNears }
                    : default;
                Array.Clear(Ticks, 0, Ticks.Length);
                reshapes = mapNears = 0;
                frame = now;
            }

            private static MethodBase Find(Type type, string name, params Type[] parameters)
            {
                var found = AccessTools.Method(type, name, parameters);
                if (found == null) Check($"mod time: {type.Name}.{name} is there", false, "no method with these parameters");
                return found;
            }

            private static MethodBase Patch(int sum, Type type, string name, params Type[] parameters)
            {
                var found = Find(type, name, parameters);
                if (found == null) return null;
                Timed[found] = sum;
                harmony.Patch(found, prefix: new HarmonyMethod(typeof(ModCost), nameof(Before)), postfix: new HarmonyMethod(typeof(ModCost), nameof(After)));
                return found;
            }

            // Only the outermost of a name counts: PutRow goes on to PutIn.
            private static void Before(MethodBase __originalMethod, out long __state)
            {
                Roll();
                if (__originalMethod == mapNear) mapNears++;
                __state = Timed.TryGetValue(__originalMethod, out int sum) && Depth[sum]++ == 0 ? Stopwatch.GetTimestamp() : 0L;
            }

            private static void After(MethodBase __originalMethod, long __state)
            {
                if (!Timed.TryGetValue(__originalMethod, out int sum)) return;
                if (Depth[sum] > 0) Depth[sum]--;
                if (__state != 0L) Ticks[sum] += Stopwatch.GetTimestamp() - __state;
            }

            private static void CountReshape()
            {
                Roll();
                reshapes++;
            }

            internal static string Text(Sums s) =>
                $"{Names[Move]} {s.MoveMs:F1}, {Names[Map]} {s.MapMs:F1}, {Names[Press]} {s.PressMs:F1}, {Names[Roof]} {s.RoofMs:F1}, {Names[Build]} {s.BuildMs:F1}";
        }
    }
}
