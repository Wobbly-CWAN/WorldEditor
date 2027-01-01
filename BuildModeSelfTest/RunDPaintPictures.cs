// s:paint, part 6: the pictures worth a person's look, few and named (all
// "paint-pic-..."), at a fixed hour in clear weather with the HUD on. The checks only say the picture shows what its name
// says; how it looks is judged on the contact sheet.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static readonly Vector3 PpOutsideFrom = new Vector3(-10f, 7f, -16f), PpOutsideAim = new Vector3(-2f, 2f, 0f);

        private IEnumerator PaintPictures(ModPlayer p)
        {
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("paint").Clear);
            yield return Guard("paint 6: the painted house and its room", PpHouse(p), 240f);
            yield return Guard("paint 6: floor and roof", PpFloorRoof(p), 120f);
            yield return Guard("paint 6: a thing that keeps its colour", PpKeeps(p), 90f);
            yield return Guard("paint 6: the bar and the window, full, half and quarter views", PpViews(p), 360f);
        }

        /// <summary>A picture in Paint Mode: the mode's own sign and bar are up.</summary>
        private IEnumerator PpShot(string name, params ModPlayer[] painting)
        {
            yield return Wait(1.5f);
            var missing = painting.Where(x => !(PtPainting(x) && PaintHud.Works && PtSession(x).Paint.Hud?.Root && PtSession(x).Paint.Hud.Root.activeInHierarchy))
                .Select(x => x.LocalIndex.ToString()).ToArray();
            if (painting.Length > 0)
                Check($"{name}: every painting view has its sign and bar", missing.Length == 0, $"missing for players {string.Join(",", missing)}; {ViewportRects()}");
            yield return Shot(name);
        }

        private IEnumerator PpHouse(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtHouse("paint 6", ready);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;

            // Red walls and a green roof, by the player's clicks.
            yield return PtLook(p, new Vector3(-6f, 2f, -10f), new Vector3(-6f, 2f, -4f), "the house's walls");
            yield return PtStep(p, 2);
            yield return PtColour(p, PtRed);
            yield return PtClick(p);
            var roof = RundLive("pt-r1");
            if (roof != null)
            {
                var aim = Box(roof.GameObject).center - _ptAt;
                yield return PtLook(p, aim + new Vector3(-4f, 7f, -4f), aim, "the house's roof");
                yield return PtColour(p, PtGreen);
                yield return PtClick(p);
            }
            Check("paint 6: the house is painted outside", PtOutside.All(i => PtFront(i) == PtRed) && PtFront("pt-r1") == PtGreen,
                $"{PtSides(PtOutside)}; roof {PtFront("pt-r1")}");

            // In Build Mode, where nothing previews.
            yield return PtBuildMode(p);
            yield return PtLook(p, PpOutsideFrom, PpOutsideAim, "the house from outside");
            yield return PpShot("paint-pic-house-outside");

            // The building's outline before the click, in another colour.
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtColour(p, PtGreen);
            yield return PtLook(p, new Vector3(-8f, 6f, -15f), new Vector3(-6f, 2f, -4f), "the building's outline");
            yield return PtStep(p, 2);
            yield return Wait(1f);
            Check("paint 6: the whole building is outlined before the click", RundOutlined(p) >= PtOutside.Length, $"{RundOutlined(p)} outlined");
            yield return PpShot("paint-pic-outline-building", p);

            // The room: the outline, the click, then how it looks.
            var from = new Vector3(-2f, 2.6f, 2.5f);
            var at = new Vector3(-8f, 1.5f, -2f);
            yield return PtLook(p, from, at, "the room");
            yield return PtStep(p, 1);
            yield return PtColour(p, PtBlue);
            yield return Wait(1f);
            Check("paint 6: the room is outlined before the click", RundOutlined(p) >= PtWestRoom.Length, $"{RundOutlined(p)} outlined");
            yield return PpShot("paint-pic-outline-room", p);
            yield return PtClick(p);
            Check("paint 6: the room is painted inside and the outside is as it was",
                PtWestRoom.All(i => PtBack(i) == PtBlue && PtFront(i) == PtRed), PtSides(PtWestRoom));
            yield return PtBuildMode(p);
            yield return PtLook(p, from, at, "the painted room");
            yield return PpShot("paint-pic-room-inside");
            yield return PtLook(p, PpOutsideFrom, PpOutsideAim, "the house from outside again");
            yield return PpShot("paint-pic-room-house-outside-unchanged");
        }

        private IEnumerator PpFloorRoof(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtCell(p, 1);
            yield return PtStep(p, 0);
            yield return PtLook(p, new Vector3(4f, 3.5f, -3f), new Vector3(2f, 0f, 2f), "a floor tile");
            yield return Wait(0.5f);
            Check("paint 6: the aim is on a floor", PtSession(p).Paint.Kind == PaintKind.Floor, $"{PtSession(p).Paint.Kind}, {Named(PtSession(p).Paint.Aimed)}");
            yield return PpShot("paint-pic-aim-floor", p);
            var roof = RundLive("pt-r5");
            if (roof == null) { Check("paint 6: the roof tile stands", false); yield break; }
            var aim = Box(roof.GameObject).center - _ptAt;
            yield return PtLook(p, aim + new Vector3(4f, 4f, -4f), aim, "a roof tile");
            yield return Wait(0.5f);
            Check("paint 6: the aim is on a roof", PtSession(p).Paint.Kind == PaintKind.Roof, $"{PtSession(p).Paint.Kind}, {Named(PtSession(p).Paint.Aimed)}");
            yield return PpShot("paint-pic-aim-roof", p);
        }

        private IEnumerator PpKeeps(ModPlayer p)
        {
            var keeps = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 2f && Colours.Parts(i.Key) == 0 && ModWorldObjects.IsKnown(i.Key));
            if (keeps == null) { Check("paint 6: the menu has a thing that keeps its colour", false); yield break; }
            var id = new List<string>();
            Info("[paint] bypass: the thing that keeps its colour is put down by BuildMode.Put");
            yield return PtThing(p, keeps, new Vector3(4f, 0f, -2f), id);
            if (id.Count != 1) yield break;
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            var live = RundLive(id[0]);
            if (!ready.Ok || live == null) yield break;
            var at = Box(live.GameObject).center - _ptAt;
            yield return PtCell(p, 1);
            yield return PtLook(p, at + new Vector3(0f, 2f, 2.5f), at, "a thing that keeps its colour");
            yield return Wait(0.5f);
            var st = PtSession(p).Paint;
            string line = st.Line ?? st.Why;
            Check("paint 6: the picture's thing says it keeps its colour", st.Aimed == live && line != null && line.EndsWith("keeps its colour.", StringComparison.Ordinal),
                $"aimed {Named(st.Aimed)}, line '{line ?? "-"}'");
            yield return PpShot("paint-pic-keeps-colour", p);
        }

        /// <summary>Two cells of this player's bar pinned, by F / X on each.</summary>
        private IEnumerator PpPin(ModPlayer p)
        {
            var two = new[] { PaintBar.Start[1], PaintBar.Start[3] };
            foreach (string colour in two)
            {
                int cell = PaintMode.BrushOf(p).Bar.IndexOf(MapOverlay.Paint.Plain(colour));
                if (cell < 0) continue;
                yield return PtCell(p, 1 + cell);
                if (!PaintMode.BrushOf(p).Bar.Pinned[cell]) yield return Tap(p, ModFlyButton.Extra1);
                yield return Wait(0.3f);
            }
            Check($"paint 6: player {p.LocalIndex} has two pins", two.All(c => PaintMode.BrushOf(p).Bar.IndexOf(MapOverlay.Paint.Plain(c)) is int at && at >= 0 && PaintMode.BrushOf(p).Bar.Pinned[at]),
                PaintMode.BrushOf(p).Bar.Text);
        }

        /// <summary>
        /// The bar with the step's name, just after the step changed to the whole building (the longest name), and again when
        /// the name has gone; the plates are measured in both.
        /// </summary>
        private IEnumerator PpNamed(string view, List<ModPlayer> players)
        {
            // All players in the same frames: a name lasts 3 s, too short to step one player after another at four views.
            foreach (var p in players) KitProbe.FlyWheel(p, 1f, false, true);
            yield return Frames(6);
            foreach (var p in players) KitProbe.FlyWheel(p, 1f, false, true);
            // Measured in the next frame: at few frames a second the name's 3 s are soon over.
            yield return null;
            foreach (var p in players) PpMeasure(view, p, true);
            yield return Wait(0.8f);
            yield return Shot("paint-pic-bar-named-" + view);
            yield return Wait(3.5f);
            foreach (var p in players) PpMeasure(view, p, false);
            yield return Shot("paint-pic-bar-quiet-" + view);
            foreach (var p in players) yield return PtStep(p, 0);
            yield return Wait(3.5f);   // the next picture is without a name too
        }

        private static Rect PpBox(Component c)
        {
            var corners = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private void PpMeasure(string view, ModPlayer p, bool named)
        {
            var hud = PtSession(p)?.Paint.Hud;
            if (hud?.Root == null || !hud.Root.activeInHierarchy) { Check($"paint 6, {view}: player {p.LocalIndex} has the bar", false); return; }
            Rect bar = PpBox(hud.BarPlate), plate = PpBox(hud.ScopePlate), name = PpBox(hud.StepText);
            bool above = plate.yMin >= bar.yMax - 0.5f, shown = hud.StepText.gameObject.activeInHierarchy;
            bool level = Mathf.Abs(bar.height - plate.height) < 0.5f && (above ? Mathf.Abs(bar.xMax - plate.xMax) < 0.5f : Mathf.Abs(bar.yMin - plate.yMin) < 0.5f);
            // Left of the plate on its line where the plate is over the bar, else over the plate.
            bool placed = !named || (above ? name.xMax <= plate.xMin && Mathf.Abs(name.center.y - plate.center.y) < 1f : name.yMin >= plate.yMax);
            Check($"paint 6, {view}: player {p.LocalIndex}'s plate is as high as the bar and the step's name {(named ? "stands by it" : "is gone")}",
                hud.ScopePlate.gameObject.activeInHierarchy && level && shown == named && placed,
                $"bar {bar}, plate {plate}{(above ? " over it" : " beside it")}, name {(shown ? name.ToString() : "gone")} '{hud.StepText.text}'");
        }

        private IEnumerator PpWindow(ModPlayer p, string name)
        {
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(1f);
            Check($"{name}: the paint window is open", KitProbe.Window(p)?.Title == PaintWindow.Title, KitProbe.Window(p)?.Title ?? "no window");
            yield return PpShot(name);
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
        }

        /// <summary>Each of these players into Paint Mode with two pins, looking at the house's south face.</summary>
        private IEnumerator PpSeat(List<ModPlayer> players, Outcome result)
        {
            result.Ok = true;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                var ready = new Outcome();
                yield return PtEnter(p, ready);
                if (!ready.Ok) { result.Ok = false; continue; }
                yield return PpPin(p);
                yield return PtStep(p, 0);
                float x = -6f + 4f * i;
                yield return PtLook(p, new Vector3(x, 2.5f, -10f), new Vector3(x, 2f, -4f), $"player {p.LocalIndex}'s view");
            }
        }

        private IEnumerator PpViews(ModPlayer first)
        {
            var ready = new Outcome();
            yield return PtBuildMode(first);
            yield return PtHouse("paint 6, views", ready);
            if (!ready.Ok) yield break;
            var players = new List<ModPlayer> { first };
            yield return PpSeat(players, ready);
            if (!ready.Ok) yield break;
            yield return PpNamed("full", players);
            yield return PpShot("paint-pic-bar-pins-full", first);
            yield return PpWindow(first, "paint-pic-window-full");

            foreach (int count in new[] { 2, 4 })
            {
                Info($"[paint] bypass: {count} local players are joined by the test");
                foreach (var x in players) BuildMode.CameraOf(x)?.Stop();
                yield return RunbPlayers(count, OnGround(_field), players);
                if (players.Count < count) { Check($"paint 6: {count} players", false, ViewportRects()); yield break; }
                yield return PpSeat(players, ready);
                if (!ready.Ok) yield break;
                yield return PpNamed(count == 2 ? "half" : "quarter", players);
                yield return PpShot(count == 2 ? "paint-pic-bar-pins-half" : "paint-pic-bar-pins-quarter", players.ToArray());
                if (count == 2) yield return PpWindow(players[0], "paint-pic-window-half");
            }
            foreach (var x in players) BuildMode.CameraOf(x)?.Stop();
        }
    }
}
