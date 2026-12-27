// Run D, the pose things remember: working things placed turned and
// turned again keep their parts together, a loose Door after a move stays there, and a picture and the size of a
// building. Every part is its own guard: one that can't run is a FAIL with its reason and the others still run.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The number the section's lines go under; past RunDWords' list, as the mission mark's.</summary>
        private const int RundPoseNumber = 13;

        private const string PoseWheelKey = "57060c28210490c4e84f2b0fa20234d4";
        private const string PoseGateKey = "b8db0da9f50c42b419bdf9cfcf403ccc";
        private const string PoseMillKey = "e86c97944c0fdb047a70e0911b5060ee";
        private const string PoseTwisterKey = "aca85e74c76d5e44ab8d2ab15ef26b3e";
        private const string PoseDoorKey = "38779c9653e8f684cab84123989672e1";
        private const string PoseShopKey = "1e6a661edbaf42444a76805dc307b2ca";

        /// <summary>The wheel's record id, for the measure after the reload.</summary>
        private string _poseWheel;

        // ------------------------------------------------------------------ placing and turning

        /// <summary>
        /// Taken and put down as player 1's step; <paramref name="done"/> gets its record's id, else a FAIL. With
        /// <paramref name="blocked"/>, the mod answering Blocked calls that and is no FAIL.
        /// </summary>
        private IEnumerator PosePlace(string key, Vector3 at, float yaw, Action<string> done, Action blocked = null)
        {
            var item = Catalogue.Find(key);
            if (item == null) { Check($"rund pose: the catalogue has {key}", false); yield break; }
            var rot = Quaternion.Euler(0f, yaw, 0f);
            bool answered = false;
            ModWorldObject o = null;
            Overlay.Take(item.Key, at + Vector3.up, rot, (r, x) => { answered = true; o = x; });
            yield return RunaWait(() => answered && (o == null || o.IsReady || o.IsHeld), 25f, "a " + item.Name);
            if (o == null || !o.IsValid) { Check($"rund pose: a {item.Name} is made", false, answered ? "the game gave nothing" : "no answer"); yield break; }
            if (!o.IsHeld) o.Hold();
            var box = o.LocalBox;
            var moved = new Outcome();
            yield return RunaMove(o, new Vector3(at.x, at.y - box.min.y + 0.05f, at.z), rot, Player(0), moved);
            if (!moved.Ok)
            {
                if (blocked != null && moved.Detail == nameof(ModRespawnResult.Blocked)) blocked();
                else Check($"rund pose: a {item.Name} is put down", false, moved.Detail);
                Overlay.Discard(o);
                yield break;
            }
            yield return Wait(1f);
            var id = Overlay.IdFor(o);
            Check($"rund pose: the {item.Name} has a record", id != null, Named(o));
            if (id != null) done(id);
        }

        /// <summary>
        /// Picked up and put down at a place and turn, as player 1's step. With <paramref name="blockedPasses"/> the mod
        /// answering Blocked is no FAIL: the result isn't Ok and its detail says so.
        /// </summary>
        private IEnumerator PoseMove(string what, string id, Vector3 at, float yaw, Outcome result, bool blockedPasses = false)
        {
            result.Ok = false;
            var o = RundLive(id);
            if (o == null) { Check($"rund pose: the {what} is picked up", false, "it isn't there"); yield break; }
            if (!o.Hold()) { Check($"rund pose: the {what} is picked up", false, Named(o)); yield break; }
            var moved = new Outcome();
            yield return RunaMove(o, at, Quaternion.Euler(0f, yaw, 0f), Player(0), moved);
            result.Detail = moved.Detail;
            if (!moved.Ok && blockedPasses && moved.Detail == nameof(ModRespawnResult.Blocked)) yield break;
            Check($"rund pose: the {what} is put down turned to {yaw:F0}", moved.Ok, moved.Detail);
            if (!moved.Ok) yield break;
            yield return Wait(1f);
            result.Ok = true;
        }

        // ------------------------------------------------------------------ the game's own script and its parts

        /// <summary>The thing's script of this class, as the class (Game Pass too); null when it has none.</summary>
        private static T PoseScript<T>(ModWorldObject o) where T : class =>
            o == null ? null : ModInterop.Components(o.GameObject, typeof(T), true).Select(c => ModInterop.As<T>(c)).FirstOrDefault(x => x != null);

        /// <summary>A private field of a game script: a field on Steam, a property of the same name on Game Pass.</summary>
        private static object PoseMember(object script, string name)
        {
            if (script == null) return null;
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var property = script.GetType().GetProperty(name, all);
            return property != null ? property.GetValue(script, null) : script.GetType().GetField(name, all)?.GetValue(script);
        }

        private static void PoseCall<T>(T script, string name, Type parameter = null, object value = null) =>
            ModInterop.Call(parameter == null ? ModInterop.Method(typeof(T), name) : ModInterop.Method(typeof(T), name, parameter),
                script, parameter == null ? new object[0] : new[] { value });

        private static string PoseNoScript(ModWorldObject o, string script) => o == null ? "it isn't there" : $"no {script} or a part of it is missing";

        // ------------------------------------------------------------------ pictures

        private IEnumerator PosePicture(string name, Vector3 from, Vector3 at)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Look("rund pose", from, at, 1.5f);
            Check($"rund pose: the camera is there for {name}", _probeCamera != null && _probeCamera.Active, "no camera: no picture");
            if (_probeCamera != null && _probeCamera.Active) yield return Shot(name);
            yield return EndCamera();
        }

        // ------------------------------------------------------------------ the Ferris wheel

        /// <summary>The wheel's axle is the stand's, and every cabin hangs where a spoke ends (the prefab's own numbers).</summary>
        private void PoseMeasure(string when, string id)
        {
            var o = RundLive(id);
            var script = PoseScript<FerrisWheel>(o);
            var wheel = ModInterop.As<Rigidbody>(PoseMember(script, "wheelRigidbody"));
            var cabins = ModInterop.Items<Rigidbody>(PoseMember(script, "kartsRigidbody"));
            if (wheel == null || cabins.Count == 0 || cabins.Any(c => c == null))
            {
                Check($"rund pose, {when}: the wheel is measured", false, PoseNoScript(o, "FerrisWheel"));
                return;
            }
            var turn = wheel.transform;
            float axle = Vector3.Angle(turn.right, o.GameObject.transform.right);
            axle = Mathf.Min(axle, 180f - axle);
            Check($"rund pose, {when}: the wheel's axle is the stand's", axle <= 1f, $"{axle:F2} deg apart");
            var wrong = new List<string>();
            string first = "";
            foreach (var cabin in cabins)
            {
                var at = Quaternion.Inverse(turn.rotation) * (cabin.transform.position - turn.position);
                float out_ = new Vector2(at.y, at.z).magnitude, angle = Mathf.Atan2(at.z, at.y) * Mathf.Rad2Deg;
                float off = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 22.5f) * 22.5f));
                var says = $"x {at.x:F3}, {out_:F2} m out, {off:F2} deg off a spoke";
                if (first == "") first = says;
                if (Mathf.Abs(at.x + 0.757f) > 0.05f || Mathf.Abs(out_ - 15.4f) > 0.15f || off > 1f) wrong.Add(says);
            }
            Check($"rund pose, {when}: the 16 cabins sit at the ends of the spokes", cabins.Count == 16 && wrong.Count == 0,
                $"{wrong.Count} of {cabins.Count} wrong; first cabin {first}; {string.Join("; ", wrong.Take(3).ToArray())}");
        }

        /// <summary>From the side, 30 degrees off the axle, so both planes show.</summary>
        private IEnumerator PoseWheelPicture(string name, string id)
        {
            var o = RundLive(id);
            var wheel = ModInterop.As<Rigidbody>(PoseMember(PoseScript<FerrisWheel>(o), "wheelRigidbody"));
            if (wheel == null) { Check($"rund pose: {name} is taken", false, PoseNoScript(o, "FerrisWheel")); yield break; }
            var hub = wheel.transform.position;
            yield return PosePicture(name, hub + Quaternion.Euler(0f, 30f, 0f) * o.GameObject.transform.right * 48f, hub);
        }

        private IEnumerator PoseFerris()
        {
            yield return PosePlace(PoseWheelKey, OnGround(_field + new Vector3(0f, 0f, 32f)), 45f, id => _poseWheel = id);
            if (_poseWheel == null) yield break;
            PoseMeasure("put down at 45", _poseWheel);
            yield return PoseWheelPicture("rund-pose-1-placed", _poseWheel);

            var at = RundLive(_poseWheel).GameObject.transform.position;
            var moved = new Outcome();
            yield return PoseMove("Ferris wheel", _poseWheel, at, 135f, moved);
            if (!moved.Ok) yield break;
            PoseMeasure("turned by 90", _poseWheel);

            var o = RundLive(_poseWheel);
            var script = PoseScript<FerrisWheel>(o);
            var wheel = ModInterop.As<Rigidbody>(PoseMember(script, "wheelRigidbody"));
            if (script == null || wheel == null) Check("rund pose: the wheel is run", false, PoseNoScript(o, "FerrisWheel"));
            else
            {
                var before = wheel.transform.rotation;
                PoseCall(script, "ToggleEnabled");
                yield return Wait(5f);
                float turned = Quaternion.Angle(before, wheel.transform.rotation);
                Check("rund pose: the wheel turns when started", turned > 20f, $"{turned:F1} deg in 5 s");
                PoseMeasure("while it turns", _poseWheel);
                PoseCall(script, "ToggleEnabled");
                yield return Wait(1f);
                PoseMeasure("stopped", _poseWheel);
                yield return PoseWheelPicture("rund-pose-3-run", _poseWheel);
            }

            var said = Overlay.Undo(Player(0), _ => true);
            var back = Quaternion.Euler(0f, 45f, 0f);
            Func<bool> turnedBack = () => RundLive(_poseWheel) != null && !RundLive(_poseWheel).IsHeld
                && Quaternion.Angle(RundLive(_poseWheel).GameObject.transform.rotation, back) < 1f;
            yield return RunaWait(turnedBack, 10f, "the undo");
            yield return Wait(1f);
            Check("rund pose: undo turns the wheel back to 45", turnedBack(), $"said '{said ?? "nothing"}'");
            PoseMeasure("after undo", _poseWheel);
        }

        // ------------------------------------------------------------------ guards: the other things that turn or slide

        private IEnumerator PoseGate()
        {
            string id = null;
            yield return PosePlace(PoseGateKey, OnGround(_field + new Vector3(-12f, 0f, 10f)), 45f, x => id = x);
            if (id == null) yield break;
            var moved = new Outcome();
            yield return PoseMove("Red Gravity Door", id, RundLive(id).GameObject.transform.position, 135f, moved);
            if (!moved.Ok) yield break;
            var o = RundLive(id);
            var script = PoseScript<AutomaticSingleDoor>(o);
            var door = ModInterop.As<Transform>(PoseMember(script, "door"));
            if (door == null) { Check("rund pose: the Red Gravity Door is opened", false, PoseNoScript(o, "AutomaticSingleDoor")); yield break; }
            var before = door.position;
            PoseCall(script, "ToggleDoor");
            yield return Wait(5f);
            var by = Quaternion.Inverse(o.GameObject.transform.rotation) * (door.position - before);
            float most = Mathf.Max(Mathf.Abs(by.x), Mathf.Max(Mathf.Abs(by.y), Mathf.Abs(by.z)));
            float rest = Mathf.Sqrt(Mathf.Max(0f, by.sqrMagnitude - most * most));
            Check("rund pose: the turned Red Gravity Door opens along its own direction", most > 0.5f && rest < 0.1f,
                $"moved {by:F2} in its own directions");
        }

        private IEnumerator PoseMill()
        {
            string id = null;
            yield return PosePlace(PoseMillKey, OnGround(_field + new Vector3(-28f, 0f, 28f)), 45f, x => id = x);
            if (id == null) yield break;
            Func<Transform> blade = () => ModInterop.As<Rigidbody>(PoseMember(PoseScript<WindMill>(RundLive(id)), "bladeRigidbody"))?.transform;
            Func<Transform, Vector3, Vector3> own = (b, way) => Quaternion.Inverse(RundLive(id).GameObject.transform.rotation) * (b.rotation * way);
            var first = blade();
            if (first == null) { Check("rund pose: the Windmill is measured", false, PoseNoScript(RundLive(id), "WindMill")); yield break; }
            var axle = own(first, Vector3.forward);
            var moved = new Outcome();
            yield return PoseMove("Windmill", id, RundLive(id).GameObject.transform.position, 135f, moved);
            if (!moved.Ok) yield break;
            var now = blade();
            if (now == null) { Check("rund pose: the turned Windmill is measured", false, PoseNoScript(RundLive(id), "WindMill")); yield break; }
            var arm = own(now, Vector3.up);
            yield return Wait(3f);
            float turned = Vector3.Angle(arm, own(now, Vector3.up)), off = Vector3.Angle(axle, own(now, Vector3.forward));
            Check("rund pose: the turned Windmill's blades turn", turned > 10f, $"{turned:F1} deg in 3 s");
            Check("rund pose: the turned Windmill's blade axle is where it was on the mill", off <= 1f, $"{off:F2} deg off");
        }

        // How much room the Twister Ride takes, turned any way.
        private const float PoseTwisterRoom = 16f;

        private static bool PoseNear(GameObject thing, Vector3 spot)
        {
            var box = Box(thing);
            var near = box.ClosestPoint(new Vector3(spot.x, box.center.y, spot.z));
            return Flat2(near, spot) < PoseTwisterRoom && Mathf.Abs(box.center.y - spot.y) < 10f;
        }

        // What the toolkit can't lift out of the way and isn't in the list: the game's own parked vehicles and other loose
        // bodies of several parts, anywhere in the room the ride takes turned any way.
        private static string PoseParked(Vector3 spot)
        {
            foreach (var c in Physics.OverlapBox(spot + Vector3.up * 8f, new Vector3(PoseTwisterRoom, 8f, PoseTwisterRoom), Quaternion.identity, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                var body = c.attachedRigidbody;
                if (body == null || body.isKinematic || c.GetComponentInParent<PlayerCharacter>() != null) continue;
                if (c.GetComponentInParent<PlayerVehicle>() != null || body.GetComponent<Joint>() != null) return body.name;
            }
            return null;
        }

        private IEnumerator PoseTwister()
        {
            string id = null;
            // Not at (28, 28): a mission spot lies there, and the move is refused. Nor where something of the world stands:
            // a taken spot is the test's fault, not the mod's. What is seen beforehand is passed over; the rest is the mod's
            // own answer, put down at 45 and then turned: Blocked either time and the next spot is tried.
            var spots = new[] { (32f, -30f), (-32f, -30f), (32f, -56f), (-32f, -56f), (0f, -56f), (52f, 0f), (-52f, 0f), (-56f, -56f), (0f, -80f), (-56f, 40f) };
            var taken = new List<string>();
            bool turned135 = false;
            foreach (var (x, z) in spots)
            {
                var spot = OnGround(_field + new Vector3(x, 0f, z));
                var there = ModWorldObjects.All.FirstOrDefault(o => o.IsValid && !o.IsScenery && o.GameObject.activeInHierarchy && PoseNear(o.GameObject, spot));
                var parked = there != null ? Named(there) : PoseParked(spot);
                if (parked != null) { taken.Add($"({x}, {z}) by {parked}"); continue; }
                bool blocked = false;
                id = null;
                yield return PosePlace(PoseTwisterKey, spot, 45f, made => id = made, () => blocked = true);
                if (blocked) { taken.Add($"({x}, {z}) Blocked when put down"); yield return Wait(1f); continue; }
                if (id == null) yield break;
                var moved = new Outcome();
                yield return PoseMove("Twister Ride", id, RundLive(id).GameObject.transform.position, 135f, moved, true);
                if (moved.Ok) { turned135 = true; break; }
                if (moved.Detail != nameof(ModRespawnResult.Blocked)) yield break;
                taken.Add($"({x}, {z}) Blocked at the turn");
                // Taken back, so that only one ride is ever there.
                yield return RunaWait(() => RundLive(id) != null && !RundLive(id).IsHeld, 10f, "the ride back in its place");
                var said = Overlay.Undo(Player(0), _ => true);
                var gone = new Outcome();
                yield return RunaWait(() => RundLive(id) == null && RunaItem(id) == null, 20f, "the ride taken back", gone);
                if (!gone.Ok) { Check("rund pose: a Twister Ride that can't be turned is taken back", false, $"said '{said ?? "nothing"}'"); yield break; }
            }
            Check("rund pose: the test has a free spot for the Twister Ride", turned135, string.Join(", ", taken.ToArray()));
            if (!turned135) yield break;
            if (taken.Count > 0) Info($"[rund] pose: taken spots passed over: {string.Join(", ", taken.ToArray())}");
            var o = RundLive(id);
            var script = PoseScript<TwisterRide>(o);
            var ride = ModInterop.As<Rigidbody>(PoseMember(script, "rideRigidbody"));
            var cars = ModInterop.Items<Rigidbody>(PoseMember(script, "carsRigidbodies"));
            var run = ModInterop.As<Behaviour>((object)script);
            if (ride == null || run == null || cars.Count == 0 || cars.Any(c => c == null))
            {
                Check("rund pose: the Twister Ride is run", false, PoseNoScript(o, "TwisterRide"));
                yield break;
            }
            Func<float[]> apart = () => cars.Select(c => Vector3.Distance(c.transform.position, ride.transform.position)).ToArray();
            var before = apart();
            var rot = ride.transform.rotation;
            // Without riders the game switches it off; switched on, it starts after 3.5 s and runs.
            run.enabled = true;
            yield return Wait(8.5f);
            float turned = Quaternion.Angle(rot, ride.transform.rotation);
            var now = apart();
            float worst = before.Select((d, i) => Mathf.Abs(d - now[i])).Max();
            run.enabled = false;
            Check("rund pose: the turned Twister Ride runs", turned > 30f, $"{turned:F1} deg from where it stood");
            Check("rund pose: its cars keep their distance from the middle", worst <= 0.1f, $"{cars.Count} cars, most {worst:F3} m");
        }

        // ------------------------------------------------------------------ a loose Door after a move stays there

        private IEnumerator PoseLooseDoor()
        {
            string id = null;
            var spot = OnGround(_field + new Vector3(12f, 0f, 10f));
            yield return PosePlace(PoseDoorKey, spot, 0f, x => id = x);
            if (id == null) yield break;
            var first = RundLive(id).GameObject.transform.position;
            var target = first + new Vector3(3f, 0f, 0f);
            var moved = new Outcome();
            yield return PoseMove("Door", id, target, 90f, moved);
            if (!moved.Ok) yield break;
            // Fixed and turned: it hangs on its hinge. Whether writing the axis made this turn the hinge's zero is only seen
            // here: if it didn't, the spring takes it back to how it was made (90 degrees off).
            yield return Wait(3f);
            var hung = RundLive(id);
            if (hung != null)
            {
                DoorState(id, "rund pose, the fixed Door put down turned");
                var leaf = hung.GameObject.transform;
                var body = hung.GameObject.GetComponent<Rigidbody>();
                float askew = Quaternion.Angle(leaf.rotation, Quaternion.Euler(0f, 90f, 0f)), away = Vector3.Distance(leaf.position, target);
                Check("rund pose: the fixed Door put down turned hangs shut where it was put", body != null && !body.isKinematic && askew <= 5f && away <= 0.3f,
                    $"kinematic {(body == null ? "no body" : body.isKinematic.ToString())}, {away:F2} m and {askew:F0} degrees off");
            }
            var o = RundLive(id);
            bool loose = o != null && Overlay.Loosen(o);
            Check("rund pose: the moved Door is let loose", loose, Named(o));
            if (!loose) yield break;
            yield return Wait(2f);
            var t = o.GameObject.transform;
            float off = Vector3.Distance(t.position, target), turn = Quaternion.Angle(t.rotation, Quaternion.Euler(0f, 90f, 0f));
            Check("rund pose: the loosened Door is at most 0.3 m from where it was put, 2 s after it was let loose", off <= 0.3f,
                $"{off:F2} m and {turn:F0} deg from where it was put, {Vector3.Distance(t.position, first):F2} m from where it was first");
        }

        // ------------------------------------------------------------------ a building

        private IEnumerator PoseBuilding(string key, string word, Vector3 at)
        {
            string id = null;
            yield return PosePlace(key, at, 0f, x => id = x);
            if (id == null) yield break;
            yield return Wait(1f);
            var o = RundLive(id);
            if (o == null) { Check($"rund pose: the {word} is there for its picture", false, "it isn't there"); yield break; }
            var box = Box(o.GameObject);
            var size = box.size;
            Info($"[rund] s:pose size: {word} is {size.x:F1} wide, {size.y:F1} high, {size.z:F1} deep (m)");
            float far = 40f + Mathf.Max(box.extents.x, box.extents.z);
            yield return PosePicture("rund-pose-building-" + word.Replace(' ', '-').ToLowerInvariant(),
                box.center + Quaternion.Euler(0f, 30f, 0f) * Vector3.back * far + Vector3.up * 12f, box.center);
        }

        // ------------------------------------------------------------------ the section

        private IEnumerator RundPoseSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund pose", at);
            if (!at.Ok) yield break;
            _poseWheel = null;
            BuildMode.CameraOf(Player(0))?.Stop();
            if (RunDWords.OnlyTwister(Words))
            {
                yield return Guard("rund pose: the Twister Ride", PoseTwister(), 240f);
                yield return EndCamera();
                _rundDone = true;
                yield break;
            }

            yield return Guard("rund pose: the Ferris wheel", PoseFerris(), 120f);
            yield return Guard("rund pose: the Red Gravity Door", PoseGate(), 60f);
            yield return Guard("rund pose: the Windmill", PoseMill(), 60f);
            yield return Guard("rund pose: the Twister Ride", PoseTwister(), 240f);
            yield return Guard("rund pose: the loose Door", PoseLooseDoor(), 60f);
            yield return EndCamera();

            // ---- save and load: this is a wheel already in somebody's world ----
            if (_poseWheel == null) Check("rund pose: the wheel is measured after a save and reload", false, "no wheel was placed");
            else
            {
                var reloaded = new Outcome();
                yield return RundWorldAgain(reloaded);
                Check("rund pose: the world loads again", reloaded.Ok, reloaded.Detail);
                if (!reloaded.Ok) yield break;
                yield return RunaField(at);
                if (!at.Ok) yield break;
                BuildMode.CameraOf(Player(0))?.Stop();
                var loaded = new Outcome();
                yield return RundAllLive(new List<string> { _poseWheel }, loaded);
                Check("rund pose: the wheel loads after a save and reload", loaded.Ok, loaded.Detail);
                if (loaded.Ok)
                {
                    PoseMeasure("after a save and reload", _poseWheel);
                    yield return Guard("rund pose: the reloaded wheel's picture", PoseWheelPicture("rund-pose-5-reload", _poseWheel), 30f);
                }
            }

            yield return Guard("rund pose: the Small Clothes Shop",
                PoseBuilding(PoseShopKey, "Small Clothes Shop", OnGround(_field + new Vector3(-32f, 0f, -30f))), 60f);
            yield return EndCamera();
            _rundDone = true;
        }
    }
}
