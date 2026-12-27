// Run D, s:buttonsfix3, the one rule's own parts: the Sewer Trapdoor,
// a garage's own button, a gate put down leaning, a button where a leaf comes to rest, and what the player reads about the
// things that don't work with buttons. Each check counts only if the dangerous thing happened.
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
        // The biggest solid box of a thing's leaves, while the mod holds none of them off.
        private static BoxCollider SwLeafBox(string id) =>
            GameFields.Solid(GameFields.Movers(Overlay.KindOf(id), SwLive(id).GameObject))
                .OrderByDescending(c => c.bounds.size.x * c.bounds.size.y * c.bounds.size.z).FirstOrDefault();

        // The lines the player reads; the view draws one a frame after it's said.
        private static string SwFeed() => string.Join(" | ", NotifyFeed(LocalPc()).ToArray());

        private static bool SwHarmless(SwWatch watch) => !watch.Thrown && !watch.Knocked && !watch.SolidOn && watch.SolidStopped <= 0f;

        private static string SwHarm(SwWatch watch) =>
            $"in 0.25 s {watch.StepStill:F2} m standing, back {watch.Back:F2}, sideways {watch.Sideways:F2}, up or down {watch.Raised:F2}, "
            + $"knocked {watch.Knocked}, solid on them {watch.SolidOn}, solid with them in it {watch.SolidStopped:F2} s";

        // The trapdoor comes sunk (on) and rises to shut: it sinks beside somebody, rises through somebody, and waits for
        // somebody on top of it.
        private IEnumerator SwTrapdoor()
        {
            const string what = "rund buttons, sw-trap";
            const string id = "sw-trap";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, SewerTrap, 0f, -28f), ("sw-remote", TvRemote, 20f, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            var thing = SwThing(id);
            var spots = thing == null ? null : SwDoorway(id, out _);
            if (spots == null) { Check($"{what}: tried (it has its scripts and a doorway)", false, "not tried"); yield break; }
            SwDoorway(id, out var through);
            yield return SwAside(id, spots[0], through);
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var got = new Outcome();
            Switches.Set(id, false, true);
            yield return SwUntil(thing, false, 20f, got);
            if (!got.Ok) { Check($"{what}: tried (it shuts)", false, $"not tried: {got.Detail}"); yield break; }
            yield return Wait(3f);
            var shut = SwPoses(id);
            Overlay.RecordPose(id, out var pos, out var rot);
            var big = SwBig(id);
            var middle = pos + rot * big.Centre;
            float thin = Mathf.Min(big.Half.x, big.Half.z);

            // Opens beside somebody 0.5 m in front.
            var spot = SwOnFree(id, middle + through * (thin + 0.5f));
            yield return StandUp(LocalPc(), spot, middle);
            yield return Wait(1f);
            var watch = new SwWatch(what + ", sinking beside somebody", id, thing, spot, through, shut);
            float farthest = 0f;
            Overlay.Press("sw-remote");
            yield return SwSampled(watch, 5f, () => { farthest = Mathf.Max(farthest, watch.Gap()); return false; });
            bool tried = thing.State() == 1 && farthest > 3f;
            Info($"[rund] {what}, sinking beside somebody: leaf went {farthest:F2} m, {watch.Summary()}, end {watch.Place()}");
            Check($"{what}, sinking beside somebody: tried, the leaf went over 3 m", tried, $"state {thing.State()}, {farthest:F2} m");
            Check($"{what}, sinking beside somebody: not thrown", tried && !watch.Thrown && !watch.Knocked, tried ? SwHarm(watch) : "not tried");

            // Rises through somebody: told to shut while they're away, and they step in as it starts.
            yield return SwAside(id, middle, through);
            yield return Wait(2f);
            spot = SwOnFree(id, middle);
            watch = new SwWatch(what + ", rising through somebody", id, thing, spot, through, shut);
            float full = watch.Gap();
            Switches.Set(id, false, true);
            yield return Until(() => watch.Gap() < full - 0.05f, 10f, got);
            if (!got.Ok) Check($"{what}, rising through somebody: tried (it starts)", false, $"not tried: {watch.Gap():F2} of {full:F2} m");
            else
            {
                var chr = LocalPc().GetPlayerCharacter();
                chr.GetRagdollController().Wakeup(true);
                chr.SetPlayerPositionAndRotation(spot + Vector3.up * 0.15f, Quaternion.identity, true);
                yield return Wait(0.05f);
                watch = new SwWatch(what + ", rising through somebody", id, thing, spot, through, shut);
                yield return SwSampled(watch, 5f);
                tried = watch.Met;
                Info($"[rund] {what}, rising through somebody: {watch.Summary()}, end {watch.Place()}");
                Check($"{what}, rising through somebody: tried, the leaf met them", tried, watch.Summary());
                Check($"{what}, rising through somebody: not thrown, never solid on them", tried && SwHarmless(watch), tried ? SwHarm(watch) : "not tried");
                yield return SwAside(id, middle, through);
                yield return SwSolidIn(id, 1.5f, got);
                Check($"{what}, rising through somebody: solid within 1.5 s of their leaving", tried && got.Ok, tried ? $"{SwGhosts(id)} colliders off" : "not tried");
            }

            // Somebody on top of it while it's sunk, told to shut.
            yield return SwAside(id, middle, through);
            Switches.Set(id, true, true);
            yield return SwUntil(thing, true, 20f, got);
            yield return SwRests(id); yield return Wait(0.5f);
            var leaf = SwLeafBox(id);
            if (leaf == null) { Check($"{what}, somebody on it: tried (a solid leaf)", false, "not tried"); yield break; }
            var centre = leaf.bounds.center;
            spot = new Vector3(centre.x, Mathf.Max(leaf.bounds.max.y, OnGround(centre).y), centre.z);
            yield return StandUp(LocalPc(), spot, spot + through);
            yield return Wait(1f);
            bool onTop = GameFields.OnTop(GameFields.Solid(GameFields.Movers(Overlay.KindOf(id), SwLive(id).GameObject)));
            watch = new SwWatch(what + ", somebody on it", id, thing, spot, through, shut);
            float was = watch.Gap();
            Switches.Set(id, false, true);
            yield return SwSampled(watch, 5f);
            Check($"{what}, somebody on it: it waits and nobody drops", onTop && thing.State() == 1 && Mathf.Abs(watch.Gap() - was) < 0.05f
                && watch.Dropped < 0.5f && !watch.Knocked,
                onTop ? $"state {thing.State()}, {was:F2} then {watch.Gap():F2} m from shut, dropped {watch.Dropped:F2}, knocked {watch.Knocked}"
                    : $"not tried: not on top at {spot:F1}");
            yield return SwAside(id, middle, through);
            yield return SwUntil(thing, false, 15f, got);
            Check($"{what}, somebody on it: it shuts once they've gone", onTop && got.Ok, onTop ? got.Detail : "not tried");
            _swDone = true;
        }

        // A garage's own button shuts it on somebody in the doorway: nothing of ours holds that back.
        private IEnumerator SwOwnButton()
        {
            const string what = "rund buttons, sw-shutter, its own button";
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
            yield return StandUp(LocalPc(), one.Middle, one.Middle + one.Through);
            yield return Wait(1f);
            var script = Scripts(SwLive(id).GameObject, "ShutterDoor").FirstOrDefault();
            var watch = new SwWatch(what, id, one.Thing, one.Middle, one.Through, one.Shut);
            bool pressed = got.Ok && script != null && Call(script, "ServerSetShutterOpen", false);
            yield return SwSampled(watch, 8f);
            bool tried = pressed && one.Thing.State() == 0 && watch.Met;
            Info($"[rund] {what}: {watch.Summary()}, end {watch.Place()}");
            Check($"{what}: tried, it shut without us and the leaf met them", tried, $"called {pressed}, state {one.Thing.State()}, met {watch.Met}");
            Check($"{what}: not thrown, never solid on them", tried && SwHarmless(watch), tried ? SwHarm(watch) : "not tried");
            yield return SwAside(id, one.Middle, one.Through);
            yield return SwSolidIn(id, 3f, got);
            Check($"{what}: solid again once they've gone", tried && got.Ok, tried ? $"{SwGhosts(id)} colliders off" : "not tried");
            _swDone = true;
        }

        // A connected door put down leaning, still switchable, with somebody on its top edge, which is far off its middle: it
        // waits for them.
        private IEnumerator SwTopEdge(string what, string id, Vector3 pos, Quaternion rot)
        {
            var o = SwLive(id);
            yield return SwAside(id, pos, Vector3.back);
            if (o == null || !o.Hold()) { Check($"{what}: tried (it is taken into the hand)", false, "not tried"); yield break; }
            yield return Wait(1f);
            var got = new Outcome();
            yield return RunaMove(o, pos + Vector3.up * 0.5f, Quaternion.AngleAxis(12f, Vector3.right) * rot, Player(0), got);
            if (!got.Ok) { Check($"{what}: tried (it is put down)", false, $"not tried: {got.Detail}"); yield break; }
            yield return Until(() => SwLive(id) != null && SwThing(id) != null, 10f, got);
            yield return Wait(6f);
            var thing = SwLive(id) == null ? null : SwThing(id);
            var leaf = thing == null ? null : SwLeafBox(id);
            if (leaf == null) { Check($"{what}: tried (a solid leaf)", false, "not tried"); yield break; }
            var t = leaf.transform;
            var centre = t.TransformPoint(leaf.center);
            var half = Vector3.Scale(leaf.size, t.lossyScale) * 0.5f;
            var edge = new[] { t.right * Mathf.Abs(half.x), t.up * Mathf.Abs(half.y), t.forward * Mathf.Abs(half.z) }.OrderByDescending(v => Mathf.Abs(v.y)).First();
            var top = centre + (edge.y < 0f ? -edge : edge);
            float off = Flat2D(top - centre).magnitude;
            // How high the hips are over what somebody stands on.
            var ground = OnGround(pos + Vector3.back * 14f);
            yield return StandUp(LocalPc(), ground, pos);
            float tall = Hips().y - ground.y;
            bool Up() => Mathf.Abs(Hips().y - top.y - tall) < 0.4f && Flat2D(Hips() - top).magnitude < 0.8f;
            yield return StandUp(LocalPc(), top, top + Vector3.forward);
            yield return Wait(1f);
            bool standing = off >= 0.5f && SwGhosts(id) == 0 && Up();
            var watch = new SwWatch(what, id, thing, top, Vector3.forward, SwPoses(id));
            float was = watch.Gap();
            int state = thing.State();
            bool moved = false, slid = false;
            if (standing)
            {
                Overlay.Press("sw-remote");
                yield return SwSampled(watch, 3f, () =>
                {
                    moved = SwGhosts(id) > 0 || Mathf.Abs(watch.Gap() - was) > 0.05f;
                    slid = !moved && !Up();
                    return moved || slid;
                });
            }
            bool tried = standing && !slid;
            Info($"[rund] {what}: top edge {off:F2} m off the middle, standing {standing}, slid off {slid}, leaf loose or moving {moved}, hips {Hips():F1}, top {top:F1}");
            Check($"{what}: tried, somebody stayed on the edge", tried, $"not tried if not: {off:F2} m off, standing {standing}, slid {slid}");
            Check($"{what}: it waits and stays solid", tried && !moved, tried ? $"{SwGhosts(id)} colliders off, {was:F2} then {watch.Gap():F2} m" : "not tried");
            yield return SwAside(id, pos, Vector3.back);
            yield return Until(() => thing.State() != state, 15f, got);
            Check($"{what}: it moves once they've gone", tried && got.Ok, tried ? $"state {state} then {thing.State()}" : "not tried");
            // Back as it was, for what comes after.
            Switches.Set(id, false, true);
            yield return Until(() => thing.State() == 0 && SwGhosts(id) == 0, 20f, got);
        }

        // A connected Posh Gate 2, put down leaning a little, then 40 degrees: then the line stays and does nothing.
        private IEnumerator SwLeaning()
        {
            const string what = "rund buttons, sw-gate, put down leaning";
            const string id = "sw-gate";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, PoshGate2, -24f, -28f), ("sw-remote", TvRemote, -24f, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            int Triggers() => Scripts(SwLive(id).GameObject, "ColliderTriggerEvent").SelectMany(c => c.GetComponents<Collider>()).Count(x => x.isTrigger);
            int sensors = Triggers();
            Check($"{what}: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            if (SwLive(id) == null || !Overlay.RecordPose(id, out var pos, out var rot)) { Check($"{what}: tried (it stands)", false, "not tried"); yield break; }
            yield return SwTopEdge("rund buttons, sw-gate, somebody on its top edge, leaning 12 degrees", id, pos, rot);
            var o = SwLive(id);
            if (o == null) { Check($"{what}: tried (it still stands)", false, "not tried"); yield break; }
            int before = o.GameObject.GetInstanceID();
            yield return SwAside(id, pos, Vector3.back);
            if (!o.Hold()) { Check($"{what}: tried (it is taken into the hand)", false, "not tried"); yield break; }
            yield return Wait(1f);
            var moved = new Outcome();
            yield return RunaMove(o, pos + Vector3.up * 0.5f, Quaternion.AngleAxis(40f, Vector3.right) * rot, Player(0), moved);
            if (!moved.Ok) { Check($"{what}: tried (it is put down leaning)", false, $"not tried: {moved.Detail}"); yield break; }
            var feed = new Outcome();
            yield return Until(() => SwFeed().Contains("This door lies too flat to use with a button."), 2f, feed);
            string told = SwFeed();
            yield return Until(() => SwLive(id) != null && SwThing(id) != null, 10f, moved);
            yield return Wait(2f);
            var thing = SwLive(id) == null ? null : SwThing(id);
            var links = Overlay.Links("sw-remote");
            bool tried = thing != null && SwLive(id).GameObject.GetInstanceID() != before && links != null && links.Contains(id);
            Check($"{what}: tried, a new object and the line still to it", tried, $"links {(links == null ? "none" : string.Join(" ", links))}");
            if (!tried) yield break;
            string why = Overlay.WhyNotSwitched(id);
            Check($"{what}: it says why", why == "This door lies too flat to use with a button.", why ?? "nothing");
            Check($"{what}: the player reads why, the line being there already", told.Contains("This door lies too flat to use with a button."), $"'{told}'");
            int state = thing.State();
            Overlay.Press("sw-remote");
            yield return Wait(5f);
            Check($"{what}: a press does nothing", thing.State() == state, $"state {state} then {thing.State()}");
            SwSolidCheck($"{what}: every collider is on", id);
            Check($"{what}: every sensor is on", sensors > 0 && SwSensorsOn(id) == sensors, $"{SwSensorsOn(id)} of {sensors}");
            _swDone = true;
        }

        // A Large TV Remote where the Posh Gate's open leaf comes to rest: a leaf that goes loose over it mustn't leave it
        // pressed for good.
        private IEnumerator SwUnderLeaf()
        {
            const string what = "rund buttons, a button under the Posh Gate's leaf";
            const string id = "sw-swing", under = "sw-under";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, PoshGate, -15f, -28f), ("sw-remote", TvRemote, -15f, -8f), (under, TvRemote, 8f, -12f) }, true, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}: the lines are made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)) && Overlay.SetLinks(under, new[] { "sw-lamp" }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            var got = new Outcome();
            // Where the leaf rests when open.
            Switches.Set(id, true, true);
            yield return SwUntil(one.Thing, true, 20f, got);
            yield return SwRests(id); yield return Wait(0.5f);
            Overlay.RecordPose(id, out var pos, out var rot);
            var (rest, _) = SwBoxNow(SwBig(id), GameFields.Movers(one.Kind, SwLive(id).GameObject), pos, rot);
            var watch = new SwWatch(what, id, one.Thing, one.Middle, one.Through, one.Shut);
            Switches.Set(id, false, true);
            yield return SwShutAndStill(id, one.Thing, watch, got);
            var box = GameFields.Trigger(TvRemote);
            var remote = SwLive(under);
            if (!got.Ok || box == null || remote == null) { Check($"{what}: tried (the gate shut and the button there)", false, "not tried"); yield break; }
            // Walked along the shut gate, not through it.
            var along = Vector3.Cross(Vector3.up, one.Through).normalized;
            var turn = Quaternion.LookRotation(-along);
            var at = rest - turn * box[0].Centre;
            at.y = OnGround(rest).y;
            var moved = new Outcome();
            if (!remote.Hold()) { Check($"{what}: tried (the button is taken up)", false, "not tried"); yield break; }
            yield return Wait(1f);
            yield return RunaMove(remote, at, turn, Player(0), moved);
            if (!moved.Ok) { Check($"{what}: tried (the button is put there)", false, $"not tried: {moved.Detail}"); yield break; }
            yield return Wait(7f);

            Overlay.Press("sw-remote");
            yield return SwUntil(one.Thing, true, 20f, got);
            yield return SwRests(id); yield return Wait(0.5f);
            bool known = Overlay.RecordPose(under, out var upos, out var urot);
            int off = SwGhosts(id), who = known ? GameFields.Who(box, upos, urot) : 0;
            bool lay = known && off == 0 && who == -1;
            Switches.Set(id, false, true);
            yield return SwShutAndStill(id, one.Thing, watch, got);
            yield return Wait(2f);
            int before = Presses(under);
            var did = new Outcome();
            yield return SwPress(under, did);
            yield return Wait(2f);
            Info($"[rund] {what}: the leaf lay in its box {lay} ({off} colliders off, who {who}, the leaf rests at {rest:F2}, the button at {upos:F2}), walked {did.Ok} {did.Detail}, {Presses(under) - before} presses");
            Check($"{what}: tried, the leaf was in its trigger box", lay && got.Ok && did.Ok, $"lay {lay}, shut again {got.Ok}, walked {did.Ok} {did.Detail}");
            Check($"{what}: a step on it presses", lay && got.Ok && did.Ok && Presses(under) - before == 1,
                lay && got.Ok && did.Ok ? $"{Presses(under) - before} presses" : "not tried");
            _swDone = true;
        }

        // The Jelly Bridge put down by hand beside a free button, a free button put down beside the Power Station Shutter and
        // one beside the Mountain Base Doors (which stand there already: they're too big to put down): the player reads why.
        private IEnumerator SwWhyNot()
        {
            var p = Player(0);
            foreach (var (id, key, say) in new[] { ("the Jelly Bridge", SwitchKinds.Bridge, "The Jelly Bridge doesn't work with buttons yet."),
                ("the Power Station Shutter", SwitchKinds.PowerShutter, "The Power Station Shutter doesn't work with buttons yet."),
                ("the Mountain Base Doors", SwitchKinds.MountainBase, "The Mountain Base Doors don't work with buttons yet.") })
            {
                string what = "rund buttons, " + id + ", put down by a button";
                var ok = new Outcome();
                yield return SwHome(ok);
                if (!ok.Ok) yield break;
                // A new file each time: a button takes a thing only while it was never connected.
                bool planted = key == SwitchKinds.MountainBase;
                bool second = planted || key == SwitchKinds.PowerShutter;   // the button comes after the thing
                var records = new List<(string, string, float, float)> { ("sw-free", TvRemote, second ? -24f : 0f, second ? -8f : -12f) };
                if (planted) records.Add(("sw-base", key, 0f, -28f));
                yield return SwYard(records, false, ok, 6f);
                if (!ok.Ok) yield break;
                yield return RunaField(ok);
                if (!ok.Ok) yield break;
                string made = "sw-base", told;
                if (!planted)
                {
                    var item = RunaItems().FirstOrDefault(i => i.Key == key);
                    Check($"{what}: tried (the Build menu has it)", item != null, "not tried");
                    if (item == null) continue;
                    bool again = BuildMode.NoAgain;
                    BuildMode.NoAgain = true;
                    var had = RunaIds();
                    try
                    {
                        yield return RunaPick(p, item);
                        if (BuildMode.HeldBy(p) == null) { Check($"{what}: tried (it is carried)", false, $"not tried: {RundWhy(p)}"); continue; }
                        yield return PutNew(p, OnGround(_field + new Vector3(0f, 0f, -7f)));
                        yield return Wait(1f);
                    }
                    finally { BuildMode.NoAgain = again; }
                    var added = RunaIds().Where(i => !had.Contains(i)).ToList();
                    if (added.Count != 1)
                    {
                        Check($"{what}: tried (it is put down)", false, $"not tried: {added.Count} new, '{NotifyText(LocalPc(), "Upper center")}'");
                        if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                        continue;
                    }
                    made = added[0];
                }
                var shown = new Outcome();
                if (!second) yield return Until(() => SwFeed().Contains(say), 2f, shown);
                told = SwFeed();
                if (second)
                {
                    yield return Until(() => SwLive(made) != null && SwLive("sw-free") != null, 15f, shown);
                    var button = SwLive("sw-free");
                    var thing = SwLive(made);
                    if (thing == null || told.Contains(say) || button == null || !button.Hold()) { Check($"{what}: tried (the button comes second)", false, $"not tried: '{told}'"); continue; }
                    // Just off the thing's near side.
                    var to = _field + new Vector3(0f, 0f, -12f);
                    if (planted)
                    {
                        var bounds = Box(thing.GameObject);
                        to = new Vector3(bounds.center.x, 0f, bounds.max.z + 3f);
                    }
                    yield return Wait(1f);
                    var moved = new Outcome();
                    yield return RunaMove(button, OnGround(to), Quaternion.identity, p, moved);
                    if (!moved.Ok) { Check($"{what}: tried (the button is put there)", false, $"not tried: {moved.Detail}"); continue; }
                    yield return Until(() => SwFeed().Contains(say), 2f, shown);
                    told = SwFeed();
                }
                Check($"{what}: the player reads why", told.Contains(say), $"'{told}'");
                Check($"{what}: it is what the mod says of it", Overlay.WhyNotSwitched(made) == say, Overlay.WhyNotSwitched(made) ?? "nothing");
                Overlay.SetLinks("sw-free", new[] { made }, p);
                var links = Overlay.Links("sw-free");
                Check($"{what}: no line takes it", !Switches.Can(made) && (links == null || !links.Contains(made)),
                    $"can {Switches.Can(made)}, links {(links == null ? "none" : string.Join(" ", links))}");
            }
            _swDone = true;
        }
    }
}
