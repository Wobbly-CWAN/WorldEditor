// s:tags, version 0.4.0: tags and values set in the "For scripts" page of three markers and a start place, by keys and in part
// by pad, kept by Copy and Z, undone and redone, and read by a Lua pack after a world reload. Pictures "rund-tags-*" at
// 1920 x 1080 and 1280 x 720, and "rund-tags-four" with four players in the page at once.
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
        // One line per thing and tag: tag|number|name|circuit|laps|vehicle|boost|ground.
        private const string TagsMain = @"local things = use('mapoverlay.things')

modes.register{ id = 'hear', on_start = function()
  local count = 0
  for _, tag in ipairs({ 'checkpoint', 'start' }) do
    for _, thing in ipairs(things.tagged(tag)) do
      local v = thing.values
      print('shr ' .. table.concat({ tag, tostring(thing.number), tostring(thing.name), tostring(v.circuit), tostring(v.laps),
        tostring(v.vehicle), tostring(v.boost), tostring(v.ground) }, '|'))
      count = count + 1
    end
  end
  print('shr ready|' .. count)
end }
";

        private IEnumerator RundTagsSection()
        {
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var at = new Outcome();
            yield return RundOpenGround("tags", at);
            if (!at.Ok) yield break;
            var middle = OnGround(_field + new Vector3(0f, 0f, -18f));
            Vector3 On(float x, float z) => OnGround(middle + new Vector3(x, 0f, z));

            // The three checkpoints, then the start place.
            var ids = new[] { "tg-a", "tg-b", "tg-c", "tg-grid" };
            var spots = new[] { On(-8f, 0f), On(0f, 0f), On(8f, 0f), On(16f, 0f) };
            var numbers = new[] { "3", "1", "2", "1" };
            var records = new StringBuilder();
            for (int i = 0; i < ids.Length; i++)
            {
                var line = new StringBuilder();
                if (i < 3) RundLine(line, ids[i], Shapes.MarkerBox, spots[i], 0f, 3f, 2f, 3f, "blue");
                else RundLine(line, ids[i], Shapes.MarkerStart, spots[i], 0f, 1.5f, 0.1f, 1.5f, "green");
                records.Append(i > 0 ? "," : "").Append(Labelled(line.ToString(), i < 3 ? "Race" : "Grid"));
            }
            Vector3 Aim(int i) => spots[i] + Vector3.up * (i < 3 ? 1f : 0.05f);
            const int first = 1, grid = 3;

            bool noAgain = BuildMode.NoAgain;
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            BuildMode.NoAgain = true;
            var h = new Hearing { Main = TagsMain };
            var p = Player(0);
            try
            {
                var ready = new Outcome();
                yield return RundPlant("tags", records, ready);
                if (!ready.Ok) yield break;
                yield return Wait(3f);
                var start = SkLines();
                int stepsBefore = Overlay.UndoCount(p);

                IEnumerator Open(ModPlayer who, int i, string what) =>
                    MkWindow(who, ids[i], Aim(i) + new Vector3(0f, 4f, -6f), Aim(i), what);
                IEnumerator Press(ModPlayer who, string label, string what)
                {
                    Check($"{what}: '{label}' is pressed", KitProbe.Press(who, label), Rows(who));
                    yield return Wait(0.7f);
                }
                IEnumerator Typed(ModPlayer who, string label, string text, string what)
                {
                    var why = KitProbe.Type(who, label, text);
                    Check($"{what}: '{text}' is typed into '{label}'", why == null, why + " " + Rows(who));
                    yield return Wait(0.7f);
                }
                object ValueOf(string id, string name) => Overlay.ValuesOf(RundLive(id)).Values.FirstOrDefault(v => v.Name == name).Value;
                bool Tagged(string id, string tag) => Overlay.TagsOf(RundLive(id)).Contains(tag);

                for (int i = 0; i < ids.Length; i++)
                {
                    string tag = i == grid ? "start" : "checkpoint", what = "tags 1, " + ids[i];
                    yield return Open(p, i, what);
                    yield return Typed(p, MarkerRows.NumberLabel, numbers[i], what);
                    yield return Press(p, ScriptText.RowLabel, what);
                    yield return Press(p, tag, what);
                    Check($"{what}: it has the tag and the number",
                        Tagged(ids[i], tag) && MarkerSpec.Number(RunaItem(ids[i])) == int.Parse(numbers[i]), RunaRecord(ids[i]));
                    yield return MkClose(p);
                }

                // The race's values, on the start place with number 1.
                var boat = Catalogue.Find(MapOverlay.Kinds.KeyOf("speed_boat"));
                yield return Open(p, grid, "tags 2");
                yield return Press(p, ScriptText.RowLabel, "tags 2");
                Check("tags 2: circuit goes to Yes", KitProbe.Move(p, "circuit", 1), Rows(p));
                yield return Wait(0.7f);
                KitProbe.ForcePad(true);
                yield return Wait(0.5f);
                Check("tags 2: laps by the pad's keyboard", KitProbe.PadType(p, "laps", "3") == null, KitProbe.Help(p));
                yield return Wait(0.7f);
                KitProbe.ForcePad(null);
                yield return Wait(0.5f);
                yield return Press(p, "vehicle", "tags 2");
                yield return Press(p, boat?.Name ?? "speed_boat", "tags 2, the vehicle list");
                KitProbe.Back(p);
                yield return Wait(0.5f);
                Check("tags 2: the start place has circuit, laps and the speed boat",
                    ValueOf(ids[grid], "circuit") is bool c && c && ValueOf(ids[grid], "laps") is double laps && laps == 3
                    && ValueOf(ids[grid], "vehicle") as string == "speed_boat", RunaRecord(ids[grid]));
                yield return MkClose(p);

                // New values on ring 1: a number, and a text, unticked once and typed again.
                yield return Open(p, first, "tags 3");
                yield return Press(p, ScriptText.RowLabel, "tags 3");
                yield return Typed(p, ScriptText.NameLabel, "Boost", "tags 3");
                Check("tags 3: the kind goes to Number", KitProbe.Move(p, ScriptText.KindLabel, 1), Rows(p));
                yield return Wait(0.5f);
                yield return Press(p, ScriptText.AddLabel, "tags 3");
                yield return Typed(p, "boost", "2,5", "tags 3");
                Check("tags 3: boost is 2.5", ValueOf(ids[first], "boost") is double boost && boost == 2.5, RunaRecord(ids[first]));
                KitProbe.ForcePad(true);
                yield return Wait(0.5f);
                Check("tags 3: a name by the pad's keyboard", KitProbe.PadType(p, ScriptText.NameLabel, "ground") == null, KitProbe.Help(p));
                yield return Wait(0.7f);
                KitProbe.ForcePad(null);
                yield return Wait(0.5f);
                Check("tags 3: the kind goes to Text", KitProbe.Move(p, ScriptText.KindLabel, 1), Rows(p));
                yield return Wait(0.5f);
                yield return Press(p, ScriptText.AddLabel, "tags 3");
                yield return Press(p, "ground", "tags 3");
                yield return Typed(p, ScriptText.AnotherLabel, "ice", "tags 3");
                Check("tags 3: ground is ice and its box is ticked",
                    ValueOf(ids[first], "ground") as string == "ice" && KitProbe.Rows(p).Any(r => r.Label == "ice" && r.Checked == true), Rows(p));
                yield return Press(p, "ice", "tags 3, unticking");
                Check("tags 3: unticking the chosen text takes the value off", ValueOf(ids[first], "ground") == null, RunaRecord(ids[first]));
                yield return Typed(p, ScriptText.AnotherLabel, "ice", "tags 3, again");
                Check("tags 3: ground is ice again", ValueOf(ids[first], "ground") as string == "ice", RunaRecord(ids[first]));
                yield return MkClose(p);

                // Copy, then the last thing again.
                var made = new List<string>();
                var places = new[] { On(-8f, 9f), On(0f, 9f) };
                for (int i = 0; i < 2; i++)
                {
                    string how = i == 0 ? "tags 4, Copy" : "tags 4, Z";
                    if (i == 0)
                    {
                        yield return RundCamera(p, Aim(first) + new Vector3(0f, 4f, -6f), Aim(first), how);
                        yield return Wait(0.6f);
                        yield return Tap(p, ModFlyButton.TurnRight);
                    }
                    else yield return AgainZ();
                    yield return AgainArrives(p, how);
                    yield return RundCamera(p, places[i] + new Vector3(0f, 5f, -6f), places[i], how);
                    yield return Wait(1f);
                    int had = made.Count;
                    yield return SkPress(p, made);
                    yield return Wait(1f);
                    _store.Flush();
                    string id = made.Count == had + 1 ? made[had] : null;
                    Check($"{how}: one new marker, number {4 + i}, with the tag and the values",
                        id != null && MarkerSpec.Number(RunaItem(id)) == 4 + i && Tagged(id, "checkpoint")
                        && ValueOf(id, "boost") is double more && more == 2.5 && ValueOf(id, "ground") as string == "ice",
                        id == null ? $"{made.Count - had} new; {RundWhy(p)}" : RunaRecord(id));
                }
                yield return MkHandEmpty(p);

                // All of it back, then all of it again.
                var end = SkLines();
                int steps = Overlay.UndoCount(p) - stepsBefore;
                var step = new Outcome();
                for (int i = 0; i < steps; i++)
                {
                    yield return RunaStep(p, true, step);
                    if (!step.Ok) break;
                    yield return Wait(0.5f);
                }
                string changed = StackRules.Same(start, SkLines());
                Check($"tags 5: {steps} undos give the planted records", steps > 0 && changed == null, changed ?? step.Detail);
                for (int i = 0; i < steps; i++)
                {
                    yield return RunaStep(p, false, step);
                    if (!step.Ok) break;
                    yield return Wait(0.5f);
                }
                changed = StackRules.Same(end, SkLines());
                Check($"tags 5: {steps} redos give all of it back", changed == null, changed ?? step.Detail);

                // After a save and reload a Lua pack reads them.
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
                _store.Flush();
                yield return HearStart("tags 6", null, who => true, h);
                if (!h.Ok) yield break;
                p = Player(0);
                if (h.Pack)
                {
                    var marks = h.Lines("checkpoint|").Select(l => l.Split('|')).ToList();
                    Check("tags 6: tagged gives the checkpoints by number, with their name",
                        string.Join(",", marks.Select(m => m[1]).ToArray()) == "1,2,3,4,5" && marks.All(m => m[2].StartsWith("Race", StringComparison.Ordinal)), h.All());
                    Check("tags 6: the numbers 1, 4 and 5 have boost and ground",
                        marks.Where(m => m[6] == "2.5" && m[7] == "ice").Select(m => m[1]).SequenceEqual(new[] { "1", "4", "5" }), h.All());
                    var starts = h.Lines("start|").Select(l => l.Split('|')).ToList();
                    Check("tags 6: the start place has number 1, circuit, laps 3 and the speed boat",
                        starts.Count == 1 && starts[0][1] == "1" && starts[0][3] == "true" && starts[0][4].StartsWith("3", StringComparison.Ordinal)
                        && starts[0][5] == "speed_boat", h.All());
                }
                else Skip("tags 6: a script reads them", "the pack doesn't run");
                string read = StackRules.Same(end, SkLines());
                Check("tags 6: the records are as they were before the reload", read == null, read ?? "");

                // Pictures.
                BuildMode.Start(p);
                yield return Wait(1f);
                KitProbe.Window(p)?.Close();
                foreach (var (w, height) in new[] { (1920, 1080), (1280, 720) })
                {
                    Screen.SetResolution(w, height, screen.mode);
                    yield return Wait(2f);
                    yield return Open(p, first, $"tags 7, {w}");
                    Check($"tags 7, {w}: the For scripts row takes the cursor", KitProbe.Focus(p, ScriptText.RowLabel), Rows(p));
                    yield return Wait(0.5f);
                    yield return Shot($"rund-tags-window-{w}");
                    yield return Press(p, ScriptText.RowLabel, $"tags 7, {w}");
                    yield return Shot($"rund-tags-top-{w}");
                    Check($"tags 7, {w}: 'Add it' takes the cursor", KitProbe.Focus(p, ScriptText.AddLabel), Rows(p));
                    yield return Wait(0.5f);
                    yield return Shot($"rund-tags-values-{w}");
                    yield return MkClose(p);
                    yield return Open(p, grid, $"tags 7, {w}, the start place");
                    yield return Press(p, ScriptText.RowLabel, $"tags 7, {w}");
                    yield return Press(p, "vehicle", $"tags 7, {w}");
                    yield return Wait(1f);
                    yield return Shot($"rund-tags-vehicles-{w}");
                    yield return MkClose(p);
                }
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                yield return Wait(2f);

                // Four players, each in a page of its own.
                var players = new List<ModPlayer>();
                yield return RunbPlayers(4, middle, players);
                if (players.Count == 4)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        yield return Open(players[i], i, $"tags 8, player {i + 1}");
                        yield return Press(players[i], ScriptText.RowLabel, $"tags 8, player {i + 1}");
                    }
                    yield return Wait(1f);
                    yield return Shot("rund-tags-four");
                    foreach (var x in players)
                    {
                        KitProbe.Window(x)?.Close();
                        BuildMode.CameraOf(x)?.Stop();
                    }
                    yield return Wait(1f);
                }
                yield return DropJoinedPlayers();
                BuildMode.Start(Player(0));
                yield return Wait(1f);
                KitProbe.Window(Player(0))?.Close();
            }
            finally
            {
                h.Stop();
                KitProbe.ForcePad(null);
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                BuildMode.NoAgain = noAgain;
            }
            yield return EndCamera();
            _rundDone = true;
        }
    }
}
