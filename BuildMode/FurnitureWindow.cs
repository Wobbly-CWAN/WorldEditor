using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    /// <summary>The small window on one piece, in one player's view.</summary>
    internal static class FurnitureWindow
    {
        private const string TooFar = "Too far from where it belongs. Push it back to fix it here.";

        internal const string LightColourLabel = "Light colour", BrightnessLabel = "Brightness";
        internal const string FixedNote = "Off: nobody can push it.";
        internal const string LooseNote = "On: it can be pushed. When you're far away, it goes back.";
        internal const string NewLooseNote = "On: it can be pushed. When you're far away, it goes back.";

        private sealed class Shown
        {
            internal ModWindow Window;
            internal ModWorldObject Object;
            internal bool Home, Ready, InUse, Away;
            internal List<ModWorldObject> Building;   // outlined while its rows are there
            internal readonly ScriptDraft Draft = new ScriptDraft();
            internal ModRaceMarkerResult? NoLight;   // why a marker has none of the game's looks, as the window says it
        }

        private static readonly Dictionary<ModPlayer, Shown> Windows = new Dictionary<ModPlayer, Shown>();

        internal static void Open(ModPlayer player, ModWorldObject o)
        {
            if (player == null || o == null || !o.IsValid) return;
            if (Windows.TryGetValue(player, out var old) && old.Window.Active) return;
            o.Prepare();   // a tree: Delete waits for it
            var shown = new Shown { Object = o, Home = o.InHomeArea, Ready = o.IsReady, InUse = InUse(o), Away = Away(o), NoLight = NoLight(o) };
            var window = ModUI.OpenWindow(Plugin.Instance, player, Overlay.TitleOf(o), page => Build(page, shown.Object), Closed,
                new ModWindowOptions { Placement = ModWindowPlacement.DockedRight, Size = ModWindowSize.Small });
            if (!window.Active)
            {
                Plugin.L.LogWarning("The furniture window didn't open: " + window.Error);
                return;
            }
            shown.Window = window;
            Windows[player] = shown;
        }

        /// <summary>The window's thing has been made anew, as a marker of another size is: the window goes on with that one.</summary>
        internal static void Follow(ModPlayer player, ModWorldObject o)
        {
            if (player == null || o == null || !Windows.TryGetValue(player, out var s)) return;
            s.Object = o;
            s.Window.Refresh();
        }

        // Only asked of vehicles: they're the ones that can be sat in, and leave their spot.
        private static bool InUse(ModWorldObject o) => o.IsVehicle && o.IsInUse;

        private static bool Away(ModWorldObject o) => o.IsVehicle && Overlay.IdFor(o) is string id && Overlay.ShownAway(id);

        // Map Overlay makes a column a moment after it's chosen, and only then knows that it can't.
        private static ModRaceMarkerResult? NoLight(ModWorldObject o) =>
            Overlay.IsMarkerPiece(o) && Overlay.IdFor(o) is string id ? SharedLook.Why(id) : null;

        internal static ScriptDraft Draft(ModPlayer player) =>
            player != null && Windows.TryGetValue(player, out var s) ? s.Draft : new ScriptDraft();

        internal static bool AnyOpen => Windows.Count > 0;

        /// <summary>What this player's window offers to move, colour or delete as a whole; null for one without that.</summary>
        internal static List<ModWorldObject> Outline(ModPlayer player) => Windows.TryGetValue(player, out var s) ? s.Building : null;

        internal static bool IsOpen(ModPlayer player) => player != null && Windows.ContainsKey(player);

        internal static void RefreshAll()
        {
            foreach (var s in Windows.Values.ToList()) s.Window.Refresh();
        }

        internal static void Tick()
        {
            if (Windows.Count == 0) return;
            foreach (var s in Windows.Values.ToList())
            {
                // Deleted, replaced or unloaded, or nothing can be changed any more.
                if (!s.Object.IsValid || !Overlay.CanEdit) { s.Window.Close(); continue; }
                bool home = s.Object.InHomeArea, ready = s.Object.IsReady, inUse = InUse(s.Object), away = Away(s.Object);
                var noLight = NoLight(s.Object);
                if (home == s.Home && ready == s.Ready && inUse == s.InUse && away == s.Away && noLight == s.NoLight) continue;
                s.NoLight = noLight;
                s.Home = home;
                s.Ready = ready;
                s.InUse = inUse;
                s.Away = away;
                s.Window.Refresh();
            }
        }

        internal static void Close(ModPlayer player)
        {
            if (player != null && Windows.TryGetValue(player, out var s)) s.Window.Close();
        }

        /// <summary>
        /// What's being typed in this player's window is taken, before the window goes. False: it isn't valid, the field
        /// stays open and says why. True without a window.
        /// </summary>
        internal static bool KeepTyped(ModPlayer player) =>
            player == null || !Windows.TryGetValue(player, out var s) || s.Window.KeepTyped();

        private static void Closed(ModWindow window)
        {
            if (Windows.TryGetValue(window.Player, out var s) && s.Window == window) Windows.Remove(window.Player);
            BuildMode.Settle(window.Player);
        }

        private static void Build(MenuPage page, ModWorldObject o)
        {
            if (!o.IsValid) return;
            var player = page.Player;
            var window = page.Window;
            if (o.IsVehicle)
            {
                BuildVehicle(page, o);
                return;
            }
            Linking.Row(page, o);   // first, for a standing button and a loose one
            if (o.IsStanding)
            {
                BuildStanding(page, o);
                return;
            }
            if (o.IsPlain)
            {
                BuildShape(page, o);
                return;
            }
            if (o.IsScenery)
            {
                BuildScenery(page, o);
                return;
            }
            if (!o.InHomeArea) page.AddNote(TooFar);
            ColourRow(page, o);
            TuneRows(page, o);
            // Too far away it can only be let loose, not fixed.
            bool stuck = !o.InHomeArea && !o.IsFixed;
            page.AddToggle("Physics", () => o.IsValid && !o.IsFixed, loose =>
            {
                bool done;
                using (Overlay.Step(player, Overlay.NameOf(o) + (loose ? " let loose" : " fixed")))
                    done = loose ? Overlay.Loosen(o) : Overlay.Fix(o);
                if (!loose && !done && o.IsValid)
                {
                    var t = o.GameObject.transform;
                    if (!Overlay.CanPutAt(o, t.position, t.rotation))
                        ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, BuildMode.SpotLine, new ModNotifyOptions { Seconds = 5f });
                }
                window.Refresh();
            }, stuck);
            page.AddNote(o.IsFixed ? FixedNote : o.IsSpawned ? NewLooseNote : LooseNote);
            // Always there, greyed when there's nothing to undo: if it went away, the cursor would land on Delete.
            var original = page.AddButton("Original look", () =>
            {
                using (Overlay.Step(player, Overlay.NameOf(o) + " original look")) Overlay.ResetLook(o);
                window.Refresh();
            });
            original.Enabled = Overlay.LookOf(o).Any;
            NameRow(page, o);
            ScriptRows.Row(page, o);
            DeleteRow(page, o);
        }

        // Both go straight in: the window closes first.
        private static void TuneRows(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            FineTune.Rows(page, o, turn =>
            {
                if (!o.IsValid || !KeepTyped(player)) return;
                window.Close();
                FineTune.Ask(player, o, turn);
            });
        }

        // A tree has no physics and no colour: it can go back to its own place, or go.
        private static void BuildScenery(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            var back = page.AddButton("Put it back", () =>
            {
                bool done;
                using (Overlay.Step(player, Overlay.NameOf(o) + " put back")) done = Overlay.Loosen(o);
                if (!done)
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, BuildMode.BlockedLine, new ModNotifyOptions { Seconds = 5f });
                window.Refresh();
            });
            back.Enabled = o.IsFixed;
            ColourRow(page, o);
            TuneRows(page, o);
            NameRow(page, o);
            ScriptRows.Row(page, o);
            DeleteRow(page, o).Enabled = o.IsReady;
        }

        // A standing thing has no physics, keeps its colours and is moved by picking it up.
        private static void BuildStanding(MenuPage page, ModWorldObject o)
        {
            ColourRow(page, o);
            TuneRows(page, o);
            if (Catalogue.Find(o.Origin.PrefabId) is CatalogueItem item && MenuWords.About(item) is string about) page.AddNote(about);
            NameRow(page, o);
            ScriptRows.Row(page, o);
            DeleteRow(page, o);
        }

        // A vehicle: its colour, its parking spot and itself. With someone in it, nothing can be done.
        private static void BuildVehicle(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            bool inUse = o.IsInUse;
            string id = Overlay.IdFor(o);
            if (inUse) page.AddNote(BuildMode.InUseLine);
            var colour = ColourRow(page, o);
            if (inUse) colour.Enabled = false;
            TuneRows(page, o);
            // Both always drawn, so a second quick press can't land on something else.
            bool away = !inUse && id != null && Overlay.ShownAway(id);
            var park = page.AddButton(VehicleText.ParkLabel, BuildMenu.TabIcon("park_here"), () =>
            {
                if (!o.IsValid) return;
                if (Overlay.ParkHere(o, player) is string why)
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                window.Refresh();
            });
            park.Enabled = away;
            var back = page.AddButton(VehicleText.BackLabel, BuildMenu.TabIcon("back_to_spot"), () =>
            {
                if (!o.IsValid || !KeepTyped(player)) return;
                string name = Overlay.NameOf(o);
                if (!Overlay.BackToSpot(id, out string why))
                {
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                    window.Refresh();
                    return;
                }
                window.Close();
                ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, VehicleText.BackDone(name));
            });
            back.Enabled = away;
            page.AddNote(VehicleText.LoadNote);
            NameRow(page, o);
            ScriptRows.Row(page, o);
            DeleteRow(page, o, BuildMenu.TabIcon("delete")).Enabled = !inUse;
        }

        // What's asked before a deck or anything built on the water goes.
        private const string WaterText = "Whoever stands on it falls in the water.";
        private const string RailText = "Without it, someone can fall in the water.";

        // A building part: a colour, itself, and everything that was built together with it. It has no physics, and no
        // look of its own to go back to.
        private static void BuildShape(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            if (Overlay.IsMarkerPiece(o))
            {
                NameRow(page, o);
                MarkerRows.Rows(page, o);
                TuneRows(page, o);
                ScriptRows.Row(page, o);
                DeleteRow(page, o);
                return;
            }
            ColourRow(page, o);
            if (Overlay.HasLight(o)) LightRows(page, o);
            TuneRows(page, o);
            if (Overlay.NameOf(o) == Overlay.ShapeName(BuildMode.SpawnKey)) page.AddNote(BuildMode.SpawnPutLine);
            NameRow(page, o);
            ScriptRows.Row(page, o);
            DeleteRow(page, o);
            // What goes on the water stays a group; anything else is whatever it's built together with.
            string kit = Overlay.KitName(o);
            if (kit == "house")
            {
                BuildingRows(page, o);
                return;
            }
            int parts = Overlay.GroupCount(o);
            if (parts <= 1) return;
            string title = Overlay.KitTitle(o);
            page.AddButton($"Delete {kit} ({parts} parts)", () => { if (KeepTyped(player)) DeleteQuestion.Ask(player, "the whole " + kit, () =>
            {
                if (!o.IsValid) return;
                string held = Overlay.GroupHeld(o, player);
                if (held != null)
                {
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, held);
                    return;
                }
                using (Overlay.Step(player, title + " deleted"))
                    if (!Overlay.DeleteGroup(o)) return;
                window.Close();
                ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, title + " deleted.");
            }, Overlay.UndoBringsBack(o, true) ? WaterText : WaterText + " " + DeleteQuestion.ForGood); });
        }

        private static void BuildingRows(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            var building = Overlay.BuildingOf(o);
            if (building == null || !BuildingRules.HasSection(building.Parts.Count, building.Count)) return;
            if (Windows.TryGetValue(player, out var shown))
                Overlay.LiveMembers(building, shown.Building = new List<ModWorldObject>());
            page.AddButton(BuildingRules.MoveLabel(building.Parts.Count), BuildMenu.TabIcon("tune_move"), () =>
            {
                if (!o.IsValid || !KeepTyped(player)) return;
                window.Close();
                BuildingHand.Ask(player, o);
            });
            string kind = Overlay.CopyKey(o);
            var colour = page.AddButton(BuildingRules.ColourLabel, BuildMenu.TabIcon(ColourWindow.SamePicture), () =>
            {
                if (!o.IsValid) return;
                var now = Overlay.BuildingOf(o);
                if ((ColourWindow.WhyNot(player, o) ?? Overlay.WhyNotColourBuilding(now, kind, player)) is string why)
                {
                    BuildMode.Say(player, why);
                    return;
                }
                if (!KeepTyped(player)) return;
                window.Close();
                ColourWindow.Open(player, o, () => Open(player, o), now);
            });
            colour.Enabled = kind != null && Overlay.ColourParts(o) > 0;
            page.AddButton(BuildingRules.DeleteLabel, BuildMenu.TabIcon("delete"), () => { if (KeepTyped(player)) AskDelete(player, window, o); });
        }

        internal static void AskDelete(ModPlayer player, ModWindow window, ModWorldObject o)
        {
            if (!o.IsValid) return;
            var building = Overlay.BuildingOf(o);
            if (Overlay.WhyNotDeleteBuilding(building, false) is string no)
            {
                BuildMode.Say(player, no);
                return;
            }
            // What of ours stands in a mission place can't come back; the game's own things always can.
            bool forGood = !Overlay.UndoBringsBack(building, true);
            DeleteQuestion.Ask(player, BuildingRules.DeleteLabel + "?",
                BuildingRules.DeleteText(building.Parts.Count, forGood ? DeleteQuestion.ForGood : null),
                BuildingRules.DeleteChoices(building.Things.Count), choice =>
                {
                    if (!o.IsValid) return;
                    var now = Overlay.BuildingOf(o);
                    // "Only the building" is the third answer; with no things in it the second one takes all there is.
                    bool furniture = choice == 1;
                    if (Overlay.WhyNotDeleteBuilding(now, furniture) is string why) BuildMode.Say(player, why);
                    else if (!Overlay.DeleteBuilding(now, furniture, player)) BuildMode.Say(player, BuildMode.CantLine);
                    else
                    {
                        window?.Close();
                        ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, "Building deleted.");
                    }
                });
        }

        // A ceiling lamp's own light: the colour in the colour window's third tab, and how bright.
        private static void LightRows(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            if (!(Overlay.ShownColour(o, Overlay.LightPart) is Color32 now)) return;
            page.AddButton(LightColourLabel, ColourWindow.Square(now), () =>
            {
                if (ColourWindow.WhyNot(player, o) is string why)
                {
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                    return;
                }
                if (!KeepTyped(player)) return;
                window.Close();
                ColourWindow.Open(player, o, () => Open(player, o), null, Overlay.LightPart);
            });
            page.AddSlider(BrightnessLabel, () => Overlay.BrightnessOf(o), value =>
            {
                if (!o.IsValid) return;
                Overlay.SetBrightness(o, value, player);
                window.Refresh();
            }, 0.1f, 0f, 2f);
        }

        // Not the first row: the cursor starts there. The Spawn point has none: there's one, and no part to find by name.
        private static void NameRow(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            if (o.IsPlain && Overlay.NameOf(o) == Overlay.ShapeName(BuildMode.SpawnKey)) return;
            window.Title = Overlay.TitleOf(o);   // also after an undo
            var row = page.AddInput("Name", () => Overlay.LabelOf(o) ?? "", text =>
            {
                if (!o.IsValid) return;
                Overlay.SetLabel(o, text, player);
                window.Refresh();
            }, new MenuInputOptions { MaxLength = Names.Most, Placeholder = "none", Validate = Names.WhyNot });
            row.Enabled = Overlay.CanName(o);
            if (!row.Enabled) row.Help = WhyNoName(o);
            string label = Overlay.LabelOf(o);
            int count = label == null ? 0 : Overlay.NamesNow().Count(label);
            if (count > 1) page.AddNote(count + " things have this name.");
        }

        /// <summary>Why a thing can't have a name, and so no tags either.</summary>
        internal static string WhyNoName(ModWorldObject o) =>
            o.IsScenery ? "Move it first." : Overlay.HasRecord(o) ? "Turn Physics off first."
                : "Move it or repaint it first.";

        private static MenuRow DeleteRow(MenuPage page, ModWorldObject o, ModIcon icon = null)
        {
            var player = page.Player;
            var window = page.Window;
            Action press = () => Delete(player, o, window.Close);
            Action kept = () => { if (KeepTyped(player)) press(); };
            return icon == null ? page.AddButton("Delete", kept) : page.AddButton("Delete", icon, kept);
        }

        // What's asked before it goes, or null.
        private static string Question(ModWorldObject o)
        {
            if (!o.IsPlain || o.IsVehicle || o.IsStanding) return null;
            string name = Overlay.NameOf(o);
            if (name == Overlay.ShapeName("deck") || name == Overlay.ShapeName("deck.pool")) return WaterText;
            return name == Overlay.ShapeName("rail") ? RailText : null;
        }

        /// <summary>
        /// The Delete row and the delete key, in one: asks what has to be asked, then deletes. <paramref name="done"/> runs
        /// once it's gone.
        /// </summary>
        internal static void Delete(ModPlayer player, ModWorldObject o, Action done)
        {
            if (!o.IsValid) return;
            Action delete = () =>
            {
                if (!o.IsValid) return;
                string name = Overlay.NameOf(o);
                bool isNew = o.IsSpawned;
                if (Overlay.HungHeld(o, player) is string held)
                {
                    BuildMode.Say(player, held);
                    return;
                }
                int on = Overlay.HungCount(o);
                if (!Overlay.Delete(o, player, name + " deleted")) return;
                done?.Invoke();
                string back = isNew ? "" : " Put it back under Settings.";
                ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.Feed, BuildingRules.Deleted(name, on) + back);
            };
            // Undo brings it back, so only what takes someone's floor away asks, or what undo can't put there again.
            string question = Question(o);
            string text = Overlay.UndoBringsBack(o) ? question : question == null ? DeleteQuestion.ForGood : question + " " + DeleteQuestion.ForGood;
            if (text == null) delete();
            else DeleteQuestion.Ask(player, Overlay.NameOf(o), delete, text);
        }

        // Opens the colour window, which leads back here. The square is the main colour it has now.
        private static MenuRow ColourRow(MenuPage page, ModWorldObject o)
        {
            var window = page.Window;
            var player = page.Player;
            if (!(Overlay.ShownColour(o, 1) is Color32 now))
            {
                var keeps = page.AddButton(ColourWindow.KeepsLine, ColourWindow.Square(new Color32(150, 150, 150, 255)), () => { });
                keeps.Enabled = false;
                return keeps;
            }
            return page.AddButton(ColourWindow.Title, ColourWindow.Square(now), () =>
            {
                if (ColourWindow.WhyNot(player, o) is string why)
                {
                    ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                    return;
                }
                if (!KeepTyped(player)) return;
                window.Close();
                ColourWindow.Open(player, o, () => Open(player, o));
            });
        }
    }
}
