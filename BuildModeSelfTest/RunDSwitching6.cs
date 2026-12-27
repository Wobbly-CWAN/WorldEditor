// Run D, s:buttonsfix2 and s:buttonsfix3: a hand on a leaf
// that opens, two quick presses, picked up mid-move, somebody in a car, a second player. Each check
// counts only if the dangerous thing happened.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private sealed class SwOne
        {
            internal bool Ok;
            internal GameThing Thing;
            internal SwitchKind Kind;
            internal Vector3 Middle, Through;
            /// <summary>How a point of a leaf went, flat, when it opened.</summary>
            internal Vector3 Slid;
            internal List<SwPoint> Shut;
        }

        // A door of the yard that is there already: connected to the remote, opened once to see which way it goes, and shut.
        private IEnumerator SwLearn(string what, string id, SwOne one)
        {
            one.Ok = false;
            one.Thing = SwThing(id);
            var spots = one.Thing == null ? null : SwDoorway(id, out one.Through);
            if (spots == null) { Check($"{what}: tried (it has its scripts and a doorway)", false, "not tried"); yield break; }
            // A gate with a sensor opened for whoever stood there as it was planted: what is read next must be shut.
            yield return SwAside(id, spots[0], one.Through);
            var closed = new Outcome();
            yield return Until(() => one.Thing.State() == 0 && SwGhosts(id) == 0, 20f, closed);
            if (!closed.Ok) { SwAsks(what + ", before it is learnt", id, LocalPc()); Check($"{what}: tried (it is shut to begin with)", false, $"not tried: state {one.Thing.State()}, {SwGhosts(id)} colliders off"); yield break; }
            (one.Middle, one.Kind, one.Shut) = (spots[0], Overlay.KindOf(id), SwPoses(id));
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(one.Thing, true, 20f, got);
            if (!got.Ok) { Check($"{what}: tried (it opens)", false, $"not tried: {got.Detail}"); yield break; }
            yield return SwRests(id); yield return Wait(0.5f);
            one.Slid = SwSlid(id, one.Shut);
            var swept = SwSwept(id);
            if (swept.Count > 0 && Vector3.Dot(swept[0].Spot - one.Middle, one.Through) < 0f) one.Through = -one.Through;
            var watch = new SwWatch(what, id, one.Thing, one.Middle, one.Through, one.Shut);
            yield return SwAside(id, one.Middle, one.Through);
            Switches.Set(id, false, true);
            yield return SwShutAndStill(id, one.Thing, watch, got);
            if (!got.Ok) { SwAsks(what + ", it doesn't shut again", id, LocalPc()); Check($"{what}: tried (it shut again first)", false, $"not tried: state {one.Thing.State()}, {watch.Gap():F2} m from shut"); yield break; }
            yield return Wait(1f);
            one.Ok = true;
        }

        // Where the leaf goes as it opens.
        private Vector3 SwPath(string id, SwOne one)
        {
            Overlay.RecordPose(id, out var pos, out var rot);
            var big = SwBig(id);
            var at = one.Middle;
            // The Iron Doors' leaf is some 1.7 m: farther out is on the edge of its arc.
            bool iron = one.Kind.Key == IronDoors;
            if (one.Kind.Kind == SwitchHow.Swing)
                at = pos + rot * big.Hinge + Flat2D(rot * (big.Centre - big.Hinge)) * (iron ? 1.2f : 5f / 3f) + one.Through * (iron ? 0.7f : 1f);
            else if (one.Kind.Kind == SwitchHow.Turn) at = one.Middle + one.Through;
            else if (one.Kind.Kind == SwitchHow.Slide && one.Slid.magnitude >= 0.5f)
            {
                var way = one.Slid.normalized;
                at = pos + rot * big.Centre + way * (SwReach(big.Half, rot * big.Turn, way) + Mathf.Min(2f, one.Slid.magnitude * 0.7f));
            }
            return SwOnFree(id, at);
        }

        // S5: somebody holds the leaf as the button opens it.
        private IEnumerator SwHeld(string id, string key, float x)
        {
            string what = "rund buttons, " + id + ", holding the leaf as it opens";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, key, x, -28f), ("sw-remote", TvRemote, x, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            Overlay.RecordPose(id, out var pos, out var rot);
            var big = SwBig(id);
            var leaf = GameFields.Movers(one.Kind, SwLive(id).GameObject).Where(m => m != null)
                .SelectMany(m => m.GetComponentsInChildren<BoxCollider>(true)).Where(c => !c.isTrigger)
                .OrderByDescending(c => c.bounds.size.x * c.bounds.size.y * c.bounds.size.z).FirstOrDefault();
            if (leaf == null) { Check($"{what}: tried (a leaf to hold)", false, "not tried"); yield break; }
            // On the side it doesn't swing to: it pulls them along.
            var centre = pos + rot * big.Centre;
            var spot = SwOnFree(id, centre - one.Through * (SwReach(big.Half, rot * big.Turn, one.Through) + 0.6f));
            yield return StandUp(LocalPc(), spot, centre);
            yield return Wait(1f);
            var body = LocalPc().GetPlayerCharacter().GetPlayerBody();
            var hand = body.GetRightHand();
            try
            {
                ForceGrab(hand, leaf.gameObject);
                yield return Wait(1f);
                bool held = hand.IsGrabbing();
                var watch = new SwWatch(what, id, one.Thing, spot, one.Through, one.Shut);
                var stood = Hips();
                Overlay.Press("sw-remote");
                float farthest = 0f, along = 0f, movedAt = -1f;
                bool looked = false, stillHeld = false;
                yield return SwSampled(watch, 6f, () =>
                {
                    float gap = watch.Gap();
                    if (movedAt < 0f && gap > 0.005f) movedAt = Time.time;
                    if (!looked && movedAt >= 0f && Time.time - movedAt >= 0.1f) (looked, stillHeld) = (true, hand.IsGrabbing());
                    farthest = Mathf.Max(farthest, gap);
                    along = Mathf.Max(along, Vector3.Distance(stood, Hips()));
                    return false;
                });
                bool tried = held && one.Thing.State() == 1 && farthest > 0.5f;
                Info($"[rund] {what}: held {held}, still held {hand.IsGrabbing()}, taken {along:F2} m, knocked {watch.Knocked}, leaves went {farthest:F2} m; {watch.Place()}");
                Check($"{what}: tried, the hand holds it as it opens", tried, $"held {held}, leaves {farthest:F2} m");
                Check($"{what}: not taken over 1 m or knocked over", tried && along <= 1f && !watch.Knocked,
                    tried ? $"{along:F2} m, knocked {watch.Knocked}, still held {hand.IsGrabbing()}" : "not tried");
                Check($"{what}: the hand is let go within 0.1 s of the first movement", tried && looked && !stillHeld,
                    tried && looked ? $"held 0.1 s on: {stillHeld}" : "not tried");
            }
            finally { hand.ForceUngrab(); }
            _swDone = true;
        }

        // Two presses half a second apart, the second while the leaf is on its way, with somebody in its path.
        private IEnumerator SwTwice()
        {
            const string what = "rund buttons, sw-gate, two quick presses";
            const string id = "sw-gate";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, PoshGate2, -24f, -28f), ("sw-remote", TvRemote, -24f, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            var spot = SwPath(id, one);
            yield return StandUp(LocalPc(), spot, spot - one.Through);
            yield return Wait(1f);
            var watch = new SwWatch(what, id, one.Thing, spot, one.Through, one.Shut);
            Overlay.Press("sw-remote");
            float last = 0f;
            yield return SwSampled(watch, 0.5f, () => { last = watch.Gap(); return false; });
            yield return Wait(0.05f);   // a physics step at least
            watch.Sample();
            bool moving = watch.Gap() > SwShutGap && Mathf.Abs(watch.Gap() - last) > 0.002f;
            SwAsks(what + ", at the second press", id, LocalPc());
            Overlay.Press("sw-remote");
            // The mod asks who's there once the move is over, as it gives the order.
            bool ordered = false;
            yield return SwSampled(watch, 6f, () =>
            {
                if (!ordered && one.Thing.State() == 0) { ordered = true; SwAsks(what + ", at the order to shut", id, LocalPc()); }
                return false;
            });
            bool tried = moving && watch.Met;
            Info($"[rund] {what}: moving at the second {moving}, {watch.Summary()}, end {watch.Place()}");
            Check($"{what}: tried, the second while it moved, and the leaf met them", tried, $"moving {moving}, met {watch.Met}");
            Check($"{what}: nobody is moved", tried && watch.StepStill <= 0.5f && watch.Raised <= 0.3f && !watch.Knocked,
                tried ? $"{watch.StepStill:F2} m, height {watch.Raised:F2}, knocked {watch.Knocked}" : "not tried");
            Check($"{what}: it doesn't start to shut on them", tried && !watch.ShutOnThem, watch.ShutOnThem ? "it STARTS to shut on them" : tried ? "" : "not tried");
            Check($"{what}: it ends as the second says, shut", tried && !Switches.IsOn(id) && one.Thing.State() == 0 && watch.Gap() <= SwShutGap,
                tried ? $"state {one.Thing.State()}, record {Switches.IsOn(id)}, {watch.Gap():F2} m from shut" : "not tried");
            yield return SwAside(id, one.Middle, -one.Through);
            var got = new Outcome();
            yield return SwSolidIn(id, 2f, got);
            Check($"{what}: solid again, never with somebody in it", tried && watch.WentLoose && watch.Sound && got.Ok, tried ? watch.Loose() : "not tried");
            _swDone = true;
        }

        // Taken into the hand (the toolkit's hold: the aim goes through a loose leaf) after the press, and put down where it
        // was, with somebody in the leaf's path. The new one is told to open as it appears.
        private IEnumerator SwPickedUp(string id, string key, float x, float after)
        {
            string what = "rund buttons, " + id + ", picked up open and put down";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, key, x, -28f), ("sw-remote", TvRemote, x + (x > 0f ? -12f : 12f), -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            var spot = SwPath(id, one);
            yield return StandUp(LocalPc(), spot, spot - one.Through);
            yield return Wait(1f);
            Overlay.RecordPose(id, out var pos, out var rot);
            var watch = new SwWatch(what, id, one.Thing, spot, one.Through, one.Shut);
            var stood = Hips();
            Overlay.Press("sw-remote");
            yield return SwSampled(watch, after);
            float was = watch.Gap();
            yield return Wait(0.05f);
            bool right = watch.Gap() > 0.5f;
            var o = SwLive(id);
            if (o == null || !o.Hold()) { Check($"{what}: tried (it is taken into the hand)", false, "not tried"); yield break; }
            yield return Wait(1f);
            var moved = new Outcome();
            yield return RunaMove(o, pos, rot, Player(0), moved);
            if (!moved.Ok) { Check($"{what}: tried (it is put down again)", false, $"not tried: {moved.Detail}"); yield break; }
            var there = new Outcome();
            yield return Until(() => SwLive(id) != null && SwThing(id) != null, 10f, there);
            if (!there.Ok) { Check($"{what}: tried (it stands again)", false, "not tried"); yield break; }
            // The shut places stay; the transforms are the new object's.
            var fresh = SwPoses(id);
            var shut = one.Shut.Zip(fresh, (old, now) => new SwPoint { Mover = now.Mover, Local = old.Local, Shut = old.Shut }).ToList();
            var thing = SwThing(id);
            watch = new SwWatch(what + ", again", id, thing, spot, one.Through, shut);
            yield return SwSampled(watch, 6f);
            bool tried = right && watch.Met;
            float gone = Vector3.Distance(stood, Hips());
            Info($"[rund] {what}: open when taken {right}, {watch.Summary()}, end {watch.Place()}");
            Check($"{what}: tried, taken while open, and the leaf met them after", tried, $"right {right}, met {watch.Met}");
            Check($"{what}: nobody is moved", tried && gone <= 0.5f && !watch.Knocked,
                tried ? $"{gone:F2} m, knocked {watch.Knocked}" : "not tried");
            yield return SwAside(id, one.Middle, -one.Through);
            var got = new Outcome();
            yield return SwSolidIn(id, 3f, got);
            Check($"{what}: solid again, never with somebody in it", tried && watch.WentLoose && watch.Sound && got.Ok, tried ? watch.Loose() : "not tried");
            _swDone = true;
        }

        // Somebody sits in a car in the open shutter's doorway.
        private IEnumerator SwCarWaits()
        {
            const string what = "rund buttons, sw-shutter, somebody in a car in the doorway";
            const string id = "sw-shutter";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, Garage2, 0f, -28f), ("sw-remote", TvRemote, 20f, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            var got = new Outcome();
            Switches.Set(id, true, true);
            yield return SwUntil(one.Thing, true, 20f, got);
            yield return SwRests(id); yield return Wait(0.5f);

            var item = Item("Hatchback");
            var turn = Quaternion.LookRotation(one.Through);
            ModWorldObject car = null;
            bool answered = false;
            Overlay.Take(item.Key, one.Middle + Vector3.up, turn, (r, made) => (answered, car) = (true, made));
            yield return Until(() => answered && (car == null || car.IsReady || car.IsHeld), 25f, got);
            if (car == null || !car.IsValid) { Check($"{what}: tried (a car is made)", false, "not tried"); yield break; }
            try
            {
                if (!car.IsHeld) car.Hold();
                var box = car.LocalBox;
                var middle = turn * new Vector3(box.center.x, 0f, box.center.z);
                // Not OnGround: it looks from the sky and finds the garage's roof.
                float ground = SwOnFree(id, one.Middle).y;
                var at = new Vector3(one.Middle.x - middle.x, ground - box.min.y + 0.05f, one.Middle.z - middle.z);
                var moved = new Outcome();
                yield return RunaMove(car, at, turn, Player(0), moved);
                if (!moved.Ok) { Check($"{what}: tried (the car is put in the doorway)", false, $"not tried: {moved.Detail}"); yield break; }
                yield return RuncRested(car, 10f);
                var side = Vector3.Cross(Vector3.up, one.Through).normalized;
                yield return StandUp(LocalPc(), SwOnFree(id, car.GameObject.transform.position + side * 2.5f), car.GameObject.transform.position);
                var seat = RuncDriverSeat(car);
                if (seat != null) seat.RequestEnter(LocalPc());
                yield return Until(() => car.IsInUse, 6f, got);
                yield return Wait(1f);
                var watch = new SwWatch(what, id, one.Thing, one.Middle, one.Through, one.Shut);
                float high = car.GameObject.transform.position.y + box.center.y - ground;
                bool tried = car.IsInUse && watch.InWay() && high < 2f;
                float was = watch.Gap();
                var stood = car.GameObject.transform.position;
                Switches.Set(id, false, true);
                yield return SwSampled(watch, 6f);
                float went = Vector3.Distance(stood, car.GameObject.transform.position);
                Check($"{what}: it waits and the car isn't moved", tried && one.Thing.State() == 1 && Mathf.Abs(watch.Gap() - was) < 0.05f && went < 0.3f && !watch.Knocked,
                    tried ? $"state {one.Thing.State()}, {was:F2} then {watch.Gap():F2} m from shut, car moved {went:F2}" : $"not tried: in the car {car.IsInUse}, in the way {watch.InWay()}, its middle {high:F2} m up");
                LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
                yield return Wait(1f);
                yield return SwAside(id, one.Middle, one.Through);
                // It has a record since it was put down: Discard leaves such a thing standing.
                yield return Until(() => !car.IsInUse, 6f, got);
                bool deleted = Overlay.Delete(car);
                yield return Until(() => !car.IsValid, 5f, got);
                if (!deleted || !got.Ok) { Check($"{what}: tried (the car is taken away)", false, $"not tried: deleted {deleted}, still there {car.IsValid}"); yield break; }
                car = null;
                yield return SwUntil(one.Thing, false, 15f, got);
                if (!got.Ok) SwAsks(what + ", the car gone", id, LocalPc());
                Check($"{what}: it shuts once the car has gone", tried && got.Ok, tried ? got.Detail : "not tried");
                _swDone = true;
            }
            finally
            {
                if (car != null && car.IsValid)
                {
                    LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
                    if (!Overlay.Delete(car)) Overlay.Discard(car);
                }
            }
        }

        // A second local player: in the shutter's doorway as it is told to shut, and in the sliding gate's path as it opens.
        private IEnumerator SwSecondPlayer(bool gateToo)
        {
            const string what = "rund buttons, a second player";
            var ready = new Outcome();
            yield return SwYard(new[] { ("sw-shutter", Garage2, 0f, -28f), ("sw-gate", PoshGate2, -24f, -28f), ("sw-remote", TvRemote, -12f, -8f) },
                false, ready, 6f);
            if (!ready.Ok) yield break;
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check($"{what}: tried (they join)", false, "not tried"); yield break; }
            var two = LastJoined;
            yield return Wait(3f);
            Check($"{what}: the lines are made", Overlay.SetLinks("sw-remote", gateToo ? new[] { "sw-shutter", "sw-gate" } : new[] { "sw-shutter" }, Player(0)));
            yield return Wait(2f);
            var shutter = new SwOne();
            yield return SwLearn(what + ", shutter", "sw-shutter", shutter);
            var gate = new SwOne();
            if (gateToo) yield return SwLearn(what + ", gate", "sw-gate", gate);
            if (!shutter.Ok || gateToo && !gate.Ok) yield break;
            var got = new Outcome();

            Switches.Set("sw-shutter", true, true);
            yield return SwUntil(shutter.Thing, true, 20f, got);
            yield return SwRests("sw-shutter"); yield return Wait(0.5f);
            yield return SwAside("sw-shutter", shutter.Middle, -shutter.Through);
            yield return StandUp(two, shutter.Middle, shutter.Middle + shutter.Through);
            yield return Wait(1f);
            var watch = new SwWatch(what + ", in the shutter", "sw-shutter", shutter.Thing, shutter.Middle, shutter.Through, shutter.Shut, two);
            // In its doorway by where the body is, whatever the mod finds there.
            bool between = watch.Between(), asked = watch.InWay(), tried = between || asked;
            float was = watch.Gap();
            SwAsks(what + ", in the shutter, at the order", "sw-shutter", two);
            Switches.Set("sw-shutter", false, true);
            yield return SwSampled(watch, 5f);
            Info($"[rund] {what}, in the shutter: in the doorway {between}, the mod's in the way {asked}, {watch.Summary()}, end {watch.Place()}");
            Check($"{what}, in the shutter: it doesn't start to shut on them", tried && !watch.Started && shutter.Thing.State() == 1,
                watch.Started ? $"it STARTS to shut: in the doorway {between}, the mod's in the way {asked}" : tried ? $"state {shutter.Thing.State()}" : "not tried: not in its doorway");
            Check($"{what}, in the shutter: it waits and they aren't moved", tried && shutter.Thing.State() == 1 && Mathf.Abs(watch.Gap() - was) < 0.05f
                && watch.Moved < 0.5f && !watch.Knocked,
                tried ? $"state {shutter.Thing.State()}, {was:F2} then {watch.Gap():F2} m from shut, moved {watch.Moved:F2}, knocked {watch.Knocked}" : "not tried: not in its doorway");
            yield return StandUp(two, SwOnFree("sw-shutter", shutter.Middle - shutter.Through * 12f), shutter.Middle);
            yield return SwUntil(shutter.Thing, false, 15f, got);
            Check($"{what}, in the shutter: it shuts once they've gone", tried && got.Ok, tried ? got.Detail : "not tried");
            if (!gateToo) { _swDone = true; yield break; }

            var spot = SwPath("sw-gate", gate);
            yield return SwAside("sw-gate", gate.Middle, -gate.Through);
            yield return StandUp(two, spot, spot - gate.Through);
            yield return Wait(1f);
            watch = new SwWatch(what + ", at the gate", "sw-gate", gate.Thing, spot, gate.Through, gate.Shut, two);
            Switches.Set("sw-gate", true, true);
            yield return SwSampled(watch, 5f);
            Check($"{what}, at the gate: tried, the leaf met them", watch.Met, watch.Summary());
            Check($"{what}, at the gate: they aren't moved", watch.Met && watch.StepStill <= 0.5f && watch.Raised <= 0.3f && !watch.Knocked,
                watch.Met ? $"{watch.StepStill:F2} m, height {watch.Raised:F2}, knocked {watch.Knocked}" : "not tried");
            yield return StandUp(two, SwOnFree("sw-gate", gate.Middle - gate.Through * 12f), gate.Middle);
            yield return SwSolidIn("sw-gate", 2f, got);
            Check($"{what}, at the gate: solid again, never with somebody in it", watch.Met && watch.WentLoose && watch.Sound && got.Ok, watch.Loose());
            _swDone = true;
        }
    }
}
