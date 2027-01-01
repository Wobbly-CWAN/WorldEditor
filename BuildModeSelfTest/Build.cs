// Build mode. Buttons, look and movement go through the toolkit's fly input
// seam (KitProbe.FlyPress, FlyMove); reflection only breaks the camera on purpose (test 10).
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private IEnumerator BuildChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            var walking = new Harmony("cwan.buildmodeselftest.walk");
            try
            {
                walking.Patch(AccessTools.Method(AccessTools.TypeByName("Rewired.Player"), "GetAxis", new[] { typeof(int) }),
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(Walk)));
                yield return Guard("build: a clean world", CleanWorld(), 400f);
                yield return Guard("build: flying over open ground", FlyLevel(), 200f);
                yield return Guard("build: a wall, and leaving", Wall(), 300f);
                yield return Guard("build: move a couch", MoveCouch(), 400f);
                yield return Guard("build: the builder's own body", OwnBody(), 300f);
                yield return Guard("build: turning and placing", TurnAndPlace(), 300f);
                yield return Guard("build: cancel a loose piece, and let loose", LoosePiece(), 300f);
                yield return Guard("build: aiming at small things", SmallThings(), 300f);
                yield return Guard("build: a Christmas present", Presents(), 500f);
                yield return Guard("build: the Christmas trees", Trees(), 2400f);
                yield return Guard("build: new furniture", NewPieceChecks(), 2400f);
                yield return Guard("build: the square's border", Border(), 200f);
                yield return Guard("build: two players", TwoPlayers(), 500f);
                yield return DropJoinedPlayers();
                yield return Guard("build: death and an error while holding", Endings(), 400f);
                // Last: it changes a mesh of the world.
            }
            finally
            {
                _walker = null;
                walking.UnpatchSelf();
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
                ModWorldObjects.Appeared -= count;
            }
        }

        // ------------------------------------------------------------------ input

        private static object _walker;   // the Rewired player that walks
        private static int _vertical;
        private static float _walk;

        private static void Walk(object __instance, int __0, ref float __result)
        {
            if (_walker != null && __0 == _vertical && IdOf(__instance) == IdOf(_walker)) __result = _walk;
        }

        // By id: on Game Pass two wrappers of one player aren't Equals.
        private static int IdOf(object rewiredPlayer) => (int)AccessTools.Property(rewiredPlayer.GetType(), "id").GetValue(rewiredPlayer, null);

        private static IEnumerator Tap(ModPlayer p, ModFlyButton button)
        {
            yield return Frames(3);
            KitProbe.FlyPress(p, button);
            yield return Frames(4);
        }

        /// <summary>
        /// Looks each frame, 0.7 s unless told longer, whether the line was on screen at all: a message with no end time, as a script's
        /// status, can take its place at once. Start it in the frame of the press.
        /// </summary>
        private static IEnumerator Seeing(string line, Outcome seen, float seconds = 0.7f)
        {
            seen.Ok = false;
            float from = Time.realtimeSinceStartup;
            for (int frame = 0; frame < 4 || Time.realtimeSinceStartup - from < seconds; frame++)
            {
                if (NotifyText(LocalPc(), "Upper center") == line) seen.Ok = true;
                yield return null;
            }
        }

        /// <summary><see cref="Tap"/>, watching for the line from the press on.</summary>
        private static IEnumerator TapSeeing(ModPlayer p, ModFlyButton button, string line, Outcome seen)
        {
            yield return Frames(3);
            KitProbe.FlyPress(p, button);
            yield return Seeing(line, seen);
        }

        private static Vector3 CameraAt(ModPlayer p) => BuildMode.CameraOf(p).Aim.origin;

        /// <summary>The game's own camera is where the fly camera says, and its focus is off. Ask while it stands still.</summary>
        private static bool Taken(PlayerController pc, ModPlayer p, out string detail)
        {
            var aim = BuildMode.CameraOf(p).Aim;
            var t = pc.GetGameplayCamera().GetCamera().transform;
            var focus = pc.GetGameplayCamera().GetCameraFocus();
            float off = Vector3.Distance(t.position, aim.origin), angle = Vector3.Angle(t.forward, aim.direction);
            detail = $"game camera {off:F3} m and {angle:F2} deg off, focus {(focus != null ? focus.enabled.ToString() : "none")}";
            return off < 0.05f && angle < 1f && (focus == null || !focus.enabled);
        }

        private static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        private static float Pitch(Vector3 d) => -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        private static IEnumerator Turn(ModPlayer p, float yaw, float pitch)
        {
            var camera = BuildMode.CameraOf(p);
            if (camera == null) yield break;
            var d = camera.Aim.direction;
            KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(d), yaw) / 5f, -(pitch - Pitch(d)) / 5f));
            yield return Frames(3);
        }

        private static IEnumerator LookAt(ModPlayer p, Vector3 point)
        {
            var camera = BuildMode.CameraOf(p);
            if (camera == null) yield break;
            var d = point - camera.Aim.origin;
            yield return Turn(p, Yaw(d), Pitch(d));
        }

        /// <summary>Waits so long on the game's clock, which lags on a slow PC; no longer than <paramref name="most"/> real seconds.</summary>
        private static IEnumerator GameWait(float seconds, float most)
        {
            float t0 = Time.time, r0 = Time.realtimeSinceStartup;
            while (Time.time - t0 < seconds && Time.realtimeSinceStartup - r0 < most) yield return null;
        }

        /// <summary>Feeds movement until the camera is there, or the time is up (a wall may be in the way).</summary>
        private static IEnumerator FlyTo(ModPlayer p, Vector3 target, float limit = 6f,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            // On the game's clock, which the camera flies by; three times that in real seconds at most.
            float t0 = Time.time, r0 = Time.realtimeSinceStartup;
            // A long way takes longer than the usual limit at the camera's 5 m/s: the time grows with it, so that only
            // something in the way ends a flight short.
            var first = BuildMode.CameraOf(p);
            float way = first == null ? 0f : Vector3.Distance(first.Aim.origin, target);
            limit = Mathf.Max(limit, way / 5f + 2f);
            while (BuildMode.CameraOf(p) != null && Time.time - t0 < limit && Time.realtimeSinceStartup - r0 < limit * 3f)
            {
                var camera = BuildMode.CameraOf(p);
                var d = target - camera.Aim.origin;
                if (d.magnitude < 0.15f) break;
                var local = Quaternion.Euler(0f, -Yaw(camera.Aim.direction), 0f) * d;
                var flat = new Vector2(local.x, local.z);
                if (flat.magnitude > 1f) flat.Normalize();
                KitProbe.FlyMove(p, new Vector3(flat.x, Mathf.Clamp(local.y, -1f, 1f), flat.y), Vector2.zero);
                yield return null;
            }
            var end = BuildMode.CameraOf(p);
            float left = end == null ? 0f : Vector3.Distance(end.Aim.origin, target);
            if (left >= 0.15f)
            {
                Info($"[fly] gave up {left:F1} m short of a way of {way:F1} m ({who}:{line})");
                if (left > 1f) _flyShort.Add($"{left:F1} m in {who}:{line}");
            }
            yield return Wait(0.3f);
        }

        // Where a flight ended over 1 m short: whatever was looked at from there was looked at from somewhere else.
        private static readonly System.Collections.Generic.List<string> _flyShort = new System.Collections.Generic.List<string>();

        // ------------------------------------------------------------------ helpers

        private static bool Solid(ModWorldObject o) =>
            o != null && o.IsValid && o.GameObject.GetComponentsInChildren<Collider>().Any(c => !c.isTrigger && c.enabled);

        private static bool Flying(ModPlayer p) => BuildMode.CameraOf(p)?.Active == true;

        /// <summary>
        /// As FreeShift, but the free one farthest from where the player stands. With <paramref name="clear"/>, none that would
        /// bring the piece within 0.7 m of them.
        /// </summary>
        private static Vector3? RoomBeside(GameObject go, float length, Vector3 player, bool clear)
        {
            var box = Box(go);
            var half = box.extents - new Vector3(0.05f, 0.1f, 0.05f);
            Vector3? best = null;
            for (int i = 0; i < 8; i++)
            {
                var shift = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * length;
                if (Physics.OverlapBox(box.center + shift + Vector3.up * 0.1f, half, Quaternion.identity, _mask, QueryTriggerInteraction.Ignore)
                        .Any(c => !Ignored(c) && !c.transform.IsChildOf(go.transform))) continue;
                var at = box.center + shift;
                if (clear && Mathf.Abs(player.x - at.x) <= box.extents.x + 0.7f && Mathf.Abs(player.z - at.z) <= box.extents.z + 0.7f) continue;
                if (best == null || Vector3.Distance(box.center + shift, player) > Vector3.Distance(box.center + best.Value, player)) best = shift;
            }
            return best;
        }

        private static IEnumerator StandUp(PlayerController pc, Vector3 at, Vector3 lookAt)
        {
            var there = new Outcome();
            yield return WaitCharacter(pc, there);
            if (!there.Ok) { Check("a player to stand up has a character", false); yield break; }
            var chr = pc.GetPlayerCharacter();
            chr.GetRagdollController().Wakeup(true);
            var f = Flat(lookAt - at);
            chr.SetPlayerPositionAndRotation(at + Vector3.up * 0.15f, f == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(f), true);
            yield return Wait(1.5f);
        }

        private static IEnumerator Begin(ModPlayer p, Outcome result)
        {
            BuildMode.Start(p);
            yield return Wait(0.6f);
            result.Ok = Flying(p);
            if (!result.Ok) Check("build: flying starts", false, $"WhyNot {Overlay.WhyNot ?? "-"}, seated {p.IsSeated}, dead {p.IsDead}");
        }

        /// <summary>Aims at the piece, from nearer the player's head when something hides it from where the camera is, and presses Use.</summary>
        private static IEnumerator PickUp(PlayerController pc, ModPlayer p, ModWorldObject piece, Outcome result)
        {
            result.Ok = false;
            var centre = Box(piece.GameObject).center;
            yield return LookAt(p, centre);
            if (!Flying(p)) yield break;
            if (ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) != piece)
            {
                // The height PointingStand checked, or level with a piece that stands higher (the lamp on the drawers).
                var hips = pc.GetPlayerTransform().position;
                yield return FlyTo(p, hips + Vector3.up * Mathf.Max(0.4f, centre.y - hips.y));
                yield return LookAt(p, centre);
            }
            yield return Wait(0.3f);
            var seen = Flying(p) ? ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) : null;
            yield return Tap(p, ModFlyButton.Use);
            result.Ok = BuildMode.HeldBy(p) == piece && piece.IsHeld;
            Info($"[build] pick up {Overlay.NameOf(piece)}: held {result.Ok}; pointed at {Named(seen)}; camera {(Flying(p) ? CameraAt(p).ToString("F2") : "-")}");
        }

        /// <summary>Test 6: everything the camera took is back, and the player can walk.</summary>
        private IEnumerator GivenBack(PlayerController pc, string when)
        {
            var camera = pc.GetGameplayCamera();
            var focus = camera.GetCameraFocus();
            var input = pc.GetPlayerControllerInputManager();
            var near = new Outcome();
            yield return Until(() => Vector3.Distance(camera.transform.position, pc.GetPlayerTransform().position) <= 10f, 2f, near);
            Check($"{when}: the camera follows the character again, and movement and interaction are on",
                focus != null && focus.enabled && input.IsGameplayInputEnabled() && pc.GetPlayerControllerInteractor().IsInteractorEnabled() && near.Ok,
                $"focus {(focus != null ? focus.enabled.ToString() : "none")}, input {input.IsGameplayInputEnabled()}, interactor {pc.GetPlayerControllerInteractor().IsInteractorEnabled()}, "
                + $"camera {Vector3.Distance(camera.transform.position, pc.GetPlayerTransform().position):F1} m away");
            pc.GetPlayerCharacter().GetRagdollController().Wakeup(true);
            yield return Wait(1.5f);
            var mapping = AccessTools.Property(AccessTools.TypeByName("Rewired.ReInput"), "mapping").GetValue(null, null);
            _vertical = (int)AccessTools.Method(mapping.GetType(), "GetActionId", new[] { typeof(string) }).Invoke(mapping, new object[] { "Vertical" });
            var cameraFrom = camera.transform.position;
            float moved = 0f;
            foreach (float way in new[] { 1f, -1f })
            {
                var from = pc.GetPlayerTransform().position;
                _walk = way;
                _walker = AccessTools.Method(input.GetType(), "GetRewiredPlayer").Invoke(input, null);
                yield return Wait(1.5f);
                _walker = null;
                var step = pc.GetPlayerTransform().position - from;
                step.y = 0f;
                moved = Mathf.Max(moved, step.magnitude);
                if (moved > 0.5f) break;
            }
            float followed = Vector3.Distance(camera.transform.position, cameraFrom);
            Check($"{when}: walking moves the character, and the camera goes along", moved > 0.5f && followed > 0.05f, $"character {moved:F2} m, camera {followed:F2} m");
        }

        private IEnumerator Home()
        {
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            ModMenu.Close(p);
            yield return Wait(0.3f);
            if (Couch() == null || Vector3.Distance(LocalPc().GetPlayerTransform().position, CouchAt) > 8f) yield return GoHome(new Outcome());
        }

        private IEnumerator Reload(Outcome result)
        {
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), result);
            if (result.Ok) yield return GoHome(result);
        }

        // ------------------------------------------------------------------ the parts

        private IEnumerator CleanWorld()
        {
            yield return Home();
            foreach (var c in Overlay.Changes.ToList())
            {
                Overlay.ResetLook(c);
                Overlay.Restore(c);
            }
            yield return Wait(3f);
            var reached = new Outcome();
            yield return Reload(reached);
            Check("build: starts with no changes, at the furniture's own places", reached.Ok && Overlay.Changes.Count == 0 && Couch() != null && Drawers() != null && Lamp() != null,
                $"reached {reached.Ok}, {Statuses()}, couch {Couch() != null}, drawers {Drawers() != null}, lamp {Lamp() != null}");
        }

        private IEnumerator FlyLevel()
        {
            var reached = new Outcome();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
            if (!reached.Ok) { Check("build: open ground is reached", false, reached.Detail); yield break; }
            var pc = LocalPc();
            var p = Player(0);
            yield return StandUp(pc, pc.GetPlayerTransform().position - Vector3.up * HipsUp, pc.GetPlayerTransform().position + Vector3.forward);
            var there = pc.GetPlayerTransform().position;
            Face(0, there + Vector3.forward, 60f);
            yield return Wait(1f);
            ModMenu.Open(p);
            yield return Wait(0.8f);
            bool pressed = KitProbe.OpenEntry(p, "Build mode");
            yield return Wait(1.5f);
            Check("build: 'Build mode' closes the menu and the camera takes off", pressed && !ModMenu.IsOpen(p) && Flying(p),
                $"pressed {pressed}, menu open {ModMenu.IsOpen(p)}, flying {Flying(p)}");
            if (!Flying(p)) yield break;
            StartView(pc, p, "outdoors");
            yield return Turn(p, Yaw(BuildMode.CameraOf(p).Aim.direction), 60f);
            yield return Wait(0.5f);
            var camera = CameraAt(p);
            var body = pc.GetPlayerTransform().position;
            float looking = Pitch(BuildMode.CameraOf(p).Aim.direction), t0 = Time.realtimeSinceStartup, slowest = 0f;
            int frames = 0;
            // By distance, not time: a slow frame moves the camera at most 0.25 m.
            while (Level(CameraAt(p), camera) <= 3f && Time.realtimeSinceStartup - t0 < 5f)
            {
                KitProbe.FlyMove(p, Vector3.forward, Vector2.zero);
                yield return null;
                frames++;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            }
            float took = Time.realtimeSinceStartup - t0;
            yield return Wait(0.3f);
            var way = CameraAt(p) - camera;
            float walked = Vector3.Distance(pc.GetPlayerTransform().position, body);
            Check("build: flying forward while looking down stays level, and the character stays put",
                Mathf.Abs(looking - 60f) < 2f && Mathf.Abs(way.y) < 0.05f && new Vector2(way.x, way.z).magnitude > 3f && walked < 0.3f,
                $"pitch {looking:F1}, height {way.y:F3} m, flew {new Vector2(way.x, way.z).magnitude:F2} m, body {walked:F3} m; {took:F2} s, {frames} frames, slowest {slowest * 1000f:F0} ms");
            bool taken = Taken(pc, p, out var where);
            Check("build: the game's camera is where the fly camera is", taken, where);
            yield return Shot("build-keys");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator Wall()
        {
            yield return Home();
            var pc = LocalPc();
            var p = Player(0);
            int mask = pc.GetGameplayCamera().GetCollisionLayerMask().value;
            Vector3 at = default, stand = default;
            RaycastHit wall = default;
            bool found = false;
            for (float r = 8f; r <= 24f && !found; r += 2f)
                for (int a = 0; a < 16 && !found; a++)
                {
                    var side = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r;
                    var ground = Ground(CouchAt.x + side.x, CouchAt.z + side.z);
                    if (ground == null || Mathf.Abs(ground.Value.y - CouchAt.y) > 1.5f) continue;
                    var eye = ground.Value + Vector3.up * 1.6f;
                    if (Physics.Raycast(eye, Vector3.up, 30f, mask, QueryTriggerInteraction.Ignore)
                        || Physics.CheckSphere(eye, 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                    for (int b = 0; b < 36 && !found; b++)
                    {
                        var dir = Quaternion.Euler(0f, b * 10f, 0f) * Vector3.forward;
                        if (!Physics.Raycast(eye, dir, out var hit, 6f, mask, QueryTriggerInteraction.Ignore)
                            || hit.distance < 2f || Mathf.Abs(hit.normal.y) > 0.2f || Vector3.Dot(hit.normal, -dir) < 0.95f) continue;
                        if (!Physics.SphereCast(eye, 0.25f, dir, out var swept, 6f, mask, QueryTriggerInteraction.Ignore)
                            || swept.distance < hit.distance - 0.6f) continue;
                        stand = ground.Value;
                        at = eye;
                        wall = hit;
                        found = true;
                    }
                }
            if (!found) { Check("build: an outdoor wall is found near the couch's house", false); yield break; }
            yield return StandUp(pc, stand, wall.point);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, at);
            yield return Turn(p, Yaw(-wall.normal), 0f);
            var start = CameraAt(p);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f)
            {
                KitProbe.FlyMove(p, Vector3.forward, Vector2.zero);
                yield return null;
            }
            float moved = Vector3.Distance(CameraAt(p), start), off = Vector3.Dot(CameraAt(p) - wall.point, wall.normal);
            Check("build: the camera flies up to a wall and stops short of it", moved >= 1f && off >= 0.2f && off <= 0.5f,
                $"moved {moved:F2} m, {off:F2} m off the wall ({wall.collider.name}), {Vector3.Distance(start, at):F2} m from the start spot");
            yield return Wait(0.3f);
            bool taken = Taken(pc, p, out var where);
            Check("build: the game's camera stands at the wall too", taken, where);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.3f);
            Check("build: Back with empty hands leaves", !Flying(p) && BuildMode.LastEnd == ModFlyEnd.Stopped, $"flying {Flying(p)}, {BuildMode.LastEnd}");
            yield return GivenBack(pc, "build: after leaving");
        }

        private IEnumerator MoveCouch()
        {
            yield return Home();
            var pc = LocalPc();
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var shift = stand != null
                ? RoomBeside(couch.GameObject, 2f, stand.Value, true) ?? RoomBeside(couch.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(couch.GameObject, 2f, stand.Value, false)
                : null;
            if (stand == null || shift == null) { Check("build: there is a place to stand by the couch and 2 m of room beside it", false, $"stand {stand != null}, room {shift != null}"); yield break; }
            var box = Box(couch.GameObject);
            var old = couch.GameObject.transform.position;
            var turned = couch.GameObject.transform.rotation;
            bool red = Overlay.SetColour(couch, 1, "red");
            yield return StandUp(pc, stand.Value, box.center);
            Face(0, box.center, 60f);
            yield return Wait(1f);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            StartView(pc, p, "in the couch's room");
            yield return Shot("build-start");
            var held = new Outcome();
            yield return PickUp(pc, p, couch, held);
            Check("build: Use picks up the couch the view is on", held.Ok, $"held {Named(BuildMode.HeldBy(p))}");
            if (!held.Ok) yield break;
            yield return Wait(0.3f);
            float shown = BuildMode.TurnOf(p);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return Wait(0.3f);
            float tapped = Mathf.DeltaAngle(shown, BuildMode.TurnOf(p));
            Check("build: a tap of turn right turns an eighth", Mathf.Abs(tapped - 45f) <= 20.5f, $"{shown:F1} deg, then {tapped:F1} more");
            yield return LookAt(p, new Vector3(box.center.x, box.min.y, box.center.z) + shift.Value);
            yield return Wait(0.8f);
            CheckHints("full view", p, false);
            yield return Shot("build-holding");
            float turn = BuildMode.TurnOf(p);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            bool down = BuildMode.HeldBy(p) == null && !couch.IsHeld && couch.IsFixed;
            var put = couch.GameObject.transform.position;
            var rotation = couch.GameObject.transform.rotation;
            float angle = Quaternion.Angle(Quaternion.AngleAxis(turn, Vector3.up) * turned, rotation);
            Check("build: Use puts it down, moved, turned as shown and fixed",
                down && Vector3.Distance(put, old) > 1f && angle < 1f && Overlay.Changes.Count == 1 && red && Is(couch, "red"),
                $"down {down}, {Vector3.Distance(put, old):F2} m, turn {turn:F1} deg and {angle:F1} off it, fixed {couch.IsFixed}, {Statuses()}, painted '{Painted(couch) ?? "-"}'");
            BuildMode.CameraOf(p)?.Stop();
            if (!down) { Info("[build] reload check skipped: the couch wasn't put down"); yield break; }
            var reached = new Outcome();
            yield return Reload(reached);
            yield return Wait(3f);
            couch = Couch();
            float off = couch != null ? Vector3.Distance(couch.GameObject.transform.position, put) : -1f;
            float back = couch != null ? Quaternion.Angle(couch.GameObject.transform.rotation, rotation) : -1f;
            Check("build: after an area reload the couch is where it was put", reached.Ok && couch != null && off <= 0.02f && back <= 1f && couch.IsFixed
                && couch.GameObject.transform.position != old && Is(couch, "red"), couch == null ? "not found" : $"off {off:F4} m, {back:F2} deg, fixed {couch.IsFixed}");
        }

        private IEnumerator LoosePiece()
        {
            yield return Home();
            var pc = LocalPc();
            var p = Player(0);
            var lamp = Lamp();
            var stand = lamp != null && Drawers() != null ? PointingStand(Drawers().GameObject) : null;
            if (stand == null) { Check("build: there is a free place to stand by the drawers and their lamp", false); yield break; }
            yield return StandUp(pc, stand.Value, lamp.GameObject.transform.position);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var before = lamp.GameObject.transform.position;
            int records = Overlay.Changes.Count;
            var wdo = lamp.GameObject.GetComponent<WorldDynamicObject>();
            bool moves = wdo.IsMoveSceneOnChunkChanged();
            var held = new Outcome();
            yield return PickUp(pc, p, lamp, held);
            if (!held.Ok) { Check("build: the loose lamp is picked up", false); yield break; }
            yield return LookAt(p, stand.Value);
            yield return Wait(0.6f);
            float away = Vector3.Distance(lamp.GameObject.transform.position, before);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("build: Back puts a loose piece back where it was, loose, with no record",
                away > 0.3f && !lamp.IsHeld && Flying(p) && Vector3.Distance(lamp.GameObject.transform.position, before) <= 0.05f && !Body(lamp).isKinematic && Overlay.Changes.Count == records,
                $"carried {away:F2} m, off {Vector3.Distance(lamp.GameObject.transform.position, before):F3} m, kinematic {Body(lamp).isKinematic}, {Statuses()}");

            held = new Outcome();
            yield return PickUp(pc, p, lamp, held);
            if (!held.Ok) { Check("build: the lamp is picked up again", false); yield break; }
            yield return LookAt(p, before);   // onto the drawers again, clear of the player
            yield return Wait(0.6f);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            bool put = !lamp.IsHeld && lamp.IsFixed;
            bool loosened = Overlay.Loosen(lamp);
            yield return Wait(0.5f);
            Check("build: put down and let loose, it has physics and changes squares as before",
                put && loosened && !Body(lamp).isKinematic && wdo.IsMoveSceneOnChunkChanged() == moves,
                $"put {put}, loosened {loosened}, kinematic {Body(lamp).isKinematic}, moves squares {moves} -> {wdo.IsMoveSceneOnChunkChanged()}");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator Border()
        {
            yield return Home();
            var pc = LocalPc();
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            if (stand == null) { Check("build: there is a free place to stand by the couch", false); yield break; }
            yield return StandUp(pc, stand.Value, Box(couch.GameObject).center);
            if (!couch.IsFixed) Overlay.Fix(couch);
            if (!Is(couch, "red")) Overlay.SetColour(couch, 1, "red");
            if (!couch.IsFixed) { Check("build: the couch is fixed before the border test", false, Statuses()); yield break; }
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var held = new Outcome();
            yield return PickUp(pc, p, couch, held);
            if (!held.Ok) { Check("build: the couch is picked up", false); yield break; }
            var from = couch.GameObject.transform.position;
            var home = WorldManager.WorldToChunkSpace(from);
            Vector3 over = from;
            for (int i = 1; i <= 100 && over == from; i++)
                foreach (var way in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
                    if (over == from && !WorldManager.WorldToChunkSpace(from + way * i).Equals(home)) over = from + way * (i + 5);
            int allowed = 0;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1f)
            {
                if (couch.MoveHeld(over, couch.GameObject.transform.rotation)) allowed++;
                yield return null;
            }
            bool inside = couch.IsValid && WorldManager.WorldToChunkSpace(couch.GameObject.transform.position).Equals(home);
            Check("build: a held piece can't be carried over its square's border", over != from && allowed == 0 && inside && couch.IsHeld,
                $"{Vector3.Distance(from, over):F0} m away, allowed {allowed} times, valid and inside {inside}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            Check("build: a cancelled fixed piece is fixed, solid and still red", !couch.IsHeld && couch.IsFixed && Solid(couch) && Is(couch, "red"),
                $"held {couch.IsHeld}, fixed {couch.IsFixed}, solid {Solid(couch)}, painted '{Painted(couch) ?? "-"}'");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator TwoPlayers()
        {
            yield return Home();
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check("build: a second local player joins", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var pc = LocalPc();
            var pc2 = LastJoined;
            var p = Player(0);
            var p2 = Player(1);
            var couch = Couch();
            var drawers = Drawers();
            if (p2 == null || couch == null || drawers == null) { Check("build: player 2, the couch and the drawers are there", false); yield break; }
            var stand = PointingStand(couch.GameObject);
            var stand2 = PointingStand(drawers.GameObject);
            if (stand == null || stand2 == null) { Check("build: there is a free place for each player", false); yield break; }
            yield return StandUp(pc, stand.Value, Box(couch.GameObject).center);
            yield return StandUp(pc2, stand2.Value, Box(drawers.GameObject).center);
            var one = new Outcome();
            var two = new Outcome();
            yield return Begin(p, one);
            yield return Begin(p2, two);
            if (!one.Ok || !two.Ok) yield break;
            var couchWas = couch.GameObject.transform.position;
            var drawersWas = drawers.GameObject.transform.position;
            var couchBox = Box(couch.GameObject);
            yield return PickUp(pc, p, couch, one);
            yield return PickUp(pc2, p2, drawers, two);
            yield return LookAt(p, stand.Value);
            yield return LookAt(p2, stand2.Value);
            yield return Wait(0.8f);
            float moved = Vector3.Distance(couch.GameObject.transform.position, couchWas), moved2 = Vector3.Distance(drawers.GameObject.transform.position, drawersWas);
            Check("build: two players carry a piece each", one.Ok && two.Ok && moved > 0.3f && moved2 > 0.3f,
                $"player 1 {one.Ok} {moved:F2} m, player 2 {two.Ok} {moved2:F2} m");
            bool taken = Taken(pc, p, out var where), taken2 = Taken(pc2, p2, out var where2);
            Check("build: each player's own camera flies", taken && taken2, $"player 1: {where}; player 2: {where2}");
            yield return Shot("build-split");
            CheckHints("player 1's half", p, true);
            CheckHints("player 2's half", p2, true);
            bool second = couch.Hold();
            Check("build: a piece someone carries can't be taken", !second && BuildMode.HeldBy(p) == couch && couch.IsHeld, $"Hold {second}, player 1 holds {Named(BuildMode.HeldBy(p))}");
            if (second) couch.CancelHold(x => true);   // the test's own hold mustn't outlive it

            // ---- cancel while player 2 stands where the couch goes back to ----
            yield return Tap(p2, ModFlyButton.Back);
            BuildMode.CameraOf(p2)?.Stop();
            yield return Wait(1f);
            if (BuildMode.HeldBy(p) == couch)
            {
                yield return StandUp(pc2, new Vector3(couchBox.center.x, couchBox.min.y, couchBox.center.z), couchBox.center + Vector3.forward);
                var feet = pc2.GetPlayerTransform().position;
                yield return LookAt(p, new Vector3(feet.x, couchBox.min.y, feet.z));
                yield return Wait(0.8f);
                feet = pc2.GetPlayerTransform().position;
                yield return Tap(p, ModFlyButton.Use);
                yield return Wait(1f);
                var blocked = couch.BlockedBy;
                float shoved = Vector3.Distance(pc2.GetPlayerTransform().position, feet);
                Check("build: a piece can't be put down on someone else",
                    couch.IsHeld && BuildMode.HeldBy(p) == couch && blocked != null && blocked.Equals(p2) && shoved < 0.3f,
                    $"held {couch.IsHeld}, in the way {(blocked != null ? blocked.Name : "nobody")}, player 2 moved {shoved:F2} m");
                var hips = pc2.GetPlayerTransform().position;
                yield return Tap(p, ModFlyButton.Back);
                float pushed = 0f, t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 1f)
                {
                    pushed = Mathf.Max(pushed, Vector3.Distance(pc2.GetPlayerTransform().position, hips));
                    yield return null;
                }
                // The couch is solid at once and the toolkit moves the player clear of it.
                float sunk = Deepest(pc2, couch.GameObject);
                Check("build: cancelled onto a player, the couch is solid at once and they're moved clear of it, not thrown",
                    !couch.IsHeld && Solid(couch) && BuildMode.HeldBy(p) == null && sunk <= 0.05f && pushed <= 2.5f,
                    $"held {couch.IsHeld}, solid {Solid(couch)}, player 2 moved {pushed:F2} m, {sunk:F3} m deep in the couch");
                Info($"[build] cancelled onto a player: they moved {pushed:F2} m (the old limit was 0.30 m)");
                pc2.GetPlayerCharacter().SetPlayerPositionAndRotation(stand2.Value + Vector3.up * 0.15f, Quaternion.identity, true);
                var clear = new Outcome();
                yield return Until(() => !couch.IsHeld && Solid(couch), 1f, clear);
                Check("build: once they've left, it's solid again in its place", clear.Ok && Vector3.Distance(couch.GameObject.transform.position, couchWas) <= 0.05f,
                    $"after {clear.Seconds:F2} s, off {Vector3.Distance(couch.GameObject.transform.position, couchWas):F3} m");
            }
            else Check("build: player 1 still holds the couch for the cancel test", false);

            // ---- player 2 leaves while holding ----
            yield return Wait(1f);
            drawers = Drawers();
            yield return StandUp(pc2, stand2.Value, Box(drawers.GameObject).center);
            yield return Begin(p2, two);
            if (!two.Ok) yield break;
            drawersWas = drawers.GameObject.transform.position;
            yield return PickUp(pc2, p2, drawers, two);
            if (!two.Ok) { Check("build: player 2 picks up the drawers", false); yield break; }
            yield return LookAt(p2, stand2.Value);
            yield return Wait(0.6f);
            int ends = BuildMode.Ends;
            var dropped = new Outcome();
            yield return DropLocalPlayer(dropped, pc2);
            yield return Wait(1f);
            float off = Vector3.Distance(drawers.GameObject.transform.position, drawersWas);
            Check("build: when player 2 leaves, their piece goes back and player 1 plays on",
                dropped.Ok && BuildMode.Ends == ends + 1 && BuildMode.LastEnd == ModFlyEnd.PlayerLeft && !drawers.IsHeld && Solid(drawers) && off <= 0.05f && Flying(p),
                $"left {dropped.Ok}, ended {BuildMode.Ends - ends} ({BuildMode.LastEnd}), held {drawers.IsHeld}, solid {Solid(drawers)}, off {off:F3} m, player 1 flying {Flying(p)}");
            BuildMode.CameraOf(p)?.Stop();
        }

        private static bool BrokenSweep(Vector3 from, Vector3 direction, float distance, out float hit, out Vector3 normal) =>
            throw new InvalidOperationException("the self-test breaks the fly camera");

        private static void Break(ModFlyCamera camera)
        {
            var session = typeof(ModFlyCamera).GetField("Session", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(camera);
            var sweep = session.GetType().GetField("Sweep", BindingFlags.NonPublic | BindingFlags.Instance);
            sweep.SetValue(session, Delegate.CreateDelegate(sweep.FieldType, typeof(SelfTest).GetMethod(nameof(BrokenSweep), BindingFlags.NonPublic | BindingFlags.Static)));
        }

        private IEnumerator Endings()
        {
            var pc = LocalPc();
            var p = Player(0);
            // Each in a session of its own.
            foreach (var why in new[] { ModFlyEnd.CharacterGone, ModFlyEnd.Failed })
            {
                yield return Home();
                var couch = Couch();
                var stand = couch != null ? PointingStand(couch.GameObject) : null;
                if (stand == null) { Check($"build: there is a free place to stand by the couch ({why})", false); yield break; }
                yield return StandUp(pc, stand.Value, Box(couch.GameObject).center);
                var begun = new Outcome();
                yield return Begin(p, begun);
                if (!begun.Ok) yield break;
                var was = couch.GameObject.transform.position;
                var held = new Outcome();
                yield return PickUp(pc, p, couch, held);
                if (!held.Ok) { Check($"build: the couch is picked up ({why})", false); yield break; }
                yield return LookAt(p, stand.Value);
                yield return Wait(0.6f);
                int ends = BuildMode.Ends;
                var old = pc.GetPlayerCharacter();
                if (why == ModFlyEnd.CharacterGone) old.Kill();
                else
                {
                    Break(BuildMode.CameraOf(p));
                    KitProbe.FlyMove(p, Vector3.forward, Vector2.zero);
                }
                var ended = new Outcome();
                yield return Until(() => BuildMode.Ends != ends, 5f, ended);
                yield return Wait(1f);
                float off = couch.IsValid ? Vector3.Distance(couch.GameObject.transform.position, was) : -1f;
                Check($"build: {(why == ModFlyEnd.CharacterGone ? "a death" : "an error")} while holding ends it once and puts the piece back",
                    BuildMode.Ends == ends + 1 && BuildMode.LastEnd == why && couch.IsValid && !couch.IsHeld && Solid(couch) && off <= 0.05f,
                    $"ended {BuildMode.Ends - ends} ({BuildMode.LastEnd}), held {couch.IsHeld}, solid {Solid(couch)}, off {off:F3} m");
                if (why == ModFlyEnd.CharacterGone)
                {
                    var back = new Outcome();
                    Func<bool> alive = () => pc.GetPlayerCharacter() && pc.GetPlayerCharacter() != old && p.IsDead != true;
                    yield return Until(alive, 15f, back);
                    if (!back.Ok)
                    {
                        pc.ClientRequestRespawn();
                        yield return Until(alive, 20f, back);
                    }
                    Check("build: the character respawns", back.Ok);
                    if (!back.Ok) yield break;
                    yield return Wait(3f);
                }
                yield return GivenBack(pc, why == ModFlyEnd.CharacterGone ? "build: after a death" : "build: after an error");
            }
        }
    }
}
