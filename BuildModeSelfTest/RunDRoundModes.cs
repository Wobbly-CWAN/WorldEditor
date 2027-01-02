// The shared round's rows of Build Mode closing while a game mode runs (and from one mode to the next): M70 to M75 and M77. The test takes control itself with the toolkit's switch, so no pack is needed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using Round;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string MxBlock = "mx-block";
        private ModGameModeHold _mxHold;
        private Vector3 _mxAt;

        private static ModGameModeOptions MxMode(string name, params string[] leaveOn) =>
            new ModGameModeOptions { Pack = "round-rows", Mode = "closes", Name = name, LeaveOn = leaveOn };

        private bool MxBegin(string id, string name, params string[] leaveOn)
        {
            _mxHold = ModGameMode.Begin(this, MxMode(name, leaveOn), out var why);
            if (_mxHold == null) Check($"{id}a: the test starts a game mode", false, why);
            return _mxHold != null;
        }

        private void MxEnd()
        {
            _mxHold?.Dispose();
            _mxHold = null;
        }

        private static string MxTold(ModPlayer p) => NotifyText(LocalPcs()[p.LocalIndex], "Upper center") ?? "";

        private static string MxClosed(string name) => "Build Mode closed: " + name + " is starting.";

        private static string MxRefused(string name) => "Build Mode is closed while " + name + " is running.";

        private static bool MxOut(ModPlayer p) => !Flying(p) && !BuildMode.IsBuilding(p) && BuildMode.HeldBy(p) == null;

        private string MxHow(ModPlayer p) => $"flying {Flying(p)}, building {BuildMode.IsBuilding(p)}, held {Named(BuildMode.HeldBy(p))}, shows '{MxTold(p)}'";

        private static float MxOff(Vector3 at) => RundLive(MxBlock) is ModWorldObject o ? Vector3.Distance(o.GameObject.transform.position, at) : -1f;

        /// <summary>A block on open ground in the row's own world, nobody flying, no mode.</summary>
        private IEnumerator MxStands(string id, Outcome result, string key = Overlay.FoamBlock, string name = "Foam Block")
        {
            result.Ok = false;
            MxEnd();
            var ready = new Outcome();
            yield return RwOpen(id, ready);
            if (!ready.Ok) yield break;
            var at = new Outcome();
            yield return RundOpenGround(id, at);
            if (!at.Ok) yield break;
            foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
            _mxAt = _field + new Vector3(0f, 0.1f, 4f);
            UseFile(WithRecords(RundEmpty(), new StringBuilder(RunaLine(MxBlock, key, name, _mxAt))));
            var come = new Outcome();
            yield return Until(() => RundLive(MxBlock) != null, 20f, come);
            if (!come.Ok) { Check($"{id}a: the block stands", false); yield break; }
            yield return Wait(3f);
            _mxAt = RundLive(MxBlock).GameObject.transform.position;
            result.Ok = true;
        }

        private IEnumerator MxLook(ModPlayer p, string what) => RundCamera(p, _mxAt + new Vector3(0f, 3f, -4f), _mxAt, what);

        // ------------------------------------------------------------------ M70: a piece in the hand

        private IEnumerator Row_M70(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M70", ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                var flying = new Outcome();
                yield return RundFly(p, "M70", flying);
                if (!flying.Ok) yield break;
                KitProbe.Window(p)?.Close();
                var bytes = FlBytes();
                int steps = Overlay.UndoCount(p);
                yield return MxLook(p, "M70");
                yield return Tap(p, ModFlyButton.Use);
                yield return RundCamera(p, _mxAt + new Vector3(4f, 3f, -4f), _mxAt + new Vector3(4f, 0f, 0f), "M70, carried aside");
                Check("M70a: the block is in the hand, away from its place", BuildMode.HeldBy(p) != null && MxOff(_mxAt) > 1f, $"{MxHow(p)}, {MxOff(_mxAt):F2} m");
                if (!MxBegin("M70", "Test M70")) yield break;
                yield return Wait(1.5f);
                Check("M70b: the mode closes Build Mode and says so", MxOut(p) && MxTold(p) == MxClosed("Test M70"), MxHow(p));
                float off = MxOff(_mxAt);
                Check("M70c: the block is back in its place", off >= 0f && off < 0.05f, $"{off:F2} m");
                Check("M70d: the world's file is the same, and there is no undo step", FlBytes().SequenceEqual(bytes) && Overlay.UndoCount(p) == steps,
                    $"{steps} steps before, {Overlay.UndoCount(p)} now");

                // A new piece in the hand.
                MxEnd();
                yield return Wait(1f);
                var held = new Outcome();
                yield return RundHold(p, "wall", held);
                if (!held.Ok) yield break;
                var ids = RunaIds().ToList();
                if (!MxBegin("M70", "Test M70")) yield break;
                yield return Wait(1.5f);
                _store.Flush();
                Check("M70e: a new piece in the hand is gone: no record, no undo step",
                    MxOut(p) && RunaIds().SequenceEqual(ids) && Overlay.UndoCount(p) == steps, $"{ids.Count} records before, {RunaIds().Count()} now; {MxHow(p)}");
                MxEnd();
                yield return Wait(1f);
                if (ObThere("M70", ObHammer)) yield return MxHammerInHand(p);
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }

        /// <summary>A moving obstacle that stands, carried aside, when the mode starts.</summary>
        private IEnumerator MxHammerInHand(ModPlayer p)
        {
            var put = new List<string>();
            yield return ObPut(p, ObHammer, OnGround(_mxAt + new Vector3(-16f, 0f, 8f)), put);
            var id = put.FirstOrDefault();
            if (id == null) { Check("M70f: a hammer is put down", false); yield break; }
            yield return Wait(2f);
            var flying = new Outcome();
            yield return RundFly(p, "M70", flying);
            if (!flying.Ok) yield break;
            KitProbe.Window(p)?.Close();
            var at = Overlay.ObjectFor(id).GameObject.transform.position;
            var bytes = FlBytes();
            int steps = Overlay.UndoCount(p);
            using (var log = new LogCapture(true))
            {
                int lines = ObLines(log);
                foreach (float height in new[] { 0.5f, 1.5f, 3f })
                {
                    yield return RundCamera(p, at + new Vector3(0f, height + 4f, -8f), at + Vector3.up * height, "M70, the hammer");
                    yield return Tap(p, ModFlyButton.Use);
                    yield return Wait(0.5f);
                    if (BuildMode.HeldBy(p) != null) break;
                }
                yield return RundCamera(p, at + new Vector3(5f, 5f, -8f), at + new Vector3(5f, 0f, 0f), "M70, the hammer carried aside");
                var held = BuildMode.HeldBy(p);
                Check("M70f: the hammer is in the hand, away from its place", held != null && Vector3.Distance(held.GameObject.transform.position, at) > 1f, MxHow(p));
                if (held == null) yield break;
                if (!MxBegin("M70", "Test M70")) yield break;
                yield return Wait(2f);
                var back = Overlay.ObjectFor(id);
                float off = back == null ? -1f : Vector3.Distance(back.GameObject.transform.position, at);
                Check("M70g: the mode puts the hammer back in its place, with the world's file and the undo steps as before",
                    MxOut(p) && off >= 0f && off < 0.05f && FlBytes().SequenceEqual(bytes) && Overlay.UndoCount(p) == steps, $"{off:F2} m; {MxHow(p)}");
                if (back == null) yield break;
                var mover = ObMover(back, ObHammer);
                yield return Mover.Watch(new[] { mover }, 12f);
                Check("M70h: it moves, and was switched on once more", mover.Moved && ObLines(log) - lines == 1, $"{mover.Said}; {ObLines(log) - lines} lines");
            }
        }

        // ------------------------------------------------------------------ M71: a name half typed

        private IEnumerator Row_M71(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M71", ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                var flying = new Outcome();
                yield return RundFly(p, "M71", flying);
                if (!flying.Ok) yield break;
                KitProbe.Window(p)?.Close();
                yield return MkWindow(p, MxBlock, _mxAt + new Vector3(0f, 3f, -4f), _mxAt, "M71");
                int steps = Overlay.UndoCount(p);
                Check("M71a: the window has the name's row", KitProbe.Focus(p, "Name"), Rows(p));
                KitProbe.FeedKeys("", KeyCode.Return);
                yield return Frames(5);
                KitProbe.FeedKeys("Goal");
                yield return Frames(5);
                var live = RundLive(MxBlock);
                Check("M71b: typed, and not taken yet", live != null && string.IsNullOrEmpty(Overlay.LabelOf(live)), $"name '{(live == null ? null : Overlay.LabelOf(live))}'");
                if (!MxBegin("M71", "Test M71")) yield break;
                yield return Wait(1.5f);
                live = RundLive(MxBlock);
                Check("M71c: the window closes with Build Mode", MxOut(p) && KitProbe.Window(p) == null, MxHow(p));
                Check("M71d: what was typed is kept, as its own undo step", live != null && Overlay.LabelOf(live) == "Goal" && Overlay.UndoCount(p) == steps + 1,
                    $"name '{(live == null ? null : Overlay.LabelOf(live))}', {Overlay.UndoCount(p)} steps after {steps}");
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M72: painting

        private IEnumerator Row_M72(Outcome o)
        {
            var ready = new Outcome();
            // A foam block keeps its colour, so a couch.
            yield return MxStands("M72", ready, CouchId, "Couch 2");
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                var painting = new Outcome();
                yield return PtEnter(p, painting);
                if (!painting.Ok) yield break;
                yield return MxLook(p, "M72");
                yield return PtCell(p, 1);
                yield return Tap(p, ModFlyButton.Use);
                yield return Wait(1.5f);
                var bytes = FlBytes();
                string colour = PtFront(MxBlock);
                var aimed = PtSession(p)?.Paint;
                Check("M72a: the couch is painted", colour != null, $"aimed {Named(aimed?.Aimed)}, {aimed?.Why ?? aimed?.Line ?? "no reason"}, a window {KitProbe.Window(p) != null}");
                if (colour == null) yield break;
                if (!MxBegin("M72", "Test M72")) yield break;
                yield return Wait(1.5f);
                Check("M72b: the mode closes Paint Mode and says so", MxOut(p) && !PtPainting(p) && MxTold(p) == MxClosed("Test M72"), MxHow(p));
                Check("M72c: the paint is as before, and so is the world's file", PtFront(MxBlock) == colour && FlBytes().SequenceEqual(bytes),
                    $"{colour} before, {PtFront(MxBlock)} now");
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M73, M74: during a mode, and after it

        /// <summary>The mod menu's entry, as a player picks it.</summary>
        private IEnumerator MxEntry(ModPlayer p, string id, string entry)
        {
            ModMenu.Open(p);
            yield return Wait(0.8f);
            Check($"{id}a: the menu has '{entry}'", KitProbe.OpenEntry(p, entry));
            yield return Wait(1.5f);
            ModMenu.Close(p);
        }

        private IEnumerator Row_M73(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M73", ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                if (!MxBegin("M73", "Test M73")) yield break;
                yield return Wait(1f);
                foreach (var entry in new[] { "Build mode", "Paint mode" })
                {
                    // The same line isn't shown again within 3 s: the last one has to be gone.
                    yield return Until(() => MxTold(p) == "", 10f);
                    yield return Wait(1f);
                    yield return MxEntry(p, "M73", entry);
                    Check($"M73b: '{entry}' during the mode is refused with the mode's name", MxOut(p) && MxTold(p) == MxRefused("Test M73"), MxHow(p));
                }
                var bytes = FlBytes();
                if (!PluginLoaded("cwan.mapeditor")) Skip("M73c: the Map Editor from the menu", "the Map Editor isn't installed");
                else
                {
                    yield return MxEntry(p, "M73", "Map Editor");
                    // The Map Editor says it in the feed, not at the top.
                    var feed = NotifyFeed(LocalPcs()[p.LocalIndex]);
                    Check("M73c: the Map Editor from the menu is refused with the mode's name, the world's file as before",
                        feed.Contains("The Map Editor is closed while Test M73 is running.") && FlBytes().SequenceEqual(bytes), $"{MxHow(p)}, feed '{string.Join(" | ", feed.ToArray())}'");
                }
                if (!_runcListEntry) ModMenu.Add(this, "Furniture", BuildMenu.TabIcon("settings"), FurniturePage.Build);
                _runcListEntry = true;
                yield return OpenProtect(p);
                if (!KitProbe.Rows(p).Any(r => r.Label == FurniturePage.OffButton))
                    Skip("M73d: a button in F2 that changes the world", "its page doesn't offer it here: " + Rows(p));
                else
                {
                    bool was = Overlay.Protected;
                    KitProbe.Press(p, FurniturePage.OffButton);
                    yield return Wait(1.5f);
                    Check("M73d: in F2, turning the mission protection off is refused with the mode's name, the world's file as before",
                        Overlay.Protected == was && MxTold(p) == MxRefused("Test M73") && FlBytes().SequenceEqual(bytes),
                        $"protected {was} then {Overlay.Protected}; {MxHow(p)}");
                }
                ModMenu.Close(p);
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }

        private IEnumerator Row_M74(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M74", ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                var flying = new Outcome();
                yield return RundFly(p, "M74", flying);
                if (!flying.Ok) yield break;
                if (!MxBegin("M74", "Test M74")) yield break;
                yield return Wait(1.5f);
                Check("M74a: the mode closes Build Mode", MxOut(p), MxHow(p));
                MxEnd();
                yield return Wait(3f);
                Check("M74b: after the mode nothing opens by itself", MxOut(p) && KitProbe.Window(p) == null, MxHow(p));
                BuildMode.Request(p);
                var again = new Outcome();
                yield return Until(() => Flying(p), 5f, again);
                Check("M74c: after the mode Build Mode opens again", again.Ok, RundWhy(p));
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);

                yield return MxAfterScriptError();

                // The world is left while a mode runs: the toolkit ends it.
                p = Player(0);
                if (!MxBegin("M74", "Test M74")) yield break;
                yield return Wait(1.5f);
                var reload = new Outcome();
                yield return ReloadWorld(reload);
                var back = new Outcome();
                if (reload.Ok) yield return RwOpen("M74", back);
                Check("M74f: the world is left and loaded again while the mode runs: no mode is in control",
                    back.Ok && ModGameMode.Current == null, $"{reload.Detail}; {ModGameMode.Current?.Name}");
                if (!back.Ok) yield break;
                p = Player(0);
                BuildMode.Request(p);
                var after = new Outcome();
                yield return Until(() => Flying(p), 8f, after);
                Check("M74g: after that Build Mode opens", after.Ok, RundWhy(p));
                BuildMode.CameraOf(p)?.Stop();
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }

        // A pack's mode whose on_start fails some time after it began: WobblyScript ends the mode.
        private const string MxFailMain = @"modes.register{ id = 'hear', on_start = function()
  print('shr ready|1')
  task.wait(20)
  error('boom m74')
end }
";

        private const string MxFailManifest = @"{ ""id"": ""cwan-shr"", ""name"": ""Build Mode self-test failing mode"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""modes"": [{ ""id"": ""hear"", ""name"": ""Failing"" }] }";

        private IEnumerator MxAfterScriptError()
        {
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "WobblyScript"))
            {
                Skip("M74d: a mode that ends by a script error", "WobblyScript isn't in the plugins");
                yield break;
            }
            var h = new Hearing { Manifest = MxFailManifest, Main = MxFailMain, Mode = true, Permissions = new string[0] };
            using (var log = new LogCapture(true))
            {
                try
                {
                    yield return HearStart("M74", null, who => true, h);
                    if (!h.Pack) yield break;
                    var p = Player(0);
                    BuildMode.Request(p);
                    yield return Wait(1f);
                    Check("M74d: the script's mode is in control and Build Mode is refused", ModGameMode.Current != null && MxOut(p), MxHow(p));
                    var over = new Outcome();
                    yield return Until(() => ModGameMode.Current == null, 40f, over);
                    yield return Wait(1f);
                    BuildMode.Request(p);
                    var again = new Outcome();
                    yield return Until(() => Flying(p), 8f, again);
                    Check("M74e: after the script error ended the mode, Build Mode opens",
                        over.Ok && again.Ok && log.Lines.Any(l => l.Contains("boom m74")), $"mode over {over.Ok}; {RundWhy(p)}");
                    BuildMode.CameraOf(p)?.Stop();
                }
                finally { Safely("M74", h.Stop); }
            }
        }

        // ------------------------------------------------------------------ M75: split screen

        private IEnumerator Row_M75(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M75", ready);
            if (!ready.Ok) yield break;
            try
            {
                var players = new List<ModPlayer>();
                yield return RunbPlayers(2, _field, players);
                if (players.Count < 2) yield break;
                foreach (var p in players) KitProbe.Window(p)?.Close();
                Check("M75a: both are building", players.All(Flying), string.Join("; ", players.Select(MxHow).ToArray()));
                if (!MxBegin("M75", "Test M75")) yield break;
                yield return Wait(1.5f);
                Check("M75b: both are closed and told", players.All(p => MxOut(p) && MxTold(p) == MxClosed("Test M75")), string.Join("; ", players.Select(MxHow).ToArray()));
                MxEnd();
                yield return Wait(1f);
                foreach (var p in players) BuildMode.Start(p);
                yield return Wait(1.5f);
                Check("M75c: after the mode both can build", players.All(Flying), string.Join("; ", players.Select(MxHow).ToArray()));
                foreach (var p in players)
                {
                    KitProbe.Window(p)?.Close();
                    BuildMode.CameraOf(p)?.Stop();
                }
                yield return Wait(1f);
            }
            finally { MxEnd(); }
            yield return DropJoinedPlayers();
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M77: from one mode to the next

        private IEnumerator Row_M77(Outcome o)
        {
            var ready = new Outcome();
            yield return MxStands("M77", ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            try
            {
                if (!MxBegin("M77", "First M77", "building")) yield break;
                yield return Wait(1f);
                var flying = new Outcome();
                yield return RundFly(p, "M77", flying);
                Check("M77a: a mode that leaves building on lets Build Mode open", flying.Ok, RundWhy(p));
                if (!flying.Ok) yield break;
                _mxHold.Change(MxMode("Second M77"));
                yield return Wait(1.5f);
                Check("M77b: the next mode, without it, closes Build Mode", MxOut(p) && MxTold(p) == MxClosed("Second M77"), MxHow(p));
                _mxHold.Change(MxMode("Third M77"));
                yield return Wait(1f);
                Check("M77c: one mode after another says nothing more", MxTold(p) != MxClosed("Third M77"), MxHow(p));
                BuildMode.Start(p);
                yield return Wait(0.8f);
                Check("M77d: the refusal names the mode that runs now", MxOut(p) && MxTold(p) == MxRefused("Third M77"), MxHow(p));
            }
            finally { MxEnd(); }
            yield return RundAfter(RundKeysNumber);
        }
    }
}
