// M29 of the shared round: seven kinds of vehicle through a ring, with the player at the wheel, as the
// Map Editor's race test drives five of them (MapEditorSelfTest/Race.cs). Each is moved by hand and without
// collisions, its mass centre at the height of the ring's middle: once in the middle, once just inside the disc's edge plus
// half its width and once just outside. "rund mods:build s:rings" runs it alone.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // Half width and height (down + up) in m from review-ring-fix/all.json. A rotor's width depends on its angle, and what
        // flies is counted by its middle, so for those they're only logged.
        private static readonly (string Name, string Prefab, bool Flies, float Half, float Height)[] RingVehicles =
        {
            ("sports car", "f74dc388a74792c438b9b71dcfe06d69", false, 1.92f, 2.67f),
            ("hatchback", "bc198c83894aae641944afcfa1591689", false, 1.51f, 2.65f),
            ("bus", "f18c13037ca8ab844a86d0fb5b82f6c2", false, 2.87f, 4.71f),
            ("motorbike", "317cb4724d32f0640a0c95bbbaa759c3", false, 0.63f, 2.35f),
            ("boat", "9d3f45f1f8b9aec43a575d90f1eb7603", false, 1.57f, 2.29f),
            ("plane", "401b180b1fd5d2244816f8c7f9c14c78", true, 4.69f, 3.99f),
            ("helicopter", "5e01106df3769934ba715415e8810470", true, 4.33f, 3.58f),
        };

        private IEnumerator Row_M29(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M29", ready);
            if (!ready.Ok) yield break;
            var at = new Outcome();
            yield return RundOpenGround("M29", at);
            if (!at.Ok) yield break;
            const string id = "rw-ring";
            // A quarter of the ring in the ground, as the editors put it.
            var foot = _field + new Vector3(0f, -2f, 8f);
            var middle = foot + Vector3.up * 4f;
            var records = new StringBuilder();
            LkLine(records, id, Shapes.MarkerRing, foot, new Vector3(8f, 8f, 0.5f), "\"who\":[\"foot\",\"vehicles\",\"planes\",\"boats\"]");
            UseFile(WithRecords(RundEmpty(), records));
            foreach (var p in Net.LocalPlayers.ToList()) BuildModeMod.BuildMode.CameraOf(p)?.Stop();
            var visits = new List<string>();
            Action<Visit> hear = v => { if (v.Marker == id && v.Entered) visits.Add(v.Forward ? "in forward" : "in back"); };
            var listened = MarkerWatch.Listened;
            MarkerWatch.Listened = _ => true;   // no mode listens to the ring
            MarkerWatch.Rebuild();
            MarkerWatch.Visited += hear;
            using (var log = new LogCapture(true))
            {
                try
                {
                    int letter = 0;
                    foreach (var kind in RingVehicles)
                        yield return RingDrive("M29" + (char)('a' + letter++), kind, middle, visits, log);
                }
                finally
                {
                    MarkerWatch.Visited -= hear;
                    MarkerWatch.Listened = listened;
                    MarkerWatch.Rebuild();
                    RundDestroyQuiet("race");
                }
                RundErrors("M29x", log);
            }
            yield return RundAfter(RundKeysNumber);
        }

        private IEnumerator RingDrive(string what, (string Name, string Prefab, bool Flies, float Half, float Height) kind,
            Vector3 middle, List<string> visits, LogCapture log)
        {
            var pc = LocalPc();
            var start = middle + new Vector3(0f, -4f, -16f);
            yield return StandUp(pc, start + new Vector3(-6f, 0f, 0f), start);
            GameObject made = null;
            yield return SpawnRaw("race", kind.Prefab, start + Vector3.up * 2f, Quaternion.identity, go => made = go);
            var vehicle = made == null ? null : made.GetComponent<PlayerVehicle>();
            if (vehicle == null) { Check($"{what}: a {kind.Name} comes", false); yield break; }
            yield return Wait(1.5f);
            var sat = new Outcome();
            yield return RaceSit(what, made, sat);
            if (!sat.Ok) { RundDestroyQuiet("race"); yield return Wait(1.5f); yield break; }
            yield return Wait(2.5f);   // just after a change of vehicle a ring passed before doesn't count
            var body = made.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.detectCollisions = false;

            var outlines = (Dictionary<int, VehicleOutline>)typeof(MarkerWatch)
                .GetField("Outlines", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            bool known = outlines.TryGetValue(vehicle.GetInstanceID(), out var outline);
            string said = log.Lines.LastOrDefault(l => l.Contains("[markers] " + made.name.Replace("(Clone)", "") + ":"));
            string sizes = $"measured half {outline.Half:0.00}, height {outline.Below + outline.Above:0.00}; all.json {kind.Half:0.00}, {kind.Height:0.00}";
            Info($"[round] {what} {kind.Name}: {sizes}; {said ?? "the mod's line was logged earlier"}");
            if (kind.Flies) Check($"{what}: the {kind.Name} is counted by its middle", known && outline.Flies, sizes);
            else
                Check($"{what}: the {kind.Name}'s measured width and height are the ones of all.json (0.3 m)",
                    known && Mathf.Abs(outline.Half - kind.Half) <= 0.3f && Mathf.Abs(outline.Below + outline.Above - kind.Height) <= 0.3f, sizes);

            // The disc's radius and half the width; for one that flies the metre more all round.
            float edge = 4f + (kind.Flies ? 1f : outline.Half);
            foreach (var (where, aside, counts) in new[] { ("in the middle", 0f, true), ("just inside", edge - 0.3f, true), ("just outside", edge + 0.3f, false) })
            {
                var centreOffset = body.worldCenterOfMass - made.transform.position;
                var from = middle + new Vector3(aside, 0f, -12f) - centreOffset;
                made.transform.SetPositionAndRotation(from, Quaternion.identity);
                body.position = from;
                body.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                // Put there, not driven there.
                MarkerWatch.Teleported(pc.GetPlayerCharacter().GetInstanceID());
                yield return Wait(0.6f);
                visits.Clear();
                float began = Time.fixedTime, gone = 0f;
                while (gone < 24f && body != null)
                {
                    gone = Mathf.Min(24f, (Time.fixedTime - began) * 12f);
                    // By velocity would fall; a kinematic body moved to each place in turn has the same path.
                    body.MovePosition(from + Vector3.forward * gone);
                    yield return new WaitForFixedUpdate();
                }
                yield return Wait(0.5f);
                Check($"{what}: {kind.Name} {where} {(counts ? "counts once" : "doesn't count")}",
                    counts ? visits.Count == 1 && visits[0] == "in forward" : visits.Count == 0,
                    $"{aside:0.00} m aside, visits {string.Join(", ", visits.ToArray())}");
            }
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            RundDestroyQuiet("race");
            yield return Wait(1.5f);
        }
    }
}
