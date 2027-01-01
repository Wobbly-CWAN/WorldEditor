// s:script, version 0.4.0: a real Lua pack in the game. The pack below is written into CWAN/scripts/, switched on and
// allowed for this world, and its mode started: it finds a gate and a lamp by name, opens, colours and reads them back and
// is refused once. Out of Build Mode that shows in the world, with one picture at night, "rund-script"; in Build Mode the
// map's state does. Then a hand colours one lamp, the pack is stopped, and the world is loaded again without it.
// WobblyScript is reached by reflection, so this
// project doesn't build against it; without it in the plugins the section says SKIP.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using BepInEx.Logging;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string ScriptPackId = "cwan-ssc";

        private const string ScriptPackManifest = @"{
  ""id"": ""cwan-ssc"", ""name"": ""Build Mode self-test"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""uses"": { ""mapoverlay.things"": 1 }, ""permissions"": [""mapoverlay.things""],
  ""modes"": [{ ""id"": ""things"", ""name"": ""Things"" }]
}";

        private const string ScriptPackMain = @"local things = use('mapoverlay.things')
local function say(key, value) print('ssc ' .. key .. '=' .. tostring(value)) end

modes.register{ id = 'things', on_start = function()
  local gate, why = things.find('Script gate', 'door')
  local lamp = things.find('Script lamp', 'light')
  local two = things.find('script LAMP two', 'light')
  say('found', gate ~= nil and lamp ~= nil and two ~= nil)
  if not (gate and lamp and two) then say('why', why) return end
  say('before', tostring(gate.door.is_open) .. ' ' .. tostring(lamp.light.color == color.red))
  gate.door.is_open = true
  lamp.light.color = color.red
  two.light.color = color.red
  say('read', tostring(gate.door.is_open) .. ' ' .. tostring(lamp.light.color == color.red))
  local ok, no = pcall(function() lamp.light.brightness = 5 end)
  say('refused', not ok)
  say('reason', no)
  say('done', true)
end }
";

        private static object ScriptMember(object on, string name)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var type = on as Type ?? on.GetType();
            var target = on is Type ? null : on;
            var property = type.GetProperty(name, all);
            if (property != null) return property.GetValue(target);
            var field = type.GetField(name, all);
            if (field == null) throw new MissingMemberException(type.Name, name);
            return field.GetValue(target);
        }

        private static object ScriptCallOn(object on, string name, params object[] args) =>
            on.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(on, args);

        private static string Labelled(string line, string label) => line.Substring(0, line.Length - 1) + ",\"label\":\"" + label + "\"}";

        private IEnumerator RundScriptSection()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "WobblyScript");
            if (assembly == null)
            {
                Skip("s:script: a Lua pack", "WobblyScript isn't in the plugins");
                _rundDone = true;
                yield break;
            }
            var ws = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
            var at = new Outcome();
            yield return RundOpenGround("script", at);
            if (!at.Ok) yield break;

            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var records = new StringBuilder();
            var middle = OnGround(_field + new Vector3(0f, 0f, -18f)) + Vector3.up * 0.05f;
            foreach (var (id, x, label) in new[] { ("ssc-one", -6f, "Script lamp"), ("ssc-two", 0f, "Script lamp two") })
            {
                RundFloorLine(records, "floor-" + id, middle + new Vector3(x, 0f, 0f));
                var lamp = new StringBuilder();
                LampLine(lamp, id, Shapes.LampDome, middle + new Vector3(x, 3.2f, 0f));
                records.Append(',').Append(Labelled(lamp.ToString(), label));
            }
            records.Append(',').Append(Labelled(RunaLine("ssc-gate", ScriptedGate, "Gate", middle + new Vector3(8f, 0f, 0f)), "Script gate"));

            string dir = Path.Combine(BepInEx.Paths.GameRootPath, "CWAN", "scripts", ScriptPackId);
            var said = new List<string>();
            var log = (ManualLogSource)ScriptMember(ws, "LogSource");
            EventHandler<LogEventArgs> hear = (sender, line) =>
            {
                var text = line.Data?.ToString() ?? "";
                if (text.Contains(ScriptPackId)) said.Add(text);
            };
            string Said(string key) => said.Select(l => l.Contains("ssc " + key + "=") ? l.Substring(l.IndexOf("ssc " + key + "=", StringComparison.Ordinal) + key.Length + 5) : null)
                .LastOrDefault(v => v != null);
            WorldSetting<bool> on = null;
            ConfigEntry<bool> allowed = null;
            var mode = (WorldSetting<string>)ScriptMember(ws, "ModeSetting");
            log.LogEvent += hear;
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "server"));
                File.WriteAllText(Path.Combine(dir, "wobblyscript.json"), ScriptPackManifest);
                File.WriteAllText(Path.Combine(dir, "server", "main.lua"), ScriptPackMain);
                ScriptCallOn(ws, "Rescan", false);
                on = (WorldSetting<bool>)((IDictionary)ScriptMember(ws, "PackSettings"))[ScriptPackId];
                if (on == null) { Check("script 1: WobblyScript finds the pack", false, dir); yield break; }
                on.Value = true;
                allowed = (ConfigEntry<bool>)ScriptCallOn(ws, "Approval", ScriptPackId, "mapoverlay.things");
                allowed.Value = true;

                // Packs start as a world loads.
                var ready = new Outcome();
                yield return RundPlant("script", records, ready);
                if (!ready.Ok) yield break;
                _store.Flush();
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check("script 1: the world loads again", false, again.Detail); yield break; }
                var field = new Outcome();
                yield return RunaField(field);
                if (!field.Ok) yield break;
                yield return RunaWait(() => RundLive("ssc-one") != null && RundLive("ssc-two") != null && SwThing("ssc-gate") != null, 30f, "the things after the reload");
                yield return Wait(5f);

                object Info() => ScriptCallOn(ScriptMember(ws, "Registry"), "Get", ScriptPackId);
                string State() => Info() is object i ? $"{ScriptMember(i, "State")} {ScriptMember(i, "Reason")}" : "not found";
                Check("script 1: the pack runs", State().StartsWith("Running", StringComparison.Ordinal), State());
                if (!State().StartsWith("Running", StringComparison.Ordinal)) yield break;

                var p = Player(0);
                BuildMode.CameraOf(p)?.Stop();
                var left = new Outcome();
                yield return Until(() => !BuildMode.AnyBuilding, 10f, left);
                Check("script 1: out of Build Mode", left.Ok, RundWhy(p));
                if (!left.Ok) yield break;
                yield return Wait(2f);

                var one = LampLight("ssc-one");
                var two = LampLight("ssc-two");
                var gate = SwThing("ssc-gate");
                if (one == null || two == null || gate == null) { Check("script 1: the lamps and the gate are there", false); yield break; }
                Color own = one.color, ownTwo = two.color;
                Check("script 1: the gate starts shut", gate.State() == 0, $"state {gate.State()}");
                string map = ScriptMap(), states = ScriptStates();
                var lines = SkLines();
                int steps = Overlay.UndoCount(p);

                string Colours2() => $"one {LampLight("ssc-one")?.color}, two {LampLight("ssc-two")?.color}, gate {SwThing("ssc-gate")?.State()}";
                // The gate and the lamps as the pack has them or as the map does; the second lamp also as a hand has it.
                void Shows(string what, bool script, bool hand)
                {
                    Check($"{what}: the gate", SwThing("ssc-gate")?.State() == (script ? 1 : 0), Colours2());
                    var first = LampLight("ssc-one");
                    Check($"{what}: the first lamp", first != null && (script ? ScriptRed(first) : first.color == own), $"{Colours2()}, its own {own}");
                    var second = LampLight("ssc-two");
                    Check($"{what}: the second lamp", second != null && (hand ? second.color.g > 0.9f && second.color.r < 0.1f
                        : script ? ScriptRed(second) : second.color == ownTwo), $"{Colours2()}, its own {ownTwo}");
                }

                mode.Value = ScriptPackId + ":things";
                var done = new Outcome();
                yield return RunaWait(() => Said("done") != null || Said("why") != null, 15f, "the pack's lines", done);
                Check("script 2: finds the gate and both lamps by name", Said("found") == "true", $"found {Said("found")}, {Said("why")}");
                Check("script 2: reads the map's state, then its own", Said("before") == "false false" && Said("read") == "true true",
                    $"before {Said("before")}, after {Said("read")}");
                Check("script 2: a brightness of 5 is refused", Said("refused") == "true" && (Said("reason") ?? "").Contains("0 to 2"),
                    $"{Said("refused")}: {Said("reason")}");
                yield return Wait(8f);
                Shows("script 3, in play", true, false);
                yield return SetHour(LampNight);
                Screen.SetResolution(1280, 720, screen.mode);
                yield return Wait(2f);
                yield return Look("script", middle + new Vector3(1f, 5f, 14f), middle + new Vector3(1f, 1.5f, 0f), 2f);
                yield return Shot("rund-script");
                yield return EndCamera();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                yield return SetHour(LampDay);
                Check("script 3: nothing of it is in the map or in undo", ScriptMap() == map && Overlay.UndoCount(p) == steps,
                    $"{Overlay.UndoCount(p)} steps after {steps}; {StackRules.Same(lines, SkLines()) ?? "the records are the same"}");

                BuildMode.Start(p);
                yield return Wait(0.5f);
                string told = NotifyText(LocalPc(), "Upper center");
                Check("script 4: the player is told why the doors and lamps changed", told == BuildMode.ScriptsWaitLine, $"shows '{told}'");
                yield return Wait(8f);
                Shows("script 4, in Build Mode", false, false);
                Check("script 4: the pack still runs and reads its own", State().StartsWith("Running", StringComparison.Ordinal) && Overlay.ScriptIsOn("ssc-gate"),
                    $"{State()}, the gate reads {Overlay.ScriptIsOn("ssc-gate")}");
                Check("script 4: nothing of it is in the map", ScriptMap() == map, StackRules.Same(lines, SkLines()) ?? "");

                var built = Overlay.BuiltShape("ssc-two");
                Check("script 5: a hand colours the second lamp", built != null && Overlay.SetColour(built, Overlay.LightPart, "#00ff00"), "refused");
                yield return Wait(1f);
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(8f);
                Shows("script 5, in play again", true, true);

                var scheduler = ScriptMember(ws, "Scheduler");
                var pack = ((IEnumerable)ScriptMember(scheduler, "Packs")).Cast<object>()
                    .FirstOrDefault(x => (string)ScriptMember(ScriptMember(x, "Info"), "Id") == ScriptPackId);
                if (pack == null) { Check("script 6: the running pack is found", false); yield break; }
                ScriptCallOn(pack, "Stop", "the self-test", true);
                yield return Wait(8f);
                Check("script 6: the pack is stopped", State().StartsWith("Stopped", StringComparison.Ordinal), State());
                Shows("script 6, stopped", false, true);

                _store.Flush();
                string hand = RunaLines(new[] { "ssc-two" }), other = StackRules.Same(lines, SkLines(), "ssc-two");
                Check("script 7: the file holds nothing of the script's",
                    other == null && hand.Contains("#00ff00") && !hand.Contains("#ff0000") && ScriptStates() == states,
                    $"{other}; {hand}; states '{ScriptStates()}', were '{states}'");

                mode.Value = "none";
                on.Value = false;
                var reload = new Outcome();
                yield return RundWorldAgain(reload);
                if (!reload.Ok) { Check("script 7: the world loads again", false, reload.Detail); yield break; }
                var back = new Outcome();
                yield return RunaField(back);
                if (!back.Ok) yield break;
                yield return RunaWait(() => LampLight("ssc-one") != null && LampLight("ssc-two") != null && SwThing("ssc-gate") != null, 30f,
                    "the things without the pack");
                BuildMode.CameraOf(Player(0))?.Stop();
                yield return Wait(3f);
                Shows("script 7, saved and loaded without the pack", false, true);
            }
            finally
            {
                log.LogEvent -= hear;
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                mode.Value = "none";
                if (on != null) on.Value = false;
                if (allowed != null) allowed.Value = false;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            _rundDone = true;
        }

        // WobblyScript's color.red, #E53935.
        private static bool ScriptRed(Light light) => light != null && Mathf.Abs(light.color.r - 0.898f) < 0.02f
            && Mathf.Abs(light.color.g - 0.224f) < 0.02f && Mathf.Abs(light.color.b - 0.208f) < 0.02f;
    }
}
