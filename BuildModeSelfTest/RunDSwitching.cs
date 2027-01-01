// Run D, s:buttons: the buttons in the game. Presses are
// real ones (a walk over a button or through a laser, the lever's own interact). Whatever can't be tried is a FAIL.
// Pictures rund-buttons-*. This file and RunDSwitching2, 3 and 4.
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
        private const string HotButton = "cfc1d20332626084caaa5a79a80b1ef8", ColdButton = "bbacaa590988b894395874437c7b11b5",
            TvRemote = "1f36308f58fb34d4f81693adc73c197b", PoshGate = "31d906d7be1227d468324fdfe4ef73ba",
            Garage2 = "1e3c9a5cc2dd1f544b83dbc285d8d8a4", FireDoor = "145ee692211a0444eaf1af0bfb8b677a",
            FieldDoor = "0b7731a3b516e9340b1b93e46c9c753e", GiantTv = "afd12f49eff47184a8bbffc1d05147d2";

        // Id in the file, key, place beside the open ground.
        private static readonly (string Id, string Key, float X, float Z)[] YardPressers =
        {
            ("sw-hot", HotButton, -20f, -12f), ("sw-cold", ColdButton, -12f, -12f), ("sw-remote", TvRemote, -4f, -12f),
            ("sw-lever", PullLever, 4f, -12f), ("sw-wall", LaserWall, 12f, -12f), ("sw-wire", LaserWire, 20f, -12f),
        };

        private static readonly (string Id, string Key, float X, float Z)[] YardTargets =
        {
            ("sw-slide", SlidingDoors, -30f, -28f), ("sw-swing", PoshGate, -15f, -28f), ("sw-shutter", Garage2, 0f, -28f),
            ("sw-turn", FireDoor, 15f, -28f), ("sw-field", FieldDoor, 30f, -28f), ("sw-gate", PoshGate2, -24f, -46f),
            ("sw-tv", GiantTv, -6f, -46f), ("sw-laser", LaserWire, 6f, -46f),
        };

        private readonly Dictionary<string, int> _swPresses = new Dictionary<string, int>();

        private int Presses(string id) => _swPresses.TryGetValue(id, out int n) ? n : 0;

        // s:buttons and s:buttons2: two launches, so that each stays under half an hour.
        private IEnumerator RundSwitchingSection(int which)
        {
            var at = new Outcome();
            yield return RundOpenGround("rund buttons", at);
            if (!at.Ok) yield break;
            yield return DoorOnFoot();
            _swPresses.Clear();
            Action<string, ModPlayer> pressed = (id, _) => _swPresses[id] = Presses(id) + 1;
            Switches.Pressed += pressed;
            using (var log = new LogCapture(true))
            try
            {
                if (which == 6) { yield return SwPart("run through as it opens: sw-iron", SwIronThrough(), 100f); }
                else if (which == 5) yield return SwFix4();
                else if (which == 4) yield return SwFix3();
                else if (which == 3) yield return SwFix2();
                else if (which == 2)
                {
                    yield return SwPart("the remote", SwRemote(), 120f);
                    yield return SwPart("one walk, one press", SwCounts(), 240f);
                    yield return SwPart("doors wait", SwDoors(), 1100f);
                    yield return SwPart("a door that opens onto somebody", SwOntoBoth(), 260f);
                }
                else if (which == 0)
                {
                    yield return SwPart("every presser on every kind", SwMatrix(), 420f);
                    yield return SwPart("one walk, one press", SwCounts(), 240f);
                    yield return SwPart("doors wait", SwDoors(), 1100f);
                    yield return SwPart("undo and redo, and a put-down by hand", SwUndone(), 300f);
                    yield return SwPart("a laser in a doorway", SwLaserDoorway(), 180f);
                }
                else
                {
                    yield return SwPart("save and load, and leaving the world", SwSaved(), 400f);
                    yield return SwPart("streaming out and in", SwStreamed(), 300f);
                    yield return SwPart("a moved house", SwHouse(), 300f);
                    yield return SwPart("leaving Build Mode", SwLeftBuildMode(), 200f);
                    yield return SwPart("beside a house for sale", SwForSale(), 200f);
                    yield return SwPart("the real bank", SwBank(), 300f);
                    yield return SwPart("a crate on a button", SwCrate(), 400f);
                    yield return SwPart("frame cost", SwCost(), 400f);
                }
                var bad = log.Lines.Where(l => l.Contains("no doorway is known") || l.Contains("The boxes of ") || l.Contains("A button's work with")
                    || l.Contains("on this game version: it isn't switched") || l.Contains("Switches.") && l.Contains("listener failed")
                    || l.Contains("Hands on a door can't be looked at")
                    || l.Contains("doesn't switch")).ToList();
                foreach (var line in bad.Take(8)) Info("[rund] buttons: " + (line.Length > 300 ? line.Substring(0, 300) : line));
                Check("rund buttons: the mod reported nothing wrong", bad.Count == 0, $"{bad.Count} lines");
            }
            finally { Switches.Pressed -= pressed; }
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator SwPart(string name, IEnumerator code, float limit)
        {
            _swDone = false;
            float game = Time.time, real = Time.realtimeSinceStartup;
            int frames = Time.frameCount;
            yield return Guard("rund buttons: " + name, code, limit);
            float g = Time.time - game, r = Time.realtimeSinceStartup - real;
            Info($"[rund] clock: {name}: game {g:F1} s in {r:F1} s ({g / r:F2}), {(Time.frameCount - frames) / r:F0} fps, timeScale {Time.timeScale}");
            Check($"rund buttons, {name}: ran to its end", _swDone);
        }

        private bool _swDone;

        private static ModWorldObject SwLive(string id) => Overlay.LiveOfOurs(id, out var o) && !o.IsHeld ? o : null;

        // The game's scripts of a thing of ours, read as the mod reads them; null for a lamp.
        private static GameThing SwThing(string id)
        {
            var o = SwLive(id);
            var kind = Overlay.KindOf(id);
            return o == null || kind == null || kind.Kind == SwitchHow.Lamp ? null : GameFields.Make(kind, o.GameObject, out _);
        }

        // What the thing itself says, and for a lamp the record.
        private static bool SwIs(string id, GameThing thing, bool on) => thing != null ? thing.State() == (on ? 1 : 0)
            : id != "sw-lamp" ? Switches.IsOn(id) == on : LampLight(id) != null && LampLight(id).enabled == on;

        private IEnumerator SwYard(IEnumerable<(string Id, string Key, float X, float Z)> things, bool lamp, Outcome result, float settle = 16f)
        {
            // The last yard goes first and is waited out: the ids are used again, and the next one would stand on its roofs.
            var kept = new HashSet<string>(MapFile.Parse(RundBaseText()).Items.Select(i => i.Id));
            var old = RunaRecords().Where(r => !kept.Contains(r.Id)).Select(r => RundLive(r.Id)?.GameObject).Where(g => g != null).ToList();
            result.Ok = UseFile(RundBaseText());
            if (result.Ok) yield return RunaWait(() => old.All(g => g == null || !g.activeInHierarchy), 30f, "the last yard to go", result);
            if (!result.Ok) { Check("rund buttons: the last yard is gone", false, $"{old.Count(g => g != null && g.activeInHierarchy)} of {old.Count} still stand"); yield break; }
            yield return Wait(0.5f);
            var records = new StringBuilder();
            foreach (var t in things)
            {
                if (!ModWorldObjects.IsKnown(t.Key)) { Check($"rund buttons: this version has {t.Id}", false, t.Key); continue; }
                var spot = OnGround(_field + new Vector3(t.X, 0f, t.Z));
                if (Mathf.Abs(spot.y - _field.y) > 1.5f)
                {
                    Check($"rund buttons: the ground under {t.Id} is the open field's", false, $"{spot.y:F2} at {spot:F1}, the field {_field.y:F2}");
                    result.Ok = false;
                    yield break;
                }
                // Its pivot is its top edge: the leaf hangs this far below.
                if (t.Key == FireDoor) spot += Vector3.up * 6.54f;
                if (records.Length > 0) records.Append(',');
                records.Append(RunaLine(t.Id, t.Key, t.Id, spot));
            }
            if (lamp) RundLine(records, "sw-lamp", Shapes.LampDome, OnGround(_field + new Vector3(14f, 0f, -46f)) + Vector3.up * 2f, 0f, 1f, 0.5f, 1f);
            yield return RundPlant("rund buttons", records, result);
            if (!result.Ok) yield break;
            // A press counts 5 s after its button arrived, 15 while things are still coming.
            yield return Wait(settle);
        }

        // The pressing box where the record stands, and the way through it (its thinner side).
        private static bool SwBox(string id, out Vector3 middle, out Vector3 through)
        {
            middle = through = default;
            var kind = Overlay.KindOf(id);
            var boxes = kind == null ? null : GameFields.Trigger(kind.Key);
            if (boxes == null || !Overlay.RecordPose(id, out var pos, out var rot)) return false;
            var box = boxes[0];
            var centre = pos + rot * box.Centre;
            through = Flat(rot * box.Turn * (box.Half.x < box.Half.z ? Vector3.right : Vector3.forward));
            middle = new Vector3(centre.x, pos.y, centre.z);
            return through != Vector3.zero;
        }

        private IEnumerator SwWalkOver(string id, Vector3 middle, Vector3 through, float way)
        {
            yield return WalkTowards(middle + through * (2.2f * way), 3f, null, 0.8f);
        }

        // One real press: a walk over or through, or the lever's interact.
        private IEnumerator SwPress(string id, Outcome result)
        {
            result.Ok = false;
            var o = SwLive(id);
            if (o == null) { result.Detail = "the presser isn't there"; yield break; }
            if (Overlay.KindOf(id).Presses == MapOverlay.Presses.Lever)
            {
                var lever = Scripts(o.GameObject, "ActionInteractLever").FirstOrDefault();
                yield return StandUp(LocalPc(), OnGround(o.GameObject.transform.position + Vector3.forward * 1.2f), o.GameObject.transform.position);
                result.Ok = lever != null && Call(lever, "OnInteract", LocalPc());
                result.Detail = lever == null ? "no lever script" : result.Ok ? "" : "no OnInteract";
                yield break;
            }
            if (!SwBox(id, out var middle, out var through)) { result.Detail = "its pressing box isn't known"; yield break; }
            if (Overlay.KindOf(id).Key == TvRemote && Overlay.RecordPose(id, out var at, out var turned))
            {
                // Along the slab, from on top of it: the character doesn't climb its side.
                var ground = OnGround(middle + Vector3.forward * 8f);
                yield return StandUp(LocalPc(), ground, middle);
                float tall = Hips().y - ground.y;
                through = Flat(turned * Vector3.back);
                yield return StandUp(LocalPc(), OnGround(middle - through * 2.2f), middle);
                float up = Hips().y - at.y;
                if (up < 0.6f || up < tall + 0.4f) { result.Detail = $"not on the remote: {up:F2} m over it, {tall:F2} on the ground"; yield break; }
            }
            else yield return StandUp(LocalPc(), middle - through * 2.2f, middle);
            yield return SwWalkOver(id, middle, through, 1f);
            result.Ok = true;
        }

        private IEnumerator SwMatrix()
        {
            // Every press switches every kind over, both ways.
            var ready = new Outcome();
            yield return SwYard(YardPressers.Concat(YardTargets), true, ready);
            if (!ready.Ok) yield break;
            var targets = YardTargets.Select(t => t.Id).Concat(new[] { "sw-lamp" }).ToList();
            foreach (var t in targets)
            {
                Check($"rund buttons, {t}: it stands and can be switched", (t == "sw-lamp" || SwLive(t) != null) && Switches.Can(t));
                var kind = Overlay.KindOf(t);
                if (kind != null && GameFields.IsDoor(kind))
                    Check($"rund buttons, {t}: its doorway is known", GameFields.Doorway(kind.Key) != null);
            }
            foreach (var p in YardPressers)
            {
                var o = SwLive(p.Id);
                var kind = Overlay.KindOf(p.Id);
                if (o == null || kind == null) { Check($"rund buttons, {p.Id}: it stands", false); continue; }
                if (kind.Presses != MapOverlay.Presses.Lever)
                {
                    // The kind of its triggers: the mod reads boxes only, any other leaves double presses.
                    var parts = Scripts(o.GameObject, kind.Presses == MapOverlay.Presses.Step ? "StandButton" : "ColliderTriggerEvent");
                    var all = parts.SelectMany(c => c.GetComponentsInChildren<Collider>(true)).Where(c => c.isTrigger).ToList();
                    int boxed = parts.SelectMany(c => c.GetComponentsInChildren<BoxCollider>(true)).Count(c => c.isTrigger);
                    Check($"rund buttons, {p.Id}: its triggers are boxes and known", all.Count > 0 && boxed == all.Count && GameFields.Trigger(kind.Key) != null,
                        $"{all.Count} triggers, {boxed} boxes, known {GameFields.Trigger(kind.Key) != null}");
                }
                Check($"rund buttons, {p.Id}: its lines are made", Overlay.SetLinks(p.Id, targets, Player(0)), $"{targets.Count} targets");
            }
            yield return Wait(2f);
            SwHooks();
            yield return SwPicture("door-1-shut", "sw-slide");
            var things = targets.ToDictionary(t => t, t => SwThing(t));
            foreach (var p in YardPressers)
            {
                if (SwLive(p.Id) == null) continue;
                var was = targets.ToDictionary(t => t, t => Switches.IsOn(t));
                int before = Presses(p.Id);
                var doors = targets.Where(t => t != "sw-lamp" && things[t] != null && Overlay.KindOf(t) is SwitchKind k
                    && GameFields.IsDoor(k) && k.Kind != SwitchHow.Field)
                    .ToDictionary(t => t, t => new SwWatch($"rund buttons, {p.Id}, {t}", t, things[t], SwLive(t).GameObject.transform.position, Vector3.forward, SwPoses(t)));
                var went = doors.Keys.ToDictionary(t => t, t => 0f);
                var did = new Outcome();
                yield return SwPress(p.Id, did);
                if (!did.Ok) { Check($"rund buttons, {p.Id}: it is pressed", false, did.Detail); continue; }
                float t0 = Time.realtimeSinceStartup;
                var there = new Dictionary<string, float>();
                while (Time.realtimeSinceStartup - t0 < 15f && there.Count < targets.Count)
                {
                    foreach (var t in targets)
                        if (!there.ContainsKey(t) && SwIs(t, things[t], !was[t])) there[t] = Time.realtimeSinceStartup - t0;
                    foreach (var d in doors) went[d.Key] = Mathf.Max(went[d.Key], d.Value.Gap());
                    yield return null;
                }
                while (Time.realtimeSinceStartup - t0 < 3f)
                {
                    foreach (var d in doors) went[d.Key] = Mathf.Max(went[d.Key], d.Value.Gap());
                    yield return null;
                }
                foreach (var d in went) Check($"rund buttons, {p.Id}: {d.Key}'s leaves move", d.Value > 0.5f, $"{d.Value:F2} m");
                Check($"rund buttons, {p.Id}: one press", Presses(p.Id) == before + 1, $"{Presses(p.Id) - before}");
                foreach (var t in targets)
                    Check($"rund buttons, {p.Id} switches {t}", there.ContainsKey(t) && (t == "sw-lamp" || things[t] != null),
                        there.TryGetValue(t, out float s) ? $"{(was[t] ? "off" : "on")} {s:F1} s after the walk" : $"still {(was[t] ? "on" : "off")} after 15 s");
                if (p.Id == "sw-hot") yield return SwPicture("door-2-open", "sw-slide");
                yield return Wait(3f);
            }
            _swDone = true;
        }

        // Every hook the mod holds is on.
        private void SwHooks()
        {
            var entries = (IDictionary)typeof(Overlay).Assembly.GetType("MapOverlay.Linked").GetField("Entries",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            foreach (var p in YardPressers)
            {
                var entry = entries[p.Id];
                var hooks = entry == null ? new List<object>() : ((IEnumerable)entry.GetType().GetField("Hooks", Inner).GetValue(entry)).Cast<object>().ToList();
                int on = hooks.Count(h => h != null && Equals(Member(h, "Active"), true));
                Check($"rund buttons, {p.Id}: every hook is on", hooks.Count > 0 && on == hooks.Count, $"{on} of {hooks.Count}");
            }
        }

        private IEnumerator SwPicture(string name, string door)
        {
            var o = SwLive(door);
            if (o == null) { Check($"rund buttons: picture {name}", false, "the door isn't there"); yield break; }
            var middle = Box(o.GameObject).center;
            yield return Look("rund buttons", middle + new Vector3(5f, 4f, 10f), middle, 1f);
            yield return Shot("rund-buttons-" + name);
            yield return EndCamera();
        }

        // Ten walks and 5 s of standing, over a button and through a laser: each is one press.
        private IEnumerator SwCounts()
        {
            var ready = new Outcome();
            yield return SwYard(YardPressers.Where(p => p.Id == "sw-hot" || p.Id == "sw-wall"), true, ready);
            if (!ready.Ok) yield break;
            // The mod hooks a step button only when it has lines.
            foreach (var id in new[] { "sw-hot", "sw-wall" })
                Check($"rund buttons, {id}: its line to the lamp is made", Overlay.SetLinks(id, new[] { "sw-lamp" }, Player(0)));
            yield return Wait(2f);
            foreach (var id in new[] { "sw-hot", "sw-wall" })
            {
                if (!SwBox(id, out var middle, out var through)) { Check($"rund buttons, {id}: its pressing box is known", false); continue; }
                yield return StandUp(LocalPc(), middle - through * 2.2f, middle);
                int before = Presses(id);
                for (int i = 0; i < 10; i++) yield return SwWalkOver(id, middle, through, i % 2 == 0 ? 1f : -1f);
                Check($"rund buttons, {id}: ten walks are ten presses", Presses(id) - before == 10, $"{Presses(id) - before}");
                // Put there, not walked: the character runs on for metres after the stick.
                yield return StandUp(LocalPc(), middle - through * 3f, middle);
                yield return Wait(1f);
                before = Presses(id);
                yield return StandUp(LocalPc(), middle, middle + through);
                yield return Wait(5f);
                float off = Vector3.Distance(Flat2D(Hips()), Flat2D(middle));
                Check($"rund buttons, {id}: standing on it 5 s is one press", off < 0.8f && Presses(id) - before == 1,
                    $"{Presses(id) - before} presses, {off:F2} m from its middle");
            }
            _swDone = true;
        }

        private static Vector3 Flat2D(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ------------------------------------------------------------------ doors

        private IEnumerator SwDoors()
        {
            // One door of each kind, each by itself in the file with a button far to the side.
            foreach (var (id, runIn) in new[] { ("sw-slide", true), ("sw-gate", true), ("sw-swing", true), ("sw-shutter", true), ("sw-turn", true), ("sw-field", false) })
                yield return Guard("rund buttons, waiting: " + id, SwDoor(id, runIn), 300f);
            _swDone = true;
        }

        // The trigger colliders of a door's own sensors that are on.
        private static int SwSensorsOn(string id) => SwLive(id) is ModWorldObject o
            ? Scripts(o.GameObject, "ColliderTriggerEvent").SelectMany(c => c.GetComponents<Collider>()).Count(x => x.isTrigger && x.enabled) : -1;

        // The middle of the doorway, or of its largest box: whichever a body there is found in.
        private static List<Vector3> SwDoorway(string id, out Vector3 through)
        {
            through = Vector3.forward;
            var leaves = GameFields.Doorway(Overlay.KindOf(id).Key);
            if (leaves == null || !Overlay.RecordPose(id, out var pos, out var rot)) return null;
            var big = leaves.OrderByDescending(l => l.Half.x * l.Half.y * l.Half.z).First();
            through = Flat(rot * big.Turn * (big.Half.x < big.Half.z ? Vector3.right : Vector3.forward));
            var middle = Vector3.zero;
            foreach (var l in leaves) middle += l.Centre / leaves.Length;
            var go = SwLive(id).GameObject.transform;
            return new[] { pos + rot * middle, pos + rot * big.Centre }
                .Select(c => Ground(c.x, c.z, x => x.transform.IsChildOf(go)) ?? new Vector3(c.x, pos.y, c.z)).ToList();
        }

        private IEnumerator SwUntil(GameThing thing, bool on, float seconds, Outcome result)
        {
            float t0 = Time.realtimeSinceStartup;
            yield return Until(() => thing.State() == (on ? 1 : 0), seconds, result);
            result.Detail = $"state {thing.State()} after {Time.realtimeSinceStartup - t0:F1} s";
        }

        // Stays where they are while the door is told to shut, can walk away, and it shuts behind them. The watch was begun
        // before the order.
        private IEnumerator SwWaited(string what, SwWatch watch, GameThing thing, bool open, Vector3 spot, Vector3 through)
        {
            var stood = Hips();
            yield return SwSampled(watch, 6f);
            float moved = Vector3.Distance(stood, Hips());
            bool waits = thing.State() == (open ? 1 : 0) && !watch.Ended;
            Check($"{what}: it waits", waits, $"state {thing.State()}; {watch.Summary()}; {watch.Place()}");
            if (!waits) yield break;
            Check($"{what}: nobody is moved", watch.WasInWay && watch.Moved < 0.5f && !watch.Knocked,
                watch.WasInWay ? $"{watch.Moved:F2} m at most, {moved:F2} at the end, knocked {watch.Knocked}" : "not tried: never in the way");
            var from = Hips();
            yield return WalkTowards(spot + through * 6f, 4f, () => { watch.Sample(); return false; }, 0f);
            yield return SwSampled(watch, 0.5f);
            float walked = Vector3.Distance(Flat2D(from), Flat2D(Hips()));
            if (walked < 2f) yield return WalkTowards(spot - through * 6f, 5f, () => { watch.Sample(); return false; }, 0.5f);
            walked = Vector3.Distance(Flat2D(from), Flat2D(Hips()));
            Check($"{what}: they can walk away", walked >= 2f, $"{walked:F2} m");
            float t0 = Time.realtimeSinceStartup;
            yield return SwSampled(watch, 15f, () => thing.State() == (open ? 0 : 1) && watch.Gap() <= SwShutGap);
            Check($"{what}: it shuts when they've gone", thing.State() == (open ? 0 : 1) && watch.Gap() <= SwShutGap,
                $"state {thing.State()}, {watch.Gap():F2} m from shut after {Time.realtimeSinceStartup - t0:F1} s more; {watch.Summary()}");
        }

        private IEnumerator SwDoor(string id, bool runIn)
        {
            string what = "rund buttons, " + id;
            var line = YardTargets.First(t => t.Id == id);
            var ready = new Outcome();
            yield return SwYard(new[] { (id, line.Key, line.X, line.Z), ("sw-remote", TvRemote, line.X + (line.X > 0f ? -12f : 12f), -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            var kind = Overlay.KindOf(id);
            var thing = SwThing(id);
            var spots = thing == null ? null : SwDoorway(id, out _);
            if (spots == null) { Check($"{what}: it has its scripts and a doorway", false); yield break; }
            SwDoorway(id, out var through);
            // Shut as planted. The force field has no leaves.
            var shut = kind.Kind == SwitchHow.Field ? null : SwPoses(id);
            var middleOf = spots[0];
            // The force field is in the way when it is on; every other door when it is off.
            bool open = kind.Kind != SwitchHow.Field;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            var got = new Outcome();

            // Told to shut with somebody standing in it.
            Switches.Set(id, open, true);
            yield return SwUntil(thing, open, 20f, got);
            if (!got.Ok) { Check($"{what}: the button's state opens it", false, got.Detail); yield break; }
            yield return Wait(5f);   // the leaves come to rest
            // Turning leaves: `through` points to the side they turn to.
            var swept = shut == null ? null : SwSwept(id);
            if (swept != null && swept.Count > 0 && Vector3.Dot(swept[0].Spot - middleOf, through) < 0f) through = -through;
            Vector3 spot = default;
            bool found = false;
            foreach (var s in spots)
            {
                yield return StandUp(LocalPc(), s, s + through);
                yield return Wait(1f);
                Overlay.RecordPose(id, out var pos, out var rot);
                if (GameFields.Who(GameFields.Doorway(kind.Key), pos, rot) != 1) continue;
                (spot, found) = (s, true);
                break;
            }
            if (!found) { Check($"{what}: a player can stand in its doorway", false, $"tried {string.Join(" and ", spots.Select(s => s.ToString("F1")).ToArray())}"); yield break; }
            var watch = new SwWatch(what + ", standing in it", id, thing, spot, through, shut);
            watch.Begin();
            Switches.Set(id, !open, true);
            Info($"[rund] {what}: told to shut with the player in the doorway; {watch.Place()}");
            yield return SwWaited(what + ", standing in it", watch, thing, open, spot, through);

            // Somebody who runs in while it shuts.
            if (runIn) yield return SwRunIn(id, thing, open, spot, through, shut);

            // Open by its own sensor when it is connected, then the line cut with the player near.
            if (kind.OwnSensor)
            {
                Overlay.SetLinks("sw-remote", new string[0], Player(0));
                yield return Wait(2f);
                yield return StandUp(LocalPc(), spot, spot + through);
                yield return SwUntil(thing, true, 15f, got);
                Check($"{what}, open by itself: its own sensor opens it", got.Ok, got.Detail);
                if (!got.Ok) yield break;
                yield return Wait(3f);
                yield return StandUp(LocalPc(), spot, spot + through);
                var connected = new SwWatch(what + ", open when connected", id, thing, spot, through, shut);
                bool inWay = connected.InWay();
                Check($"{what}, open when connected: the player is in the way", inWay, connected.Place());
                connected.Begin();
                Overlay.SetLinks("sw-remote", new[] { id }, Player(0));
                if (inWay) yield return SwWaited(what + ", open when connected", connected, thing, true, spot, through);
                // Past the 2 s the mod watches a shutting door for, and further off than an arm reaches.
                yield return Wait(3f);
                yield return StandUp(LocalPc(), spot - through * 2f, spot);
                yield return Wait(3f);
                Check($"{what}: connected, it stays shut with the player at 2 m", thing.State() == 0,
                    $"state {thing.State()}, in the way {connected.InWay()}, sensor colliders on {SwSensorsOn(id)}");
                Overlay.SetLinks("sw-remote", new string[0], Player(0));
                yield return SwUntil(thing, true, 1.5f, got);
                Check($"{what}: the line cut, it opens within a second or so", got.Ok, got.Detail);
            }

            if (id == "sw-swing" || id == "sw-turn")
            {
                Check($"{what}: the line is made for the sweep", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
                yield return SwSweep(id, thing, middleOf, through, shut);
            }
        }
    }
}
