// Run C, section 6: a vehicle put down, painted, "Another one" and "Park here" through build
// mode's own calls with undo and redo of each, one on a slope, one refused over deep water, and a hitched trailer's
// tractor picked up. Boats on water are section 9's.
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
        private List<MapItem> RuncRecords(string key)
        {
            _store.Flush();
            return RunaRecords().Where(r => r.Key == key).ToList();
        }

        private static Vector3 RuncPos(MapItem r) => new Vector3(r.Pos[0], r.Pos[1], r.Pos[2]);

        /// <summary>
        /// Taken as the Build menu takes it, carried, and put down where the player looks with Use. Null in
        /// <paramref name="got"/> when there's no one new record and live vehicle after it.
        /// </summary>
        private IEnumerator RuncTake(ModPlayer p, string name, Vector3 target, List<RuncCar> got)
        {
            var item = Item(name);
            var before = RunaIds();
            yield return FlyTo(p, target + new Vector3(0f, 3f, -9f));
            yield return LookAt(p, target);
            BuildMode.Take(p, item.Key);
            yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject h && h.IsHeld, 25f, "a " + name + " in the hand");
            if (BuildMode.HeldBy(p) == null) { Check($"runc build: a {name} is carried", false, NotifyText(LocalPc(), "Upper center")); got.Add(null); yield break; }
            yield return PutNew(p, target);
            var ids = RunaIds().Where(i => !before.Contains(i)).ToList();
            var o = ids.Count == 1 ? RuncLive(ids[0]) : null;
            if (o == null)
            {
                Check($"runc build: the {name} is put down, with one new record", false, $"{ids.Count} new records; '{NotifyText(LocalPc(), "Upper center")}'");
                got.Add(null);
                yield break;
            }
            yield return RuncRested(o, 10f);
            var rec = RunaItem(ids[0]);
            RuncSafe("putting down a " + name);
            got.Add(new RuncCar
            {
                Object = o, Id = ids[0], Key = item.Key, Name = name, GoName = o.GameObject.name,
                Spot = RuncPos(rec), Last = o.GameObject.transform.position,
            });
        }

        /// <summary>So many records of this car and so many of it in the world.</summary>
        private void RuncState(string step, RuncCar car, int records, int inWorld)
        {
            int n = RuncRecords(car.Key).Count;
            Check($"runc build, {step}: {records} record(s) of the {car.Name}", n == records, $"{n}");
            RuncCount("build, " + step, car, inWorld);
            RuncSafe(step);
        }

        private IEnumerator RuncBuild()
        {
            yield return RuncBuildSteps();
            if (_catStop != null) yield break;
            yield return RuncSloped();
            if (_catStop != null) yield break;
            yield return RuncTooDeep();
            if (_catStop != null) yield break;
            yield return RuncHitched();
            if (_catStop != null) yield break;
            yield return RuncUndoFar();
        }

        /// <summary>"Park here", then undone from more than 400 m away, where neither place is loaded.</summary>
        private IEnumerator RuncUndoFar()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Hatchback", OnGround(_field + new Vector3(0f, 0f, 8f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            var p = Player(0);
            var spot = car.Spot;
            var t = car.Object.GameObject.transform;
            RuncMoveBody(t, t.position + new Vector3(0f, 0.3f, 8f), Vector3.zero);
            yield return Wait(0.5f);
            yield return RuncRested(car.Object, 10f);
            var parked = t.position;
            car.Last = parked;
            string why = Overlay.ParkHere(car.Object, p);
            yield return Wait(1f);
            var rec = RuncRecords(car.Key).FirstOrDefault();
            Check("runc far undo: parked 8 m on", why == null && rec != null && Vector3.Distance(RuncPos(rec), parked) < 0.1f, why ?? "record not there");
            if (why != null) yield break;

            yield return GoHome(at);
            if (!at.Ok) { Check("runc far undo: home is reached", false, at.Detail); yield break; }
            yield return RuncAwait(car, 0, 30f, "with everybody gone");
            float away = Flat2(LocalPc().GetPlayerTransform().position, spot);
            Check("runc far undo: the player is over 400 m away and it isn't there", away > 400f && RuncFind(car).Count == 0, $"{away:F0} m, {RuncFind(car).Count} there");
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(2f);
            rec = RuncRecords(car.Key).FirstOrDefault();
            Check("runc far undo: the undo is taken and the old spot is its spot again", done.Ok && rec != null && Vector3.Distance(RuncPos(rec), spot) < 0.1f,
                $"'{done.Detail}', record {(rec == null ? "gone" : Vector3.Distance(RuncPos(rec), spot).ToString("F2") + " m from it")}");
            RuncCount("far undo, from away", car, 0);
            yield return RuncGo(spot, "the old spot", at);
            if (!at.Ok) yield break;
            yield return RuncAwait(car, 1, 40f, "at the old spot");
            yield return Wait(3f);
            RuncCount("far undo, come back", car, 1);
            float off = Vector3.Distance(car.Last, spot);
            Check("runc far undo: one is at the old spot", off < 2f && !Overlay.AwayFromSpot(car.Id), $"{off:F2} m off");
            RuncSafe("the undo from far away");
            _runcBuildParts++;
            _runcDone = _runcBuildParts == 5;
        }

        private int _runcBuildParts;

        private IEnumerator RuncBuildSteps()
        {
            _runcBuildParts = 0;
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncTake(p, "Hatchback", OnGround(_field + new Vector3(-6f, 0f, 9f)), got);
            var car = got[0];
            if (car == null) yield break;
            RuncState("put down", car, 1, 1);
            var spot = car.Spot;
            var paint = car.Object?.GameObject.GetComponentInChildren<PlayerVehicleCustomizeColour>(true);
            var own = paint == null ? default(Color32) : (Color32)paint.GetPrimaryColour();

            // ---- paint ----
            if (car.Object != null)
                using (Overlay.Step(p, "painted")) Overlay.SetColour(car.Object, 1, RuncPaint);
            yield return Wait(1f);
            Func<string> colour = () => RunbColour(RuncLive(car.Id));
            Check("runc build: it takes a colour", colour() == RuncPaint, colour());
            RuncState("painted", car, 1, 1);

            // ---- "Another one" ----
            var second = OnGround(_field + new Vector3(4f, 0f, 9f));
            var ids = RunaIds();
            yield return FlyTo(p, second + new Vector3(0f, 3f, -9f));
            yield return LookAt(p, second);
            BuildMode.NoAgain = false;
            BuildMode.Take(p, car.Key);
            yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject h && h.IsHeld, 25f, "a second Hatchback in the hand");
            yield return PutNew(p, second);
            yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject h && h.IsHeld, 25f, "another one by itself");
            var next = BuildMode.HeldBy(p);
            Check("runc build: another one comes by itself", next != null, NotifyText(LocalPc(), "Upper center"));
            yield return Shot("runc-build-another");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1.5f);
            BuildMode.NoAgain = true;
            var added = RunaIds().Where(i => !ids.Contains(i)).ToList();
            Check("runc build: Back takes the one in the hand away again", BuildMode.HeldBy(p) == null && added.Count == 1 && (next == null || !next.IsValid),
                $"held {Named(BuildMode.HeldBy(p))}, {added.Count} new record(s)");
            if (added.Count != 1 || RuncLive(added[0]) == null) yield break;
            string secondId = added[0];
            yield return RuncRested(RuncLive(secondId), 10f);
            RuncState("another one put down", car, 2, 2);

            // ---- "Park here" ----
            var o = RuncLive(car.Id);
            if (o == null) { Check("runc build: the first one is still there", false); yield break; }
            var t = o.GameObject.transform;
            RuncMoveBody(t, t.position + new Vector3(-4f, 0.3f, 0f), Vector3.zero);
            yield return Wait(0.5f);
            yield return RuncRested(o, 10f);
            var parked = t.position;
            Check("runc build: 4 m off it reads as away", Overlay.AwayFromSpot(car.Id), $"{Vector3.Distance(parked, spot):F2} m");
            string why = Overlay.ParkHere(o, p);
            yield return Wait(1f);
            var rec = RuncRecords(car.Key).FirstOrDefault(r => r.Id == car.Id);
            Check("runc build: Park here makes this its spot", why == null && rec != null && Vector3.Distance(RuncPos(rec), parked) < 0.1f && !Overlay.AwayFromSpot(car.Id),
                why ?? $"record {(rec == null ? "gone" : Vector3.Distance(RuncPos(rec), parked).ToString("F2") + " m from it")}");
            RuncState("parked", car, 2, 2);
            if (_catStop != null) yield break;

            // ---- back and forth ----
            Func<Vector3, bool> spotIs = v => RuncRecords(car.Key).FirstOrDefault(r => r.Id == car.Id) is MapItem r && Vector3.Distance(RuncPos(r), v) < 0.1f;
            foreach (var (undo, what, records, painted, place) in new[]
                {
                    (true, "undo park", 2, true, spot), (true, "undo another one", 1, true, spot), (true, "undo paint", 1, false, spot),
                    (false, "redo paint", 1, true, spot), (false, "redo another one", 2, true, spot), (false, "redo park", 2, true, parked),
                })
            {
                var done = new Outcome();
                yield return RunaStep(p, undo, done);
                Check($"runc build: {what} is taken", done.Ok, done.Detail);
                yield return RunaWait(() => RuncFind(car).Count == records, 25f, what);
                yield return Wait(1f);
                RuncState(what, car, records, records);
                Check($"runc build, {what}: the colour is {(painted ? "the new one" : "its own")}", colour() == (painted ? RuncPaint : "-"), colour());
                var shown = RuncLive(car.Id)?.GameObject.GetComponentInChildren<PlayerVehicleCustomizeColour>(true);
                Check($"runc build, {what}: the game's paint on it agrees", shown != null && RunbNear(shown.GetPrimaryColour(), painted ? (Color32)RunbRgb(RuncPaint) : own, 6),
                    shown == null ? "no paint" : RunbHex(shown.GetPrimaryColour()));
                Check($"runc build, {what}: its spot is {(place == parked ? "where it was parked" : "where it was first put")}", spotIs(place));
                if (_catStop != null) yield break;
            }
            _runcBuildParts++;
        }

        /// <summary>Ground between 8 and 20 degrees, with the same all round it, near a place.</summary>
        private static Vector3? RuncSlopeNear(Vector3 round, float half, out float degrees, out Vector3 downhill)
        {
            degrees = 0f;
            downhill = Vector3.forward;
            int layers = LayerMask.GetMask("Terrain", "World", "WorldLarge");
            Func<float, float, RaycastHit?> down = (x, z) => Physics.Raycast(new Vector3(x, 300f, z), Vector3.down, out var hit, 400f, layers, QueryTriggerInteraction.Ignore)
                ? hit : (RaycastHit?)null;
            for (float r = 8f; r <= half; r += 4f)
                for (float a = 0f; a < 360f; a += 360f / Mathf.Max(8f, r / 2f))
                {
                    var at = round + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    var middle = down(at.x, at.z);
                    if (middle == null || middle.Value.point.y < SeaRules.Sea + 1f) continue;
                    float angle = Vector3.Angle(middle.Value.normal, Vector3.up);
                    if (angle < 8f || angle > 20f) continue;
                    bool even = new[] { new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 3f), new Vector2(0f, -3f) }.All(d =>
                        down(at.x + d.x, at.z + d.y) is RaycastHit h && Vector3.Angle(h.normal, middle.Value.normal) < 6f);
                    if (!even || Physics.CheckBox(middle.Value.point + Vector3.up * 2.8f, new Vector3(3f, 1.2f, 3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    degrees = angle;
                    downhill = Flat(middle.Value.normal);
                    return middle.Value.point;
                }
            return null;
        }

        /// <summary>A picture of it from one side, with the fly camera of its own.</summary>
        private IEnumerator RuncSide(string picture, GameObject go, Vector3 side)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            var box = Box(go);
            var from = box.center + side.normalized * (Mathf.Max(box.size.x, box.size.z) * 1.2f + 5f) + Vector3.up * 1.2f;
            yield return Look("runc", from, box.center, 1.5f);
            yield return Shot(picture);
            yield return EndCamera();
        }

        private IEnumerator RuncSloped()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var spot = RuncSlopeNear(_field, 120f, out float degrees, out var downhill);
            if (spot == null)
            {
                var shore = Shores[0];
                yield return RuncGo(OnGround(new Vector3(shore.x, 30f, shore.y) + Forward(shore.z) * 30f), "the shore's slope", at);
                if (!at.Ok) yield break;
                spot = RuncSlopeNear(new Vector3(shore.x, 0f, shore.y) + Forward(shore.z) * 30f, 100f, out degrees, out downhill);
            }
            else yield return RuncGo(spot.Value, "the slope", at);
            Check("runc build: a slope of 8 to 20 degrees is found", spot != null);
            if (spot == null || !at.Ok) yield break;
            Info($"[runc] slope: {degrees:F1} degrees at {spot.Value:F1}");
            var got = new List<RuncCar>();
            // Nose uphill, put down level just over the ground.
            yield return RuncPut("Hatchback", spot.Value + Vector3.up * 0.7f, Quaternion.LookRotation(-downhill).eulerAngles.y, false, got);
            var car = got[0];
            if (car == null) yield break;
            yield return Wait(5f);
            if (!car.Object.IsValid) { Check("runc build: the car is there on the slope", false); yield break; }
            var t = car.Object.GameObject.transform;
            float off = Vector3.Distance(t.position, car.Spot), lean = Vector3.Angle(t.up, Vector3.up), moving = t.GetComponent<Rigidbody>()?.velocity.magnitude ?? 0f;
            Check("runc build: on the slope it settles where it was put, upright", off < 1.5f && t.up.y > 0.7f && moving < 0.3f,
                $"{off:F2} m off, leaning {lean:F1} of {degrees:F1} degrees, {moving:F2} m/s, away {Overlay.AwayFromSpot(car.Id)}");
            RuncCount("build, on a slope", car, 1);
            yield return RuncSide("runc-slope", car.Object.GameObject, Vector3.Cross(Vector3.up, downhill));
            RuncSafe("the slope");
            _runcBuildParts++;
        }

        private IEnumerator RuncTooDeep()
        {
            var at = new Outcome();
            var water = new List<Vector3>();
            yield return RuncShore(at, water);
            if (!at.Ok) yield break;
            var shore = Shores[0];
            var beach = OnGround(new Vector3(shore.x, 30f, shore.y) + Forward(shore.z) * 8f);
            var item = Item("Hatchback");
            var rot = Quaternion.Euler(0f, shore.z, 0f);
            bool answered = false;
            ModWorldObject o = null;
            Overlay.Take(item.Key, beach + Vector3.up, rot, (r, x) => { answered = true; o = x; });
            yield return RunaWait(() => answered && (o == null || o.IsReady || o.IsHeld), 25f, "a Hatchback by the shore");
            if (o == null || !o.IsValid) { Check("runc build: a car is made by the shore", false); yield break; }
            if (!o.IsHeld) o.Hold();
            var over = water[0] + Vector3.up;
            string why = Overlay.VehicleProblem(o, over, rot);
            var moved = new Outcome();
            yield return RunaMove(o, over, rot, Player(0), moved);
            Check("runc build: a car isn't put down over deep water, and the line says why", !moved.Ok && why == "The water is too deep here.",
                $"put {moved.Ok}, '{why ?? "no reason"}'");
            if (o.IsValid) Overlay.Discard(o);
            yield return Wait(1f);
            Check("runc build: nothing of it is left or written down", RuncRecords(item.Key).Count == 0 && NewOnes().Count == 0, $"{RuncRecords(item.Key).Count} records, {NewOnes().Count} there");
            RuncSafe("the deep water");
            _runcBuildParts++;
        }

        private IEnumerator RuncHitched()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var spot = OnGround(_field + new Vector3(0f, 0f, 14f));
            var got = new List<RuncCar>();
            yield return RuncPut("Tractor", spot, 0f, false, got);
            var tractor = got[0];
            if (tractor == null) yield break;
            yield return RuncPut("Tractor Trailer", OnGround(spot - Vector3.forward * 7f), 0f, false, got);
            var trailer = got[1];
            if (trailer == null) yield break;
            yield return RuncHitch(tractor, trailer);
            var part = trailer.Object.GameObject.GetComponentInChildren<PlayerVehicleTrailerConnectorPart>(true);
            Check("runc build: the trailer is hitched", part != null && part.IsConnected());
            if (part == null) yield break;
            bool held = tractor.Object.Hold();
            yield return Wait(1f);
            Check("runc build: picking the tractor up unhitches the trailer, which stays",
                held && trailer.Object.IsValid && !part.IsConnected() && trailer.Object.GameObject.GetComponentInChildren<ConfigurableJoint>(true) == null,
                $"held {held}, trailer there {trailer.Object.IsValid}, hitched {trailer.Object.IsValid && part.IsConnected()}");
            tractor.Object.CancelHold();
            yield return Wait(2f);
            RuncCount("build, tractor picked up and let go", tractor, 1);
            RuncCount("build, trailer after it", trailer, 1);
            RuncSafe("the hitched trailer");
            _runcBuildParts++;
        }
    }
}
