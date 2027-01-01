using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BuildModeMod;
using MapOverlay;
using UnityEngine;
using Xunit;

namespace BuildModeTests
{
    public class MarkerHandTests
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static void Near(Vector3 want, Vector3 got)
        {
            Assert.Equal(want.x, got.x, 3);
            Assert.Equal(want.y, got.y, 3);
            Assert.Equal(want.z, got.z, 3);
        }

        // Level, from 10 m up, along +z.
        private static readonly Ray Ahead = new Ray(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 1f));
        private static readonly Ray Down = new Ray(new Vector3(0f, 10f, 0f), new Vector3(0f, -0.6f, 0.8f));

        [Fact]
        public void GroundWithin40Metres()
        {
            Near(V(0f, 10f, 39f), MarkerHand.Place(Ahead, V(0f, 10f, 39f), null, false, 3f, 0f));
            Near(V(0f, 8f, 39f), MarkerHand.Place(Ahead, V(0f, 10f, 39f), null, true, 8f, 0f));
        }

        // Somebody on foot is their hips, 0.44 m over the ground: a ring put down is passed through by walking.
        [Theory]
        [InlineData(0f)]
        [InlineData(1f)]
        [InlineData(3.5f)]
        public void AWalkThroughARingPutOnTheGroundPassesIt(float beside)
        {
            var at = MarkerHand.Place(Down, V(0f, 0f, 20f), null, true, 8f, 0f);
            var ring = new Zone(Shapes.MarkerRing, new[] { at.x, at.y, at.z }, new[] { 0f, 0f, 0f, 1f }, new[] { 8f, 8f, 0.5f });
            Assert.True(MarkerRules.Ring(ring, new V3(beside, 0.44f, 19f), new V3(beside, 0.44f, 21f), out bool forward));
            Assert.True(forward);
        }

        [Fact]
        public void TheHandsLineLooksForTheFloorFromARingsTop()
        {
            // A ring stands a quarter in the ground: from its pivot no ground is found under it.
            Assert.Equal(10.1f, MarkerHand.FloorFrom(V(0f, 6f, 0f), true, 4f).y, 3);
            Assert.Equal(6.1f, MarkerHand.FloorFrom(V(0f, 6f, 0f), false, 4f).y, 3);
            string build = Mod("BuildMode.cs");
            Assert.Contains("var down = MarkerHand.FloorFrom(at, Overlay.MenuKey(held) == Shapes.MarkerRing, height);", build);
            Assert.Contains("ModWorldObjects.Surface(new Ray(down, Vector3.down), 600f", build);
        }

        [Fact]
        public void NothingNearFloats20MetresInFrontWithItsMiddleThere()
        {
            Near(V(0f, 8.5f, 20f), MarkerHand.Place(Ahead, null, null, false, 3f, 0f));
            Near(V(0f, 6f, 20f), MarkerHand.Place(Ahead, V(0f, 10f, 41f), null, true, 8f, 0f));
            Near(V(0f, 70.5f, 20f), MarkerHand.Place(Ahead, null, null, false, 3f, 62f));
        }

        [Fact]
        public void WaterBeforeGroundAndARingsQuarterUnderIt()
        {
            var bottom = V(0f, -5f, 20f);
            var water = MarkerHand.Water(Down, bottom, p => 1f);
            Assert.NotNull(water);
            Assert.Equal(1f, water.Value.y, 3);
            Assert.Equal(12f, water.Value.z, 3);
            Near(water.Value, MarkerHand.Place(Down, bottom, water, false, 3f, 0f));
            Near(water.Value - V(0f, 2f, 0f), MarkerHand.Place(Down, bottom, water, true, 8f, 0f));
        }

        [Fact]
        public void NoWaterOverLandOrAboveTheViewsEnd()
        {
            Assert.Null(MarkerHand.Water(Down, V(0f, 2f, 6f), p => null));
            Assert.Null(MarkerHand.Water(Down, V(0f, 2f, 6f), p => 1f));   // the ground is above the water
            Assert.Null(MarkerHand.Water(Ahead, null, p => 0f));
        }

        [Theory]
        [InlineData(5f, null, 8f, true, "Bar")]     // a frame in front of the thing
        [InlineData(9f, 9f, 8f, true, "Thing")]     // a wall before the frame: as without the marker
        [InlineData(null, 4f, 8f, true, "Thing")]   // looked through a marker at a chair
        [InlineData(null, 4f, 8f, false, "Thing")]  // grass seen through a marker: the grass's, within a press's reach
        [InlineData(null, 4f, 12f, false, "Thing")] // at the end of that reach
        [InlineData(null, 4f, 12.1f, false, "Box")] // nothing solid that near: the marker's
        [InlineData(null, 4f, 20f, true, "Thing")]  // a thing seen through a marker, its own surface past the usual reach
        [InlineData(null, 4f, null, false, "Box")]  // against the sky
        [InlineData(30f, null, 8f, false, "Thing")] // its frame behind the ground
        [InlineData(30f, 30f, 45f, false, "Bar")]   // the frame from far off
        [InlineData(null, 30f, 8f, false, "Thing")] // behind the ground
        [InlineData(30f, null, null, false, "Bar")]
        public void WhatAPressIsFor(float? bar, float? box, float? solid, bool thing, string picked) =>
            Assert.Equal(picked, MarkerHand.Pick(bar, box, solid, thing).ToString());

        private static MarkerHand.Point P(string name, int? number, float x) => new MarkerHand.Point { Name = name, Number = number, At = V(x, 0f, 0f), Course = true };

        [Fact]
        public void LinesGoInNumberOrderAndStopAt64()
        {
            var lines = MarkerHand.Lines(new[] { P("A", 10, 10f), P("A", 2, 2f), P(null, 5, 5f), P("A", 1, 1f), P("B", 1, 100f), P("A", null, 9f) });
            Assert.Equal(new[] { (1f, 2f), (2f, 10f) }, lines.Select(l => (l.From.x, l.To.x)));
            Assert.Equal(64, MarkerHand.Lines(Enumerable.Range(1, 100).Select(n => P("A", n, n))).Count);
        }

        private static IEnumerable<(float, float)> Joined(params MarkerHand.Point[] points) =>
            MarkerHand.Lines(points).Select(l => (l.From.x, l.To.x));

        [Fact]
        public void ANumberAtTheEndOfTheNameCountsAndTheCourseIsTheName()
        {
            Assert.Equal(new[] { (1f, 2f), (2f, 3f) }, Joined(P("Gate 1", null, 1f), P("Gate", 3, 3f), P("Gate 2", null, 2f)));
            Assert.Equal(("Gate", (int?)5), MarkerHand.CourseOf("Gate 7", 5));   // its own number wins, the name's still goes
            Assert.Equal(((string)null, (int?)7), MarkerHand.CourseOf("7", null));
            Assert.Equal(new[] { (1f, 7f) }, Joined(P("7", null, 7f), P(null, 1, 1f)));   // all without a name are one course
            Assert.Empty(Joined(P("Area 2027", null, 1f), P("Area 2028", null, 2f)));
            Assert.Empty(Joined(P("Gate 1", null, 1f), P("gate 2", null, 2f)));
        }

        [Theory]
        [InlineData("marker.ring", null, "none", true)]
        [InlineData("marker.box", "checkpoint", "none", true)]
        [InlineData("marker.round", "Checkpoint", null, true)]
        [InlineData("marker.box", null, "checkpoint", true)]
        [InlineData("marker.box", "start", "kill", false)]
        [InlineData("marker.round", null, "none", false)]
        [InlineData("marker.start", "checkpoint", "checkpoint", false)]
        public void WhatIsPassedOneAfterTheOther(string key, string tag, string does, bool passed) =>
            Assert.Equal(passed, MarkerHand.InCourse(key, tag == null ? null : new[] { tag }, does));

        [Theory]
        [InlineData("football", 0)]
        [InlineData("hide-and-seek", 0)]
        [InlineData("race", 22)]
        [InlineData("roleplaying", 0)]
        public void TheTestMapsCourseLines(string map, int lines)
        {
            var points = new List<MarkerHand.Point>();
            foreach (var row in File.ReadAllLines(Fixture("course-maps.tsv")).Where(l => l.StartsWith(map + "\t", StringComparison.Ordinal)))
            {
                var f = row.Split('\t');
                points.Add(new MarkerHand.Point { Name = f[2].Length == 0 ? null : f[2], Number = f[3].Length == 0 ? (int?)null : int.Parse(f[3]),
                    At = V(points.Count, 0f, 0f), Course = MarkerHand.InCourse(f[1], f[4].Length == 0 ? null : f[4].Split(','), f[5]) });
            }
            Assert.NotEmpty(points);
            Assert.Equal(lines, MarkerHand.Lines(points).Count);
        }

        private static string Fixture(string name, [CallerFilePath] string here = null) => Path.Combine(Path.GetDirectoryName(here), "Fixtures", name);

        [Fact]
        public void TheWordsOverAMarkerAndInTheHand()
        {
            Assert.Equal("Island race 3", MarkerHand.Label("Island race", 3));
            Assert.Equal("3", MarkerHand.Label(null, 3));
            Assert.Null(MarkerHand.Label(null, null));
            Assert.Equal("Island race 4, 62 m up, 180 m from number 3", MarkerHand.HandLine("Ring marker", "Island race", 4, 62.2f, 3, 179.6f));
            Assert.Equal("Ring marker, 2 m up", MarkerHand.HandLine("Ring marker", null, null, 2f, null, null));
            var before = MarkerHand.Before(new[] { P("A", 1, 1f), P("A", 3, 3f), P("B", 4, 4f), P("A", 6, 6f) }, "A", 5);
            Assert.Equal(3, before?.Number);
        }

        [Theory]
        [InlineData("", true, null)]
        [InlineData(" 7 ", true, 7)]
        [InlineData("999", true, 999)]
        [InlineData("0", false, null)]
        [InlineData("1000", false, null)]
        [InlineData("x", false, null)]
        public void TheNumberTyped(string typed, bool good, int? number)
        {
            Assert.Equal(good, MarkerHand.Number(typed, out var got));
            Assert.Equal(number, got);
        }

        private static string Mod(string file, [CallerFilePath] string here = null) =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "..", "..", "BuildMode", file));

        // Copying: every way to have another one hands the marker's settings on, and nothing else changes for other things.
        [Fact]
        public void EveryCopyHandsTheMarkerOn()
        {
            string build = Mod("BuildMode.cs");
            Assert.Contains("HandOn(s, Overlay.MarkerTemplate(pointed));", build);
            Assert.Contains("HandOn(s, next.Marker);", build);
            Assert.Contains("HandOn(s, last.Marker);", build);
            Assert.Contains("next.Marker = Overlay.MarkerTemplate(held);", build);
            Assert.Contains("if (marker != null && s.Held != null) Overlay.CopyMarker(s.Held, marker);", build);
            Assert.Contains("Marker = Overlay.MarkerTemplate(held)", Mod("Again.cs"));
        }

        // Without a marker in reach the pick is the one it always was.
        [Fact]
        public void WithoutAMarkerInReachTheThingIsPickedAsBefore() =>
            Assert.Contains("if (bar == null && box == null) return thing;", Mod("BuildMode.cs"));
    }
}
