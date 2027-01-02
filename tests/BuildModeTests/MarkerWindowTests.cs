using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BuildModeMod;
using MapOverlay;
using Xunit;

namespace BuildModeTests
{
    /// <summary>A marker's rows for its look, its height and what it does: the words, and the calls that need the game.</summary>
    public class MarkerWindowTests
    {
        [Fact]
        public void A_box_has_a_frame_on_the_ground_where_the_others_have_a_ring()
        {
            Assert.Equal(new[] { "Nothing", "Frame", "Beam", "Column", "Race ring" }, MarkerHand.LookTexts(true));
            Assert.Equal(new[] { "Nothing", "Ring", "Beam", "Column", "Race ring" }, MarkerHand.LookTexts(false));
            Assert.Equal(new[] { ("hidden", null), ("ring", null), ("beam", null), ("beam", "green"), ("ring", "ring") }, MarkerHand.Looks);
        }

        [Fact]
        public void The_colours_start_with_a_large_letter_and_stay_in_their_order()
        {
            Assert.Equal(new[] { "Yellow", "Orange", "Red", "Pink", "Purple", "Blue", "Green", "White" }, MarkerHand.ColourTexts());
        }

        [Fact]
        public void Kill_zone_and_checkpoint_are_offered_only_when_they_work()
        {
            Assert.Equal(new[] { "none", "switch" }, MarkerHand.DoesOffered(false));
            Assert.Equal(new[] { "none", "switch", "kill", "checkpoint" }, MarkerHand.DoesOffered(true));
            Assert.Equal(new[] { "Nothing", "Switch", "Kill zone", "Checkpoint" },
                MarkerHand.DoesOffered(true).Select(MarkerHand.DoesText));
            Assert.Equal(new[] { null, null, "kill_zone", "checkpoint" }, MarkerHand.DoesOffered(true).Select(MarkerHand.DoesIcon));
        }

        [Fact]
        public void The_line_under_Does_says_why_a_checkpoint_takes_nobody()
        {
            Assert.Null(MarkerHand.DoesNote(MarkerSpec.Switch, "why"));
            Assert.Null(MarkerHand.DoesNote(MarkerSpec.None, null));
            Assert.Equal(MarkerHand.KillNote, MarkerHand.DoesNote(MarkerSpec.Kill, "why"));
            Assert.Equal(MarkerHand.CheckpointNote, MarkerHand.DoesNote(MarkerSpec.Checkpoint, null));
            Assert.Equal("why", MarkerHand.DoesNote(MarkerSpec.Checkpoint, "why"));
        }

        // The widths are the toolkit's: an arrow row's value slot is 140 at most, and a slider row with an icon leaves its
        // label 60.
        [Fact]
        public void Every_choice_of_an_arrow_row_fits_it()
        {
            var all = MarkerHand.DoesOffered(true).Select(MarkerHand.DoesText)
                .Concat(MarkerHand.LookTexts(true)).Concat(MarkerHand.LookTexts(false)).Concat(MarkerHand.ColourTexts())
                .Concat(MarkerHand.ColourTexts(MarkerHand.ColumnChoice)).Concat(MarkerHand.ColourTexts(MarkerHand.RaceRingChoice))
                .Concat(ScriptText.Kinds).Concat(ScriptText.YesNo);
            foreach (var text in all) Assert.True(RowText.Width(text, 28f) <= 140f, text);
            Assert.True(RowText.Width(MarkerRows("HeightLabel"), 28f) <= 60f);
        }

        private static string MarkerRows(string name) =>
            System.Text.RegularExpressions.Regex.Match(Source(), name + " = \"([^\"]*)\"").Groups[1].Value;

        [Fact]
        public void Which_things_is_the_name_alone_cut_to_fit()
        {
            var shown = MarkerHand.WhichShown(new[] { "Anything loose", "Called ball", "Every Apple", "Another kind",
                "Called WWWWWWWWWWWWWWWWWWWWWWWW" });
            Assert.Equal(new[] { "Anything", "ball", "Apple", "Other kind" }, shown.Take(4));
            Assert.EndsWith("...", shown[4]);
            Assert.All(shown, s => Assert.True(RowText.Width(s, 28f) <= 140f, s));
        }

        [Fact]
        public void Every_line_at_the_bottom_fits_it()
        {
            var lines = new[] { MarkerHand.DoesHelp(MarkerSpec.None), MarkerHand.DoesHelp(MarkerSpec.Switch),
                MarkerHand.LookHelp(MarkerSpec.Hidden, true), MarkerHand.LookHelp(MarkerSpec.Ring, true),
                MarkerHand.LookHelp(MarkerSpec.Ring, false), MarkerHand.LookHelp(MarkerSpec.Beam, false),
                MarkerHand.GameHelp(MarkerHand.ColumnChoice), MarkerHand.GameHelp(MarkerHand.RaceRingChoice),
                MarkerRows("HeightHelp"), ScriptText.StartHelp, ScriptText.UsedElsewhere, ScriptText.TooManyValues,
                ScriptText.NewerLine, ScriptText.Have(0), ScriptText.Have(999) };
            foreach (var line in lines) Assert.True(RowText.Width(line, 26f) <= RowText.HelpRoom, line);
            Assert.Null(MarkerHand.DoesHelp(MarkerSpec.Kill));
            Assert.Null(MarkerHand.DoesHelp(MarkerSpec.Checkpoint));
            Assert.Equal("A frame on the ground.", MarkerHand.LookHelp(MarkerSpec.Ring, true));
            Assert.Equal("A ring.", MarkerHand.LookHelp(MarkerSpec.Ring, false));
        }

        private static string Source([CallerFilePath] string here = null) =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/MarkerRows.cs"));

        [Theory]
        [InlineData("MarkerHand.DoesOffered(Checkpoints.Works)")]
        [InlineData("MarkerSpec.Choose(r, offered[i])")]   // a kill zone counts who rides, too
        [InlineData("Checkpoints.WhyNoPlace(rec)")]
        [InlineData("!can || look == MarkerSpec.Hidden")]   // no colour for nothing
        [InlineData("foreach (var line in MarkerHand.LookNotes(rec, SharedLook.Why(rec.Id), ModRaceMarkers.Most)) page.AddNote(line);")]
        [InlineData("i => Change(\"changed\", r => MarkerHand.SetLookChoice(r, i)), !can);")]
        [InlineData("i => Change(\"changed\", r => MarkerHand.SetColour(r, colours[i])),")]
        [InlineData("|| choice == MarkerHand.RaceRingChoice")]
        [InlineData("if (MarkerHand.GameHelp(choice) is string help) shape.Help = help;")]
        [InlineData("BuildMode.Say(player, Overlay.SetSides(o, player, on));")]
        [InlineData("if (Overlay.HasSides(rec)) page.AddNote(MarkerHand.SidesNote);")]
        [InlineData("var now = Overlay.SetHeight(o, player, value);")]
        [InlineData("HeightStep, 0f, MostHeight, \"0\", \" m\", !can || !grounded")]
        [InlineData("HeightStep = 5f, MostHeight = 300f")]
        [InlineData("HeightLabel = \"Up\"")]   // a box has its own "Height", and the row no room for more
        [InlineData("lift.Help = HeightHelp;")]
        [InlineData("MarkerHand.WhichShown(labels), Chosen,")]
        [InlineData("which.Help = labels[Chosen()];")]
        [InlineData("row.Help = MarkerHand.DoesHelp(does);")]
        [InlineData("shape.Help = MarkerHand.LookHelp(look, rec.Key == Shapes.MarkerBox);")]
        [InlineData("BuildMenu.TabIcon(\"height\")")]
        [InlineData("BuildMenu.TabIcon(MarkerHand.LookIcon(choice))")]
        [InlineData("BuildMenu.TabIcon(MarkerHand.ColourIcon(MarkerHand.ColourOf(rec)))")]
        [InlineData("BuildMenu.TabIcon(\"foam_blocks\")")]
        public void The_rows_do_it(string code) => Assert.Contains(code, Source());

        [Fact]
        public void The_window_goes_on_with_the_marker_that_was_moved_up() =>
            Assert.Matches(@"Overlay\.SetHeight\(o, player, value\);\s+if \(now != null && now != o\) FurnitureWindow\.Follow\(player, now\);", Source());

        [Theory]
        [InlineData("height")]
        [InlineData("look_ring")]
        [InlineData("look_beam")]
        [InlineData("look_none")]
        [InlineData("look_column")]
        [InlineData("look_race_ring")]
        [InlineData("look_finish")]
        [InlineData("foam_blocks")]
        [InlineData("kill_zone")]
        [InlineData("checkpoint")]
        [InlineData("colour_pick")]
        public void The_icon_is_there(string name) =>
            Assert.True(File.Exists(Path.Combine(Folder(), "../../BuildMode/Icons", name + ".png")), name);

        private static string Folder([CallerFilePath] string here = null) => Path.GetDirectoryName(here);
    }
}
