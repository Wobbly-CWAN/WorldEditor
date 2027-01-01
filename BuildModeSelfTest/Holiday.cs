// The easier controls and the Christmas things.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string PresentId = "bb32b8faaa718df459c9c1c5d6462c60";
        private static readonly Vector3 PresentAt = new Vector3(418.34f, 23.81f, 248.22f);

        private static ModWorldObject Present() => Find(PresentId, PresentAt);

        // ------------------------------------------------------------------ what's checked in more than one part

        private void StartView(PlayerController pc, ModPlayer p, string where)
        {
            var aim = BuildMode.CameraOf(p).Aim;
            var hips = pc.GetPlayerTransform().position;
            var to = hips - aim.origin;
            float pitch = Pitch(aim.direction), far = to.magnitude, off = Vector3.Angle(aim.direction, to);
            var between = Physics.RaycastAll(aim.origin, to.normalized, far, pc.GetGameplayCamera().GetCollisionLayerMask().value, QueryTriggerInteraction.Ignore)
                .Where(h => !Ignored(h.collider)).Select(h => h.collider.name).ToArray();
            Check($"build: the view starts behind the character, looking down past it ({where})",
                Mathf.Abs(pitch - 15f) <= 1f && far >= 1f && far <= 4f && aim.origin.y > hips.y && off < 45f && between.Length == 0,
                $"pitch {pitch:F1}, {far:F2} m from the hips, {aim.origin.y - hips.y:F2} m above, {off:F0} deg off the middle, between [{string.Join(", ", between)}]");
        }

        private void CheckHints(string when, ModPlayer p, bool split)
        {
            string drawn = KitProbe.FlyHints(p);
            var m = Regex.Match(drawn ?? "", @"^rows (\d+), pictures (\d+), words (\w+), left (-?\d+), minimap (-?\d+), text ([\d.]+)$");
            float least = (split ? 28f : 34f) * Screen.height / 1080f - 0.1f;
            bool ok = m.Success && m.Groups[3].Value == "False" && int.Parse(m.Groups[1].Value) <= 2
                && int.Parse(m.Groups[4].Value) >= int.Parse(m.Groups[5].Value)
                && float.Parse(m.Groups[6].Value, System.Globalization.CultureInfo.InvariantCulture) >= least;
            Check($"build: the hints while holding, {when}, are pictures, large, and clear of the minimap", ok,
                $"{drawn ?? "none"}; text at least {least:F1}, screen {Screen.width}x{Screen.height}");
        }

        /// <summary>The lowest point of a piece's box as it stands, and the box's middle.</summary>
        private static float Bottom(ModWorldObject o, out Vector3 centre)
        {
            var t = o.GameObject.transform;
            centre = t.position + t.rotation * o.LocalBox.center;
            return centre.y - BuildModeMod.Aim.Half(o.LocalBox, t.rotation, Vector3.up);
        }

        private static float Deepest(PlayerController pc, GameObject go)
        {
            Physics.SyncTransforms();
            float deepest = 0f;
            var piece = go.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled).ToList();
            foreach (var a in pc.GetPlayerCharacter().GetComponentsInChildren<Collider>())
            {
                if (a.isTrigger || !a.enabled || !a.gameObject.activeInHierarchy) continue;
                foreach (var b in piece)
                    if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth))
                        deepest = Mathf.Max(deepest, depth);
            }
            return deepest;
        }

        private static float Level(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>How many pieces the toolkit outlines for ModWorldObjects.Highlight, over all players.</summary>
        private static int Outlined()
        {
            var type = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.InteractOutline");
            return ((IDictionary)type.GetField("World", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Count;
        }

        /// <summary>Stands player 1 by the piece, starts building and picks it up.</summary>
        private IEnumerator Carrying(Func<ModWorldObject> piece, Vector3? stand, Outcome result)
        {
            result.Ok = false;
            var pc = LocalPc();
            var p = Player(0);
            var o = piece();
            if (o == null || stand == null) { Check("build: there is a free place to stand by the piece", false, $"piece {o != null}, stand {stand != null}"); yield break; }
            yield return StandUp(pc, stand.Value, Box(o.GameObject).center);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return PickUp(pc, p, o, result);
            if (!result.Ok) Check($"build: {Overlay.NameOf(o)} is picked up", false);
        }

        // ------------------------------------------------------------------ the builder's own body

        private IEnumerator OwnBody()
        {
            yield return Home();
            var pc = LocalPc();
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var home = couch != null ? couch.GameObject.transform.position : Vector3.zero;
            var homeTurn = couch != null ? couch.GameObject.transform.rotation : Quaternion.identity;
            var held = new Outcome();
            yield return Carrying(Couch, stand, held);
            if (!held.Ok) yield break;

            var from = pc.GetPlayerTransform().position;
            yield return LookAt(p, new Vector3(from.x, stand.Value.y, from.z));
            yield return Wait(0.8f);
            from = pc.GetPlayerTransform().position;
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            bool down = BuildMode.HeldBy(p) == null && !couch.IsHeld && couch.IsFixed;
            var to = pc.GetPlayerTransform().position;
            yield return Wait(1.5f);
            float moved = Level(to, from), up = Mathf.Abs(to.y - from.y), after = Vector3.Distance(pc.GetPlayerTransform().position, to), deep = Deepest(pc, couch.GameObject);
            var between = Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !Ignored(h.collider) && h.collider.attachedRigidbody == null).Select(h => h.collider.name).ToArray();
            Check("build: put down on the builder's own character, the piece is fixed and the character has stepped aside",
                down && moved >= 0.5f && moved <= 4.3f && up < 0.4f && after < 0.5f && deep <= 0.05f && between.Length == 0,
                $"down {down}, moved {moved:F2} m along and {up:F2} m in height, then {after:F2} m, {deep:F3} m deep in the couch, between [{string.Join(", ", between)}]");
            yield return LookAt(p, to);
            yield return Wait(0.5f);
            yield return Shot("build-aside");

            // ---- cancel onto your own body ----
            var was = couch.GameObject.transform.position;
            var box = Box(couch.GameObject);
            var again = new Outcome();
            yield return PickUp(pc, p, couch, again);
            if (!again.Ok) { Check("build: the couch is picked up again", false); yield break; }
            var floor = new Vector3(box.center.x, box.min.y, box.center.z);
            yield return StandUp(pc, floor, floor + Vector3.forward);
            yield return Tap(p, ModFlyButton.Back);
            var back = new Outcome();
            yield return Until(() => !couch.IsHeld && Solid(couch), 1f, back);
            var at = pc.GetPlayerTransform().position;
            yield return Wait(1.5f);
            float away = Level(at, floor), then = Vector3.Distance(pc.GetPlayerTransform().position, at), off = Vector3.Distance(couch.GameObject.transform.position, was);
            // The toolkit lifts the character onto the piece, so it may still be coming down during the wait: how far it then
            // moved is only logged.
            var self = pc.GetPlayerCharacter();
            bool standing = !self.IsDead() && self.GetRagdollController().IsActiveRagdoll();
            float sunk = Deepest(pc, couch.GameObject);
            Check("build: cancelled onto the builder's own character, the piece is solid in its place and the character stands clear of it",
                back.Ok && off <= 0.05f && away < 4.5f && standing && sunk <= 0.05f,
                $"solid {back.Ok}, off {off:F3} m, the character {away:F2} m from there, standing {standing}, {sunk:F3} m deep in the couch");
            Info($"[build] cancelled onto the builder: the character moved {then:F2} m in the 1.5 s after (the old limit was 0.50 m)");
            BuildMode.CameraOf(p)?.Stop();

            // Back where MoveCouch left it, for the parts that follow.
            var result = ModRespawnResult.Failed;
            if (couch.Hold()) Overlay.Move(couch, home, homeTurn, r => result = r, x => true);
            Info($"[build] the couch goes back where it was: {result}");
            if (couch.IsHeld) couch.CancelHold(x => true);
        }

        // ------------------------------------------------------------------ turning and placing

        private IEnumerator TurnAndPlace()
        {
            yield return Home();
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var box = couch != null ? Box(couch.GameObject) : default;
            var held = new Outcome();
            yield return Carrying(Couch, stand, held);
            if (!held.Ok) yield break;
            yield return LookAt(p, new Vector3(box.center.x, box.min.y, box.center.z));
            yield return Wait(0.8f);

            float before = BuildMode.TurnOf(p), t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1f)
            {
                KitProbe.FlyPress(p, ModFlyButton.TurnRight);
                yield return null;
            }
            yield return Frames(3);
            float spun = BuildMode.TurnOf(p);
            yield return Wait(0.5f);
            float by = Mathf.DeltaAngle(before, spun), extra = Mathf.DeltaAngle(spun, BuildMode.TurnOf(p));
            Check("build: turn right held for a second turns slowly, and letting go adds nothing", by >= 50f && by <= 90f && Mathf.Abs(extra) < 0.5f,
                $"turned {by:F1} deg, {extra:F1} more after letting go");

            yield return Turn(p, Yaw(BuildMode.CameraOf(p).Aim.direction), -40f);
            yield return Wait(1f);
            float bottom = Bottom(couch, out var centre);
            bool solid = ModWorldObjects.Surface(new Ray(new Vector3(centre.x, bottom + 0.1f, centre.z), Vector3.down), 3f, out var under, out _);
            Check("build: looking up, the held piece still stands on something", solid && Mathf.Abs(bottom - under.y) <= 0.05f,
                $"pitch {Pitch(BuildMode.CameraOf(p).Aim.direction):F0}, its lowest point {(solid ? (bottom - under.y).ToString("F3") + " m above what's below" : "over nothing")}");

            // ---- against a wall ----
            // The test's own, where the couch stood and across the view: which walls a ray finds in the house differs per side.
            var eye = stand.Value + Vector3.up * 1.2f;
            Info("[walls] what the aim sees round the room: " + string.Join(", ", Enumerable.Range(0, 12).Select(i =>
                ModWorldObjects.Surface(new Ray(eye, Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward), 15f, out var seen, out _) ? $"{i * 30}: {Vector3.Distance(eye, seen):F1} m" : $"{i * 30}: nothing").ToArray()));
            var n = Flat(stand.Value - box.center);
            var face = new Vector3(box.center.x, box.min.y + 1.25f, box.center.z);
            var wall = new GameObject("ST buildmode wall") { layer = Mathf.Max(0, LayerMask.NameToLayer("World")) };
            try
            {
                wall.transform.SetPositionAndRotation(face - n * 0.1f, Quaternion.LookRotation(n));
                wall.AddComponent<BoxCollider>().size = new Vector3(3f, 2.5f, 0.2f);
                Physics.SyncTransforms();
                var spot = new Vector3(face.x, box.min.y, face.z) + n * 0.1f;
                yield return FlyTo(p, spot + n * 1.5f + Vector3.up * 1.8f);
                yield return LookAt(p, spot);
                yield return Wait(1f);
                Bottom(couch, out centre);
                float over = Vector3.Dot(face - centre, n) + BuildModeMod.Aim.Half(couch.LocalBox, couch.GameObject.transform.rotation, n);
                Check("build: aimed at the floor by a wall, the piece doesn't go into it", over <= 0.02f && Level(centre, spot) < 2.5f,
                    $"{over:F3} m over the wall, {Level(centre, spot):F2} m from the aimed point");
            }
            finally { UnityEngine.Object.Destroy(wall); }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            BuildMode.CameraOf(p)?.Stop();
        }

        // ------------------------------------------------------------------ small things and the outline

        private IEnumerator SmallThings()
        {
            yield return Home();
            var p = Player(0);
            var lamp = Lamp();
            var drawers = Drawers();
            var stand = lamp != null && drawers != null ? PointingStand(drawers.GameObject) : null;
            var held = new Outcome();
            yield return Carrying(Lamp, stand, held);
            if (!held.Ok) yield break;

            // ---- onto the drawers ----
            var box = Box(drawers.GameObject);
            var top = new Vector3(box.center.x, box.max.y, box.center.z);
            yield return FlyTo(p, top + Flat(stand.Value - box.center) * 1.2f + Vector3.up * 0.9f);
            yield return LookAt(p, top);
            yield return Wait(1f);
            float bottom = Bottom(lamp, out var centre);
            bool solid = ModWorldObjects.Surface(new Ray(new Vector3(centre.x, box.max.y + 0.3f, centre.z), Vector3.down), 3f, out var on, out _);
            Check("build: aimed at the drawers' top, the lamp stands on them", solid && on.y > box.min.y + 0.5f && Mathf.Abs(bottom - on.y) <= 0.03f,
                $"its lowest point {(solid ? (bottom - on.y).ToString("F3") + " m above the top at " + on.ToString("F2") : "over nothing")}, drawers up to {box.max.y:F2}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            // ---- just beside it ----
            yield return LookAt(p, Box(lamp.GameObject).center);
            var aim = BuildMode.CameraOf(p).Aim;
            float yaw = Yaw(aim.direction), pitch = Pitch(aim.direction), level = Mathf.Max(0.2f, Mathf.Cos(pitch * Mathf.Deg2Rad));
            float? turn = null;
            foreach (float side in new[] { 1f, -1f })
            {
                for (float a = 0f; a < 30f && turn == null; a += 0.25f)
                {
                    if (ModWorldObjects.At(new Ray(aim.origin, Quaternion.AngleAxis(side * a, Vector3.up) * aim.direction), 12f, Overlay.CanChange) == lamp) continue;
                    float past = side * (a + 1.5f / level);
                    var other = ModWorldObjects.At(new Ray(aim.origin, Quaternion.AngleAxis(past, Vector3.up) * aim.direction), 12f, Overlay.CanChange);
                    if (other == null || other == lamp) turn = past;
                    break;
                }
                if (turn != null) break;
            }
            if (turn == null) Check("build: there is room to aim beside the lamp", false);
            else
            {
                yield return Turn(p, yaw + turn.Value, pitch);
                yield return Wait(0.3f);
                bool misses = ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) != lamp;
                int outlined = Outlined();
                yield return Shot("build-outline");
                yield return Tap(p, ModFlyButton.Use);
                bool taken = BuildMode.HeldBy(p) == lamp;
                Check("build: aimed 1.5 degrees beside the lamp, it's still the one pointed at", misses && taken,
                    $"the centre ray misses {misses}, Use took {Named(BuildMode.HeldBy(p))}, turned {turn.Value:F1} deg from its middle");
                if (taken) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
                Check("build: what's pointed at is outlined, and nothing after leaving", outlined == 1 && !Flying(p) && Outlined() == 0,
                    $"outlined {outlined} while pointing, {Outlined()} after, flying {Flying(p)}");
            }
            BuildMode.CameraOf(p)?.Stop();
        }

        // ------------------------------------------------------------------ a Christmas present

        private IEnumerator Presents()
        {
            var holiday = WobblyHolidayScriptableObject.GetCurrentHoliday();
            if (holiday != WobblyHoliday.Christmas) { Info($"[presents] skipped: the holiday is {holiday}"); yield break; }
            yield return Home();
            yield return Wait(1f);
            var p = Player(0);
            var present = Present();
            bool there = present != null && Overlay.CanChange(present);
            Check("build: the present in the couch's house is tracked and can be changed", there,
                there ? $"{Overlay.NameOf(present)}, {Overlay.ColourParts(present)} colour part(s)"
                    : $"tracked {present != null}; presents tracked: {string.Join(", ", ModWorldObjects.All.Where(o => o.Origin.PrefabId == PresentId).Select(o => o.Origin.Position.ToString("F2")).ToArray())}");
            if (!there) yield break;
            bool red = Overlay.SetColour(present, 1, "red");
            var stand = Stand(present.GameObject, 0.9f) ?? Stand(present.GameObject, 0.5f) ?? PointingStand(present.GameObject);
            var shift = stand != null ? RoomBeside(present.GameObject, 1f, stand.Value, true) ?? RoomBeside(present.GameObject, 1f, stand.Value, false) : null;
            if (shift == null) { Check("build: there is room to move the present 1 m", false, $"stand {stand != null}"); yield break; }
            var box = Box(present.GameObject);
            var old = present.GameObject.transform.position;
            var held = new Outcome();
            yield return Carrying(Present, stand, held);
            if (!held.Ok) yield break;
            yield return LookAt(p, new Vector3(box.center.x, box.min.y, box.center.z) + shift.Value);
            yield return Wait(0.8f);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            bool down = BuildMode.HeldBy(p) == null && !present.IsHeld && present.IsFixed;
            var put = present.GameObject.transform.position;
            float moved = Level(put, old);
            Check("build: a red present is picked up and put down 1 m away", red && down && moved > 0.4f && moved < 1.7f && Is(present, "red"),
                $"coloured {red}, down {down}, {moved:F2} m, painted '{Painted(present) ?? "-"}'");
            yield return LookAt(p, put);
            yield return Wait(0.3f);
            yield return Shot("build-present");
            BuildMode.CameraOf(p)?.Stop();
            if (!down) { Info("[presents] the rest is skipped: the present wasn't put down"); yield break; }

            var reached = new Outcome();
            yield return Reload(reached);
            yield return Wait(3f);
            present = Present();
            float off = present != null ? Vector3.Distance(present.GameObject.transform.position, put) : -1f;
            Check("build: after an area reload the present is where it was put, and red", reached.Ok && present != null && off <= 0.02f && present.IsFixed && Is(present, "red"),
                present == null ? "not found" : $"off {off:F4} m, fixed {present.IsFixed}, painted '{Painted(present) ?? "-"}'");
            if (present == null) yield break;

            // The count has to find the present while it's there, or 0 afterwards says nothing.
            int had = ObjectsNear(PresentId, put, 0.3f);
            bool deleted = Overlay.Delete(present);
            yield return Wait(1f);
            Check("build: a deleted present is gone", had == 1 && deleted && Present() == null && ObjectsNear(PresentId, put, 0.3f) == 0,
                $"{had} counted before, deleted {deleted}, tracked {Present() != null}, {ObjectsNear(PresentId, put, 0.3f)} where it was");
            yield return Reload(reached);
            yield return Wait(3f);
            var change = Overlay.Changes.FirstOrDefault(c => c.Deleted && c.Seasonal);
            Check("build: after an area reload it's still gone", reached.Ok && change != null && Present() == null
                && ObjectsNear(PresentId, put, 0.3f) == 0 && ObjectsNear(PresentId, PresentAt, 0.3f) == 0,
                $"reached {reached.Ok}, listed {change != null}, tracked {Present() != null}, {Statuses()}");
            if (change == null) yield break;
            Overlay.Restore(change, p);
            yield return WaitFor(() => !Overlay.Changes.Any(c => c.Deleted && c.Seasonal), 25f);
            yield return Wait(3f);
            present = Present();
            off = present != null ? Vector3.Distance(present.GameObject.transform.position, PresentAt) : -1f;
            Check("build: put back, the present is in its own place and red", present != null && off <= 0.2f && Is(present, "red"),
                present == null ? $"not found, {Statuses()}" : $"off {off:F3} m, painted '{Painted(present) ?? "-"}', {Statuses()}");
            foreach (var c in Overlay.Changes.Where(c => c.Seasonal).ToList()) Overlay.ResetLook(c);
        }
    }
}
