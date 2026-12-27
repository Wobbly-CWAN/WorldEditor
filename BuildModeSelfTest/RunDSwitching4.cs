// Run D, s:buttonsfix: nothing shuts on anyone. The watch on a
// door and where the body is, the runs into a door that shuts, the sweep of a turning leaf, and a door that opens onto
// somebody. s:buttons and s:buttonsfix2 (RunDSwitching5, with what opens onto somebody) use the same.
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
        private const string IronDoors = "3a63f5e3cc9e9374d8be42dcaff52c45";

        // How far the leaves are from shut before a door counts as shut, or a body as moved by them.
        private const float SwShutGap = 0.05f;

        /// <summary>A point of a leaf, held by its own transform: where it is now and where it was shut. Not by the
        /// collider, which is off while the leaf moves.</summary>
        private struct SwPoint
        {
            internal Transform Mover;
            internal Vector3 Local, Shut;
        }

        // One door and the body, looked at every frame: Sample().
        private sealed class SwWatch
        {
            private readonly string what, id;
            private readonly GameThing thing;
            private readonly Vector3 spot, through, across;
            private readonly PlayerController pc;   // whose body it is
            private readonly List<SwPoint> shut;

            private float t0, lastAt, lastGap, nearedAt, runFrom, along, side, height, mostAlong, walkedAt, freeFrom, caughtFor, startHeight;
            private int state;
            private bool shutting, moving, moved, wasLoose;
            private Vector3 from;
            private Vector3[] last;
            private readonly Queue<(float At, Vector3 Body, bool Walking)> recent = new Queue<(float, Vector3, bool)>();
            private readonly Dictionary<Collider, Vector3> solid = new Dictionary<Collider, Vector3>();

            /// <summary>Set while the stick is held.</summary>
            internal bool Walking;

            /// <summary>Whether a body was in the doorway or the swing, the leaves ever started or finished shutting.</summary>
            internal bool WasInWay, Started, Ended, Crossed, CrossedInTime, Knocked, ShutIn;

            /// <summary>A leaf passed through the body; a leaf turned solid with somebody in it; somebody stayed in a leaf's
            /// plane for over half a second after it stopped.</summary>
            internal bool Met, SolidOn, Caught;
            /// <summary>It started to shut with somebody in its doorway, or with the mod's own "in the way".</summary>
            internal bool ShutOnThem;

            /// <summary>A leaf was not solid at some point.</summary>
            internal bool WentLoose;

            /// <summary>Where the body was furthest back against <c>through</c>.</summary>
            internal Vector3 Farthest;

            /// <summary>Seconds a leaf moved while solid, opening or unable to turn back: with anybody near, and at all.
            /// Seconds it stood with the body in it after it had moved, and of those with it solid.</summary>
            internal float SolidMoving, SolidAny, StoppedIn, SolidStopped;

            /// <summary>The longest time in one go that the leaves came nearer to shut on a body; the furthest the body went
            /// within a quarter of a second, with the stick held and released; how far back, from where it was at the order,
            /// down, and up or down; the longest a leaf stayed loose with nothing to wait for.</summary>
            internal float Pressed, StepWalked, StepStill, Back, Moved, Dropped, Raised, LooseFree;

            /// <summary>Colliders of the thing that were on and moved while its leaves were loose.</summary>
            internal readonly HashSet<string> Missed = new HashSet<string>();

            /// <summary>Furthest to the side of where it was at the order.</summary>
            internal float Sideways;
            private float sideFrom, movedAt, openedAt, longest;

            /// <summary>Further than the stick takes anybody (a run is up to 1.8 m in 0.25 s), or any way but the stick's (runs
            /// that nothing hit went back 0.28 m at most and 0.3 sideways).</summary>
            internal bool Thrown => StepWalked > 2.2f || StepStill > 0.5f || Raised > 0.5f || Back > 0.5f || Sideways > 0.6f;

            internal SwWatch(string what, string id, GameThing thing, Vector3 spot, Vector3 through, List<SwPoint> shut, PlayerController pc = null)
            {
                this.pc = pc ?? LocalPc();
                (this.what, this.id, this.thing, this.spot, this.through, this.shut) = (what, id, thing, spot, through, shut);
                across = Vector3.Cross(Vector3.up, through).normalized;
                Begin();
            }

            /// <summary>Called right before the order.</summary>
            internal void Begin()
            {
                t0 = lastAt = Time.time;
                (WasInWay, Started, Ended, Crossed, CrossedInTime, Knocked, ShutIn, shutting) = (false, false, false, false, false, false, false, false);
                (Met, SolidOn, Caught, Walking, moving, moved, wasLoose) = (false, false, false, false, false, false, false);
                ShutOnThem = false;
                (WentLoose, SolidMoving, SolidAny, StoppedIn, SolidStopped) = (false, 0f, 0f, 0f, 0f);
                (Pressed, StepWalked, StepStill, Back, Moved, Dropped, Raised, LooseFree) = (0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                (nearedAt, runFrom, walkedAt, freeFrom, caughtFor) = (-1f, -1f, -100f, -1f, 0f);
                longest = 0f;
                recent.Clear();
                Missed.Clear();
                solid.Clear();
                from = Body();
                startHeight = from.y;
                (along, side, height) = Where();
                mostAlong = along;
                (sideFrom, Sideways, movedAt, openedAt) = (side, 0f, -1f, -1f);
                Farthest = from;
                state = thing.State();
                lastGap = Gap();
                last = Points();
            }

            private (float, float, float) Where()
            {
                var off = Body() - spot;
                return (Vector3.Dot(Flat2D(off), through), Vector3.Dot(Flat2D(off), across), off.y);
            }

            internal string Place() => $"t {Time.time - t0:F2} s, body {Body():F2} (along {along:F2}, side {side:F2}, up {height:F2})";

            private Vector3 Body() => pc.GetPlayerTransform().position;

            private Vector3[] Points()
            {
                if (shut == null) return new Vector3[0];
                var found = new Vector3[shut.Count];
                for (int i = 0; i < shut.Count; i++)
                    found[i] = shut[i].Mover == null ? shut[i].Shut : shut[i].Mover.TransformPoint(shut[i].Local);
                return found;
            }

            /// <summary>The furthest a point of a leaf is from where it was shut.</summary>
            internal float Gap()
            {
                var now = Points();
                float most = 0f;
                for (int i = 0; i < now.Length; i++) most = Mathf.Max(most, Vector3.Distance(now[i], shut[i].Shut));
                return most;
            }

            internal bool InWay()
            {
                var kind = Overlay.KindOf(id);
                var o = SwLive(id);
                return o != null && Overlay.RecordPose(id, out var pos, out var rot)
                    && GameFields.InTheWay(GameFields.Doorway(kind.Key), GameFields.Moving(kind, o.GameObject), pos, rot);
            }

            /// <summary>The body is in the shut door's place, by the boxes alone: nothing of the mod's is asked who's there.</summary>
            internal bool Between() => Overlay.RecordPose(id, out var pos, out var rot)
                && SwInPlane(GameFields.Doorway(Overlay.KindOf(id).Key), new Transform[0], pos, rot, Body());

            private bool InDoorway() =>
                Overlay.RecordPose(id, out var pos, out var rot) && GameFields.Who(GameFields.Doorway(Overlay.KindOf(id).Key), pos, rot) == 1;

            internal void Sample()
            {
                float now = Time.time, dt = now - lastAt;
                lastAt = now;
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                (along, side, height) = Where();
                if (along < Vector3.Dot(Flat2D(Farthest - spot), through)) Farthest = Body();
                bool inWay = InWay();
                WasInWay |= inWay;
                int is_ = thing.State();
                if (is_ != state) Log($"says {state} -> {is_}, in the way {inWay}");
                state = is_;

                float gap = Gap();
                bool grows = gap > lastGap + 0.005f, opening = gap > lastGap + 0.002f;
                if (gap < lastGap - 0.005f)
                {
                    nearedAt = now;
                    if (!shutting && gap > SwShutGap) { ShutOnThem |= inWay || Between(); shutting = Started = true; Log($"STARTS shutting, leaves {gap:F2} m from shut, in the way {inWay}"); }
                }
                if (shutting && gap <= SwShutGap)
                {
                    (shutting, Ended) = (false, true);
                    Log($"ENDS shutting, shut, in the way {inWay}");
                    if (InDoorway()) ShutIn = true;
                }
                else if (shutting && grows) { shutting = false; Log($"turns back, {gap:F2} m from shut, in the way {inWay}"); }
                lastGap = gap;

                // Counted up to the last time the leaves came nearer; they move at the physics rate, so a frame or two
                // without a step is the same go.
                if (grows || !inWay || nearedAt < 0f || now - nearedAt >= 0.1f) runFrom = -1f;
                else if (runFrom < 0f) runFrom = now;
                if (runFrom >= 0f) Pressed = Mathf.Max(Pressed, nearedAt - runFrom);

                Leaves(now, dt, opening);

                if (Walking) walkedAt = now;
                // The character runs on for a while after the stick.
                recent.Enqueue((now, Body(), now - walkedAt < 1.5f));
                while (recent.Peek().At < now - 0.25f) recent.Dequeue();
                float step = Vector3.Distance(recent.Peek().Body, Body());
                if (recent.Any(r => r.Walking)) StepWalked = Mathf.Max(StepWalked, step);
                else StepStill = Mathf.Max(StepStill, step);

                mostAlong = Mathf.Max(mostAlong, along);
                Back = Mathf.Max(Back, mostAlong - along);
                Sideways = Mathf.Max(Sideways, Mathf.Abs(side - sideFrom));
                Moved = Mathf.Max(Moved, Vector3.Distance(from, Body()));
                Dropped = Mathf.Max(Dropped, from.y - Body().y);
                Raised = Mathf.Max(Raised, Mathf.Abs(Body().y - startHeight));
                Knocked |= pc.GetPlayerCharacter().GetRagdollController().IsKnockedout();

                if (!Crossed && along >= 0f)
                {
                    Crossed = true;
                    CrossedInTime = !Ended && (shut == null || gap > SwShutGap);
                    Log($"the body crosses the doorway, leaves {gap:F2} m from shut");
                }
            }

            // Whether the leaves move, are loose, pass through somebody or turn solid on them.
            private void Leaves(float now, float dt, bool opening)
            {
                var points = Points();
                bool moves = false;
                for (int i = 0; i < points.Length && i < last.Length; i++) moves |= Vector3.Distance(points[i], last[i]) > 0.002f;
                last = points;
                // Leaves move at the physics rate: a frame without a step isn't a stop.
                if (moves) movedAt = now;
                if (opening) openedAt = now;
                (moves, opening) = (movedAt >= 0f && now - movedAt < 0.05f, openedAt >= 0f && now - openedAt < 0.05f);
                if (moves != moving) Log($"a leaf {(moves ? "STARTS" : "STOPS")} moving");
                moving = moves;
                moved |= moves;

                var o = SwLive(id);
                var kind = Overlay.KindOf(id);
                if (o == null || kind == null || !GameFields.IsDoor(kind) || !Overlay.RecordPose(id, out var pos, out var rot)) return;
                var boxes = GameFields.Doorway(kind.Key);
                if (boxes == null) return;
                var movers = GameFields.Movers(kind, o.GameObject);
                bool loose = SwGhosts(id) > 0, inside = SwAtLeaf(movers, 0f), near = SwAtLeaf(movers, 0.15f);
                // The player's trunk, not any loose thing or a hand.
                bool trunk = SwTrunk(boxes, movers, pos, rot, Body());
                WentLoose |= loose;
                if (moves && trunk) Met = true;
                // Every door, both ways: a leaf that moves isn't solid.
                if (moves && !loose)
                {
                    SolidAny += dt;
                    if (near) SolidMoving += dt;
                }
                if (moved && !moves)
                {
                    if (trunk) StoppedIn += dt;
                    if (inside && !loose) SolidStopped += dt;
                }
                if (wasLoose && !loose && inside) { SolidOn = true; Log("a leaf turns solid with somebody in it"); }
                wasLoose = loose;
                // Not before it has moved: a leaf is loose from the order, which may be a while before it starts.
                if (moved && loose && !moves && !near)
                {
                    if (freeFrom < 0f) freeFrom = now;
                    LooseFree = Mathf.Max(LooseFree, now - freeFrom);
                }
                else freeFrom = -1f;

                foreach (var c in o.GameObject.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger) continue;
                    var box = c as BoxCollider;
                    var at = c.transform.TransformPoint(box == null ? Vector3.zero : box.center);
                    if (loose && c.enabled && solid.TryGetValue(c, out var was) && Vector3.Distance(was, at) > 0.01f) Missed.Add(c.name);
                    solid[c] = at;
                }

                caughtFor = moved && !moves && SwInPlane(boxes, movers, pos, rot, Body()) ? caughtFor + dt : 0f;
                Caught |= caughtFor > 0.5f;
            }

            private void Log(string text) => Info($"[rund] {what}: {text}; {Place()}");

            internal string Summary() =>
                $"in the way {WasInWay}, met {Met}, shutting started {Started} ended {Ended}, pressed {Pressed:F2} s, "
                + $"in 0.25 s {StepWalked:F2} m walking and {StepStill:F2} standing, back {Back:F2}, moved {Moved:F2}, dropped {Dropped:F2}, "
                + $"knocked {Knocked}, shut in {ShutIn}, stayed in the leaf's plane {Caught}, {Loose()}, longest frame {longest:F2} s";

            /// <summary>Loose no longer than a second once free, never solid on somebody, and no collider the mod missed.</summary>
            internal bool Sound => LooseFree <= 1f && !SolidOn && Missed.Count == 0 && SolidMoving <= 0.1f;

            internal string Loose() => $"loose with nothing there {LooseFree:F2} s, solid on somebody {SolidOn}, solid and moving near somebody {SolidMoving:F2} s, missed {Missed.Count} {string.Join(" ", Missed.ToArray())}";
        }

        // How many of a door's colliders the mod has switched off.
        private static int SwGhosts(string id)
        {
            var entries = (IDictionary)typeof(Overlay).Assembly.GetType("MapOverlay.Linked").GetField("Entries",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var entry = entries[id];
            return entry == null ? 0 : ((ICollection)entry.GetType().GetField("Ghost", Inner).GetValue(entry)).Count;
        }

        // Until its leaves are solid again: they stand and nobody touches them, however slow the game runs.
        private static IEnumerator SwRests(string id, Outcome result = null) => Until(() => SwGhosts(id) == 0, 30f, result);

        // Within that many seconds of the game's time.
        private static IEnumerator SwSolidIn(string id, float seconds, Outcome result)
        {
            float t0 = Time.time;
            yield return Until(() => SwGhosts(id) == 0 || Time.time - t0 > seconds, seconds * 6f, result);
            result.Ok = SwGhosts(id) == 0;
        }

        // A box of a doorway where its part is now.
        private static (Vector3 Centre, Quaternion Turn) SwBoxNow(GameFields.Leaf box, Transform[] movers, Vector3 pos, Quaternion rot)
        {
            var part = box.Part < movers.Length ? movers[box.Part] : null;
            if (part == null) return (pos + rot * box.Centre, rot * box.Turn);
            var turned = part.rotation * Quaternion.Inverse(box.Shut);
            return (part.position + turned * (box.Centre - box.Hinge), turned * box.Turn);
        }

        // A loose body in a leaf's box as it is now, off or on (a shutter shrinks), made thicker by that much.
        private static bool SwAtLeaf(Transform[] movers, float skin)
        {
            foreach (var mover in movers)
            {
                if (mover == null) continue;
                foreach (var box in mover.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (box.isTrigger) continue;
                    var t = box.transform;
                    var size = Vector3.Scale(box.size, t.lossyScale);
                    var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.5f + new Vector3(skin, skin, skin);
                    foreach (var found in Physics.OverlapBox(t.TransformPoint(box.center), half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
                        if (found != null && found.attachedRigidbody != null && !found.attachedRigidbody.isKinematic) return true;
                }
            }
            return false;
        }

        // The body's middle or chest in a leaf, give or take 0.15 m.
        private static bool SwTrunk(GameFields.Leaf[] boxes, Transform[] movers, Vector3 pos, Quaternion rot, Vector3 body)
        {
            foreach (var box in boxes)
            {
                var (centre, turn) = SwBoxNow(box, movers, pos, rot);
                foreach (var point in new[] { body, body + Vector3.up * 0.35f })
                {
                    var at = Quaternion.Inverse(turn) * (point - centre);
                    if (Mathf.Abs(at.x) <= box.Half.x + 0.15f && Mathf.Abs(at.y) <= box.Half.y + 0.15f && Mathf.Abs(at.z) <= box.Half.z + 0.15f) return true;
                }
            }
            return false;
        }

        // The body within half a leaf and 0.25 m of its plane, beside the leaf itself.
        private static bool SwInPlane(GameFields.Leaf[] boxes, Transform[] movers, Vector3 pos, Quaternion rot, Vector3 body)
        {
            foreach (var box in boxes)
            {
                var (centre, turn) = SwBoxNow(box, movers, pos, rot);
                var at = Quaternion.Inverse(turn) * (body - centre);
                var h = box.Half;
                int thin = h.x <= h.y && h.x <= h.z ? 0 : h.z <= h.y ? 2 : 1;
                bool near = true;
                for (int i = 0; i < 3; i++) near &= Mathf.Abs(at[i]) <= h[i] + (i == thin ? 0.25f : 0.1f);
                if (near) return true;
            }
            return false;
        }

        // Points of a thing's leaves as they stand now; taken while it's shut.
        private static List<SwPoint> SwPoses(string id)
        {
            var found = new List<SwPoint>();
            foreach (var mover in GameFields.Movers(Overlay.KindOf(id), SwLive(id).GameObject))
            {
                if (mover == null) continue;
                foreach (var box in mover.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (box.isTrigger) continue;
                    var at = box.transform.TransformPoint(box.center);
                    found.Add(new SwPoint { Mover = mover, Local = mover.InverseTransformPoint(at), Shut = at });
                }
            }
            return found;
        }

        private static IEnumerator SwSampled(SwWatch watch, float seconds, Func<bool> until = null)
        {
            float t0 = Time.time, real = Time.realtimeSinceStartup;
            while (Time.time - t0 < seconds && Time.realtimeSinceStartup - real < seconds * 6f)
            {
                watch.Sample();
                if (until != null && until()) yield break;
                yield return null;
            }
        }

        // Where each moving leaf is halfway between shut and where it is now: the middle of its sweep.
        private static List<(int Part, Vector3 Spot)> SwSwept(string id)
        {
            var kind = Overlay.KindOf(id);
            var boxes = GameFields.Doorway(kind.Key);
            var live = GameFields.Moving(kind, SwLive(id).GameObject);
            var found = new List<(int, Vector3)>();
            if (live == null || !Overlay.RecordPose(id, out var pos, out var rot)) return found;
            foreach (var box in boxes.GroupBy(b => b.Part).Select(g => g.OrderByDescending(b => b.Half.x * b.Half.y * b.Half.z).First()))
            {
                if (box.Part >= live.Length || live[box.Part] == null) continue;
                var turned = Quaternion.Inverse(rot) * live[box.Part].rotation * Quaternion.Inverse(box.Shut);
                if (Quaternion.Angle(Quaternion.identity, turned) < 10f) continue;
                var half = Quaternion.Slerp(Quaternion.identity, turned, 0.5f);
                found.Add((box.Part, pos + rot * (box.Hinge + half * (box.Centre - box.Hinge))));
            }
            return found;
        }

        private Vector3 SwOnFree(string id, Vector3 at)
        {
            var go = SwLive(id).GameObject.transform;
            return Ground(at.x, at.z, x => x.transform.IsChildOf(go)) ?? at;
        }

        // Runs through while the door shuts, three times. Runs come from the side the leaves don't turn to, so that the body
        // is outside the sweep when the door starts and goes in under the leaves. The Fire Station Door is also run into from
        // the other side, told to shut while the body is that far out.
        private IEnumerator SwRunIn(string id, GameThing thing, bool open, Vector3 spot, Vector3 through, List<SwPoint> shut)
        {
            string what = "rund buttons, " + id + ", running in";
            bool fire = Overlay.KindOf(id).Key == FireDoor;
            var goes = new List<(float Delay, float Out)> { (0f, 0f), (0.3f, 0f), (0.6f, 0f) };
            if (fire) goes.AddRange(new[] { (0f, 8.5f), (0f, 7.5f), (0f, 6.5f) });
            var got = new Outcome();
            var watches = new List<SwWatch>();
            var shutAfter = new List<bool>();
            foreach (var (delay, out_) in goes)
            {
                Switches.Set(id, open, true);
                yield return SwUntil(thing, open, 20f, got);
                if (!got.Ok) { Check($"{what}: the door opens for each go", false, got.Detail); yield break; }
                yield return Wait(2f);
                var way = out_ > 0f ? -through : through;
                yield return StandUp(LocalPc(), SwOnFree(id, spot - way * (out_ > 0f ? out_ + 2f : 2f)), spot);
                var watch = new SwWatch(what + (out_ > 0f ? $" from the front, told at {out_:F1} m" : $" after {delay:F1} s"), id, thing, spot, way, shut);
                var told = false;
                if (out_ <= 0f)
                {
                    watch.Begin();
                    Switches.Set(id, !open, true);
                    told = true;
                    Info($"[rund] {what}: told to shut; {watch.Place()}");
                    yield return SwSampled(watch, delay);
                }
                watch.Walking = true;
                yield return WalkTowards(spot + way * 2f, 3f, () =>
                {
                    if (!told && Vector3.Dot(Flat2D(Hips() - spot), way) >= -out_)
                    {
                        watch.Begin();
                        watch.Walking = true;
                        Switches.Set(id, !open, true);
                        told = true;
                        Info($"[rund] {what}: told to shut; {watch.Place()}");
                    }
                    if (told) watch.Sample();
                    return false;
                }, 0f);
                watch.Walking = false;
                if (!told) { Check($"{what}: the body got near enough for the order", false, $"{out_:F1} m"); yield break; }
                yield return SwSampled(watch, 3f);
                Info($"[rund] {what}, go {watches.Count + 1}: {watch.Summary()}, end {watch.Place()}");
                watches.Add(watch);
                // They ran on: away from it altogether, and it must be shut.
                yield return StandUp(LocalPc(), SwOnFree(id, spot + way * 14f), spot);
                yield return SwUntil(thing, !open, 15f, got);
                yield return Wait(1f);
                shutAfter.Add(got.Ok && thing.State() == (open ? 0 : 1) && watch.Gap() <= SwShutGap);
            }
            var hit = watches.Where(w => w.WasInWay).ToList();
            // A leaf that isn't solid goes on through whoever is there: it has to have gone through somebody.
            bool met = hit.Count > 0 && watches.Any(w => w.Met);
            var numbers = string.Join(" | ", watches.Select(w => $"pressed {w.Pressed:F2} walking {w.StepWalked:F2} standing {w.StepStill:F2} in the way {w.WasInWay}").ToArray());
            Check($"{what}: tried, the body crossed before the leaves were shut", watches.Any(w => w.CrossedInTime && w.WasInWay),
                $"not tried unless one go has both; {numbers}");
            Check($"{what}: never solid while it moved", met && hit.All(w => w.SolidAny <= 0.1f),
                met ? $"most {hit.Max(w => w.SolidAny):F2} s of 0.1" : "not tried: never in the way, or no leaf met them");
            Check($"{what}: nobody is thrown or caught", met && hit.All(w => !w.Thrown && !w.Knocked && !w.Caught),
                !met ? "not tried: never in the way, or no leaf met them"
                    : $"in 0.25 s {hit.Max(w => w.StepWalked):F2} m walking (2.2), {hit.Max(w => w.StepStill):F2} standing (0.5), back {hit.Max(w => w.Back):F2} (0.5), sideways {hit.Max(w => w.Sideways):F2} (0.6), up or down {hit.Max(w => w.Raised):F2} (0.5), "
                    + $"knocked {hit.Any(w => w.Knocked)}, caught {hit.Any(w => w.Caught)}, shut in {hit.Any(w => w.ShutIn)}");
            bool loosened = watches.Any(w => w.WentLoose);
            Check($"{what}: every leaf is solid again within 1 s of being free", hit.Count > 0 && loosened && watches.All(w => w.Sound),
                hit.Count == 0 || !loosened ? $"not tried: in the way {hit.Count > 0}, a leaf loose {loosened}; " + string.Join(" | ", watches.Select(w => w.Loose()).ToArray()) : string.Join(" | ", watches.Select(w => w.Loose()).ToArray()));
            Check($"{what}: shut once they've gone", hit.Count > 0 && shutAfter.Count == goes.Count && shutAfter.All(s => s),
                string.Join(" ", shutAfter.Select(s => s ? "shut" : "not").ToArray()));
        }

        // Somebody where a leaf sweeps and not in the doorway, told to shut.
        private IEnumerator SwSweep(string id, GameThing thing, Vector3 middle, Vector3 through, List<SwPoint> shut)
        {
            string what = "rund buttons, " + id + ", in its sweep";
            var got = new Outcome();
            var kind = Overlay.KindOf(id);
            for (int leaf = 0; ; leaf++)
            {
                Switches.Set(id, true, true);
                yield return SwUntil(thing, true, 20f, got);
                if (!got.Ok) { Check($"{what}: the door opens", false, got.Detail); yield break; }
                yield return Wait(5f);
                var swept = SwSwept(id);
                if (swept.Count == 0) { Check($"{what}: a leaf is seen turned", false, "none is"); yield break; }
                if (leaf >= swept.Count) yield break;
                // Three metres in front of the Fire Station Door, on the side it opens to; its halfway is over their heads.
                var at = kind.Key == FireDoor
                    ? middle + through * (Vector3.Dot(swept[leaf].Spot - middle, through) >= 0f ? 3f : -3f)
                    : swept[leaf].Spot;
                var spot = SwOnFree(id, at);
                yield return StandUp(LocalPc(), spot, middle);
                yield return Wait(1f);
                Overlay.RecordPose(id, out var pos, out var rot);
                int who = GameFields.Who(GameFields.Doorway(kind.Key), pos, rot);
                var watch = new SwWatch($"{what} of leaf {swept[leaf].Part}", id, thing, spot, through, shut);
                bool inWay = watch.InWay();
                if (who == 1 || !inWay)
                {
                    Check($"{what} of leaf {swept[leaf].Part}: tried (in the sweep, not in the doorway)", false, $"doorway {who}, in the way {inWay}; {watch.Place()}");
                    continue;
                }
                watch.Begin();
                Switches.Set(id, false, true);
                Info($"[rund] {what}: told to shut; {watch.Place()}");
                yield return SwWaited($"{what} of leaf {swept[leaf].Part}", watch, thing, true, spot, through);
            }
        }

        // The remote's one press, with something to switch.
        private IEnumerator SwRemote()
        {
            var ready = new Outcome();
            yield return SwYard(YardPressers.Where(p => p.Id == "sw-remote"), true, ready);
            if (!ready.Ok) yield break;
            Check("rund buttons, the remote: its line is made", Overlay.SetLinks("sw-remote", new[] { "sw-lamp" }, Player(0)));
            yield return Wait(2f);
            bool was = Switches.IsOn("sw-lamp");
            int before = Presses("sw-remote");
            var did = new Outcome();
            yield return SwPress("sw-remote", did);
            if (!did.Ok) { Check("rund buttons, the remote: it is pressed", false, did.Detail); yield break; }
            yield return Wait(2f);
            var light = LampLight("sw-lamp");
            Check("rund buttons, the remote: one press", Presses("sw-remote") == before + 1, $"{Presses("sw-remote") - before}");
            Check("rund buttons, the remote: it switches the lamp", light != null && light.enabled != was,
                light == null ? "no light" : $"light {light.enabled}, was {was}");
            _swDone = true;
        }

        private IEnumerator SwOntoBoth()
        {
            yield return Guard("rund buttons, opening onto somebody: sw-gate", SwOpensOnto("sw-gate", PoshGate2, -24f), 120f);
            yield return Guard("rund buttons, opening onto somebody: sw-iron", SwOpensOnto("sw-iron", IronDoors, 12f), 120f);
            yield return Guard("rund buttons, opening onto somebody: sw-shutter", SwOpensOnto("sw-shutter", Garage2, 0f), 120f);
            _swDone = true;
        }
    }
}
