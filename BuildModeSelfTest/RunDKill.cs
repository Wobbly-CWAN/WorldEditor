// s:kill, version 0.4.0: kill zones and checkpoints without a script. On foot, on a job, holding a ball, in a sports car alone
// and with a second local player; back at a checkpoint, at a spawn point or where the game says; a real death; a checkpoint
// inside a kill zone; Build Mode open. With WobblyScript one zone's pack moves the player itself; everything else runs with
// that pack on but not involved. Joined players are not here: they need a second PC. No performance is measured.
using System;
using System.Collections;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string KillManifest = @"{
  ""id"": ""cwan-shr"", ""name"": ""Build Mode self-test hearing"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""uses"": { ""mapoverlay.things"": 1 }, ""permissions"": [""mapoverlay.things"", ""players.control""],
  ""modes"": [{ ""id"": ""hear"", ""name"": ""Hear"" }]
}";

        private const string KillMain = @"local things = use('mapoverlay.things')
local function say(line) print('shr ' .. line) end

modes.register{ id = 'hear', on_start = function()
  things.need('Script trap').area.entered:connect(function(player)
    local sent, why = player:teleport(things.need('Script place').position)
    say('moved|' .. tostring(sent) .. '|' .. tostring(why))
  end)
  say('ready|1')
end }
";

        private const string KlTrap = "kl-trap", KlCheck = "kl-check", KlCover = "kl-cover", KlScript = "kl-script", KlBall = "kl-ball", KlLow = "kl-low";

        private sealed class KlSeen
        {
            internal int Bodies;
            internal float LastAt;
        }

        private Vector3 _klMiddle;

        private Vector3 KlOn(float x, float z) => OnGround(_klMiddle + new Vector3(x, 0f, z));

        private static float KlOff(PlayerController pc, Vector3 from) => Vector3.Distance(Flat2D(pc.GetPlayerTransform().position), Flat2D(from));

        private static string KlWhere(PlayerController pc) => $"at {pc.GetPlayerTransform().position:F1}";

        // How often the player gets another body in this long.
        private static IEnumerator KlCount(PlayerController pc, float seconds, KlSeen seen, PlayerCharacter last)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                var now = pc.GetPlayerCharacter();
                if (now && now != last)
                {
                    seen.Bodies++;
                    last = now;
                    seen.LastAt = Time.realtimeSinceStartup;
                }
                yield return null;
            }
        }

        // Walks from `from` towards `to` until another body is there, then lets it settle.
        private IEnumerator KlWalk(PlayerController pc, Vector3 from, Vector3 to, KlSeen seen, float watch = 5f)
        {
            yield return StandUp(pc, from, to);
            yield return Wait(2.5f);
            var before = pc.GetPlayerCharacter();
            yield return WalkTowards(to, 6f, () => pc.GetPlayerCharacter() != before, 0f);
            yield return KlCount(pc, watch, seen, before);
        }

        // Walks into the trap and says where the new body is.
        private IEnumerator KlKilled(string what, Vector3 back, Vector3 trap)
        {
            var pc = LocalPc();
            var seen = new KlSeen();
            yield return KlWalk(pc, trap + new Vector3(0f, 0f, -4f), trap, seen);
            Check($"{what}: one new body, there", seen.Bodies == 1 && KlOff(pc, back) < 4f, $"{seen.Bodies} new, {KlOff(pc, back):F1} m off, {KlWhere(pc)}");
        }

        // Walks through the checkpoint.
        private IEnumerator KlReach(string what, Vector3 check)
        {
            var pc = LocalPc();
            var seen = new KlSeen();
            yield return KlWalk(pc, check + new Vector3(0f, 0f, -4f), check + new Vector3(0f, 0f, 1f), seen, 1f);
            var at = Checkpoints.PlaceOf(Player(0));
            Check($"{what}: the checkpoint is set, and the body stays", seen.Bodies == 0 && at is Vector3 v && Vector3.Distance(Flat2D(v), Flat2D(check)) < 5f,
                $"{seen.Bodies} new, place {(at is Vector3 p ? p.ToString("F1") : "none")}, {KlWhere(pc)}");
        }

        private IEnumerator RundKillSection()
        {
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            var employment = LocalPc().GetPlayerControllerEmployment();
            var h = new Hearing { Manifest = KillManifest, Main = KillMain, Permissions = new[] { "mapoverlay.things", "players.control" } };
            try { yield return KlRun(h); }
            finally
            {
                if (employment != null) employment.activeJob = null;
                Safely("kill", h.Stop);
                RundDestroyQuiet("race");
                Screen.SetResolution(screen.w, screen.h, screen.mode);
            }
        }

        // Takes the ball in both hands and walks to <to>, which goes into the trap.
        private IEnumerator KlHeld(string what, Vector3 home, Vector3 check, Vector3 trap, Vector3 to)
        {
            var pc = LocalPc();
            var ball = RundLive(KlBall);
            if (ball == null) { Check($"{what}: the ball is there", false); yield break; }
            var feet = OnGround(ball.GameObject.transform.position + new Vector3(-0.8f, -0.2f, 0f));
            yield return StandUp(pc, feet, ball.GameObject.transform.position);
            var hands = pc.GetPlayerCharacter().GetPlayerBody();
            ForceGrab(hands.GetLeftHand(), ball.GameObject);
            ForceGrab(hands.GetRightHand(), ball.GameObject);
            yield return Wait(1.5f);
            bool grabbed = ball.IsValid && ball.IsGrabbed;
            var before = pc.GetPlayerCharacter();
            _klInside = false;
            var trace = StartCoroutine(KlTrace(what, pc, home, trap));
            // Only as long as it's still held: a ball this size may slip on the way.
            yield return WalkTowards(to, 8f, () => pc.GetPlayerCharacter() != before, 0f);
            var seen = new KlSeen();
            yield return KlCount(pc, 7f, seen, before);
            StopCoroutine(trace);
            ball = RundLive(KlBall);
            float off = ball == null ? float.NaN : Vector3.Distance(Flat2D(ball.GameObject.transform.position), Flat2D(home));
            Info($"[{what}] the ball was counted inside the zone: {_klInside}");
            Check($"{what}: holding the ball, one new body at the checkpoint", grabbed && seen.Bodies == 1 && KlOff(pc, check) < 4f,
                $"grabbed {grabbed}, {seen.Bodies} new, {KlWhere(pc)}");
            Check($"{what}: the ball is let go of and back in its place", ball != null && !ball.IsGrabbed && off < 1.5f, $"{off:F2} m from its place");
        }

        private bool _klInside;

        // Where the ball, the player and their new bodies are, four times a second, for reading a failure.
        private IEnumerator KlTrace(string what, PlayerController pc, Vector3 home, Vector3 trap)
        {
            float t0 = Time.realtimeSinceStartup;
            while (true)
            {
                var ball = RundLive(KlBall);
                var body = pc.GetPlayerCharacter();
                string at = ball == null ? "gone" : $"{ball.GameObject.transform.position:F1} ({Vector3.Distance(Flat2D(ball.GameObject.transform.position), Flat2D(home)):F1} m from home, "
                    + $"{Vector3.Distance(Flat2D(ball.GameObject.transform.position), Flat2D(trap)):F1} m from the zone's middle), held {ball.IsHeld}, grabbed {ball.IsGrabbed}";
                _klInside |= MarkerWatch.Inside(KlTrap, KlBall);
                Info($"[{what}] {Time.realtimeSinceStartup - t0:F2} s: ball {at}, counted inside {MarkerWatch.Inside(KlTrap, KlBall)}; "
                    + $"player {(body ? body.GetInstanceID() : 0)} at {pc.GetPlayerTransform().position:F1}");
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        private bool KlChoose(string id, ModPlayer p, string does, bool things = false) =>
            Overlay.EditMarker(RundLive(id), p, "does", r => MarkerSpec.Choose(r, does) && (!things || MarkerSpec.SetWho(r, MarkerSpec.Things, true)));

        private IEnumerator KlRun(Hearing h)
        {
            var at = new Outcome();
            yield return RundOpenGround("kill", at);
            if (!at.Ok) yield break;
            _klMiddle = OnGround(_field + new Vector3(0f, 0f, -18f));
            var p = Player(0);
            var pc = LocalPc();
            Vector3 trap = KlOn(0f, 8f), check = KlOn(-12f, 0f), pad = KlOn(12f, -2f), padInside = KlOn(1.5f, 9f), low = KlOn(-12f, 14f);
            Vector3 scriptTrap = KlOn(12f, 12f), scriptPlace = KlOn(12f, -14f), home = KlOn(-8f, 6f), away = KlOn(0f, -8f);

            void Marker(StringBuilder to, string id, string key, string label, Vector3 pos, Vector3 size)
            {
                var line = new StringBuilder();
                RundLine(line, id, key, pos, 0f, size.x, size.y, size.z, "blue");
                to.Append(to.Length > 0 ? "," : "").Append(Labelled(line.ToString(), label));
            }

            // 1: no checkpoint and no spawn point.
            var bare = new StringBuilder();
            Marker(bare, KlTrap, Shapes.MarkerBox, "Trap", trap, new Vector3(6f, 4f, 4f));
            var ready = new Outcome();
            yield return RundPlant("kill 1", bare, ready);
            if (!ready.Ok) yield break;
            BuildMode.CameraOf(p)?.Stop();
            Check("kill 1: the box is a kill zone", KlChoose(KlTrap, p, MarkerSpec.Kill));
            yield return Wait(1f);
            var seen = new KlSeen();
            yield return KlWalk(pc, trap + new Vector3(0f, 0f, -4f), trap, seen, 12f);   // the game's place may be far
            Check("kill 1: without checkpoint and spawn point, one new body where the game says", seen.Bodies == 1 && KlOff(pc, trap) > 4f,
                $"{seen.Bodies} new, {KlOff(pc, trap):F1} m from the zone, {KlWhere(pc)}");

            var records = new StringBuilder();
            Marker(records, KlTrap, Shapes.MarkerBox, "Trap", trap, new Vector3(6f, 4f, 4f));
            Marker(records, KlCheck, Shapes.MarkerBox, "Check", check, new Vector3(5f, 3f, 4f));
            Marker(records, KlCover, Shapes.MarkerBox, "Cover", check, new Vector3(16f, 6f, 16f));
            Marker(records, KlScript, Shapes.MarkerBox, "Script trap", scriptTrap, new Vector3(4f, 3f, 4f));
            Marker(records, "kl-place", Shapes.MarkerStart, "Script place", scriptPlace, new Vector3(1.5f, 0.1f, 1.5f));
            Marker(records, KlLow, Shapes.MarkerBox, "Low trap", low, new Vector3(6f, 0.5f, 4f));
            records.Append(',').Append(SpawnRecord("kl-pad", pad, 0f)).Append(',').Append(SpawnRecord("kl-pad-in", padInside, 0f));
            records.Append(',').Append(Labelled(RunaLine(KlBall, Item("Football").Key, "Ball", home + Vector3.up * 0.2f).Replace("\"physics\":false", "\"physics\":true"), "Ball"));
            yield return HearStart("kill", records, who =>
                KlChoose(KlTrap, who, MarkerSpec.Kill, true) && KlChoose(KlCheck, who, MarkerSpec.Checkpoint) && KlChoose(KlScript, who, MarkerSpec.Kill)
                && KlChoose(KlLow, who, MarkerSpec.Kill), h);
            if (!h.Ok) yield break;
            p = Player(0);
            pc = LocalPc();
            var employment = pc.GetPlayerControllerEmployment();
            yield return Wait(2f);

            // 2: the nearer spawn point lies in the zone.
            yield return KlKilled("kill 2: no checkpoint, the nearest spawn point is in the zone, so the other", pad, trap);

            // 3 and 4: a checkpoint, a kill zone, a real death.
            yield return KlReach("kill 3", check);
            yield return KlKilled("kill 3: back at the checkpoint", check, trap);
            yield return StandUp(pc, away, check);
            var body = pc.GetPlayerCharacter();
            body.Kill();
            var back = new Outcome();
            yield return Until(() => pc.GetPlayerCharacter() && pc.GetPlayerCharacter() != body && p.IsDead != true, 20f, back);
            yield return Wait(2f);
            Check("kill 4: after a real death, back at the checkpoint", back.Ok && KlOff(pc, check) < 4f, $"{KlOff(pc, check):F1} m off, {KlWhere(pc)}");

            // 5: nothing while somebody builds, and the checkpoint is forgotten.
            yield return StandUp(pc, away, trap);
            var flying = new Outcome();
            yield return Begin(p, flying);
            if (flying.Ok)
            {
                yield return Wait(1f);
                Check("kill 5: Build Mode forgets the checkpoint", Checkpoints.PlaceOf(p) == null);
                var before = pc.GetPlayerCharacter();
                yield return StandUp(pc, trap, check);
                seen = new KlSeen();
                yield return KlCount(pc, 3f, seen, before);
                Check("kill 5: with Build Mode open, nothing happens in a kill zone", seen.Bodies == 0, $"{seen.Bodies} new, {KlWhere(pc)}");
                BuildMode.CameraOf(p)?.Stop();
                seen = new KlSeen();
                yield return KlCount(pc, 3f, seen, before);
                Check("kill 5: nor to whoever is inside when it's left", seen.Bodies == 0, $"{seen.Bodies} new, {KlWhere(pc)}");
            }
            yield return KlKilled("kill 5: afterwards it's the spawn point", pad, trap);

            // 6: on a job.
            var job = Resources.FindObjectsOfTypeAll<JobMission>().FirstOrDefault();
            if (employment == null || job == null || employment.IsAlreadyOnAJob())
                Skip("kill 6: on a job", $"employment {employment != null}, a job to fake {job != null}");
            else
            {
                employment.activeJob = job;
                if (!employment.IsAlreadyOnAJob()) Skip("kill 6: on a job", "setting activeJob doesn't make the game say there's a job");
                else
                {
                    seen = new KlSeen();
                    yield return KlWalk(pc, trap + new Vector3(0f, 0f, -4f), trap, seen, 4f);
                    Check("kill 6: on a job nobody is put back", seen.Bodies == 0 && KlOff(pc, trap) < 4f, $"{seen.Bodies} new, {KlWhere(pc)}");
                    Check("kill 6: and the feed says why", NotifyFeed(pc).Any(l => l.Contains("during a job")), string.Join(" | ", NotifyFeed(pc).ToArray()));
                }
                employment.activeJob = null;
            }

            // 7: holding a ball. It's dropped, and goes back to its place. It's held out to one side, 2 m from the player, so
            // the walk goes that much past the middle, or the ball passes beside the zone.
            yield return KlReach("kill 7", check);
            yield return KlHeld("kill 7", home, check, trap, trap + new Vector3(0f, 0f, 1.8f));
            // 7b: straight at the middle, so the ball is beside the zone when they're put back. It goes home all the same.
            yield return KlHeld("kill 7b", home, check, trap, trap);

            // 8: a script that moves the player itself wins.
            if (h.Pack)
            {
                seen = new KlSeen();
                yield return KlWalk(pc, scriptTrap + new Vector3(0f, 0f, -4f), scriptTrap, seen, 6f);
                Check("kill 8: a script's own move wins over the kill zone", h.Lines("moved|true").Count >= 1 && KlOff(pc, scriptPlace) < 4f,
                    $"{KlOff(pc, scriptPlace):F1} m from the script's place, {seen.Bodies} new, {h.All()}");
            }
            else Skip("kill 8: a script's own move", "the pack doesn't run");

            // 9: a sports car at speed.
            yield return KlCars(check, trap, away, false);
            // 9b: the same drive into a zone 0.5 m high that stands level with the road.
            yield return KlCars(check, low, away, false, "kill 9b, in a car, a zone 0.5 m high");

            // 10: the place to come back to lies in a kill zone: no loop.
            yield return KlReach("kill 10", check);
            yield return StandUp(pc, away, trap);
            Check("kill 10: the box over the checkpoint is a kill zone", KlChoose(KlCover, p, MarkerSpec.Kill));
            yield return Wait(1f);
            seen = new KlSeen();
            yield return KlWalk(pc, trap + new Vector3(0f, 0f, -4f), trap, seen, 20f);
            float quiet = Time.realtimeSinceStartup - seen.LastAt;
            Check("kill 10: two new bodies, then no more", seen.Bodies == 2 && quiet > 8f, $"{seen.Bodies} new, the last {quiet:F0} s ago, {KlWhere(pc)}");
            yield return StandUp(pc, away, trap);
            Check("kill 10: the box is nothing again", KlChoose(KlCover, p, MarkerSpec.None));
            yield return Shot("rund-kill");

            // 11: last, since the second player stays.
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            yield return Wait(5f);
            if (!joined.Ok || Player(1) == null) Check("kill 11: a second local player joins", false, ViewportRects());
            else yield return KlCars(check, trap, away, true);
            _rundDone = true;
        }

        // A car through the checkpoint and then into the zone, with the second player beside the driver when asked.
        private IEnumerator KlCars(Vector3 check, Vector3 trap, Vector3 away, bool two, string name = null)
        {
            string what = name ?? (two ? "kill 11, with a passenger" : "kill 9, in a car");
            var p = Player(0);
            var p2 = two ? Player(1) : null;
            var pc = LocalPc();
            var pc2 = two ? LastJoined : null;
            var start = check + new Vector3(0f, 0f, -12f);
            yield return StandUp(pc, start + Vector3.right * 3f, start);
            if (two) yield return StandUp(pc2, start + Vector3.left * 3f, start);
            var got = new System.Collections.Generic.List<GameObject>();
            yield return RaceCar(what, start + Vector3.up * 0.3f, Quaternion.identity, got);
            if (got[0] == null) yield break;
            yield return Wait(1f);
            var car = got[0];
            var sat = new Outcome();
            yield return RaceSit(what, car, sat);
            if (!sat.Ok) yield break;
            if (two)
            {
                car.GetComponent<PlayerVehicle>().GetActionEnterExitInteract().RequestEnter(pc2);
                var in2 = new Outcome();
                yield return Until(() => p2.IsSeated == true, 5f, in2);
                Check($"{what}: player 2 is in the car", in2.Ok);
                if (!in2.Ok) yield break;
            }
            var first = pc.GetPlayerCharacter();
            var second = two ? pc2.GetPlayerCharacter() : null;

            yield return KlDrive(car, check + new Vector3(0f, 0f, 5f), () => car.transform.position.z > check.z + 4f);
            yield return Wait(1f);
            Check($"{what}: the checkpoint is set for who rides", Checkpoints.PlaceOf(p) != null && (!two || Checkpoints.PlaceOf(p2) != null)
                && pc.GetPlayerCharacter() == first);

            var body = car.GetComponent<Rigidbody>();
            var from = trap + new Vector3(0f, 0.5f, -18f);
            body.position = from;
            body.rotation = Quaternion.identity;
            body.velocity = body.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(from, Quaternion.identity);
            MarkerWatch.Teleported(first.GetInstanceID());
            if (two) MarkerWatch.Teleported(second.GetInstanceID());
            yield return Wait(1f);
            yield return KlDrive(car, trap, () => pc.GetPlayerCharacter() != first);
            yield return Wait(5f);

            bool New(PlayerController who, PlayerCharacter old) => who.GetPlayerCharacter() && who.GetPlayerCharacter() != old;
            Check($"{what}: the driver is out, at the checkpoint", New(pc, first) && p.IsSeated != true && KlOff(pc, check) < 5f, $"seated {p.IsSeated}, {KlWhere(pc)}");
            if (two)
            {
                Check($"{what}: the passenger too", New(pc2, second) && p2.IsSeated != true && KlOff(pc2, check) < 5f, $"seated {p2.IsSeated}, {KlWhere(pc2)}");
                float apart = KlOff(pc2, pc.GetPlayerTransform().position);
                Check($"{what}: they don't stand in each other", apart > 0.4f, $"{apart:F2} m apart");
            }
            var vehicle = car == null ? null : car.GetComponent<PlayerVehicle>();
            Check($"{what}: the car stays, empty", vehicle != null && vehicle.GetDriverPlayerController() == null
                && Vector3.Distance(Flat2D(car.transform.position), Flat2D(check)) > 6f, car == null ? "gone" : $"car at {car.transform.position:F1}");
            RundDestroyQuiet("race");
            yield return Wait(1f);
            yield return StandUp(pc, away, trap);
            if (two) yield return StandUp(pc2, away + Vector3.right * 2f, trap);
        }

        private static IEnumerator KlDrive(GameObject car, Vector3 to, Func<bool> done, float speed = 14f)
        {
            var body = car.GetComponent<Rigidbody>();
            float until = Time.realtimeSinceStartup + 6f;
            while (car != null && Time.realtimeSinceStartup < until && !done())
            {
                var way = to - car.transform.position;
                way.y = 0f;
                body.velocity = way.normalized * speed + Vector3.up * Mathf.Min(body.velocity.y, 0f);
                yield return new WaitForFixedUpdate();
            }
            if (car != null) body.velocity = Vector3.zero;
        }
    }
}
