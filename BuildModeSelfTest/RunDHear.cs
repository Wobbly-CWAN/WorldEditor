// What scripts hear, in the game, version 0.4.0. A small Lua pack connects every button and marker of the planted map,
// logs each event and shows it in the game's banner. s:press: the character stands on the game's own buttons, which
// switch a lamp and a gate. s:marker 12: a marker entered and left on foot, by car and by plane, and one that holds a gate.
// WobblyScript is reached by reflection (RunDScript.cs); without it in the plugins the pack's lines say SKIP.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private const string HearId = "cwan-shr";

        private const string HearManifest = @"{
  ""id"": ""cwan-shr"", ""name"": ""Build Mode self-test hearing"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""uses"": { ""mapoverlay.things"": 1 }, ""permissions"": [""mapoverlay.things""]
}";

        private const string HearMain = @"local things = use('mapoverlay.things')
local function who(player) return player and player.name or 'nobody' end
local function say(line)
  print('shr ' .. line)
  players.banner((string.gsub(line, '[<>%c]', '')), { replace = 'shr' })
end

commands.register{ id = 'hear', run = function()
  local buttons, areas = things.all('button'), things.all('area')
  for _, thing in ipairs(buttons) do
    local name = thing.name or thing.kind
    thing.button.pressed:connect(function(player) say('pressed|' .. name .. '|' .. who(player)) end)
    thing.button.released:connect(function() say('released|' .. name) end)
  end
  for _, thing in ipairs(areas) do
    local name = thing.name or thing.kind
    thing.area.entered:connect(function(player, forward) say('entered|' .. name .. '|' .. who(player) .. '|' .. tostring(forward)) end)
    thing.area.left:connect(function(player) say('left|' .. name .. '|' .. who(player)) end)
  end
  print('shr ready|' .. #buttons .. '|' .. #areas)
end }
";

        private sealed class Hearing
        {
            internal bool Ok, Pack;
            internal bool Mode;   // the pack has the game mode 'hear'; the others have the command 'hear'
            internal string Manifest = HearManifest, Main = HearMain;
            internal string[] Permissions = { "mapoverlay.things" };
            internal readonly List<string> Said = new List<string>();
            internal Action Stop = () => { };

            internal List<string> Lines(string start) => Said.Where(l => l.StartsWith(start, StringComparison.Ordinal)).ToList();
            internal string All() => "[" + string.Join(", ", Said.ToArray()) + "]";
        }

        // Types cmd <words> as that player, with the host's rights. True when a pack took it.
        private static bool ScriptSay(ModPlayer by, params string[] words)
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "WobblyScript");
            var ws = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
            var commands = ScriptMember(ScriptMember(ws, "Scheduler"), "Commands");
            var args = new object[] { words.ToList(), (uint?)by.NetworkId, false, true, null };
            var said = (string)commands.GetType().GetMethod("Run").Invoke(commands, args);
            Info($"[rund] cmd {string.Join(" ", words)}: {said}");
            return !(bool)args[4];
        }

        // The records planted, `edit` run on them, and, with WobblyScript, the pack switched on and the world loaded again
        // so that it runs. Without records the file stays as it is and the world is loaded again with or without the pack.
        // Leaves the character out of Build Mode. The caller calls h.Stop, also after a failure.
        // Build Mode is closed while a game mode runs, so a pack that is there beside building has none: its command starts it.
        private IEnumerator HearStart(string tag, StringBuilder records, Func<ModPlayer, bool> edit, Hearing h)
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "WobblyScript");
            object ws = null;
            WorldSetting<bool> on = null;
            var allowed = new List<ConfigEntry<bool>>();
            WorldSetting<string> mode = null;
            if (assembly == null) Skip($"{tag}: a Lua pack hears it", "WobblyScript isn't in the plugins");
            else
            {
                ws = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
                var log = (ManualLogSource)ScriptMember(ws, "LogSource");
                EventHandler<LogEventArgs> hear = (sender, line) =>
                {
                    var text = line.Data?.ToString() ?? "";
                    int at = text.IndexOf("shr ", StringComparison.Ordinal);
                    if (at >= 0 && text.Contains(HearId)) h.Said.Add(text.Substring(at + 4));
                };
                string dir = Path.Combine(BepInEx.Paths.GameRootPath, "CWAN", "scripts", HearId);
                mode = (WorldSetting<string>)ScriptMember(ws, "ModeSetting");
                log.LogEvent += hear;
                h.Stop = () =>
                {
                    log.LogEvent -= hear;
                    mode.Value = "none";
                    if (on != null) on.Value = false;
                    foreach (var one in allowed) one.Value = false;
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                };
                Directory.CreateDirectory(Path.Combine(dir, "server"));
                File.WriteAllText(Path.Combine(dir, "wobblyscript.json"), h.Manifest);
                File.WriteAllText(Path.Combine(dir, "server", "main.lua"), h.Main);
                ScriptCallOn(ws, "Rescan", false);
                on = (WorldSetting<bool>)((IDictionary)ScriptMember(ws, "PackSettings"))[HearId];
                on.Value = true;
                foreach (var permission in h.Permissions)
                {
                    var one = (ConfigEntry<bool>)ScriptCallOn(ws, "Approval", HearId, permission);
                    one.Value = true;
                    allowed.Add(one);
                }
            }

            if (records != null)
            {
                var ready = new Outcome();
                yield return RundPlant(tag, records, ready);
                if (!ready.Ok) yield break;
            }
            var p = Player(0);
            Check($"{tag}: the map is set up", edit(p), "an edit was refused");
            yield return Wait(1f);
            _store.Flush();
            if (ws != null || records == null)
            {
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check($"{tag}: the world loads again", false, again.Detail); yield break; }
                var field = new Outcome();
                yield return RunaField(field);
                if (!field.Ok) yield break;
                var ids = RunaRecords().Select(r => r.Id).ToList();
                yield return RunaWait(() => ids.All(i => RundLive(i) != null), 30f, "the things after the reload");
                yield return Wait(3f);
            }
            p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            var left = new Outcome();
            yield return Until(() => !BuildMode.AnyBuilding, 10f, left);
            if (!left.Ok) { Check($"{tag}: out of Build Mode", false, RundWhy(p)); yield break; }
            if (ws != null)
            {
                if (h.Mode) mode.Value = HearId + ":hear";
                else if (!ScriptSay(p, "hear")) Check($"{tag}: the pack takes its command", false, "refused");
                var started = new Outcome();
                yield return RunaWait(() => h.Lines("ready|").Count > 0, 15f, "the pack's ready line", started);
                var info = ScriptCallOn(ScriptMember(ws, "Registry"), "Get", HearId);
                Check($"{tag}: the Lua pack runs and has connected", started.Ok,
                    info == null ? "not found" : $"{ScriptMember(info, "State")} {ScriptMember(info, "Reason")}");
                h.Pack = started.Ok;
                if (started.Ok) Info($"[rund] {tag}: the pack connected {h.Lines("ready|")[0]} (buttons|areas)");
            }
            // A press counts only once a thing has stood a while.
            yield return Wait(5f);
            h.Ok = true;
        }

        // ------------------------------------------------------------------ s:press

        private const string PressHot = "cfc1d20332626084caaa5a79a80b1ef8", PressRemote = "1f36308f58fb34d4f81693adc73c197b";

        private IEnumerator RundPressSection()
        {
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var at = new Outcome();
            yield return RundOpenGround("press", at);
            if (!at.Ok) yield break;
            var middle = OnGround(_field + new Vector3(0f, 0f, -18f)) + Vector3.up * 0.05f;
            var buttons = new[] { ("ssp-hot", PressHot, "Hot button", -4f), ("ssp-remote", PressRemote, "Remote button", 4f) };
            var records = new StringBuilder();
            foreach (var (id, key, label, x) in buttons)
                records.Append(records.Length > 0 ? "," : "").Append(Labelled(RunaLine(id, key, label, OnGround(middle + new Vector3(x, 0f, 0f))), label));
            RundFloorLine(records, "ssp-floor", middle + new Vector3(0f, 0f, -6f));
            var lamp = new StringBuilder();
            LampLine(lamp, "ssp-lamp", Shapes.LampDome, middle + new Vector3(0f, 3.2f, -6f));
            records.Append(',').Append(lamp.ToString());
            records.Append(',').Append(RunaLine("ssp-gate", ScriptedGate, "Gate", OnGround(middle + new Vector3(0f, 0f, -14f))));

            var pressed = new List<(string Id, ModPlayer By)>();
            var released = new List<string>();
            Action<string, ModPlayer> onPress = (id, by) => pressed.Add((id, by));
            Action<string> onRelease = released.Add;
            var h = new Hearing();
            Switches.Pressed += onPress;
            Switches.Released += onRelease;
            try
            {
                yield return HearStart("press 1", records,
                    who => buttons.All(b => Overlay.SetLinks(b.Item1, new[] { "ssp-lamp", "ssp-gate" }, who)), h);
                if (!h.Ok) yield break;
                var p = Player(0);
                foreach (var (id, key, label, x) in buttons)
                {
                    var away = OnGround(middle + new Vector3(x, 0f, 6f));
                    yield return StandUp(LocalPc(), away, middle);
                    var live = RundLive(id);
                    var script = live?.GameObject.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c.GetType().Name == "StandButton");
                    if (script == null) { Check($"press, {label}: it has a button", false, Named(live)); continue; }
                    var collider = script.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.isTrigger)
                        ?? script.GetComponentInChildren<Collider>(true);
                    var top = collider.bounds.center + Vector3.up * collider.bounds.extents.y;
                    yield return Wait(2f);
                    pressed.Clear();
                    released.Clear();
                    h.Said.Clear();
                    bool lampWas = Overlay.IsSwitchOn("ssp-lamp"), gateWas = Overlay.IsSwitchOn("ssp-gate");
                    string Says() => $"pressed [{string.Join(", ", pressed.Select(e => e.Id + " by " + (e.By == null ? "nobody" : "player " + e.By.NetworkId)).ToArray())}], "
                        + $"released {released.Count}, lamp {Overlay.IsSwitchOn("ssp-lamp")} (was {lampWas}), gate {Overlay.IsSwitchOn("ssp-gate")} (was {gateWas}), pack {h.All()}";

                    yield return StandUp(LocalPc(), top + Vector3.up * 0.5f, top + Vector3.forward);
                    yield return Wait(2f);
                    if (id == "ssp-hot") yield return Shot("rund-press-1");
                    var on = GameFields.OnButtons(live.GameObject);
                    var chr = LocalPc().GetPlayerCharacter();
                    var body = chr.GetPlayerBody();
                    bool Mine(Collider c) => c.transform.IsChildOf(chr.transform) || body != null && c.transform.IsChildOf(body.transform);
                    Info($"[rund] press, {label}: the button's own list has {(on == null ? "not been readable" : on.Count + " colliders")}: "
                        + (on == null ? "" : string.Join(", ", on.Select(c => c.name + (Mine(c) ? " (the player)" : " of " + c.transform.root.name)).ToArray())));
                    Check($"press, {label}: the list of who is on it has the player", on != null && on.Any(Mine), on == null ? "no list" : $"{on.Count} colliders");
                    yield return Wait(6f);
                    Check($"press, {label}: standing on it gives one event, with the player",
                        pressed.Count == 1 && pressed[0].Id == id && pressed[0].By?.NetworkId == p.NetworkId, Says());
                    Check($"press, {label}: the lamp and the gate switched once",
                        Overlay.IsSwitchOn("ssp-lamp") != lampWas && Overlay.IsSwitchOn("ssp-gate") != gateWas, Says());
                    if (h.Pack)
                    {
                        var lines = h.Lines("pressed|");
                        Check($"press, {label}: the script heard it once, with the player's name",
                            lines.Count == 1 && lines[0].StartsWith("pressed|" + label + "|", StringComparison.Ordinal) && !lines[0].EndsWith("|nobody", StringComparison.Ordinal), h.All());
                    }

                    yield return StandUp(LocalPc(), away, middle);
                    yield return Wait(3f);
                    Check($"press, {label}: stepping off releases once and presses nothing", released.Count == 1 && pressed.Count == 1, Says());
                    yield return StandUp(LocalPc(), top + Vector3.up * 0.5f, top + Vector3.forward);
                    yield return Wait(3f);
                    Check($"press, {label}: the second step gives the second event, and both switch back",
                        pressed.Count == 2 && pressed[1].By?.NetworkId == p.NetworkId && Overlay.IsSwitchOn("ssp-lamp") == lampWas
                        && Overlay.IsSwitchOn("ssp-gate") == gateWas && (!h.Pack || h.Lines("pressed|").Count == 2), Says());
                    Info($"[rund] press, {label}: the script heard {h.All()}");
                    yield return StandUp(LocalPc(), away, middle);
                    yield return Wait(2f);
                }
                BuildMode.Start(p);
                yield return Wait(1f);
                KitProbe.Window(p)?.Close();
            }
            finally
            {
                Switches.Pressed -= onPress;
                Switches.Released -= onRelease;
                h.Stop();
            }
            _rundDone = true;
        }

        // ------------------------------------------------------------------ s:marker 12

        private const string YellowPlane = "401b180b1fd5d2244816f8c7f9c14c78";

        private IEnumerator MkTravel(ModPlayer p)
        {
            yield return MkHandEmpty(p);
            // Part 10 ends out at sea, where nothing planted on the open ground is built.
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            var at = OnGround(_mkAt + new Vector3(0f, 0f, -20f));
            var records = new StringBuilder();
            var box = new StringBuilder();
            RundLine(box, "mk-t-box", Shapes.MarkerBox, at, 0f, 8f, 5f, 8f, "blue");
            records.Append(Labelled(box.ToString(), "Test box"));
            var hold = new StringBuilder();
            var holdAt = OnGround(at + new Vector3(14f, 0f, 0f));
            // The character runs on 2 to 3 m after a walk: the box is deep enough to still hold them then.
            RundLine(hold, "mk-t-hold", Shapes.MarkerBox, holdAt, 0f, 10f, 3f, 10f, "blue");
            records.Append(',').Append(Labelled(hold.ToString(), "Gate box"));
            var lamp = Shapes.Find(Shapes.LampRound).Sizes[0];
            RundLine(records, "mk-t-lamp", Shapes.LampRound, at + new Vector3(-8f, 4f, 0f), 0f, lamp[0], lamp[1], lamp[2]);
            records.Append(',').Append(RunaLine("mk-t-gate", ScriptedGate, "Gate", OnGround(holdAt + new Vector3(0f, 0f, 14f))));

            bool Set(ModPlayer who, string id, Func<MapItem, bool> change)
            {
                var live = RundLive(id);
                return live != null && Overlay.EditMarker(live, who, "changed", change);
            }
            var visits = new List<Visit>();
            Action<Visit> seen = v =>
            {
                visits.Add(v);
                Info($"[rund] marker 12, visit {v}, {MkHips(Player(0))}");
            };
            var h = new Hearing();
            MarkerWatch.Visited += seen;
            try
            {
                yield return HearStart("marker 12", records, who =>
                    Set(who, "mk-t-box", r => MarkerSpec.SetDoes(r, MarkerSpec.Switch))
                    && Set(who, "mk-t-box", r => MarkerSpec.SetWho(r, MarkerSpec.Vehicles, true))
                    && Set(who, "mk-t-box", r => MarkerSpec.SetWho(r, MarkerSpec.Planes, true))
                    && Set(who, "mk-t-hold", r => MarkerSpec.SetDoes(r, MarkerSpec.Switch))
                    && Set(who, "mk-t-hold", r => MarkerSpec.SetFlag(r, "hold", true))
                    && Overlay.SetLinks("mk-t-box", new[] { "mk-t-lamp" }, who)
                    && Overlay.SetLinks("mk-t-hold", new[] { "mk-t-gate" }, who), h);
                if (!h.Ok) yield break;
                uint me = Player(0).NetworkId;
                string Told(string marker) => string.Join(", ", visits.Where(v => v.Marker == marker).Select(v => v.ToString()).ToArray());
                bool InAndOut(string marker)
                {
                    var mine = visits.Where(v => v.Marker == marker).ToList();
                    return mine.Count == 2 && mine[0].Entered && mine[0].Forward && mine[0].Player == me && !mine[1].Entered && mine[1].Player == me;
                }
                void Forget()
                {
                    visits.Clear();
                    h.Said.Clear();
                }
                // Once in, once out, the lamp switched once, the script told the same, nothing of it in the file.
                void Passed(string how, bool lampWas, Dictionary<string, string> file)
                {
                    Check($"marker 12, {how}: one in and one out", InAndOut("mk-t-box"), $"[{Told("mk-t-box")}]");
                    Check($"marker 12, {how}: the lamp switched once", Overlay.IsSwitchOn("mk-t-lamp") != lampWas, $"on {Overlay.IsSwitchOn("mk-t-lamp")}, was {lampWas}");
                    if (h.Pack)
                        Check($"marker 12, {how}: the script heard one entered and one left",
                            h.Lines("entered|Test box|").Count == 1 && h.Lines("left|Test box|").Count == 1 && h.Lines("entered|Test box|")[0].EndsWith("|true", StringComparison.Ordinal),
                            h.All());
                    Info($"[rund] marker 12, {how}: the script heard {h.All()}");
                    string changed = StackRules.Same(file, SkLines());
                    Check($"marker 12, {how}: nothing of it is in the map", changed == null, changed ?? "");
                }

                // On foot.
                var before = OnGround(at + new Vector3(0f, 0f, -9f));
                yield return StandUp(LocalPc(), before, at);
                yield return Wait(1f);
                Forget();
                bool lampOn = Overlay.IsSwitchOn("mk-t-lamp");
                _store.Flush();
                var lines = SkLines();
                yield return WalkTowards(OnGround(at + new Vector3(0f, 0f, 9f)), 12f);
                yield return Wait(1.5f);
                Passed("on foot", lampOn, lines);

                // By car and by plane: entered outside the box, then pushed through it.
                foreach (var (how, key, start) in new[] { ("by car", Item("Hatchback").Key, -11f), ("by plane", YellowPlane, -14f) })
                {
                    yield return StandUp(LocalPc(), OnGround(at + new Vector3(-7f, 0f, start)), at);
                    var from = OnGround(at + new Vector3(0f, 0f, start));
                    bool answered = false;
                    ModWorldObject vehicle = null;
                    Overlay.Take(key, from + Vector3.up, Quaternion.identity, (r, x) => { answered = true; vehicle = x; });
                    yield return RunaWait(() => answered && (vehicle == null || vehicle.IsReady || vehicle.IsHeld), 25f, "a vehicle " + how);
                    if (vehicle == null || !vehicle.IsValid) { Check($"marker 12, {how}: a vehicle is made", false); continue; }
                    if (!vehicle.IsHeld) vehicle.Hold();
                    var moved = new Outcome();
                    yield return RunaMove(vehicle, from + Vector3.up * (0.1f - vehicle.LocalBox.min.y), Quaternion.identity, p, moved);
                    yield return Wait(2f);
                    var seat = moved.Ok ? vehicle.GameObject.GetComponent<PlayerVehicle>()?.GetActionEnterExitInteract() : null;
                    if (seat == null) { Check($"marker 12, {how}: it stands there with a seat", false, moved.Detail); Overlay.Discard(vehicle); continue; }
                    seat.RequestEnter(LocalPc());
                    yield return RunaWait(() => vehicle.IsInUse, 5f, "a player in the vehicle");
                    yield return Wait(2f);
                    Forget();
                    lampOn = Overlay.IsSwitchOn("mk-t-lamp");
                    _store.Flush();
                    lines = SkLines();
                    var rigid = vehicle.GameObject.GetComponent<Rigidbody>() ?? vehicle.GameObject.GetComponentInChildren<Rigidbody>();
                    float t0 = Time.realtimeSinceStartup;
                    while (rigid != null && rigid.position.z < at.z - start && Time.realtimeSinceStartup - t0 < 12f)
                    {
                        rigid.velocity = new Vector3(0f, Mathf.Min(rigid.velocity.y, 0f), 7f);
                        yield return new WaitForFixedUpdate();
                    }
                    float reached = rigid == null ? float.NaN : rigid.position.z - at.z;
                    if (rigid != null) rigid.velocity = Vector3.zero;
                    yield return Wait(1.5f);
                    Info($"[rund] marker 12, {how}: from {start:F0} m to {reached:F1} m past the middle");
                    Check($"marker 12, {how}: the vehicle got through the box", reached > 6f, $"{reached:F1} m, in use {vehicle.IsInUse}");
                    Passed(how, lampOn, lines);
                    LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
                    yield return RunaWait(() => !vehicle.IsInUse, 5f, "the player to leave the vehicle");
                    yield return Wait(1f);
                    Overlay.Delete(vehicle);
                    yield return Wait(1f);
                }

                // A held gate: open while somebody is in the box, shut after; Build Mode shuts it without a "left".
                var outside = OnGround(holdAt + new Vector3(0f, 0f, -9f));
                yield return StandUp(LocalPc(), outside, holdAt);
                yield return Wait(2f);
                Forget();
                Check("marker 12, the held gate: shut to begin with", !Overlay.IsSwitchOn("mk-t-gate"), "it reads open");
                yield return WalkTowards(holdAt, 8f);
                yield return Wait(2f);
                var held = RunaItem("mk-t-hold");
                bool inside = false;
                float fromMiddle = float.NaN;
                if (held != null && MarkerWatch.Middle(Player(0), out var hips))
                {
                    var zone = new Zone(held.Key, held.Pos, held.Rot, held.Size);
                    inside = MarkerRules.Contains(zone, hips);
                    fromMiddle = Vector2.Distance(new Vector2(hips.X, hips.Z), new Vector2(zone.Pos.X, zone.Pos.Z));
                }
                Check("marker 12, the held gate: the character stands in the box", inside, $"{fromMiddle:F1} m from its middle");
                Check("marker 12, the held gate: walking in opens it", Overlay.IsSwitchOn("mk-t-gate") && SwThing("mk-t-gate")?.State() == 1,
                    $"reads {Overlay.IsSwitchOn("mk-t-gate")}, state {SwThing("mk-t-gate")?.State()}, [{Told("mk-t-hold")}]");
                yield return Wait(10f);
                Check("marker 12, the held gate: it stays open", Overlay.IsSwitchOn("mk-t-gate") && SwThing("mk-t-gate")?.State() == 1,
                    $"state {SwThing("mk-t-gate")?.State()}");
                yield return Look("marker", holdAt + new Vector3(-8f, 6f, -10f), holdAt + new Vector3(0f, 1f, 6f), 1.5f);
                yield return Shot("rund-marker-9");
                yield return EndCamera();
                yield return WalkTowards(outside, 8f);
                yield return Wait(2f);
                Check("marker 12, the held gate: walking out shuts it", !Overlay.IsSwitchOn("mk-t-gate") && SwThing("mk-t-gate")?.State() == 0,
                    $"state {SwThing("mk-t-gate")?.State()}, [{Told("mk-t-hold")}]");
                Check("marker 12, the held gate: one in and one out", InAndOut("mk-t-hold"), $"[{Told("mk-t-hold")}]");

                yield return StandUp(LocalPc(), holdAt, holdAt + Vector3.forward);
                yield return Wait(2f);
                Forget();
                var me0 = Player(0);
                BuildMode.Start(me0);
                yield return Wait(3f);
                KitProbe.Window(me0)?.Close();
                Check("marker 12, the held gate: Build Mode shuts it, and nobody is told that they left",
                    !Overlay.IsSwitchOn("mk-t-gate") && visits.Count == 0 && h.Lines("left|").Count == 0, $"reads {Overlay.IsSwitchOn("mk-t-gate")}, [{Told("mk-t-hold")}], {h.All()}");
                BuildMode.CameraOf(me0)?.Stop();
                yield return Wait(3f);
                Check("marker 12, the held gate: out of Build Mode it opens again, with a new 'entered'",
                    Overlay.IsSwitchOn("mk-t-gate") && SwThing("mk-t-gate")?.State() == 1
                    && visits.Count(v => v.Marker == "mk-t-hold" && v.Entered) == 1
                    && (!h.Pack || h.Lines("entered|Gate box|").Count == 1), $"reads {Overlay.IsSwitchOn("mk-t-gate")}, state {SwThing("mk-t-gate")?.State()}, [{Told("mk-t-hold")}], {h.All()}");
                Info($"[rund] marker 12, the held gate: the script heard {h.All()}");
                yield return StandUp(LocalPc(), _field + Vector3.up, _field + Vector3.forward);
                yield return Wait(2f);
                BuildMode.Start(me0);
                yield return Wait(1f);
                KitProbe.Window(me0)?.Close();
            }
            finally
            {
                MarkerWatch.Visited -= seen;
                h.Stop();
            }
        }
    }
}
