// Run B section 8: standing things by hand, in the runb launch. Everything goes
// through BuildMode and Overlay. Each part sets up what it needs itself and every wait has a limit.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string SbDoor = "3882e005b118e6347a123ef5c487575a", SbLamp = "b61a5ed89b48be84b8f9615f9ef243ed",
            SbFence = "ebb78073cded195439782ec359d21cfc", SbBed = "43d3e1d834d795d489416970bcad7944",
            SbSwing = "aa0091430356e8e41ba397b0ce5ebb6b", SbWindmill = "e86c97944c0fdb047a70e0911b5060ee",
            SbGolf = "6349f1b41731bab43a3f0d0491762bc5", SbLift = "c858ae6c5507f8143911e1bcc182fcb2",
            SbShop = "de65e9cc5c8414240846746013b13b0a", SbSewer = "64aa836dd2c548d4f920d0ca7958833f",
            SbPresent = "f160297eae05413409d447e9d1a289b9", SbGarage = "c47903b2aa7096d438b0606822118cad";
        private const string SbOnPurpose = "the self-test makes this fail on purpose";

        private IEnumerator RunbStanding()
        {
            yield return RunaTimed(8, "standing: one of each",
                SbOneOfEach(new[] { SbDoor, SbLamp, SbFence, SbBed, SbSwing, SbWindmill, SbGolf, SbLift, SbShop, SbSewer, SbPresent }, true), 720f);
            yield return RunaTimed(8, "standing: big ones in the hand", SbBigInHand(SbWindmill, SbGolf, SbGarage, SbSewer), 300f);
            yield return RunaTimed(8, "standing: a put-down that fails", SbFails(), 180f);
            yield return RunaTimed(8, "standing: refused", SbRefused(), 420f);
            yield return RunaTimed(8, "standing: broken lamp post", SbBroken(), 240f);
            // RunBReview.cs
            yield return RunaTimed(8, "standing: traffic lights and a pet bed, away and back", SbAwayOne(false), 270f);
            yield return RunaTimed(8, "standing: a pet in a deleted bed", SbPetInBed(), 150f);
            yield return RunaTimed(8, "standing: lit looks-only things at night", SbLitFrames(), 210f);
            yield return RunaTimed(8, "standing: 200 at night, and a guest", SbMany(), 420f);
            yield return RunaTimed(8, "standing: the menu, 1, 2 and 4 players", SbMenu(), 420f);
        }

        // ------------------------------------------------------------------ helpers

        private static CatalogueItem SbItem(string id)
        {
            var item = Catalogue.Find(id);
            bool there = item != null && item.Kind == 'S' && Catalogue.MayBeMade(id) && ModWorldObjects.IsKnown(id);
            if (!there) Check($"runb standing: {item?.Name ?? id} is offered and the game knows it", false, item == null ? "not in the catalogue" : "not offered or unknown");
            return there ? item : null;
        }

        private static int SbRecords() => NewRecords().Count;

        /// <summary>Components a looks-only copy mustn't have, by class; "" when only looks and solid colliders are on it.</summary>
        /// <summary>
        /// What isn't Unity's own. Once it stands (not <paramref name="fresh"/>) one of the game's may be there: a parked car's
        /// trigger puts a ColliderTriggerEventHandle on every collider it touches, the ground's too. It only tells that car
        /// when the collider goes.
        /// </summary>
        private static string SbScripts(GameObject go, bool fresh = false)
        {
            var games = new HashSet<int>(fresh ? new int[0] : SbTriggerHandles(go).Select(c => c.GetInstanceID()).ToArray());
            return string.Join(", ", ModInterop.Components(go, typeof(Component), true)
                .Where(c => !SbLooks(c) && !games.Contains(c.GetInstanceID())).Select(c => c.GetType().Name + " on " + c.name).Distinct().Take(6).ToArray());
        }

        private static bool _sbNoHandle;

        // By name: the game's oldest build doesn't have the class.
        private static IEnumerable<Component> SbTriggerHandles(GameObject go)
        {
            var type = typeof(DynamicObject).Assembly.GetType("ColliderTriggerEventHandle");
            if (type != null) return ModInterop.Components(go, type, true).Cast<Component>();
            if (!_sbNoHandle) Info("[runb] this build has no ColliderTriggerEventHandle: skipped");
            _sbNoHandle = true;
            return new Component[0];
        }

        private static bool SbLooks(Component c) =>
            ModInterop.As<Transform>(c) != null || ModInterop.As<MeshFilter>(c) != null || ModInterop.As<MeshRenderer>(c) != null
            || ModInterop.As<SkinnedMeshRenderer>(c) != null || ModInterop.As<LODGroup>(c) != null || ModInterop.As<Light>(c) != null
            || ModInterop.As<TMPro.TextMeshPro>(c) != null || ModInterop.As<BoxCollider>(c) != null || ModInterop.As<SphereCollider>(c) != null
            || ModInterop.As<CapsuleCollider>(c) != null || ModInterop.As<MeshCollider>(c) != null;

        /// <summary>The middle of its box in the world; also for a held one, whose colliders are off.</summary>
        private static Vector3 SbMiddle(ModWorldObject o) =>
            o.GameObject.transform.position + o.GameObject.transform.rotation * o.LocalBox.center;

        private static bool SbCameraInside(ModPlayer p, ModWorldObject o)
        {
            var t = o.GameObject.transform;
            var local = Quaternion.Inverse(t.rotation) * (CameraAt(p) - t.position);
            var box = o.LocalBox;
            box.Expand(0.2f);
            return box.Contains(local);
        }

        /// <summary>
        /// A point to aim at where the pick finds it: the middles of its solid colliders and a grid over its box, the one
        /// nearest the middle first (a lamp post or a golf hole has nothing solid in most of its box).
        /// </summary>
        private static Vector3 SbAim(ModPlayer p, ModWorldObject o)
        {
            var box = Box(o.GameObject);
            var from = CameraAt(p);
            var spots = o.GameObject.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).Select(c => c.bounds.center).ToList();
            for (int i = 0; i < 125; i++)
                spots.Add(box.min + Vector3.Scale(box.size, new Vector3(i % 5 + 0.5f, i / 5 % 5 + 0.5f, i / 25 + 0.5f) / 5f));
            foreach (var spot in spots.OrderBy(s => (s - box.center).sqrMagnitude))
                if (ModWorldObjects.At(new Ray(from, (spot - from).normalized), Aim.Range, Overlay.CanChange) == o) return spot;
            return Vector3.Lerp(box.ClosestPoint(from), box.center, 0.15f);
        }

        /// <summary>Points at it from where the camera is, from nearer when that doesn't find it, and presses the button.</summary>
        private IEnumerator SbPress(ModPlayer p, ModWorldObject o, ModFlyButton button)
        {
            yield return LookAt(p, SbAim(p, o));
            yield return Wait(0.3f);
            if (ModWorldObjects.At(BuildMode.CameraOf(p).Aim, Aim.Range, Overlay.CanChange) != o)
            {
                var near = Box(o.GameObject).ClosestPoint(CameraAt(p));
                var back = CameraAt(p) - near;
                back.y = 0f;
                yield return FlyTo(p, near + back.normalized * 4f + Vector3.up * 1f, 15f);
                yield return LookAt(p, SbAim(p, o));
                yield return Wait(0.3f);
            }
            yield return LookAt(p, SbAim(p, o));   // again: blades turn
            var seen = ModWorldObjects.At(BuildMode.CameraOf(p).Aim, Aim.Range);
            Info($"[standing] press {button} on {Named(o)}: pointed at {Named(seen)}, camera {CameraAt(p):F1}, box {Box(o.GameObject)}");
            yield return Tap(p, button);
            yield return Wait(0.3f);
        }

        /// <summary>Taken from its tab in the Build menu, as a player does; one try.</summary>
        private IEnumerator SbTake(ModPlayer p, CatalogueItem item)
        {
            if (!Flying(p)) { var at = new Outcome(); yield return Begin(p, at); if (!at.Ok) yield break; }
            yield return RunaPick(p, item, 8f);
            Check($"runb standing: {item.Name} is taken from the '{item.Tab}' tab", BuildMode.HeldBy(p) != null, "nothing came from the menu");
            if (BuildMode.HeldBy(p) == null) KitProbe.Window(p)?.Close();
        }

        /// <summary>The held one put down where the builder aims; one that stays in the hand is a FAIL and is let go of.</summary>
        private IEnumerator SbPut(ModPlayer p, Vector3 spot, string what)
        {
            if (BuildMode.HeldBy(p) == null) yield break;
            yield return PutNew(p, spot);
            string line = NotifyText(LocalPc(), "Upper center");   // now: it has gone after the wait
            yield return RunaWait(() => BuildMode.HeldBy(p) == null, 8f, what + " to be put down");
            if (BuildMode.HeldBy(p) == null) yield break;
            Check($"runb standing: {what} is put down by aiming at the ground", false, $"the line says '{line}'");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        /// <summary>For <see cref="Ground(float, float, Func{Collider, bool})"/>: true for a collider of anything of ours.</summary>
        private static Func<Collider, bool> SbOurs()
        {
            var ours = NewOnes().Where(o => o.IsValid).Select(o => o.GameObject.transform).ToList();
            return c => ours.Any(t => c.transform.IsChildOf(t));
        }

        private static float SbHighest(Vector3 centre, float x, float z)
        {
            var ours = SbOurs();
            float high = centre.y;
            foreach (var off in new[] { Vector3.zero, new Vector3(x, 0f, z), new Vector3(-x, 0f, z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z) })
                if (Ground(centre.x + off.x, centre.z + off.z, ours) is Vector3 g) high = Mathf.Max(high, g.y);
            return high;
        }

        // ------------------------------------------------------------------ 8a. one of each

        private IEnumerator SbOneOfEach(string[] ids, bool sideBySide)
        {
            if (!RunbReady("standing")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            foreach (var id in ids)
            {
                if (_catStop != null) break;
                var item = SbItem(id);
                if (item == null) continue;
                float t0 = Time.realtimeSinceStartup;
                yield return SbOne(item);
                RunaValue($"{item.Name} by hand s", (Time.realtimeSinceStartup - t0).ToString("F0"), "reported");
                yield return RunbEmpty();
                var p = Player(0);
                KitProbe.Window(p)?.Close();
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                if (Flying(p)) yield return FlyTo(p, _field + Vector3.up * 3f, 10f);
            }

            if (!sideBySide) yield break;
            // A working one and a looks-only one side by side.
            var one = Player(0);
            foreach (var (id, x) in new[] { (SbLamp, -2.5f), (SbPresent, 0f), (SbBed, 3.5f) })
            {
                var item = SbItem(id);
                if (item == null) continue;
                yield return SbTake(one, item);
                yield return SbPut(one, OnGround(_field + new Vector3(x, 0f, 5.5f)), item.Name);
            }
            yield return Wait(1f);
            if (Flying(one)) yield return LookAt(one, OnGround(_field + new Vector3(0f, 0f, 6f)) + Vector3.up);
            yield return Shot("runb-stand-works-and-looks");
        }

        private IEnumerator SbOne(CatalogueItem item)
        {
            var p = Player(0);
            string name = item.Name, key = item.Key;
            // The builder is over _field, 2.5 m up. A thing of up to 8 m is carried at most 8 m from there; a big one 20 or more.
            bool big = item.Size > 8f;
            float ahead = big ? Mathf.Min(30f, 7f + item.Size / 2f) : 6f;
            var spot = OnGround(_field + new Vector3(0f, 0f, ahead));
            var beside = OnGround(_field + new Vector3(big ? -Mathf.Min(item.Size + 1f, 25f) : 3.5f, 0f, big ? ahead : 5f));
            int steps = Overlay.UndoCount(p);
            yield return SbTake(p, item);
            var o = BuildMode.HeldBy(p);
            if (o == null) yield break;
            Check($"runb standing: {name} comes as a standing thing, held", o.IsStanding && o.IsHeld, $"standing {o.IsStanding}, held {o.IsHeld}");
            yield return SbPut(p, spot, name);
            yield return Wait(1.5f);
            if (!o.IsValid || o.IsHeld) { Check($"runb standing: {name} stands after putting down", false, $"valid {o.IsValid}"); yield break; }
            var box = Box(o.GameObject);
            float ground = SbHighest(new Vector3(box.center.x, spot.y, box.center.z), box.extents.x, box.extents.z);
            Check($"runb standing: {name} is one record and stands on the ground", SbRecords() == 1 && box.min.y < ground + 0.3f && box.max.y > ground,
                $"{SbRecords()} record(s), its bottom {box.min.y:F2}, the ground {ground:F2}");
            string wrong = item.Looks ? SbScripts(o.GameObject) : SbHarm(o.GameObject);
            Check($"runb standing: {name} has {(item.Looks ? "no script of the game left" : "nothing on the forbidden list")}", wrong == "", wrong);
            yield return Shot("runb-stand-" + key.Substring(0, 6));
            if (!item.Looks) yield return SbUse(o, item);
            if (!o.IsValid) { Check($"runb standing: {name} is still there after use", false); yield break; }
            if (!Flying(p)) { var back = new Outcome(); yield return Begin(p, back); if (!back.Ok) yield break; }

            var a = o.GameObject.transform.position;
            yield return SbPress(p, o, ModFlyButton.Use);
            bool picked = BuildMode.HeldBy(p) == o;
            Check($"runb standing: {name} is picked up", picked, $"held {Named(BuildMode.HeldBy(p))}");
            if (!picked) yield break;
            yield return LookAt(p, beside);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Back);
            yield return RunaWait(() => !o.IsHeld, 10f, name + " to be back after cancel");
            yield return Wait(0.5f);
            Check($"runb standing: {name} cancelled is back within 5 cm, the same thing, one record",
                o.IsValid && !o.IsHeld && Vector3.Distance(o.GameObject.transform.position, a) <= 0.05f && SbRecords() == 1,
                $"valid {o.IsValid}, {(o.IsValid ? Vector3.Distance(o.GameObject.transform.position, a).ToString("F3") : "-")} m, {SbRecords()} record(s)");

            yield return SbPress(p, o, ModFlyButton.Use);
            if (BuildMode.HeldBy(p) != o) { Check($"runb standing: {name} is picked up to move it", false, Named(BuildMode.HeldBy(p))); yield break; }
            yield return SbPut(p, beside, name + " moved");
            yield return Wait(1f);
            var b = o.IsValid ? o.GameObject.transform.position : Vector3.zero;
            Check($"runb standing: {name} is moved, the same thing, one record", o.IsValid && !o.IsHeld && Vector3.Distance(a, b) > 1f && SbRecords() == 1,
                $"valid {o.IsValid}, {Vector3.Distance(a, b):F2} m, {SbRecords()} record(s)");
            if (!o.IsValid) yield break;

            yield return SbPress(p, o, ModFlyButton.TurnRight);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 25f, "another " + name);
            var other = BuildMode.HeldBy(p);
            Check($"runb standing: 'Another one' of {name} gives a second one in the hand", other != null && other != o && other.Origin.PrefabId == key,
                $"held {Named(other)}");
            if (other != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            yield return SbPress(p, o, ModFlyButton.Extra1);
            yield return Wait(0.5f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1.5f);
            Check($"runb standing: {name} is deleted from its window", pressed && !o.IsValid && SbRecords() == 0, $"pressed {pressed}, {SbRecords()} record(s)");
            KitProbe.Window(p)?.Close();
            yield return Frames(5);

            // Put down, moved, deleted: three steps back and three again.
            Check($"runb standing: {name} made three undo steps", Overlay.UndoCount(p) == steps + 3, $"{Overlay.UndoCount(p) - steps}");
            foreach (var (undo, there, what) in new[] { (true, (Vector3?)b, "undo delete"), (true, (Vector3?)a, "undo move"), (true, (Vector3?)null, "undo put down"),
                (false, (Vector3?)a, "redo put down"), (false, (Vector3?)b, "redo move"), (false, (Vector3?)null, "redo delete") })
            {
                var done = new Outcome();
                yield return RunaStep(p, undo, done);
                Func<int> inWorld = () => NewOnes().Count(n => n.Origin.PrefabId == key);
                Func<bool> fits = () => there is Vector3 v
                    ? inWorld() == 1 && RunaNewNear(key, v, 0.05f) is ModWorldObject n && !n.IsHeld && n.GameObject.activeInHierarchy
                    : inWorld() == 0;
                yield return RunaWait(fits, 25f, $"{what} of {name}");
                yield return Wait(0.7f);   // a second one may come a moment later
                var standing = there is Vector3 w ? RunaNewNear(key, w, 0.05f) : null;
                string scripts = item.Looks && standing != null ? SbScripts(standing.GameObject) : "";
                Check($"runb standing: {what} of {name}", done.Ok && fits() && scripts == "" && SbRecords() == (there == null ? 0 : 1),
                    $"'{done.Detail}', {SbRecords()} record(s), {inWorld()} in the world{(scripts == "" ? "" : ", scripts " + scripts)}");
            }
        }

        /// <summary>What a player does with a working one, where that shows without one: sit, turn, shine.</summary>
        private IEnumerator SbUse(ModWorldObject o, CatalogueItem item)
        {
            var go = o.GameObject;
            var seat = go.GetComponentInChildren<ActionEnterExitInteract>(true);
            if (item.Key == SbLamp)
            {
                var sky = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
                yield return SetHour(270f);
                yield return Wait(3f);
                var light = go.GetComponentsInChildren<Light>(true).FirstOrDefault();
                Check("runb standing: the lamp post shines at night", light != null && light.isActiveAndEnabled && light.intensity > 0f,
                    light == null ? "no light" : $"enabled {light.isActiveAndEnabled}, intensity {light.intensity:F2}");
                yield return Shot("runb-stand-lamp-night");
                yield return SetHour(90f);
                if (DayNightCycle.InstanceExists) DayNightCycle.Instance.SetSpeed(sky);
            }
            else if (item.Key == SbWindmill)
            {
                var parts = go.GetComponentsInChildren<Transform>().Select(t => (t, t.rotation)).ToList();
                yield return Wait(1.5f);
                int turned = parts.Count(x => x.t != null && Quaternion.Angle(x.t.rotation, x.rotation) > 1f);
                Check("runb standing: the windmill turns", turned > 0, $"{turned} of {parts.Count} parts turned");
            }
            else if (item.Key == SbSwing || item.Key == SbBed)
            {
                if (seat == null) { Check($"runb standing: the {item.Name} has a seat", false); yield break; }
                var pc = LocalPc();
                BuildMode.CameraOf(Player(0))?.Stop();
                // A bed is locked while the days go fast, which is until night.
                bool bed = item.Key == SbBed;
                var sky = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
                if (bed)
                {
                    yield return SetHour(270f);
                    yield return Wait(3f);
                }
                var box = Box(go);
                yield return StandUp(pc, OnGround(new Vector3(box.center.x, box.center.y, box.min.z - 1f)), box.center);
                seat.RequestEnter(pc);
                yield return RunaWait(() => o.IsInUse, 5f, "a player to use the " + item.Name);
                Check($"runb standing: a player uses the {item.Name}", o.IsInUse, $"nobody in it, locked {seat.IsLocked(pc)}");
                pc.GetPlayerControllerInteractor().ForceRequestExit();
                yield return RunaWait(() => !o.IsInUse, 5f, "the player to leave the " + item.Name);
                yield return StandUp(pc, _field, _field + Vector3.forward * 6f);
                if (bed)
                {
                    yield return SetHour(90f);
                    if (DayNightCycle.InstanceExists) DayNightCycle.Instance.SetSpeed(sky);
                }
            }
        }

        // ------------------------------------------------------------------ 8b. big ones in the hand

        /// <summary>A big one held: looking down and at the feet the camera stays outside it; turning keeps its middle in place.</summary>
        private IEnumerator SbBigInHand(params string[] ids)
        {
            if (!RunbReady("standing big")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            float farthest = 0f;
            string tried = "";
            foreach (var id in ids)
            {
                var item = SbItem(id);
                if (item == null) continue;
                yield return SbTake(p, item);
                var o = BuildMode.HeldBy(p);
                if (o == null) continue;
                yield return Wait(1f);
                float off = new Vector2(o.LocalBox.center.x, o.LocalBox.center.z).magnitude;
                farthest = Mathf.Max(farthest, off);
                tried += $"{item.Name} {off:F1} m, ";
                Check($"runb standing: {item.Name} doesn't arrive round the camera", !SbCameraInside(p, o), $"camera {CameraAt(p):F1}, its middle {SbMiddle(o):F1}");

                foreach (var (pitch, how) in new[] { (88f, "straight down"), (60f, "at your feet") })
                {
                    yield return FlyTo(p, _field + Vector3.up * 3f, 10f);
                    float yaw = Yaw(BuildMode.CameraOf(p).Aim.direction);
                    yield return Turn(p, yaw, pitch);
                    yield return Turn(p, yaw, pitch);
                    yield return Wait(1f);
                    Check($"runb standing: looking {how} with {item.Name}, the camera is outside it", !SbCameraInside(p, o),
                        $"camera {CameraAt(p):F1}, its middle {SbMiddle(o):F1}, size {o.LocalBox.size:F1}");
                    if (id == SbWindmill || id == SbGolf) yield return Shot($"runb-stand-big-{(pitch > 80f ? "down" : "feet")}-{id.Substring(0, 4)}");
                }

                // Turned where the view meets the ground well clear of the camera: the middle stays, the pivot goes round it.
                yield return FlyTo(p, _field + Vector3.up * Mathf.Min(30f, item.Size * 0.6f), 20f);
                var spot = OnGround(_field + new Vector3(0f, 0f, Mathf.Min(35f, item.Size / 2f + 8f)));
                yield return LookAt(p, spot);
                yield return Wait(1f);
                var middles = new List<Vector3> { SbMiddle(o) };
                for (int i = 0; i < 3; i++)
                {
                    yield return Tap(p, ModFlyButton.TurnRight);
                    yield return Wait(1f);
                    middles.Add(SbMiddle(o));
                }
                float drift = middles.Max(m => new Vector2(m.x - middles[0].x, m.z - middles[0].z).magnitude);
                Check($"runb standing: {item.Name} (pivot {off:F1} m off) keeps its middle where it's aimed while it turns", drift < 0.5f,
                    $"moved {drift:F2} m; middle {middles[0]:F1}, aimed at {spot:F1}");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                if (off > 1f && id != SbWindmill) break;
            }
            Info($"[runb] pivots off centre: {tried}largest {farthest:F1} m");
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ a put-down that fails

        private static bool SbThrow() => throw new InvalidOperationException(SbOnPurpose);

        private IEnumerator SbFails()
        {
            if (!RunbReady("standing fails")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var lamp = SbItem(SbLamp);
            if (!at.Ok || lamp == null) yield break;
            var p = Player(0);
            var spot = OnGround(_field + new Vector3(0f, 0f, 6f));
            yield return SbTake(p, lamp);
            var o = BuildMode.HeldBy(p);
            if (o == null) yield break;
            var harmony = new Harmony("cwan.buildmodeselftest.failput");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Harmless), "Make"), prefix: new HarmonyMethod(typeof(SelfTest), nameof(SbThrow)));
                yield return PutNew(p, spot);
                var line = NotifyText(LocalPc(), "Upper center");
                Check("runb standing: a put-down that fails leaves the thing in the hand, says so, and records nothing",
                    BuildMode.HeldBy(p) == o && o.IsValid && o.IsHeld && line == BuildMode.FailedLine && SbRecords() == 0,
                    $"held {Named(BuildMode.HeldBy(p))}, '{line}', {SbRecords()} record(s)");
            }
            finally { harmony.UnpatchSelf(); }
            yield return SbPut(p, spot, "the lamp post, after the failure");
            yield return Wait(1f);
            Check("runb standing: after the failure the same one can be put down", o.IsValid && !o.IsHeld && SbRecords() == 1, $"{SbRecords()} record(s)");
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ 8b. refused, and a big one on a slope

        private IEnumerator SbRefused()
        {
            if (!RunbReady("standing refused")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            yield return SbSlope();
            yield return SbWhereAnother();
            yield return SbSwingUsed();
            yield return SbIntoMission();
        }

        /// <summary>A big one on a slope. After <see cref="RunbField"/>.</summary>
        private IEnumerator SbSlope()
        {
            var at = new Outcome();
            var p = Player(0);
            var mill = SbItem(SbWindmill);
            Vector3? slope = null;
            float best = float.MaxValue;
            var ours = SbOurs();
            for (int dx = -75; dx <= 75; dx += 15)
                for (int dz = -75; dz <= 75; dz += 15)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) < 30 || !(Ground(_field.x + dx, _field.z + dz, ours) is Vector3 c)) continue;
                    var heights = new[] { c, Ground(c.x - 8f, c.z, ours) ?? c, Ground(c.x + 8f, c.z, ours) ?? c, Ground(c.x, c.z - 8f, ours) ?? c, Ground(c.x, c.z + 8f, ours) ?? c };
                    float drop = heights.Max(h => h.y) - heights.Min(h => h.y);
                    if (drop >= 2f && drop <= 10f && Mathf.Abs(drop - 4f) < best) { best = Mathf.Abs(drop - 4f); slope = c; }
                }
            if (slope == null) Check("runb standing: there is a slope near the open ground", false, "none with 2 to 10 m within 100 m");
            else if (mill != null)
            {
                var s = slope.Value;
                yield return SbTake(p, mill);
                var o = BuildMode.HeldBy(p);
                yield return FlyTo(p, s + new Vector3(0f, 14f, -28f), 20f);
                yield return SbPut(p, s, "the windmill on a slope");
                yield return Wait(1.5f);
                if (o != null && o.IsValid && !o.IsHeld)
                {
                    var box = Box(o.GameObject);
                    float high = SbHighest(new Vector3(box.center.x, s.y, box.center.z), Mathf.Min(8f, box.extents.x), Mathf.Min(8f, box.extents.z));
                    Check("runb standing: a 40 m thing on a slope stands level on the high side",
                        box.min.y >= high - 1f && box.min.y <= high + 0.5f && Vector3.Angle(o.GameObject.transform.up, Vector3.up) < 1f,
                        $"bottom {box.min.y:F2}, highest ground sampled {high:F2}, leans {Vector3.Angle(o.GameObject.transform.up, Vector3.up):F1} deg");
                    foreach (var (dir, n) in new[] { (new Vector3(0f, 0.3f, -1f), 1), (new Vector3(1f, 0.3f, 0f), 2) })
                    {
                        yield return FlyTo(p, box.center + dir.normalized * 45f, 25f);
                        yield return LookAt(p, box.center);
                        yield return Shot($"runb-stand-slope-{n}");
                    }
                }
                yield return RunbEmpty();
                if (Flying(p)) yield return FlyTo(p, _field + Vector3.up * 3f, 20f);
            }

        }

        /// <summary>Not where another player stands. After <see cref="RunbField"/>.</summary>
        private IEnumerator SbWhereAnother()
        {
            var bed = SbItem(SbBed);
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, _field, players);
            if (players.Count == 2 && bed != null)
            {
                var spot = OnGround(_field + new Vector3(0f, 0f, 6f));
                var pc2 = LocalPcs()[1];
                BuildMode.CameraOf(players[1])?.Stop();
                yield return StandUp(pc2, spot, _field);
                var p = players[0];
                yield return SbTake(p, bed);
                var o = BuildMode.HeldBy(p);
                var stood = pc2.GetPlayerTransform().position;
                if (o != null)
                {
                    yield return PutNew(p, spot);
                    var line = NotifyText(LocalPc(), "Upper center");
                    Check("runb standing: it isn't put where another player stands, who stays; it stays in the hand",
                        BuildMode.HeldBy(p) == o && line.EndsWith(BuildMode.OtherLine, StringComparison.Ordinal) && Vector3.Distance(pc2.GetPlayerTransform().position, stood) < 0.5f && SbRecords() == 0,
                        $"held {Named(BuildMode.HeldBy(p))}, '{line}', moved {Vector3.Distance(pc2.GetPlayerTransform().position, stood):F2} m");
                    if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                }
            }
            yield return DropJoinedPlayers();
            yield return RunbEmpty();
        }

        /// <summary>With a player in the seat.</summary>
        private IEnumerator SbSwingUsed()
        {
            var at = new Outcome();
            yield return RunbField(at);
            var swing = SbItem(SbSwing);
            if (at.Ok && swing != null)
            {
                var builders = new List<ModPlayer>();
                yield return RunbPlayers(2, _field, builders);
                if (builders.Count == 2)
                {
                    // Player 1 will sit; player 2 builds.
                    var p2 = builders[1];
                    BuildMode.CameraOf(builders[0])?.Stop();
                    var spot = OnGround(_field + new Vector3(0f, 0f, 12f));
                    yield return SbTake(p2, swing);
                    var o = BuildMode.HeldBy(p2);
                    yield return SbPut(p2, spot, swing.Name);
                    yield return Wait(1.5f);
                    var seat = o != null && o.IsValid ? o.GameObject.GetComponentInChildren<ActionEnterExitInteract>(true) : null;
                    if (seat == null) Check("runb standing: a swing with a seat stands", false, $"there {o != null && o.IsValid}");
                    else
                    {
                        var pc = LocalPc();
                        yield return StandUp(pc, OnGround(spot + new Vector3(0f, 0f, -4f)), spot);
                        seat.RequestEnter(pc);
                        yield return RunaWait(() => o.IsInUse, 5f, "a player on the swing");
                        if (o.IsInUse)
                        {
                            yield return SbPress(p2, o, ModFlyButton.Use);
                            yield return Wait(0.3f);
                            var line = NotifyText(LocalPcs()[1], "Upper center") ?? "";
                            Check("runb standing: a swing somebody sits on isn't picked up, and the player is told",
                                BuildMode.HeldBy(p2) == null && line == BuildMode.InUseLine, $"held {Named(BuildMode.HeldBy(p2))}, '{line}'");
                            if (BuildMode.HeldBy(p2) != null) yield return Tap(p2, ModFlyButton.Back);
                        }
                        else Check("runb standing: somebody sits on the swing", false, "nobody in it");
                        pc.GetPlayerControllerInteractor().ForceRequestExit();
                        yield return Wait(1f);
                    }
                }
                yield return DropJoinedPlayers();
            }

        }

        private IEnumerator SbIntoMission()
        {
            var at = new Outcome();
            yield return RunbEmpty();
            var lamp = SbItem(SbLamp);
            var mission = MissionData.Spots.OrderBy(m => Vector2.Distance(new Vector2((m.MinX + m.MaxX) / 2f, (m.MinZ + m.MaxZ) / 2f), new Vector2(SpotAt.x, SpotAt.z))).First();
            var middle = new Vector3((mission.MinX + mission.MaxX) / 2f, 0f, (mission.MinZ + mission.MaxZ) / 2f);
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Travel(middle.x, middle.z, () => Ground(middle.x, middle.z - 8f), at);
            if (!at.Ok) { Check("runb standing: the mission place is reached", false, at.Detail); yield break; }
            var p = Player(0);
            middle.y = (Ground(middle.x, middle.z) ?? new Vector3(0f, mission.MinY, 0f)).y;
            if (lamp != null)
            {
                yield return SbTake(p, lamp);
                var o = BuildMode.HeldBy(p);
                if (o != null)
                {
                    yield return FlyTo(p, middle + new Vector3(0f, 3f, -5f), 10f);
                    yield return PutNew(p, middle);
                    var line = NotifyText(LocalPc(), "Upper center");
                    Check("runb standing: a lamp post isn't put into a mission place, and the player is told; it stays in the hand",
                        BuildMode.HeldBy(p) == o && line == BuildMode.SpotLine && SbRecords() == 0, $"held {Named(BuildMode.HeldBy(p))}, '{line}'");
                    yield return Shot("runb-stand-mission");
                    if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                }
            }
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ 8c. a lamp post run over

        private IEnumerator SbBroken()
        {
            if (!RunbReady("standing broken")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var lamp = SbItem(SbLamp);
            if (!at.Ok || lamp == null) yield break;
            var p = Player(0);
            var spot = OnGround(_field + new Vector3(0f, 0f, 6.5f));
            yield return SbTake(p, lamp);
            var o = BuildMode.HeldBy(p);
            yield return SbPut(p, spot, lamp.Name);
            yield return Wait(2f);
            var type = typeof(DynamicObject).Assembly.GetType("DestructibleStaticProp");
            var prop = o != null && o.IsValid ? ModInterop.Components(o.GameObject, type, true).FirstOrDefault() : null;
            var hit = type == null ? null : AccessTools.Method(type, "Break");
            if (prop == null || hit == null) { Check("runb standing: a lamp post that can be run over stands", false, $"thing {o != null && o.IsValid}, part {prop != null}, method {hit != null}"); yield break; }
            var lines = RunaSnapshot();
            var go = o.GameObject;
            // What a car's hit ends in (DestructibleStaticProp.OnCollisionEnter).
            hit.Invoke(prop, new object[] { Vector3.forward * 8f, false, null });
            var gone = new Outcome();
            yield return RunaWait(() => !o.IsValid && (go == null || !go.activeInHierarchy), 20f, "the broken lamp post to go", gone);
            yield return Shot("runb-stand-broken");
            Check("runb standing: run over, the lamp post is gone and its record stays", gone.Ok && RunaSame(lines, RunaSnapshot()), $"valid {o.IsValid}; {RunaDiff(lines)}");
            yield return Wait(12f);   // the falling version goes by itself
            BuildMode.CameraOf(p)?.Stop();
            yield return GoHome(at);
            if (!at.Ok) { Check("runb standing: home is reached", false, at.Detail); yield break; }
            yield return Wait(5f);
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => RunaNewNear(lamp.Key, spot, 2f) != null, 30f, "the lamp post to be there again");
            Check("runb standing: away and back, the lamp post stands again with the same record",
                RunaNewNear(lamp.Key, spot, 2f) != null && RunaSame(lines, RunaSnapshot()), RunaDiff(lines));
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ 8d and 8e. many at night, and a guest

        private IEnumerator SbFrame(string what)
        {
            yield return Wait(3f);
            int frames = 0;
            float until = Time.realtimeSinceStartup + 5f, total = 0f;
            while (Time.realtimeSinceStartup < until) { yield return null; frames++; total += Time.unscaledDeltaTime; }
            RunaValue($"frame ms {what}", (total / Mathf.Max(1, frames) * 1000f).ToString("F2"), "reported");
            RunaValue($"memory {what}", CatMemory(), "reported");
        }

        private IEnumerator SbMany()
        {
            if (!RunbReady("standing many")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var lamp = SbItem(SbLamp);
            if (!at.Ok || lamp == null) yield break;
            var others = Catalogue.All.SelectMany(x => x.Items)
                .Where(i => i.Kind == 'S' && i.Size > 0.5f && i.Size <= 4f && i.Key != SbLamp && Catalogue.MayBeMade(i.Key) && ModWorldObjects.IsKnown(i.Key))
                .OrderBy(i => i.Key, StringComparer.Ordinal).Where((i, n) => n % 2 == 0).Take(170).ToList();
            var records = new StringBuilder();
            for (int n = 0; n < 200; n++)
            {
                var item = n < 30 ? lamp : others[(n - 30) % others.Count];
                var spot = OnGround(_field + new Vector3((n % 20 - 9.5f) * 5f, 0f, 8f + n / 20 * 5f));
                records.Append(RunaLine("st-many-" + n, item.Key, item.Name, spot + Vector3.up * 0.05f)).Append(n < 199 ? "," : "");
            }
            float speed = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
            yield return SetHour(270f);
            var p = Player(0);
            var view = _field + new Vector3(0f, 22f, -18f);
            var middle = _field + new Vector3(0f, 0f, 30f);
            yield return FlyTo(p, view, 15f);
            yield return LookAt(p, middle);
            yield return SbFrame("without the 200");
            Check("runb standing: 200 records are written", UseFile(WithRecords(CleanText(), records)));
            yield return RunaWait(() => NewOnes().Count >= 200, 90f, "200 standing things to come");
            Check("runb standing: all 200 come", NewOnes().Count == 200,
                $"{NewOnes().Count}; {string.Join(", ", NewRecords().Where(r => r.Status.ToString() != "Applied").Take(5).Select(r => r.Name + " " + r.Status).ToArray())}");
            yield return SbFrame("with the 200");
            yield return Shot("runb-stand-many-night");

            BuildMode.CameraOf(p)?.Stop();
            yield return GoHome(at);
            if (!at.Ok) Check("runb standing: home is reached", false, at.Detail);
            else
            {
                var away = new Outcome();
                yield return RunaWait(() => NewOnes().Count == 0, 90f, "the 200 to go", away);
                Check("runb standing: 300 m away none of the 200 is left", away.Ok, $"{NewOnes().Count} left");
            }
            yield return RunaField(at);
            if (at.Ok)
            {
                yield return RunaWait(() => NewOnes().Count >= 200, 90f, "the 200 to come back");
                Check("runb standing: back again, all 200 return", NewOnes().Count == 200, $"{NewOnes().Count}");

                p = Player(0);
                yield return FlyTo(p, view, 15f);
                yield return LookAt(p, middle);
                int count = NewOnes().Count, records0 = SbRecords();
                Hook("PretendGuest").SetValue(null, true);
                yield return Wait(3f);
                var near = NewOnes().FirstOrDefault(n => Vector3.Distance(n.GameObject.transform.position, _field) < 14f);
                if (near != null && Flying(p)) yield return SbPress(p, near, ModFlyButton.Use);
                Check("runb standing: with a guest the working and the looks-only ones stay, and nothing can be changed",
                    NewOnes().Count == count && SbRecords() == records0 && !Overlay.CanEdit && BuildMode.HeldBy(p) == null,
                    $"{count} then {NewOnes().Count}, can edit {Overlay.CanEdit}, held {Named(BuildMode.HeldBy(p))}");
                yield return Shot("runb-stand-guest");
                Hook("PretendGuest").SetValue(null, false);
            }
            yield return SetHour(90f);
            if (DayNightCycle.InstanceExists) DayNightCycle.Instance.SetSpeed(speed);
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ the tab bar and the lines under the grid

        private IEnumerator SbMenu()
        {
            if (!RunbReady("standing menu")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var tabs = Catalogue.Categories();
            Check("runb menu: the Build menu has the 18 categories", tabs.Count == 18 && tabs.Contains("machines"), $"{tabs.Count}: {string.Join(" ", tabs.ToArray())}");
            var looks = Catalogue.Tab("machines").FirstOrDefault(i => MenuWords.About(i) == MenuWords.DeadMachineLine && ModWorldObjects.IsKnown(i.Key));
            var works = Catalogue.Tab("house").FirstOrDefault(i => i.Group == "House and shop doors" && i.Kind == 'S' && !i.Looks && MenuWords.About(i) == null
                && ModWorldObjects.IsKnown(i.Key));
            if (looks == null || works == null) { Check("runb menu: there is one of each kind to show", false); yield break; }
            foreach (int count in new[] { 1, 2, 4 })
            {
                var players = new List<ModPlayer>();
                if (count == 1) players.Add(Player(0));
                else yield return RunbPlayers(count, _field, players);
                if (players.Count < count) continue;
                foreach (var (item, line, what) in new[] { (works, MenuWords.Measures(works), "stays"), (looks, MenuWords.DeadMachineLine, "looks") })
                {
                    foreach (var x in players)
                    {
                        if (!Flying(x)) { var b = new Outcome(); yield return Begin(x, b); }
                        BuildMenu.Open(x);
                    }
                    yield return Wait(1.5f);
                    foreach (var x in players)
                        if (KitProbe.Window(x) != null) KitProbe.Window(x).TabId = item.Tab;
                    yield return Wait(3f);
                    foreach (var x in players) KitProbe.Focus(x, item.Name);
                    yield return Wait(1f);
                    // This window says it on a line at the focused row, not in the bottom band.
                    var said = players.Select(x => KitProbe.Rows(x).FirstOrDefault(r => r.Focused)?.Help ?? "-").ToArray();
                    Check($"runb menu, {count} player(s): under '{item.Name}' it says '{line}'", said.All(s => s.EndsWith(line, StringComparison.Ordinal) || s.EndsWith(line + ".", StringComparison.Ordinal)), string.Join(" | ", said));
                    Info($"[runb] tab bar, {count} player(s): '{KitProbe.TabStrip(players[0])}', folded '{KitProbe.StripFolded(players[0])}'");
                    yield return Shot($"runb-ui-tabs-{count}p-{what}");
                    foreach (var x in players) KitProbe.Window(x)?.Close();
                    yield return Frames(8);
                }
                foreach (var x in players) BuildMode.CameraOf(x)?.Stop();
                yield return Wait(0.5f);
            }
            yield return DropJoinedPlayers();
        }
    }
}
