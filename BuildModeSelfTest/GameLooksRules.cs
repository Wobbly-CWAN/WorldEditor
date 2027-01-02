// s:gamelooks' verdicts where a check could pass without having seen anything. No game or Unity types:
// tests/BuildModeTests compiles this file too.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BuildModeSelfTest
{
    /// <summary>Each method gives null for a pass, else what's wrong.</summary>
    internal static class GameLooksRules
    {
        /// <summary>A pass counts only once the car is this far past the marker (along is what's left to it).</summary>
        internal const float Past = -5f;
        /// <summary>Speed and heading are judged this near the marker.</summary>
        internal const float Near = 15f;
        internal const int Passes = 3;

        /// <summary>What the island's own speed boosts have in their path: they hang on the boat race's ramps.</summary>
        internal const string GamesBoosts = "BoatRace/";

        internal struct Step
        {
            internal float Along, Speed, Yaw;
        }

        internal sealed class Pass
        {
            internal bool Reached;
            internal float AtMarker, StepDown, Turn;

            public override string ToString() => $"reached {Reached}, {AtMarker:F2} m/s at the marker, step down {StepDown:F2}, turn {Turn:F2}";
        }

        internal static Pass Judge(IReadOnlyList<Step> steps)
        {
            var pass = new Pass { AtMarker = float.NaN };
            if (steps.Count < 2 || steps[0].Along <= Near) return pass;
            var near = new List<Step>();
            for (int i = 1; i < steps.Count; i++)
            {
                var s = steps[i];
                if (s.Along <= 0f && float.IsNaN(pass.AtMarker)) pass.AtMarker = s.Speed;
                if (Math.Abs(s.Along) > Near) continue;
                near.Add(s);
                pass.StepDown = Math.Max(pass.StepDown, steps[i - 1].Speed - s.Speed);
                pass.Turn = Math.Max(pass.Turn, Math.Abs(Angle(near[0].Yaw, s.Yaw)));
            }
            pass.Reached = steps.Min(s => s.Along) <= Past && !float.IsNaN(pass.AtMarker) && near.Count > 0;
            return pass;
        }

        private static float Angle(float from, float to)
        {
            float d = (to - from) % 360f;
            return d > 180f ? d - 360f : d < -180f ? d + 360f : d;
        }

        private static float Median(IEnumerable<float> of)
        {
            var sorted = of.OrderBy(v => v).ToList();
            return sorted[sorted.Count / 2];
        }

        /// <summary>The passes through one marker against the passes with nothing there: no slowing, no push.</summary>
        internal static string Drive(IReadOnlyList<Pass> empty, IReadOnlyList<Pass> through)
        {
            var a = empty.Where(p => p.Reached).ToList();
            var b = through.Where(p => p.Reached).ToList();
            if (a.Count < Passes || b.Count < Passes) return $"{a.Count} empty and {b.Count} passes through reached the marker, {Passes} of each are needed";
            var wrong = new List<string>();
            float speed = Median(a.Select(p => p.AtMarker)), at = Median(b.Select(p => p.AtMarker));
            if (Math.Abs(at - speed) > 1f) wrong.Add($"median {at:F2} m/s at the marker, empty {speed:F2}");
            float step = b.Max(p => p.StepDown);
            if (step > 1f) wrong.Add($"a step of {step:F2} m/s down");
            float turn = b.Max(p => p.Turn), own = a.Max(p => p.Turn);
            if (turn > own + 3f) wrong.Add($"turns {turn:F1} degrees, empty {own:F1}");
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }

        /// <summary>One line for each thing asked about: null for right. Fewer or more lines than asked about is wrong.</summary>
        internal static string Every(int wanted, IReadOnlyList<string> each)
        {
            if (wanted <= 0 || each.Count != wanted) return $"{each.Count} looked at, {wanted} wanted";
            var wrong = each.Where(w => w != null).ToList();
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }

        /// <summary>A walk through a marker: it began before it and ended behind it. Along is what's left to the middle.</summary>
        internal static string Walked(float from, float to) =>
            from >= 5f && to <= -2f ? null : $"from {from:F1} m before to {to:F1} m, not through";

        /// <summary>
        /// area:show's answers, "ok|why" each: <paramref name="count"/> of them, true, but for those from
        /// <paramref name="refusedFrom"/> on, which say "too many at once".
        /// </summary>
        internal static string Answers(IReadOnlyList<string> answers, int count, int refusedFrom)
        {
            if (count <= 0 || answers.Count != count) return $"{answers.Count} answers, {count} wanted";
            var wrong = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string wanted = i < refusedFrom ? "true|nil" : "false|too many at once";
                if (answers[i] != wanted) wrong.Add($"{i + 1}: {answers[i]}");
            }
            return wrong.Count == 0 ? null : string.Join(", ", wrong.Take(8).ToArray());
        }

        /// <summary>
        /// The three race rings' boosts after the map is emptied: all had one, all are destroyed, and what's left is the
        /// game's own.
        /// </summary>
        internal static string Boosts(int rings, int destroyed, IReadOnlyList<string> left)
        {
            var ours = left.Where(path => !path.Contains(GamesBoosts)).ToList();
            return rings == 3 && destroyed == 3 && ours.Count == 0 ? null
                : $"{rings} rings had a boost, {destroyed} destroyed, left: {string.Join(", ", ours.Take(3).ToArray())}";
        }

        /// <summary>Something that had to go: there were more than stay before, and what stays is there after.</summary>
        internal static string Left(int before, int after, int stay) =>
            before <= stay ? $"only {before} before, nothing to take away" : after == stay ? null : $"{after} left, {stay} wanted";
    }
}
