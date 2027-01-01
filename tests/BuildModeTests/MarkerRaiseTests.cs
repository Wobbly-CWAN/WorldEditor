using System.IO;
using System.Runtime.CompilerServices;
using BuildModeMod;
using Xunit;

namespace BuildModeTests
{
    /// <summary>How high a marker goes in the hand, and which one starts as high as the last.</summary>
    public class MarkerRaiseTests
    {
        [Theory]
        [InlineData(0f, 1, 0.5f)]
        [InlineData(9.5f, 1, 10f)]
        [InlineData(10f, 1, 12f)]
        [InlineData(12f, 1, 14f)]
        [InlineData(50f, 1, 60f)]
        [InlineData(300f, 1, 300f)]
        [InlineData(295f, 1, 300f)]
        [InlineData(10f, -1, 9.5f)]
        [InlineData(12f, -1, 10f)]
        [InlineData(50f, -1, 48f)]
        [InlineData(60f, -1, 50f)]
        [InlineData(0f, -1, -0.5f)]
        [InlineData(-1f, -1, -1f)]
        public void A_markers_steps_grow_with_the_height(float from, int step, float to) =>
            Assert.Equal(to, Aim.RaisedMarker(from, step));

        [Fact]
        public void Anything_else_still_stops_at_5_metres()
        {
            float raise = 0f;
            for (int i = 0; i < 80; i++) raise = Aim.Raised(raise, 1, Aim.MinRaise);
            Assert.Equal(Aim.MaxRaise, raise);
            Assert.Equal(5f, Aim.MaxRaise);
        }

        private static string Source([CallerFilePath] string here = null) =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/BuildMode.cs")).Replace("\r", "");

        // A copy, the last thing again and the one that comes by itself are handed on; one from the Build window isn't.
        [Fact]
        public void Only_what_is_handed_on_starts_as_high_as_the_last()
        {
            string source = Source();
            Assert.Matches(@"Overlay\.CopyMarker\(s\.Held, marker\);\s+//.*\s+if \(marker != null\) s\.Raise = s\.MarkerRaise;", source);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(source, @"\bs\.Raise = s\.MarkerRaise;"));
        }

        [Theory]
        [InlineData("if (s.New && Overlay.IsMarkerPiece(held)) s.MarkerRaise = s.Raise;")]
        [InlineData("if (Overlay.IsMarkerPiece(s.Held)) s.Raise = s.MarkerRaise = Aim.RaisedMarker(s.Raise, step);")]
        [InlineData("new Ray(down, Vector3.down), 600f")]
        public void The_hand_does_it(string code) => Assert.Contains(code, Source());
    }
}
