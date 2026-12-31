// s:paint, part 3: the bar, the pins and the paint window; part 4: every way out of Paint Mode. Pinned paints stand together at the left: pinning moves a cell to
// the end of that group, unpinning to the first place after it, and nothing else moves one.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The ten start colours, nothing pinned or used.</summary>
        private static void PtFreshBar(ModPlayer p)
        {
            var bar = PaintMode.BrushOf(p).Bar;
            for (int i = 0; i < PaintBar.Size; i++)
            {
                bar.Paints[i] = MapOverlay.Paint.Plain(PaintBar.Start[i]);
                bar.Pinned[i] = false;
                bar.Used[i] = 0;
            }
            PaintMode.Save(PaintMode.IndexOf(p));
        }

        private static string PtBar(ModPlayer p) => PaintMode.BrushOf(p).Bar.Text;
        private static int PtPins(ModPlayer p) => PaintMode.BrushOf(p).Bar.Pinned.Count(x => x);
        private static string PtColourId(string name) => PaintRules.Colours.First(c => c.Name == name).Id;
        private static string PtCellColour(ModPlayer p, int cell) => PaintMode.BrushOf(p).Bar.Paints[cell].Colour;

        private static bool PtPinnedLeft(PaintBar bar) => Enumerable.Range(0, PaintBar.Size).All(i => bar.Pinned[i] == (i < bar.Pinned.Count(x => x)));

        private static int PtAtOf(ModPlayer p, string colour) => PaintMode.BrushOf(p).Bar.IndexOf(MapOverlay.Paint.Plain(colour));

        // The bar's text as it should be after the pin button on this cell.
        private static string PtAfterPin(PaintBar bar, int cell)
        {
            var cells = Enumerable.Range(0, PaintBar.Size).Select(i => (bar.Paints[i].Text, Pinned: bar.Pinned[i])).ToList();
            var moved = cells[cell];
            cells.RemoveAt(cell);
            cells.Insert(cells.Count(c => c.Pinned), (moved.Text, !moved.Pinned));
            return string.Join(",", cells.Select(c => (c.Pinned ? "*" : "") + c.Text).ToArray());
        }

        /// <summary>The pin button on a cell: the bar as it should be, and the brush on the same paint.</summary>
        private IEnumerator PtPinCell(ModPlayer p, int cell, List<string> wrong)
        {
            yield return PtCell(p, 1 + cell);
            var brush = PaintMode.BrushOf(p);
            var paint = brush.Bar.Paints[brush.Cell];
            string want = PtAfterPin(brush.Bar, cell);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(0.2f);
            if (PtBar(p) != want || brush.Cell < 0 || !brush.Bar.Paints[brush.Cell].Equals(paint))
                wrong.Add($"cell {cell}: {PtBar(p)} for {want}, brush {brush.Cell}");
        }

        // The bar as the config file on disk has it, read afresh.
        private static string PtBarOnDisk(int player)
        {
            var file = new ConfigFile(BuildModeMod.Plugin.Instance.Config.ConfigFilePath, false) { SaveOnConfigSet = false };
            return PaintBar.From(file.Bind("Build menu", "Player " + (player + 1) + " paints", "").Value).Text;
        }

        private IEnumerator PtOpenWindow(ModPlayer p, Outcome result)
        {
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            result.Ok = PaintWindow.IsOpen(p) && KitProbe.Window(p)?.Title == PaintWindow.Title;
            if (!result.Ok) Check("paint 3: Tab opens the paint window", false, KitProbe.Window(p)?.Title ?? "no window");
        }

        /// <summary>A colour chosen in the window: the window opened by its button, the choice made by a call.</summary>
        private IEnumerator PtChoose(ModPlayer p, string name)
        {
            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (!open.Ok) yield break;
            if (!KitProbe.Press(p, name)) Check($"paint 3: the window has '{name}'", false);
            yield return Wait(0.8f);
        }

        /// <summary>F on a colour in the window, which stays; closed again by B.</summary>
        private IEnumerator PtWindowPin(ModPlayer p, string name)
        {
            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (!open.Ok) yield break;
            if (!KitProbe.Focus(p, name)) Check($"paint 3: the window has '{name}'", false);
            yield return Wait(0.3f);
            KitProbe.FeedKeys("", KeyCode.F);
            yield return Wait(0.6f);
        }

        private IEnumerator PtCloseWindow(ModPlayer p)
        {
            KitProbe.Window(p)?.Close();
            yield return Wait(0.6f);
        }

        private IEnumerator PaintBarPart(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 3", ready, false);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: part 3 starts from a bar put back to the start colours in memory");
            Info("[paint] bypass: in the window a colour is chosen by name (KitProbe.Press) and a chip by a call of its button, and the focus is put on a colour by name before F");
            yield return Guard("paint 3: cells stay and the oldest goes", PtOldest(p), 180f);
            yield return Guard("paint 3: pins", PtPinning(p), 180f);
            yield return Guard("paint 3: the window", PtWindowUse(p), 150f);
            yield return Guard("paint 3: a choosing click never paints", PtChoosing(p), 180f);
            yield return Guard("paint 3: saved", PtBarSaved(p), 30f);
        }

        private IEnumerator PtOldest(ModPlayer p)
        {
            PtFreshBar(p);
            var brush = PaintMode.BrushOf(p);
            string start = PtBar(p);
            yield return PtWall(p, "pt-s1", 1);
            yield return PtStep(p, 0);
            // Each cell used once, in an order that isn't the bar's.
            var order = new[] { 3, 0, 7, 1, 9, 4, 2, 8, 5, 6 };
            int painted = 0;
            foreach (int cell in order)
            {
                yield return PtCell(p, 1 + cell);
                yield return PtClick(p);
                if (PtFront("pt-s1") == PaintBar.Start[cell]) painted++;
            }
            Check("paint 3: ten cells painted with, and every cell stays where it was", painted == 10 && PtBar(p) == start,
                $"{painted} of 10 painted; {PtBar(p)}");

            yield return PtChoose(p, "Dark red");
            Check("paint 3: a new paint takes the cell unused for longest", PtCellColour(p, 3) == PtColourId("Dark red") && brush.Cell == 3, $"cell {brush.Cell}; {PtBar(p)}");
            yield return PtChoose(p, "Rust");
            Check("paint 3: the next one takes the next oldest", PtCellColour(p, 0) == PtColourId("Rust") && brush.Cell == 0, $"cell {brush.Cell}; {PtBar(p)}");
            var wrong = new List<string>();
            yield return PtPinCell(p, 7, wrong);
            Check("paint 3: pinning a cell in the middle moves it to the left, the others keep their order", wrong.Count == 0 && PtAtOf(p, PaintBar.Start[7]) == 0,
                wrong.Count == 0 ? PtBar(p) : wrong[0]);
            int next = PtAtOf(p, PaintBar.Start[1]);   // used longest ago now, the pinned one aside
            yield return PtChoose(p, "Mustard");
            Check("paint 3: a pinned paint is passed over", PtAtOf(p, PaintBar.Start[7]) == 0 && brush.Bar.Pinned[0]
                && next > 0 && PtCellColour(p, next) == PtColourId("Mustard"), $"cell {next}; {PtBar(p)}");
            string had = PtBar(p);
            yield return PtChoose(p, "Rust");
            Check("paint 3: a paint already in the bar stays in its cell and the brush goes to it", PtBar(p) == had && brush.Cell == PtAtOf(p, PtColourId("Rust")), $"cell {brush.Cell}; {PtBar(p)}");
        }

        private IEnumerator PtPinning(ModPlayer p)
        {
            PtFreshBar(p);
            var brush = PaintMode.BrushOf(p);
            var wrong = new List<string>();
            yield return PtPinCell(p, 5, wrong);
            Check("paint 3: the pin button pins the brush's paint at the left, the brush going with it",
                wrong.Count == 0 && brush.Bar.Pinned[0] && PtAtOf(p, PaintBar.Start[5]) == 0, wrong.Count == 0 ? PtBar(p) : wrong[0]);
            yield return PtPinCell(p, 8, wrong);
            yield return PtPinCell(p, 3, wrong);
            Check("paint 3: the next pins go to the end of the pinned group", wrong.Count == 0 && PtPins(p) == 3 && PtPinnedLeft(brush.Bar)
                && PtAtOf(p, PaintBar.Start[8]) == 1 && PtAtOf(p, PaintBar.Start[1]) == 2,
                wrong.Count == 0 ? PtBar(p) : wrong[0]);
            yield return PtPinCell(p, 0, wrong);
            Check("paint 3: unpinning moves the paint to the first place after the pinned ones", wrong.Count == 0 && PtPins(p) == 2
                && PtPinnedLeft(brush.Bar) && PtAtOf(p, PaintBar.Start[5]) == 2, wrong.Count == 0 ? PtBar(p) : wrong[0]);

            for (int cell = PtPins(p); cell < PaintBar.MostPins; cell++) yield return PtPinCell(p, cell, wrong);
            Check("paint 3: eight paints are pinned", wrong.Count == 0 && PtPins(p) == PaintBar.MostPins && PtPinnedLeft(brush.Bar),
                wrong.Count == 0 ? PtBar(p) : wrong[0]);
            AgainForgetSaid();
            string had = PtBar(p);
            yield return PtCell(p, 1 + 8);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(0.3f);
            Check("paint 3: a ninth pin is refused with its line", PtBar(p) == had && AgainSaid(p, PaintBar.PinsFull),
                $"said {AgainSaid(p, PaintBar.PinsFull)}; {PtBar(p)}");
            AgainForgetSaid();
            yield return PtWindowPin(p, "Berry");
            Check("paint 3: F on a new colour with eight pinned says the line and leaves the bar as it was", PtBar(p) == had && AgainSaid(p, PaintBar.PinsFull),
                $"said {AgainSaid(p, PaintBar.PinsFull)}; {PtBar(p)}");
            yield return PtCloseWindow(p);

            while (PtPins(p) > 0)
            {
                int was = PtPins(p);
                yield return PtPinCell(p, 0, wrong);
                if (PtPins(p) >= was) break;
            }
            Check("paint 3: all unpinned again, each to its place", wrong.Count == 0 && PtPins(p) == 0, wrong.Count == 0 ? PtBar(p) : wrong[0]);

            PtFreshBar(p);
            yield return PtCell(p, 1);   // cell 0: none has been used, so it's the first in line
            var with = brush.Bar.Paints[0];
            yield return PtWindowPin(p, "Teal");
            int teal = PtAtOf(p, PtColourId("Teal"));
            Check("paint 3: F pins a new colour at the left, the window stays, and the brush's paint is not taken",
                PaintWindow.IsOpen(p) && teal == 0 && brush.Bar.Pinned[0] && brush.Cell >= 0 && brush.Bar.Paints[brush.Cell].Equals(with)
                && PtAtOf(p, PaintBar.Start[1]) < 0, $"window {PaintWindow.IsOpen(p)}, teal in {teal}, brush {brush.Cell}; {PtBar(p)}");
            KitProbe.FeedKeys("", KeyCode.F);
            yield return Wait(0.6f);
            teal = PtAtOf(p, PtColourId("Teal"));
            Check("paint 3: F again unpins it", teal >= 0 && PtPins(p) == 0, PtBar(p));
            yield return PtCloseWindow(p);
        }

        private IEnumerator PtWindowUse(ModPlayer p)
        {
            var brush = PaintMode.BrushOf(p);
            var bytes = RundBytes();
            yield return PtChoose(p, "Dark blue");
            Check("paint 3: a choice goes to the brush and the bar and closes the window",
                !PaintWindow.IsOpen(p) && KitProbe.Window(p) == null && brush.Tool == PaintTool.Brush && brush.Now().Colour == PtColourId("Dark blue"),
                $"window {KitProbe.Window(p)?.Title ?? "gone"}, brush {brush.Now()?.Text ?? "-"}");

            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (open.Ok)
            {
                bool two = PressChip("two");
                yield return Wait(0.5f);
                bool pink = KitProbe.Press(p, "Pink");
                yield return Wait(0.8f);
                Check("paint 3: 'Colour 2' and then a colour make a paint with two", two && pink && !PaintWindow.IsOpen(p)
                    && brush.Now().Colour == PtColourId("Dark blue") && brush.Now().Colour2 == PtColourId("Pink"), brush.Now().Text);
            }

            yield return PtOpenWindow(p, open);
            if (!open.Ok) yield break;
            bool more = PressChip("more");
            yield return Wait(0.8f);
            Info("[paint] bypass: the colour wheel is turned by KitProbe.Wheel, and accepted with the pad's A fed to the window");
            for (float until = Time.unscaledTime + 0.6f; Time.unscaledTime < until;)
            {
                KitProbe.Wheel(p, new Vector2(0.6f, 0.5f), 0f);
                yield return null;
            }
            yield return Wait(0.3f);
            var wheel = KitProbe.WheelColor(p);
            KitProbe.FeedPad(p, "A");
            yield return Wait(1f);
            string want = wheel is Color32 c ? ColourText.Hex(c.r, c.g, c.b) : null;
            Check("paint 3: 'More colours' puts the wheel's colour in the bar and the brush, and the window closes",
                more && want != null && brush.Tool == PaintTool.Brush && brush.Now().Colour == MapOverlay.Paint.Plain(want).Colour
                && brush.Bar.IndexOf(brush.Now()) >= 0 && KitProbe.Window(p) == null && !PaintWindow.IsOpen(p),
                $"pressed {more}, wheel {want ?? "-"}, brush {brush.Now()?.Text ?? "-"}, window {KitProbe.Window(p)?.Title ?? "gone"}");
            Check("paint 3: nothing in the file changed by all the choosing", RundBytes().SequenceEqual(bytes));
        }

        private static IEnumerator PtHeldThrough(ModPlayer p, Action choose, float seconds)
        {
            yield return Frames(3);
            for (int i = 0; i < 3; i++) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            choose();
            float t0 = Time.realtimeSinceStartup;
            do
            {
                KitProbe.FlyPress(p, ModFlyButton.Use);
                yield return null;
            }
            while (Time.realtimeSinceStartup - t0 < seconds);
            yield return Frames(4);
        }

        // The click that chose stays held for a while after: nothing is painted until a new one.
        private IEnumerator PtChoosing(ModPlayer p)
        {
            PtFreshBar(p);
            var brush = PaintMode.BrushOf(p);
            var ready = new Outcome();
            Info("[paint] bypass: the chip and the window's colour are chosen by a call, with Use fed as held right after");

            // The chip.
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-n2", 1);
            var bytes = RundBytes();
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            // Already down when the choice is made, as the click that chose is: a press made after it is a new one and paints.
            bool chip = false;
            yield return PtHeldThrough(p, () => chip = PressChip("paint"), 1.5f);
            yield return Wait(0.6f);
            Check("paint 3: the click on the Paint chip, still held, paints nothing", chip && PtPainting(p) && RundBytes().SequenceEqual(bytes),
                $"pressed {chip}, painting {PtPainting(p)}, {PtSides("pt-n2")}");
            yield return PtCell(p, 1);
            yield return PtStep(p, 0);
            yield return PtClick(p);
            Check("paint 3: the next click does paint", PtFront("pt-n2") == PaintBar.Start[0], PtSides("pt-n2"));

            // The window.
            yield return PtWall(p, "pt-n3", 1);
            bytes = RundBytes();
            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (open.Ok)
            {
                yield return PtHeldThrough(p, () => KitProbe.Press(p, "Green"), 1.5f);
                yield return Wait(0.6f);
                Check("paint 3: the click in the window, still held, paints nothing", !PaintWindow.IsOpen(p) && RundBytes().SequenceEqual(bytes), PtSides("pt-n3"));
            }

            // The dropper: the wall's own yellow isn't in the bar.
            yield return PtWall(p, "pt-n4", 1);
            yield return PtCell(p, 0);
            yield return Wait(0.6f);
            bytes = RundBytes();
            string bar = PtBar(p);
            int oldest = Enumerable.Range(0, PaintBar.Size).Where(i => !brush.Bar.Pinned[i]).OrderBy(i => brush.Bar.Used[i]).First();
            // The colour as the wall shows it, which isn't the bar's own yellow.
            string shown = Overlay.ShownPaint(RundLive("pt-n4"), 1).Colour;
            yield return PressHold(p, ModFlyButton.Use, 1.5f);
            yield return Wait(0.6f);
            bool caught = brush.Tool == PaintTool.Brush && brush.Cell == oldest && brush.Bar.Paints[oldest].Colour == MapOverlay.Paint.Plain(shown).Colour;
            Check("paint 3: the dropper's catch lands in the bar, in the cell unused for longest", caught && PtBar(p) != bar,
                $"brush {brush.At}, expected cell {oldest}; {PtBar(p)}");
            Check("paint 3: and its click, held, paints nothing", RundBytes().SequenceEqual(bytes), PtSides("pt-n4"));
            yield return PtWall(p, "pt-s4", 1);
            yield return PtClick(p);
            Check("paint 3: the next click paints the caught colour", PtFront("pt-s4") == brush.Now().Colour, $"{PtSides("pt-s4")} for {brush.Now().Text}");
        }

        private IEnumerator PtBarSaved(ModPlayer p)
        {
            var brush = PaintMode.BrushOf(p);
            var wrong = new List<string>();
            yield return PtPinCell(p, 4, wrong);
            yield return Wait(0.5f);
            string disk = PtBarOnDisk(PaintMode.IndexOf(p));
            Check("paint 3: the bar and its pin are in the config file", wrong.Count == 0 && PtPins(p) == 1 && disk == PtBar(p), $"file {disk}; bar {PtBar(p)}");
        }

        // ------------------------------------------------------------------ part 4: clean exits

        private const string PtPutDown = "Put it down first.";

        private static int PtCanvases() => Resources.FindObjectsOfTypeAll<Transform>().Count(t => t && t.name == "BuildMode paint");

        /// <summary>How many things anyone's outline is round, a player who has left counted too.</summary>
        private static int PtOutlinedAll()
        {
            var world = (IDictionary)typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.InteractOutline")
                .GetField("World", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            int count = 0;
            foreach (var shown in world.Values)
                count += ((ICollection)shown.GetType().GetField("Objects", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(shown)).Count;
            return count;
        }

        private static string PtLeft(PaintMode.State st, ModPlayer p) =>
            $"{st.Shown.Count} previewed, outline {st.Outline?.Count ?? 0}, {PtOutlinedAll()} outlined, {PtCanvases()} canvas objects, window {(PaintWindow.AnyOpen ? "open" : "gone")}"
            + (p == null ? "" : $", flying {Flying(p)}, from build {PtSession(p)?.PaintFromBuild}");

        /// <summary>Red in the brush and the view on the front of a wall that's yellow: previewed, outlined, not painted.</summary>
        private IEnumerator PtPreview(ModPlayer p, string what, Outcome result)
        {
            yield return PtEnter(p, result);
            if (!result.Ok) yield break;
            PtFreshBar(p);
            yield return PtCell(p, 1);
            yield return PtWall(p, "pt-s1", 1);
            yield return PtStep(p, 0);
            var seen = new List<Color32?>();
            yield return PtReadBeside(p, seen);
            var st = PtSession(p).Paint;
            result.Ok = st.Shown.Count > 0 && st.Outline?.Count > 0 && PtCanvases() == 1 && PtReddish(seen[0]) && PtFront("pt-s1") == "yellow";
            Check($"paint 4, {what}: before it, a preview, an outline and the canvas are there and nothing is painted", result.Ok,
                $"{PtLeft(st, p)}, drawn {PtRgb(seen[0])}, record {PtFront("pt-s1")}");
        }

        private void PtGone(ModPlayer p, string what, PaintMode.State st, byte[] bytes)
        {
            Check($"paint 4, {what}: no preview, outline or canvas is left", (p == null || !PtPainting(p)) && st.Shown.Count == 0 && st.Outline == null
                && PtOutlinedAll() == 0 && PtCanvases() == 0 && !PaintWindow.AnyOpen, PtLeft(st, p));
            Check($"paint 4, {what}: nothing was painted or saved", RundBytes().SequenceEqual(bytes) && _ptSaves == 0,
                $"file {(RundBytes().SequenceEqual(bytes) ? "same" : "changed")}, {_ptSaves} saves");
        }

        private IEnumerator PtMenu(ModPlayer p, string entry, Outcome result)
        {
            ModMenu.Open(p);
            yield return Wait(0.8f);
            result.Ok = KitProbe.OpenEntry(p, entry);
            yield return Wait(1.5f);
            ModMenu.Close(p);
            yield return Wait(0.3f);
        }

        /// <summary>Build Mode by its menu entry, the wall drawn in its own colour, Back, and a few steps on foot.</summary>
        private IEnumerator PtWorks(ModPlayer p, string what)
        {
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
            var menu = new Outcome();
            yield return PtMenu(p, "Build mode", menu);
            bool building = menu.Ok && Flying(p) && !PtPainting(p);
            var seen = new List<Color32?>();
            if (building)
            {
                yield return PtWall(p, "pt-s1", 1);
                yield return PtReadBeside(p, seen);
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            Check($"paint 4, {what}: Build Mode starts again, the wall is its own colour, Back leaves",
                building && !PtReddish(seen[0]) && !Flying(p) && !BuildMode.Idle(p),
                $"building {building}, drawn {(seen.Count > 0 ? PtRgb(seen[0]) : "not read")}, flying {Flying(p)}, {RundWhy(p)}");
            var character = LocalPc().GetPlayerTransform();
            yield return Wait(1f);
            var from = character.position;
            yield return WalkTowards(from + Vector3.back * 3f, 3f);
            Check($"paint 4, {what}: the character walks", Vector3.Distance(character.position, from) > 0.7f, $"{Vector3.Distance(character.position, from):F2} m");
        }

        private IEnumerator PaintExits(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 4", ready, false);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: in part 4 the menus are opened and their entries chosen by a call, the walk is a fed stick axis");
            yield return Guard("paint 4: Back", PtExitBack(p), 180f);
            yield return Guard("paint 4: death", PtExitDeath(p), 180f);
            yield return Guard("paint 4: pause", PtExitPause(p), 180f);
            yield return Guard("paint 4: the mod menu", PtExitMenu(p), 120f);
            yield return Guard("paint 4: the menu switches modes", PtSwitching(p), 180f);
            yield return Guard("paint 4: a second player leaves", PtExitPlayer(p), 300f);
            yield return Guard("paint 4: leaving the world and loading it", PtExitWorld(), 480f);
        }

        private IEnumerator PtExitBack(ModPlayer p)
        {
            // Part 3 ends in a Paint Mode entered by the chip, whose Back leads to building: this is the menu entry's Back.
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
            var ready = new Outcome();
            yield return PtPreview(p, "Back", ready);
            if (!ready.Ok) yield break;
            var st = PtSession(p).Paint;
            var bytes = RundBytes();
            _ptSaves = 0;
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            PtGone(p, "Back", st, bytes);
            yield return PtWorks(p, "after Back");
            yield return PtBackFromChip(p);
        }

        // Entered from building by the Paint chip, Back leads there again, where building outlines what it points at.
        private IEnumerator PtBackFromChip(ModPlayer p)
        {
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-s1", 1);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            bool chip = PressChip("paint");
            yield return Wait(1.5f);
            var st = PtSession(p)?.Paint;
            if (!chip || !PtPainting(p)) { Check("paint 4, Back from the chip: Paint Mode starts", false, $"pressed {chip}, {RundWhy(p)}"); yield break; }
            yield return PtCell(p, 1);
            yield return Wait(0.6f);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            int outlined = RundOutlined(p);
            var pointed = PtSession(p)?.Pointed;
            Check("paint 4, Back from the chip: building again, only building's own outline",
                Flying(p) && !PtPainting(p) && st.Shown.Count == 0 && st.Outline == null && PtCanvases() == 0
                && (outlined == 0 || outlined == 1 && pointed != null && pointed == RundLive("pt-s1")),
                $"{PtLeft(st, p)}, {outlined} outlined for this player, pointed {Named(pointed)}");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator PtExitDeath(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtPreview(p, "death", ready);
            if (!ready.Ok) yield break;
            var st = PtSession(p).Paint;
            var bytes = RundBytes();
            _ptSaves = 0;
            Info("[paint] bypass: the character is killed by a call");
            var pc = LocalPc();
            var old = pc.GetPlayerCharacter();
            int ends = BuildMode.Ends;
            old.Kill();
            var ended = new Outcome();
            yield return Until(() => BuildMode.Ends != ends, 5f, ended);
            Check("paint 4, death: Paint Mode ends with the character", ended.Ok, $"{BuildMode.LastEnd}");
            var back = new Outcome();
            Func<bool> alive = () => pc.GetPlayerCharacter() && pc.GetPlayerCharacter() != old && p.IsDead != true;
            yield return Until(alive, 15f, back);
            if (!back.Ok)
            {
                pc.ClientRequestRespawn();
                yield return Until(alive, 20f, back);
            }
            Check("paint 4, death: the character respawns", back.Ok);
            yield return Wait(3f);
            PtGone(p, "death", st, bytes);
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => RundLive("pt-s1") != null, 40f, "the house after the death");
            yield return PtWorks(p, "after death");
        }

        // Use held right through: the click's own wall is painted, and nothing after the pause.
        private IEnumerator PtExitPause(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtPreview(p, "pause", ready);
            if (!ready.Ok) yield break;
            var menu = UnitySingleton<UIPauseMenuCanvas>.Instance;
            var toggle = AccessTools.Method(typeof(UIPauseMenuCanvas), "TogglePauseMenu", new[] { typeof(PlayerController) });
            if (menu == null || toggle == null) { Check("paint 4, pause: the game has a pause menu that can be closed", false); yield break; }
            Info("[paint] bypass: the pause menu is shown and closed by a call");
            var st = PtSession(p).Paint;
            int steps = Overlay.UndoCount(p);
            IEnumerator Held(float seconds)
            {
                for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
                {
                    if (BuildMode.CameraOf(p) != null) KitProbe.FlyPress(p, ModFlyButton.Use);
                    yield return null;
                }
            }
            yield return Frames(3);
            yield return Held(1f);
            menu.ShowPauseMenu(LocalPc());
            yield return Held(1.5f);
            var bytes = RundBytes();
            _ptSaves = 0;
            var root = st.Hud?.Root;
            Check("paint 4, pause: the stroke ends as one step, with no preview, outline or shown canvas",
                PtFront("pt-s1") == PtRed && Overlay.UndoCount(p) == steps + 1 && st.Stroke == null && st.Shown.Count == 0 && st.Outline == null
                && PtOutlinedAll() == 0 && !(root && root.activeInHierarchy),
                $"{PtSides("pt-s1")}, {Overlay.UndoCount(p)} steps after {steps}, canvas {(root && root.activeInHierarchy ? "shown" : "hidden or gone")}, {PtLeft(st, p)}");
            toggle.Invoke(menu, new object[] { LocalPc() });
            yield return Held(1f);
            var camera = BuildMode.CameraOf(p);
            var next = RundLive("pt-s2");
            if (camera != null && next != null)
            {
                var d = camera.Aim.direction;
                var want = Box(next.GameObject).center - camera.Aim.origin;
                KitProbe.FlyPress(p, ModFlyButton.Use);
                KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(d), Yaw(want)) / 5f, -(Pitch(want) - Pitch(d)) / 5f));
                yield return Held(1f);
            }
            Check("paint 4, pause: still painting after it, and the held Use paints nothing more", PtPainting(p) && RundBytes().SequenceEqual(bytes)
                && _ptSaves == 0 && st.Aimed == next, $"painting {PtPainting(p)}, aimed {Named(st.Aimed)}, {PtSides("pt-s1", "pt-s2")}, {_ptSaves} saves");
            yield return Frames(6);

            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (open.Ok)
            {
                menu.ShowPauseMenu(LocalPc());
                yield return Wait(1.5f);
                Check("paint 4, pause: the paint window closes under it", !PaintWindow.IsOpen(p) && KitProbe.Window(p) == null && RundBytes().SequenceEqual(bytes),
                    KitProbe.Window(p)?.Title ?? "gone");
                toggle.Invoke(menu, new object[] { LocalPc() });
                yield return Wait(1.5f);
            }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            PtGone(p, "Back after the pause", st, bytes);
            // The painted wall goes back to yellow for what follows.
            Overlay.Undo(p, BuildMode.Idle);
            yield return Wait(1f);
            yield return PtWorks(p, "after the pause");
        }

        private IEnumerator PtExitMenu(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtPreview(p, "the mod menu", ready);
            if (!ready.Ok) yield break;
            var st = PtSession(p).Paint;
            var bytes = RundBytes();
            _ptSaves = 0;
            ModMenu.Open(p);
            yield return Wait(1f);
            Info($"[paint] under the mod menu: {PtLeft(st, p)}");
            yield return PressHold(p, ModFlyButton.Use, 0.5f);
            Check("paint 4, the mod menu: a press under it paints nothing", ModMenu.IsOpen(p) && RundBytes().SequenceEqual(bytes) && _ptSaves == 0,
                $"open {ModMenu.IsOpen(p)}, {PtSides("pt-s1")}");
            ModMenu.Close(p);
            yield return Wait(1f);
            Check("paint 4, the mod menu: closed, still painting and nothing painted", PtPainting(p) && RundBytes().SequenceEqual(bytes), RundWhy(p));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            PtGone(p, "Back after the mod menu", st, bytes);
            yield return PtWorks(p, "after the mod menu");
        }

        // The menu's two entries switch a player from one mode to the other; with something in the hand they don't.
        private IEnumerator PtSwitching(ModPlayer p)
        {
            yield return PtBuildMode(p);
            var bytes = RundBytes();
            _ptSaves = 0;
            var menu = new Outcome();
            yield return PtMenu(p, "Paint mode", menu);
            Check("paint 4, switching: 'Paint mode' while building starts Paint Mode", menu.Ok && PtPainting(p) && Flying(p), RundWhy(p));
            if (PtPainting(p))
            {
                yield return PtStep(p, 0);
                yield return PtWall(p, "pt-s1", 1);
                var st = PtSession(p).Paint;
                yield return PtMenu(p, "Build mode", menu);
                Check("paint 4, switching: 'Build mode' while painting goes back to building, no preview or canvas left",
                    menu.Ok && !PtPainting(p) && Flying(p) && st.Shown.Count == 0 && PtCanvases() == 0, $"{RundWhy(p)}, {PtLeft(st, p)}");
                Check("paint 4, switching: nothing was painted or saved", RundBytes().SequenceEqual(bytes) && _ptSaves == 0, $"{_ptSaves} saves");
            }

            var chair = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 2f && ModWorldObjects.IsKnown(i.Key));
            if (chair == null) { Check("paint 4, switching: the menu has a thing to hold", false); yield break; }
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-s1", 1);
            yield return RunaPick(p, chair);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("paint 4, switching: a thing is in the hand", false, RundWhy(p)); yield break; }
            bytes = RundBytes();
            AgainForgetSaid();
            yield return PtMenu(p, "Paint mode", menu);
            Check("paint 4, switching: with a thing in the hand 'Paint mode' changes nothing and says one line",
                !PtPainting(p) && Flying(p) && BuildMode.HeldBy(p) == held && AgainSaid(p, PtPutDown) && RundBytes().SequenceEqual(bytes),
                $"painting {PtPainting(p)}, held {Named(BuildMode.HeldBy(p))}, said {AgainSaid(p, PtPutDown)}, on screen '{NotifyText(LocalPc(), "Upper center")}'");
            yield return PtMenu(p, "Build mode", menu);
            Check("paint 4, switching: 'Build mode' with a thing in the hand changes nothing",
                !PtPainting(p) && Flying(p) && BuildMode.HeldBy(p) == held && RundBytes().SequenceEqual(bytes), Named(BuildMode.HeldBy(p)));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
        }

        private IEnumerator PtExitPlayer(ModPlayer p)
        {
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, OnGround(_ptAt + new Vector3(0f, 0f, -10f)), players);
            if (players.Count < 2) { Check("paint 4: two players fly", false, ViewportRects()); yield break; }
            var two = players[1];

            // Each their own bar.
            string mine = PtBar(p);
            var ready = new Outcome();
            yield return PtEnter(two, ready);
            if (!ready.Ok) yield break;
            PtFreshBar(two);
            var wrong = new List<string>();
            yield return PtPinCell(two, 6, wrong);
            yield return Wait(0.5f);
            Check("paint 4: player 2's pin is in player 2's bar and file line, player 1's bar as it was",
                wrong.Count == 0 && PtPins(two) == 1 && PtBar(p) == mine && PtBarOnDisk(PaintMode.IndexOf(two)) == PtBar(two)
                && PaintMode.IndexOf(two) != PaintMode.IndexOf(p), $"1: {PtBar(p)}; 2: {PtBar(two)}");

            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
            yield return PtPreview(two, "a second player leaving", ready);
            if (!ready.Ok) yield break;
            var st = PtSession(two).Paint;
            var bytes = RundBytes();
            _ptSaves = 0;
            var left = new Outcome();
            yield return DropLocalPlayer(left);
            yield return Wait(2f);
            Check("paint 4: the second player is gone and nobody is painting", left.Ok && LocalPcs().Count == 1 && !BuildMode.All.Any(s => s.Painting),
                $"{LocalPcs().Count} players");
            PtGone(null, "a second player leaving", st, bytes);
            yield return PtWorks(p, "after the second player left");
        }

        private IEnumerator PtExitWorld()
        {
            var p = Player(0);
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            var ready = new Outcome();
            yield return PtPreview(p, "leaving the world", ready);
            if (!ready.Ok) yield break;
            var st = PtSession(p).Paint;
            _store.Flush();
            var bytes = RundBytes();
            string bar = PtBar(p);
            _ptSaves = 0;
            Info("[paint] bypass: the world is left as the pause menu's Quit does it, by a call, and entered again by the test kit");
            try { LeaveToMainMenu(); }
            catch (Exception e) { Check("paint 4: leaving the world starts", false, e.ToString()); yield break; }
            var menu = new Outcome();
            yield return Until(() => OnMainMenu, 120f, menu);
            Check("paint 4: the main menu loads", menu.Ok);
            if (!menu.Ok) yield break;
            yield return Wait(3f);
            PtGone(null, "on the main menu", st, bytes);
            Check("paint 4: on the main menu nobody is building", !BuildMode.All.Any());

            var entered = new Outcome();
            yield return EnterWorld(SaveSlot.Value, entered);
            Check($"paint 4: the world loads again (saved {saved} before)", entered.Ok, entered.Detail);
            if (!entered.Ok) yield break;
            yield return Wait(5f);
            ComputeMask();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            if (_store == null) { Check("paint 4: the map is there after loading", false); yield break; }
            _file = StorePath();
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("paint").Clear);
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => RundLive("pt-s1") != null, 40f, "the house after loading");
            yield return Wait(2f);
            p = Player(0);
            BuildMode.CameraOf(p)?.Stop();   // building's own outline isn't what's looked for
            yield return Wait(0.8f);
            PtGone(p, "after loading", st, bytes);
            Check("paint 4: the bar and its pins are as they were before leaving", PtBar(p) == bar, $"{PtBar(p)} for {bar}");
            yield return PtWorks(p, "after loading");
        }
    }
}
