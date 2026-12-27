// Run C, sections 2 to 4: driving, a parked vehicle's life and wrecks, with the list of all
// sections and their helpers; 5 to 11 are in RunCUse.cs, RunCBuild.cs, RunCCost.cs, RunCBoats.cs and
// RunCLeftovers.cs. Each section empties the file first and sets up what it needs. A section that doesn't get to
// its end is a FAIL.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private bool _runcDone;

        private sealed class RuncCar
        {
            internal ModWorldObject Object;
            internal string Id, Key, Name, GoName;
            internal Vector3 Spot, Last;
        }

        private IEnumerator RuncSections()
        {
            var harmony = new Harmony("cwan.buildmodeselftest.runcdrive");
            try
            {
                RuncPatchInputs(harmony);
                foreach (var (n, name, section, limit) in new (int, string, Func<IEnumerator>, float)[]
                    {
                        (2, "driving", RuncDriving, 540f), (3, "a parked one's life", RuncLife, 360f), (4, "wrecks", RuncWrecks, 420f),
                        (5, "occupied", RuncOccupied, 260f),
                        (6, "build mode", RuncBuild, 480f),
                        (7, "many parked", RuncCost, 480f), (8, "a guest", RuncGuest, 120f),
                        (9, "boats", RuncBoats, 660f),
                        (10, "window and list", RuncViews, 330f),
                        (11, "leftovers of B2", RuncLeftovers, 600f),
                        (12, "B2's colours", RuncColours, 800f),
                    })
                {
                    if (!RuncSectionAsked(n)) { Info($"[runc] section {n} '{name}' not asked for"); continue; }
                    if (_catStop != null) { Check($"runc: section {n} '{name}' ran", false, "stopped before it: " + _catStop); continue; }
                    _runcDone = false;
                    yield return RunaTimed(n, name, section(), limit);
                    yield return RuncAfter();
                    Check($"runc: section {n} '{name}' ran to its end", _runcDone, _catStop ?? "");
                }
            }
            finally
            {
                _runcDriven = null;
                harmony.UnpatchSelf();
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Nothing left open or pretended for the next section, also after one that was cut off.</summary>
        private IEnumerator RuncAfter()
        {
            _runcDriven = null;
            Hook("PretendGuest").SetValue(null, false);
            foreach (var p in Net.LocalPlayers.ToList())
            {
                BuildMode.CameraOf(p)?.Stop();
                KitProbe.Window(p)?.Close();
                ModMenu.Close(p);
            }
            _probeCamera?.Stop();
            _probeCamera = null;
            foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(0.5f);
            yield return DropJoinedPlayers();
        }

        /// <summary>Everybody out, then an empty file: only this run's own records, and only in its own world.</summary>
        private IEnumerator RuncClear()
        {
            _runcDriven = null;
            foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            var notOurs = CatNotOurs();
            if (notOurs != null) { _catStop = _catStop ?? notOurs; CatSay("STOP " + notOurs); yield break; }
            foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
            yield return RunbEmpty();
            BuildMode.NoAgain = true;
            RuncSafe("clearing");
        }

        /// <summary>Cleared, and flying over the open ground.</summary>
        private IEnumerator RuncField(Outcome result)
        {
            result.Ok = false;
            yield return RuncClear();
            if (_catStop != null) yield break;
            yield return RunaField(result);
            if (!result.Ok) yield break;
            // After a long teleport the ground may not be there yet, and the field's height would be wrong.
            float t0 = Time.realtimeSinceStartup;
            Func<bool> there = () => Ground(Far.x, Far.y) is Vector3 g && Mathf.Abs(g.y - RuncFieldHeight) < 1f;
            while (!there() && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            if (!there()) Info($"[runc] the field's ground isn't at {RuncFieldHeight:F1} after 20 s: {Ground(Far.x, Far.y)?.y.ToString("F2") ?? "none"}");
            _field = OnGround(LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp);
        }

        private const float RuncFieldHeight = 13.6f;

        /// <summary>
        /// Made and put down through Overlay, as player 1's, with the middle of its box over <paramref name="at"/>; on water
        /// its pivot is at the water's height, as build mode carries it. Null in <paramref name="got"/> when it isn't.
        /// </summary>
        private IEnumerator RuncPut(string name, Vector3 at, float yaw, bool water, List<RuncCar> got)
        {
            var item = Item(name);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            bool answered = false;
            ModWorldObject o = null;
            Overlay.Take(item.Key, at + Vector3.up, rot, (r, x) => { answered = true; o = x; });
            yield return RunaWait(() => answered && (o == null || o.IsReady || o.IsHeld), 25f, "a " + name);
            if (o == null || !o.IsValid) { Check($"runc: a {name} is made", false, answered ? "the game gave nothing" : "no answer"); got.Add(null); yield break; }
            if (!o.IsHeld) o.Hold();
            var box = o.LocalBox;
            var middle = rot * new Vector3(box.center.x, 0f, box.center.z);
            var pos = new Vector3(at.x - middle.x, water ? Overlay.FloatLevel(o, at) ?? SeaRules.Sea : at.y - box.min.y + 0.05f, at.z - middle.z);
            var moved = new Outcome();
            yield return RunaMove(o, pos, rot, Player(0), moved);
            if (!moved.Ok) { Check($"runc: a {name} is put down", false, $"{moved.Detail}; {Overlay.VehicleProblem(o, pos, rot) ?? "no reason"}; at {pos:F2}, water {ModWorld.WaterDepth(pos):F2} m deep, ground {Ground(pos.x, pos.z)?.y.ToString("F2") ?? "none"}"); Overlay.Discard(o); got.Add(null); yield break; }
            yield return RuncRested(o, 10f);
            var id = Overlay.IdFor(o);
            var rec = id == null ? null : RunaItem(id);
            if (rec?.Pos == null) { Check($"runc: a {name} has a record", false, id ?? "no id"); got.Add(null); yield break; }
            RuncSafe("putting down a " + name);
            got.Add(new RuncCar
            {
                Object = o, Id = id, Key = item.Key, Name = name, GoName = o.GameObject.name,
                Spot = new Vector3(rec.Pos[0], rec.Pos[1], rec.Pos[2]), Last = o.GameObject.transform.position,
            });
        }

        /// <summary>Until it has been still for a second.</summary>
        private static IEnumerator RuncRested(ModWorldObject o, float limit)
        {
            float t0 = Time.realtimeSinceStartup, since = t0;
            while (Time.realtimeSinceStartup - t0 < limit && o.IsValid)
            {
                var body = o.GameObject.GetComponent<Rigidbody>();
                if (body == null || body.velocity.magnitude >= 0.3f || body.angularVelocity.magnitude >= 0.3f) since = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - since >= 1f) yield break;
                yield return null;
            }
        }

        private static ModWorldObject RuncLive(string id)
        {
            var placed = (IDictionary)typeof(Overlay).GetField("Placed", RunaStatic).GetValue(null);
            return placed.Contains(id) && placed[id] is ModWorldObject o && o.IsValid ? o : null;
        }

        /// <summary>
        /// Every one of ours of this kind in the world: what the handles have, and any vehicle of the game's list with no asset
        /// id and the same name, which nothing of ours would hold any more.
        /// </summary>
        private static List<GameObject> RuncFind(RuncCar c)
        {
            var found = new HashSet<GameObject>(NewOnes().Where(o => o.IsValid && o.GameObject != null && o.Origin.PrefabId == c.Key).Select(o => o.GameObject));
            if (UnitySingleton<VehicleManager>.InstanceExists)
            {
                var all = UnitySingleton<VehicleManager>.Instance.GetVehicles();
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && RundNoRealId(all[i]) && all[i].gameObject.name == c.GoName) found.Add(all[i].gameObject);
            }
            return found.Where(g => g != null && g.activeInHierarchy).ToList();
        }

        /// <summary>The count of one: so many of it in the world, with how many are at its spot and at its last place.</summary>
        private void RuncCount(string step, RuncCar c, int expected)
        {
            var all = RuncFind(c);
            int atSpot = all.Count(g => Vector3.Distance(g.transform.position, c.Spot) < 5f), atLast = all.Count(g => Vector3.Distance(g.transform.position, c.Last) < 5f);
            Check($"runc {step}: {expected} {c.Name} in the world", all.Count == expected,
                $"{all.Count} in the world, {atSpot} within 5 m of its spot, {atLast} within 5 m of its last place");
            if (all.Count == 1) c.Last = all[0].transform.position;
            c.Object = RuncLive(c.Id);
        }

        private IEnumerator RuncEnter(ModWorldObject o, ActionEnterExitInteract seat, PlayerController pc, string what, Outcome result)
        {
            result.Ok = false;
            if (seat == null) { Check($"runc: {what} has a seat", false); yield break; }
            seat.RequestEnter(pc);
            yield return RunaWait(() => o.IsValid && o.IsInUse, 4f, "a player in " + what, result);
            yield return Wait(1f);
            RuncSafe("getting into " + what);
        }

        private IEnumerator RuncExit(ModWorldObject o, PlayerController pc, string what)
        {
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return RunaWait(() => o == null || !o.IsValid || !o.IsInUse, 5f, "the player to get out of " + what);
            yield return Wait(0.5f);
            RuncSafe("getting out of " + what);
        }

        private static ActionEnterExitInteract RuncDriverSeat(ModWorldObject o) => o.GameObject.GetComponent<PlayerVehicle>()?.GetActionEnterExitInteract();

        /// <summary>Over open water at least 3 m deep, straight out from the first shore; the player goes there first.</summary>
        private IEnumerator RuncShore(Outcome result, List<Vector3> water)
        {
            var shore = Shores[0];
            var way = Forward(shore.z);
            var stand = new Vector3(shore.x, 0f, shore.y) + way * 3f;
            yield return RuncClear();
            if (_catStop != null) { result.Ok = false; yield break; }
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), result);
            if (!result.Ok) { Check("runc: the shore is reached", false, result.Detail); yield break; }
            water.Clear();
            for (float d = 15f; d <= 200f && water.Count == 0; d += 5f)
            {
                var at = new Vector3(shore.x, SeaRules.Sea, shore.y) - way * d;
                if (Sea.Over(at.x, at.z) && Sea.Floor(at.x, at.z, out float floor) && floor < SeaRules.Sea - 3f) water.Add(at);
            }
            result.Ok = water.Count > 0;
            if (!result.Ok) { Check("runc: deep water is found off the shore", false); yield break; }
            // It may be in the next square, which takes a moment after the teleport.
            yield return RunaWait(() => ModWorld.AreaAt(water[0]) != null, 20f, "the square out at sea");
        }

        // ------------------------------------------------------------------ driving by the game's input

        private static GameObject _runcDriven;
        private static float _runcAccel, _runcYaw, _runcLift;

        private static readonly (Type type, string postfix)[] RuncInputs =
        {
            (typeof(PlayerVehicleRoadInput), nameof(RuncRoadInput)), (typeof(PlayerBoatInput), nameof(RuncBoatInput)),
            (typeof(PlayerBumperBoatInput), nameof(RuncBumperInput)), (typeof(PlayerHoverCraftInput), nameof(RuncHoverInput)),
            (typeof(PlayerPlaneInput), nameof(RuncPlaneInput)), (typeof(PlayerHelicopterInput), nameof(RuncHeliInput)),
            (typeof(PlayerHoverboardInput), nameof(RuncBoardInput)),
        };

        private void RuncPatchInputs(Harmony harmony)
        {
            foreach (var (type, postfix) in RuncInputs)
            {
                var method = AccessTools.DeclaredMethod(type, "HandleInput");
                if (method == null) { Check($"runc: {type.Name}.HandleInput is there", false); continue; }
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(SelfTest), postfix) { priority = Priority.Last });
            }
        }

        private static bool RuncMine(Component c) => _runcDriven != null && c != null && c.transform.IsChildOf(_runcDriven.transform);

        // By name: the game's oldest build has no SetLatestInput, and a direct call wouldn't load there.
        private static readonly Dictionary<Type, System.Reflection.MethodInfo> RuncSetters = new Dictionary<Type, System.Reflection.MethodInfo>();

        private static System.Reflection.MethodInfo RuncSetter(Type input)
        {
            if (RuncSetters.TryGetValue(input, out var method)) return method;
            method = AccessTools.Method(input, "SetLatestInput");
            if (method == null) Info($"[runc] {input.Name} has no SetLatestInput in this build: skipped, the vehicle is pushed");
            return RuncSetters[input] = method;
        }

        private static void RuncSend<T>(object input, T value) => RuncSetter(input.GetType())?.Invoke(input, new object[] { value });

        // After the game has read the pads: what is written last counts.
        private static void RuncRoadInput(PlayerVehicleRoadInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new VehicleRoadInput { acceleration = _runcAccel, bHandbrake = _runcAccel == 0f });
        }

        private static void RuncBoatInput(PlayerBoatInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new BoatInput { acceleration = _runcAccel });
        }

        private static void RuncBumperInput(PlayerBumperBoatInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new BumperBoatInput { acceleration = _runcAccel, cameraY = _runcYaw });
        }

        private static void RuncHoverInput(PlayerHoverCraftInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new VehicleHoverCraftInput { acceleration = _runcAccel, yCameraAngle = _runcYaw });
        }

        private static void RuncPlaneInput(PlayerPlaneInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new PlaneInput { acceleration = _runcAccel, yRotationAngle = _runcYaw });
        }

        private static void RuncHeliInput(PlayerHelicopterInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new HelicopterInput { acceleration = _runcAccel, heightInput = _runcLift, yRotationAngle = _runcYaw });
        }

        private static void RuncBoardInput(PlayerHoverboardInput __instance)
        {
            if (RuncMine(__instance)) RuncSend(__instance, new HoverboardInput { movement = new Vector2(0f, _runcAccel), cameraYAngle = _runcYaw });
        }

        /// <summary>
        /// With a player in the driver's seat: forward until it's that far off, then nothing. Without a known input on it it's
        /// pushed, and the log says so. The answer is how far it got.
        /// </summary>
        private IEnumerator RuncDrive(RuncCar c, float metres, float limit, string picture, List<float> got)
        {
            var go = c.Object.GameObject;
            var inputs = RuncInputs.Where(i => RuncSetter(i.type) != null && ModInterop.Components(go, i.type, true).Count > 0).Select(i => i.type.Name).ToList();
            Info($"[runc] {c.Name} is driven by {(inputs.Count > 0 ? string.Join(" and ", inputs.ToArray()) : "no known input: pushed")}");
            var body = go.GetComponent<Rigidbody>();
            var start = go.transform.position;
            var forward = go.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            _runcDriven = go;
            _runcYaw = go.transform.eulerAngles.y;
            _runcAccel = 1f;
            _runcLift = 1f;
            float t0 = Time.realtimeSinceStartup, far = 0f;
            bool heli = inputs.Contains(nameof(PlayerHelicopterInput));
            if (heli)
            {
                // The rotor takes 5 s to spin up: straight up first, then forward.
                _runcAccel = 0f;
                while (c.Object.IsValid && go.transform.position.y - start.y < 5f && Time.realtimeSinceStartup - t0 < 15f)
                {
                    RuncTrack(c);
                    yield return null;
                }
                if (c.Object.IsValid)
                {
                    Info($"[runc] {c.Name}: {go.transform.position.y - start.y:F1} m up after {Time.realtimeSinceStartup - t0:F1} s");
                    start = go.transform.position;
                }
                _runcAccel = 1f;
                _runcLift = 0f;
                t0 = Time.realtimeSinceStartup;
            }
            while (far < metres && c.Object.IsValid && Time.realtimeSinceStartup - t0 < limit)
            {
                if (Time.realtimeSinceStartup - t0 > 1.5f) _runcLift = 0f;
                if (inputs.Count == 0 && body != null) body.velocity = forward * 4f + Vector3.up * body.velocity.y;
                yield return null;
                if (c.Object.IsValid) far = Vector3.Distance(start, go.transform.position);
                RuncTrack(c);
            }
            if (picture != null) yield return Shot(picture);
            _runcAccel = 0f;
            _runcLift = -1f;
            got.Add(far);
        }

        private RuncCar _runcLogged;   // the one whose way is written down, every few seconds
        private float _runcLoggedAt;

        /// <summary>Its last place is kept each time, for when it's gone.</summary>
        private void RuncTrack(RuncCar c)
        {
            if (c.Object == null || !c.Object.IsValid) return;
            c.Last = c.Object.GameObject.transform.position;
            if (_runcLogged != c || Time.realtimeSinceStartup - _runcLoggedAt < 3f) return;
            RuncState(c, "on the way");
        }

        private void RuncState(RuncCar c, string when)
        {
            _runcLoggedAt = Time.realtimeSinceStartup;
            if (c.Object == null || !c.Object.IsValid)
            {
                Info($"[runc] {c.Name} {when}: not there, last at {c.Last:F1}, water {ModWorld.WaterDepth(c.Last):F2} m deep, {RuncWreckAt(c.Last, 10f).Count} wrecks");
                return;
            }
            var t = c.Object.GameObject.transform;
            var body = t.GetComponent<Rigidbody>();
            Info($"[runc] {c.Name} {when}: at {t.position:F1}, {Flat2(t.position, c.Spot):F0} m from its spot, ground {Ground(t.position.x, t.position.z)?.y.ToString("F1") ?? "none"}, "
                + $"water {ModWorld.WaterDepth(t.position):F2} m deep, {body?.velocity.magnitude ?? 0f:F1} m/s, up {t.up.y:F2}, in use {c.Object.IsInUse}, away {Overlay.AwayFromSpot(c.Id)}");
        }

        /// <summary>Nothing pressed until it's slower than 1 m/s.</summary>
        private IEnumerator RuncStop(RuncCar c, Outcome result)
        {
            _runcAccel = 0f;
            var body = c.Object.GameObject.GetComponent<Rigidbody>();
            yield return RunaWait(() => body == null || body.velocity.magnitude < 1f, 15f, c.Name + " to stop", result);
            _runcDriven = null;
        }

        // ------------------------------------------------------------------ 2. ten driven

        private static readonly (string name, bool floats)[] RuncDriven10 =
        {
            ("Hatchback", false), ("Dump Truck", false), ("Scooter", false), ("Tractor", false), ("Water Balloon Tank", false),
            ("Speedboat", true), ("Hovercraft", true), ("Yellow Plane", false), ("Helicopter", false), ("Ancient Hoverboard", false),
        };

        private IEnumerator RuncDriving()
        {
            var water = new List<Vector3>();
            foreach (var (name, floats) in RuncDriven10.Where(d => RuncVehicleAsked("drive:", d.name)))
            {
                if (_catStop != null) yield break;
                var at = new Outcome();
                if (floats) yield return RuncShore(at, water);
                else yield return RuncField(at);
                if (!at.Ok) { Check($"runc driving: a place for the {name}", false, _catStop ?? at.Detail); continue; }
                yield return RuncDriveOne(name, floats ? water[0] : OnGround(_field + new Vector3(0f, 0f, 8f)), floats);
            }

            // The two with something taken off, whatever the loop got to in this launch.
            foreach (var name in new[] { "Rocket Car", "Ice Cream Truck" }.Where(_ => RuncNamed("drive:").Length == 0))
            {
                if (_catStop != null) yield break;
                yield return RuncTakenOffOne(name);
            }
            _runcDone = true;
        }

        private IEnumerator RuncDriveOne(string name, Vector3 spot, bool floats)
        {
            var got = new List<RuncCar>();
            // Over the water the heading is out to sea, away from the shore.
            yield return RuncPut(name, spot, floats ? Shores[0].z + 180f : 0f, floats, got);
            var car = got[0];
            if (car == null) yield break;
            RuncCar trailer = null;
            PlayerVehicleTrailerConnectorPart part = null;
            if (name == "Tractor")
            {
                yield return RuncPut("Tractor Trailer", OnGround(spot - Vector3.forward * 7f), 0f, false, got);
                trailer = got[1];
                if (trailer != null)
                {
                    part = trailer.Object.GameObject.GetComponentInChildren<PlayerVehicleTrailerConnectorPart>(true);
                    yield return RuncHitch(car, trailer);
                }
                Check("runc driving: the trailer is hitched to the tractor", part != null && part.IsConnected());
            }
            var pc = LocalPc();
            BuildMode.CameraOf(Player(0))?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), pc, name, sat);
            Check($"runc driving: a player gets into the {name}", sat.Ok);
            if (sat.Ok && _catStop == null)
            {
                var far = new List<float>();
                var behind = trailer?.Object.GameObject.transform.position ?? Vector3.zero;
                yield return RuncDrive(car, 20f, 20f, name == "Hatchback" ? "runc-driven" : null, far);
                Check($"runc driving: the {name} moves 20 m", far[0] >= 20f, $"{far[0]:F1} m");
                var stopped = new Outcome();
                yield return RuncStop(car, stopped);
                Check($"runc driving: the {name} stops", stopped.Ok);
                if (trailer != null && part != null)
                {
                    float came = Vector3.Distance(behind, trailer.Object.GameObject.transform.position);
                    Check("runc driving: the trailer comes along", part.IsConnected() && came > 10f, $"{came:F1} m, hitched {part.IsConnected()}");
                }
                yield return RuncExit(car.Object, pc, name);
                Check($"runc driving: the driver gets out of the {name}", !car.Object.IsInUse);
                RuncSafe("driving the " + name);
            }
            _runcDriven = null;
        }

        /// <summary>The trailer moved to the tractor's coupling and attached, as a player backing up to it would.</summary>
        private IEnumerator RuncHitch(RuncCar tractor, RuncCar trailer)
        {
            var connector = tractor.Object.GameObject.GetComponentInChildren<PlayerVehicleTrailerConnector>(true);
            var part = trailer.Object.GameObject.GetComponentInChildren<PlayerVehicleTrailerConnectorPart>(true);
            if (connector == null || part == null) yield break;
            var t = trailer.Object.GameObject.transform;
            RuncMoveBody(t, t.position + (connector.transform.position - part.transform.position), Vector3.zero);
            connector.AttachTrailer(part);
            yield return Wait(1f);
        }

        /// <summary>The Rocket Car gives no reward and the Ice Cream Truck's shop seat is shut, also after somebody sat in it.</summary>
        private IEnumerator RuncTakenOffOne(string name)
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) { Check($"runc: a place for the {name}", false, _catStop ?? at.Detail); yield break; }
            var got = new List<RuncCar>();
            yield return RuncPut(name, OnGround(_field + new Vector3(0f, 0f, 8f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), LocalPc(), name, sat);
            Check($"runc: a player sits in the {name}", sat.Ok);
            yield return RuncExit(car.Object, LocalPc(), name);
            var go = car.Object.GameObject;
            var rocket = typeof(DynamicObject).Assembly.GetType("RocketCar");
            if (name == "Rocket Car")
                Check("runc: the Rocket Car's part is there to be checked", rocket != null && ModInterop.Components(go, rocket, true).Count > 0);
            RuncTakenOff(new LoopEntry { Item = Item(name), Object = car.Object, Go = go });
        }

        // ------------------------------------------------------------------ 3. driven off, left, back, reloaded

        /// <summary>Until so many of it are in the world.</summary>
        private IEnumerator RuncAwait(RuncCar c, int count, float limit, string what) =>
            RunaWait(() => RuncFind(c).Count == count, limit, $"{count} {c.Name} {what}");

        /// <summary>Moved on with its driver in steps of 10 m, over whatever the ground does, for what driving didn't cover.</summary>
        private IEnumerator RuncCarry(RuncCar c, Vector3 way, float metres)
        {
            var from = c.Spot;
            float t0 = Time.realtimeSinceStartup;
            while (c.Object.IsValid && Flat2(c.Object.GameObject.transform.position, from) < metres && Time.realtimeSinceStartup - t0 < 60f)
            {
                var t = c.Object.GameObject.transform;
                var next = t.position + way * 10f;
                next.y = Mathf.Max(Ground(next.x, next.z)?.y ?? t.position.y - 1.5f, SeaRules.Sea) + 1.5f;
                RuncMoveBody(t, next, Vector3.zero);
                yield return Wait(0.3f);
                RuncTrack(c);
            }
        }

        private static float Flat2(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private static void RuncMoveBody(Transform t, Vector3 to, Vector3 velocity)
        {
            var body = t.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = to;
                body.velocity = velocity;
                body.angularVelocity = Vector3.zero;
            }
            t.position = to;
        }

        /// <summary>To stand near a place, with what's around it loaded.</summary>
        private IEnumerator RuncGo(Vector3 to, string what, Outcome result)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            var at = to + new Vector3(6f, 0f, 0f);
            yield return Travel(at.x, at.z, () => Ground(at.x, at.z), result);
            if (!result.Ok) Check($"runc: {what} is reached", false, result.Detail);
        }

        private IEnumerator RuncLife()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            // Dry for 460 m that way (ground 13.6 or higher). Toward the couch house the line runs into the sea.
            var way = Forward(20f);
            var got = new List<RuncCar>();
            yield return RuncPut("Hatchback", OnGround(_field + new Vector3(0f, 0f, 8f)), Quaternion.LookRotation(way).eulerAngles.y, false, got);
            var car = got[0];
            if (car == null) yield break;
            RuncCount("life put down", car, 1);
            string line = RunaRecord(car.Id);

            var pc = LocalPc();
            BuildMode.CameraOf(Player(0))?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), pc, car.Name, sat);
            Check("runc life: a player gets into the car", sat.Ok);
            if (!sat.Ok || _catStop != null) yield break;
            var far = new List<float>();
            _runcLogged = car;
            RuncState(car, "setting off");
            yield return RuncDrive(car, 400f, 15f, null, far);
            _runcDriven = null;
            float driven = far[0];
            if (car.Object.IsValid && Flat2(car.Object.GameObject.transform.position, car.Spot) < 400f) yield return RuncCarry(car, way, 400f);
            yield return Wait(3f);
            RuncState(car, "after 400 m");
            if (!car.Object.IsValid)
            {
                Check("runc life: the car is there after 400 m", false,
                    $"last at {car.Last:F1}, water {ModWorld.WaterDepth(car.Last):F2} m deep, {RuncWreckAt(car.Last, 10f).Count} wrecks there");
                yield break;
            }
            float off = Flat2(car.Object.GameObject.transform.position, car.Spot);
            Check("runc life: the car is 400 m from its spot with its driver", off >= 390f, $"{off:F0} m, of which {driven:F0} m driven by input and the rest carried");
            yield return RuncRested(car.Object, 10f);
            yield return RuncExit(car.Object, pc, car.Name);
            yield return StandUp(pc, OnGround(car.Object.GameObject.transform.position + new Vector3(6f, 0f, 0f)), car.Object.GameObject.transform.position);
            yield return Wait(2f);
            RuncState(car, "left there");
            car.Last = car.Object.GameObject.transform.position;
            RuncCount("life driven 400 m", car, 1);
            Check("runc life: it reads as away, and its record is as it was", Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line, RunaRecord(car.Id));
            if (_catStop != null) yield break;

            yield return GoHome(at);
            if (!at.Ok) { Check("runc life: home is reached", false, at.Detail); yield break; }
            yield return RuncAwait(car, 0, 30f, "with everybody gone");
            RuncCount("life everybody gone", car, 0);
            Check("runc life: where it was left is remembered", Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line);
            RuncSafe("leaving the car");

            yield return RuncGo(car.Last, "where the car was left", at);
            if (!at.Ok) yield break;
            var left = car.Last;
            yield return RuncAwait(car, 1, 40f, "where it was left");
            yield return Wait(3f);
            RuncCount("life come back", car, 1);
            RuncState(car, "come back");
            Check("runc life: the car is where it was left", Vector3.Distance(car.Last, left) < 5f, $"{Vector3.Distance(car.Last, left):F1} m off, {Flat2(car.Last, car.Spot):F0} m from its spot");
            RuncSafe("coming back to the car");

            // Away from it by teleport: to its spot, where it must not be.
            yield return RuncGo(car.Spot, "its spot", at);
            if (!at.Ok) yield break;
            yield return RuncAwait(car, 0, 30f, "at its spot while it's left elsewhere");
            yield return Wait(3f);
            RuncCount("life at its spot while it's elsewhere", car, 0);
            RuncSafe("teleporting away");

            yield return CatReload();
            if (_catStop != null) yield break;
            yield return RuncGo(car.Spot, "its spot after the reload", at);
            if (!at.Ok) yield break;
            yield return RuncAwait(car, 1, 40f, "at its spot after the reload");
            yield return Wait(RuncAtSpot);
            RuncCount("life after a save and reload", car, 1);
            RuncState(car, "after the reload");
            off = Vector3.Distance(car.Last, car.Spot);
            Check("runc life: after the reload it's at its spot", off < 2f && !Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line,
                $"{off:F2} m off, record {(RunaRecord(car.Id) == line ? "the same" : "changed")}");
            RuncSafe("the reload");
            _runcDone = true;
        }

        // ------------------------------------------------------------------ 4. exploded, crashed, sunk

        private static readonly string[] RuncWreckIds =
        {
            "023af0f7775137c4eae6b06ffafe4c11", "850b0f9bab8e4284b8d868c4b8a70a74", "e30c59e99937f8443a2fecf01ce2a3b6",
        };

        /// <summary>The game's destroyed cars near a place.</summary>
        private static List<GameObject> RuncWreckAt(Vector3 at, float radius)
        {
            var found = new List<GameObject>();
            if (!UnitySingleton<VehicleManager>.InstanceExists) return found;
            var all = UnitySingleton<VehicleManager>.Instance.GetVehicles();
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].gameObject.activeInHierarchy && Vector3.Distance(all[i].transform.position, at) < radius
                    && RuncWreckIds.Contains((all[i].GetAssetIdRaw() ?? "").ToLowerInvariant())) found.Add(all[i].gameObject);
            return found;
        }

        private static bool RuncDamage(RuncCar c)
        {
            var part = c.Object.IsValid ? c.Object.GameObject.GetComponentInChildren<PlayerVehicleDestructable>(true) : null;
            if (part != null) part.ServerDamage(32000, false, true);
            return part != null;
        }

        /// <summary>"Back to its spot", then one there again with its record as it was.</summary>
        private IEnumerator RuncBack(string step, RuncCar car, string line)
        {
            bool back = Overlay.BackToSpot(car.Id);
            Check($"runc {step}: 'Back to its spot' is taken", back);
            yield return RuncAwait(car, 1, 30f, "back at its spot");
            yield return Wait(RuncAtSpot);
            RuncCount(step + ", back to its spot", car, 1);
            float off = Vector3.Distance(car.Last, car.Spot);
            Check($"runc {step}: the new one is at the spot, the record as it was", !Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line,
                $"{off:F2} m off, record {(RunaRecord(car.Id) == line ? "the same" : "changed")}");
            RuncSafe("sending the " + car.Name + " back");
        }

        private IEnumerator RuncWrecks()
        {
            _runcWreckParts = 0;
            yield return RuncBurntAtSpot();
            if (_catStop != null) yield break;
            yield return RuncExploded();
            if (_catStop != null) yield break;
            yield return RuncCrashed();
            if (_catStop != null) yield break;
            yield return RuncSunk();
        }

        private IEnumerator RuncExploded()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Convertible", OnGround(_field + new Vector3(0f, 0f, 14f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            RuncCount("wreck put down", car, 1);
            string line = RunaRecord(car.Id);
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return StandUp(LocalPc(), _field, car.Spot);
            Check("runc wreck: the Convertible can be damaged", RuncDamage(car));
            var wrecks = new List<GameObject>();
            yield return RunaWait(() => (wrecks = RuncWreckAt(car.Spot, 20f)).Count > 0, 15f, "a destroyed car");
            Check("runc wreck: a destroyed car of the game's is left", wrecks.Count > 0);
            yield return Wait(8f);
            RuncCount("wreck exploded, someone near", car, 0);
            Check("runc wreck: it reads as away, the record as it was", Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line);
            RuncSafe("exploding the Convertible");

            // Beyond 140 m but not far: what takes the wreck away is us, while its square is still there.
            yield return RuncGo(car.Spot + new Vector3(0f, 0f, -170f), "170 m from the wreck", at);
            if (!at.Ok) yield break;
            yield return Wait(5f);
            bool there = ModWorld.AreaAt(car.Spot) != null;
            Check("runc wreck: the wreck is gone with nobody within 140 m", wrecks.All(w => w == null || !w.activeInHierarchy),
                there ? "with its square still loaded" : "its square unloaded too, so this doesn't tell who removed it");

            yield return GoHome(at);
            if (!at.Ok) { Check("runc wreck: home is reached", false, at.Detail); yield break; }
            yield return Wait(3f);
            yield return RuncGo(car.Spot, "the exploded one's spot", at);
            if (!at.Ok) yield break;
            yield return RuncAwait(car, 1, 40f, "new at its spot");
            yield return Wait(3f);
            RuncCount("wreck away and back", car, 1);
            float off = Vector3.Distance(car.Last, car.Spot);
            Check("runc wreck: a new one is at the spot, no wreck, the record as it was", off < 2f && RuncWreckAt(car.Spot, 20f).Count == 0 && RunaRecord(car.Id) == line,
                $"{off:F2} m off, {RuncWreckAt(car.Spot, 20f).Count} wrecks");
            RuncSafe("coming back to the Convertible");
            _runcWreckParts++;
        }

        private int _runcWreckParts;

        /// <summary>Burnt where it's parked, the wreck in the way, and sent back with the player still beside it.</summary>
        private IEnumerator RuncBurntAtSpot()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Convertible", OnGround(_field + new Vector3(0f, 0f, 10f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            string line = RunaRecord(car.Id);
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return StandUp(LocalPc(), _field, car.Spot);
            Check("runc burnt: the Convertible can be damaged", RuncDamage(car));
            var wrecks = new List<GameObject>();
            yield return RunaWait(() => (wrecks = RuncWreckAt(car.Spot, 12f)).Count > 0, 15f, "a destroyed car at its spot");
            Check("runc burnt: a destroyed car is at its spot", wrecks.Count > 0);
            yield return RunaWait(() => Overlay.AwayFromSpot(car.Id), 15f, "it to read as away");
            yield return Wait(3f);
            RuncCount("burnt at its spot", car, 0);
            yield return Shot("runc-burnt");
            yield return RuncBack("burnt", car, line);
            Check("runc burnt: the wreck went", wrecks.All(w => w == null || !w.activeInHierarchy) && RuncWreckAt(car.Spot, 20f).Count == 0,
                $"{RuncWreckAt(car.Spot, 20f).Count} wrecks");
            yield return Shot("runc-burnt-back");
            _runcWreckParts++;
        }

        private IEnumerator RuncCrashed()
        {
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            var got = new List<RuncCar>();
            yield return RuncPut("Yellow Plane", OnGround(_field + new Vector3(0f, 0f, 20f)), 0f, false, got);
            var plane = got[0];
            if (plane == null) yield break;
            RuncCount("crash put down", plane, 1);
            string line = RunaRecord(plane.Id);
            var pc = LocalPc();
            BuildMode.CameraOf(Player(0))?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(plane.Object, RuncDriverSeat(plane.Object), pc, plane.Name, sat);
            Check("runc crash: a player gets into the plane", sat.Ok);
            if (!sat.Ok || _catStop != null) yield break;
            var t = plane.Object.GameObject.transform;
            RuncMoveBody(t, t.position + Vector3.up * 40f, new Vector3(0f, -50f, 10f));
            yield return Wait(6f);
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(2f);
            bool fall = RuncFind(plane).Count == 0;
            if (!fall)
            {
                if (plane.Object.IsValid) yield return RunaWait(() => !plane.Object.IsInUse, 5f, "the pilot to be out");
                Check("runc crash: the plane can be damaged", RuncDamage(plane));
                yield return RuncAwait(plane, 0, 20f, "after the damage");
            }
            Info($"[runc] crash: the plane broke {(fall ? "by the fall" : "only by damage given to it after the fall")}");
            yield return StandUp(pc, _field, plane.Spot);
            yield return Wait(8f);
            RuncCount("crash broken, someone near", plane, 0);
            Check("runc crash: it reads as away, the record as it was", Overlay.AwayFromSpot(plane.Id) && RunaRecord(plane.Id) == line);
            RuncSafe("crashing the plane");
            yield return RuncBack("crash", plane, line);
            _runcWreckParts++;
        }

        private IEnumerator RuncSunk()
        {
            var at = new Outcome();
            var water = new List<Vector3>();
            yield return RuncShore(at, water);
            if (!at.Ok) yield break;
            var shore = Shores[0];
            var beach = OnGround(new Vector3(shore.x, 30f, shore.y) + Forward(shore.z) * 8f);
            var got = new List<RuncCar>();
            yield return RuncPut("Hatchback", beach, shore.z, false, got);
            var car = got[0];
            if (car == null) yield break;
            RuncCount("sunk put down", car, 1);
            string line = RunaRecord(car.Id);
            var pc = LocalPc();
            BuildMode.CameraOf(Player(0))?.Stop();
            var sat = new Outcome();
            yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), pc, car.Name, sat);
            Check("runc sunk: a player gets into the car", sat.Ok);
            if (!sat.Ok || _catStop != null) yield break;
            RuncMoveBody(car.Object.GameObject.transform, water[0] + Vector3.down, Vector3.zero);
            yield return RuncAwait(car, 0, 20f, "in deep water");
            Check("runc sunk: the game takes the car from the deep water", RuncFind(car).Count == 0);
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(2f);
            yield return StandUp(pc, beach + Forward(shore.z) * 6f, water[0]);
            yield return Wait(8f);
            RuncCount("sunk, someone near", car, 0);
            Check("runc sunk: it reads as away, the record as it was", Overlay.AwayFromSpot(car.Id) && RunaRecord(car.Id) == line);
            RuncSafe("sinking the car");
            yield return RuncBack("sunk", car, line);

            yield return GoHome(at);
            if (!at.Ok) { Check("runc sunk: home is reached", false, at.Detail); yield break; }
            yield return Wait(3f);
            yield return RuncGo(car.Spot, "the sunk one's spot", at);
            if (!at.Ok) yield break;
            yield return RuncAwait(car, 1, 40f, "at its spot");
            yield return Wait(3f);
            RuncCount("sunk, away and back", car, 1);
            RuncSafe("coming back to the car");
            _runcWreckParts++;
            _runcDone = _runcWreckParts == 4;
        }
    }
}
