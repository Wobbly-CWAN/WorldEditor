// Run D, s:btnprobe: what only the game can say before the buttons that
// switch things are built. No mod is changed: it makes the game's own things itself, working ones, and calls their
// scripts by name, so it also loads on versions without them. What a thing does is printed as a finding; only a probe that
// couldn't run is a FAIL. Pictures rund-btn-*.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.Events;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RundButtonsNumber = 15;
        private const string LaserWall = "4c8fa75dd7155a24e99d3b5eb9363f4a", LaserWire = "afcb37ce30c14184da2a66296237b7f7",
            PullLever = "2795916c03f035347a993e86fd1fb39a", PoshGate2 = "3e15712ea1fe1f746845fe673f3ea312",
            SlidingDoors = "2176289d27472fa49b0d29f99ccf31b2", ProbeBall = "9d84aa6c43c2a9443ad6c9e2bd39906b",
            ProbeCar = "1d9adae2d47ad15479f0020a9e13e7fc";

        // Id, name, the script, the call that switches it, how it says which way it is, and "sensor" where it opens by itself.
        private static readonly string[] Switched =
        {
            "2176289d27472fa49b0d29f99ccf31b2|Automatic Doors|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "3e15712ea1fe1f746845fe673f3ea312|Posh Gate 2|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "31d906d7be1227d468324fdfe4ef73ba|Posh Gate|AutomaticAnimatedDoor|SetOpen|bIsOpen|sensor",
            "3a63f5e3cc9e9374d8be42dcaff52c45|Iron Doors|AutomaticAnimatedDoor|SetOpen|bIsOpen|sensor",
            "f847906d1f114c2458cee04f2f43e36b|Yellow Gravity Door|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "beaf2b3f3a12c06448a961d6d531e811|Mountain Base Doors|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "a4814a1e53f536543ab7bf2517b0abd0|Sewer Trapdoor|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "50fb1a694bf983447aeb8776e5b7589f|Sewer Jelly Bridge|AutomaticDoor|Set|IsOpen,bIsOpen|sensor",
            "145ee692211a0444eaf1af0bfb8b677a|Fire Station Door|ToggleDoor|SetOpen|bIsOpen|sensor",
            "344747b22a9afe142a206421729b62a9|Power Station Shutter|ShutterDoor|ServerSetShutterOpen|IsOpen,bIsOpen",
            "1e3c9a5cc2dd1f544b83dbc285d8d8a4|Garage Door 2|ShutterDoor|ServerSetShutterOpen|IsOpen,bIsOpen",
            "0b7731a3b516e9340b1b93e46c9c753e|Force Field Door|BuyableHouseLock|Lock,Unlock|IsLocked,bLocked",
            "e1b17be1bdf2c3e4cb82ae9985aab457|Desk Lamp|LabLamp|SetLightOn|bOn",
            "2e8f63406c1a38f4abf55e50fe157912|Hot Tub|HotTub|SetHotTubOn|bOn",
            "ead5cfb26c7b95d41849f09748214bfc|Hi-Fi|HIFISystem|SetOn|bOn",
            "afd12f49eff47184a8bbffc1d05147d2|Giant TV 2|FakeTVFrames|SetTVOn|bOn",
            "3da70150f0163ab4cab0c8313199e1e5|Loui's Giant TV|FakeTVFrames|SetTVOn|bOn",
            "d5803df2af89ea94fa51e74d6766d6b1|Quiz TV|FakeTVFrames|SetTVOn|bOn",
            "b843bc23e97670c4eb9cb6b6a33d819c|Yeti TV|FakeTVFrames|SetTVOn|bOn",
        };

        private readonly List<ModWorldObject> _probed = new List<ModWorldObject>();
        private LogCapture _probeLog;
        private int _probeTrips, _probeFound, _probeMissing;
        private readonly HashSet<string> _probeMute = new HashSet<string>();

        private static void Finding(string what) => Info("[btnprobe] finding: " + what);

        // Errors, exceptions, and warnings that name a sound's event.
        private static bool Bad(string line) => !line.Contains("[btnprobe]")
            && (line.StartsWith("[Error", StringComparison.Ordinal) || line.StartsWith("[Fatal", StringComparison.Ordinal) || line.Contains("Exception")
                || line.StartsWith("[Warning", StringComparison.Ordinal) && line.Contains("event:"));

        private void ProbeErrorsSince(int before, string what)
        {
            var lines = _probeLog.Since(before).Where(Bad).ToList();
            if (lines.Count == 0) return;
            Finding($"{what}: {lines.Count} errors or sound warnings in the log, first '{(lines[0].Length > 250 ? lines[0].Substring(0, 250) : lines[0])}'");
        }

        private static Type GameType(string name) => typeof(PlayerController).Assembly.GetType(name);

        // The scripts of that name, or of one that comes from it, anywhere below; on both editions.
        private static List<Component> Scripts(GameObject go, string name)
        {
            var type = GameType(name);
            return go == null || type == null ? new List<Component>() : ModInterop.Components(go, type, true).ToList();
        }

        // The thing's scripts of that name. A version without the class is a finding; a thing without the script it must have
        // is a FAIL, which says what was looked at.
        private List<Component> ProbeScripts(ModWorldObject o, string name, string script)
        {
            if (GameType(script) == null) { Finding($"{name}: this version has no {script}"); return new List<Component>(); }
            var found = Scripts(o.GameObject, script);
            if (found.Count > 0) { _probeFound++; return found; }
            _probeMissing++;
            var has = ModInterop.Components(o.GameObject, typeof(MonoBehaviour), true).Select(c => c.GetType().Name).Distinct().ToList();
            Check($"rund btnprobe, {name}: it has its {script}", false,
                $"looked below '{o.GameObject.name}', {has.Count} kinds of script, first {string.Join(", ", has.Take(6).ToArray())}");
            return found;
        }

        // The triggers beside each sensor, off: the player nearby would open the door under the test's hands.
        private int ProbeSensorsOff(GameObject go)
        {
            int off = 0;
            foreach (var sensor in Scripts(go, "ColliderTriggerEvent"))
                foreach (var c in sensor.GetComponents<Collider>().Where(c => c.isTrigger)) { c.enabled = false; off++; }
            return off;
        }

        // A method without arguments, a property or a field: Game Pass has properties where Steam has private fields.
        private static object Member(object of, string names)
        {
            foreach (var name in names.Split(','))
            {
                var method = AccessTools.Method(of.GetType(), name, Type.EmptyTypes);
                if (method != null) return method.Invoke(of, null);
                var property = AccessTools.Property(of.GetType(), name);
                if (property != null) return property.GetValue(of, null);
                var field = AccessTools.Field(of.GetType(), name);
                if (field != null) return field.GetValue(of);
            }
            return null;
        }

        private static bool Call(object on, string name, params object[] with)
        {
            var method = AccessTools.Method(on.GetType(), name);
            if (method == null || method.GetParameters().Length != with.Length) return false;
            method.Invoke(on, with);
            return true;
        }

        private bool ProbeListen(Component on, string name, Action heard)
        {
            var unityEvent = Member(on, name) as UnityEventBase;
            return unityEvent != null && ModInterop.Hook(this, unityEvent, heard).Active;
        }

        // In the hand it's only a copy of its looks: the game's own object, with its scripts, is made when it's put down.
        private IEnumerator ProbeMake(string id, string name, Vector3 at, ModWorldObject[] into, bool sensorsOff = false)
        {
            into[0] = null;
            if (!ModWorldObjects.IsKnown(id)) { Finding($"{name}: this version has no such thing"); yield break; }
            yield return StandUp(LocalPc(), OnGround(at + new Vector3(0f, 0f, 20f)), at);
            bool done = false;
            string result = "no answer";
            ModWorldObject got = null;
            Action<ModRespawnResult, ModWorldObject> made = (r, o) =>
            {
                done = true;
                result = r.ToString();
                if (r == ModRespawnResult.Done && o != null) { got = o; _probed.Add(o); }
            };
            ModWorldObjects.SpawnStanding(id, at, Quaternion.identity, new ModStandingOptions { Works = true, Prepare = Harmless.Make }, made);
            yield return RunaWait(() => done, 20f, "the thing");
            if (got == null) { Check($"rund btnprobe, {name}: it is made", false, result); yield break; }
            bool answered = false;
            var put = ModRespawnResult.Failed;
            got.PutDown(at, Quaternion.identity, r => { put = r; answered = true; }, x => true);
            yield return RunaWait(() => answered, 20f, "the put-down");
            if (put != ModRespawnResult.Done) { Check($"rund btnprobe, {name}: put down", false, $"put down: {put}"); yield break; }
            if (sensorsOff) Info($"[btnprobe] {name}: {ProbeSensorsOff(got.GameObject)} sensor colliders off");
            yield return Wait(1.5f);
            bool real = got.IsValid && !got.IsHeld && ModInterop.Components(got.GameObject, typeof(HawkNetworkBehaviour), true).Count > 0;
            if (!real) { Check($"rund btnprobe, {name}: the game's own object is there", false, $"only a copy of its looks, held {got.IsHeld}"); yield break; }
            into[0] = got;
        }

        private void ProbeDelete()
        {
            foreach (var o in _probed)
                if (o != null && o.IsValid) o.Delete();
            _probed.Clear();
        }

        // A thing that flies: put down, let go, pushed. One that didn't get far says nothing about what it would have tripped.
        private IEnumerator ProbeLoose(string id, Vector3 at, Vector3 velocity, float least)
        {
            if (!ModWorldObjects.IsKnown(id)) { Finding($"{id}: this version has no such thing"); yield break; }
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            // Out of its way: a player where it arrives would block the put-down.
            var aside = flat == Vector3.zero ? new Vector3(0f, 0f, 20f) : Vector3.Cross(Vector3.up, flat.normalized) * 20f;
            yield return StandUp(LocalPc(), OnGround(at + aside), at);
            string what = id == ProbeCar ? "the car" : "the ball";
            ModWorldObject got = null;
            bool done = false;
            string result = "no answer";
            Action<ModRespawnResult, ModWorldObject> made = (r, o) => { done = true; result = r.ToString(); got = o; };
            if (id == ProbeCar)
                ModWorldObjects.SpawnStanding(id, at, Quaternion.identity, new ModStandingOptions { Works = true, Drives = true, Prepare = Harmless.Make }, made);
            else
                ModWorldObjects.Spawn(id, at, Quaternion.identity, Harmless.Make, made);
            yield return RunaWait(() => done, 20f, "the loose thing");
            if (got == null || !got.IsValid) { Check($"rund btnprobe: {what} is made", false, result); yield break; }
            _probed.Add(got);
            bool answered = false;
            var put = ModRespawnResult.Failed;
            got.PutDown(at, Quaternion.identity, r => { put = r; answered = true; }, x => true);
            yield return RunaWait(() => answered, 20f, "the put-down");
            if (put != ModRespawnResult.Done) { Check($"rund btnprobe: {what} is put down", false, $"put down: {put}"); got.Delete(); yield break; }
            got.Loosen();
            yield return new WaitForFixedUpdate();
            var body = got.GameObject.GetComponent<Rigidbody>();
            if (body == null) body = got.GameObject.GetComponentInChildren<Rigidbody>();
            if (body == null) { Check($"rund btnprobe: {what} flies", false, "no body after it was let go"); got.Delete(); yield break; }
            var start = body.position;
            body.velocity = velocity;
            yield return Wait(3f);
            float went = body == null ? float.NaN : Vector3.Distance(start, body.position);
            // With nothing asked of the way it goes, what it sets off is the check: the distance is only logged.
            if (least <= 0f) Info($"[rund] btnprobe: {what} moved {went:F2} m in 3 s");
            else Check($"rund btnprobe: {what} flies", !(went < least), $"{went:F2} m in 3 s, at least {least:F1}");
            if (got.IsValid) got.Delete();
        }

        private IEnumerator RundButtonsSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund btnprobe", at);
            if (!at.Ok) yield break;
            // The fly camera of Build Mode would keep the pictures' camera from starting, and nobody walks while flying.
            yield return DoorOnFoot();
            _probeFound = _probeMissing = 0;
            _probeMute.Clear();
            using (_probeLog = new LogCapture(true))
            try
            {
                var spot = OnGround(_field + new Vector3(0f, 0f, -20f));
                yield return Guard("rund btnprobe: lasers", ProbeLasers(spot), 180f);
                ProbeDelete();
                yield return Guard("rund btnprobe: buttons and the lever", ProbePressers(spot), 180f);
                ProbeDelete();
                yield return Guard("rund btnprobe: doors and devices", ProbeSwitched(spot), 600f);
                ProbeDelete();
                yield return Guard("rund btnprobe: a door with someone there", ProbeDoorways(spot), 150f);
                ProbeDelete();
                yield return Guard("rund btnprobe: sounds and going away", ProbeAway(spot), 180f);
            }
            finally { ProbeDelete(); }
            yield return EndCamera();
            Check("rund btnprobe: the scripts were found", _probeFound > 0 && _probeMissing == 0, $"{_probeFound} found, {_probeMissing} missing");
            _rundDone = true;
        }

        private IEnumerator ProbeLasers(Vector3 spot)
        {
            var made = new ModWorldObject[1];
            foreach (var id in new[] { LaserWall, LaserWire })
            {
                string name = id == LaserWall ? "Laser Trip Wire Wall" : "Laser Trip Wire";
                int errors = _probeLog.Count;
                yield return ProbeMake(id, name, spot, made);
                if (made[0] == null) continue;
                var laser = ProbeScripts(made[0], name, "BankLazer").FirstOrDefault();
                if (laser == null) { ProbeDelete(); continue; }
                Finding($"{name}: networkObject {(Member(laser, "networkObject") == null ? "missing" : "there")}, on {Member(laser, "bOn")}");
                var hook = ModInterop.Hook(this, laser, "onAlerted", (Action<object>)(_ => _probeTrips++));
                if (!hook.Active) Finding($"{name}: onAlerted can't be heard: {hook.Error}");
                var trigger = Member(laser, "triggerEvent") as Component;
                var box = trigger == null ? null : trigger.GetComponentInChildren<Collider>(true);
                if (box == null) { Finding($"{name}: no trigger box"); continue; }
                var bounds = box.bounds;
                var through = bounds.size.x < bounds.size.z ? Vector3.right : Vector3.forward;
                var middle = OnGround(new Vector3(bounds.center.x, bounds.center.y, bounds.center.z));
                Finding($"{name}: trigger box {bounds.size.x:F2} x {bounds.size.y:F2} x {bounds.size.z:F2} m, its lowest point {bounds.min.y - middle.y:F2} m up");
                yield return Look("rund btnprobe", bounds.center + through * 8f + Vector3.up * 3f, bounds.center, 1f);
                yield return Shot("rund-btn-laser-" + name.Split(' ').Last().ToLowerInvariant() + "-on");
                yield return EndCamera();

                _probeTrips = 0;
                yield return StandUp(LocalPc(), middle - through * 2.5f, middle);
                yield return WalkTowards(middle + through * 2.5f, 3f, null, 0f);
                yield return Wait(1f);
                Finding($"{name}: a player walking through tripped it {_probeTrips} times");
                _probeTrips = 0;
                float t0 = Time.time;
                yield return WalkTowards(middle - through * 2.5f, 3f, () => _probeTrips >= 1, 0f);
                yield return WalkTowards(middle + through * 2.5f, 3f, () => _probeTrips >= 2, 0f);
                Finding($"{name}: to and fro, {_probeTrips} trips in {Time.time - t0:F1} s");
                yield return StandUp(LocalPc(), middle - through * 6f, middle);
                _probeTrips = 0;
                yield return ProbeLoose(ProbeBall, bounds.center - through * 2f, through * 8f, 2f);
                Finding($"{name}: a ball thrown through tripped it {_probeTrips} times");
                _probeTrips = 0;
                yield return ProbeLoose(ProbeCar, middle - through * 6f + Vector3.up, through * 10f, 2f);
                Finding($"{name}: a car sent through tripped it {_probeTrips} times");

                Call(laser, "ServerSetOn", false);
                yield return Wait(1f);
                Finding($"{name}: set off, on {Member(laser, "bOn")}, trigger box active {box.gameObject.activeInHierarchy}, "
                    + $"parts off: {ProbeOff(laser)}");
                yield return Look("rund btnprobe", bounds.center + through * 8f + Vector3.up * 3f, bounds.center, 1f);
                yield return Shot("rund-btn-laser-" + name.Split(' ').Last().ToLowerInvariant() + "-off");
                yield return EndCamera();
                yield return StandUp(LocalPc(), middle, middle + through);
                yield return Wait(1f);
                _probeTrips = 0;
                Call(laser, "ServerSetOn", true);
                yield return Wait(2f);
                Finding($"{name}: set on with a player in the beam, on {Member(laser, "bOn")}, box active {box.gameObject.activeInHierarchy}, "
                    + $"tripped by itself {_probeTrips} times");
                yield return StandUp(LocalPc(), middle - through * 6f, middle);
                ProbeErrorsSince(errors, name);
                ProbeDelete();
            }
        }

        // The things a laser switches with its beams, by name, and whether each is active.
        private static string ProbeOff(Component laser) => string.Join(", ", ModInterop.Items<GameObject>(Member(laser, "onGameObjects"))
            .Where(g => g != null).Select(g => g.name + (g.activeSelf ? " still active" : " off")).ToArray());

        private IEnumerator ProbePressers(Vector3 spot)
        {
            var made = new ModWorldObject[1];
            foreach (var (id, name) in new[] { ("cfc1d20332626084caaa5a79a80b1ef8", "Hot Engine Button"),
                ("bbacaa590988b894395874437c7b11b5", "Cold Engine Button"), ("1f36308f58fb34d4f81693adc73c197b", "Large TV Remote") })
            {
                int errors = _probeLog.Count;
                yield return ProbeMake(id, name, spot, made);
                if (made[0] == null) continue;
                var button = ProbeScripts(made[0], name, "StandButton").FirstOrDefault();
                if (button == null) { ProbeDelete(); continue; }
                int presses = 0;
                if (!ProbeListen(button, "onButtonPressed", () => presses++)) Finding($"{name}: its event can't be heard");
                var collider = button.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.isTrigger) ?? button.GetComponentInChildren<Collider>(true);
                var top = collider == null ? spot + Vector3.up : collider.bounds.center + Vector3.up * collider.bounds.extents.y;
                yield return StandUp(LocalPc(), top + Vector3.up * 0.5f, top + Vector3.forward);
                yield return Wait(2f);
                Finding($"{name}: stepped on, {presses} events");
                yield return StandUp(LocalPc(), OnGround(spot + Vector3.forward * 6f), spot);
                yield return Wait(2f);
                presses = 0;
                yield return ProbeLoose(ProbeBall, top + Vector3.up * 1.5f, Vector3.down, 0f);
                Check($"rund btnprobe: the {name} is set off by a ball dropped on it", presses > 0, $"{presses} events");
                Finding($"{name}: a ball dropped on it, {presses} events");
                ProbeErrorsSince(errors, name);
                ProbeDelete();
            }

            int before = _probeLog.Count;
            yield return ProbeMake(PullLever, "Pull Lever", spot, made);
            if (made[0] == null) yield break;
            var lever = ProbeScripts(made[0], "Pull Lever", "ActionInteractLever").FirstOrDefault();
            if (lever == null) yield break;
            int pulled = 0, unpulled = 0;
            if (!ProbeListen(lever, "onLeverPulled", () => pulled++) || !ProbeListen(lever, "onLeverUnpulled", () => unpulled++))
                Finding("Pull Lever: its events can't be heard");
            yield return StandUp(LocalPc(), OnGround(spot + Vector3.forward * 1.2f), spot);
            for (int i = 0; i < 2; i++)
            {
                // The game's own way from the interact key.
                bool asked = Call(lever, "OnInteract", LocalPc());
                yield return Wait(3f);
                Finding($"Pull Lever: pull {i + 1} {(asked ? "asked" : "couldn't be asked")}, pulled {pulled}, let back {unpulled}");
                yield return Shot("rund-btn-lever-" + (i + 1));
            }
            ProbeErrorsSince(before, "Pull Lever");
        }

        // Which way every one of the thing's scripts says it is.
        private string ProbeState(string name, List<Component> scripts, string reader)
        {
            if (scripts.Count == 0) return "NOTHING ASKED";
            var said = scripts.Select(c => Member(c, reader)).ToList();
            if (said.Any(v => v == null) && _probeMute.Add(name))
                Check($"rund btnprobe, {name}: it says which way it is", false, $"no {reader} on {scripts[0].GetType().Name}");
            return string.Join(",", said.Select(v => (v ?? "?").ToString()).ToArray());
        }

        private IEnumerator ProbeSwitched(Vector3 spot)
        {
            var made = new ModWorldObject[1];
            foreach (var line in Switched)
            {
                var row = line.Split('|');
                string name = row[1], reader = row[4];
                int errors = _probeLog.Count;
                yield return ProbeMake(row[0], name, spot, made, row.Length > 5);
                if (made[0] == null) continue;
                var scripts = ProbeScripts(made[0], name, row[2]);
                if (scripts.Count == 0) { ProbeDelete(); continue; }
                var bounds = Box(made[0].GameObject);
                var from = bounds.center + new Vector3(0f, bounds.extents.y + 2f, Mathf.Max(bounds.size.x, bounds.size.y) + 4f);
                yield return Look("rund btnprobe", from, bounds.center, 1f);
                string said = $"{name}: {scripts.Count} x {row[2]}, as made {ProbeState(name, scripts, reader)}";
                var calls = row[3].Split(',');
                foreach (bool on in new[] { true, false, true })
                {
                    bool called = true;
                    foreach (var c in scripts)
                        called &= calls.Length == 2 ? Call(c, calls[on ? 0 : 1]) : Call(c, calls[0], on);
                    float t0 = Time.time;
                    var reached = new Outcome();
                    yield return RunaWait(() => scripts.Count > 0 && scripts.All(c => Equals(Member(c, reader), on)), 15f, "the state", reached);
                    said += $"; set {on}: {(called ? "" : "no such call, ")}{ProbeState(name, scripts, reader)} after {Time.time - t0:F1} s";
                    yield return Wait(name == "Mountain Base Doors" ? 11f : 2.5f);
                    yield return Shot("rund-btn-" + name.Replace(" ", "-").Replace("'", "").ToLowerInvariant() + (on ? "-on" : "-off"));
                }
                Finding(said);
                ProbeErrorsSince(errors, name);
                yield return EndCamera();
                ProbeDelete();
            }
        }

        private IEnumerator ProbeDoorways(Vector3 spot)
        {
            var made = new ModWorldObject[1];
            // A door with a sensor of its own, its sensor's colliders off.
            yield return ProbeMake(SlidingDoors, "Automatic Doors", spot, made);
            if (made[0] != null)
            {
                var door = ProbeScripts(made[0], "Automatic Doors", "AutomaticDoor");
                int off = ProbeSensorsOff(made[0].GameObject);
                var middle = Box(made[0].GameObject).center;
                var near = OnGround(new Vector3(middle.x, middle.y, middle.z + 1f));
                yield return StandUp(LocalPc(), near, spot);
                yield return Wait(4f);
                Finding($"Automatic Doors: {off} sensor colliders off, a player at 1 m, open {ProbeState("Automatic Doors", door, "IsOpen,bIsOpen")}");
                ProbeDelete();
            }

            // Posh Gate 2 shut onto a player in its doorway, with nothing that waits.
            yield return ProbeMake(PoshGate2, "Posh Gate 2", spot, made);
            if (made[0] == null) yield break;
            var gate = ProbeScripts(made[0], "Posh Gate 2", "AutomaticDoor");
            var shut = Box(made[0].GameObject).center;
            yield return StandUp(LocalPc(), OnGround(shut + Vector3.forward * 8f), shut);
            foreach (var c in gate) Call(c, "Set", true);
            yield return Wait(5f);
            var doorway = OnGround(shut);
            yield return StandUp(LocalPc(), doorway, doorway + Vector3.forward);
            var stood = LocalPc().GetPlayerTransform().position;
            foreach (var c in gate) Call(c, "Set", false);
            yield return Wait(6f);
            var now = LocalPc().GetPlayerTransform().position;
            Finding($"Posh Gate 2 shut onto a player: moved {Vector3.Distance(stood, now):F2} m ({now.y - stood.y:F2} up), open {ProbeState("Posh Gate 2", gate, "IsOpen,bIsOpen")}");
            yield return Look("rund btnprobe", shut + new Vector3(6f, 4f, 8f), shut, 1f);
            yield return Shot("rund-btn-gate-onto-player");
            yield return EndCamera();
            yield return StandUp(LocalPc(), OnGround(shut + Vector3.forward * 8f), shut);

            // Locked as a house for sale locks it: does it ignore Set, and does Unlock give it back?
            var locks = ProbeScripts(made[0], "Posh Gate 2", "BuyableHouseLock");
            Finding($"Posh Gate 2: {locks.Count} locks, locked as made {ProbeState("Posh Gate 2", locks, "IsLocked,bLocked")}");
            foreach (var l in locks) Call(l, "Lock");
            foreach (var c in gate) Call(c, "Set", true);
            yield return Wait(4f);
            var whileLocked = ProbeState("Posh Gate 2", gate, "IsOpen,bIsOpen");
            foreach (var l in locks) Call(l, "Unlock");
            foreach (var c in gate) Call(c, "Set", true);
            yield return Wait(4f);
            Finding($"Posh Gate 2: locked and set open, open {whileLocked}; unlocked and set open, open {ProbeState("Posh Gate 2", gate, "IsOpen,bIsOpen")}");
            ProbeDelete();

            // Beside a house for sale, if one is loaded. Nothing of the house's is called.
            var detect = UnityEngine.Object.FindObjectsOfType<Collider>().Where(c => c.isTrigger)
                .SelectMany(c => Scripts(c.gameObject, "BuyableHousePropDetect")).FirstOrDefault();
            var area = detect == null ? null : detect.GetComponent<Collider>();
            if (area == null) { Finding("house for sale: none is loaded here, not tried"); yield break; }
            var beside = OnGround(area.bounds.center);
            yield return StandUp(LocalPc(), beside + Vector3.forward * 12f, beside);
            yield return ProbeMake(PoshGate2, "Posh Gate 2", beside, made);
            if (made[0] == null) yield break;
            yield return Wait(5f);
            Finding($"house for sale at {beside}: a gate made in its area is locked {ProbeState("Posh Gate 2", ProbeScripts(made[0], "Posh Gate 2", "BuyableHouseLock"), "IsLocked,bLocked")}, "
                + $"the house's area says {Member(detect, "bLocked")}");
        }

        private IEnumerator ProbeAway(Vector3 spot)
        {
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            yield return DoorOnFoot();
            var type = GameType("WobblySoundRoomManager");
            var play = type?.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(m => m.Name == "PlayOneShot"
                && m.GetParameters() is var p && p.Length == 3 && p[0].ParameterType.IsEnum && p[1].ParameterType == typeof(string));
            if (play == null) Finding("sounds: no PlayOneShot by a path");
            else
                foreach (var sound in new[] { "event:/Objects/Objects_Treadmill_OnBeep", "event:/Objects/TreasureJob/Objects_MetalDetector_Beep", "event:/Objects/Objects_Button" })
                {
                    int errors = _probeLog.Count;
                    play.Invoke(null, new object[] { Enum.ToObject(play.GetParameters()[0].ParameterType, 0), sound, LocalPc().GetPlayerTransform().position });
                    yield return Wait(2f);
                    var warned = _probeLog.Since(errors).Where(Bad).ToList();
                    Finding($"sound {sound}: {(warned.Count == 0 ? "no warning" : warned[0])}");
                }

            var made = new ModWorldObject[1];
            var all = new[] { LaserWall, PullLever, SlidingDoors, PoshGate2 };
            var things = new List<ModWorldObject>();
            var names = new[] { "Laser Trip Wire Wall", "Pull Lever", "Automatic Doors", "Posh Gate 2" };
            for (int i = 0; i < all.Length; i++)
            {
                yield return ProbeMake(all[i], names[i], OnGround(spot + new Vector3(i * 12f - 18f, 0f, 0f)), made);
                if (made[0] != null) things.Add(made[0]);
            }
            int before = _probeLog.Count;
            var away = new Outcome();
            yield return Travel(_field.x + 200f, _field.z, () => Ground(_field.x + 200f, _field.z), away);
            yield return Wait(8f);
            yield return RunaField(back);
            yield return DoorOnFoot();
            yield return Wait(5f);
            Finding($"200 m away and back ({(away.Ok ? "reached" : away.Detail)}): {things.Count(o => o.IsValid)} of {things.Count} things still valid, "
                + $"{_probeLog.Since(before).Count(Bad)} errors in the log");
            ProbeErrorsSince(before, "going away");
        }
    }
}
