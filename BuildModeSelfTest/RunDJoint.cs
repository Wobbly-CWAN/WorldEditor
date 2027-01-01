// s:joint1 and s:joint2, version 0.4.0: the two-PC run that looks at what s:far and s:looks left unmeasured
// The guest is the plain game with the helper of s:far. Every order goes through JointTell, which keeps
// the banners apart, and every walk through JointWalk: a walk that didn't move the guest is NOT MEASURED, never a result.
// Words: "rund mods:build s:joint1" (the host is at the field too), "... s:joint2" (the host is 1,400 m away),
// "... s:joint1b" (the kill zones and deaths of s:joint1 alone, without the 900 things).
// RunDFar.cs holds the network test's host hooks.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string Joint1Word = "s:joint1", Joint1bWord = "s:joint1b", Joint2Word = "s:joint2";

        // The six that stood over 100 m from everybody in s:looks, so were never asked for.
        private static readonly string[] JointSix =
        {
            "c55ba432dd6b68e479d17c779a909a26",   // MetalDetectorFrame
            "be2c8fd75f58b99459f9b227f961df05",   // LumberTree
            "4ae0336ff29e9214bb173bcbabef13b7",   // Beans_Plant
            "b559cb76a5034ed46b06f9c6d0c9cce8",   // CauliFlower_Plant
            "1d300d7db4bf9ad4b842356f62f1b540",   // SweetCorn_Plant
            "3aa426aa275008844ac3f98f8a28185d",   // Tomato_Plant
        };

        private static readonly Vector2 JointCrowd = new Vector2(-625f, -544f);

        private float _jointSent = -100f;
        private Vector3 _jointGate, _jointCheck, _jointTrap, _jointTrap2, _jointCrowdAt;
        private Vector3 _jointBall;

        private bool JointAsked => Words.Contains(Joint1Word) || Words.Contains(Joint1bWord) || Words.Contains(Joint2Word);

        private static void JointSay(string text) => Info("JOINT " + text + " utc=" + FarUtc);

        private void JointNot(string name)
        {
            JointSay("NOT MEASURED " + name);
            Skip(name, "the guest didn't walk");
        }

        // The game shows one banner at a time, 3.5 s each: orders sent faster pile up.
        private IEnumerator JointTell(string word, float after = 0.5f)
        {
            while (Time.realtimeSinceStartup - _jointSent < 3.8f) yield return null;
            _jointSent = Time.realtimeSinceStartup;
            yield return FarTell(word, after);
        }

        // Puts the guest's feet there and wakes it: a limp body doesn't walk. o.Ok: it's active.
        private IEnumerator JointPut(Vector3 feet, Outcome o)
        {
            yield return FarPut(feet + Vector3.up * 0.1f);
            var body = FarGuest();
            var ragdoll = body ? body.GetRagdollController() : null;
            bool wasLimp = ragdoll && !ragdoll.IsActiveRagdoll();
            if (ragdoll) ragdoll.Wakeup(true);
            yield return Wait(0.3f);
            if (ragdoll && !ragdoll.IsActiveRagdoll()) ragdoll.Wakeup(true);
            yield return Wait(1f);
            o.Ok = ragdoll && ragdoll.IsActiveRagdoll();
            JointSay($"body active={o.Ok} wasLimp={wasLimp} hips={FarN(FarGuestAt().y - feet.y)}");
        }

        private sealed class JointWalked
        {
            public bool Moved;
            public float Path, High;
            public Vector3 From, To;
            public readonly List<Vector3> Samples = new List<Vector3>();
            public float Along => Vector3.Distance(Flat2D(From), Flat2D(To));
        }

        private IEnumerator JointWalk(float yaw, float seconds, JointWalked walked)
        {
            var from = FarGuestAt();
            walked.From = walked.To = from;
            walked.High = from.y;
            walked.Moved = false;
            walked.Path = 0f;
            walked.Samples.Clear();
            yield return JointTell(string.Format(CultureInfo.InvariantCulture, "walkyaw:{0}:{1}", yaw, seconds), 0f);
            var last = from;
            void Sample()
            {
                var at = FarGuestAt();
                walked.Path += Vector3.Distance(Flat2D(at), Flat2D(last));
                walked.High = Mathf.Max(walked.High, at.y);
                walked.Samples.Add(at);
                last = walked.To = at;
            }
            float t0 = Time.realtimeSinceStartup;
            while (!walked.Moved && Time.realtimeSinceStartup - t0 < 3f)
            {
                Sample();
                walked.Moved = Vector3.Distance(Flat2D(last), Flat2D(from)) >= 0.3f;
                yield return null;
            }
            float t1 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t1 < seconds + 0.5f)
            {
                Sample();
                yield return null;
            }
            JointSay($"walk yaw={FarN(yaw)} seconds={FarN(seconds)} moved={walked.Moved} along={FarN(walked.Along)} path={FarN(walked.Path)} from={FarV(from)} to={FarV(walked.To)} high={FarN(walked.High)}");
        }

        private Vector3 JointOn(float x, float z) => OnGround(_field + new Vector3(x, 0f, z));

        private GameObject JointObject(string id) => _farPlaced.TryGetValue(id, out var o) && o.IsValid ? o.GameObject : null;

        // ------------------------------------------------------------------ before the guest

        private IEnumerator JointBeforeJoin()
        {
            _farLog = new LogCapture(true);
            _catStop = null;
            if (!Words.Contains("rund") || !RunLocked("rund")) { Check("joint: the words have rund and the run's world is locked", false, _only.Value); yield break; }
            BuildMode.NoMenuAtStart = true;
            yield return Guard("joint: the start", RunaStart(false), 420f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("joint: a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            _farPlaced = (Dictionary<string, ModWorldObject>)AccessTools.Field(typeof(Overlay), "Placed").GetValue(null);
            _farComing = (HashSet<string>)AccessTools.Field(typeof(Overlay), "Coming").GetValue(null);
            yield return Guard("joint: the world", Words.Contains(Joint2Word) ? JointWorld2() : JointWorld1(Words.Contains(Joint1bWord)), 600f);
        }

        // brief: s:joint1b, only what the kill zones and the deaths need.
        private IEnumerator JointWorld1(bool brief)
        {
            if (!brief)
            {
                var there = new Outcome();
                yield return Travel(JointCrowd.x, JointCrowd.y, () => Ground(JointCrowd.x, JointCrowd.y), there);
                Check("joint: the crowd's ground", there.Ok);
                if (!there.Ok) yield break;
                yield return Wait(4f);
                _jointCrowdAt = OnGround(new Vector3(JointCrowd.x, 30f, JointCrowd.y));
            }
            var open = new Outcome();
            yield return RundOpenGround("joint", open);
            if (!open.Ok) yield break;

            _far.Clear();
            if (!brief)
            {
                var walls = Catalogue.All.SelectMany(p => p.Items).Where(i => i.Shown && i.OldGroup == "House walls").OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
                float x = -36f;
                for (int n = 0; n < walls.Count; n++)
                {
                    if (n == 6) x = -36f;
                    float wide = Mathf.Max(3f, walls[n].Size);
                    FarAdd("walls", "wall-" + n, walls[n].Key, JointOn(x + wide / 2f, n < 6 ? 16f : 24f));
                    x += wide + 3f;
                }
                var foam = Catalogue.All.SelectMany(p => p.Items).Where(i => i.Kind == 'L' && i.Name.Contains("Foam") && Catalogue.Offered(i.Key))
                    .OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
                for (int i = 0; i < foam.Count; i++) FarAdd("foam", "foam-" + i, foam[i].Key, JointOn(-32f + 8f * i, 34f));
                for (int i = 0; i < JointSix.Length; i++)
                {
                    var item = Catalogue.Find(JointSix[i]);
                    if (item != null)
                    {
                        item.Shown = true;   // in memory, for this run
                        JointSay($"six {item.Name} shown={item.Shown}");
                    }
                    var at = JointOn(-30f + 12f * i, 42f);
                    if (LooksLift.TryGetValue(JointSix[i], out float lift)) at.y += lift;
                    FarAdd("six", "six-" + i, JointSix[i], at);
                }
                for (int i = 0; i < 900; i++)
                {
                    float r = 3f + 92f * Mathf.Sqrt((i + 0.5f) / 900f), a = i * 2.39996f;
                    FarAdd("J", "j-" + i, FarKinds[i % FarKinds.Length], _jointCrowdAt + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                }
                Check("joint: 10 house walls, 9 foam blocks, the 6", walls.Count == 10 && foam.Count == 9 && JointSix.All(k => Catalogue.Find(k) != null),
                    $"{walls.Count} walls, {foam.Count} foam, {JointSix.Count(k => Catalogue.Find(k) != null)} of the six");
            }

            var to = new StringBuilder();
            foreach (var t in _far)
            {
                if (to.Length > 0) to.Append(',');
                to.Append(RunaLine(t.Id, t.Key, Catalogue.Find(t.Key)?.Name ?? t.Key, t.At));
            }
            _jointGate = JointOn(0f, -14f);
            _jointCheck = JointOn(-20f, -8f);
            _jointTrap = JointOn(20f, -2f);
            _jointTrap2 = JointOn(8f, -26f);
            foreach (var (id, label, pos, size) in new[]
            {
                ("joint-gate", "Gate", _jointGate, new Vector3(3f, 2f, 3f)),
                ("joint-check", "Check", _jointCheck, new Vector3(5f, 3f, 4f)),
                ("joint-trap", "Trap", _jointTrap, new Vector3(6f, 4f, 4f)),
                // For the ball: ten metres across, as a friend who carries one drifts a few to the side.
                ("joint-trap2", "Trap2", _jointTrap2, new Vector3(6f, 4f, 10f)),
            })
            {
                var line = new StringBuilder();
                RundLine(line, id, Shapes.MarkerBox, pos, 0f, size.x, size.y, size.z, "blue");
                if (to.Length > 0) to.Append(',');   // s:joint1b has no things before the markers
                to.Append(Labelled(line.ToString(), label));
            }
            // A loose ball for the friend to take into Trap2, on the open field. Its middle rests about 2 m over the ground.
            _jointBall = JointOn(-2f, -26f) + Vector3.up * 2.1f;
            to.Append(',').Append(Labelled(RunaLine("joint-ball", Item("Football").Key, "Ball", _jointBall).Replace("\"physics\":false", "\"physics\":true"), "Ball"));
            // The two beams of s:look, at the same place for the same cameras.
            _lkAt = OnGround(_field + new Vector3(0f, 0f, -8f));
            foreach (var (colour, side) in new[] { ("yellow", -1f), ("blue", 1f) })
            {
                var line = new StringBuilder();
                LkLine(line, "lk-beam-" + colour, Shapes.MarkerRound, _lkAt + new Vector3(side * 2.5f, 0f, 2f), new Vector3(3f, 2f, 3f), LkLookAs("beam", colour));
                to.Append(',').Append(line);
            }
            Check("joint: the records are written", UseFile(WithRecords(RundEmpty(), to)), $"{_far.Count} things, the ball and 6 markers");
            if (!_farTracking) { _farTracking = true; StartCoroutine(FarTrack()); }
            yield return Until(() => RundLive("joint-gate") != null && RundLive("joint-check") != null && RundLive("joint-trap") != null
                && RundLive("joint-trap2") != null && RundLive("joint-ball") != null, 30f, new Outcome());

            var p = Player(0);
            var why = Overlay.SetSides(RundLive("joint-gate"), p, true);
            _store.Flush();
            var gate = RunaItem("joint-gate");
            var sides = (gate == null ? null : MarkerSpec.Sides(gate)) ?? new string[0];
            var records = RunaRecords().Where(r => sides.Contains(r.Id) && r.Key == Overlay.FoamBlock).ToList();
            Check("joint: the gate has two foam blocks beside it", why == null && records.Count == 2, why ?? $"{records.Count} blocks");
            foreach (var r in records) _far.Add(new FarThing { Id = r.Id, Key = r.Key, Group = "sides", At = new Vector3(r.Pos[0], r.Pos[1], r.Pos[2]) });
            Check("joint: Check is a checkpoint", KlChoose("joint-check", p, MarkerSpec.Checkpoint));
            Check("joint: Trap is a kill zone", KlChoose("joint-trap", p, MarkerSpec.Kill, true));
            Check("joint: Trap2 is a kill zone", KlChoose("joint-trap2", p, MarkerSpec.Kill, true));

            bool Stands(FarThing t) => JointObject(t.Id);
            yield return Until(() => _far.Where(t => t.Group != "J").All(Stands), 60f, new Outcome());
            yield return Wait(3f);
            var host = LocalPc().GetPlayerTransform().position;
            foreach (var t in _far.Where(t => t.Group != "J" && !Stands(t)))
            {
                var item = Catalogue.Find(t.Key);
                float extent = item != null && item.Kind == 'S' ? StreamRules.Extent(item.Size) : 0f;
                var change = Overlay.Changes.FirstOrDefault(c => c.Id == t.Id);
                JointSay($"not standing id={t.Id} name={item?.Name} distanceLessExtent={FarN(Vector3.Distance(Flat2D(host), Flat2D(t.At)) - extent)} status={(change == null ? "not listed" : change.Status.ToString())}");
            }
            foreach (var group in brief ? new[] { "sides" } : new[] { "walls", "foam", "six", "sides" })
                Check($"joint: all of group {group} stand", _far.Where(t => t.Group == group).All(Stands), $"{FarHave(group)} of {FarCount(group)}");
            foreach (var t in _far.Where(t => t.Group != "J"))
            {
                var go = JointObject(t.Id);
                Info($"FAR expect g={t.Group} id={t.Id} key={t.Key} pos={FarV(go ? go.transform.position : t.At)} loose=0 shape=0");
            }

            // With Build Mode open nobody is put back by a kill zone.
            BuildMode.CameraOf(p)?.Stop();
            if (!brief) yield return JointBeamPictures(p);
            yield return StandUp(LocalPc(), JointOn(-34f, -10f), _field);
            _farReady = true;
        }

        private IEnumerator JointBeamPictures(ModPlayer p)
        {
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            SetWeather(FindWeathers("look").Clear);
            var aim = _lkAt + new Vector3(0f, 2f, 0f);
            foreach (var (hour, when, distances) in new[] { (LampDay, "day", new[] { 20, 150, 290, 590 }), (LampNight, "night", new[] { 290, 590 }) })
            {
                yield return SetHour(hour);
                foreach (int far in distances)
                    yield return LkView(p, _lkAt + new Vector3(0f, 3f + far * 0.1f, -far), far > 100 ? aim + Vector3.up * 10f : aim, $"joint-beam-{when}-{far}m");
            }
            yield return SetHour(LampDay);
            yield return EndCamera();
            Screen.SetResolution(screen.w, screen.h, screen.mode);
        }

        private IEnumerator JointWorld2()
        {
            var open = new Outcome();
            yield return RundOpenGround("joint", open);
            if (!open.Ok) yield break;
            var f = _field;
            _farP = f;
            _farFloor = OnGround(f + new Vector3(0f, 0f, -20f));
            _far.Clear();
            FarAtP();
            _far.RemoveAll(t => t.Group == "unsafe");
            for (int i = 1; i <= 10; i++) FarAdd("road", "road-" + i, FarFlag, new Vector3(f.x - 150f * i, 147f, f.z + 6f));
            FarWrite();
            if (!_farTracking) { _farTracking = true; StartCoroutine(FarTrack()); }
            yield return Wait(3f);

            BuildMode.CameraOf(Player(0))?.Stop();
            var away = new Outcome();
            yield return Travel(JointCrowd.x, JointCrowd.y, () => Ground(JointCrowd.x, JointCrowd.y), away);
            yield return Wait(10f);
            var at = LocalPc().GetPlayerTransform().position;
            float off = Vector3.Distance(Flat2D(at), Flat2D(f));
            _farReady = away.Ok && Ground(JointCrowd.x, JointCrowd.y) != null && off >= 600f && FarHave("P") == 0;
            Check("joint: the host stands on ground 600 m or more from the field, with nothing of P there", _farReady,
                $"ground {away.Ok}, {off:F0} m, {FarHave("P")} of P");
        }

        // ------------------------------------------------------------------ the guest

        private IEnumerator JointCases()
        {
            if (!_farReady) { Check("joint: the world was made", false); yield break; }
            var o = new Outcome();
            yield return FarGuestIn(120f, o);
            Check("joint: the guest is in with a character", o.Ok);
            if (!o.Ok) yield break;
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            world.SetViewDistance(4f);
            FarSay("view=4");
            if (Words.Contains(Joint1bWord))
            {
                var walking = new Outcome();
                yield return Guard("joint 1: the control walk", JointControl(walking), 60f);
                if (!walking.Ok) JointSay("no walking");
                yield return Guard("joint 4: checkpoint and kill zone", JointKillFoot(walking.Ok), 90f);
                if (walking.Ok) yield return Guard("joint 4b: the friend's ball", JointBallInHand(), 60f);
                else JointNot("joint 4b: the friend's ball");
                yield return Guard("joint 6: a real death", JointDeath(), 150f);
                yield return JointTell("bye", 6f);
                RundErrors("joint", _farLog);
                if (_runaArmed) CatUnchanged(Joint1bWord);
            }
            else if (Words.Contains(Joint1Word))
            {
                var walking = new Outcome();
                yield return Guard("joint 1: the control walk", JointControl(walking), 60f);
                if (walking.Ok) yield return Guard("joint 2: the walls", JointWalls(), 240f);
                else JointSay("no walking");
                yield return Guard("joint 3: foam", JointFoam(walking.Ok), 240f);
                yield return Guard("joint 4: checkpoint and kill zone", JointKillFoot(walking.Ok), 90f);
                if (walking.Ok) yield return Guard("joint 4b: the friend's ball", JointBallInHand(), 60f);
                else JointNot("joint 4b: the friend's ball");
                yield return Guard("joint 5: driving fast", JointDrive(), 90f);
                yield return Guard("joint 6: a real death", JointDeath(), 150f);
                yield return Guard("joint 7: circling among 900", JointCircle(), 150f);
                yield return JointTell("bye", 6f);
                RundErrors("joint", _farLog);
                if (_runaArmed) CatUnchanged(Joint1Word);
            }
            else
            {
                yield return Guard("joint 1 and 2: what stands at the field", JointFarStand(), 120f);
                yield return Guard("joint 3: the floor and the ramp", JointFloor(), 60f);
                yield return Guard("joint 4: button and door", JointDoor(), 90f);
                yield return Guard("joint 5: the flags", JointFlags(), 300f);
                FarK(Joint2Word);
                yield return JointTell("bye", 6f);
                RundErrors("joint", _farLog);
                if (_runaArmed) CatUnchanged(Joint2Word);
            }
        }

        // ------------------------------------------------------------------ launch 1

        private IEnumerator JointControl(Outcome result)
        {
            var put = new Outcome();
            yield return JointPut(JointOn(-8f, -20f), put);
            var walked = new JointWalked();
            yield return JointWalk(0f, 1f, walked);
            result.Ok = walked.Along > 3f;
            Check("joint 1: the guest walks over 3 m in 1 s", result.Ok, $"{walked.Along:F2} m, active {put.Ok}");
        }

        private IEnumerator JointWalls()
        {
            foreach (var t in _far.Where(x => x.Group == "walls").ToList())
            {
                var go = JointObject(t.Id);
                string name = Catalogue.Find(t.Key)?.Name ?? t.Id;
                if (!go) { JointSay($"NOT MEASURED {name}: not there"); continue; }
                bool door = name.Contains("Door");
                var box = LooksBounds(go);
                // As s:looks: through is across the thin side; a corner at its long side, a door at the pivot's x.
                var through = box.size.x >= box.size.z ? Vector3.forward : Vector3.right;
                var mid = door ? new Vector3(t.At.x, t.At.y, box.center.z) : new Vector3(box.center.x, t.At.y, name.Contains("Corner") ? t.At.z : box.center.z);
                bool walked = false, crossed = false, measured = false;
                Vector3 end = default;
                foreach (float shift in door ? new[] { 0f, -0.4f, 0.4f } : new[] { 0f })
                {
                    var put = new Outcome();
                    var aside = Vector3.Cross(Vector3.up, through) * shift;
                    yield return JointPut(OnGround(mid + aside - through * 2.5f), put);
                    var walk = new JointWalked();
                    yield return JointWalk(through == Vector3.right ? 90f : 0f, 1.5f, walk);
                    if (!walk.Moved) continue;
                    measured = true;
                    end = walk.To;
                    walked = Vector3.Dot(walk.To - walk.From, through) > 0.8f;
                    crossed = Vector3.Dot(walk.To - mid, through) > 0.3f;
                    JointSay($"wall name={name} shift={FarN(shift)} to={FarV(end)} walked={walked} crossed={crossed}");
                    if (door && walked && crossed) break;
                }
                if (!measured) JointNot($"joint: {name}");
                else if (door) Check($"joint: the guest walks through the doorway of {name}", walked && crossed, FarV(end));
                else Check($"joint: {name} stops the guest", walked && !crossed, FarV(end));
            }
        }

        private IEnumerator JointFoam(bool walking)
        {
            var put = new Outcome();
            yield return JointPut(JointOn(0f, 28f), put);
            foreach (var word in new[] { "foam", "six", "walls", "sides" }) yield return JointTell("list:" + word);
            foreach (float z in new[] { 16f, 24f, 34f, 42f })
            {
                var to = _field + new Vector3(0f, 1f, z);
                yield return JointTell($"look:{FarV(to + new Vector3(0f, 7f, -14f))}>{FarV(to)}");
            }
            var gate = _jointGate + Vector3.up;
            yield return JointTell($"look:{FarV(gate + new Vector3(0f, 7f, -14f))}>{FarV(gate)}");

            if (walking)
                foreach (var t in _far.Where(x => x.Group == "foam").ToList())
                {
                    var go = JointObject(t.Id);
                    string name = Catalogue.Find(t.Key)?.Name ?? t.Id;
                    if (!go) { JointSay($"NOT MEASURED {name}: not there"); continue; }
                    var box = LooksBounds(go);
                    yield return JointPut(OnGround(new Vector3(box.center.x, t.At.y, box.min.z - 2.5f)), put);
                    var walk = new JointWalked();
                    yield return JointWalk(0f, 1f, walk);
                    float rise = walk.High - walk.From.y;
                    bool reached = walk.To.z > box.min.z - 0.6f || rise >= 0.3f;
                    JointSay($"foam name={name} to={FarV(walk.To)} near={FarN(box.min.z)} far={FarN(box.max.z)} rise={FarN(rise)} reached={reached}");
                    if (!walk.Moved) JointNot($"joint: {name} walked at");
                    else if (!reached) { JointSay($"NOT MEASURED {name}: the walk ended short of it"); Skip($"joint: {name} walked at", "the walk ended short of it"); }
                    else Check($"joint: {name} is solid for the guest", walk.To.z <= box.max.z || rise >= 0.3f, $"to {walk.To.z:F2}, far side {box.max.z:F2}, rise {rise:F2}");
                }
            var blocks = _far.Where(x => x.Group == "foam").ToList();
            var soft = blocks.Where(t => !(JointObject(t.Id) && JointObject(t.Id).GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger))).ToList();
            Check("joint: all nine foam blocks are there and solid on the host", blocks.Count == 9 && soft.Count == 0,
                string.Join(", ", soft.Select(t => Catalogue.Find(t.Key)?.Name).ToArray()));
            var copies = _far.Where(x => x.Group == "six" && !LooksReal(JointObject(x.Id))).Select(t => Catalogue.Find(t.Key)?.Name).ToList();
            Check("joint: the six are the game's own objects on the host", copies.Count == 0, string.Join(", ", copies.ToArray()));
        }

        // Every frame for `seconds`: when the guest is first in the zone, and each new body with its time.
        private IEnumerator JointBodies(float seconds, KlSeen seen, float[] times)
        {
            var pc = FarPc();
            var last = pc.GetPlayerCharacter();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                var now = pc.GetPlayerCharacter();
                if (now && now != last) { seen.Bodies++; last = now; times[1] = Time.realtimeSinceStartup; }
                var off = pc.GetPlayerTransform().position - _jointTrap;
                if (times[0] == 0f && Mathf.Abs(off.x) < 3f && Mathf.Abs(off.z) < 2f) times[0] = Time.realtimeSinceStartup;
                yield return null;
            }
        }

        private IEnumerator JointKillFoot(bool walking)
        {
            string how = walking ? "" : " (teleported)";
            var player = RemotePlayer;
            var put = new Outcome();
            var walk = new JointWalked();
            yield return JointPut(_jointCheck + new Vector3(0f, 0f, -4f), put);
            var body = FarPc().GetPlayerCharacter();
            if (walking) yield return JointWalk(0f, 1.2f, walk);
            else yield return FarPut(_jointCheck + new Vector3(0f, 0.1f, -1f));
            yield return Wait(1f);
            var place = Checkpoints.PlaceOf(player);
            bool set = place is Vector3 v && Vector3.Distance(Flat2D(v), Flat2D(_jointCheck)) < 5f && FarPc().GetPlayerCharacter() == body;
            if (walking && !walk.Moved) JointNot("joint: the checkpoint is set on foot");
            else Check($"joint: the checkpoint is set, and the body stays{how}", set, place is Vector3 p ? FarV(p) : "none");

            yield return JointPut(_jointTrap + new Vector3(0f, 0f, -4f), put);
            body = FarPc().GetPlayerCharacter();
            JointSay($"kill foot at={FarV(_jointTrap)} check={FarV(_jointCheck)}");
            var seen = new KlSeen();
            var times = new float[2];
            var watch = StartCoroutine(JointBodies(14f, seen, times));
            if (walking) yield return JointWalk(0f, 1.2f, walk);
            else yield return FarPut(_jointTrap + new Vector3(0f, 0.1f, -1f));
            yield return Wait(6f);
            yield return watch;
            var now = FarPc().GetPlayerCharacter();
            var ragdoll = now ? now.GetRagdollController() : null;
            JointSay($"kill foot{how} bodies={seen.Bodies} zoneToCheckpoint={(times[0] > 0f && times[1] > 0f ? FarN(times[1] - times[0]) : "unknown")} limp={(ragdoll && !ragdoll.IsActiveRagdoll())} fromCheck={FarN(KlOff(FarPc(), _jointCheck))}");
            var off = FarGuestAt() - _jointTrap;
            if (walking && !walk.Moved) JointNot("joint: the kill zone on foot");
            else Check($"joint: the kill zone gives one new body at the checkpoint{how}",
                seen.Bodies == 1 && KlOff(FarPc(), _jointCheck) < 4f && (Mathf.Abs(off.x) > 3f || Mathf.Abs(off.z) > 2f),
                $"{seen.Bodies} new, {KlOff(FarPc(), _jointCheck):F1} m off");
        }

        // The friend walks into Trap2 with the ball in their hands: put back, and the ball goes to its place.
        private IEnumerator JointBallInHand()
        {
            const string Name = "joint 4b: put back with the ball in their hands, and the ball goes home";
            var ball = RundLive("joint-ball");
            if (ball == null) { Check("joint 4b: the ball is there", false); yield break; }
            var put = new Outcome();
            var at = ball.GameObject.transform.position;
            float away = Vector3.Distance(Flat2D(at), Flat2D(_jointBall));
            if (away > 1.5f)
            {
                JointSay($"ball not at its place before the walk: at={FarV(at)} home={FarV(_jointBall)} off={FarN(away)}");
                JointNot(Name);
                yield break;
            }
            var start = OnGround(at + new Vector3(-3.2f, 0f, 0f));
            if (Mathf.Abs(start.y - _field.y) > 0.6f)
            {
                JointSay($"ball walk would start off the field: at={FarV(start)} field={FarN(_field.y)}");
                JointNot(Name);
                yield break;
            }
            yield return JointPut(start, put);
            var hands = FarPc().GetPlayerCharacter().GetPlayerBody();
            ForceGrab(hands.GetLeftHand(), ball.GameObject);
            ForceGrab(hands.GetRightHand(), ball.GameObject);
            yield return Wait(1.5f);
            bool grabbed = ball.IsValid && ball.IsGrabbed;
            JointSay($"ball grabbed={grabbed} at={FarV(ball.GameObject.transform.position)} home={FarV(_jointBall)}");
            var watched = new JointBall();
            var watch = StartCoroutine(JointBallWatch(14f, watched));
            var walk = new JointWalked();
            yield return JointWalk(90f, 3f, walk);
            yield return watch;
            JointSay($"ball bodies={watched.Bodies} newBodyFromCheck={JointFar(watched.FromCheck)} ballHomeAfter={JointFar(watched.HomeAfter)} hipsInTrap2={watched.HipsIn} nearestTrap2={JointFar(watched.Nearest)} ballCounted={watched.BallIn}");
            // Never in the zone and not put back: the walk missed it, which says nothing of the mod.
            if (!grabbed || !walk.Moved || !watched.HipsIn && watched.Bodies == 0)
            {
                JointSay($"ball walk: nearest to Trap2 {JointFar(watched.Nearest)}");
                JointNot(Name);
                yield break;
            }
            Check(Name, watched.Bodies == 1 && watched.FromCheck < 4f && watched.HomeAfter <= 3f,
                $"{watched.Bodies} new, {JointFar(watched.FromCheck)} m from Check, the ball home after {JointFar(watched.HomeAfter)} s");
        }

        private static string JointFar(float value) => value == float.MaxValue ? "never" : FarN(value);

        private sealed class JointBall
        {
            public int Bodies;
            /// <summary>The nearest the new body was to Check in its first second.</summary>
            public float FromCheck = float.MaxValue;
            /// <summary>Seconds from the new body until the ball was at its place and not held.</summary>
            public float HomeAfter = float.MaxValue;
            /// <summary>The first body's hips were in Trap2, the ball was counted there, and the hips' nearest to its middle.</summary>
            public bool HipsIn, BallIn;
            public float Nearest = float.MaxValue;
        }

        private IEnumerator JointBallWatch(float seconds, JointBall seen)
        {
            var pc = FarPc();
            var player = RemotePlayer;
            var trap = Mark.Of(RunaItem("joint-trap2"));
            var last = pc.GetPlayerCharacter();
            float t0 = Time.realtimeSinceStartup, born = 0f, logged = 0f;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                float t = Time.realtimeSinceStartup;
                var now = pc.GetPlayerCharacter();
                if (now && now != last) { seen.Bodies++; last = now; born = t; }
                var ball = RundLive("joint-ball");
                bool hips = now && trap != null && MarkerWatch.Has(trap, player);
                bool counted = MarkerWatch.Inside("joint-trap2", "joint-ball");
                seen.BallIn |= counted;
                if (born <= 0f && now)
                {
                    seen.HipsIn |= hips;
                    seen.Nearest = Mathf.Min(seen.Nearest, KlOff(pc, _jointTrap2));
                }
                if (born > 0f)
                {
                    if (t - born < 1f) seen.FromCheck = Mathf.Min(seen.FromCheck, KlOff(pc, _jointCheck));
                    // Flat: a ball at rest has its middle well over the spot it was placed at.
                    if (seen.HomeAfter == float.MaxValue && ball != null && !ball.IsHeld && !ball.IsGrabbed
                        && Vector3.Distance(Flat2D(ball.GameObject.transform.position), Flat2D(_jointBall)) < 1.5f) seen.HomeAfter = t - born;
                }
                if (t - logged >= 0.25f)
                {
                    logged = t;
                    JointSay((ball == null ? "ball gone" : $"ball at={FarV(ball.GameObject.transform.position)} grabbed={ball.IsGrabbed} player={FarV(pc.GetPlayerTransform().position)}")
                        + $" hipsInTrap2={hips} ballInTrap2={counted}");
                }
                yield return null;
            }
        }

        private IEnumerator JointDrive()
        {
            var put = new Outcome();
            var start = _jointCheck + new Vector3(0f, 0f, -12f);
            yield return JointPut(OnGround(start + new Vector3(3f, 0f, 0f)), put);
            var got = new List<GameObject>();
            yield return RaceCar("joint drive", start + Vector3.up * 0.3f, Quaternion.identity, got);
            if (got[0] == null) yield break;
            yield return Wait(1f);
            var car = got[0];
            var vehicle = car.GetComponent<PlayerVehicle>();
            vehicle.GetActionEnterExitInteract().RequestEnter(FarPc());
            var sat = new Outcome();
            yield return Until(() => vehicle.GetDriverPlayerController() == FarPc(), 8f, sat);
            Check("joint drive: the guest is at the wheel", sat.Ok);
            if (!sat.Ok) { RundDestroyQuiet("race"); yield break; }
            var player = RemotePlayer;
            var first = FarPc().GetPlayerCharacter();
            JointSay($"drive place before={(Checkpoints.PlaceOf(player) is Vector3 a ? FarV(a) : "none")}");
            yield return KlDrive(car, _jointCheck + new Vector3(0f, 0f, 5f), () => car.transform.position.z > _jointCheck.z + 4f);
            yield return Wait(1f);
            JointSay($"drive place after={(Checkpoints.PlaceOf(player) is Vector3 b ? FarV(b) : "none")} car={FarV(car.transform.position)}");
            if (car.transform.position.z < _jointCheck.z - 6f)
            {
                JointSay("NOT MEASURED drive: the car doesn't follow the host's speed");
                Skip("joint drive: through the checkpoint and into the zone", "the car doesn't follow");
                RundDestroyQuiet("race");
                yield break;
            }
            Check("joint drive: the checkpoint is there after the drive", Checkpoints.PlaceOf(player) != null);

            var body = car.GetComponent<Rigidbody>();
            var from = _jointTrap + new Vector3(0f, 0.5f, -18f);
            body.position = from;
            body.rotation = Quaternion.identity;
            body.velocity = body.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(from, Quaternion.identity);
            MarkerWatch.Teleported(first.GetInstanceID());
            yield return Wait(1f);
            yield return KlDrive(car, _jointTrap, () => FarPc().GetPlayerCharacter() != first, 30f);
            yield return Wait(5f);
            var now = FarPc().GetPlayerCharacter();
            Check("joint drive: at 30 m/s the driver is out, at the checkpoint", now && now != first && player.IsSeated != true && KlOff(FarPc(), _jointCheck) < 5f,
                $"new body {now != first}, seated {player.IsSeated}, {KlOff(FarPc(), _jointCheck):F1} m off");
            Check("joint drive: the car stays, empty", car != null && vehicle != null && vehicle.GetDriverPlayerController() == null,
                car == null ? "gone" : $"car at {car.transform.position:F1}");
            RundDestroyQuiet("race");
            yield return Wait(1f);
        }

        // Twice: at once, as under the map or at a barrier, and after 2 s, as in a kill area or water.
        private IEnumerator JointDeath()
        {
            yield return JointDie(0f, "joint death");
            yield return JointDie(2f, "joint death, 2 s");
        }

        private IEnumerator JointDie(float delay, string name)
        {
            var put = new Outcome();
            yield return JointPut(JointOn(0f, -6f), put);
            var body = FarGuest();
            if (!body) { Check($"{name}: a body to kill", false); yield break; }
            var last = FarPc().GetPlayerCharacter();
            var at = FarGuestAt();
            var was = at;
            JointSay($"death killed at={FarV(at)} delay={FarN(delay)} check={FarV(_jointCheck)}");
            if (delay > 0f) body.Kill(delay);
            else body.Kill();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 20f)
            {
                var now = FarPc().GetPlayerCharacter();
                if (now && now != last) { last = now; JointSay($"death new body after={FarN(Time.realtimeSinceStartup - t0)} at={FarV(FarGuestAt())}"); }
                var here = FarGuestAt();
                if (now && Vector3.Distance(here, was) > 3f) JointSay($"death jump after={FarN(Time.realtimeSinceStartup - t0)} from={FarV(was)} to={FarV(here)}");
                if (now) was = here;
                yield return null;
            }
            Check($"{name}: at the end the guest is under 4 m from the checkpoint", FarGuest() && KlOff(FarPc(), _jointCheck) < 4f,
                FarGuest() ? $"{KlOff(FarPc(), _jointCheck):F1} m off" : "no body");
        }

        // Part J of FarBig, round the crowd's place.
        private IEnumerator JointCircle()
        {
            var o = new Outcome();
            yield return Travel(_jointCrowdAt.x, _jointCrowdAt.z, () => Ground(_jointCrowdAt.x, _jointCrowdAt.z), o);
            var put = new Outcome();
            yield return JointPut(_jointCrowdAt + new Vector3(2f, 0f, 0f), put);
            float t0 = Time.realtimeSinceStartup, same = t0;
            int have = FarHave("J");
            while (Time.realtimeSinceStartup - t0 < 40f && !(have >= 500 && Time.realtimeSinceStartup - same >= 5f))
            {
                yield return null;
                int n = FarHave("J");
                if (n != have) { have = n; same = Time.realtimeSinceStartup; }
            }
            Check("joint circle: 500 or more chairs stand", have >= 500, $"{have} of 900");
            int made = _far.Sum(t => t.Made), removed = _far.Sum(t => t.Removed);
            var before = _far.Where(t => t.Group == "J").ToDictionary(t => t.Id, t => (t.Made, t.Removed));
            FarSay($"J settled have={FarHave("J")}/900");
            FarMark();
            yield return JointTell($"circle:{FarN(_jointCrowdAt.x)}:{FarN(_jointCrowdAt.z)}:2:20", 0f);
            float path = 0f, start = Time.realtimeSinceStartup;
            var last = FarGuestAt();
            bool pictured = false;
            while (Time.realtimeSinceStartup - start < 22f)
            {
                var at = FarGuestAt();
                path += Vector3.Distance(Flat2D(at), Flat2D(last));
                last = at;
                if (!pictured && Time.realtimeSinceStartup - start > 6f) { pictured = true; StartCoroutine(JointTell("picture", 0f)); }
                yield return null;
            }
            var changed = _far.Where(t => t.Group == "J" && (t.Made != before[t.Id].Made || t.Removed != before[t.Id].Removed)).ToList();
            var far = changed.Select(t => Vector3.Distance(t.At, _jointCrowdAt)).OrderBy(v => v).ToList();
            var all = _far.Where(t => t.Group == "J" && t.There).Select(t => Vector3.Distance(t.At, _jointCrowdAt)).OrderBy(v => v).ToList();
            FarSay($"J walk made={_far.Sum(t => t.Made) - made} removed={_far.Sum(t => t.Removed) - removed} thingsChanged={changed.Count} nearest={(far.Count > 0 ? far[0] : -1f):F0} median={(far.Count > 0 ? far[far.Count / 2] : -1f):F0} edge={(all.Count > 0 ? all[all.Count - 1] : -1f):F0} have={FarHave("J")} path={FarN(path)} {FarCost()}");
            if (path < 2f) JointNot("joint circle: while the guest circles, only things at the edge of the range change");
            else
            {
                Check("joint circle: the guest walked over 20 m", path > 20f, $"{path:F0} m");
                Check("joint circle: while the guest circles, only things at the edge of the range change", far.Count == 0 || far[0] > 60f,
                    $"{changed.Count} things, the nearest {(far.Count > 0 ? far[0] : -1f):F0} m from the host");
            }
            FarK(Joint1Word);
        }

        // ------------------------------------------------------------------ launch 2

        private IEnumerator JointFarStand()
        {
            var feet = OnY(_farP, 0f, -6f);
            var put = new Outcome();
            yield return JointPut(feet, put);
            yield return Wait(10f);
            foreach (var t in _far.Where(t => t.Group == "P" && !t.Loose))
            {
                var go = JointObject(t.Id);
                float off = go ? Vector3.Distance(go.transform.position, t.At) : -1f;
                Check($"joint B: {t.Id} stands on the host where its record says", go && off < 0.3f, go ? $"{off:F2} m off" : "not there");
            }
            var at = FarGuestAt();
            var ground = RundBare(at);
            Check("joint B: the guest is still there", Vector3.Distance(Flat2D(at), Flat2D(feet)) < 3f && at.y > ground.y,
                $"{Vector3.Distance(Flat2D(at), Flat2D(feet)):F1} m off, hips {at.y - ground.y:F2} over the ground");
            yield return JointTell("list:far");
            yield return JointTell($"look:{FarV(_farP + new Vector3(0f, 14f, -26f))}>{FarV(_farP)}");

            yield return Wait(20f);
            var ball = JointObject("far-ball");
            float under = ball ? RundBare(ball.transform.position).y : 0f;
            FarSay(ball ? $"C host ball={FarV(ball.transform.position)} ground={FarN(under)}" : "C host ball gone");
            yield return JointTell("list:C");
            Check("joint C: after 30 s the ball lies on the ground on the host", ball && ball.transform.position.y > under - 0.2f && ball.transform.position.y < under + 3f,
                ball ? $"y {ball.transform.position.y:F2}, ground {under:F2}" : "gone");
        }

        private IEnumerator JointFloor()
        {
            var top = _farFloor + Vector3.up * 3f;
            var put = new Outcome();
            yield return JointPut(top + new Vector3(-2f, 0.125f, -2f), put);
            yield return Wait(2f);
            var walk = new JointWalked();
            yield return JointWalk(0f, 2f, walk);
            float y0 = walk.From.y, onFloorLow = float.MaxValue, onRampLow = float.MaxValue;
            var text = new StringBuilder();
            foreach (var at in walk.Samples)
            {
                if (at.z < _farFloor.z + 4f) onFloorLow = Mathf.Min(onFloorLow, at.y);
                else if (at.z < _farFloor.z + 10f) onRampLow = Mathf.Min(onRampLow, at.y);
            }
            for (int i = 0; i < walk.Samples.Count; i += 6) text.Append(FarV(walk.Samples[i])).Append(';');
            FarSay($"D hostHT start={FarN(y0)} floorTop={FarN(top.y)} {text}");
            if (!walk.Moved) { JointNot("joint D: the floor"); JointNot("joint D: the ramp"); }
            else
            {
                Check("joint D: the guest stays on the floor", y0 > top.y && onFloorLow > top.y, $"start {y0:F2}, lowest on the floor {onFloorLow:F2}, floor {top.y:F2}");
                Check("joint D: the guest goes down with the ramp", onRampLow < y0 - 1f && onRampLow > _farFloor.y, $"lowest on the ramp {onRampLow:F2}");
            }
            yield return JointTell($"look:{FarV(new Vector3(_farP.x - 14f, _farP.y + 6f, _farP.z - 16f))}>{FarV(top + new Vector3(-2f, 0f, 4f))}");
        }

        private IEnumerator JointDoor()
        {
            var button = _far.First(t => t.Id == "far-button").At;
            var beside = OnGround(button + new Vector3(0f, 0f, -5f));
            var put = new Outcome();
            yield return JointPut(beside, put);
            yield return Wait(3f);
            var door = JointObject("far-door");
            var scripts = door ? Scripts(door, "AutomaticDoor") : null;
            bool Open() => scripts != null && scripts.Any(c => true.Equals(Member(c, "IsOpen,bIsOpen")));
            bool shut = scripts != null && scripts.Count > 0 && !Open();

            bool opened = false;
            for (int attempt = 0; attempt < 2 && !opened; attempt++)
            {
                if (attempt > 0) yield return JointPut(beside, put);
                yield return JointPut(button, put);
                float t0 = Time.realtimeSinceStartup, next = 0f;
                while (Time.realtimeSinceStartup - t0 < 8f && !opened)
                {
                    if (Time.realtimeSinceStartup >= next)
                    {
                        next = Time.realtimeSinceStartup + 0.5f;
                        var body = FarGuest();
                        var ragdoll = body ? body.GetRagdollController() : null;
                        JointSay($"door open={Open()} height={FarN(FarGuestAt().y - button.y)} active={(ragdoll && ragdoll.IsActiveRagdoll())}");
                    }
                    opened = Open();
                    yield return null;
                }
            }
            var at = _far.First(t => t.Id == "far-door").At;
            yield return JointTell($"look:{FarV(at + new Vector3(-5f, 4f, -9f))}>{FarV(at + Vector3.up * 1.5f)}");
            yield return JointPut(beside, put);
            var closed = new Outcome();
            yield return Until(() => !Open(), 10f, closed);
            Check("joint G: the door is shut before the guest is on the button", shut);
            Check("joint G: the door opens while the guest is on the button", opened);
            Check("joint G: the door shuts again within 10 s", opened && closed.Ok);
        }

        private IEnumerator JointFlags()
        {
            var f = _farP;
            foreach (int speed in new[] { 30, 50 })
            {
                var put = new Outcome();
                yield return JointPut(OnGround(f + new Vector3(-1f, 0f, 0f)), put);
                var got = new List<GameObject>();
                yield return RaceCar($"joint E{speed}", f + new Vector3(-4f, 0.3f, 0f), Quaternion.Euler(0f, -90f, 0f), got);
                if (got[got.Count - 1] == null) yield break;
                yield return Wait(1f);
                var car = got[got.Count - 1];
                var seat = car.GetComponent<PlayerVehicle>().GetActionEnterExitInteract();
                var rb = car.GetComponent<Rigidbody>();
                seat.RequestEnter(FarPc());
                var sat = new Outcome();
                yield return Until(() => seat.GetDriverController() == FarPc(), 8f, sat);
                Check($"joint E{speed}: the guest is at the wheel", sat.Ok);
                if (!sat.Ok) { RundDestroyQuiet("race"); yield break; }
                var high = new Vector3(rb.position.x, 150f, f.z);
                rb.isKinematic = true;
                rb.position = high;
                car.transform.position = high;
                yield return Wait(1f);

                var flags = _far.Where(t => t.Group == "road").ToList();
                var squares = new HashSet<Vector2Int>();
                var loaded = new float[flags.Count];
                var asked = new float[flags.Count];
                var made = new float[flags.Count];
                var ahead = new float[flags.Count];
                // Only as long as this drive: a longer one would count the next drive's flags too.
                yield return JointTell($"seen:{(speed == 30 ? 58 : 38)}:E{speed}", 1f);
                rb.isKinematic = false;
                float t0 = Time.realtimeSinceStartup, next = 0f, look = 0f, gx = FarGuestAt().x;
                bool pictured = false, follows = true;
                FarMark();
                while (car && rb.position.x > f.x - 1550f && Time.realtimeSinceStartup - t0 < 70f)
                {
                    var p = rb.position;
                    rb.velocity = new Vector3(-speed, (150f - p.y) * 3f, (f.z - p.z) * 3f);
                    rb.angularVelocity = Vector3.zero;
                    rb.rotation = Quaternion.Euler(0f, -90f, 0f);
                    float now = Time.realtimeSinceStartup;
                    if (now - t0 > 5f && gx - FarGuestAt().x < 50f) { follows = false; break; }
                    if (now >= look)
                    {
                        look = now + 0.1f;
                        squares.Clear();
                        ModWorld.LoadedSquares(squares);
                        for (int i = 0; i < flags.Count; i++)
                        {
                            var flag = flags[i];
                            float before = FarGuestAt().x - flag.At.x;
                            if (loaded[i] == 0f && squares.Contains(WorldManager.WorldToChunkSpace(flag.At))) { loaded[i] = now; FarSay($"E{speed} {flag.Id} square-loaded ahead={before:F0}"); }
                            if (asked[i] == 0f && _farComing.Contains(flag.Id)) { asked[i] = now; FarSay($"E{speed} {flag.Id} asked ahead={before:F0}"); }
                            if (made[i] == 0f && JointObject(flag.Id)) { made[i] = now; ahead[i] = before; FarSay($"E{speed} {flag.Id} made ahead={before:F0}"); }
                        }
                    }
                    if (now >= next) { next = now + 1f; FarSay($"E{speed} car={FarV(rb.position)} guest={FarV(FarGuestAt())} mps={-rb.velocity.x:F1}"); }
                    // On its own: waiting for the order's turn here would stop the car.
                    if (!pictured && gx - FarGuestAt().x > 250f) { pictured = true; StartCoroutine(JointTell("picture", 0f)); }
                    yield return new WaitForFixedUpdate();
                }
                float moved = gx - FarGuestAt().x;
                rb.velocity = Vector3.zero;
                rb.isKinematic = true;
                var ride = RemotePlayer;
                seat.EvacuatePlayer(FarPc(), false);
                yield return JointPut(f, put);
                JointSay($"E{speed} out seated={ride?.IsSeated}");
                RundDestroyQuiet("race");
                float clear = Time.realtimeSinceStartup;
                var gone = new Outcome();
                yield return Until(() =>
                {
                    if (FarHave("road") != 0) clear = Time.realtimeSinceStartup;
                    return Time.realtimeSinceStartup - clear >= 5f;
                }, 30f, gone);
                JointSay($"E{speed} road flags gone={gone.Ok}");

                if (!follows)
                {
                    JointSay($"NOT MEASURED E{speed}: the car doesn't follow the host's speed");
                    Skip($"joint E{speed}: the flags ahead of a car", "the car doesn't follow");
                    yield break;
                }
                var seenAhead = Enumerable.Range(0, flags.Count).Where(i => made[i] > 0f).Select(i => ahead[i]).OrderBy(v => v).ToList();
                float median = seenAhead.Count > 0 ? seenAhead[seenAhead.Count / 2] : -1f;
                Check($"joint E{speed}: the guest was driven past all flags", moved > 1450f, $"{moved:F0} m");
                Check($"joint E{speed}: every flag is made ahead of the guest, median 40 m or more",
                    seenAhead.Count == flags.Count && seenAhead.All(v => v > 0f) && median >= 40f,
                    $"{seenAhead.Count} of {flags.Count}, least {(seenAhead.Count > 0 ? seenAhead[0] : -1f):F0} m, median {median:F0} m; {FarCost()}");
            }
        }
    }
}
