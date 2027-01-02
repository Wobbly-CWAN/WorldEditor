using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    /// <summary>Build menu > Settings.</summary>
    internal static class FurniturePage
    {
        internal const string LooseNote = "Then it can be pushed again. When you're far away, it goes back to its old place.";
        internal const string LetLoose = "Let loose. It goes back to its own place when you go far away.";

        internal const string PartNote = "Aim at it in Build mode to change or delete it.";
        internal const string ProtectLabel = "Protect missions";
        internal const string ProtectedLine = "Missions are protected: you can't change the things they need.";
        internal const string UnprotectedLine = "Missions are not protected.";
        internal const string WarnLine = "If you turn this off, you can. But a mission may not work until you put its things back.";
        internal const string ForGoodLine = "<b>This world will never earn achievements again, even if you turn protection back on. This can't be undone.</b>";
        internal const string AlreadyLine = "This world already earns no achievements.";
        internal const string CopyLine = "Your world is copied first.";
        internal const string KeepButton = "Keep missions protected";
        internal const string OffButton = "Turn off protection";   // a longer label is cut off; the bold line says what it costs
        internal const string OnButton = "Turn protection on";
        internal const string PrimaryLine = "Only player 1 can change this.";
        internal const string OwnColourWords = "own colour";

        internal static void Build(MenuPage page)
        {
            var player = page.Player;
            if (player == null || OpenMap(page)) return;
            Status(page);
            int shapes = Overlay.ShapeCount;
            if (shapes > 0) page.Info($"Building parts: {shapes}. Change them in Build mode.");
            page.AddSubMenu("Your changes (" + Overlay.ChangeCount + ")", BuildList);
            page.AddSubMenu(ProtectLabel, BuildProtect).Value = Overlay.Protected ? "On" : "Off";
            Pictures(page);
        }

        // The picture rows of each page that shows them; a row is dead once its page was built again, left or closed.
        private static readonly List<(MenuRow Count, MenuRow Button)> Shown = new List<(MenuRow, MenuRow)>();
        private static float _nextCount;

        /// <summary>"Make them all now" counts only while its page is seen.</summary>
        internal static bool PicturesShown()
        {
            foreach (var rows in Shown)
                if (rows.Button.Active) return true;
            return false;
        }

        /// <summary>The count is asked once a second.</summary>
        internal static void TickPictures()
        {
            if (Shown.Count == 0 || Time.realtimeSinceStartup < _nextCount) return;
            _nextCount = Time.realtimeSinceStartup + 1f;
            Shown.RemoveAll(rows => !rows.Button.Active);
            foreach (var rows in Shown) Say(rows);
        }

        private static void Pictures(MenuPage page)
        {
            var count = page.AddNote(MenuWords.CountingPictures);
            MenuRow button = null;
            button = page.AddButton(MenuWords.MakeAllLabel, () =>
            {
                Icons.MakeAll = !Icons.MakeAll;
                Say((count, button));
            });
            Shown.RemoveAll(rows => !rows.Button.Active);
            Shown.Add((count, button));
            Say((count, button));
        }

        private static void Say((MenuRow Count, MenuRow Button) rows)
        {
            Icons.Progress(out int have, out int total);
            var (note, label, enabled) = MenuWords.PictureRows(have, total, Icons.AheadStopped, Icons.MakeAll);
            rows.Count.Label = note;
            rows.Button.Label = label;
            rows.Button.Enabled = enabled;
        }

        // The protection switch. This page is the question before it's turned off.
        // Notes, not Info: the text area's small italics were hard to read, most of all in split-screen.
        private static void BuildProtect(MenuPage page)
        {
            var player = page.Player;
            if (player == null || OpenMap(page)) return;
            Status(page);
            bool protect = Overlay.Protected;
            page.AddNote(Big(player, protect ? ProtectedLine : UnprotectedLine));
            int refused = protect ? Overlay.RefusedChanges : 0;
            if (refused > 0)
                page.AddNote(Big(player, $"{refused} of your changes are to things that missions need or are in mission places. If a mission doesn't work, put them back in Your changes."));
            if (!Overlay.CanEdit) return;   // a guest, or nothing can be changed now
            if (player.LocalIndex != 0) { page.AddNote(Big(player, PrimaryLine)); return; }
            if (!protect)
            {
                page.AddButton(OnButton, () => Press(player, () => Say(player, Overlay.TurnProtectionOn(player))));
                return;
            }
            bool already = Achievements.OffInThisWorld;
            page.AddNote(Big(player, WarnLine));
            page.AddNote(Big(player, already ? AlreadyLine : ForGoodLine));
            if (!already) page.AddNote(Big(player, CopyLine));   // no copy is made in a world that already earns none
            // First, so the cursor starts here. A menu page can't step back by itself, so this closes the menu.
            var window = page.Window;
            page.AddButton(KeepButton, () =>
            {
                if (window != null) window.Close();
                else ModMenu.Close(player);
            });
            page.AddButton(OffButton, () => Press(player, () => Say(player, Overlay.TurnProtectionOff(player))));
        }

        // Every button of these pages that changes the world goes through this: refused while a game mode runs.
        private static void Press(ModPlayer player, Action press) =>
            ModeRule.Press(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name, why => Say(player, why), press);

        // Split-screen halves the view, so these notes are set larger.
        private static string Big(ModPlayer player, string text) => Net.LocalPlayers.Count() > 1 ? "<size=135%>" + text + "</size>" : text;

        // Null: it worked, and the page shows it.
        private static void Say(ModPlayer player, string problem)
        {
            if (problem != null)
                ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, problem, new ModNotifyOptions { Seconds = 5f });
            ModMenu.Refresh(player);
            BuildMenu.Refresh(player);
        }

        // What's wrong at the top, and why nothing can be changed.
        private static void Status(MenuPage page)
        {
            string problem = Overlay.Problem, why = Overlay.WhyNot;
            if (problem != null) page.Info(problem);
            if (why != null && why != problem) page.Info(why);
        }

        // While a map is open, what these pages list and change would be the map: they say why and nothing else.
        private static bool OpenMap(MenuPage page)
        {
            if (!(Overlay.SessionSays is string open)) return false;
            page.Info(open);
            return true;
        }

        // What has been typed on the page of "Save this world as a map", and the file once it's saved.
        private sealed class MapDraft
        {
            internal string Title = "", Author = "", Saved;
        }

        // The question before the world becomes a map, and after saving the way to its file.
        private static void BuildSaveAs(MenuPage page, MapDraft draft)
        {
            var player = page.Player;
            if (player == null || OpenMap(page)) return;
            if (draft.Saved == null && Overlay.WhyNotSaveAsMap is string why) { page.Info(why); return; }
            Overlay.MapCounts(out int objects, out int islandChanges);
            page.AddNote(Big(player, MenuWords.MapCounts(objects, islandChanges)));
            // Another title or author can be saved as another map.
            page.AddInput(MenuWords.MapTitleLabel, () => draft.Title, text => { if (text != draft.Title) (draft.Title, draft.Saved) = (text, null); },
                new MenuInputOptions { MaxLength = MapFile.MostTitle, Placeholder = MapDocument.NewTitle, Validate = Names.WhyNot });
            page.AddInput(MenuWords.MapAuthorLabel, () => draft.Author, text => { if (text != draft.Author) (draft.Author, draft.Saved) = (text, null); },
                new MenuInputOptions { MaxLength = MapFile.MostAuthor, Validate = Names.WhyNot });
            // Stays, greyed: a second quick press must not save a second map or land on the button below.
            var save = page.AddButton(MenuWords.SaveMapLabel, BuildMenu.TabIcon("save_map"), () =>
            {
                if (draft.Saved != null) return;
                string problem = Overlay.SaveAsMap(draft.Title, draft.Author, out string path);
                draft.Saved = path;
                Say(player, problem);
            });
            save.Enabled = draft.Saved == null;
            if (draft.Saved == null) return;
            page.AddNote(Big(player, MenuWords.SavedAs(Path.GetFileName(draft.Saved))));
            page.AddButton(MenuWords.OpenFolderLabel, BuildMenu.TabIcon("folder"),
                () => Application.OpenURL(new Uri(Path.GetDirectoryName(draft.Saved)).AbsoluteUri));
        }

        // One line per change, nearest first: "Couch 2 ... 3 m  >". What it is and what can be done is on its own page, so the
        // name always fits, and a double press can't take back two changes.
        private static void BuildList(MenuPage page)
        {
            var player = page.Player;
            if (player == null || OpenMap(page)) return;
            Status(page);
            // Above the list, which can be long.
            var draft = new MapDraft();
            var saveAs = page.AddSubMenu(MenuWords.SaveAsMapLabel, BuildMenu.TabIcon("save_map"), p => BuildSaveAs(p, draft));
            saveAs.Enabled = Overlay.WhyNotSaveAsMap == null;
            Vector3? here = player.Position;
            var items = Overlay.Changes.OrderBy(c => here == null ? 0f : Vector3.Distance(here.Value, c.Where)).Select(c =>
            {
                var last = c;
                return new MenuListItem(Names.Title(c.Name, c.Label))
                {
                    Key = c.Id,   // two pieces can have the same name
                    Value = here == null ? "" : Away(here.Value, c),
                    Icon = OwnColour(c),
                    Help = State(c),
                    SubPage = p => last = BuildOne(p, last),
                };
            }).ToList();
            page.AddList(items, null, new MenuListOptions { Empty = "Nothing changed yet." });
            int more = Overlay.ChangeCount - Overlay.Changes.Count;
            if (more > 0) page.Info($"And {more} more pieces, farther away.");
        }

        // Returns the change as it is now, so the page can say what happened once it's gone from the list.
        private static OverlayChange BuildOne(MenuPage page, OverlayChange last)
        {
            if (OpenMap(page)) return last;
            var c = Overlay.Changes.FirstOrDefault(x => x.Id == last.Id);
            Status(page);
            if (c == null)
            {
                page.Info(last.Placed ? Deleted(last.Name) : last.Status == OverlayStatus.NotFound ? "Taken off the list." : last.Deleted ? last.Name + " is back in its own place."
                    : last.Scenery ? last.Name + " is back in its own place." : last.Fixed ? LetLoose : last.Name + " has its original look again.");
                return last;
            }
            Vector3? here = page.Player?.Position;
            // The distance is to the spot, so it isn't said of a vehicle that's somewhere else.
            string state = State(c);
            page.Info(c.AwaitsGuests ? state : state + (here == null || state == VehicleText.AwayState ? "." : ", " + Away(here.Value, c) + " away."));
            if (c.Part)
            {
                page.AddNote(PartNote);
                return c;
            }
            if (c.Placed)
            {
                // A new piece can only be deleted, whether or not this version still knows it.
                var player = page.Player;
                Action remove = () => Press(player, () =>   // also the answer to the question
                {
                    if (Overlay.Delete(c, player, c.Name + " deleted")) ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, Deleted(c.Name));
                });
                Action press = () => Press(player, () =>
                {
                    if (Overlay.UndoBringsBack(c)) remove();
                    else DeleteQuestion.Ask(player, c.Name, remove, DeleteQuestion.ForGood);
                });
                if (c.Vehicle)
                {
                    // Always drawn: this is how one that broke or sank comes back early.
                    var back = page.AddButton(VehicleText.BackLabel, BuildMenu.TabIcon("back_to_spot"), () => Press(player, () =>
                    {
                        if (Overlay.BackToSpot(c.Id, out string why))
                            ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, VehicleText.BackDone(c.Name));
                        else
                            ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                    }));
                    back.Enabled = Overlay.CanEdit && c.Away;
                }
                var delete = c.Vehicle ? page.AddButton("Delete", BuildMenu.TabIcon("delete"), press) : page.AddButton("Delete", press);
                delete.Enabled = Overlay.CanEdit;
                return c;
            }
            bool missing = c.Status == OverlayStatus.NotFound;
            if (missing || c.Deleted)
            {
                var row = page.AddButton(missing ? "Take off the list" : "Put back", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));
                row.Enabled = Overlay.CanEdit;
                return c;
            }
            if (c.Scenery)
            {
                var back = page.AddButton("Put it back", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));
                back.Enabled = Overlay.CanEdit && c.Fixed;
                return c;
            }
            if (c.Fixed) page.Info(LooseNote);
            // Both always drawn: a second quick press must not land on the other one.
            var loose = page.AddButton("Let loose", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));
            loose.Enabled = Overlay.CanEdit && c.Fixed;
            var original = page.AddButton("Original look", () => Press(page.Player, () =>
            {
                using (Overlay.Step(page.Player, c.Name + " original look")) Overlay.ResetLook(c);
            }));
            original.Enabled = Overlay.CanEdit && c.Look.Any;
            return c;
        }

        private static string Deleted(string name) => "Deleted " + name + ".";

        private static string State(OverlayChange c)
        {
            // A piece we added has its place from us: it's only unfound when this version doesn't know what it is.
            if (c.Status == OverlayStatus.NotFound) return c.Seasonal ? "Comes back at Christmas" : c.Placed ? BuildMenu.UnknownLine : "Not in this world any more";
            if (c.Deleted) return "Deleted";
            if (c.AwaitsGuests) return "Comes back when your guests have left.";
            if (c.Away) return VehicleText.AwayState;
            var parts = new List<string>();
            if (c.Placed) parts.Add("placed");
            else if (c.Fixed) parts.Add(c.Scenery ? "moved" : "fixed in place");
            foreach (var id in new[] { c.Look.Colour, c.Look.Colour2 })
                if (id != null) parts.Add(ColourText.TryParse(id, out _, out _, out _) ? OwnColourWords : Overlay.ColourName(id).ToLowerInvariant());
            if (parts.Count == 0) return "Changed";   // a look this version can't read
            var text = string.Join(", ", parts.ToArray());
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        // A colour from the swatches or the wheel has no name: its square stands for it.
        private static ModIcon OwnColour(OverlayChange c)
        {
            foreach (var id in new[] { c.Look.Colour, c.Look.Colour2 })
                if (ColourText.TryParse(id, out byte r, out byte g, out byte b)) return ColourWindow.Square(new Color32(r, g, b, 255));
            return null;
        }

        private static string Away(Vector3 here, OverlayChange c) => Mathf.RoundToInt(Vector3.Distance(here, c.Where)) + " m";
    }
}
