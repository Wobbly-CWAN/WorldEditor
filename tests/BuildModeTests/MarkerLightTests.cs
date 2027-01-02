using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BuildModeMod;
using MapOverlay;
using Xunit;

namespace BuildModeTests
{
    /// <summary>The game's light column and race ring as looks: what each choice writes, the colours and the notes.</summary>
    public class MarkerLightTests
    {
        private static MapItem Marker(string key = null, float? wide = null)
        {
            var m = MapItem.FromLine(Shapes.Record(Shapes.Spec(key ?? Shapes.MarkerBox)).Line);
            if (wide is float w) { var size = m.Size; size[0] = w; m.Size = size; }
            return m;
        }

        private static (string, string, string) Written(MapItem m) => (MarkerSpec.Look(m), MarkerSpec.GameLook(m), MarkerSpec.LookColour(m));

        [Theory]
        [InlineData(0, "hidden", null, "yellow")]
        [InlineData(1, "ring", null, "yellow")]
        [InlineData(2, "beam", null, "yellow")]
        [InlineData(3, "beam", "yellow", "yellow")]   // a column has the marker's yellow
        [InlineData(4, "ring", "ring", "green")]
        public void Each_choice_writes_its_row(int choice, string look, string game, string colour)
        {
            foreach (var key in new[] { Shapes.MarkerBox, Shapes.MarkerRound, Shapes.MarkerRing })
            {
                var m = Marker(key);
                MarkerHand.SetLookChoice(m, choice);
                Assert.Equal((look, game, colour), Written(m));
                Assert.Equal(choice, MarkerHand.LookChosen(m));
            }
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void Back_to_an_old_look_takes_gameLook_out(int from)
        {
            foreach (int to in new[] { 0, 1, 2 })
            {
                var m = Marker();
                Assert.True(MarkerHand.SetLookChoice(m, from));
                Assert.Contains("gameLook", m.Line);
                Assert.True(MarkerHand.SetLookChoice(m, to));
                Assert.DoesNotContain("gameLook", m.Line);
                Assert.Equal(to, MarkerHand.LookChosen(m));
            }
        }

        [Theory]
        [InlineData("red", "red")]
        [InlineData("green", "green")]
        [InlineData("yellow", "yellow")]
        [InlineData("pink", "green")]
        [InlineData("white", "green")]   // white isn't the chequered column
        public void A_column_keeps_the_colour_it_has_and_is_green_otherwise(string had, string has)
        {
            var m = Marker();
            MarkerHand.SetLookChoice(m, 2);
            MarkerSpec.SetLookColour(m, had);
            Assert.True(MarkerHand.SetLookChoice(m, MarkerHand.ColumnChoice));
            Assert.Equal(has, MarkerSpec.GameLook(m));
        }

        [Fact]
        public void A_column_has_four_colours_and_chequered_is_the_finish()
        {
            Assert.Equal(new[] { "Green", "Yellow", "Red", "Chequered" }, MarkerHand.ColourTexts(MarkerHand.ColumnChoice));
            var m = Marker();
            MarkerHand.SetLookChoice(m, MarkerHand.ColumnChoice);
            foreach (var colour in MarkerHand.ColourValues(MarkerHand.ColumnChoice))
            {
                MarkerHand.SetColour(m, colour);
                Assert.Equal(colour, MarkerSpec.GameLook(m));
                Assert.Equal(colour, MarkerHand.ColourOf(m));
            }
            Assert.Equal((MarkerSpec.Beam, "finish", "white"), Written(m));
            MarkerHand.SetLookChoice(m, MarkerHand.ColumnChoice);
            Assert.Equal("finish", MarkerSpec.GameLook(m));   // chosen again, it stays
            Assert.False(MarkerHand.SetColour(m, "blue"));
            Assert.Equal("look_finish", MarkerHand.ColourIcon("finish"));
            Assert.Equal("colour_pick", MarkerHand.ColourIcon("green"));
        }

        [Fact]
        public void The_race_ring_is_green_and_its_colour_locked()
        {
            var m = Marker();
            MarkerHand.SetLookChoice(m, MarkerHand.RaceRingChoice);
            Assert.Equal(new[] { "Green" }, MarkerHand.ColourTexts(MarkerHand.RaceRingChoice));
            Assert.Equal("green", MarkerHand.ColourOf(m));
            Assert.False(MarkerHand.SetColour(m, "red"));
            Assert.Equal((MarkerSpec.Ring, "ring", "green"), Written(m));
            Assert.True(MarkerHand.ColourLocked(MarkerHand.RaceRingChoice));
            Assert.True(MarkerHand.ColourLocked(0));
            Assert.False(MarkerHand.ColourLocked(MarkerHand.ColumnChoice));
        }

        [Fact]
        public void Every_choice_and_colour_has_its_own_picture()
        {
            var names = Enumerable.Range(0, MarkerHand.Looks.Length).Select(MarkerHand.LookIcon)
                .Concat(new[] { 2, MarkerHand.ColumnChoice }.SelectMany(MarkerHand.ColourValues).Select(MarkerHand.ColourDot)).Distinct().ToList();
            Assert.Equal(MarkerHand.Looks.Length, Enumerable.Range(0, MarkerHand.Looks.Length).Select(MarkerHand.LookIcon).Distinct().Count());
            foreach (var name in names) Assert.True(File.Exists(Path.Combine(Folder(), "../../BuildMode/Icons", name + ".png")), name);
        }

        private static string[] Notes(MapItem m, ModRaceMarkerResult? why = null) => MarkerHand.LookNotes(m, why, 32).ToArray();

        private static MapItem With(int choice, float wide = 24f, string key = null)
        {
            var m = Marker(key, wide);
            MarkerHand.SetLookChoice(m, choice);
            return m;
        }

        private const string Everybody = "Everybody sees it, vanilla players too.";

        [Fact]
        public void The_old_looks_are_for_this_PC_and_nothing_has_no_note()
        {
            Assert.Empty(Notes(With(0)));
            Assert.Equal(new[] { "Only players on this PC see it." }, Notes(With(1, 8f)));
            Assert.Equal(new[] { "Only players on this PC see it." }, Notes(With(2, 8f)));
        }

        [Fact]
        public void The_window_says_when_marker_and_light_dont_fit()
        {
            Assert.Equal(new[] { Everybody }, Notes(With(3, 24f)));
            Assert.Equal(new[] { Everybody, "The marker is 8 m wide, the column 24 m. Only the marker counts." }, Notes(With(3, 8f)));
            Assert.Equal(new[] { Everybody, "The marker is 8.5 m wide, the ring 29 m. Only the marker counts." }, Notes(With(4, 8.5f)));
            Assert.Equal(new[] { Everybody }, Notes(With(4, 29f, Shapes.MarkerRing)));
        }

        [Fact]
        public void The_window_says_when_the_marker_has_none()
        {
            Assert.Equal(new[] { "This map has more than 32 of these. This one shows a beam on this PC only." },
                Notes(With(3), ModRaceMarkerResult.TooMany));
            Assert.Equal(new[] { "This map has more than 32 of these. This one shows a ring on this PC only." },
                Notes(With(4, 29f), ModRaceMarkerResult.TooMany));
            Assert.Equal(new[] { "This version of the game doesn't have it. A beam is shown instead." },
                Notes(With(3), ModRaceMarkerResult.Unavailable));
            Assert.Empty(Notes(With(3), ModRaceMarkerResult.Failed));
        }

        private static string Folder([CallerFilePath] string here = null) => Path.GetDirectoryName(here);
    }
}
