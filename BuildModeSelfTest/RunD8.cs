// Run D, section 8: fine tuning. A chair leaned 40 degrees through the small window that
// holding A opens, a second chair moved and put back, a wall moved 7 cm out of its slot through X, a standing thing that
// works moved, turned and leaned, and a car turned. What's kept stays for 10 s, the wall comes along with its house, and
// after a reload Straighten sets the chair upright.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>One press of the D-pad at a time, let go in between: each is one step.</summary>
        private static IEnumerator RundArrows(ModPlayer p, Vector2Int way, int n)
        {
            yield return Frames(3);
            for (int i = 0; i < n; i++)
            {
                KitProbe.FlyArrow(p, way);
                yield return Frames(3);
            }
        }

        private static IEnumerator RundTaps(ModPlayer p, ModFlyButton button, int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return Tap(p, button);
                yield return Frames(3);
            }
        }

        private static bool RundTuning(ModPlayer p) => BuildMode.SessionOf(p)?.Fine.Tune != null;

        /// <summary>The row of the window that is open, then until the thing is being fine tuned.</summary>
        private IEnumerator RundTune(ModPlayer p, string label, string what, Outcome result)
        {
            result.Ok = false;
            if (!RundPressRow(p, label, what)) yield break;
            yield return RunaWait(() => RundTuning(p), 5f, what + ": fine tuning");
            yield return Wait(0.5f);
            result.Ok = RundTuning(p);
            Check($"{what}: '{label}' starts fine tuning", result.Ok, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
        }

        private IEnumerator RundKeepTune(ModPlayer p, string what)
        {
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(2f);
            Check($"{what}: A keeps it", !RundTuning(p), $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
        }

        /// <summary>The record says where the thing stands, within 1 mm and 0.1 degrees.</summary>
        private void RundInFile(string id, string what)
        {
            _store.Flush();
            var r = RunaItem(id);
            var o = RundLive(id);
            bool there = r?.Pos != null && o != null;
            float off = there ? Vector3.Distance(RundPoint(r.Pos), o.GameObject.transform.position) : -1f;
            float turn = there && r.Rot != null ? Quaternion.Angle(RundRot(r.Rot), o.GameObject.transform.rotation) : there ? 0f : -1f;
            Check($"{what}: the pose is in the file", there && off <= 0.001f && turn <= 0.1f, $"{off * 1000f:F2} mm, {turn:F2} deg");
        }

        /// <summary>The thing is taken from the Build menu, aimed at the spot, and A is held for so long.</summary>
        private IEnumerator RundPutHeld(ModPlayer p, CatalogueItem item, Vector3 spot, float high, float hold, List<string> id, string what)
        {
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.5f); }
            var before = RunaIds();
            yield return RunaPick(p, item);
            if (BuildMode.HeldBy(p) == null) { Check($"{what}: the {item.Name} is in the hand", false); yield break; }
            yield return RundView(p, spot, spot + new Vector3(0f, 0f, 4f), high);
            yield return Wait(1f);
            yield return PressHold(p, ModFlyButton.Use, hold);
            yield return Wait(1f);
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            Check($"{what}: one new {item.Name} is put down", added.Count == 1, $"{added.Count} new, {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
            if (added.Count == 1) id.Add(added[0]);
        }

        // the window takes 0.6 s, a row of floors still starts at 0.35 s. One floor is planted; the hand
        // gets the one beside it, A is held 0.45 s, the view goes farther along and A is let go.
        private IEnumerator RundRowStill(ModPlayer p, Vector3 at, float high)
        {
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.5f); }
            var ground = OnGround(at);
            var tile = new Vector3(at.x, ground.y + 0.5f, at.z);
            var lines = new StringBuilder();
            RundFloorLine(lines, "st-rund8-row", tile, 0f, 2.25f);
            var ready = new Outcome();
            Check("rund 8, row: a floor is planted", UseFile(WithRecords(FileText(), lines)));
            yield return RunaWait(() => RunaBuilt().Has("st-rund8-row"), 30f, "the planted floor");
            yield return Wait(3f);
            var next = tile + new Vector3(4f, 0f, 0f);
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            yield return RundView(p, next, tile, high);
            yield return RundSnaps(p, new RundPart { Key = "floor", Pos = next, Aim = next }, ready);
            Check("rund 8, row: the floor in the hand stands beside the planted one", ready.Ok, ready.Detail);
            if (!ready.Ok) yield break;
            var before = RunaIds();
            yield return Frames(3);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.45f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            var way = next + new Vector3(8f, 0f, 0f) - CameraAt(p);
            var now = BuildMode.CameraOf(p).Aim.direction;
            KitProbe.FlyPress(p, ModFlyButton.Use);
            KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(now), Yaw(way)) / 5f, -(Pitch(way) - Pitch(now)) / 5f));
            yield return null;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            yield return Wait(3f);   // let go
            int added = RunaIds().Count(i => !before.Contains(i));
            Check("rund 8, row: A held 0.45 s still lays a row of floors", added >= 2, $"{added} new");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        private static float RundLean(ModWorldObject o) => o == null ? -1f : Vector3.Angle(o.GameObject.transform.up, Vector3.up);

        private IEnumerator RundTuneSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 8", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.NoAgain = false;   // as a player has it; the section's end restores it

            var chairItem = RundByKey(RundHutChair);
            var stander = RunaItems().Where(i => i.Kind == 'S' && !i.Looks && !i.Unsafe && ModWorldObjects.IsKnown(i.Key))
                .OrderBy(i => i.Size).ThenBy(i => i.Name, StringComparer.Ordinal).FirstOrDefault();
            Check("rund 8: the Build menu has a chair and a standing thing that works", chairItem != null && stander != null,
                $"{chairItem?.Name ?? "no chair"}, {stander?.Name ?? "no standing thing"}");
            if (chairItem == null || stander == null) yield break;

            var origin = _field + new Vector3(-8f, 0f, 24f);
            if (!RundLevel("rund 8", ref origin, -4f, 8f, -6f, 6f, out float lowest, out float highest)) yield break;
            var first = new Vector3(origin.x, highest + 0.5f, origin.z);
            var middle = first + new Vector3(2f, 0f, 0f);
            float high = first.y + 16f;
            var lines = new StringBuilder();
            RundRoom(lines, "st-rund8", first, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) }, RundDeep(first.y, lowest));
            yield return RundPlant("rund 8", lines, at);
            if (!at.Ok) yield break;
            var roomIds = RunaRecords().Select(r => r.Id).ToList();
            Check("rund 8: 8 parts are planted", roomIds.Count == 8, $"{roomIds.Count}");

            // ---- holding A: 0.45 s puts down and opens nothing, a tap neither ----
            var got = new List<string>();
            yield return RundPutHeld(p, chairItem, OnGround(first + new Vector3(-9f, 0f, 12f)), high, 0.45f, got, "rund 8, A held 0.45 s");
            Check("rund 8: A held 0.45 s opens no window", BuildMode.SessionOf(p)?.Fine.Window == null && !RundTuning(p), $"'{KitProbe.Window(p)?.Title}'");
            got.Clear();
            yield return RundPutHeld(p, chairItem, OnGround(first + new Vector3(-6f, 0f, 12f)), high, 0.1f, got, "rund 8, a tap");
            Check("rund 8: a tap opens no window", BuildMode.SessionOf(p)?.Fine.Window == null && !RundTuning(p), $"'{KitProbe.Window(p)?.Title}'");

            yield return RundRowStill(p, first + new Vector3(-6f, 0f, -10f), high);

            // ---- chair 1: the small window, then 40 degrees ----
            got.Clear();
            yield return RundPutHeld(p, chairItem, OnGround(first + new Vector3(-3f, 0f, 12f)), high, 0.9f, got, "rund 8, chair 1");
            if (got.Count != 1) yield break;
            string leaning = got[0];
            var chair = RundLive(leaning);
            Check("rund 8: A held 0.9 s opens the small window with the chair's name",
                chair != null && BuildMode.SessionOf(p)?.Fine.Window != null && KitProbe.Window(p)?.Title == Overlay.NameOf(chair),
                $"window '{KitProbe.Window(p)?.Title}', {Rows(p)}");
            var ready = new Outcome();
            yield return RundTune(p, FineTune.RotationLabel, "rund 8, chair 1", ready);
            if (ready.Ok)
            {
                yield return RundArrows(p, new Vector2Int(0, 1), 40);
                yield return Shot("rund-tune-lean");
                yield return RundKeepTune(p, "rund 8, chair 1");
                chair = RundLive(leaning);
                Check("rund 8: 40 presses lean the chair 40 degrees", chair != null && Mathf.Abs(RundLean(chair) - 40f) <= 0.5f, $"{RundLean(chair):F2} deg");
                RundInFile(leaning, "rund 8, chair 1");
            }
            // The next copy goes; with an empty hand B would leave Build Mode.
            yield return Wait(2f);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            // ---- chair 2: A kept down long after the window opens, then moved and put back ----
            got.Clear();
            yield return RundPutHeld(p, chairItem, OnGround(first + new Vector3(1f, 0f, 12f)), high, 2.9f, got, "rund 8, chair 2");
            var fine = BuildMode.SessionOf(p)?.Fine;
            Check("rund 8: A still held for 2 s chooses no row: the window stays", fine?.Window != null && fine.Want == null && fine.Tune == null,
                $"window '{KitProbe.Window(p)?.Title}', wanted {Named(fine?.Want)}, tuning {fine?.Tune != null}");
            if (got.Count == 1)
            {
                var bytes = RundBytes();
                var was = RundPoses(got);
                int steps = Overlay.UndoCount(p);
                yield return RundTune(p, FineTune.PositionLabel, "rund 8, chair 2", ready);
                if (ready.Ok)
                {
                    yield return RundArrows(p, new Vector2Int(0, 1), 5);
                    var moved = RundLive(got[0]);
                    float far = moved == null ? -1f : Vector3.Distance(moved.GameObject.transform.position, was[0].Live);
                    Check("rund 8, chair 2: 5 presses are 10 cm", Mathf.Abs(far - 0.1f) <= 0.001f, $"{far * 100f:F2} cm");
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(2f);
                    Check("rund 8, chair 2: B puts it back where it was put", !RundTuning(p) && RundStands(was, out var said)
                        && RundBytes().SequenceEqual(bytes) && Overlay.UndoCount(p) == steps, $"{Overlay.UndoCount(p)} steps after {steps}");
                }
            }
            yield return Wait(2f);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            // ---- X on chair 1, moved and put back ----
            chair = RundLive(leaning);
            var open = new Outcome();
            if (chair != null)
            {
                var bytes = RundBytes();
                var was = RundPoses(new[] { leaning });
                int steps = Overlay.UndoCount(p);
                var centre = Box(chair.GameObject).center;
                yield return RundChange(p, centre, centre + new Vector3(0f, 0f, 4f), high, "rund 8, X on chair 1", open);
                if (open.Ok)
                {
                    yield return RundTune(p, FineTune.PositionLabel, "rund 8, X on chair 1", ready);
                    if (ready.Ok)
                    {
                        yield return RundArrows(p, new Vector2Int(1, 0), 4);
                        yield return Tap(p, ModFlyButton.Back);
                        yield return Wait(2f);
                        Check("rund 8, X on chair 1: B leaves the file's bytes and the undo list as they were",
                            RundBytes().SequenceEqual(bytes) && Overlay.UndoCount(p) == steps && RundStands(was, out var said),
                            $"{Overlay.UndoCount(p)} steps after {steps}");
                    }
                }
            }

            // ---- the wall on the front of the first floor: 6 cm one way and 4 the other ----
            const string wallId = "st-rund8-w2";
            var wall = RundLive(wallId);
            if (wall == null) { Check("rund 8: the wall to fine tune is there", false); yield break; }
            var old = wall.GameObject.transform.position;
            yield return RundChange(p, Box(wall.GameObject).center, middle, high, "rund 8, wall", open);
            if (open.Ok)
            {
                yield return RundTune(p, FineTune.PositionLabel, "rund 8, wall", ready);
                if (ready.Ok)
                {
                    yield return RundArrows(p, new Vector2Int(0, 1), 3);
                    yield return RundArrows(p, new Vector2Int(1, 0), 2);
                    yield return RundKeepTune(p, "rund 8, wall");
                    wall = RundLive(wallId);
                    float off = wall == null ? -1f : Vector3.Distance(wall.GameObject.transform.position, old);
                    Check("rund 8: the wall stands 7.2 cm out of its slot (3 and 2 steps of 2 cm)", Mathf.Abs(off - 0.0721f) <= 0.001f, $"{off * 100f:F2} cm");
                    RundInFile(wallId, "rund 8, wall");
                    var named = RunaItem(wallId)?.With;
                    Check("rund 8: its record names a floor of the house", named == "st-rund8-f00" || named == "st-rund8-f10", named ?? "no 'with'");

                    // Its slot is free again: a part that says 'with' takes none.
                    var part = new RundPart { Key = "wall", Pos = old, Aim = old + Vector3.up };
                    yield return RundHold(p, "wall", ready);
                    if (ready.Ok)
                    {
                        yield return RundView(p, part.Aim, middle, high);
                        yield return RundSnaps(p, part, ready);
                        Check("rund 8: a new wall in the hand snaps to the old place, green", ready.Ok && RundOutline(p) == "green",
                            $"{ready.Detail}, outline {RundOutline(p)}");
                        yield return Tap(p, ModFlyButton.Back);
                        yield return Wait(1f);
                    }
                }
            }

            // ---- a standing thing: 8 cm, 10 degrees round and 10 degrees over ----
            got.Clear();
            var things = new List<ModWorldObject>();
            yield return RunaPut(p, stander.Key, OnGround(first + new Vector3(6f, 0f, 13f)), things);
            yield return Wait(1f);
            string standingId = things.Count == 1 ? Overlay.IdFor(things[0]) : null;
            Check("rund 8: the standing thing is put down and stands as one", standingId != null && things[0].IsStanding, Named(things.FirstOrDefault()));
            if (standingId != null)
            {
                var thing = things[0];
                var from = thing.GameObject.transform.position;
                var centre = Box(thing.GameObject).center;
                yield return RundChange(p, centre, centre + new Vector3(0f, 0f, 4f), high, "rund 8, standing", open);
                if (open.Ok)
                {
                    yield return RundTune(p, FineTune.PositionLabel, "rund 8, standing", ready);
                    if (ready.Ok)
                    {
                        yield return RundArrows(p, new Vector2Int(0, 1), 4);
                        yield return Tap(p, ModFlyButton.Extra1);
                        yield return RundTaps(p, ModFlyButton.TurnRight, 10);
                        yield return RundArrows(p, new Vector2Int(0, 1), 10);
                        yield return RundKeepTune(p, "rund 8, standing");
                        thing = RundLive(standingId);
                        float far = thing == null ? -1f : Vector3.Distance(thing.GameObject.transform.position, from);
                        Check("rund 8: the standing thing moved 8 cm and leans 10 degrees",
                            Mathf.Abs(far - 0.08f) <= 0.002f && Mathf.Abs(RundLean(thing) - 10f) <= 0.5f, $"{far * 100f:F2} cm, {RundLean(thing):F2} deg");
                        RundInFile(standingId, "rund 8, standing");
                    }
                }
            }

            // ---- a car: turned only ----
            things.Clear();
            var carItem = Item("Hatchback");
            yield return RunaPut(p, carItem.Key, OnGround(first + new Vector3(14f, 0f, 14f)), things);
            string carId = null;
            if (things.Count == 1)
            {
                yield return RuncRested(things[0], 10f);
                yield return Wait(1f);
                carId = Overlay.IdFor(things[0]);
            }
            Check("rund 8: a car is put down", carId != null, Named(things.FirstOrDefault()));
            if (carId != null)
            {
                var car = things[0];
                float yaw = car.GameObject.transform.eulerAngles.y, lean = RundLean(car);
                var centre = Box(car.GameObject).center;
                yield return RundChange(p, centre, centre + new Vector3(0f, 0f, 5f), high, "rund 8, car", open);
                if (open.Ok)
                {
                    yield return RundTune(p, FineTune.RotationLabel, "rund 8, car", ready);
                    if (ready.Ok)
                    {
                        yield return RundTaps(p, ModFlyButton.TurnRight, 30);
                        yield return RundArrows(p, new Vector2Int(0, 1), 3);
                        Check("rund 8: the arrows don't lean a car", Mathf.Abs(RundLean(RundLive(carId)) - lean) <= 0.2f,
                            $"{RundLean(RundLive(carId)):F2} deg, {lean:F2} before");
                        yield return RundKeepTune(p, "rund 8, car");
                        car = RundLive(carId);
                        if (car != null) yield return RuncRested(car, 10f);
                        float turned = car == null ? 0f : Mathf.DeltaAngle(yaw, car.GameObject.transform.eulerAngles.y);
                        Check("rund 8: 30 presses turn the car 30 degrees", Mathf.Abs(turned - 30f) <= 1f, $"{turned:F2} deg");
                    }
                }
            }

            // ---- nothing moves afterwards ----
            var tuned = new[] { leaning, wallId, standingId, carId }.Where(i => i != null).ToList();
            var kept = RundPoses(tuned);
            yield return Wait(10f);
            Check("rund 8: chair, wall, standing thing and car haven't moved after 10 s", RundStands(kept, out var stands) && tuned.Count == 4, stands);

            // ---- the wall comes along with its house ----
            var ids = roomIds.Concat(new[] { leaning, standingId, carId }.Where(i => i != null)).ToList();
            var before = RundPoses(roomIds);
            var anchor = before.First(x => x.Id == "st-rund8-w1");
            var held = new Outcome();
            yield return RundTakeBuilding(p, anchor.Id, middle, high, 8, "rund 8", held);
            Check("rund 8: the whole building, the moved wall with it, is in the hand", held.Ok, held.Detail);
            var now = middle;
            if (held.Ok)
            {
                yield return Tap(p, ModFlyButton.TurnRight);
                yield return RundAimBuilding(p, middle + new Vector3(8f, 0f, 0f));
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(3f);
                bool down = BuildMode.SessionOf(p)?.Building.Move == null;
                Check("rund 8: A puts the building down", down, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
                if (down)
                {
                    var stood = RundPoses(new[] { anchor.Id }).First();
                    RundCompare("rund 8: the fine tuned wall keeps its place in the house", RundCarried(before, anchor.Pos, stood.Pos, 45f));
                    now = stood.Pos + Quaternion.Euler(0f, 45f, 0f) * (middle - anchor.Pos);
                }
                else yield return Tap(p, ModFlyButton.Back);
            }
            RundKeep(8, now, ids, leaning);

            // ---- Straighten, after a reload ----
            Check("rund 8: the file is read again", UseFile(FileText()));
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 30f, "everything of section 8 after the reload");
            yield return Wait(3f);
            chair = RundLive(leaning);
            Check("rund 8: after the reload the chair still leans", Mathf.Abs(RundLean(chair) - 40f) <= 0.5f, $"{RundLean(chair):F2} deg");
            if (chair != null)
            {
                var centre = Box(chair.GameObject).center;
                yield return RundChange(p, centre, centre + new Vector3(0f, 0f, 4f), high, "rund 8, straighten", open);
                if (open.Ok)
                {
                    yield return RundTune(p, FineTune.RotationLabel, "rund 8, straighten", ready);
                    if (ready.Ok)
                    {
                        yield return Tap(p, ModFlyButton.Extra2);
                        yield return Wait(0.5f);
                        yield return RundKeepTune(p, "rund 8, straighten");
                        chair = RundLive(leaning);
                        Check("rund 8: Straighten sets the chair upright", chair != null && RundLean(chair) <= 0.1f, $"{RundLean(chair):F2} deg");
                        RundInFile(leaning, "rund 8, straighten");
                    }
                }
            }

            // ---- the toolkit's own orbit test, with our camera out of the way ----
            KitProbe.Window(p)?.Close();
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            yield return RunaToolkit("OrbitChecks");
            _rundDone = true;
        }
    }
}
