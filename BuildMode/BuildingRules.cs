// What a whole building in Build Mode comes to in numbers and words: no game or Unity types, the offline tests compile it.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BuildModeMod
{
    internal static class BuildingRules
    {
        /// <summary>One foundation as seen from the anchor: its middle, its turn in degrees and its sides.</summary>
        internal struct Tile
        {
            internal float X, Z, Yaw, Width, Depth;
        }

        /// <summary>The box round all the foundations: its middle and half its sides.</summary>
        internal static void Footprint(IReadOnlyList<Tile> tiles, out float x, out float z, out float halfX, out float halfZ)
        {
            float left = float.MaxValue, right = float.MinValue, back = float.MaxValue, front = float.MinValue;
            foreach (var t in tiles)
            {
                double a = t.Yaw * Math.PI / 180.0;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                for (int i = -1; i <= 1; i += 2)
                    for (int j = -1; j <= 1; j += 2)
                    {
                        float u = i * t.Width / 2f, v = j * t.Depth / 2f;
                        float cornerX = t.X + u * cos + v * sin, cornerZ = t.Z - u * sin + v * cos;
                        left = Math.Min(left, cornerX);
                        right = Math.Max(right, cornerX);
                        back = Math.Min(back, cornerZ);
                        front = Math.Max(front, cornerZ);
                    }
            }
            if (tiles.Count == 0) left = right = back = front = 0f;
            x = (left + right) / 2f;
            z = (back + front) / 2f;
            halfX = (right - left) / 2f;
            halfZ = (front - back) / 2f;
        }

        /// <summary>Whether the window of a part offers the whole building: one that stands alone has none.</summary>
        internal static bool HasSection(int parts, int members) => parts > 0 && members > 1;

        internal static string MoveLabel(int parts) =>
            "Move whole building (" + parts.ToString(CultureInfo.InvariantCulture) + (parts == 1 ? " part)" : " parts)");

        internal const string ColourLabel = "Colour whole building", DeleteLabel = "Delete whole building";
        internal const string Keep = "Keep it", AndFurniture = "Building and furniture", OnlyBuilding = "Only the building", Delete = "Delete";

        /// <summary>The answers, "Keep it" first: the cursor starts there.</summary>
        internal static string[] DeleteChoices(int things) =>
            things > 0 ? new[] { Keep, AndFurniture, OnlyBuilding } : new[] { Keep, Delete };

        /// <summary>The line after a delete: a wall takes what hangs on it along.</summary>
        internal static string Deleted(string name, int onIt) =>
            "Deleted " + name + (onIt == 0 ? "." : onIt == 1 ? " and 1 thing on it." : " and " + onIt + " things on it.");

        /// <summary>
        /// The question's text; <paramref name="forGood"/> is added when something can't come back with undo. The game's own
        /// things do, each by a press of its own.
        /// </summary>
        internal static string DeleteText(int parts, string forGood)
        {
            string text = parts == 1 ? "1 part goes." : "All " + parts.ToString(CultureInfo.InvariantCulture) + " parts go.";
            return forGood == null ? text : text + " " + forGood;
        }
    }
}
