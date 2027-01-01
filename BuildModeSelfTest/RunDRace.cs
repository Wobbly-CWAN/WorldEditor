// s:race, the race track's test map. race.wobblymap and
// race-line.tsv come from the folder named by [SelfTest] TestMaps. A Lua pack counts the things by tag and hears who comes
// into a checkpoint. Then a sports car stands at each car place, goes through each checkpoint box at 56 m/s with collisions
// off, and is driven two laps through the game's own input step. There is no race script here, so point 6 isn't run, and
// nothing is said about order, backwards or vehicle changes. Pictures "rund-race-*" at 1280 x 720. No performance is measured.
// s:racelap: the map and one lap to checkpoint 1 again, without the places, the boxes and the pictures.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string RaceMain = @"local things = use('mapoverlay.things')

modes.register{ id = 'hear', on_start = function()
  for _, tag in ipairs({ 'checkpoint', 'start', 'back', 'change', 'podium', 'flag' }) do
    print('shr count|' .. tag .. '|' .. #things.tagged(tag))
  end
  for _, place in ipairs(things.tagged('start')) do
    if place.number == 1 then
      local v = place.values
      print('shr values|' .. tostring(v.circuit) .. '|' .. tostring(v.laps) .. '|' .. tostring(v.vehicle) .. '|' .. type(v.laps))
    end
  end
  for _, checkpoint in ipairs(things.tagged('checkpoint', 'area')) do
    checkpoint.area.entered:connect(function() print('shr cp|' .. checkpoint.number) end)
  end
  print('shr ready|1')
end }
";

        private struct RacePoint { internal float S, Speed; internal Vector3 At; internal int Last; }

        private static GameObject _raceDriven;
        private static float _raceAccel, _raceSteer;

        private static void RaceInput(PlayerVehicleRoadMovement __instance, ref VehicleRoadInput __0)
        {
            if (_raceDriven == null || __instance == null || __instance.gameObject != _raceDriven) return;
            __0 = new VehicleRoadInput { acceleration = _raceAccel, steering = _raceSteer };
        }

        private IEnumerator RundRaceSection()
        {
            var folder = BindConfig("SelfTest", "TestMaps", "", "s:testmaps and s:race: the folder with the test maps and race-line.tsv.").Value.Trim();
            string map = Path.Combine(folder, "race.wobblymap"), line = Path.Combine(folder, "race-line.tsv");
            Check("race: the map and the line are in the folder named by TestMaps", File.Exists(map) && File.Exists(line), $"'{folder}'");
            if (!File.Exists(map) || !File.Exists(line)) yield break;
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var h = new Hearing { Main = RaceMain };
            var harmony = new Harmony("cwan.buildmodeselftest.race");
            try { yield return RaceRun(File.ReadAllText(map), RaceLine(line), h, harmony); }
            finally
            {
                _raceDriven = null;
                harmony.UnpatchSelf();
                h.Stop();
                foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
                RundDestroyQuiet("race");
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private static List<RacePoint> RaceLine(string path) => File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0).Select(l =>
        {
            var v = l.Split('\t').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            return new RacePoint { S = v[0], At = new Vector3(v[1], v[2], v[3]), Speed = v[5], Last = (int)v[6] };
        }).ToList();

        private IEnumerator RaceRun(string text, List<RacePoint> line, Hearing h, Harmony harmony)
        {
            var at = new Outcome();
            yield return RundOpenGround("race", at);
            if (!at.Ok) yield break;
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("race").Clear);

            // 1: the map, and what a script finds in it.
            var parsed = MapFile.Parse(text);
            var file = parsed.Items.ToList();
            bool used = UseFile(text);
            yield return Wait(3f);
            Check("race 1: 131 records, none unreadable", used && file.Count == 131 && parsed.UnreadableCount == 0 && RunaRecords().Count == 131,
                $"saved {used}, {file.Count} in the file, {parsed.UnreadableCount} unreadable, {RunaRecords().Count} loaded");
            yield return HearStart("race 1", null, who => true, h);
            if (!h.Ok || !h.Pack) { Check("race 1: the counting pack runs", false, h.All()); yield break; }
            foreach (var (tag, count) in new[] { ("checkpoint", 23), ("start", 8), ("back", 21), ("change", 2), ("podium", 1), ("flag", 46) })
                Check($"race 1: things.tagged('{tag}') finds {count}", h.Lines($"count|{tag}|").SequenceEqual(new[] { $"count|{tag}|{count}" }),
                    string.Join(", ", h.Lines($"count|{tag}|").ToArray()));
            var values = h.Lines("values|").Select(l => l.Split('|')).ToList();
            Check("race 1: start 1 has circuit, laps 2 as a number and the sports car",
                values.Count == 1 && values[0][1] == "true" && values[0][2].StartsWith("2", StringComparison.Ordinal) && values[0][3] == "sports_car" && values[0][4] == "number",
                h.All());

            harmony.Patch(AccessTools.Method(typeof(PlayerVehicleRoadMovement), "SimulateVehicleInput"),
                prefix: new HarmonyMethod(typeof(SelfTest), nameof(RaceInput)));
            if (Words.Contains(RunDWords.RaceLap)) yield return Guard("race 3: one lap", RaceDrive(file, line, h, 24), 900f);
            else
            {
                yield return Guard("race 2: car places", RacePlaces(file), 700f);
                yield return Guard("race 5: through the boxes", RaceBoxes(file, h), 300f);
                yield return Guard("race 3: two laps", RaceDrive(file, line, h, 47), 900f);
                yield return Guard("race 7: pictures", RacePictures(file, line), 500f);
            }
            _rundDone = true;
        }

        private static string RaceKind => MapOverlay.Kinds.KeyOf("sports_car");

        private static Vector3 RaceForward(MapItem r) => RundRot(r.Rot) * Vector3.forward;

        /// <summary>The character beside this place, so that the ground there is loaded.</summary>
        private IEnumerator RaceGoTo(Vector3 place, Vector3 beside, Outcome result)
        {
            result.Ok = true;
            var pc = LocalPc();
            if (Vector3.Distance(Flat2D(pc.GetPlayerTransform().position), Flat2D(place)) < 60f) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Travel(beside.x, beside.z, () => Ground(beside.x, beside.z), result);
        }

        private IEnumerator RaceCar(string what, Vector3 at, Quaternion rotation, List<GameObject> got)
        {
            GameObject car = null;
            yield return SpawnRaw("race", RaceKind, at, rotation, go => car = go);
            Check($"{what}: a sports car comes", car != null && car.GetComponent<PlayerVehicle>() != null);
            got.Add(car);
        }

        private IEnumerator RaceSit(string what, GameObject car, Outcome result)
        {
            var vehicle = car.GetComponent<PlayerVehicle>();
            var pc = LocalPc();
            vehicle.GetActionEnterExitInteract().RequestEnter(pc);
            yield return Until(() => vehicle.GetDriverPlayerController() == pc, 5f, result);
            Check($"{what}: the player is at the wheel", result.Ok);
            yield return Wait(1f);
        }

        // 2: a car at each start, back and change place.
        private IEnumerator RacePlaces(List<MapItem> file)
        {
            var places = file.Where(r => r.Tags?[0] == "start" || r.Tags?[0] == "back" || r.Tags?[0] == "change").ToList();
            Check("race 2: 31 car places", places.Count == 31, places.Count.ToString());
            var wrong = new List<string>();
            foreach (var r in places)
            {
                string what = $"{r.Tags[0]} {MarkerSpec.Number(r)}";
                var spot = RundPoint(r.Pos);
                var right = RundRot(r.Rot) * Vector3.right;
                var there = new Outcome();
                yield return RaceGoTo(spot, spot + right * 9f, there);
                if (!there.Ok) { wrong.Add(what + " not reached"); continue; }
                var got = new List<GameObject>();
                yield return RaceCar("race 2, " + what, spot + Vector3.up * 0.3f, RundRot(r.Rot), got);
                if (got[0] == null) { wrong.Add(what + " no car"); continue; }
                yield return Wait(2f);
                var t = got[0].transform;
                float far = Vector3.Distance(Flat2D(t.position), Flat2D(spot)), up = t.position.y - spot.y;
                string row = $"{far:F2} m aside, {up:F2} m up, up.y {t.up.y:F2}";
                Info($"[race] place {what}: {row}");
                if (far > 1f || Mathf.Abs(up) > 1f || t.up.y < 0.9f) wrong.Add($"{what}: {row}");
                RundDestroyQuiet("race");
                yield return Wait(0.5f);
            }
            Check("race 2: after 2 s each car stands upright within 1 m of its place", wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        }

        // 5: the car with its driver moved through every box, in the middle and 9 m to each side. Collisions off, so that
        // neither a flag nor a fence changes its way.
        private IEnumerator RaceBoxes(List<MapItem> file, Hearing h)
        {
            var boxes = file.Where(r => r.Tags?[0] == "checkpoint").OrderBy(r => MarkerSpec.Number(r)).ToList();
            var first = RundPoint(boxes[0].Pos) - RaceForward(boxes[0]) * 20f;
            var there = new Outcome();
            yield return RaceGoTo(first, first + Vector3.right * 9f, there);
            if (!there.Ok) { Check("race 5: checkpoint 1 is reached", false, there.Detail); yield break; }
            var got = new List<GameObject>();
            yield return RaceCar("race 5", first + Vector3.up, RundRot(boxes[0].Rot), got);
            if (got[0] == null) yield break;
            var sat = new Outcome();
            yield return RaceSit("race 5", got[0], sat);
            if (!sat.Ok) yield break;
            var car = got[0];
            var body = car.GetComponent<Rigidbody>();
            var wrong = new List<string>();
            body.isKinematic = true;
            body.detectCollisions = false;
            var step = new WaitForFixedUpdate();
            foreach (var r in boxes)
            {
                int n = MarkerSpec.Number(r) ?? 0;
                var forward = RaceForward(r);
                var rotation = RundRot(r.Rot);
                foreach (float off in new[] { 0f, -9f, 9f })
                {
                    var middle = RundPoint(r.Pos) + rotation * Vector3.right * off;
                    var ground = Ground(middle.x, middle.z, c => c.transform.IsChildOf(car.transform));
                    float y = (ground?.y ?? RundPoint(r.Pos).y) + 0.8f;
                    var start = new Vector3(middle.x, y, middle.z) - forward * 12.4f;
                    var offset = body.worldCenterOfMass - car.transform.position;
                    car.transform.SetPositionAndRotation(start - offset, rotation);
                    body.position = start - offset;
                    body.rotation = rotation;
                    Physics.SyncTransforms();
                    offset = body.worldCenterOfMass - body.position;
                    // Put there, not driven there.
                    MarkerWatch.Teleported(LocalPc().GetPlayerCharacter().GetInstanceID());
                    yield return Wait(0.6f);
                    h.Said.Clear();
                    float t0 = Time.fixedTime, gone = 0f;
                    while (gone < 25f)
                    {
                        gone = Mathf.Min(25f, (Time.fixedTime - t0) * 56f);
                        body.MovePosition(start - offset + forward * gone);
                        yield return step;
                    }
                    yield return Wait(0.5f);
                    var heard = h.Lines("cp|");
                    if (!heard.SequenceEqual(new[] { "cp|" + n })) wrong.Add($"{n} at {off:F0} m: {h.All()}");
                }
            }
            body.detectCollisions = true;
            body.isKinematic = false;
            Check("race 5: at 56 m/s each box counts once, in the middle and 9 m to each side", wrong.Count == 0,
                $"{wrong.Count} of {boxes.Count * 3}: {string.Join("; ", wrong.Take(10).ToArray())}");
            LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            RundDestroyQuiet("race");
            yield return Wait(1f);
        }

        // 3 and 4: `wanted` crossings (47 are two laps), steering to a point 10 to 20 m ahead on the line and holding its speed.
        private IEnumerator RaceDrive(List<MapItem> file, List<RacePoint> line, Hearing h, int wanted)
        {
            var grid = file.First(r => r.Tags?[0] == "start" && MarkerSpec.Number(r) == 1);
            var spot = RundPoint(grid.Pos);
            var there = new Outcome();
            yield return RaceGoTo(spot, spot + RundRot(grid.Rot) * Vector3.right * 9f, there);
            if (!there.Ok) { Check("race 3: the start is reached", false, there.Detail); yield break; }
            var got = new List<GameObject>();
            yield return RaceCar("race 3", spot + Vector3.up * 0.3f, RundRot(grid.Rot), got);
            if (got[0] == null) yield break;
            var sat = new Outcome();
            yield return RaceSit("race 3", got[0], sat);
            if (!sat.Ok) yield break;
            var car = got[0];
            MarkerWatch.Teleported(LocalPc().GetPlayerCharacter().GetInstanceID());
            yield return Wait(1f);
            h.Said.Clear();

            int at = line.Count - 3, heard = 0, checkpoint = 1;
            var off = new Dictionary<int, int>();
            float t0 = Time.time, moved = t0, top = 0f, lapAt = t0;
            bool gaveUp = false;
            float air = 0f, airS = 0f, frames = 0f, slowest = 0f;
            int frameCount = 0, jumps = 0, touches = 0;
            var touched = new Dictionary<string, float>();
            // Metres along the lap as the plan counts them (checkpoint 1 is at s 2455).
            float PlanS(float s) => Mathf.Repeat(s + 2455f, 4362f);
            while (heard < wanted && Time.time - t0 < 840f && !gaveUp)
            {
                var body = car == null ? null : car.GetComponent<Rigidbody>();
                if (body != null)
                {
                    // The nearest point of the line, looked for near the last one only: the road comes close to itself.
                    var here = car.transform.position;
                    int best = at;
                    for (int k = -2; k <= 12; k++)
                    {
                        int i = (at + k + line.Count) % line.Count;
                        if (Vector3.Distance(Flat2D(line[i].At), Flat2D(here)) < Vector3.Distance(Flat2D(line[best].At), Flat2D(here))) best = i;
                    }
                    at = best;
                    float speed = Vector3.Dot(body.velocity, car.transform.forward);
                    top = Mathf.Max(top, speed);
                    if (speed > 2f) moved = Time.time;
                    var aim = line[(at + Mathf.RoundToInt(Mathf.Clamp(speed * 0.6f, 10f, 20f) / 5f)) % line.Count].At;
                    var ahead = car.transform.forward;
                    ahead.y = 0f;
                    var to = aim - here;
                    to.y = 0f;
                    _raceSteer = Mathf.Clamp(Vector3.SignedAngle(ahead, to, Vector3.up) / 25f, -1f, 1f);
                    float want = Mathf.Min(line[at].Speed, line[(at + 2) % line.Count].Speed, line[(at + 4) % line.Count].Speed);
                    _raceAccel = Mathf.Clamp((want - speed) * 0.3f, -1f, 1f);
                    _raceDriven = car;

                    frames += Time.unscaledDeltaTime;
                    slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                    frameCount++;
                    // A jump: no ground under the car for 0.3 s or more.
                    bool grounded = Physics.RaycastAll(here + Vector3.up * 0.5f, Vector3.down, 2f, _mask, QueryTriggerInteraction.Ignore)
                        .Any(x => !x.collider.transform.IsChildOf(car.transform));
                    if (!grounded)
                    {
                        if (air == 0f) airS = PlanS(line[at].S);
                        air += Time.deltaTime;
                    }
                    else
                    {
                        if (air >= 0.3f) { jumps++; Info($"[race] jump at plan s {airS:F0}, {air:F2} s in the air"); }
                        air = 0f;
                    }
                    // Anything that can move, at the car's side: traffic, most of all. The box is about the car and 0.3 m more.
                    var player = LocalPc().GetPlayerTransform().root;
                    foreach (var c in Physics.OverlapBox(here + car.transform.up * 0.9f, new Vector3(1.4f, 0.6f, 2.6f), car.transform.rotation, _mask, QueryTriggerInteraction.Ignore))
                    {
                        var other = c.attachedRigidbody;
                        if (other == null || c.transform.IsChildOf(car.transform) || c.transform.root == player) continue;
                        string name = other.name;
                        if (!touched.TryGetValue(name, out float last) || Time.time - last > 3f)
                        {
                            bool vehicle = c.GetComponentInParent<PlayerVehicle>() != null || name.StartsWith("Vehicle_", StringComparison.Ordinal);
                            if (vehicle) touches++;
                            Info($"[race] touch at plan s {PlanS(line[at].S):F0}: '{name}' root '{c.transform.root.name}', {(vehicle ? "a vehicle" : "not a vehicle")}, {speed:F0} m/s");
                        }
                        touched[name] = Time.time;
                    }
                }
                var passed = h.Lines("cp|");
                for (; heard < passed.Count; heard++)
                {
                    checkpoint = int.Parse(passed[heard].Substring(3), CultureInfo.InvariantCulture);
                    Info($"[race] checkpoint {checkpoint} after {Time.time - t0:F1} s, {(body == null ? 0f : body.velocity.magnitude):F0} m/s");
                    if (checkpoint == 1 && heard > 0)
                    {
                        Info($"[race] lap time {Time.time - lapAt:F1} s");
                        lapAt = Time.time;
                    }
                    else if (heard == 0) lapAt = Time.time;
                }
                bool lost = body == null || car.transform.up.y < 0.4f || Time.time - moved > 6f
                    || Vector3.Distance(Flat2D(line[at].At), Flat2D(car.transform.position)) > 12f;
                if (lost && heard < wanted)
                {
                    off.TryGetValue(checkpoint, out int times);
                    off[checkpoint] = ++times;
                    Info($"[race] off the road or stuck at plan s {PlanS(line[at].S):F0} (line s {line[at].S:F0}), {Vector3.Distance(Flat2D(line[at].At), Flat2D(car == null ? line[at].At : car.transform.position)):F1} m from the line, {times}. time after checkpoint {checkpoint}");
                    gaveUp = times > 3;
                    if (car != null) RaceAround(car);
                    // On the line 10 m past the last checkpoint passed; before the first one, back before the line.
                    at = heard == 0 ? line.Count - 3 : (Mathf.Max(line.FindIndex(x => x.Last == checkpoint), 0) + 2) % line.Count;
                    var face = line[(at + 1) % line.Count].At - line[at].At;
                    var rotation = Quaternion.Euler(0f, Yaw(face), 0f);
                    _raceDriven = null;
                    if (body == null)
                    {
                        got.Clear();
                        yield return RaceCar("race 4", line[at].At + Vector3.up * 0.5f, rotation, got);
                        if (got[0] == null) break;
                        car = got[0];
                        yield return RaceSit("race 4", car, sat);
                        if (!sat.Ok) break;
                    }
                    else
                    {
                        car.transform.SetPositionAndRotation(line[at].At + Vector3.up * 0.5f, rotation);
                        body.position = car.transform.position;
                        body.rotation = rotation;
                        body.velocity = Vector3.zero;
                        body.angularVelocity = Vector3.zero;
                    }
                    MarkerWatch.Teleported(LocalPc().GetPlayerCharacter().GetInstanceID());
                    yield return Wait(1.5f);
                    moved = Time.time;
                }
                yield return null;
            }
            _raceDriven = null;
            var order = h.Lines("cp|").Select(l => l.Substring(3)).ToList();
            var expected = Enumerable.Range(0, wanted).Select(i => (i % 23 + 1).ToString()).ToList();
            Info($"[race] {Time.time - t0:F0} s, top speed {top:F1} m/s, left the road {off.Values.Sum()} times, {jumps} jumps, {touches} touches with vehicles, frame {frames * 1000f / Mathf.Max(frameCount, 1):F1} ms on average, {slowest * 1000f:F0} ms at most");
            Check(wanted == 47 ? "race 3: two laps give 47 crossings, each once and in order" : $"race 3: {wanted} crossings, each once and in order", order.SequenceEqual(expected), $"{order.Count}: {string.Join(" ", order.ToArray())}");
            Check("race 4: never more than three times off at one place", !gaveUp, string.Join(", ", off.Select(o => $"after {o.Key}: {o.Value}").ToArray()));
            LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            RundDestroyQuiet("race");
            yield return Wait(1f);
        }

        // What stands within 3 m of a car that is stuck, with or without a rigidbody.
        private static void RaceAround(GameObject car)
        {
            var player = LocalPc().GetPlayerTransform().root;
            var near = Physics.OverlapSphere(car.transform.position, 3f, ~0, QueryTriggerInteraction.Collide)
                .Where(c => !c.transform.IsChildOf(car.transform) && c.transform.root != player).ToList();
            Info($"[race] stuck: car at {car.transform.position:F1}, up.y {car.transform.up.y:F2}, {near.Count} colliders within 3 m");
            foreach (var c in near)
            {
                var closest = c.bounds.ClosestPoint(car.transform.position);
                Info($"[race] stuck:   '{c.name}' root '{c.transform.root.name}', {c.GetType().Name}, layer {LayerMask.LayerToName(c.gameObject.layer)}, "
                    + $"{(c.isTrigger ? "trigger, " : "")}{(c.attachedRigidbody == null ? "no rigidbody" : "rigidbody '" + c.attachedRigidbody.name + "'")}, "
                    + $"box {c.bounds.center:F1} size {c.bounds.size:F1}, {Vector3.Distance(closest, car.transform.position):F1} m off");
            }
        }

        // 7: each view once as the builder sees it, then from the driver's eyes and from above, without the markers.
        private IEnumerator RacePictures(List<MapItem> file, List<RacePoint> line)
        {
            var p = Player(0);
            RacePoint Along(float s) => line[(int)(Mathf.Repeat(s - 2455f, 4362f) / 5f) % line.Count];
            var views = new List<(string Name, Vector3 At, Vector3 Forward)>();
            foreach (var (name, s) in new[] { ("start", 2440f), ("bridge", 2575f), ("checkpoint-2", 2675f), ("village", 690f), ("fenced-bend", 1325f), ("s955", 940f), ("s3672", 3657f) })
            {
                var here = Along(s);
                var forward = Along(s + 10f).At - here.At;
                forward.y = 0f;
                views.Add((name, here.At, forward.normalized));
            }
            var podium = file.First(r => r.Tags?[0] == "podium");
            views.Add(("podium", RundPoint(podium.Pos), RaceForward(podium)));
            foreach (var view in views)
            {
                var from = view.At - view.Forward * 14f + Vector3.up * 7f;
                var aim = view.At + view.Forward * 10f + Vector3.up;
                var there = new Outcome();
                BuildMode.CameraOf(p)?.Stop();
                var beside = view.At - view.Forward * 12f;
                yield return Travel(beside.x, beside.z, () => Ground(beside.x, beside.z), there);
                if (!there.Ok) { Check($"race 7: {view.Name} is reached", false, there.Detail); continue; }
                yield return Wait(3f);
                var flying = new Outcome();
                yield return RundFly(p, "race 7, " + view.Name, flying);
                if (flying.Ok)
                {
                    KitProbe.Window(p)?.Close();
                    yield return RundCamera(p, from, aim, "race 7, " + view.Name);
                    yield return Wait(1f);
                    yield return Shot($"rund-race-{view.Name}-built");
                }
                BuildMode.CameraOf(p)?.Stop();
                var left = new Outcome();
                yield return Until(() => !BuildMode.AnyBuilding, 10f, left);
                // From the driver's eyes, and from above.
                yield return Look("race", view.At - view.Forward * 2f + Vector3.up * 1.6f, view.At + view.Forward * 20f + Vector3.up * 1f, 1.5f);
                yield return Shot($"rund-race-{view.Name}-driver");
                yield return Look("race", view.At - view.Forward * 15f + Vector3.up * 55f, view.At + view.Forward * 8f, 1.5f);
                yield return Shot($"rund-race-{view.Name}-above");
                yield return EndCamera();
            }
        }
    }
}
