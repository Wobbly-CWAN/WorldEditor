// s:stack's house and its limits, with no game or Unity types, so BuildModeTests can try the limits against wrong values.
// Every rule gives null when it holds, else what to print after FAIL.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BuildModeSelfTest
{
    internal static class StackRules
    {
        /// <summary>From the foot of one row of walls to the next: a wall and a floor's slab.</summary>
        internal const float Row = 4.25f;
        /// <summary>The high roof and the tall room's ceiling, over the floor's top.</summary>
        internal const float Lid = 8.25f;
        /// <summary>SlotPick.Pick at the 95th percentile, and MapNear's HouseMap.Build, at 1000 parts.</summary>
        internal const float PickMost = 0.15f, MapMost = 4f;

        internal struct Part
        {
            internal string Id, Key, Colour;
            internal float X, Y, Z, Yaw, W, H, D;
        }

        private static Part P(string id, string key, float x, float y, float z, float yaw, float h, float d, string colour) =>
            new Part { Id = id, Key = key, X = x, Y = y, Z = z, Yaw = yaw, W = 4f, H = h, D = d, Colour = colour };

        private static Part Wall(string id, string key, float x, float y, float z, float yaw, string colour) =>
            P(id, key, x, y, z, yaw, 4f, 0.25f, colour);

        // The eight outer edges of 2 by 2 cells round (0, 0), each wall's front out.
        private static readonly (string Name, float X, float Z, float Yaw)[] Edges =
        {
            ("s1", -2f, -4f, 180f), ("s2", 2f, -4f, 180f), ("n1", -2f, 4f, 0f), ("n2", 2f, 4f, 0f),
            ("w1", -4f, -2f, 270f), ("w2", -4f, 2f, 270f), ("e1", 4f, -2f, 90f), ("e2", 4f, 2f, 90f),
        };

        internal const string FreeWall = "sk-free", Door = "sk-up-s2", Window = "sk-up-n1", Plain = "sk-up-s1", Lower = "sk-low-w1", OverLower = "sk-up-w1";

        /// <summary>Four floors with their tops at 0 and eight yellow walls.</summary>
        internal static List<Part> Low()
        {
            var parts = new List<Part>();
            foreach (var (x, z) in new[] { (-2f, -2f), (2f, -2f), (-2f, 2f), (2f, 2f) })
                parts.Add(P($"sk-floor{(x < 0 ? "w" : "e")}{(z < 0 ? "s" : "n")}", "floor", x, 0f, z, 0f, 2.25f, 4f, "yellow"));
            foreach (var e in Edges) parts.Add(Wall("sk-low-" + e.Name, "wall", e.X, 0f, e.Z, e.Yaw, "yellow"));
            return parts;
        }

        /// <summary>The same with red walls on top: all eight, one a doorway and one a window, or without those two.</summary>
        internal static List<Part> Tall(bool all, bool roof)
        {
            var parts = Low();
            foreach (var e in Edges)
            {
                string id = "sk-up-" + e.Name, key = id == Door ? "wall.door" : id == Window ? "wall.window" : "wall";
                if (all || key == "wall") parts.Add(Wall(id, key, e.X, Row, e.Z, e.Yaw, "red"));
            }
            if (roof)
                foreach (var (x, z) in new[] { (-2f, -2f), (2f, -2f), (-2f, 2f), (2f, 2f) })
                    parts.Add(P($"sk-tile{(x < 0 ? "w" : "e")}{(z < 0 ? "s" : "n")}", "roof.tile", x, Lid, z, 0f, 1.75f, 4f, "red"));
            return parts;
        }

        private static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);

        /// <summary>A height over its floor or foot.</summary>
        internal static string At(double got, double want, double off = 0.01) =>
            Math.Abs(got - want) <= off ? null : $"at {F(got)} m, wanted {F(want)}";

        /// <summary>The place in the hand: there is one, on top or not, at this height, outlined like this.</summary>
        internal static string Place(bool any, bool onTop, double high, string outline, bool wantTop, double wantHigh, string wantOutline)
        {
            if (!any) return "no place";
            if (onTop != wantTop) return wantTop ? "not the place on top" : "the place on top of the wall was chosen";
            return At(high, wantHigh) ?? (outline == wantOutline ? null : $"outline {outline}, wanted {wantOutline}");
        }

        /// <summary>Records by id: none gone, none new and none changed, but for those named.</summary>
        internal static string Same(IDictionary<string, string> before, IDictionary<string, string> after, params string[] but)
        {
            var skip = new HashSet<string>(but);
            var wrong = new List<string>();
            foreach (var one in before)
                if (!skip.Contains(one.Key) && (!after.TryGetValue(one.Key, out var now) || now != one.Value))
                    wrong.Add(one.Key + (now == null ? " gone" : " changed"));
            foreach (var id in after.Keys)
                if (!skip.Contains(id) && !before.ContainsKey(id)) wrong.Add(id + " new");
            return wrong.Count == 0 ? null : string.Join(", ", wrong.ToArray());
        }

        /// <summary>
        /// Where a part is after its house went from `from` to `to` and turned `turn` degrees about the upright (Unity's way:
        /// north goes east): how far off that it is.
        /// </summary>
        internal static double Off(float[] was, float[] now, float[] from, float[] to, double turn)
        {
            double r = turn * Math.PI / 180, cos = Math.Cos(r), sin = Math.Sin(r);
            double x = was[0] - from[0], z = was[2] - from[2];
            double dx = to[0] + x * cos + z * sin - now[0], dy = to[1] + was[1] - from[1] - now[1], dz = to[2] - x * sin + z * cos - now[2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        internal static string Fast(double ms, double most) =>
            ms >= 0 && ms <= most ? null : $"{F(ms)} ms, at most {F(most)}";
    }
}
