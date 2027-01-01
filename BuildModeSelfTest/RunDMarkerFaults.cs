// s:marker 11, from the review of 0.4.0: undo of a marker somebody stands in, a ring flown backwards and stood in, the size
// rows, a press on ground seen through a marker, and a driver in a marker (the log line that Game Pass is checked by).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // Where the hips are, which is all a marker sees of somebody on foot.
        private static string MkHips(ModPlayer p) => MarkerWatch.Middle(p, out var at) ? $"hips at {at.X:F2} {at.Y:F2} {at.Z:F2}" : "no body";

        private IEnumerator MkFaults(ModPlayer p)
        {
            yield return MkHandEmpty(p);
            // Part 10 ends out at sea, where nothing planted on the open ground is built.
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            var at = OnGround(_mkAt + new Vector3(0f, 0f, -20f));
            // Where the ring is put by hand further down, a quarter of it in the ground.
            Vector3 ring = at + new Vector3(10f, -2f, 0f);
            var records = new StringBuilder();
            var lamp = Shapes.Find(Shapes.LampRound).Sizes[0];
            RundLine(records, "mk-f-box", Shapes.MarkerBox, at, 0f, 4f, 3f, 4f, "blue");
            RundLine(records, "mk-f-lamp", Shapes.LampRound, ring + new Vector3(6f, 5.5f, 0f), 0f, lamp[0], lamp[1], lamp[2]);
            var ready = new Outcome();
            yield return RundPlant("marker 11", records, ready);
            if (!ready.Ok) yield break;
            yield return Wait(2f);

            // Sizes: a football pitch, one step a change, and the window stays.
            var middle = at + new Vector3(0f, 1.5f, -2f);
            yield return MkWindow(p, "mk-f-box", middle + new Vector3(0f, 1f, -7f), middle, "marker 11, the box");
            MkRows(p, "marker 11: a box has three sizes", new[] { "Width", "Length", "Height" }, new[] { "Size" });
            int steps = Overlay.UndoCount(p);
            Check("marker 11: the width is taken", KitProbe.Slide(p, "Width", 100f), Rows(p));
            yield return Wait(1.5f);
            Check("marker 11: the window is still there", KitProbe.Window(p) != null);
            Check("marker 11: the length is taken", KitProbe.Slide(p, "Length", 60f), Rows(p));
            yield return Wait(1.5f);
            _store.Flush();
            var size = RunaItem("mk-f-box")?.Size;
            SkSays("marker 11: 100 by 60 m", size != null && size[0] == 100f && size[2] == 60f && Overlay.UndoCount(p) == steps + 2
                ? null : $"{(size == null ? "gone" : string.Join(" ", size.Select(v => v.ToString()).ToArray()))}, {Overlay.UndoCount(p) - steps} steps");
            yield return MkClose(p);
            var step = new Outcome();
            for (int i = 0; i < 2; i++)
            {
                yield return RunaStep(p, true, step);
                yield return Wait(2f);
            }
            size = RunaItem("mk-f-box")?.Size;
            SkSays("marker 11: two undos give the size back", step.Ok && size != null && size[0] == 4f && size[2] == 4f ? null : step.Detail);

            // A press on the ground seen through the box is the ground's; with nothing behind it the box's.
            yield return RundCamera(p, at + new Vector3(0f, 4f, -7f), at, "marker 11, the ground through the box");
            yield return Wait(0.8f);
            SkSays("marker 11: ground seen through a marker isn't the marker", MkPointed(p) != RundLive("mk-f-box") ? null : "the box is pointed at");
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            SkSays("marker 11: X there opens nothing", KitProbe.Window(p) == null ? null : KitProbe.Window(p).Title);
            yield return MkClose(p);
            yield return RundCamera(p, at + new Vector3(0f, 0.5f, -7f), at + new Vector3(0f, 2.5f, 0f), "marker 11, the sky through the box");
            yield return Wait(0.8f);
            SkSays("marker 11: against the sky it is", MkPointed(p) == RundLive("mk-f-box") ? null : $"pointed at {Named(MkPointed(p))}");

            // Deleted while the character stands in it, and brought back.
            BuildMode.CameraOf(p)?.Stop();
            yield return StandUp(LocalPc(), at, at + Vector3.forward);
            BuildMode.Start(p);
            yield return Wait(1.5f);
            KitProbe.Window(p)?.Close();
            var box = RundLive("mk-f-box");
            bool deleted = false;
            if (box != null)
                using (Overlay.Step(p, "Box marker deleted")) deleted = Overlay.Delete(box);
            yield return Wait(1f);
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("marker 11: undo brings it back round the character", deleted && step.Ok && RundLive("mk-f-box") != null ? null : $"deleted {deleted}, {step.Detail}");

            // The ring, put on the ground by hand and walked through.
            var ready2 = new Outcome();
            yield return RundHold(p, Shapes.MarkerRing, ready2);
            if (!ready2.Ok) yield break;
            var spot = at + new Vector3(10f, 0f, 0f);
            var made = new List<string>();
            yield return MkPut(p, Shapes.MarkerRing, spot + new Vector3(0f, 5f, -10f), spot, "marker 11, a ring on the ground", made);
            yield return MkHandEmpty(p);
            string ringId = made.FirstOrDefault();
            var live = ringId == null ? null : RundLive(ringId);
            bool set = live != null && Overlay.EditMarker(live, p, "changed", r => MarkerSpec.SetDoes(r, MarkerSpec.Switch))
                && Overlay.SetLinks(ringId, new[] { "mk-f-lamp" }, p);
            Check("marker 11: the ring switches the lamp", set);
            if (!set) yield break;
            ring = RundPoint(RunaItem(ringId).Pos);
            var face = Flat(live.GameObject.transform.forward).normalized;

            // A picture, in Build Mode where the ring is seen: the character beside it.
            var side = new Vector3(face.z, 0f, -face.x);
            BuildMode.CameraOf(p)?.Stop();
            yield return StandUp(LocalPc(), OnGround(ring + side * 5f), OnGround(ring + side * 5f) - face);
            BuildMode.Start(p);
            yield return Wait(1.5f);
            KitProbe.Window(p)?.Close();
            yield return RundCamera(p, ring - face * 13f + Vector3.up * 5f, ring + Vector3.up * 3f, "marker 11, the ring on the ground");
            yield return Wait(1f);
            yield return Shot("rund-marker-10");
            BuildMode.CameraOf(p)?.Stop();

            var through = new List<Visit>();
            var said = new List<string>();
            Action<Visit> seen = v =>
            {
                through.Add(v);
                Info($"[rund] marker 11, visit {v}, {MkHips(p)}");
            };
            string Through() => $"[{string.Join(", ", through.Select(v => v.ToString()).ToArray())}], {MkHips(p)}, ring at {ring.x:F2} {ring.y:F2} {ring.z:F2}";
            EventHandler<LogEventArgs> hear = (sender, line) =>
            {
                var text = line.Data?.ToString() ?? "";
                if (text.StartsWith("[markers] ", StringComparison.Ordinal)) said.Add(text);
            };
            MarkerWatch.Visited += seen;
            MapOverlay.Plugin.L.LogEvent += hear;
            try
            {
                Vector3 front = OnGround(ring - face * 5f), behind = OnGround(ring + face * 3f);
                yield return StandUp(LocalPc(), front, behind);
                yield return Wait(1f);
                through.Clear();
                bool on = Overlay.IsSwitchOn("mk-f-lamp");
                yield return WalkTowards(behind, 8f);
                yield return Wait(2f);
                SkSays("marker 11: a walk through the ring is one pass, forward", through.Count == 1 && through[0].Forward ? null : Through(), Through());
                SkSays("marker 11: and switches the lamp", Overlay.IsSwitchOn("mk-f-lamp") != on ? null : "the lamp stayed");
                through.Clear();
                on = Overlay.IsSwitchOn("mk-f-lamp");
                yield return WalkTowards(front, 8f);
                yield return Wait(2f);
                SkSays("marker 11: the walk back is told as backwards", through.Count == 1 && !through[0].Forward ? null : Through(), Through());
                SkSays("marker 11: and switches nothing", Overlay.IsSwitchOn("mk-f-lamp") == on ? null : "the lamp went over");
                through.Clear();
                yield return StandUp(LocalPc(), ring + Vector3.up * 2f, ring + Vector3.up * 2f + face);
                yield return Wait(8f);
                SkSays("marker 11: standing in the ring's plane is one pass at most", through.Count <= 1 ? null : $"{through.Count} passes", $"{through.Count} passes");

                // A car in the box, and the character at its wheel.
                yield return StandUp(LocalPc(), at + new Vector3(0f, 0f, -8f), at);
                var item = Item("Hatchback");
                bool answered = false;
                ModWorldObject car = null;
                Overlay.Take(item.Key, at + Vector3.up, Quaternion.identity, (r, x) => { answered = true; car = x; });
                yield return RunaWait(() => answered && (car == null || car.IsReady || car.IsHeld), 25f, "a car");
                if (car == null || !car.IsValid) { Check("marker 11: a car is made", false); yield break; }
                if (!car.IsHeld) car.Hold();
                var moved = new Outcome();
                yield return RunaMove(car, at + Vector3.up * (0.05f - car.LocalBox.min.y), Quaternion.identity, p, moved);
                yield return Wait(2f);
                var seat = moved.Ok ? car.GameObject.GetComponent<PlayerVehicle>()?.GetActionEnterExitInteract() : null;
                if (seat == null) { Check("marker 11: the car stands in the box with a seat", false, moved.Detail); Overlay.Discard(car); yield break; }
                said.Clear();
                seat.RequestEnter(LocalPc());
                yield return RunaWait(() => car.IsInUse, 4f, "a player in the car");
                yield return Wait(2f);
                var body = car.GameObject.GetComponent<Rigidbody>() ?? car.GameObject.GetComponentInChildren<Rigidbody>();
                if (body != null) Info($"[rund] marker 11: the car's centre of mass is {body.worldCenterOfMass.y - at.y:F2} m over the ground");
                SkSays("marker 11: the log says the player drives", said.Any(l => l.EndsWith("is in a Vehicle as driver", StringComparison.Ordinal)) ? null
                    : $"[{string.Join(" | ", said.ToArray())}], in the car {car.IsInUse}");
                LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
                yield return RunaWait(() => !car.IsInUse, 5f, "the player to leave the car");
                yield return Wait(1f);
                Overlay.Delete(car);
            }
            finally
            {
                MarkerWatch.Visited -= seen;
                MapOverlay.Plugin.L.LogEvent -= hear;
            }
            yield return StandUp(LocalPc(), _field + Vector3.up, _field + Vector3.forward);
            BuildMode.Start(p);
            yield return Wait(1f);
            KitProbe.Window(p)?.Close();
        }
    }
}
