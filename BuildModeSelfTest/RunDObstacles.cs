// The shared round's rows of moving obstacles that go through Build Mode and through a loaded map: M51, M52, M54, and P06 on Game Pass. M53 is the Map Editor test's. An obstacle the
// game doesn't have is a SKIP. The map "obstacles" is one of the round's maps (-p:RoundData).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using Round;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string ObHammer = "fa01a3d1ee551b04a9a97ea6c6bba358", ObDisc = "f2a524713a8896241866b32dd40078a6",
            ObDrum = "14778ee841101a6428a3bab43ad66b14", ObSideGlove = "81bfcf1cec8177740a6e045707456317",
            ObPad = "58729d4c91fd7784f9ece48ddc27f748", ObHatchback = "bc198c83894aae641944afcfa1591689";

        private static string ObName(string key) => Catalogue.Find(key)?.Name ?? key;

        private static bool ObThere(string row, string key)
        {
            if (Catalogue.Find(key) != null && ModWorldObjects.IsKnown(key)) return true;
            Skip($"{row}: {ObName(key)}", "not in this game");
            return false;
        }

        private static int ObLines(LogCapture log) => log.Lines.Count(l => l.Contains("[obstacle] on "));

        private static float ObBottom(ModWorldObject o) =>
            o.GameObject.transform.position.y + Overlay.Underside(o, o.GameObject.transform.rotation);

        private static Mover ObMover(ModWorldObject o, string key) =>
            new Mover(ObName(key), o.GameObject, ObName(key).Contains("Cannon"));

        /// <summary>The new obstacle of this kind that stands, or null.</summary>
        private static ModWorldObject ObNew(string key) =>
            NewOnes().FirstOrDefault(o => o.IsValid && !o.IsPlain && !o.IsHeld && o.Origin.PrefabId == key);

        /// <summary>Taken from the Build menu, aimed at a place on the ground and put down with Use. No "same again" after it.</summary>
        private IEnumerator ObByMenu(ModPlayer p, string key, Vector3 target, List<ModWorldObject> got)
        {
            bool again = BuildMode.NoAgain;
            BuildMode.NoAgain = true;
            var taken = new Outcome();
            yield return TakeNew(p, ObName(key), taken);
            if (taken.Ok)
            {
                yield return FlyTo(p, target + new Vector3(0f, 10f, -14f), 20f);
                yield return PutNew(p, target);
                yield return Wait(2f);
            }
            BuildMode.NoAgain = again;
            got.Add(ObNew(key));
        }

        // ------------------------------------------------------------------ M51: a hammer from the menu

        private IEnumerator Row_M51(Outcome outcome)
        {
            var ready = new Outcome();
            yield return RwOpen("M51", ready);
            if (!ready.Ok || !ObThere("M51", ObHammer)) yield break;
            var at = new Outcome();
            yield return RundOpenGround("M51", at);
            if (!at.Ok) yield break;
            var p = Player(0);

            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            var window = KitProbe.Window(p);
            if (window != null)
            {
                window.TabId = Catalogue.Find(ObHammer).Tab;
                yield return Wait(0.8f);
                bool group = KitProbe.Press(p, "Obstacle course");
                yield return Wait(4f);
                Info($"[obstacles] M51: the group's chip pressed {group}");
                yield return RoundShot("editor", "M51-obstacle-tiles-1");
                KitProbe.Focus(p, ObName("58729d4c91fd7784f9ece48ddc27f748"));   // the last of the group
                yield return Wait(3f);
                yield return RoundShot("editor", "M51-obstacle-tiles-2");
                KitProbe.Window(p)?.Close();
                yield return Wait(0.5f);
            }

            var target = OnGround(_field + new Vector3(0f, 0f, 25f));
            var got = new List<ModWorldObject>();
            using (var log = new LogCapture(true))
            {
                int before = ObLines(log);
                yield return ObByMenu(p, ObHammer, target, got);
                var o = got[0];
                Check("M51a: the hammer is taken from the menu and put down", o != null, NotifyText(LocalPc(), "Upper center"));
                if (o != null)
                {
                    float off = ObBottom(o) - target.y;
                    Check("M51b: its lowest point without the pipe is on the ground (0.3 m)", Mathf.Abs(off) <= 0.3f, $"{off:F2} m");
                    var mover = ObMover(o, ObHammer);
                    yield return Mover.Watch(new[] { mover }, 3f);
                    Check("M51c: its moving part moves within 3 s", mover.Moved, mover.Said);   // the watch ends at 10 degrees or 0.3 m
                    Check("M51d: it was switched on once", ObLines(log) - before == 1, $"{ObLines(log) - before} lines");
                }
                RundErrors("M51x", log);
            }

            // Does the pipe make a wide disc be refused in town? Only asked and written down.
            if (ModWorldObjects.IsKnown(ObDisc))
            {
                ModWorldObject disc = null;
                Overlay.Take(ObDisc, _field + Vector3.up * 30f, Overlay.OwnTurn(ObDisc), (r, x) => disc = x);
                yield return RunaWait(() => disc != null && disc.IsReady, 22f, "a disc to ask about");
                if (disc != null)
                {
                    var town = CouchAt + new Vector3(0f, 12f, 20f);
                    Info($"[obstacles] M51: Turning Disc 1 may be put down at {town:F0} in town: {Overlay.CanPutAt(disc, town, Overlay.OwnTurn(ObDisc))}");
                    Overlay.Discard(disc);
                }
            }
            if (ObThere("M51", ObPad)) yield return ObSpeedPad(p);
            yield return RundAfter(RundKeysNumber);
        }

        /// <summary>The speed pad on flat ground: level, and a car rolling over it leaves it faster, along its arrows.</summary>
        private IEnumerator ObSpeedPad(ModPlayer p)
        {
            var put = new List<string>();
            yield return ObPut(p, ObPad, OnGround(_field + new Vector3(-14f, 0f, -20f)), put);   // the radar tower stands beside x = -30
            var id = put.FirstOrDefault();
            if (id == null) { Check("M51e: the speed pad is put down", false); yield break; }
            yield return Wait(2f);
            var pad = Overlay.ObjectFor(id);
            var t = pad.GameObject.transform;
            var box = Overlay.BoxFor(pad);
            var heights = new[] { -1f, 1f }.SelectMany(x => new[] { -1f, 1f }.Select(z =>
                t.TransformPoint(box.center + new Vector3(x * box.extents.x, -box.extents.y, z * box.extents.z)).y)).ToArray();
            Check("M51e: the speed pad lies level on flat ground (its corners within 0.05 m)", heights.Max() - heights.Min() <= 0.05f,
                $"{heights.Max() - heights.Min():F3} m");

            foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
            var trigger = pad.GameObject.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c => c.isTrigger);
            Check("M51e: the speed pad's own trigger is on", trigger != null && trigger.enabled && pad.GameObject.activeInHierarchy);
            if (trigger == null) yield break;
            // A car that misses the pad says nothing about it: only a drive that touched the pad's trigger counts.
            var said = new List<string>();
            bool touched = false, faster = false;
            for (int i = 0; i < 3 && !touched; i++)
            {
                var drive = new PadDrive();
                yield return ObPadDrive(t, trigger, drive);
                said.Add(drive.Said);
                touched = drive.Touched;
                faster = drive.Touched && drive.Before > 0.5f && drive.After > drive.Before + 10f;   // the pad adds 20 m/s
            }
            Check("M51f: a car that rolls over it is at least 10 m/s faster after it, along its arrows", faster, string.Join(" | ", said.ToArray()));
        }

        private sealed class PadDrive
        {
            internal bool Touched;
            internal float Before, After;
            internal string Said = "no car came";
        }

        /// <summary>One new car, 16 m before the pad, set to 7 m/s towards it with the player at the wheel.</summary>
        private IEnumerator ObPadDrive(Transform t, BoxCollider trigger, PadDrive drive)
        {
            var ahead = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            GameObject made = null;
            // By the game's own call: the toolkit's Spawn is for loose things and refuses a vehicle.
            yield return SpawnRaw("obstacle", ObHatchback, OnGround(t.position - ahead * 16f) + Vector3.up * 1.5f, Quaternion.LookRotation(ahead), go => made = go);
            var vehicle = made == null ? null : made.GetComponent<PlayerVehicle>();
            if (vehicle == null) { RundDestroyQuiet("obstacle"); yield break; }
            var pc = (PlayerController)Player(0).GameController;
            var seated = new Outcome();
            vehicle.GetActionEnterExitInteract().RequestEnter(pc);
            yield return Until(() => vehicle.GetDriverPlayerController() == pc, 8f, seated);
            if (seated.Ok)
            {
                yield return Wait(2f);
                var body = made.GetComponent<Rigidbody>();
                var solid = made.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && ModInterop.As<WheelCollider>(c) == null).ToArray();
                body.velocity = ahead * 7f;
                float last = 0f, far = -99f, aside = 0f, turned = 0f, lowest = 99f, from = Time.realtimeSinceStartup;
                bool driver = true;
                var step = new WaitForFixedUpdate();
                while (Time.realtimeSinceStartup - from < 10f && far < 15f)
                {
                    yield return step;
                    var off = body.worldCenterOfMass - t.position;
                    float speed = Vector3.Dot(body.velocity, ahead);
                    far = Vector3.Dot(off, ahead);
                    if (!drive.Touched)
                    {
                        // The game pushes in the same step the car touches the trigger: the speed before is the last one without a touch.
                        foreach (var c in solid)
                            if (c.enabled && c.gameObject.activeInHierarchy && Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                                    trigger, trigger.transform.position, trigger.transform.rotation, out _, out _)) { drive.Touched = true; break; }
                        if (drive.Touched) { drive.Before = last; driver = vehicle.GetDriverPlayerController() == pc; }
                        last = speed;
                    }
                    if (drive.Touched) drive.After = Mathf.Max(drive.After, speed);
                    if (Mathf.Abs(far) < 6f)
                    {
                        aside = Mathf.Abs(Vector3.Dot(off, right)) > Mathf.Abs(aside) ? Vector3.Dot(off, right) : aside;
                        lowest = Mathf.Min(lowest, solid.Where(c => c.enabled).Min(c => c.bounds.min.y) - t.position.y);
                    }
                    turned = Mathf.Max(turned, Vector3.Angle(Vector3.ProjectOnPlane(made.transform.forward, Vector3.up), ahead));
                }
                drive.Said = $"touched {drive.Touched}, {drive.Before:F1} m/s before, {drive.After:F1} m/s after, driver {driver}, came to {far:F1} m, "
                    + $"{aside:F1} m aside, turned {turned:F0} deg, its lowest part {lowest:F2} m over the pad (reaches {trigger.bounds.max.y - t.position.y:F2} m)";
                pc.GetPlayerControllerInteractor().ForceRequestExit();
                yield return Wait(1f);
            }
            else drive.Said = "the player isn't at the wheel";
            RundDestroyQuiet("obstacle");
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ M52: pull, turn, undo, redo, delete, reload, far

        /// <summary>Made, and put down with its lowest point on the ground, as a step that can be undone.</summary>
        private IEnumerator ObPut(ModPlayer p, string key, Vector3 ground, List<string> ids)
        {
            var before = RunaIds();
            ModWorldObject o = null;
            var own = Overlay.OwnTurn(key);
            Overlay.Take(key, ground + Vector3.up * 20f, own, (r, x) => o = x);
            yield return RunaWait(() => o != null && o.IsReady, 22f, "an obstacle to put down");
            if (o == null) yield break;
            o.Hold();
            var moved = new Outcome();
            yield return RunaMove(o, ground - Vector3.up * Overlay.Underside(o, own), own, p, moved);
            ids.Add(moved.Ok ? RunaIds().FirstOrDefault(i => !before.Contains(i)) : null);
        }

        /// <summary>It stands, its record has this turn, it was switched on once more and it moves.</summary>
        private IEnumerator ObAfter(string step, string id, string key, float yaw, LogCapture log, int lines, List<string> wrong)
        {
            var there = new Outcome();
            yield return Until(() => Overlay.ObjectFor(id) != null, 15f, there);
            yield return Wait(1.5f);
            var o = Overlay.ObjectFor(id);
            if (o == null) { wrong.Add(step + ": not there"); yield break; }
            var mover = ObMover(o, key);
            yield return Mover.Watch(new[] { mover }, 12f);
            if (!mover.Moved) wrong.Add($"{step}: stands still ({mover.Said})");
            _store.Flush();
            var record = RunaItem(id);
            float off = record?.Rot == null ? 999f : Quaternion.Angle(RundRot(record.Rot), Quaternion.AngleAxis(yaw, Vector3.up) * Overlay.OwnTurn(key));
            if (off > 1f) wrong.Add($"{step}: turned {off:F1} deg off");
            if (ObLines(log) - lines != 1) wrong.Add($"{step}: switched on {ObLines(log) - lines} times");
        }

        private IEnumerator ObSteps(string what, ModPlayer p, string key, Vector3 ground, LogCapture log, List<string> ids)
        {
            var wrong = new List<string>();
            var made = new List<string>();
            int lines = ObLines(log);
            yield return ObPut(p, key, ground, made);
            var id = made.FirstOrDefault();
            if (id == null) { Check($"{what}: {ObName(key)} is put down", false); yield break; }
            yield return ObAfter("put down", id, key, 0f, log, lines, wrong);

            var o = Overlay.ObjectFor(id);
            if (o != null)
            {
                lines = ObLines(log);
                o.Hold();
                var turned = new Outcome();
                yield return RunaMove(o, o.GameObject.transform.position, Quaternion.AngleAxis(90f, Vector3.up) * Overlay.OwnTurn(key), p, turned);
                if (!turned.Ok) wrong.Add("pull and turn: " + turned.Detail);
                yield return ObAfter("pulled and turned", id, key, 90f, log, lines, wrong);
            }

            var step = new Outcome();
            lines = ObLines(log);
            yield return RunaStep(p, true, step);
            if (!step.Ok) wrong.Add("undo: " + step.Detail);
            yield return ObAfter("undo", id, key, 0f, log, lines, wrong);
            lines = ObLines(log);
            yield return RunaStep(p, false, step);
            if (!step.Ok) wrong.Add("redo: " + step.Detail);
            yield return ObAfter("redo", id, key, 90f, log, lines, wrong);

            var refused = Overlay.DeleteMany(new[] { id }, "self-test", p);
            yield return Wait(1.5f);
            if (refused != null || Overlay.ObjectFor(id) != null) wrong.Add("delete: " + (refused ?? "still there"));
            lines = ObLines(log);
            yield return RunaStep(p, true, step);
            if (!step.Ok) wrong.Add("undo of the delete: " + step.Detail);
            yield return ObAfter("delete undone", id, key, 90f, log, lines, wrong);

            ids.Add(id);
            Check($"{what}: {ObName(key)} through put down, turn, undo, redo, delete: moves and is switched on once each time, its own lean kept",
                wrong.Count == 0, string.Join(" | ", wrong.ToArray()));
        }

        /// <summary>The obstacles of these records stand, were switched on once each, move, and keep their turn.</summary>
        private IEnumerator ObAllAgain(string what, string when, List<(string Id, string Key)> all, LogCapture log, int lines)
        {
            var there = new Outcome();
            yield return Until(() => all.All(a => Overlay.ObjectFor(a.Id) != null), 45f, there);
            yield return Wait(2f);
            var movers = all.Where(a => Overlay.ObjectFor(a.Id) != null).Select(a => ObMover(Overlay.ObjectFor(a.Id), a.Key)).ToList();
            yield return Mover.Watch(movers, 20f);
            _store.Flush();
            var off = all.Where(a => RunaItem(a.Id)?.Rot == null
                || Quaternion.Angle(RundRot(RunaItem(a.Id).Rot), Quaternion.AngleAxis(90f, Vector3.up) * Overlay.OwnTurn(a.Key)) > 1f)
                .Select(a => ObName(a.Key)).ToArray();
            Check($"{what}: {when}, all stand and move, one switch-on each, turned as left",
                there.Ok && movers.All(m => m.Moved) && ObLines(log) - lines == all.Count && off.Length == 0,
                $"{movers.Count} of {all.Count} there, {ObLines(log) - lines} lines, turned wrong: {string.Join(", ", off)}; {string.Join(" | ", movers.Select(m => m.Said).ToArray())}");
        }

        private IEnumerator Row_M52(Outcome outcome)
        {
            var ready = new Outcome();
            yield return RwOpen("M52", ready);
            if (!ready.Ok) yield break;
            var at = new Outcome();
            yield return RundOpenGround("M52", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var kinds = new[]
            {
                ("M52a", ObHammer, new Vector3(-32f, 0f, 28f)), ("M52b", ObDisc, new Vector3(0f, 0f, 35f)),
                ("M52c", ObDrum, new Vector3(34f, 0f, -8f)), ("M52d", ObSideGlove, new Vector3(0f, 0f, -30f)),
            };
            var ids = new List<string>();
            var all = new List<(string, string)>();
            using (var log = new LogCapture(true))
            {
                foreach (var (what, key, off) in kinds)
                {
                    if (!ObThere("M52", key)) continue;
                    yield return ObSteps(what, p, key, OnGround(_field + off), log, ids);
                    if (ids.Count > all.Count) all.Add((ids[ids.Count - 1], key));
                }
                if (all.Count > 0)
                {
                    _store.Flush();
                    foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
                    var reload = new Outcome();
                    yield return ReloadWorld(reload);
                    var again = new Outcome();
                    if (reload.Ok) yield return RwOpen("M52", again);
                    int lines = ObLines(log);
                    var back = new Outcome();
                    if (again.Ok) yield return RunaField(back);
                    if (!back.Ok) Check("M52e: the world is left for the menu and loaded again", false, reload.Detail);
                    else
                    {
                        yield return ObAllAgain("M52e", "after the main menu and a load", all, log, lines);
                        BuildMode.CameraOf(Player(0))?.Stop();
                        var away = new Outcome();
                        yield return GoHome(away);
                        yield return Wait(8f);
                        int left = all.Count(a => Overlay.ObjectFor(a.Item1) != null);
                        float far = Vector3.Distance(LocalPc().GetPlayerTransform().position, _field);
                        lines = ObLines(log);
                        var there = new Outcome();
                        yield return RunaField(there);
                        Info($"[obstacles] M52: {far:F0} m away, {left} of {all.Count} still there");
                        if (!away.Ok || far < 400f || left > 0 || !there.Ok)
                            Check("M52f: over 400 m away they're gone, and back", false, $"{away.Detail} {far:F0} m, {left} there, back {there.Ok}");
                        else yield return ObAllAgain("M52f", "after 400 m away and back", all, log, lines);
                    }
                }
                RundErrors("M52x", log);
            }
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M54: the map of all of them

        private static string ObWhole(string prefix, string id) => id.StartsWith(prefix, StringComparison.Ordinal) ? id : prefix + id;

        /// <summary>Every obstacle of the loaded map that the game has, once its object stands.</summary>
        private IEnumerator ObLoad(MapFile map, List<(string Id, string Key, ModWorldObject Object)> got, Action<Layer> done, Outcome result)
        {
            got.Clear();
            Layer layer = null;
            yield return RwLoad("M54", map, "Obstacles", l => layer = l, result, 0f);
            if (!result.Ok) yield break;
            done(layer);
            var known = layer.Items.Where(i => ModWorldObjects.IsKnown(i.Key)).Select(i => (Id: ObWhole(layer.Prefix, i.Id), i.Key)).ToList();
            yield return Until(() => known.All(i => Overlay.ObjectFor(i.Id) != null), 60f);
            yield return Wait(3f);
            foreach (var one in known) got.Add((one.Id, one.Key, Overlay.ObjectFor(one.Id)));
        }

        private IEnumerator ObAllMove(string what, string when, List<(string Id, string Key, ModWorldObject Object)> got)
        {
            var movers = got.Where(g => g.Object != null && Overlay.ObstacleShapes[g.Key].Moves).Select(g => ObMover(g.Object, g.Key)).ToList();
            yield return Mover.Watch(movers, 30f);
            var still = movers.Where(m => !m.Moved).Select(m => m.Said).ToArray();
            var missing = got.Where(g => g.Object == null).Select(g => ObName(g.Key)).ToArray();
            Check($"{what}: {when}, every obstacle stands and every moving one moves", still.Length == 0 && missing.Length == 0 && movers.Count > 0,
                $"{movers.Count} moving; not there: {string.Join(", ", missing)}; still: {string.Join(" | ", still)}");
        }

        /// <summary>One picture of each obstacle that's in the menu, from far enough to show it whole, the others not drawn.</summary>
        private IEnumerator ObPictures(List<(string Id, string Key, ModWorldObject Object)> got)
        {
            float fov = LocalPc().GetGameplayCamera().GetCamera().fieldOfView;
            int taken = 0;
            foreach (var one in got.Where(g => g.Object != null && Catalogue.Find(g.Key).InMenu).OrderBy(g => ObName(g.Key), StringComparer.Ordinal).ToList())
            {
                var hidden = got.Where(g => g.Object != null && g.Id != one.Id)
                    .SelectMany(g => g.Object.GameObject.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
                foreach (var r in hidden) r.enabled = false;
                var box = Overlay.BoxFor(one.Object);
                var t = one.Object.GameObject.transform;
                var middle = t.position + t.rotation * box.center;
                // A fifth more: what swings goes outside the box it has at rest.
                float far = box.extents.magnitude * 1.2f / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad);
                yield return Look("obstacles", middle + new Vector3(0.55f, 0.45f, -0.7f).normalized * Mathf.Max(6f, far), middle, 1.2f);
                yield return RoundShot("obstacles", ObName(one.Key).ToLowerInvariant().Replace(' ', '-'));
                foreach (var r in hidden) if (r != null) r.enabled = true;
                taken++;
            }
            yield return EndCamera();
            Info($"[obstacles] M54: {taken} pictures");
        }

        /// <summary>The prefab's own loop sound as the game has it: only our objects were silenced.</summary>
        private IEnumerator ObPrefabKept()
        {
            var handle = Addressables.LoadAssetAsync<GameObject>(ObDisc);
            yield return Until(() => handle.IsDone, 30f);
            var type = Obstacles.FindType("WobbleRunObstacleAnimation");
            var member = type == null ? null : GameFields.Member(type, "loopSound");
            var said = new List<string>();
            if (handle.IsDone && handle.Result != null && member != null)
                foreach (var script in ModInterop.Components(handle.Result, type, true))
                    said.Add((string)(member is FieldInfo field ? field.GetValue(script) : ((PropertyInfo)member).GetValue(script, null)));
            Check("M54c: the prefab itself still has its loop sound", said.Count > 0 && said.All(s => !string.IsNullOrEmpty(s)),
                $"prefab {handle.IsDone && handle.Result != null}, member {member != null}: {string.Join(", ", said.ToArray())}");
            Addressables.Release(handle);
        }

        /// <summary>
        /// Dropped onto a turning one: they mustn't ever be found where <paramref name="inside"/> says, and they're taken along.
        /// </summary>
        private IEnumerator ObDrop(string what, string on, Vector3 feet, Func<Vector3, bool> inside)
        {
            var pc = LocalPc();
            var chr = pc.GetPlayerCharacter();
            chr.GetRagdollController().Wakeup(true);
            chr.SetPlayerPositionAndRotation(feet, Quaternion.identity, true);
            yield return Wait(1f);
            var landed = pc.GetPlayerTransform().position;
            var through = new List<string>();
            float from = Time.realtimeSinceStartup, carried = 0f;
            while (Time.realtimeSinceStartup - from < 5f)
            {
                var now = pc.GetPlayerTransform().position;
                carried = Mathf.Max(carried, new Vector2(now.x - landed.x, now.z - landed.z).magnitude);
                if (inside(now) && through.Count == 0) through.Add($"{now:F1} after {Time.realtimeSinceStartup - from:F1} s");
                yield return null;
            }
            Check($"{what}: dropped onto {on}, the player is carried and doesn't fall through", through.Count == 0 && carried > 1f,
                $"carried {carried:F1} m, landed at {landed:F1}{(through.Count > 0 ? ", inside it at " + through[0] : "")}");
        }

        private IEnumerator Row_M54(Outcome outcome)
        {
            var ready = new Outcome();
            yield return RwOpen("M54", ready);
            if (!ready.Ok) yield break;
            var map = RwMap("M54", "obstacles");
            if (map == null) yield break;
            foreach (var item in map.Items.Where(i => !ModWorldObjects.IsKnown(i.Key)))
                Skip($"M54: {ObName(item.Key)}", "not in this game");
            foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
            ModEmptyWorld.Go(this);
            var there = new Outcome();
            yield return Until(() => ModWorld.Kind == WorldKind.Empty && Net.LocalPlayers.FirstOrDefault()?.Position != null, 150f, there);
            if (!there.Ok) { Check("M54a: the empty world is reached", false, ModWorld.Kind.ToString()); yield break; }
            yield return Wait(8f);
            // In the middle, between the rows of obstacles: everything is near enough to be made.
            var middle = new Vector3(0f, 20.2f, 0f);
            yield return StandUp(LocalPc(), middle, middle + Vector3.forward);
            yield return Wait(2f);
            int networked = Mover.Networked().Length;

            using (var log = new LogCapture(true))
            {
                var got = new List<(string Id, string Key, ModWorldObject Object)>();
                Layer layer = null;
                var loaded = new Outcome();
                yield return ObLoad(map, got, l => layer = l, loaded);
                if (loaded.Ok)
                {
                    yield return ObAllMove("M54a", "after the first load", got);
                    yield return ObPictures(got);
                    yield return ObPrefabKept();
                    var gone = new Outcome();
                    yield return RwUnload(layer, gone);
                    yield return Wait(6f);   // 10 s after the unload
                    int left = got.Count(g => Overlay.ObjectFor(g.Id) != null);
                    var more = Mover.Networked();
                    Check("M54d: 10 s after the unload no obstacle and nothing they shot is left", gone.Ok && left == 0 && more.Length <= networked,
                        $"{left} obstacles, {more.Length} networked objects, {networked} before; balls: {more.Count(n => n.name.IndexOf("ball", StringComparison.OrdinalIgnoreCase) >= 0)}");

                    yield return StandUp(LocalPc(), middle, middle + Vector3.forward);
                    yield return ObLoad(map, got, l => layer = l, loaded);
                    if (loaded.Ok)
                    {
                        yield return ObAllMove("M54e", "after the second load", got);
                        var disc = got.FirstOrDefault(g => g.Key == ObDisc).Object;
                        if (disc != null)
                        {
                            var centre = disc.GameObject.transform.position;
                            float top = centre.y + Overlay.BoxFor(disc).max.y;
                            yield return ObDrop("M54f", "Turning Disc 1", new Vector3(centre.x + 4f, top + 1f, centre.z),
                                at => at.y < top - 1f && new Vector2(at.x - centre.x, at.z - centre.z).magnitude < 7f);
                        }
                        var drum = got.FirstOrDefault(g => g.Key == ObDrum).Object;
                        if (drum != null)
                        {
                            var centre = drum.GameObject.transform.position + Overlay.BoxFor(drum).center;
                            yield return ObDrop("M54g", "the Rolling Drum", new Vector3(centre.x, centre.y + Overlay.BoxFor(drum).extents.y + 1f, centre.z),
                                at => Vector3.Distance(at, centre) < 6f);
                        }
                        yield return StandUp(LocalPc(), middle, middle + Vector3.forward);
                        yield return RwUnload(layer, gone);
                    }
                }
                var sounds = log.Lines.Where(l => l.Contains("[FMOD] Event not found") && l.Contains("/Arcade/")).ToList();
                Check("M54h: at most 5 errors for a sound of the arcade's in the log", sounds.Count <= 5,
                    $"{sounds.Count}: {string.Join(" | ", sounds.Take(3).ToArray())}");
                Info($"[obstacles] M54: {ObLines(log)} switch-on lines for two loads");
                RundErrors("M54x", log);
            }
            if (Overlay.Loaded != null) Overlay.UnloadLayer(Overlay.Loaded, "the row ends");
            yield return Wait(2f);
            ModEmptyWorld.Leave(this);
            var back = new Outcome();
            yield return Until(() => ModWorld.Kind == WorldKind.Island && Net.LocalPlayers.FirstOrDefault()?.Position != null, 150f, back);
            if (!back.Ok) Check("M54i: back on the island", false, ModWorld.Kind.ToString());
            yield return Wait(8f);
        }

        // ------------------------------------------------------------------ P06: Game Pass

        private IEnumerator Row_P06(Outcome outcome)
        {
            var ready = new Outcome();
            yield return RwOpen("P06", ready);
            if (!ready.Ok) yield break;
            var at = new Outcome();
            yield return RundOpenGround("P06", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var all = new List<(string Id, string Key)>();
            using (var log = new LogCapture(true))
            {
                var got = new List<ModWorldObject>();
                foreach (var (key, x) in new[] { (ObHammer, -14f), (ObDisc, 14f) })
                {
                    if (!ObThere("P06", key)) continue;
                    yield return ObByMenu(p, key, OnGround(_field + new Vector3(x, 0f, 25f)), got);
                    var o = got[got.Count - 1];
                    Check($"P06a: {ObName(key)} is put down by Build Mode", o != null, NotifyText(LocalPc(), "Upper center"));
                    if (o != null) all.Add((Overlay.IdFor(o), key));
                }
                if (all.Count > 0)
                {
                    var movers = all.Where(a => Overlay.ObjectFor(a.Id) != null).Select(a => ObMover(Overlay.ObjectFor(a.Id), a.Key)).ToList();
                    yield return Mover.Watch(movers, 12f);
                    Check("P06b: they move", movers.Count == all.Count && movers.All(m => m.Moved), string.Join(" | ", movers.Select(m => m.Said).ToArray()));
                    _store.Flush();
                    foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
                    var reload = new Outcome();
                    yield return ReloadWorld(reload);
                    var again = new Outcome();
                    if (reload.Ok) yield return RwOpen("P06", again);
                    var back = new Outcome();
                    if (again.Ok) yield return RunaField(back);
                    var there = new Outcome();
                    if (back.Ok) yield return Until(() => all.All(a => Overlay.ObjectFor(a.Id) != null), 45f, there);
                    yield return Wait(2f);
                    movers = all.Where(a => Overlay.ObjectFor(a.Id) != null).Select(a => ObMover(Overlay.ObjectFor(a.Id), a.Key)).ToList();
                    yield return Mover.Watch(movers, 12f);
                    Check("P06c: after a save and a load they stand and move", back.Ok && movers.Count == all.Count && movers.All(m => m.Moved),
                        $"reached {back.Ok}, {movers.Count} of {all.Count}: {string.Join(" | ", movers.Select(m => m.Said).ToArray())}");
                }
                RundErrors("P06x", log);
            }
            yield return RundAfter(RundKeysNumber);
        }
    }
}
