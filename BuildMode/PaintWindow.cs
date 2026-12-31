// The paint window: the 24 colours, "More colours" and the second colour, one per player. A choice puts the paint in the
// brush and the bar and closes it; nothing is painted from here.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class PaintWindow
    {
        internal const string Title = "Paint", Rest = "Choose a paint. It goes in your brush and in your bar.";

        private sealed class State
        {
            internal ModWindow Window;
            internal BuildMode.Session Session;
            internal bool Second, CloseNext;   // Second: the next colour is the brush's second one
            internal List<MenuListItem> Cells;
            internal List<MenuChip> Chips;
        }

        private static readonly Dictionary<ModPlayer, State> Windows = new Dictionary<ModPlayer, State>();

        internal static bool IsOpen(ModPlayer p) => p != null && Windows.ContainsKey(p);
        internal static bool AnyOpen => Windows.Count > 0;

        internal static void Open(BuildMode.Session s)
        {
            if (IsOpen(s.Player)) return;
            var state = new State { Session = s };
            // Patterns and textures get a tab each, none of them tied to a kind of part.
            var tabs = new List<ModIconTab>
            {
                new ModIconTab("colours", "Colours", BuildMenu.TabIcon("colour_more"), page => Colours(page, state)),
            };
            var options = new ModWindowOptions
            {
                IconTabs = tabs,
                FocusLine = true,
                TabsText = MenuKeys.TabsText,
                TabCloses = true,
                Size = ModWindowSize.ExtraWide,
                Placement = ModWindowPlacement.Centered,
            };
            var window = ModUI.OpenWindow(Plugin.Instance, s.Player, Title, (IList<ModWindowTab>)null, w => Closed(s.Player), options);
            if (!window.Active)
            {
                Plugin.L.LogWarning("The paint window didn't open: " + window.Error);
                return;
            }
            state.Window = window;
            Windows[s.Player] = state;
        }

        internal static void Close(ModPlayer p)
        {
            if (p != null && Windows.TryGetValue(p, out var state)) state.Window.Close();
        }

        /// <summary>The world unloads.</summary>
        internal static void CloseAll()
        {
            foreach (var state in Windows.Values.ToList()) state.Window.Close();
        }

        internal static void Tick()
        {
            if (Windows.Count == 0) return;
            foreach (var pair in Windows.ToList())
            {
                if (!pair.Key.IsValid)
                {
                    pair.Value.Window.Close();
                    Windows.Remove(pair.Key);
                }
                else if (pair.Value.CloseNext) pair.Value.Window.Close();
            }
        }

        // The press that closed it mustn't paint or leave.
        private static void Closed(ModPlayer player)
        {
            Windows.Remove(player);
            BuildMode.Settle(player);
        }

        private static Paint Now(Brush brush) => brush.Tool == PaintTool.Brush ? brush.Now() : Paint.None;

        private static Color32 Shade(string id)
        {
            int rgb = id == null ? -1 : MapOverlay.Colours.Rgb(id);
            return rgb < 0 ? new Color32(255, 255, 255, 255) : new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        private static void Colours(MenuPage page, State state)
        {
            var brush = PaintMode.BrushOf(state.Session.Player);
            var now = Now(brush);

            bool build = !state.Session.PaintFromBuild;   // from building, Back leads there
            if (state.Chips == null)
            {
                state.Chips = new List<MenuChip>
                {
                    new MenuChip("one", "Colour 1"),
                    new MenuChip("two", "Colour 2"),
                    new MenuChip("more", "More colours") { SubPage = wheel => Wheel(wheel, state) },
                };
                if (build) state.Chips.Add(new MenuChip("build", "Build Mode"));
            }
            foreach (var chip in state.Chips)
                switch (chip.Id)
                {
                    case "one":
                        chip.Icon = ColourWindow.Square(Shade(now.Colour));
                        chip.On = !state.Second;
                        break;
                    case "two":
                        chip.Icon = now.Colour2 == null ? null : ColourWindow.Square(Shade(now.Colour2));
                        chip.On = state.Second;
                        chip.Enabled = now.Colour != null;
                        break;
                    case "more": chip.Icon = BuildMenu.TabIcon("colour_more"); break;
                    case "build": chip.Icon = BuildMenu.TabIcon("build"); break;
                }
            page.AddChips("paint-top", "Colours", state.Chips, chip => Chip(state, chip));

            if (state.Cells == null)
                state.Cells = PaintRules.Colours.Select(c => new MenuListItem(c.Name) { Key = c.Id, Tag = c.Id }).ToList();
            foreach (var cell in state.Cells)
            {
                cell.Selected = (state.Second ? now.Colour2 : now.Colour) == (string)cell.Tag;
                cell.Help = state.Second ? "As the second colour" : null;
            }
            page.AddIconGrid((IList<MenuListItem>)state.Cells, cell => Pick(state, (string)cell.Tag), new MenuIconGridOptions
            {
                Columns = 8,   // the toolkit cuts it to what the view allows
                CellSize = 150f,
                FitLines = 4,
                PickText = "Choose",
                OptionsText = "Pin",
                RestText = Rest,
                OnOptions = cell => Pin(state, (string)cell.Tag),
                Icon = cell => PaintHud.Picture(Paint.Plain((string)cell.Tag), Pinned(brush, (string)cell.Tag)),
            });
        }

        private static void Chip(State state, MenuChip chip)
        {
            switch (chip.Id)
            {
                case "one":
                    state.Second = false;
                    state.Window.Refresh();
                    break;
                case "two":
                    state.Second = true;
                    state.Window.Refresh();
                    break;
                case "build":
                    state.Window.Close();
                    PaintMode.ToBuilding(state.Session);
                    break;
            }
        }

        private static bool Pinned(Brush brush, string id)
        {
            int at = brush.Bar.IndexOf(Paint.Plain(id));
            return at >= 0 && brush.Bar.Pinned[at];
        }

        // The colour into the brush and the bar. A plain first colour takes the second one off.
        private static void Take(State state, string id)
        {
            var player = state.Session.Player;
            int index = PaintMode.IndexOf(player);
            var brush = PaintMode.BrushOf(player);
            brush.Took(state.Second ? Now(brush).WithColour2(id) : Paint.Plain(id));
            ColourWindow.Used(index, id);
            PaintMode.Save(index);
        }

        private static void Pick(State state, string id)
        {
            Take(state, id);
            state.Window.Close();
        }

        // Into the bar without choosing it, then pinned or unpinned. The window stays.
        private static void Pin(State state, string id)
        {
            var player = state.Session.Player;
            var brush = PaintMode.BrushOf(player);
            string no = brush.PinPaint(Paint.Plain(id));
            if (no != null) BuildMode.Say(player, no);
            else
            {
                PaintMode.Save(PaintMode.IndexOf(player));
                state.Window.RedrawCells();
            }
        }

        private static void Wheel(MenuPage page, State state)
        {
            var now = Now(PaintMode.BrushOf(state.Session.Player));
            page.AddHeader(state.Second ? "Colour 2" : "Colour 1");
            page.AddColorWheel("wheel", Shade(state.Second ? now.Colour2 : now.Colour), colour => { }, colour =>
            {
                Take(state, ColourText.Hex(colour.r, colour.g, colour.b));
                state.CloseNext = true;   // the wheel still goes back a page after this
            }, () => { });
        }
    }
}
