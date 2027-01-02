// A marker's and a start place's rows in the thing's window. Each change is one undo step.
using System.Linq;
using MapOverlay;
using ModdingToolkit;

namespace BuildModeMod
{
    internal static class MarkerRows
    {
        internal const string NumberLabel = "Number", DoesLabel = "Does", HoldLabel = "While somebody is inside",
            RoomLabel = "Make room here", NewerLine = "From a newer version",
            WhichLabel = "Which things", CarriedLabel = "Also while carried", ThingsLine = "Things are loose ones, such as a ball you placed.",
            LookLabel = "Look in play", LookColourLabel = "Look colour", SidesLabel = "Foam blocks for vanilla", HeightLabel = "Up", HeightHelp = "Height above the ground.";
        private static readonly (string Who, string Label)[] Who =
        {
            (MarkerSpec.Foot, "On foot"), (MarkerSpec.Vehicles, "Cars"), (MarkerSpec.Planes, "Planes"),
            (MarkerSpec.Boats, "Boats"), (MarkerSpec.Things, "Things"),
        };
        private const float Near = 50f, HeightStep = 5f, MostHeight = 300f;

        /// <summary>The rows under the name.</summary>
        internal static void Rows(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            var rec = Overlay.MarkerOf(o);
            if (rec == null) return;
            bool can = Overlay.CanName(o);
            void Change(string what, System.Func<MapItem, bool> change)
            {
                if (!o.IsValid) return;
                Overlay.EditMarker(o, player, what, change);
                window.Refresh();
            }
            if (MarkerSpec.NumberKnown(rec))
            {
                var input = page.AddInput(NumberLabel, () => MarkerSpec.Number(rec)?.ToString() ?? "", text =>
                {
                    if (MarkerHand.Number(text, out int? n)) Change("numbered", r => MarkerSpec.SetNumber(r, n));
                }, new MenuInputOptions { MaxLength = 3, Placeholder = "none", Validate = text => MarkerHand.Number(text, out _) ? null : "1 to 999" });
                input.Enabled = can;
                if (rec.Label != null && MarkerSpec.Number(rec) is int number)
                {
                    int same = 0;
                    foreach (var other in MarkerSpec.SameCourse(Overlay.Markers(), rec.Label))
                        if (MarkerSpec.Number(other) == number) same++;
                    if (same > 1) page.AddNote((same == 2 ? "Two" : same.ToString()) + " are number " + number + ".");
                }
            }
            foreach (var row in MarkerSpec.SizeRows(rec.Key))
            {
                int axis = row.Axis;
                page.AddSlider(row.Label, () => rec.Size[axis], value =>
                {
                    if (!o.IsValid) return;
                    var now = Overlay.ResizeMarker(o, player, axis, value);
                    // Another object: the window goes on with that one, and closes when there's none yet.
                    if (now != null && now != o) FurnitureWindow.Follow(player, now);
                    else window.Refresh();
                }, MarkerSpec.SizeStep, row.Least, row.Most, "0.0", " m", !can);
            }
            bool grounded = Overlay.HeightOf(o) != null;
            var lift = page.AddSlider(HeightLabel, BuildMenu.TabIcon("height"), () => o.IsValid ? Overlay.HeightOf(o) ?? 0f : 0f, value =>
            {
                if (!o.IsValid) return;
                var now = Overlay.SetHeight(o, player, value);
                if (now != null && now != o) FurnitureWindow.Follow(player, now);
                else window.Refresh();
            }, HeightStep, 0f, MostHeight, "0", " m", !can || !grounded);
            lift.Help = HeightHelp;
            if (!grounded) page.AddNote(MarkerHand.NoGroundLine);
            if (rec.Key != Shapes.MarkerStart)
            {
                if (MarkerSpec.Who(rec) != null)
                    foreach (var (who, label) in Who)
                        page.AddCheckbox(label, () => MarkerSpec.Who(rec)?.Contains(who) == true,
                            on => Change("changed", r => MarkerSpec.SetWho(r, who, on)), !can);
                if (MarkerSpec.Who(rec)?.Contains(MarkerSpec.Things) == true)
                {
                    page.AddNote(ThingsLine);
                    if (MarkerSpec.Only(rec) is string only)
                    {
                        var (labels, values, _, gone) = MarkerSpec.OnlyChoices(only, Overlay.LooseNear(o.GameObject.transform.position, Near));
                        int Chosen() => System.Math.Max(0, System.Array.IndexOf(values, MarkerSpec.Only(rec)));
                        var which = page.AddChoice(WhichLabel, MarkerHand.WhichShown(labels), Chosen,
                            i => Change("changed", r => MarkerSpec.SetOnly(r, values[i])), !can);
                        which.Help = labels[Chosen()];
                        if (gone != null) page.AddNote(gone);
                    }
                    if (MarkerSpec.Flag(rec, "carried") != null)
                        page.AddCheckbox(CarriedLabel, () => MarkerSpec.Flag(rec, "carried") == true,
                            on => Change("changed", r => MarkerSpec.SetFlag(r, "carried", on)), !can);
                }
                // Kill zones and checkpoints are offered once they work.
                string does = MarkerSpec.Does(rec);
                var offered = MarkerHand.DoesOffered(Checkpoints.Works);
                if (does != null && offered.Contains(does))
                {
                    string icon = MarkerHand.DoesIcon(does);
                    var row = page.AddChoice(DoesLabel, icon == null ? null : BuildMenu.TabIcon(icon), offered.Select(MarkerHand.DoesText).ToArray(),
                        () => System.Math.Max(0, System.Array.IndexOf(offered, MarkerSpec.Does(rec))),
                        i => Change("changed", r => MarkerSpec.Choose(r, offered[i])), !can);
                    row.Help = MarkerHand.DoesHelp(does);
                    if (does == MarkerSpec.Switch && MarkerSpec.Flag(rec, "hold") != null)
                        page.AddCheckbox(HoldLabel, () => MarkerSpec.Flag(rec, "hold") == true,
                            on => Change("changed", r => MarkerSpec.SetFlag(r, "hold", on)), !can);
                    if (MarkerHand.DoesNote(does, does == MarkerSpec.Checkpoint ? Checkpoints.WhyNoPlace(rec) : null) is string note)
                        page.AddNote(note);
                }
                if (MarkerSpec.Look(rec) is string look)
                {
                    int choice = LookChoices.LookChosen(rec);
                    var shape = page.AddChoice(LookLabel, BuildMenu.TabIcon(LookChoices.LookIcon(choice)), LookChoices.LookTexts(rec.Key == Shapes.MarkerBox),
                        () => System.Math.Max(0, LookChoices.LookChosen(rec)),
                        i => Change("changed", r => LookChoices.SetLookChoice(r, i)), !can);
                    shape.Help = MarkerHand.LookHelp(look, rec.Key == Shapes.MarkerBox);
                    if (LookChoices.GameHelp(choice) is string help) shape.Help = help;
                    var colours = LookChoices.ColourValues(choice);
                    page.AddChoice(LookColourLabel, BuildMenu.TabIcon(LookChoices.ColourIcon(LookChoices.ColourOf(rec))), LookChoices.ColourTexts(choice),
                        () => System.Math.Max(0, System.Array.IndexOf(colours, LookChoices.ColourOf(rec))),
                        i => Change("changed", r => LookChoices.SetColour(r, colours[i])),
                        !can || look == MarkerSpec.Hidden || choice == LookChoices.RaceRingChoice);
                    foreach (var line in LookChoices.LookNotes(rec, SharedLook.Why(rec.Id), ModRaceMarkers.Most)) page.AddNote(line);
                }
                if (MarkerSpec.Sides(rec) != null)
                {
                    page.AddCheckbox(SidesLabel, BuildMenu.TabIcon("foam_blocks"), () => Overlay.HasSides(rec), on =>
                    {
                        if (!o.IsValid) return;
                        BuildMode.Say(player, Overlay.SetSides(o, player, on));   // why not, or only one side
                        window.Refresh();
                    }, !can);
                    if (Overlay.HasSides(rec)) page.AddNote(MarkerHand.SidesNote);
                }
            }
            if (MarkerSpec.FromNewer(rec)) page.AddNote(NewerLine);
            if (rec.Label != null && MarkerSpec.Number(rec) != null)
            {
                var room = page.AddButton(RoomLabel, () =>
                {
                    if (!o.IsValid) return;
                    Overlay.MakeRoom(o, player);
                    window.Refresh();
                });
                room.Enabled = can;
            }
        }
    }
}
