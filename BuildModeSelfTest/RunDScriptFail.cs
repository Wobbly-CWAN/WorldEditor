// s:scriptfail, version 0.4.0: scripts that fail don't stop map editing. Three Lua packs run beside the map: one with a
// syntax error; one whose timers and whose button and marker functions raise errors, with a long loop that WobblyScript
// pauses and goes on with; and one with endless loops that WobblyScript cuts off and then stops the pack for. With them on,
// the button, the checkpoint and the kill zone still work, Build Mode places, moves, paints, deletes and undoes, and the
// world saves and loads. Without WobblyScript in the plugins the section says SKIP.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string FailSyntaxId = "cwan-sfs", FailLoopId = "cwan-sfl";

        private const string FailSyntaxManifest = @"{ ""id"": ""cwan-sfs"", ""name"": ""Build Mode self-test syntax"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"" }";

        private const string FailSyntaxMain = @"local function broken(
print('never')
";

        private const string FailLoopManifest = @"{ ""id"": ""cwan-sfl"", ""name"": ""Build Mode self-test loop"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"" }";

        // Three cuts within a minute stop a pack. Spread out, so that it happens while the section is at work.
        private const string FailLoopMain = @"for _, after in ipairs({ 10, 25, 40 }) do
  task.delay(after, function() while true do end end)
end
print('sfl up')
";

        private const string FailMain = @"local things = use('mapoverlay.things')
local function say(line) print('shr ' .. line) end
local ticks, rounds = 0, 0

local function chain()
  ticks = ticks + 1
  say('chain|' .. ticks)
  task.delay(1, chain)
  error('boom chain')
end

modes.register{ id = 'hear', on_start = function()
  for _, thing in ipairs(things.all('button')) do
    thing.button.pressed:connect(function() say('button|' .. tostring(thing.name)) error('boom button') end)
  end
  for _, thing in ipairs(things.all('area')) do
    thing.area.entered:connect(function() say('marker|' .. tostring(thing.name)) error('boom marker') end)
  end
  task.every(0.5, function() error('boom every') end)
  task.delay(1, chain)
  task.every(3, function()
    local n = 0
    for i = 1, 100000 do n = n + 1 end
    rounds = rounds + 1
    say('long|' .. rounds)
  end)
  say('ready|1')
end }
";

        private const string SfButton = "sf-button", SfLamp = "sf-lamp", SfTrap = "sf-trap", SfCheck = "sf-check", SfWall = "sf-wall";

        private IEnumerator RundScriptFailSection()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "WobblyScript");
            if (assembly == null)
            {
                Skip("s:scriptfail: failing Lua packs", "WobblyScript isn't in the plugins");
                _rundDone = true;
                yield break;
            }
            var ws = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
            var h = new Hearing { Main = FailMain };
            var folders = new List<string>();
            var others = new List<WorldSetting<bool>>();
            bool again = BuildMode.NoAgain;
            var log = new LogCapture(true);
            try
            {
                BuildMode.NoAgain = true;
                foreach (var (id, manifest, main) in new[] { (FailSyntaxId, FailSyntaxManifest, FailSyntaxMain), (FailLoopId, FailLoopManifest, FailLoopMain) })
                {
                    string dir = Path.Combine(BepInEx.Paths.GameRootPath, "CWAN", "scripts", id);
                    folders.Add(dir);
                    Directory.CreateDirectory(Path.Combine(dir, "server"));
                    File.WriteAllText(Path.Combine(dir, "wobblyscript.json"), manifest);
                    File.WriteAllText(Path.Combine(dir, "server", "main.lua"), main);
                }
                yield return SfRun(ws, h, others, log);
                RundErrors("scriptfail", log);
                var ours = log.Lines.Where(l => l.StartsWith("[Error:Map Overlay]", StringComparison.Ordinal) || l.StartsWith("[Error:Build Mode]", StringComparison.Ordinal)).ToList();
                Check("scriptfail: Map Overlay and Build Mode log no error", ours.Count == 0, string.Join(" | ", ours.Take(5).ToArray()));
            }
            finally
            {
                log.Dispose();
                BuildMode.NoAgain = again;
                Safely("scriptfail", h.Stop);
                foreach (var one in others) one.Value = false;
                foreach (var dir in folders)
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private string SfState(object ws, string id) =>
            ScriptCallOn(ScriptMember(ws, "Registry"), "Get", id) is object i ? $"{ScriptMember(i, "State")} {ScriptMember(i, "Reason")}" : "not found";

        // The number in the newest line of one kind.
        private static int SfCount(Hearing h, string start) =>
            h.Lines(start).Select(l => int.TryParse(l.Substring(start.Length), out int n) ? n : 0).DefaultIfEmpty(0).Max();

        // Flushes, loads the world again and waits for everything in the file.
        private IEnumerator SfReload(Outcome result)
        {
            _store.Flush();
            yield return RundWorldAgain(result);
            if (!result.Ok) { Check("scriptfail: the world loads again", false, result.Detail); yield break; }
            yield return RunaField(result);
            if (!result.Ok) yield break;
            var ids = RunaRecords().Select(r => r.Id).ToList();
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 30f, "the things after the reload");
            yield return Wait(3f);
        }

        // Stands on the button once: one press, and the lamp it's linked to goes over.
        private IEnumerator SfPress(string what, Vector3 away)
        {
            var live = RundLive(SfButton);
            var script = live?.GameObject.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c.GetType().Name == "StandButton");
            if (script == null) { Check($"{what}: the button is there", false, Named(live)); yield break; }
            var collider = script.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.isTrigger)
                ?? script.GetComponentInChildren<Collider>(true);
            var top = collider.bounds.center + Vector3.up * collider.bounds.extents.y;
            yield return StandUp(LocalPc(), away, top);
            yield return Wait(3f);
            int pressed = 0;
            Action<string, ModPlayer> onPress = (id, by) => { if (id == SfButton) pressed++; };
            Switches.Pressed += onPress;
            bool was = Overlay.IsSwitchOn(SfLamp);
            try
            {
                yield return StandUp(LocalPc(), top + Vector3.up * 0.5f, top + Vector3.forward);
                yield return Wait(6f);
            }
            finally { Switches.Pressed -= onPress; }
            Check($"{what}: the button still works", pressed == 1 && Overlay.IsSwitchOn(SfLamp) != was,
                $"{pressed} presses, lamp {Overlay.IsSwitchOn(SfLamp)}, was {was}");
            yield return StandUp(LocalPc(), away, top);
            yield return Wait(2f);
        }

        // The camera there, and the wall with this id is what's pointed at.
        private IEnumerator SfPoint(ModPlayer p, string id, string what, Outcome result)
        {
            var live = RundLive(id);
            if (live == null) { Check($"{what}: the wall stands", false, id); result.Ok = false; yield break; }
            var t = live.GameObject.transform;
            var face = t.position + Vector3.up * 2f;
            yield return RundCamera(p, face + t.forward * 7f + Vector3.up, face, what);
            yield return Wait(0.6f);
            result.Ok = MkPointed(p) == RundLive(id);
            Check($"{what}: the wall is what's pointed at", result.Ok, $"pointed at {Named(MkPointed(p))}");
        }

        private IEnumerator SfRun(object ws, Hearing h, List<WorldSetting<bool>> others, LogCapture log)
        {
            var at = new Outcome();
            yield return RundOpenGround("scriptfail", at);
            if (!at.Ok) yield break;
            var middle = OnGround(_field + new Vector3(0f, 0f, -18f));
            Vector3 On(float x, float z) => OnGround(middle + new Vector3(x, 0f, z));
            Vector3 trap = On(0f, 8f), check = On(-12f, 0f), button = On(10f, 0f);

            var records = new StringBuilder();
            foreach (var (id, label, pos, size) in new[] { (SfTrap, "Trap", trap, new Vector3(6f, 4f, 4f)), (SfCheck, "Check", check, new Vector3(5f, 3f, 4f)) })
            {
                var line = new StringBuilder();
                RundLine(line, id, Shapes.MarkerBox, pos, 0f, size.x, size.y, size.z, "blue");
                records.Append(records.Length > 0 ? "," : "").Append(Labelled(line.ToString(), label));
            }
            records.Append(',').Append(Labelled(RunaLine(SfButton, PressHot, "Hot button", button), "Hot button"));
            RundFloorLine(records, "sf-floor", button + new Vector3(0f, 0.05f, -6f));
            LampLine(records, SfLamp, Shapes.LampDome, button + new Vector3(0f, 3.2f, -6f));
            RundLine(records, SfWall, "wall", On(0f, -8f), 0f, 4f, 4f, 0.25f);

            yield return HearStart("scriptfail", records, who =>
            {
                var settings = (IDictionary)ScriptMember(ws, "PackSettings");
                foreach (var id in new[] { FailSyntaxId, FailLoopId })
                {
                    var on = (WorldSetting<bool>)settings[id];
                    if (on == null) return false;
                    on.Value = true;
                    others.Add(on);
                }
                return Overlay.SetLinks(SfButton, new[] { SfLamp }, who) && KlChoose(SfTrap, who, MarkerSpec.Kill)
                    && KlChoose(SfCheck, who, MarkerSpec.Checkpoint);
            }, h);
            if (!h.Ok || !h.Pack) yield break;
            var p = Player(0);
            Check("scriptfail 1: the pack with the syntax error is refused", SfState(ws, FailSyntaxId).StartsWith("Refused", StringComparison.Ordinal),
                SfState(ws, FailSyntaxId));

            // In play, with the functions of the button and the markers raising.
            yield return SfPress("scriptfail 2", On(10f, 4f));
            yield return KlReach("scriptfail 2", check);
            yield return KlKilled("scriptfail 2: back at the checkpoint", check, trap);
            Check("scriptfail 2: the button's and the markers' functions ran",
                h.Lines("button|").Count > 0 && h.Lines("marker|Check").Count > 0 && h.Lines("marker|Trap").Count > 0, h.All());

            // Building, while the timers go on raising and the long loop goes on.
            int chain = SfCount(h, "chain|"), rounds = SfCount(h, "long|");
            var flying = new Outcome();
            yield return RundFly(p, "scriptfail 3", flying);
            if (!flying.Ok) yield break;
            KitProbe.Window(p)?.Close();
            var hand = new Outcome();
            yield return RundHold(p, "wall", hand);
            if (!hand.Ok) yield break;
            var made = new List<string>();
            var spot = On(-7f, -12f);
            yield return MkPut(p, "wall", spot + new Vector3(0f, 5f, -8f), spot, "scriptfail 3, place", made);
            yield return MkHandEmpty(p);
            string wall = made.Count == 1 ? made[0] : null;
            if (wall == null) yield break;

            var aimed = new Outcome();
            var was = (float[])RunaItem(wall).Pos.Clone();
            yield return SfPoint(p, wall, "scriptfail 4, move", aimed);
            if (aimed.Ok)
            {
                yield return Tap(p, ModFlyButton.Use);
                yield return Wait(1f);
                Check("scriptfail 4: the wall is picked up", BuildMode.HeldBy(p) != null, RundTitle(p));
                var to = On(7f, -12f);
                yield return RundCamera(p, to + new Vector3(0f, 5f, -8f), to, "scriptfail 4, put down");
                yield return Wait(1f);
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(2f);
                _store.Flush();
                var moved = RunaItem(wall);
                float far = moved == null ? 0f : Vector3.Distance(RundPoint(moved.Pos), RundPoint(was));
                Check("scriptfail 4: the wall is moved", far > 8f && BuildMode.HeldBy(p) == null, $"{far:F1} m, {RundSays(moved)}");
                yield return MkHandEmpty(p);
            }

            yield return PtEnter(p, aimed);
            if (aimed.Ok)
            {
                var planted = RundLive(SfWall).GameObject.transform;
                var face = planted.position + Vector3.up * 2f;
                yield return RundCamera(p, face + planted.forward * 7f + Vector3.up, face, "scriptfail 5, paint");
                yield return PtStep(p, 0);
                yield return PtColour(p, PtGreen);
                yield return PtClick(p);
                _store.Flush();
                Check("scriptfail 5: the wall is painted", PtFront(SfWall) == PtGreen, PtSides(SfWall));
            }
            yield return PtBuildMode(p);

            _store.Flush();
            var before = SkLines();
            yield return SfPoint(p, wall, "scriptfail 6, delete", aimed);
            if (aimed.Ok)
            {
                yield return Tap(p, ModFlyButton.Delete);
                yield return Wait(2f);
                _store.Flush();
                Check("scriptfail 6: the wall is deleted", RunaItem(wall) == null, RundSays(RunaItem(wall)));
                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(3f);
                _store.Flush();
                string differs = StackRules.Same(before, SkLines());
                Check("scriptfail 7: undo brings it back as it was", differs == null && RundLive(wall) != null, differs ?? "");
            }
            Check("scriptfail 8: the timers and the long loop went on meanwhile", SfCount(h, "chain|") > chain && SfCount(h, "long|") > rounds,
                $"chain {chain} to {SfCount(h, "chain|")}, long {rounds} to {SfCount(h, "long|")}");

            var cut = new Outcome();
            yield return RunaWait(() => SfState(ws, FailLoopId).StartsWith("Faulted", StringComparison.Ordinal), 45f, "the endless loops' pack", cut);
            Check("scriptfail 8: WobblyScript has stopped the pack with the endless loops", cut.Ok, SfState(ws, FailLoopId));
            Check("scriptfail 8: the failing pack is still on", SfState(ws, HearId).StartsWith("Running", StringComparison.Ordinal), SfState(ws, HearId));
            var lines = log.Lines;
            var missing = new[] { "boom button", "boom marker", "boom every", "boom chain", "stopped after", "aborted: ", "faulted: " }
                .Where(t => !lines.Any(l => l.Contains("[cwan-s") && l.Contains(t))).ToArray();
            Check("scriptfail 8: WobblyScript logged each of the faults", missing.Length == 0, string.Join(", ", missing));

            // Saved, loaded, and the markers do their job again.
            _store.Flush();
            var saved = SkLines();
            var back = new Outcome();
            yield return SfReload(back);
            if (!back.Ok) yield break;
            string other = StackRules.Same(saved, SkLines());
            var ids = RunaRecords().Select(r => r.Id).ToList();
            Check("scriptfail 9: saved and loaded, everything is as it was", other == null && ids.Contains(wall) && ids.All(i => RundLive(i) != null),
                other ?? $"{ids.Count(i => RundLive(i) != null)} of {ids.Count} stand");
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Wait(3f);
            yield return KlReach("scriptfail 9", check);
            yield return KlKilled("scriptfail 9: back at the checkpoint", check, trap);
            _rundDone = true;
        }
    }
}
