// Run D, s:buttonsfix2 and s:buttonsfix3: a leaf isn't solid
// from when it starts to move until it stands and nobody touches it. The watch on a door is RunDSwitching4's. What can't be tried
// is a FAIL.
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
        private const string SewerTrap = "a4814a1e53f536543ab7bf2517b0abd0";

        private IEnumerator SwFix2()
        {
            foreach (var (id, key, x) in new[] { ("sw-swing", PoshGate, -15f), ("sw-iron", IronDoors, 12f), ("sw-turn", FireDoor, 15f) })
                yield return SwPart("opening onto somebody: " + id, SwOpensOnto(id, key, x, 1f, true), 150f);
            yield return SwPart("in the leaf as it stops: sw-swing", SwStopsIn("sw-swing", PoshGate, -15f), 90f);
            yield return SwPart("in the leaf as it stops: sw-iron", SwStopsIn("sw-iron", IronDoors, 12f), 90f);
            yield return SwPart("holding the leaf: sw-swing", SwHeld("sw-swing", PoshGate, -15f), 90f);
            yield return SwPart("holding the leaf: sw-turn", SwHeld("sw-turn", FireDoor, 15f), 90f);
            yield return SwPart("picked up open: sw-iron", SwPickedUp("sw-iron", IronDoors, 12f, 2f), 100f);
            foreach (var (id, key, x) in new[] { ("sw-swing", PoshGate, -15f), ("sw-iron", IronDoors, 12f), ("sw-turn", FireDoor, 15f) })
                yield return SwPart("shutting: " + id, SwShutting(id, key, x), 220f);
            _swDone = true;
        }

        // Everything else.
        private IEnumerator SwFix3()
        {
            yield return SwPart("opening onto somebody further off: sw-turn", SwOpensOnto("sw-turn", FireDoor, 15f, 3f), 90f);
            yield return SwPart("opening onto somebody: sw-gate", SwOpensOnto("sw-gate", PoshGate2, -24f), 90f);
            yield return SwPart("opening onto somebody: sw-shutter", SwOpensOnto("sw-shutter", Garage2, 0f), 90f);
            yield return SwPart("holding the leaf: sw-gate", SwHeld("sw-gate", PoshGate2, -24f), 90f);
            yield return SwPart("two quick presses: sw-gate", SwTwice(), 100f);
            yield return SwPart("the trapdoor", SwTrapdoor(), 180f);
            yield return SwPart("a garage's own button", SwOwnButton(), 100f);
            yield return SwPart("put down leaning", SwLeaning(), 180f);
            yield return SwPart("a button under a leaf", SwUnderLeaf(), 150f);
            yield return SwPart("why some things don't work", SwWhyNot(), 200f);
            yield return SwPart("somebody in a car: sw-shutter", SwCarWaits(), 150f);
            yield return SwPart("saved and loaded, and picked up while open", SwKeptAndHeld(), 300f);
            // Last: they stay.
            yield return SwPart("a second player", SwSecondPlayer(true), 220f);
            _swDone = true;
        }

        // Away from a door, on the side given.
        private IEnumerator SwAside(string id, Vector3 middle, Vector3 way)
        {
            yield return StandUp(LocalPc(), SwOnFree(id, middle + way * 14f), middle);
        }

        private static GameFields.Leaf SwBig(string id) =>
            GameFields.Doorway(Overlay.KindOf(id).Key).OrderByDescending(l => l.Half.x * l.Half.y * l.Half.z).First();

        // How a point of the biggest leaf has gone from shut, flat: the leaf whose box places the body.
        private static Vector3 SwSlid(string id, List<SwPoint> shut)
        {
            var movers = GameFields.Movers(Overlay.KindOf(id), SwLive(id).GameObject);
            int part = SwBig(id).Part;
            var point = shut.FirstOrDefault(p => part < movers.Length && p.Mover == movers[part]);
            return point.Mover == null ? Vector3.zero : Flat2D(point.Mover.TransformPoint(point.Local) - point.Shut);
        }

        // How far a box reaches from its middle along a direction.
        private static float SwReach(Vector3 half, Quaternion turn, Vector3 way) =>
            Mathf.Abs(Vector3.Dot(turn * Vector3.right, way)) * half.x + Mathf.Abs(Vector3.Dot(turn * Vector3.up, way)) * half.y
            + Mathf.Abs(Vector3.Dot(turn * Vector3.forward, way)) * half.z;

        private IEnumerator SwShutAndStill(string id, GameThing thing, SwWatch watch, Outcome result)
        {
            yield return Until(() => thing.State() == 0 && watch.Gap() <= SwShutGap && SwGhosts(id) == 0, 20f, result);
        }

        // The button is pressed while somebody stands where the leaf goes: it opens through them, they stay where they are.
        // With `then`: the line is cut while somebody stands in the open doorway.
        private IEnumerator SwOpensOnto(string id, string key, float x, float front = 1f, bool then = false)
        {
            string what = "rund buttons, opening onto somebody, " + id + (key == FireDoor ? $" at {front:F0} m" : "");
            var ready = new Outcome();
            yield return SwYard(new[] { (id, key, x, -28f), ("sw-remote", TvRemote, x, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            var thing = SwThing(id);
            var spots = thing == null ? null : SwDoorway(id, out _);
            if (spots == null) { Check($"{what}: it has its scripts and a doorway", false); yield break; }
            SwDoorway(id, out var through);
            var kind = Overlay.KindOf(id);
            var middle = spots[0];
            var shut = SwPoses(id);
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);

            // Opened once, to see which way it goes.
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(thing, true, 20f, got);
            if (!got.Ok) { Check($"{what}: it opens", false, got.Detail); yield break; }
            yield return SwRests(id); yield return Wait(0.5f);
            var slid = SwSlid(id, shut);
            if (kind.Kind == SwitchHow.Swing || kind.Kind == SwitchHow.Turn)
            {
                var swept = SwSwept(id);
                if (swept.Count == 0) { Check($"{what}: a leaf is seen turned", false, "none is"); yield break; }
                if (Vector3.Dot(swept[0].Spot - middle, through) < 0f) through = -through;
            }
            var watch = new SwWatch(what, id, thing, middle, through, shut);
            yield return SwAside(id, middle, through);
            Switches.Set(id, false, true);
            yield return SwShutAndStill(id, thing, watch, got);
            if (!got.Ok) { Check($"{what}: tried (it shut again first)", false, $"state {thing.State()}, {watch.Gap():F2} m from shut"); yield break; }
            yield return Wait(1f);

            Overlay.RecordPose(id, out var pos, out var rot);
            var big = SwBig(id);
            Vector3 at = middle;
            if (kind.Kind == SwitchHow.Swing)
                // In front of the leaf's outer third (the box's middle is half way along it); the Iron Doors nearer the hinge, their
                // leaf being short.
                at = pos + rot * big.Hinge + Flat2D(rot * (big.Centre - big.Hinge)) * (key == IronDoors ? 1.2f : 5f / 3f)
                    + through * (key == IronDoors ? front * 0.7f : front);
            else if (kind.Kind == SwitchHow.Turn) at = middle + through * front;
            // Right in front: nobody can stand in a shut shutter, and it goes up past them.
            else if (kind.Kind == SwitchHow.Shutter) at = middle + through * 0.6f;
            else if (kind.Kind == SwitchHow.Slide)
            {
                if (slid.magnitude < 0.5f) { Check($"{what}: tried (the side it slides to is known)", false, $"it went {slid.magnitude:F2} m"); yield break; }
                var way = slid.normalized;
                // In its path, past the end it leads with.
                at = pos + rot * big.Centre + way * (SwReach(big.Half, rot * big.Turn, way) + Mathf.Min(2f, slid.magnitude * 0.7f));
            }
            var spot = SwOnFree(id, at);
            yield return StandUp(LocalPc(), spot, spot - through);
            yield return Wait(1f);
            float off = Vector3.Distance(Flat2D(Hips()), Flat2D(spot));
            if (off > 0.5f) { Check($"{what}: tried (stands within 0.5 m of the spot)", false, $"{off:F2} m off {spot:F1}"); yield break; }
            watch = new SwWatch(what, id, thing, spot, through, shut);
            Info($"[rund] {what}: the button is pressed, {off:F2} m from the spot; {watch.Place()}");
            Overlay.Press("sw-remote");
            float farthest = 0f;
            yield return SwSampled(watch, 5f, () => { farthest = Mathf.Max(farthest, watch.Gap()); return false; });
            bool opened = thing.State() == 1 && farthest > 0.5f, tried = opened && (watch.Met || kind.Kind == SwitchHow.Shutter);
            Info($"[rund] {what}: {watch.Summary()}, leaves went {farthest:F2} m, end {watch.Place()}");
            Check($"{what}: tried, the button opened it and the leaf met them", tried, $"state {thing.State()}, leaves {farthest:F2} m, met {watch.Met}");
            Check($"{what}: nobody is moved (0.5 m in 0.25 s, 0.3 m up or down)",
                tried && watch.StepStill <= 0.5f && watch.Raised <= 0.3f && !watch.Knocked,
                tried ? $"{watch.StepStill:F2} m, height {watch.Raised:F2}, knocked {watch.Knocked}" : "not tried");
            yield return SwAside(id, middle, -through);
            yield return SwSolidIn(id, 2f, got);
            Check($"{what}: the leaf is solid again within 1 s of being free, never with somebody in it", tried && watch.WentLoose && watch.Sound && got.Ok,
                tried && watch.WentLoose ? $"{watch.Loose()}, {SwGhosts(id)} colliders off at the end" : $"not tried: met {tried}, loose {watch.WentLoose}; {watch.Loose()}");
            if (!then) { _swDone = true; yield break; }

            Overlay.RecordPose(id, out var cutPos, out var cutRot);
            Vector3 stand = middle;
            bool inIt = false;
            foreach (var s in spots)
            {
                stand = s;
                yield return StandUp(LocalPc(), s, s + through);
                yield return Wait(1f);
                if (inIt = GameFields.Who(GameFields.Doorway(kind.Key), cutPos, cutRot) == 1) break;
            }
            var stood = Hips();
            Check($"{what}: the line is cut", Overlay.SetLinks("sw-remote", new string[0], Player(0)));
            yield return Wait(3f);
            Check($"{what}: the line cut with somebody in the doorway, it isn't shut on them", inIt && opened && thing.State() == 1 && watch.Gap() > 0.5f
                && Vector3.Distance(stood, Hips()) < 0.5f,
                inIt ? $"state {thing.State()}, {watch.Gap():F2} m from shut, moved {Vector3.Distance(stood, Hips()):F2}" : $"not tried: not in the doorway at {stand:F1}");
            _swDone = true;
        }

        // Somebody where the open leaf comes to rest: it opens into them and stands with them in it, not solid until they've
        // walked out.
        private IEnumerator SwStopsIn(string id, string key, float x)
        {
            string what = "rund buttons, " + id + ", in the leaf as it stops";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, key, x, -28f), ("sw-remote", TvRemote, x, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            var thing = SwThing(id);
            if (thing == null || SwDoorway(id, out var through) == null) { Check($"{what}: tried (it has its scripts and a doorway)", false, "not tried"); yield break; }
            var middle = SwDoorway(id, out through)[0];
            var shut = SwPoses(id);
            var kind = Overlay.KindOf(id);
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(thing, true, 20f, got);
            yield return SwRests(id); yield return Wait(0.5f);
            Overlay.RecordPose(id, out var pos, out var rot);
            var (rest, turn) = SwBoxNow(SwBig(id), GameFields.Movers(kind, SwLive(id).GameObject), pos, rot);
            var half = SwBig(id).Half;
            var normal = Flat(turn * (half.x <= half.z ? Vector3.right : Vector3.forward));
            var watch = new SwWatch(what, id, thing, middle, through, shut);
            yield return SwAside(id, middle, through);
            Switches.Set(id, false, true);
            yield return SwShutAndStill(id, thing, watch, got);
            if (!got.Ok) { Check($"{what}: tried (it shut again first)", false, $"not tried: {watch.Gap():F2} m from shut"); yield break; }
            var spot = SwOnFree(id, rest);
            yield return StandUp(LocalPc(), spot, spot + normal);
            yield return Wait(1f);
            watch = new SwWatch(what, id, thing, spot, through, shut);
            Overlay.Press("sw-remote");
            yield return SwSampled(watch, 6f);
            bool tried = thing.State() == 1 && watch.StoppedIn >= 2f;
            Info($"[rund] {what}: {watch.Summary()}, stood with them in it {watch.StoppedIn:F2} s, end {watch.Place()}");
            Check($"{what}: tried, the leaf stopped with them in it", tried, $"state {thing.State()}, {watch.StoppedIn:F2} s of 2, at {spot:F1}");
            Check($"{what}: never solid with somebody in it, nobody moved", tried && watch.SolidStopped <= 0f && !watch.SolidOn && SwGhosts(id) > 0 && watch.StepStill <= 0.5f && !watch.Knocked,
                tried ? $"solid {watch.SolidStopped:F2} s, {SwGhosts(id)} colliders off, {watch.StepStill:F2} m in 0.25 s, knocked {watch.Knocked}" : "not tried");
            var from = Hips();
            watch.Walking = true;
            yield return WalkTowards(spot + normal * 3f, 3f, () => { watch.Sample(); return false; }, 0f);
            watch.Walking = false;
            if (Vector3.Distance(Flat2D(from), Flat2D(Hips())) < 1f)
                yield return WalkTowards(spot - normal * 3f, 3f, () => { watch.Sample(); return false; }, 0f);
            yield return SwSampled(watch, 2f);
            float walked = Vector3.Distance(Flat2D(from), Flat2D(Hips()));
            Check($"{what}: they walk out and it is solid within 1 s", tried && walked >= 1f && SwGhosts(id) == 0 && watch.Sound,
                tried ? $"walked {walked:F2} m, {SwGhosts(id)} colliders off, {watch.Loose()}" : "not tried");
            _swDone = true;
        }

        // The three that swing or turn: three runs in while each shuts, and one run through while it opens.
        private IEnumerator SwShutting(string id, string key, float x)
        {
            string what = "rund buttons, " + id + ", shutting";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, key, x, -28f), ("sw-remote", TvRemote, x + (x > 0f ? -12f : 12f), -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            var thing = SwThing(id);
            var spots = thing == null ? null : SwDoorway(id, out _);
            if (spots == null) { Check($"{what}: it has its scripts and a doorway", false); yield break; }
            SwDoorway(id, out var through);
            var kind = Overlay.KindOf(id);
            var shut = SwPoses(id);
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(thing, true, 20f, got);
            if (!got.Ok) { Check($"{what}: it opens", false, got.Detail); yield break; }
            yield return SwRests(id); yield return Wait(0.5f);
            var swept = SwSwept(id);
            if (swept.Count > 0 && Vector3.Dot(swept[0].Spot - spots[0], through) < 0f) through = -through;
            Vector3 spot = default;
            bool found = false;
            foreach (var s in spots)
            {
                yield return StandUp(LocalPc(), s, s + through);
                yield return Wait(1f);
                Overlay.RecordPose(id, out var pos, out var rot);
                SwAsks(what + $", standing at {s:F1}", id, LocalPc());
                if (GameFields.Who(GameFields.Doorway(kind.Key), pos, rot) != 1) continue;
                (spot, found) = (s, true);
                break;
            }
            if (!found)
            {
                Check($"{what}: a player can stand in its doorway", false, $"tried {string.Join(" and ", spots.Select(s => s.ToString("F1")).ToArray())}");
                spot = spots[0];   // shutting is tried all the same
            }
            yield return SwToldWithSomebody(what, id, thing, spot, through, shut);
            yield return SwRunIn(id, thing, true, spot, through, shut);
            yield return SwThroughOpening(what, id, thing, spot, through, shut);
            _swDone = true;
        }

        // Somebody stands in the open doorway and it is told to shut: it mustn't start.
        private IEnumerator SwToldWithSomebody(string what, string id, GameThing thing, Vector3 spot, Vector3 through, List<SwPoint> shut)
        {
            what += ", told with somebody in the doorway";
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(thing, true, 20f, got);
            yield return Wait(2f);
            yield return StandUp(LocalPc(), spot, spot + through);
            yield return Wait(1f);
            var watch = new SwWatch(what, id, thing, spot, through, shut);
            bool between = watch.Between(), asked = watch.InWay(), tried = got.Ok && (between || asked);
            SwAsks(what + ", at the order", id, LocalPc());
            Switches.Set(id, false, true);
            yield return SwSampled(watch, 5f);
            Info($"[rund] {what}: in the doorway {between}, the mod's in the way {asked}, {watch.Summary()}, end {watch.Place()}");
            Check($"{what}: it doesn't start to shut on them", tried && !watch.Started && thing.State() == 1,
                watch.Started ? $"it STARTS to shut: in the doorway {between}, the mod's in the way {asked}" : tried ? $"state {thing.State()}" : "not tried: not in its doorway");
            yield return SwAside(id, spot, -through);
            yield return SwUntil(thing, false, 15f, got);
            Check($"{what}: it shuts once they've gone", tried && got.Ok, tried ? got.Detail : "not tried");
        }

        // A run through while it opens: up to three goes until a leaf meets the runner.
        private IEnumerator SwThroughOpening(string what, string id, GameThing thing, Vector3 spot, Vector3 through, List<SwPoint> shut)
        {
            var got = new Outcome();
            var kind = Overlay.KindOf(id);
            // The Iron Doors start 0.1 to 0.7 s after the press, never the same: their runner stands just outside the leaf's sweep
            // and goes when it moves. Everybody else runs 3 m, after a fixed wait.
            bool iron = kind.Key == IronDoors;
            var delays = iron ? new[] { 0f, 0f, 0f } : new[] { 0f, 0.25f, 0.5f };
            var fronts = iron ? new[] { 1.5f, 1.7f, 1.3f } : new[] { 3f, 3f, 3f };
            // The first go is through the middle. The further ones at a door that swings are along where its big leaf goes.
            var lane = spot;
            if (kind.Kind == SwitchHow.Swing && Overlay.RecordPose(id, out var pos, out var rot))
            {
                var big = SwBig(id);
                var reach = pos + rot * big.Hinge + Flat2D(rot * (big.Centre - big.Hinge)) * (kind.Key == IronDoors ? 1.2f : 5f / 3f);
                var across = Vector3.Cross(Vector3.up, through).normalized;
                lane = spot + across * Vector3.Dot(reach - spot, across);
            }
            SwWatch watch = null;
            bool harmed = false;
            for (int go = 0; go < delays.Length && watch?.Met != true; go++)
            {
                var way = go == 0 && !iron ? spot : lane;
                watch = new SwWatch(what + ", run through while it opens", id, thing, way, -through, shut);
                yield return SwAside(id, spot, -through);
                Switches.Set(id, false, true);
                yield return SwShutAndStill(id, thing, watch, got);
                if (!got.Ok) { Check($"{what}, run through while it opens: tried (it shut first)", false, $"{watch.Gap():F2} m from shut"); yield break; }
                yield return StandUp(LocalPc(), SwOnFree(id, way + through * fronts[go]), way);
                yield return Wait(1f);
                watch.Begin();
                Overlay.Press("sw-remote");
                if (iron)
                {
                    float pressed = Time.realtimeSinceStartup;
                    while (watch.Gap() < 0.03f && Time.realtimeSinceStartup - pressed < 5f) { watch.Sample(); yield return null; }
                }
                if (delays[go] > 0f) yield return SwSampled(watch, delays[go]);
                watch.Walking = true;
                yield return WalkTowards(way - through * 3f, 3f, () => { watch.Sample(); return false; }, 0f);
                watch.Walking = false;
                yield return SwSampled(watch, 3f);
                harmed |= watch.Thrown || watch.Knocked || watch.Caught;
                Info($"[rund] {what}, run through while it opens, go {go + 1} after {delays[go]:F2} s from {fronts[go]:F1} m at {way:F1}: {watch.Summary()}, end {watch.Place()}");
            }
            Check($"{what}, run through while it opens: tried, the leaf met them", watch.Met, watch.Summary());
            Check($"{what}, run through while it opens: nobody is thrown or caught", watch.Met && !harmed,
                $"in 0.25 s {watch.StepWalked:F2} m walking, {watch.StepStill:F2} standing, back {watch.Back:F2}, sideways {watch.Sideways:F2}, up or down {watch.Raised:F2}, knocked {watch.Knocked}, caught {watch.Caught}, harmed in any go {harmed}");
            yield return SwAside(id, spot, through);
            yield return SwSolidIn(id, 2f, got);
            Check($"{what}, run through while it opens: the leaf is solid again", watch.Met && watch.WentLoose && watch.Sound && got.Ok,
                watch.Met && watch.WentLoose ? watch.Loose() : $"not tried: met {watch.Met}, loose {watch.WentLoose}");
        }

        // The top of a leaf's box, or the ground where that is higher.
        private static Vector3 SwTop(Vector3 centre, Quaternion turn, Vector3 half) =>
            new Vector3(centre.x, Mathf.Max(centre.y + SwReach(half, turn, Vector3.up), OnGround(centre).y), centre.z);

        // None of the mod's switched off, and every collider on a leaf on.
        private void SwSolidCheck(string what, string id)
        {
            var o = SwLive(id);
            if (o == null) { Check(what, false, "not tried: it isn't there"); return; }
            var boxes = GameFields.Movers(Overlay.KindOf(id), o.GameObject).Where(m => m != null)
                .SelectMany(m => m.GetComponentsInChildren<BoxCollider>(true)).Where(c => !c.isTrigger).ToList();
            int off = boxes.Count(c => !c.enabled), ghosts = SwGhosts(id);
            Check(what, boxes.Count > 0 && off == 0 && ghosts == 0, $"{boxes.Count} boxes, {off} off, {ghosts} held off by the mod");
        }

        // The lamp and the gate through a load, and the Fire Station Door picked up by itself while open, on free ground.
        private IEnumerator SwKeptAndHeld()
        {
            const string what = "rund buttons, save, load and pick up";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            // The door has a button of its own line: the state of a thing nothing is connected to is forgotten at loading.
            yield return SwYard(KeptThings.Concat(new[] { ("sw-turn", FireDoor, 12f, -28f), ("sw-tb", TvRemote, 12f, -8f) }), true, ok);
            if (!ok.Ok) yield break;
            var all = KeptTargets.Concat(new[] { "sw-a", "sw-turn", "sw-tb" }).ToArray();
            yield return SwPlaced(what, all, ok);
            if (!ok.Ok) yield break;
            var p = Player(0);
            Check($"{what}: the lines are made", Overlay.SetLinks("sw-a", KeptTargets, p) && Overlay.SetLinks("sw-tb", new[] { "sw-turn" }, p));
            void State(string when) => Info($"[rund] {what}: sw-turn {when}: record {(Switches.IsOn("sw-turn") ? "on" : "off")}, can switch {Switches.Can("sw-turn")}, "
                + $"the door says {(SwThing("sw-turn") is GameThing t ? t.State().ToString() : "nothing, it isn't there")}, {Overlay.Pressers("sw-turn").Length} buttons");
            yield return Wait(2f);
            yield return SwOnePress(what, KeptTargets);
            Switches.Set("sw-turn", true, true);
            yield return SwShows($"{what}: the Fire Station Door stands open", new Dictionary<string, bool> { { "sw-turn", true } });
            yield return Wait(6f);

            yield return RundFly(p, what, ok);
            if (!ok.Ok) yield break;
            var at = RundPoint(RunaItem("sw-turn").Pos);
            var rot = DoorTurned(RunaItem("sw-turn").Rot);
            var live = RundLive("sw-turn");
            var middle = Box(live.GameObject).center;
            yield return RundCamera(p, middle + new Vector3(0f, 7f, -8f), middle, what);
            yield return PickUp(LocalPc(), p, live, ok);
            if (BuildMode.HeldBy(p) == null) { Check($"{what}: the open door is picked up", false, ok.Detail ?? ""); yield break; }
            yield return Wait(1f);
            State("in the hand");
            Info($"[rund] {what}: in the hand turned {BuildMode.HeldBy(p).GameObject.transform.rotation.eulerAngles:F1}, its record was {rot.eulerAngles:F1} at {at:F2}");
            // The ground under it: its pivot is its top edge.
            yield return PutNew(p, OnGround(at));
            yield return Wait(3f);
            if (BuildMode.HeldBy(p) != null)
            {
                Check($"{what}: the open door is put down", false, NotifyText(LocalPc(), "Upper center") ?? "");
                yield return Tap(p, ModFlyButton.Back);
                yield break;
            }
            var put = DoorTurned(RunaItem("sw-turn").Rot);
            var where = RundPoint(RunaItem("sw-turn").Pos);
            Info($"[rund] {what}: record turned {put.eulerAngles:F1} at {where:F2}");
            State("3 s after the put-down");
            SwSolidCheck($"{what}: put down again, the Fire Station Door's leaves are solid", "sw-turn");
            // Not the distance: it goes where it's aimed, and its pivot is its top edge.
            Check($"{what}: picked up open and put down, its record turned as before and its pivot as high", Quaternion.Angle(rot, put) < 1f && Mathf.Abs(where.y - at.y) < 0.3f,
                $"{Quaternion.Angle(rot, put):F1} degrees, {where.y - at.y:F2} m higher, {Vector3.Distance(at, where):F2} m from where it was");

            var want = SwWant(KeptTargets);
            State("before the save");
            _store.Flush();
            yield return RundWorldAgain(ok);
            if (!ok.Ok) { Check($"{what}: the world is loaded again", false, ok.Detail); yield break; }
            SwRecordKept(what, want);
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what + ", loaded", all, ok);
            if (!ok.Ok) yield break;
            State("after the load");
            yield return SwShows($"{what}: the lamp and the gate come back as they were", want);
            yield return SwShows($"{what}: the Fire Station Door comes back open", new Dictionary<string, bool> { { "sw-turn", true } });
            yield return Wait(5f);
            SwSolidCheck($"{what}: after the load the gate's leaves are solid", "sw-g");
            SwSolidCheck($"{what}: after the load the Fire Station Door's leaves are solid", "sw-turn");
            Check($"{what}: after the load its record is turned as put down", Quaternion.Angle(put, DoorTurned(RunaItem("sw-turn").Rot)) < 1f,
                $"{DoorTurned(RunaItem("sw-turn").Rot).eulerAngles:F1}, was {put.eulerAngles:F1}");
            _swDone = true;
        }
    }
}
