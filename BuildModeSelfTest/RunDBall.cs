// s:ball, version 0.4.0: a football and the markers. The ball rolls, is shot, thrown and carried into them, falls through one,
// is put back by a script and spawned by it, and lies on a button; a player a script teleports across a marker crossed
// nothing. The script's own ball is teleported too: WobblyScript says so once, and no way through a marker comes of it.
// The Lua pack is written here and reached as in RunDHear.cs; its parts are started by switching a lamp.
// Picture "rund-ball" at 1280 x 720. No performance is measured.
using System;
using System.Collections;
using System.Collections.Generic;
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
        private const string BallManifest = @"{
  ""id"": ""cwan-shr"", ""name"": ""Build Mode self-test hearing"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""uses"": { ""mapoverlay.things"": 1 }, ""permissions"": [""mapoverlay.things"", ""world.spawn"", ""players.control""],
  ""modes"": [{ ""id"": ""hear"", ""name"": ""Hear"" }]
}";

        private const string BallMain = @"local things = use('mapoverlay.things')
local function who(player) return player and player.name or 'nobody' end
local function say(line) print('shr ' .. line) end

local mine
local function send(name, marker, z)
  local sent, why = mine:teleport(things.need(marker).position:offset(0, 2.3, z))
  say(name .. '|' .. tostring(sent) .. '|' .. tostring(why))
end

modes.register{ id = 'hear', on_start = function()
  for _, marker in ipairs(things.all('area')) do
    local name = marker.name or marker.kind
    marker.area.object_entered:connect(function(what, by) say('in|' .. name .. '|' .. tostring(what) .. '|' .. who(by)) end)
    marker.area.object_left:connect(function(what) say('out|' .. name .. '|' .. tostring(what)) end)
    marker.area.entered:connect(function(player) say('entered|' .. name .. '|' .. who(player)) end)
    marker.area.left:connect(function(player) say('left|' .. name .. '|' .. who(player)) end)
  end
  for _, button in ipairs(things.all('button')) do
    local name = button.name or button.kind
    button.button.object_pressed:connect(function(what) say('object|' .. name .. '|' .. tostring(what)) end)
    button.button.pressed:connect(function(player) say('pressed|' .. name .. '|' .. who(player)) end)
  end
  local function signal(name, run) things.need(name, 'switch').switch.changed:connect(function() run() end) end
  signal('Signal back', function()
    local ok, why = things.need('Ball'):move_back()
    say('back|' .. tostring(ok) .. '|' .. tostring(why))
  end)
  signal('Signal spawn', function()
    local ball, why = world.spawn('football_large', things.need('Goal').position:offset(0, 1, 0), {
      done = function(_, ok, no) say('spawned|' .. tostring(ok) .. '|' .. tostring(no)) end })
    if not ball then say('spawned|false|' .. tostring(why)) end
    mine = ball
  end)
  signal('Signal near', function() send('near', 'Line', 2.5) end)
  signal('Signal far', function() send('far', 'Goal', 0) end)
  signal('Signal jump', function()
    local sent, why = players.all()[1]:teleport(things.need('Jump to').position)
    say('jump|' .. tostring(sent) .. '|' .. tostring(why))
  end)
  say('ready|' .. #things.all('area'))
end }
";

        private const string SbGoal = "sb-goal", SbLine = "sb-line", SbNet = "sb-net", SbHoop = "sb-hoop", SbButton = "sb-button", SbBall = "sb-ball";

        private IEnumerator RundBallSection()
        {
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var at = new Outcome();
            yield return RundOpenGround("ball", at);
            if (!at.Ok) yield break;
            var middle = OnGround(_field + new Vector3(0f, 0f, -18f));
            Vector3 On(float x, float z) => OnGround(middle + new Vector3(x, 0f, z));
            var records = new StringBuilder();
            void Marker(string id, string label, Vector3 pos, float x, float y, float z)
            {
                var line = new StringBuilder();
                RundLine(line, id, Shapes.MarkerBox, pos, 0f, x, y, z, "blue");
                records.Append(records.Length > 0 ? "," : "").Append(Labelled(line.ToString(), label));
            }
            Vector3 goal = On(-16f, 0f), line0 = On(-5f, 0f), net = On(6f, 0f), hoop = On(18f, 0f) + Vector3.up * 6f;
            Vector3 spot = On(-16f, -9f), button = On(-9f, -12f), jumpFrom = On(-5f, -6f), jumpTo = On(-5f, 6f), away = On(0f, 16f);
            Marker(SbGoal, "Goal", goal, 5f, 4f, 5f);
            Marker(SbLine, "Line", line0, 6f, 4f, 0.5f);
            Marker(SbNet, "Net", net, 6f, 4f, 2f);
            Marker(SbHoop, "Hoop", hoop, 7f, 0.5f, 7f);
            // The ball is near 3.9 m: the wall leaves its middle the back of the net.
            var wall = new StringBuilder();
            RundLine(wall, "sb-wall", "wall", net + new Vector3(0f, 0f, 3.2f), 0f, 8f, 5f, 0.5f);
            records.Append(',').Append(wall.ToString());
            var key = Item("Football").Key;
            records.Append(',').Append(Labelled(RunaLine(SbBall, key, "Ball", spot + Vector3.up * 0.2f).Replace("\"physics\":false", "\"physics\":true"), "Ball"));
            records.Append(',').Append(Labelled(RunaLine(SbButton, PressHot, "Hot button", button), "Hot button"));
            var start = new StringBuilder();
            RundLine(start, "sb-jump", Shapes.MarkerStart, jumpTo, 0f, 1.5f, 0.1f, 1.5f, "green");
            records.Append(',').Append(Labelled(start.ToString(), "Jump to"));
            int lampAt = 0;
            foreach (var (id, label) in new[] { ("sb-back", "Signal back"), ("sb-spawn", "Signal spawn"), ("sb-jumper", "Signal jump"), ("sb-near", "Signal near"), ("sb-far", "Signal far") })
            {
                var lamp = new StringBuilder();
                LampLine(lamp, id, Shapes.LampDome, middle + new Vector3(-4f + 4f * lampAt++, 7f, -20f));
                records.Append(',').Append(Labelled(lamp.ToString(), label));
            }

            var events = new List<MarkerWatch.ThingEvent>();
            var visits = new List<Visit>();
            Action<MarkerWatch.ThingEvent> thing = e =>
            {
                events.Add(e);
                Info($"[rund] ball, {(e.Entered ? "in" : "out")} {e.Marker} {e.Record ?? "spawned"} by {(e.By == null ? "nobody" : "player " + e.By)}");
            };
            Action<Visit> visit = visits.Add;
            var h = new Hearing { Manifest = BallManifest, Main = BallMain, Permissions = new[] { "mapoverlay.things", "world.spawn", "players.control" } };
            MarkerWatch.ThingVisited += thing;
            MarkerWatch.Visited += visit;
            try
            {
                yield return HearStart("ball 1", records, who =>
                    new[] { SbGoal, SbLine, SbNet, SbHoop }.All(id => Overlay.EditMarker(RundLive(id), who, "things",
                        r => MarkerSpec.SetWho(r, MarkerSpec.Things, true))), h);
                if (!h.Ok) yield break;
                var p = Player(0);
                yield return StandUp(LocalPc(), away, middle);
                yield return Wait(2f);
                var ball = RundLive(SbBall);
                var body = ball?.GameObject.GetComponent<Rigidbody>();
                if (body == null) { Check("ball 1: the placed football is there with a body", false, Named(ball)); yield break; }
                float r = ball.GameObject.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).Select(c => c.bounds.extents.y).DefaultIfEmpty(0.2f).Max();
                Info($"[rund] ball: radius {r:F2} m, mass {body.mass:F1} kg, fixed {ball.IsFixed}, at {body.worldCenterOfMass:F2}");
                Check("ball 1: the placed football lies loose", !ball.IsFixed && !body.isKinematic, $"fixed {ball.IsFixed}, kinematic {body.isKinematic}");

                Vector3 Low(Vector3 at0, float x, float z) => new Vector3(at0.x + x, at0.y + r + 0.05f, at0.z + z);
                IEnumerator Set(ModWorldObject o, Rigidbody b, Vector3 to, Vector3 speed)
                {
                    // Far up first: two places no path lies between.
                    foreach (var step in new[] { to + Vector3.up * 30f, to })
                    {
                        b.position = step - (b.worldCenterOfMass - b.position);
                        b.velocity = step == to ? speed : Vector3.zero;
                        b.angularVelocity = Vector3.zero;
                        yield return new WaitForFixedUpdate();
                        if (step != to) yield return new WaitForFixedUpdate();
                    }
                }
                void Forget()
                {
                    events.Clear();
                    visits.Clear();
                    h.Said.Clear();
                }
                int In(string marker) => events.Count(e => e.Marker == marker && e.Entered);
                int Out(string marker) => events.Count(e => e.Marker == marker && !e.Entered);
                string Told(string marker) => $"in {In(marker)}, out {Out(marker)}, ball at {body.worldCenterOfMass:F2}, pack {h.All()}";
                bool Heard(string start0) => !h.Pack || h.Lines(start0).Count > 0;

                // Rolls in and out.
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                yield return Wait(0.5f);
                Forget();
                float t0 = Time.realtimeSinceStartup;
                while (body.worldCenterOfMass.z < goal.z + 6f && Time.realtimeSinceStartup - t0 < 8f)
                {
                    body.velocity = new Vector3(0f, Mathf.Min(body.velocity.y, 0f), 5f);
                    yield return new WaitForFixedUpdate();
                }
                body.velocity = Vector3.zero;
                yield return Wait(1f);
                Check("ball 2: rolling through the goal is one in and one out", In(SbGoal) == 1 && Out(SbGoal) == 1 && Heard("in|Goal|\"Ball\"") && Heard("out|Goal|\"Ball\""), Told(SbGoal));

                // Shot through a thin box, and into one with a wall behind.
                foreach (var (marker, where, name) in new[] { (SbLine, line0, "the thin line"), (SbNet, net, "the net with a wall behind") })
                {
                    int caught = 0;
                    for (int i = 0; i < 10; i++)
                    {
                        yield return Set(ball, body, Low(where, 0f, -9f), Vector3.zero);
                        yield return Wait(0.3f);
                        Forget();
                        body.velocity = new Vector3(0f, 1f, 25f);
                        yield return Wait(1.2f);
                        if (In(marker) >= 1) caught++;
                        else Info($"[rund] ball, shot {i} at {name} missed: {Told(marker)}");
                    }
                    Check($"ball 3: 25 m/s at {name}, 10 of 10", caught == 10, $"{caught} of 10");
                }

                // Held and thrown by the player: `by` is them, and nobody 11 s later.
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                yield return Wait(1f);
                var feet = OnGround(body.worldCenterOfMass + new Vector3(0f, 0f, -r - 0.6f));
                yield return StandUp(LocalPc(), feet, body.worldCenterOfMass);
                yield return Wait(1f);
                var hands = LocalPc().GetPlayerCharacter().GetPlayerBody();
                ForceGrab(hands.GetLeftHand(), ball.GameObject);
                ForceGrab(hands.GetRightHand(), ball.GameObject);
                yield return Wait(1.5f);
                bool grabbed = ball.IsValid && ball.IsGrabbed;
                Check("ball 4: the player's hands hold it", grabbed, $"grabbed {ball.IsGrabbed}, held {ball.IsHeld}");
                hands.GetLeftHand().ForceUngrab();
                hands.GetRightHand().ForceUngrab();
                yield return StandUp(LocalPc(), away, middle);
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                Forget();
                body.velocity = new Vector3(0f, 2f, 14f);
                yield return Wait(1.5f);
                var thrown = events.FirstOrDefault(e => e.Marker == SbGoal && e.Entered);
                Check("ball 4: thrown in, `by` is who held it", thrown.Marker != null && thrown.By == p.NetworkId
                    && (!h.Pack || h.Lines("in|Goal|").Any(l => !l.EndsWith("|nobody", StringComparison.Ordinal))), $"by {thrown.By}, {Told(SbGoal)}");
                yield return Wait(11f);
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                yield return Wait(0.5f);
                Forget();
                body.velocity = new Vector3(0f, 2f, 14f);
                yield return Wait(1.5f);
                var late = events.FirstOrDefault(e => e.Marker == SbGoal && e.Entered);
                Check("ball 4: 11 s after it was held, `by` is nobody", late.Marker != null && late.By == null, $"by {late.By}, {Told(SbGoal)}");

                // Carried in, without and with "Also while carried".
                foreach (bool carried in new[] { false, true })
                {
                    string how = carried ? "with Also while carried" : "without Also while carried";
                    Check($"ball 5, {how}: the row is set", Overlay.EditMarker(RundLive(SbGoal), p, "carried", x => MarkerSpec.SetFlag(x, "carried", carried)) || !carried);
                    yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                    yield return Wait(1f);
                    var from = ball.GameObject.transform.position;
                    var turn = ball.GameObject.transform.rotation;
                    Forget();
                    if (!ball.Hold()) { Check($"ball 5, {how}: it can be held", false); continue; }
                    for (float z = 0f; z <= 8f; z += 0.2f) { ball.MoveHeld(from + new Vector3(0f, 0.3f, z), turn); yield return new WaitForFixedUpdate(); }
                    yield return Wait(0.5f);
                    if (carried) Check($"ball 5, {how}: carried in raises one in", In(SbGoal) == 1 && Out(SbGoal) == 0, Told(SbGoal));
                    else Check($"ball 5, {how}: carried in raises nothing", events.Count(e => e.Marker == SbGoal) == 0, Told(SbGoal));
                    var answers = new List<ModRespawnResult>();
                    ball.PutDown(from + new Vector3(0f, 0.1f, 8f), turn, answers.Add);
                    yield return RunaWait(() => answers.Count > 0, 5f, "the ball to be put down");
                    ball.Loosen();
                    yield return Wait(1f);
                    Check($"ball 5, {how}: let go inside, it is in once", In(SbGoal) == 1, Told(SbGoal));
                    Forget();
                    if (!ball.Hold()) continue;
                    var inside = ball.GameObject.transform.position;
                    for (float z = 0f; z <= 9f; z += 0.2f) { ball.MoveHeld(inside + new Vector3(0f, 0.3f, z), turn); yield return new WaitForFixedUpdate(); }
                    yield return Wait(0.5f);
                    Check($"ball 5, {how}: carried out raises one out", Out(SbGoal) == 1 && In(SbGoal) == 0, Told(SbGoal));
                    answers.Clear();
                    ball.PutDown(from, turn, answers.Add);
                    yield return RunaWait(() => answers.Count > 0, 5f, "the ball to be put down");
                    ball.Loosen();
                    body = ball.GameObject.GetComponent<Rigidbody>();
                    yield return Wait(1f);
                }
                Overlay.EditMarker(RundLive(SbGoal), p, "carried", x => MarkerSpec.SetFlag(x, "carried", false));

                // By the player's hands, walking: logged only, a ball this size may not come along.
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                yield return Wait(1f);
                yield return StandUp(LocalPc(), OnGround(body.worldCenterOfMass + new Vector3(0f, 0f, -r - 0.6f)), body.worldCenterOfMass);
                yield return Wait(1f);
                Forget();
                hands = LocalPc().GetPlayerCharacter().GetPlayerBody();
                ForceGrab(hands.GetLeftHand(), ball.GameObject);
                ForceGrab(hands.GetRightHand(), ball.GameObject);
                yield return Wait(0.5f);
                yield return WalkTowards(goal + new Vector3(0f, 0f, 4f), 8f);
                Info($"[rund] ball, walked in the hands: grabbed {ball.IsGrabbed}, {Told(SbGoal)}");
                hands.GetLeftHand().ForceUngrab();
                hands.GetRightHand().ForceUngrab();
                yield return StandUp(LocalPc(), away, middle);

                // Falls through quickly.
                for (int i = 0; i < 3; i++)
                {
                    yield return Set(ball, body, hoop + Vector3.up * 16f, Vector3.down * 5f);
                    Forget();
                    float fell = Time.time;
                    int frame = Time.frameCount;
                    yield return GameWait(3f, 20f);   // on the game's clock: a slow PC's ball is still falling after 3 real seconds
                    Check($"ball 6, drop {i + 1}: it fell through the hoop, in and out", In(SbHoop) >= 1 && Out(SbHoop) >= 1,
                        $"{Told(SbHoop)}, {Time.time - fell:F2} s of game time and {Time.frameCount - frame} frames since the drop");
                }

                // A script puts it back.
                yield return Set(ball, body, Low(goal, 0f, 0f), Vector3.zero);
                yield return Wait(1f);
                Forget();
                if (h.Pack)
                {
                    Signal("sb-back");
                    yield return Wait(2f);
                    var home = RunaItem(SbBall);
                    float off = home == null ? float.NaN : Vector2.Distance(new Vector2(ball.GameObject.transform.position.x, ball.GameObject.transform.position.z), new Vector2(home.Pos[0], home.Pos[2]));
                    Check("ball 7: move_back answers true, the ball is back and left the goal",
                        h.Lines("back|true|").Count == 1 && off < 1f && Out(SbGoal) == 1 && In(SbGoal) == 0, $"{off:F2} m from its place, {Told(SbGoal)}");
                    body = ball.GameObject.GetComponent<Rigidbody>();
                    yield return Set(ball, body, Low(goal, 0f, 0f), Vector3.zero);
                    yield return StandUp(LocalPc(), spot, goal);
                    yield return Wait(2f);
                    Forget();
                    Signal("sb-back");
                    yield return Wait(2f);
                    Check("ball 7: with somebody on its place it says so and stays",
                        h.Lines("back|false|somebody is standing there").Count == 1 && Vector3.Distance(body.worldCenterOfMass, Low(goal, 0f, 0f)) < 2f, Told(SbGoal));
                    yield return StandUp(LocalPc(), away, middle);
                }
                else Skip("ball 7: move_back from a script", "the pack doesn't run");

                // On a button.
                yield return Set(ball, body, Low(goal, 0f, -8f), Vector3.zero);
                yield return Wait(3f);
                Forget();
                yield return Set(ball, body, button + Vector3.up * (r + 1f), Vector3.zero);
                yield return Wait(4f);
                Check("ball 8: the placed ball on the button is heard as a thing", !h.Pack || h.Lines("object|Hot button|\"Ball\"").Count >= 1, h.All());
                yield return Set(ball, body, Low(goal, 0f, -12f), Vector3.zero);
                yield return Wait(3f);

                // A script's own ball, spawned inside a marker.
                if (h.Pack)
                {
                    Forget();
                    Signal("sb-spawn");
                    yield return Wait(4f);
                    var spawned = ModWorldObjects.All.FirstOrDefault(o => o.IsValid && o.IsSpawned && o != ball && o.Origin?.PrefabId == ball.Origin?.PrefabId);
                    Check("ball 9: spawned inside the goal by the script, it came in", spawned != null && In(SbGoal) == 1
                        && h.Lines("in|Goal|object#").Count == 1, $"spawned {spawned != null}, {Told(SbGoal)}");
                    if (spawned != null)
                    {
                        var other = spawned.GameObject.GetComponent<Rigidbody>();
                        Forget();
                        yield return Set(spawned, other, button + Vector3.up * (r + 1f), Vector3.zero);
                        yield return Wait(4f);
                        Check("ball 9: the script's ball on the button is heard as its object", h.Lines("object|Hot button|object#").Count >= 1, h.All());

                        yield return RundBallTeleport(spawned, other, Low(line0, 0f, -2.5f), line0.z, Set, Forget, Told, h, events);
                        spawned.Delete();
                        yield return Wait(1f);
                    }
                }
                else Skip("ball 9: a ball a script spawns", "the pack doesn't run");

                // A player a script teleports across the line crossed nothing; one who walks it did.
                yield return StandUp(LocalPc(), jumpFrom, jumpTo);
                yield return Wait(2f);
                Forget();
                yield return WalkTowards(OnGround(line0 + new Vector3(0f, 0f, 3f)), 8f);
                yield return Wait(1f);
                Check("ball 10: walking across the line is heard", visits.Count(v => v.Marker == SbLine && v.Entered) >= 1, $"{visits.Count} visits, {h.All()}");
                if (h.Pack)
                {
                    yield return StandUp(LocalPc(), jumpFrom, jumpTo);
                    yield return Wait(2f);
                    Forget();
                    Signal("sb-jumper");
                    yield return Wait(3f);
                    var hips = LocalPc().GetPlayerTransform().position;
                    Check("ball 10: the script's teleport moved the player across", h.Lines("jump|true|").Count == 1 && hips.z > line0.z + 3f, $"at {hips:F1}, {h.All()}");
                    Check("ball 10: and raised nothing at the line", visits.All(v => v.Marker != SbLine)
                        && h.Lines("entered|Line|").Count == 0 && h.Lines("left|Line|").Count == 0, $"{string.Join(", ", visits.Select(v => v.ToString()).ToArray())}, {h.All()}");
                }
                else Skip("ball 10: a script's teleport", "the pack doesn't run");

                // A picture, in play: the ball lying in the goal.
                yield return Set(ball, body, Low(goal, 0f, 0f), Vector3.zero);
                Screen.SetResolution(1280, 720, screen.mode);
                yield return Wait(2f);
                yield return Look("ball", goal + new Vector3(-9f, 8f, -14f), goal + new Vector3(4f, 1f, 0f), 1.5f);
                yield return Shot("rund-ball");
                yield return EndCamera();
                BuildMode.Start(p);
                yield return Wait(1f);
                KitProbe.Window(p)?.Close();
            }
            finally
            {
                MarkerWatch.ThingVisited -= thing;
                MarkerWatch.Visited -= visit;
                h.Stop();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
            }
            _rundDone = true;
        }

        // object:teleport of the script's ball: 5 m across the thin line raises nothing, into the goal one in.
        private IEnumerator RundBallTeleport(ModWorldObject spawned, Rigidbody body, Vector3 before, float line,
            Func<ModWorldObject, Rigidbody, Vector3, Vector3, IEnumerator> set, Action forget, Func<string, string> told,
            Hearing h, List<MarkerWatch.ThingEvent> events)
        {
            // By name: an older WobblyScript hasn't got the event.
            var modules = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "WobblyScript")
                .Select(a => a.GetType("WobblyScript.ScriptModules")).FirstOrDefault();
            var announced = modules?.GetEvent("ObjectTeleported");
            if (announced == null) { Skip("ball 11: a script's teleport of its ball", "this WobblyScript doesn't announce it"); yield break; }
            var ids = new List<uint>();
            Action<uint> hear = ids.Add;
            announced.AddEventHandler(null, hear);
            try
            {
                yield return set(spawned, body, before, Vector3.zero);
                yield return Wait(2f);
                forget();
                ids.Clear();
                Signal("sb-near");
                yield return Wait(2f);
                float z = body.worldCenterOfMass.z;
                Check("ball 11: the teleport moved the ball across the line", h.Lines("near|true|").Count == 1 && z > line + 1f, $"at z {z:F1}, line {line:F1}, {h.All()}");
                Check("ball 11: one object:teleport raises the event once", ids.Count == 1, $"{ids.Count} times: {string.Join(", ", ids.Select(i => i.ToString()).ToArray())}");
                Check("ball 11: 5 m across the line raises nothing", events.All(e => e.Marker != SbLine) && h.Lines("in|Line|").Count == 0
                    && h.Lines("out|Line|").Count == 0, told(SbLine));
                forget();
                ids.Clear();
                Signal("sb-far");
                yield return Wait(2f);
                Check("ball 11: teleported into the goal it came in once", h.Lines("far|true|").Count == 1 && ids.Count == 1
                    && events.Count(e => e.Marker == SbGoal && e.Entered) == 1 && events.All(e => e.Marker != SbGoal || e.Entered)
                    && h.Lines("in|Goal|object#").Count == 1, told(SbGoal));
            }
            finally { announced.RemoveEventHandler(null, hear); }
        }

        private static void Signal(string lamp) => Overlay.SetSwitch(lamp, !Overlay.IsSwitchOn(lamp), false);
    }
}
