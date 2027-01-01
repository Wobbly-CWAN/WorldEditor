using System;
using System.IO;
using System.Runtime.CompilerServices;
using BuildModeMod;
using UnityEngine;
using Xunit;

namespace BuildModeTests
{
    /// <summary>Finding a marker that is too far off to be picked the usual way.</summary>
    public class MarkerFarTests
    {
        private static readonly Ray View = new Ray(new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 1f));

        // So far away, so many degrees beside the view's centre.
        private static Vector3 At(float away, float degrees = 0f) =>
            new Vector3(away * (float)Math.Sin(degrees * Math.PI / 180.0), 10f, away * (float)Math.Cos(degrees * Math.PI / 180.0));

        private static int Found(params Vector3[] middles) => MarkerHand.Far(middles, View, _ => false);

        [Theory]
        [InlineData(59f, false)]
        [InlineData(61f, true)]
        [InlineData(349f, true)]
        [InlineData(351f, false)]
        public void Between_60_and_350_metres(float away, bool found) => Assert.Equal(found ? 0 : -1, Found(At(away)));

        [Theory]
        [InlineData(1.4f, true)]
        [InlineData(1.6f, false)]
        public void Within_a_degree_and_a_half(float degrees, bool found) => Assert.Equal(found ? 0 : -1, Found(At(200f, degrees)));

        [Fact]
        public void The_nearest_to_the_views_centre_that_nothing_hides()
        {
            var middles = new[] { At(100f, 1f), At(300f, 0.2f), At(30f) };
            Assert.Equal(1, MarkerHand.Far(middles, View, _ => false));
            Assert.Equal(0, MarkerHand.Far(middles, View, m => m.z > 200f));   // a hill before the other
            Assert.Equal(-1, MarkerHand.Far(middles, View, _ => true));
        }

        [Fact]
        public void The_line_names_the_button_in_use()
        {
            Assert.Equal("Too far to carry. Press F and set its height.", MarkerHand.TooFarToCarry(true));
            Assert.Equal("Too far to carry. Press X and set its height.", MarkerHand.TooFarToCarry(false));
        }

        private static string Source(string name, [CallerFilePath] string here = null) =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", name));

        [Theory]
        [InlineData("BuildMode.cs", "return NearPointed(s) ?? (s.FarPointed = FarMarker(s));")]
        [InlineData("BuildMode.cs", "if (o == s.FarPointed)")]
        [InlineData("BuildMode.cs", "MarkerHand.TooFarToCarry(Again.UsesKeys(s.Player))")]
        [InlineData("BuildMode.cs", "Vector3.Distance(aim.origin, middle) - MarkerHand.SolidMargin")]
        [InlineData("BuildMode.cs", "if (!Overlay.Markers().Any()) return null;")]
        [InlineData("MarkerShow.cs", "private const float LabelReach = MarkerHand.FarReach;")]
        public void The_mode_does_it(string file, string code) => Assert.Contains(code, Source(file));
    }
}
