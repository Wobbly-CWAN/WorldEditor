// Run C, sections 5 and 10: a vehicle with somebody in it, and its window and
// line in the list when it's parked, driven away or occupied, for one, two and four players.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static string RuncRows(ModPlayer p) =>
            string.Join(" | ", KitProbe.Rows(p).Select(r => $"{r.Kind} '{r.Label}'{(r.Enabled ? "" : " off")}").ToArray());

        /// <summary>This player's window for the vehicle, opened anew.</summary>
        private IEnumerator RuncOpen(ModPlayer p, ModWorldObject o)
        {
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
            FurnitureWindow.Open(p, o);
            yield return Wait(0.6f);
        }

        /// <summary>The window's rows: which can be pressed, the in-use line, and that their words aren't cut off.</summary>
        private void RuncWindow(ModPlayer p, string when, bool park, bool back, bool inUse)
        {
            var park_ = Row(p, VehicleText.ParkLabel);
            var back_ = Row(p, VehicleText.BackLabel);
            var delete = Row(p, "Delete");
            var colour = Row(p, ColourWindow.Title) ?? Row(p, ColourWindow.KeepsLine);
            bool note = KitProbe.Rows(p).Any(r => r.Label == BuildMode.InUseLine);
            Check($"runc window, {when}: Park here {(park ? "on" : "off")}, Back {(back ? "on" : "off")}, Delete {(inUse ? "off" : "on")}{(inUse ? ", colour off, says it's in use" : "")}",
                park_ != null && back_ != null && delete != null && colour != null && park_.Enabled == park && back_.Enabled == back
                    && delete.Enabled == !inUse && (!inUse || !colour.Enabled) && note == inUse, RuncRows(p));
            var buttons = new[] { park_, back_, delete }.Where(r => r != null).ToList();
            Check($"runc window, {when}: the buttons are in view and their words fit",
                buttons.Count == 3 && buttons.All(r => r.LabelFits && KitProbe.InView(p, r.Label)),
                string.Join(", ", buttons.Select(r => $"'{r.Label}' fits {r.LabelFits}, in view {KitProbe.InView(p, r.Label)}").ToArray()));
        }

        // ------------------------------------------------------------------ 5. somebody in it

        private IEnumerator RuncOccupied()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Hatchback", OnGround(_field + new Vector3(0f, 0f, 8f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, _field, players);
            if (players.Count < 2) yield break;
            var p = players[0];
            var p2 = players[1];
            var pc = LocalPcs()[0];
            var pc2 = LocalPcs()[1];
            string line = RunaRecord(car.Id);
            Func<bool> same = () => RunaRecord(car.Id) == line;

            BuildMode.CameraOf(p2)?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), pc2, car.Name, sat);
            Check("runc occupied: player 2 gets in", sat.Ok && p2.IsSeated == true);
            if (!sat.Ok || _catStop != null) yield break;
            RuncCount("occupied, player 2 in", car, 1);

            var centre = Box(car.Object.GameObject).center;
            yield return FlyTo(p, centre + new Vector3(0f, 2.5f, -6f));
            yield return LookAt(p, centre);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(0.3f);
            string said = NotifyText(LocalPc(), "Upper center");
            Check("runc occupied: it can't be picked up, and the player is told why",
                BuildMode.HeldBy(p) == null && car.Object.IsValid && !car.Object.IsHeld && said == BuildMode.InUseLine, $"held {Named(BuildMode.HeldBy(p))}, shows '{said}'");
            yield return Shot("runc-occupied-pickup");
            RuncCount("occupied, pick up refused", car, 1);

            yield return RuncOpen(p, car.Object);
            RuncWindow(p, "somebody else in it", false, false, true);
            KitProbe.Window(p)?.Close();
            yield return Frames(5);

            Check("runc occupied: it isn't deleted", !Overlay.Delete(car.Object) && car.Object.IsValid && same(), RunaRecord(car.Id));
            RuncCount("occupied, delete refused", car, 1);
            Check("runc occupied: it isn't sent back to its spot", !Overlay.BackToSpot(car.Id) && same());
            RuncCount("occupied, back refused", car, 1);
            string why = Overlay.ParkHere(car.Object, p);
            Check("runc occupied: it can't be parked", why == BuildMode.InUseLine && same(), why ?? "parked");
            RuncCount("occupied, park refused", car, 1);
            int steps = Overlay.UndoCount(p);
            string undone = Overlay.Undo(p);
            yield return Wait(1f);
            Check("runc occupied: undoing its put-down is refused", undone == BuildMode.InUseLine && Overlay.UndoCount(p) == steps && car.Object.IsValid && same(),
                $"said '{undone ?? "nothing"}', {Overlay.UndoCount(p)} steps for {steps}");
            RuncCount("occupied, undo refused", car, 1);
            if (_catStop != null) yield break;

            // Both in the one car.
            var driver = RuncDriverSeat(car.Object);
            bool second = driver != null && driver.GetSeatCount() >= 2;
            Check("runc occupied: the car has a second seat", second, $"{driver?.GetSeatCount() ?? 0} seats");
            if (second)
            {
                BuildMode.CameraOf(p)?.Stop();
                driver.RequestEnter(pc);
                yield return RunaWait(() => p.IsSeated == true, 4f, "player 1 in the passenger seat");
                yield return Wait(1f);
                Check("runc occupied: two players sit in one car", p.IsSeated == true && p2.IsSeated == true, $"player 1 {p.IsSeated}, player 2 {p2.IsSeated}");
                RuncSafe("two in the car");
                RuncCount("occupied, two in it", car, 1);
                yield return Shot("runc-occupied-two");
                pc.GetPlayerControllerInteractor().ForceRequestExit();
                yield return RunaWait(() => p.IsSeated != true, 5f, "player 1 out of the car");
                yield return Wait(0.5f);
                RuncSafe("the passenger getting out");
                RuncCount("occupied, passenger out", car, 1);
            }

            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var far = new List<float>();
            yield return RuncDrive(car, 40f, 20f, null, far);
            Check("runc occupied: player 2 drives off while player 1 builds", far[0] >= 40f && Flying(p) && p2.IsSeated == true,
                $"{far[0]:F1} m, player 1 flying {Flying(p)}, player 2 seated {p2.IsSeated}");
            yield return Shot("runc-occupied-drives-off");
            var stopped = new Outcome();
            yield return RuncStop(car, stopped);
            yield return RuncExit(car.Object, pc2, car.Name);
            RuncCount("occupied, driven off and left", car, 1);
            Check("runc occupied: the record is as it was", same(), RunaRecord(car.Id));
            if (_catStop != null) yield break;
            yield return RuncLever(players[0], pc2, stopped.Ok);
        }

        /// <summary>A balloon whose lever player 2 holds: nothing may take it from under them; let go of, all of it works.</summary>
        private IEnumerator RuncLever(ModPlayer p, PlayerController pc2, bool before)
        {
            yield return RuncClear();
            if (_catStop != null) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Hot Air Balloon 1", OnGround(_field + new Vector3(0f, 0f, 12f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            var balloon = car.Object.GameObject.GetComponentInChildren<PlayerHotAirBalloon>(true);
            Check("runc lever: it's a balloon", balloon != null);
            if (balloon == null) yield break;
            string line = RunaRecord(car.Id);
            Func<bool> same = () => RunaRecord(car.Id) == line;
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var basket = car.Object.GameObject.transform.position + Vector3.up;
            yield return FlyTo(p, basket + new Vector3(0f, 1.5f, -7f));

            balloon.SetBalloonDriver(pc2);
            var held = new Outcome();
            yield return RunaWait(() => car.Object.IsValid && car.Object.IsInUse, 4f, "the balloon to be in use", held);
            Check("runc lever: with its lever held it's in use", held.Ok);
            yield return Wait(1f);
            if (!car.Object.IsValid) { Check("runc lever: the balloon is there", false); yield break; }
            yield return LookAt(p, car.Object.GameObject.transform.position + Vector3.up);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(0.3f);
            string said = NotifyText(LocalPc(), "Upper center");
            Check("runc lever: it can't be picked up", BuildMode.HeldBy(p) == null && car.Object.IsValid && !car.Object.IsHeld && said == BuildMode.InUseLine,
                $"held {Named(BuildMode.HeldBy(p))}, shows '{said}'");
            yield return Shot("runc-lever-held");
            yield return RuncOpen(p, car.Object);
            RuncWindow(p, "a balloon's lever held", false, false, true);
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
            Check("runc lever: it isn't deleted", !Overlay.Delete(car.Object) && car.Object.IsValid && same());
            Check("runc lever: it isn't sent back to its spot", !Overlay.BackToSpot(car.Id) && same());
            string why = Overlay.ParkHere(car.Object, p);
            Check("runc lever: it can't be parked", why == BuildMode.InUseLine && same(), why ?? "parked");
            int steps = Overlay.UndoCount(p);
            string undone = Overlay.Undo(p);
            yield return Wait(1f);
            Check("runc lever: undoing its put-down is refused", undone == BuildMode.InUseLine && Overlay.UndoCount(p) == steps && car.Object.IsValid && same(),
                $"said '{undone ?? "nothing"}', {Overlay.UndoCount(p)} steps for {steps}");
            RuncCount("lever held", car, 1);
            RuncSafe("a held lever");
            if (_catStop != null) yield break;

            if (balloon != null) balloon.SetBalloonDriver(null);
            yield return RunaWait(() => !car.Object.IsValid || !car.Object.IsInUse, 4f, "the balloon to be free");
            yield return Wait(1f);
            Check("runc lever: let go of, it's sent back to its spot", car.Object.IsValid && !car.Object.IsInUse && Overlay.BackToSpot(car.Id));
            yield return RuncAwait(car, 1, 30f, "back at its spot");
            yield return Wait(3f);
            RuncCount("lever let go, sent back", car, 1);
            bool gone;
            using (Overlay.Step(p, car.Name + " deleted")) gone = car.Object != null && Overlay.Delete(car.Object);
            Check("runc lever: then it's deleted", gone);
            yield return RuncAwait(car, 0, 20f, "after the delete");
            var back = new Outcome();
            yield return RunaStep(p, true, back);
            yield return RuncAwait(car, 1, 30f, "after the undo");
            yield return Wait(2f);
            Check("runc lever: and undo brings it back", back.Ok && same(), back.Detail);
            RuncCount("lever, delete undone", car, 1);
            RuncSafe("the balloon let go");
            _runcDone = before;
        }

        // ------------------------------------------------------------------ 10. the window and the list, parked, driven away, occupied

        private bool _runcListEntry;
        private int _runcViews;

        /// <summary>Its words whole and, in a window of the kit's, the row not scrolled out of sight.</summary>
        private static bool RuncFits(ModPlayer p, KitProbeRow row) => row != null && row.LabelFits && (KitProbe.Window(p) == null || KitProbe.InView(p, row.Label));

        /// <summary>6 m along the field and left to come to rest, so it's away from its spot.</summary>
        private IEnumerator RuncMoveAway(RuncCar car, float metres)
        {
            var o = RuncLive(car.Id);
            if (o == null) { Check($"runc views: the {car.Name} is there", false); yield break; }
            var t = o.GameObject.transform;
            RuncMoveBody(t, t.position + new Vector3(0f, 0.3f, metres), Vector3.zero);
            yield return Wait(0.5f);
            yield return RuncRested(o, 10f);
            car.Object = o;
            car.Last = t.position;
            Check($"runc views: the {car.Name} is away from its spot", Overlay.AwayFromSpot(car.Id), $"{Vector3.Distance(t.position, car.Spot):F2} m");
        }

        private IEnumerator RuncViews()
        {
            _runcViews = 0;
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            if (!_runcListEntry) ModMenu.Add(this, "Furniture", BuildMenu.TabIcon("settings"), FurniturePage.Build);
            _runcListEntry = true;
            var cars = new List<RuncCar>();
            foreach (var (name, x) in new[] { ("Hatchback", -7f), ("Convertible", 0f), ("Dump Truck", 7f) })
            {
                yield return RuncPut(name, OnGround(_field + new Vector3(x, 0f, 9f)), 0f, false, cars);
                if (cars.Last() == null) yield break;
            }
            RuncCar parked = cars[0], away = cars[1], taken = cars[2];
            foreach (int n in new[] { 1, 2, 4 })
            {
                if (_catStop != null) yield break;
                var players = new List<ModPlayer>();
                yield return RunbPlayers(n, _field, players);
                if (players.Count < n) yield break;
                if (!Overlay.AwayFromSpot(away.Id)) yield return RuncMoveAway(away, n == 2 ? -6f : 6f);

                // The Build menu's own tab, in the smallest and the largest number.
                if (n != 2)
                {
                    foreach (var p in players) BuildMenu.Open(p);
                    yield return Wait(1f);
                    foreach (var p in players)
                        if (KitProbe.Window(p) != null) KitProbe.Window(p).TabId = "vehicles";
                    yield return Wait(8f);   // its icons are drawn
                    Check($"runc views, {n} player(s): the Build menu opens on Vehicles", players.All(p => KitProbe.Window(p)?.Title == BuildMenu.Title),
                        $"{players.Count(p => KitProbe.Window(p)?.Title == BuildMenu.Title)} of {n}");
                    yield return Shot($"runc-tab{n}");
                    foreach (var p in players) KitProbe.Window(p)?.Close();
                    yield return Wait(0.5f);
                }

                // Somebody sits in the third: player 2, or the only one.
                int sitter = n == 1 ? 0 : 1;
                var pc = LocalPcs()[sitter];
                BuildMode.CameraOf(players[sitter])?.Stop();
                var sat = new Outcome();
                yield return RuncEnter(taken.Object, RuncDriverSeat(taken.Object), pc, taken.Name, sat);
                Check($"runc views, {n} player(s): somebody sits in the {taken.Name}", sat.Ok);
                if (!sat.Ok || _catStop != null) yield break;

                var states = new[] { (state: "parked", car: parked), (state: "away", car: away), (state: "occupied", car: taken) };
                foreach (var (state, car) in states)
                {
                    for (int i = 0; i < n; i++)
                    {
                        yield return RuncOpen(players[i], car.Object);
                        RuncWindow(players[i], $"{state}, player {i + 1} of {n}", state == "away", state == "away", state == "occupied");
                    }
                    yield return Wait(0.5f);
                    yield return Shot($"runc-window{n}-{state}");
                    foreach (var p in players) KitProbe.Window(p)?.Close();
                    yield return Frames(5);
                }

                // The list, and each one's page in it.
                foreach (var p in players)
                {
                    ModMenu.Open(p);
                    yield return Wait(0.5f);
                    KitProbe.OpenEntry(p, "Furniture");
                    yield return Wait(0.5f);
                    KitProbe.Press(p, $"Your changes ({Overlay.ChangeCount})");
                    yield return Wait(0.5f);
                }
                Check($"runc views, {n} player(s): the list has the three", players.All(p => cars.All(c => Row(p, c.Name) != null)), RuncRows(players[0]));
                yield return Shot($"runc-list{n}");
                foreach (var (state, car) in states)
                {
                    foreach (var p in players) KitProbe.Press(p, car.Name);
                    yield return Wait(0.6f);
                    for (int i = 0; i < n; i++)
                    {
                        var p = players[i];
                        var back = Row(p, VehicleText.BackLabel);
                        var delete = Row(p, "Delete");
                        bool says = KitProbe.Rows(p).Any(r => r.Label.StartsWith(VehicleText.AwayState, StringComparison.Ordinal));
                        Check($"runc list, {state}, player {i + 1} of {n}: Back {(state == "away" ? "on, says it's not at its spot" : "off")}, both buttons fit",
                            back != null && delete != null && back.Enabled == (state == "away") && says == (state == "away") && RuncFits(p, back) && RuncFits(p, delete), RuncRows(p));
                    }
                    yield return Shot($"runc-list{n}-{state}");
                    foreach (var p in players) KitProbe.Back(p);
                    yield return Wait(0.5f);
                }
                foreach (var p in players) ModMenu.Close(p);
                yield return Wait(0.5f);
                yield return RuncExit(taken.Object, pc, taken.Name);
                foreach (var car in cars) RuncCount($"views, {n} player(s)", car, 1);
                if (_catStop != null) yield break;

                // The real buttons, a different one each time.
                var one = players[0];
                var o = RuncLive(away.Id);
                if (o == null) yield break;
                if (n == 4)
                {
                    ModMenu.Open(one);
                    yield return Wait(0.5f);
                    KitProbe.OpenEntry(one, "Furniture");
                    yield return Wait(0.5f);
                    KitProbe.Press(one, $"Your changes ({Overlay.ChangeCount})");
                    yield return Wait(0.5f);
                    KitProbe.Press(one, away.Name);
                    yield return Wait(0.5f);
                }
                else yield return RuncOpen(one, o);
                var was = o.GameObject.transform.position;
                string label = n == 1 ? VehicleText.ParkLabel : VehicleText.BackLabel;
                bool pressed = KitProbe.Press(one, label);
                yield return Wait(1f);
                if (n == 1)
                {
                    var rec = RuncRecords(away.Key).FirstOrDefault(r => r.Id == away.Id);
                    Check("runc views: 'Park here' in the window makes this its spot",
                        pressed && rec != null && Vector3.Distance(RuncPos(rec), was) < 0.1f && !Overlay.AwayFromSpot(away.Id),
                        $"pressed {pressed}, away {Overlay.AwayFromSpot(away.Id)}");
                    if (rec != null) away.Spot = RuncPos(rec);
                }
                else
                {
                    yield return RuncAwait(away, 1, 30f, "back at its spot");
                    yield return Wait(3f);
                    var live = RuncLive(away.Id);
                    Check($"runc views: 'Back to its spot' in the {(n == 4 ? "list" : "window")} brings it there",
                        pressed && live != null && !Overlay.AwayFromSpot(away.Id) && (n == 4 || KitProbe.Window(one) == null),
                        $"pressed {pressed}, there {live != null}, away {Overlay.AwayFromSpot(away.Id)}");
                }
                KitProbe.Window(one)?.Close();
                ModMenu.Close(one);
                yield return Wait(0.5f);
                foreach (var car in cars) RuncCount($"views, after {label} with {n}", car, 1);
                RuncSafe($"the window and list with {n}");
                _runcViews++;
            }
            _runcDone = _runcViews == 3;
        }
    }
}
