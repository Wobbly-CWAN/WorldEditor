// Where a marker or start place goes for a view, which one the view picks, and what is written by it: geometry and words
// only, no game types (the offline tests compile it).
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using UnityEngine;

namespace BuildModeMod
{
    internal static class MarkerHand
    {
        internal const float SolidReach = 40f;   // how far off the ground or the water may be for it to go there
        internal const float Ahead = 20f;        // else it floats this far in front
        internal const float PickReach = 60f;
        internal const int MostLines = 64;
        internal const float FarReach = 350f;      // a marker or start place up to here is found by looking at it
        internal const float FarAngle = 1.5f;      // degrees off the view's centre
        internal const float SolidMargin = 2f;     // what's solid this close before its middle is the ground it stands on

        /// <summary>What "Look in play" offers, in the order of <see cref="LookTexts"/>.</summary>
        internal static readonly string[] Looks = { MarkerSpec.Hidden, MarkerSpec.Ring, MarkerSpec.Beam };

        internal const string LookNote = "Only players on this PC see it.",
            SidesNote = "Everybody sees them. They're ordinary things: move or delete them like any other.",
            NoGroundLine = "There's no ground under it.",
            KillNote = "Whoever comes in goes back to their last checkpoint, or the nearest spawn point.",
            CheckpointNote = "Whoever comes through comes back here.";

        /// <summary>A box has a frame on the ground where the others have a ring.</summary>
        internal static string[] LookTexts(bool box) => new[] { "Nothing", box ? "Frame" : "Ring", "Beam" };

        /// <summary>The line at the bottom on "Look in play", for what is chosen.</summary>
        internal static string LookHelp(string look, bool box) =>
            look == MarkerSpec.Beam ? "A beam of light." : look != MarkerSpec.Ring ? "Nothing is drawn."
            : box ? "A frame on the ground." : "A ring.";

        /// <summary>
        /// What "Which things" shows for the choices of <see cref="MarkerSpec.OnlyChoices"/>: the thing's or the kind's name
        /// alone, cut where the row has no room. The whole choice is the line at the bottom.
        /// </summary>
        internal static string[] WhichShown(string[] labels) => labels.Select(l =>
            l == "Anything loose" ? "Anything" : l == "Another kind" ? "Other kind"
            : RowText.Cut(l.StartsWith("Called ", StringComparison.Ordinal) ? l.Substring(7)
                : l.StartsWith("Every ", StringComparison.Ordinal) ? l.Substring(6) : l, RowText.ArrowSize, RowText.ArrowValue)).ToArray();

        /// <summary>The colours' names with a large first letter.</summary>
        internal static string[] ColourTexts() =>
            MarkerSpec.LookColours.Select(c => char.ToUpperInvariant(c[0]) + c.Substring(1)).ToArray();

        /// <summary>What "Does" offers: kill zones and checkpoints only once they work.</summary>
        internal static string[] DoesOffered(bool works) => works
            ? new[] { MarkerSpec.None, MarkerSpec.Switch, MarkerSpec.Kill, MarkerSpec.Checkpoint }
            : new[] { MarkerSpec.None, MarkerSpec.Switch };

        internal static string DoesText(string does) =>
            does == MarkerSpec.Switch ? "Switch" : does == MarkerSpec.Kill ? "Kill zone"
            : does == MarkerSpec.Checkpoint ? "Checkpoint" : "Nothing";

        /// <summary>The line at the bottom on "Does"; null for those that have a note under the row.</summary>
        internal static string DoesHelp(string does) =>
            does == MarkerSpec.Switch ? "Switches what it's connected to."
            : does == MarkerSpec.None ? "Does nothing by itself. For script packs." : null;

        /// <summary>The icon of what's chosen; null: none.</summary>
        internal static string DoesIcon(string does) =>
            does == MarkerSpec.Kill ? "kill_zone" : does == MarkerSpec.Checkpoint ? "checkpoint" : null;

        /// <summary>
        /// The line under "Does"; null: none. <paramref name="noPlace"/>: why nobody can come back to this checkpoint.
        /// </summary>
        internal static string DoesNote(string does, string noPlace) =>
            does == MarkerSpec.Kill ? KillNote : does == MarkerSpec.Checkpoint ? noPlace ?? CheckpointNote : null;

        /// <summary>The number typed into a marker's row: 1 to 999, or null for none. False: neither.</summary>
        internal static bool Number(string typed, out int? number)
        {
            number = null;
            string t = (typed ?? "").Trim();
            if (t.Length == 0) return true;
            if (!int.TryParse(t, out int n) || n < 1 || n > 999) return false;
            number = n;
            return true;
        }

        private static float Away(Ray ray, Vector3 point)
        {
            var d = point - ray.origin;
            return (float)Math.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
        }

        private static Vector3 Along(Ray ray, float far)
        {
            var d = ray.direction;
            float long_ = (float)Math.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
            return ray.origin + d * (far / long_);
        }

        /// <summary>
        /// Where the view meets water within <see cref="SolidReach"/>, before the solid thing it hits; null: it meets none.
        /// <paramref name="level"/> is the water's height at a place, null over land. The view goes through water to the bottom.
        /// </summary>
        internal static Vector3? Water(Ray ray, Vector3? solid, Func<Vector3, float?> level)
        {
            var end = solid is Vector3 hit && Away(ray, hit) <= SolidReach ? hit : Along(ray, SolidReach);
            if (!(level(end) is float height) || end.y >= height || ray.origin.y <= height) return null;
            float t = (ray.origin.y - height) / (ray.origin.y - end.y);
            var at = ray.origin + (end - ray.origin) * t;
            at.y = height;
            return level(new Vector3(at.x, height - 0.2f, at.z)) == null ? (Vector3?)null : at;
        }

        /// <summary>
        /// Where the marker's pivot, the middle of its lower edge, goes: on water the view meets, on solid ground within 40 m
        /// (a ring a quarter of its height into either, so that somebody on foot or in a boat goes through it), else its middle 20 m in front, in the air. <paramref name="raise"/>: what Ctrl and the wheel added.
        /// </summary>
        internal static Vector3 Place(Ray ray, Vector3? solid, Vector3? water, bool ring, float height, float raise)
        {
            Vector3 at;
            var on = water ?? (solid is Vector3 hit && Away(ray, hit) <= SolidReach ? hit : (Vector3?)null);
            if (on is Vector3 met) at = ring ? new Vector3(met.x, met.y - height / 4f, met.z) : met;
            else
            {
                at = Along(ray, Ahead);
                at.y -= height / 2f;
            }
            at.y += raise;
            return at;
        }

        /// <summary>
        /// Where the hand's line looks down from for the floor: just over the pivot, and for a ring, which stands partly in the
        /// ground, over its top.
        /// </summary>
        internal static Vector3 FloorFrom(Vector3 pivot, bool ring, float height) =>
            new Vector3(pivot.x, pivot.y + (ring ? height : 0f) + 0.1f, pivot.z);

        internal enum Picked { Thing, Bar, Box }

        /// <summary>
        /// What a press is for. A marker's frame in front of everything solid; else what Build Mode picks without markers;
        /// else the box round a marker with nothing solid before it, nor behind it within a press's usual reach: a press on the
        /// ground seen through a marker is the ground's. Distances null: the view meets no such thing.
        /// </summary>
        internal static Picked Pick(float? bar, float? box, float? solid, bool thing)
        {
            float wall = solid ?? float.MaxValue;
            if (bar is float b && b < wall) return Picked.Bar;
            if (thing) return Picked.Thing;
            return box is float x && x <= wall && !(solid <= Aim.Range) ? Picked.Box : Picked.Thing;
        }

        /// <summary>
        /// The one to pick when nothing else is: of the <paramref name="middles"/> past <see cref="PickReach"/> and up to
        /// <see cref="FarReach"/> away, within <see cref="FarAngle"/> of the view's centre, the nearest to it that isn't
        /// <paramref name="hidden"/> behind something solid. -1: none.
        /// </summary>
        internal static int Far(IReadOnlyList<Vector3> middles, Ray ray, Func<Vector3, bool> hidden)
        {
            var seen = new List<(double Off, int At)>();
            for (int i = 0; i < middles.Count; i++)
            {
                float away = Away(ray, middles[i]);
                if (away < PickReach || away > FarReach) continue;
                var to = middles[i] - ray.origin;
                var view = ray.direction;
                double along = (to.x * view.x + to.y * view.y + to.z * view.z)
                    / (away * Math.Sqrt(view.x * view.x + view.y * view.y + view.z * view.z));
                double off = Math.Acos(Math.Max(-1.0, Math.Min(1.0, along))) * 180.0 / Math.PI;
                if (off <= FarAngle) seen.Add((off, i));
            }
            foreach (var one in seen.OrderBy(s => s.Off))
                if (!hidden(middles[one.At])) return one.At;
            return -1;
        }

        /// <summary>Why a far marker isn't picked up: its window has the height. <paramref name="keys"/>: no pad in use.</summary>
        internal static string TooFarToCarry(bool keys) => "Too far to carry. Press " + (keys ? "F" : "X") + " and set its height.";

        /// <summary>"Island race 3" over a marker; null: it has neither name nor number.</summary>
        internal static string Label(string name, int? number) =>
            name == null ? number?.ToString() : number == null ? name : name + " " + number;

        /// <summary>What the hand's line says: "Island race 4, 62 m up, 180 m from number 3".</summary>
        internal static string HandLine(string kind, string name, int? number, float? up, int? before, float? from)
        {
            string line = Label(name, number) is string label ? name == null ? kind + " " + label : label : kind;
            if (up is float u) line += ", " + (int)Math.Round(u) + " m up";
            if (before is int n && from is float f) line += ", " + (int)Math.Round(f) + " m from number " + n;
            return line;
        }

        /// <summary>One marker as the lines see it.</summary>
        internal struct Point
        {
            internal string Name;
            internal int? Number;
            internal Vector3 At;
            internal bool Course;   // something you pass one after the other: <see cref="InCourse"/>
        }

        /// <summary>
        /// Whether lines may join it: a ring, or a box or round one that is a checkpoint by its tag or by what it does. Never
        /// a start place.
        /// </summary>
        internal static bool InCourse(string key, string[] tags, string does) =>
            key != Shapes.MarkerStart && (key == Shapes.MarkerRing || does == MarkerSpec.Checkpoint
                || tags != null && tags.Contains("checkpoint", StringComparer.OrdinalIgnoreCase));

        /// <summary>
        /// The course a marker is in and its place there: its name without a number at the end, and its own number, else that
        /// one. More than 3 digits are part of the name. The name is null when nothing is left of it.
        /// </summary>
        internal static (string Name, int? Number) CourseOf(string name, int? number)
        {
            if (name == null) return (null, number);
            int end = name.Length;
            while (end > 0 && name[end - 1] >= '0' && name[end - 1] <= '9') end--;
            int digits = name.Length - end;
            if (digits == 0 || digits > 3) return (name, number);
            string left = name.Substring(0, end).TrimEnd();
            return (left.Length == 0 ? null : left, number ?? int.Parse(name.Substring(end)));
        }

        /// <summary>The one before <paramref name="number"/> in its course: the highest lower number; null: none.</summary>
        internal static Point? Before(IEnumerable<Point> all, string name, int number)
        {
            Point? found = null;
            foreach (var p in all)
                if (name != null && p.Name == name && p.Number is int n && n < number && !(found?.Number >= n)) found = p;
            return found;
        }

        /// <summary>
        /// From each numbered marker of a course to the next, in number order (equal numbers as given), at most 64: only
        /// those that are passed (<see cref="Point.Course"/>), by <see cref="CourseOf"/>.
        /// </summary>
        internal static List<(Vector3 From, Vector3 To)> Lines(IEnumerable<Point> all)
        {
            var lines = new List<(Vector3, Vector3)>();
            var passed = all.Where(p => p.Course).Select(p => (Of: CourseOf(p.Name, p.Number), p.At)).Where(p => p.Of.Number != null);
            foreach (var course in passed.GroupBy(p => p.Of.Name, StringComparer.Ordinal))
            {
                var ordered = course.OrderBy(p => p.Of.Number.Value).ToList();
                for (int i = 1; i < ordered.Count && lines.Count < MostLines; i++) lines.Add((ordered[i - 1].At, ordered[i].At));
            }
            return lines;
        }

        /// <summary>The two strokes of an arrow's head on a line, near its far end.</summary>
        internal static (Vector3 From, Vector3 To)[] Head(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = (float)Math.Sqrt(way.x * way.x + way.y * way.y + way.z * way.z);
            if (length < 0.1f) return new (Vector3, Vector3)[0];
            way = way * (1f / length);
            float flat = (float)Math.Sqrt(way.x * way.x + way.z * way.z);
            var side = flat < 0.001f ? new Vector3(1f, 0f, 0f) : new Vector3(way.z / flat, 0f, -way.x / flat);
            float size = Math.Min(1.5f, length / 8f);
            var tip = from + way * (length * 0.75f);
            var back = tip - way * size;
            return new[] { (back + side * (size * 0.6f), tip), (back - side * (size * 0.6f), tip) };
        }
    }
}
