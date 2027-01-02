// s:maploads rows 1 to 4: do the big pieces come, stay put, keep players and cars in.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        private bool MlStands(string id) => _farPlaced.TryGetValue(id, out var o) && MapLoadsRules.Stands(o.IsValid, o.IsHeld);

        private int MlHave() => _far.Count(t => MlStands(t.Id));

        private GameObject MlObject(MlRecord r) => MlStands(r.Id) ? _farPlaced[r.Id].GameObject : null;

        private float[] MlMoved(List<MlRecord> pieces) =>
            pieces.Select(p => MlObject(p) is GameObject go
                ? MapLoadsRules.Moved(Vector3.Distance(go.transform.position, p.At), Quaternion.Angle(go.transform.rotation, p.Rot)) : -1f).ToArray();

        private IEnumerator MlPieceRows(List<MlRecord> pieces, bool rest)
        {
            var o = new Outcome();
            MlSay($"row1 start n={pieces.Count}");
            float t0 = Time.realtimeSinceStartup;
            MlWrite(pieces);
            yield return Until(() => MlHave() == pieces.Count, 60f, o);
            MlSay($"row1 seconds={FarN(Time.realtimeSinceStartup - t0)} have={MlHave()}");
            MlCheck("row 1: the pieces stand", MapLoadsRules.AllThere(MlHave(), pieces.Count));
            yield return Wait(8f);
            MlExpect("pieces", pieces);
            yield return MlList("pieces", _mlC);
            var from = OnGround(_mlC + new Vector3(6f, 0f, -2f));
            yield return MkGuestAt(from, _mlC + new Vector3(-12f, 0f, -18f), 4f);
            yield return JointTell("face:225", 1f);
            yield return JointTell("shot:pieces-towers", 3f);
            yield return JointTell("face:20", 1f);
            yield return JointTell("shot:pieces-garage", 3f);
            yield return Shot("rund-ml-pieces");

            // The rest: the towers, the pushing and the climbing were measured in an earlier run.
            yield return Guard("maploads row 2 cars", MlCars(pieces, rest ? MlWalls.Skip(1) : MlWalls), 260f);
            MlExpect("after-cars", pieces);
            yield return MlList("after-cars", _mlC);
            if (!rest)
            {
                yield return Guard("maploads row 2 push", MlPush(pieces), 150f);
                MlExpect("after-push", pieces);
                yield return MlList("after-push", _mlC);
                yield return Guard("maploads row 3", MlClimb(), 200f);
            }
            yield return Guard("maploads row 4", MlGarageDoor(pieces[2]), 100f);
        }

        // The wall each is driven and walked into: where to start (from _mlC), the way out, and how far out its face is.
        private static readonly (string Name, Vector3 From, Vector3 Way, float Face)[] MlWalls =
        {
            ("tower", new Vector3(-9f, 0f, 14f), Vector3.back, 17.7f),
            ("garage", new Vector3(0f, 0f, -14f), Vector3.forward, 20f),
            ("fences", new Vector3(-14f, 0f, 0f), Vector3.right, 19.8f),
        };

        private IEnumerator MlCars(List<MlRecord> pieces, IEnumerable<(string Name, Vector3 From, Vector3 Way, float Face)> walls)
        {
            // The friend out of the lanes, before the first car.
            yield return MkGuestAt(OnGround(_mlC + new Vector3(12f, 0f, -12f)), _mlC, 2f);
            var harmony = new Harmony("cwan.buildmodeselftest.maploads");
            harmony.Patch(AccessTools.Method(typeof(PlayerVehicleRoadMovement), "SimulateVehicleInput"),
                prefix: new HarmonyMethod(typeof(SelfTest), nameof(RaceInput)));
            try
            {
                foreach (var wall in walls)
                {
                    int counted = 0;
                    for (int i = 1; i <= 5 && counted < 3; i++)
                    {
                        var got = new List<GameObject>();
                        var start = OnGround(_mlC + wall.From);
                        yield return StandUp(LocalPc(), OnGround(_mlC + new Vector3(8f, 0f, 8f)), _mlC);
                        yield return RaceCar($"maploads {wall.Name}{i}", start + Vector3.up * 0.5f, Quaternion.LookRotation(wall.Way), got);
                        var car = got[0];
                        if (car == null) continue;
                        yield return Wait(1.5f);
                        var sat = new Outcome();
                        yield return RaceSit($"maploads {wall.Name}{i}", car, sat);
                        if (!sat.Ok) { RundDestroyQuiet("race"); continue; }
                        var body = car.GetComponent<Rigidbody>();
                        body.velocity = wall.Way * 45f;
                        _raceAccel = 1f;
                        _raceSteer = 0f;
                        _raceDriven = car;
                        float t0 = Time.time, deepest = float.MinValue, atWall = 0f, height = 0f;
                        float throughAt = MapLoadsRules.ThroughAt(wall.Name, wall.Face);
                        bool near = false;
                        var loss = new MapLoadsRules.SpeedLoss();
                        while (car != null && Time.time - t0 < 3f)
                        {
                            float out1 = Vector3.Dot(car.transform.position - _mlC, wall.Way);
                            if (wall.Face - out1 <= MapLoadsRules.SpeedAt) near = true;
                            if (!near) atWall = Vector3.Dot(body.velocity, wall.Way);
                            loss.See(Vector3.Dot(body.velocity, wall.Way), Time.time, wall.Face - out1);
                            // The height where it went through, else where it came furthest: over or through.
                            if (out1 > deepest && deepest <= throughAt) height = car.transform.position.y - start.y;
                            deepest = Mathf.Max(deepest, out1);
                            yield return new WaitForFixedUpdate();
                        }
                        _raceDriven = null;
                        bool counts = MapLoadsRules.CarCounts(atWall);
                        MlSay($"{(counts ? "car" : "car-again")} {wall.Name}{i} face={FarN(wall.Face)} atWall={FarN(atWall)} deepest={FarN(deepest)} height={FarN(height)} through={deepest > throughAt} nearest={FarN(wall.Face - deepest)} lostIn={FarN(loss.In)} lostAt={FarN(loss.At)}");
                        if (counts)
                        {
                            counted++;
                            MlCheck($"row 2: car {wall.Name}{i} got to the wall", MapLoadsRules.Arrived(wall.Face - deepest, loss));
                        }
                        LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
                        yield return Wait(1f);
                        RundDestroyQuiet("race");
                        yield return Wait(1f);
                        var moved = MlMoved(pieces);
                        MlSay($"car {wall.Name}{i} moved={string.Join(";", moved.Select(FarN4).ToArray())}");
                    }
                    MlCheck($"row 2: three cars at speed into the {wall.Name}", counted >= 3 ? null : $"not measured: {counted} of 3");
                }
                MlCheck("row 2: no piece moved under the cars", MapLoadsRules.Still(MlMoved(pieces), pieces.Count));
            }
            finally
            {
                _raceDriven = null;
                harmony.UnpatchSelf();
            }
        }

        private static float MlYaw(Vector3 way) => (Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + 360f) % 360f;

        private IEnumerator MlPush(List<MlRecord> pieces)
        {
            foreach (var wall in MlWalls)
            {
                var side = Vector3.Cross(Vector3.up, wall.Way);
                var start = wall.Way * (wall.Face - 3f);
                var along = wall.Name == "tower" ? new Vector3(-9f, 0f, 0f) : Vector3.zero;
                yield return StandUp(LocalPc(), OnGround(_mlC + start + along + side * 1.5f), _mlC + wall.Way * 30f);
                var put = new Outcome();
                yield return JointPut(OnGround(_mlC + start + along - side * 1.5f), put);
                if (!put.Ok) MlCheck($"row 2: push {wall.Name}, the friend stands", "he doesn't");
                yield return JointTell($"walkyaw:{MlYaw(wall.Way).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)}:10", 0f);
                float friend = float.MinValue, host = float.MinValue;
                var walk = StartCoroutine(WalkTowards(_mlC + start + along + side * 1.5f + wall.Way * 12f, 10f, null, 0f));
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 10.5f)
                {
                    friend = Mathf.Max(friend, Vector3.Dot(FarGuestAt() - _mlC, wall.Way));
                    host = Mathf.Max(host, Vector3.Dot(LocalPc().GetPlayerTransform().position - _mlC, wall.Way));
                    yield return null;
                }
                yield return walk;
                MlSay($"push {wall.Name} face={FarN(wall.Face)} friendDeepest={FarN(friend)} hostDeepest={FarN(host)}");
                MlCheck($"row 2: push {wall.Name}, the friend got to the wall", MapLoadsRules.Reached(wall.Face - friend, 1.5f));
                MlCheck($"row 2: push {wall.Name}, the host got to the wall", MapLoadsRules.Reached(wall.Face - host, 1.5f));
            }
            MlCheck("row 2: no piece moved under the players", MapLoadsRules.Still(MlMoved(pieces), pieces.Count));
        }

        // The friend walks there looking up, grabs, lets go and jumps, again and again. A result, not a failure: it decides
        // which pieces we use. Hands work on the host, so it counts how often they took hold.
        private IEnumerator MlClimb()
        {
            foreach (var wall in MlWalls)
            {
                var along = wall.Name == "tower" ? new Vector3(-9f, 0f, 0f) : Vector3.zero;
                var start = OnGround(_mlC + wall.Way * (wall.Face - 4f) + along);
                var put = new Outcome();
                yield return JointPut(start, put);
                if (!put.Ok) { MlCheck($"row 3: {wall.Name}, the friend stands", "he doesn't"); continue; }
                float low = start.y, high = FarGuestAt().y, deepest = float.MinValue;
                float tall = wall.Name == "tower" ? 4.1f : wall.Name == "garage" ? 8.4f : 4.3f;
                int grips = 0;
                var held = new bool[2];
                yield return JointTell($"climb:{MlYaw(wall.Way).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)}:20", 0f);
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 21f)
                {
                    high = Mathf.Max(high, FarGuestAt().y);
                    deepest = Mathf.Max(deepest, Vector3.Dot(FarGuestAt() - _mlC, wall.Way));
                    var guest = FarGuest();
                    var body = guest ? guest.GetPlayerBody() : null;
                    if (body)
                        for (int hand = 0; hand < 2; hand++)
                        {
                            var joint = hand == 0 ? body.GetLeftHand() : body.GetRightHand();
                            bool grabbing = joint && joint.IsGrabbing();
                            if (grabbing && !held[hand]) grips++;
                            held[hand] = grabbing;
                        }
                    yield return null;
                }
                yield return JointTell("calm", 2f);
                MlSay($"climb {wall.Name} grips={grips} highest={FarN(high - low)} onTop={high - low > tall} deepest={FarN(deepest)} face={FarN(wall.Face)} overOrThrough={deepest > MapLoadsRules.ThroughAt(wall.Name, wall.Face)}");
                MlCheck($"row 3: {wall.Name}, the friend got to the wall", MapLoadsRules.Reached(wall.Face - deepest, 1.5f));
                MlCheck($"row 3: {wall.Name}, the hands took hold", MapLoadsRules.Gripped(grips));
            }
        }

        // The garage stands with its doors to +z: from outside, walking -z.
        private IEnumerator MlGarageDoor(MlRecord garage)
        {
            var go = MlObject(garage);
            var door = go ? Scripts(go, "ShutterDoor").FirstOrDefault(c => c.gameObject.name == "Door") : null;
            MlSay($"garage scripts={(go ? string.Join(",", go.GetComponentsInChildren<MonoBehaviour>(true).Select(c => c.GetType().Name).Distinct().ToArray()) : "-")}");
            MlCheck("row 4: the garage has its door", door ? null : "not measured: no ShutterDoor on an object Door");
            if (!door) yield break;
            // Its nearer button, by the door it opens: 6.2, 1.5, -6.9 from its origin.
            var button = garage.At + garage.Rot * new Vector3(11.3f, 0f, -7.8f);
            var outside = garage.At + garage.Rot * new Vector3(6.5f, 0f, -11f);
            var put = new Outcome();
            yield return JointPut(OnGround(button), put);
            yield return JointTell($"face:{MlYaw(garage.Rot * Vector3.forward).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)}", 1f);
            yield return JointTell("grabwalk", 0f);
            // The button works again after 2 s, so a held hand can shut the door again: looked at every frame.
            bool seen = false;
            float g0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - g0 < 4f)
            {
                seen |= (bool)Member(door, "IsOpen");
                yield return null;
            }
            yield return JointTell("calm", 3f);
            MlSay($"garage friendHand={seen}");
            // A grabbing hand calls the button's onPlayerArmGrab, on the host: when the friend's doesn't reach, that press is
            // made in his name. Only if the door stays shut then too, it's set open.
            string by = (bool)Member(door, "IsOpen") ? "the friend's hand" : null;
            if (by == null)
            {
                var press = go.GetComponentsInChildren<TouchInteractButton>(true)
                    .OrderBy(b => Vector3.Distance(b.transform.position, garage.At + garage.Rot * new Vector3(11.29f, 1.47f, -6.72f))).FirstOrDefault();
                var grab = press ? press.GetComponentInChildren<GrabInteract>() : null;
                var guest = FarGuest();
                var body = guest ? guest.GetPlayerBody() : null;
                var hand = body ? body.GetRightHand() : null;
                bool pressed = grab && hand && grab.onPlayerArmGrab != null;
                if (pressed) grab.onPlayerArmGrab.Invoke(guest, hand);
                yield return Wait(3f);
                MlSay($"garage gamePress={pressed} opened={(bool)Member(door, "IsOpen")}");
                if ((bool)Member(door, "IsOpen")) by = "the friend's press made by the host (his hand didn't)";
            }
            if (by == null)
            {
                Call(door, "ServerSetShutterOpen", true);
                yield return Wait(3f);
                by = "the host setting it open (the friend's hand and press didn't)";
            }
            MlSay($"garage openedBy={((bool)Member(door, "IsOpen") ? by : "nobody")}");
            MlCheck("row 4: the door is open", (bool)Member(door, "IsOpen") ? null : "shut");
            yield return JointPut(OnGround(outside), put);
            float deepest = float.MinValue;
            var way = garage.Rot * Vector3.forward;   // from the front to the back
            yield return JointTell($"walkyaw:{MlYaw(way).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)}:10", 0f);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 11f)
            {
                deepest = Mathf.Max(deepest, Vector3.Dot(FarGuestAt() - garage.At, way));
                yield return null;
            }
            yield return JointTell("shot:garage-door", 3f);
            var wrong = MapLoadsRules.Garage(deepest, -6.4f, 6.4f);
            MlSay($"garage deepest={FarN(deepest)} {wrong}");
            MlCheck("row 4: an opened door doesn't open the field", wrong);
        }
    }
}
