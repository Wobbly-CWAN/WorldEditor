// Run D, s:keys: Tab, the delete key, the finer turn, Ctrl and the wheel, and
// a roof tile's colour on a fitted roof. Buttons and the wheel are fed: nobody presses a real key here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RundKeysNumber = 17;

        private bool _keysDone;

        private IEnumerator RundKeysSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund keys", at);
            if (!at.Ok) yield break;
            var site = TileSite();
            if (site == null) yield break;
            var p = site.Value;
            bool noAgain = BuildMode.NoAgain;
            BuildMode.NoAgain = false;   // as a player has it: the next one comes by itself
            try
            {
                yield return KeysPoint("1 the mods menu while flying", KeysModMenu(p), 60f);
                yield return KeysPoint("2 two players", KeysTwoPlayers(), 90f);
                yield return KeysPoint("3 Tab", KeysTab(), 60f);
                yield return KeysPoint("4 delete", KeysDelete(p), 120f);
                yield return KeysPoint("5 what asks first", KeysAsks(p), 120f);
                yield return KeysPoint("6 fine tuning", KeysTuned(p), 60f);
                yield return KeysPoint("7 the wheel", KeysWheel(p), 120f);
                yield return KeysPoint("8 the hint lines", KeysPictures(p), 120f);
                yield return KeysPoint("9 the roof's colour", KeysRoof(p), 90f);
            }
            finally
            {
                BuildMode.NoAgain = noAgain;
                KitProbe.ForcePad(null);
            }
            _rundDone = true;
        }

        private IEnumerator KeysPoint(string name, IEnumerator code, float limit)
        {
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            ModMenu.Close(p);
            yield return EndCamera();
            var flying = new Outcome();
            yield return RundFly(p, "rund keys " + name, flying);
            if (!flying.Ok) yield break;
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.5f); }
            _keysDone = false;
            float t0 = Time.realtimeSinceStartup;
            yield return Guard($"rund keys {name}", code, limit);
            KitProbe.ForcePad(null);
            yield return DropJoinedPlayers();
            Info($"[rund] keys {name} took {Time.realtimeSinceStartup - t0:F0} s");
            Check($"rund keys {name}: ran to its end", _keysDone, _catStop ?? "cut off");
        }

        // ------------------------------------------------------------------ what's planted

        private static void KeysLine(StringBuilder to, string id, string key, Vector3 pos, float[] size, string colour = "yellow")
        {
            if (to.Length > 0) to.Append(',');
            to.Append("{\"id\":\"").Append(id).Append("\",\"kind\":\"shape\",\"key\":\"").Append(key).Append("\",\"name\":\"")
                .Append(Overlay.ShapeName(key)).Append("\",\"pos\":[").Append(Numbers(pos.x, pos.y, pos.z))
                .Append("],\"rot\":[0,0,0,1],\"size\":[").Append(Numbers(size[0], size[1], size[2])).Append("],\"colour\":\"").Append(colour).Append("\"}");
        }

        private static readonly float[] KeysFloor = { 4f, 2.25f, 4f }, KeysWall = { 4f, 4f, 0.25f };

        /// <summary>A floor with its top at <paramref name="p"/> and a red wall at its back edge.</summary>
        private static StringBuilder KeysRoom(Vector3 p)
        {
            var lines = new StringBuilder();
            KeysLine(lines, "st-keys-floor", "floor", p, KeysFloor);
            KeysLine(lines, "st-keys-wall", "wall", p + new Vector3(0f, 0f, 2f), KeysWall, "red");
            return lines;
        }

        private static Vector3 KeysWallAim(Vector3 p) => p + new Vector3(0f, 2f, 2f);

        private static Vector3 KeysFrom(Vector3 aim) => aim + new Vector3(0f, 3f, -8f);

        private IEnumerator KeysLook(ModPlayer p, Vector3 aim)
        {
            yield return RundCamera(p, KeysFrom(aim), aim, "rund keys");
            yield return Wait(0.3f);
        }

        private static ModWorldObject KeysPointed(ModPlayer p) => BuildMode.SessionOf(p)?.Pointed;

        private IEnumerator KeysFurniture(ModPlayer p, string what)
        {
            var item = RunaItems().FirstOrDefault(i => i.Key == RundCornerSofa);
            if (item == null) { Check($"{what}: the Build menu has the sofa", false); yield break; }
            yield return RunaPick(p, item);
            Check($"{what}: a new sofa is in the hand", BuildMode.HeldBy(p) != null, Named(BuildMode.HeldBy(p)));
        }

        // ------------------------------------------------------------------ 1, 2: the mods menu

        private IEnumerator KeysModMenu(Vector3 p)
        {
            var player = Player(0);
            Info($"[rund] keys: the mods menu's hotkey while flying would be allowed: {KitProbe.MenuHotkeyAllowed(player)}");
            KitProbe.FeedMenuButton(player, true);
            yield return Frames(30);
            Check("rund keys 1: the menu's button opens no mods menu while flying", !ModMenu.IsOpen(player));
            // The button is read in the first frame it's down only, so it goes down again in the very frame the flight ends.
            KitProbe.FeedMenuButton(player, false);
            yield return Frames(2);
            KitProbe.FeedMenuButton(player, true);
            BuildMode.CameraOf(player)?.Stop();
            yield return Frames(30);
            Check("rund keys 1: held over the end of the flight, it still opens none", !ModMenu.IsOpen(player));
            KitProbe.FeedMenuButton(player, false);
            yield return Frames(2);
            KitProbe.FeedMenuButton(player, true);
            yield return Wait(1.5f);
            Check("rund keys 1: up and pressed again, it opens the menu", ModMenu.IsOpen(player), $"allowed {KitProbe.MenuHotkeyAllowed(player)}");
            KitProbe.FeedMenuButton(player, false);
            ModMenu.Close(player);
            yield return Wait(1f);
            _keysDone = true;
        }

        private IEnumerator KeysTwoPlayers()
        {
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, _field, players);
            if (players.Count < 2) yield break;
            var (one, two) = (players[0], players[1]);
            BuildMode.CameraOf(two)?.Stop();
            yield return Wait(1f);
            KitProbe.FeedMenuButton(two, true);
            yield return Wait(1.5f);
            Check("rund keys 2: the one who doesn't build opens their menu", ModMenu.IsOpen(two) && !ModMenu.IsOpen(one),
                $"1 {ModMenu.IsOpen(one)}, 2 {ModMenu.IsOpen(two)}");
            KitProbe.FeedMenuButton(two, false);
            ModMenu.Close(two);
            KitProbe.FeedMenuButton(one, true);
            yield return Wait(1.5f);
            Check("rund keys 2: the one who builds opens none", !ModMenu.IsOpen(one) && Flying(one));
            KitProbe.FeedMenuButton(one, false);
            yield return Frames(3);
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 3

        private IEnumerator KeysTab()
        {
            var p = Player(0);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(1f);
            Check("rund keys 3: Tab opens the Build window", KitProbe.Window(p)?.Title == BuildMenu.Title, KitProbe.Window(p)?.Title ?? "none");
            Check("rund keys 3: the window's hints say Tab and Esc close it", (KitProbe.Hints(p) ?? "").Contains("Tab Esc Close"), KitProbe.Hints(p) ?? "no hints");
            yield return WinKey(KeyCode.Tab);
            yield return Frames(30);
            Check("rund keys 3: Tab closes it, and it stays shut", KitProbe.Window(p) == null);

            yield return WinOpen(p, "furniture");
            bool pressed = KitProbe.Press(p, "Search");
            yield return Frames(5);
            bool open = KitProbe.FieldOpen("Search");
            yield return WinKey(KeyCode.Tab);
            yield return Frames(10);
            Check("rund keys 3: while the search line is typed in, Tab leaves the window open", open && KitProbe.Window(p) != null,
                $"pressed {pressed}, field open {open}, window {KitProbe.Window(p)?.Title ?? "none"}");
            yield return WinKey(KeyCode.Escape);
            yield return Frames(5);

            yield return WinChip(p, BuildMenu.FilterChip);
            int depth = KitProbe.Depth(p);
            yield return WinKey(KeyCode.Tab);
            yield return Frames(10);
            Check("rund keys 3: Tab closes it from the filter page", depth == 2 && KitProbe.Window(p) == null, $"depth {depth}");
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 4

        private IEnumerator KeysDelete(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var aim = KeysWallAim(p);

            // What is pointed at.
            yield return RundPlant("rund keys 4, a wall", KeysRoom(p), ready);
            if (!ready.Ok) yield break;
            var was = RunaItem("st-keys-wall");
            var place = RundPoint(was.Pos);
            yield return KeysLook(pl, aim);
            Check("rund keys 4: the wall is pointed at", KeysPointed(pl) != null && KeysPointed(pl) == RundLive("st-keys-wall"), Named(KeysPointed(pl)));
            int steps = Overlay.UndoCount(pl);
            yield return Tap(pl, ModFlyButton.Delete);
            yield return Wait(1f);
            Check("rund keys 4: Delete takes it, in one undo step", RunaItem("st-keys-wall") == null && Overlay.UndoCount(pl) == steps + 1,
                $"{Overlay.UndoCount(pl)} steps after {steps}, '{RundTitle(pl)}'");
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            var back = RunaItem("st-keys-wall");
            Check("rund keys 4: undo brings it back, where it was and in its colour",
                back?.Pos != null && Vector3.Distance(RundPoint(back.Pos), place) <= 0.001f && KeysStands("st-keys-wall", place) && back.Colour == "red", RundSays(back));

            // A picked up wall, carried 3 m.
            yield return KeysLook(pl, aim);
            yield return Tap(pl, ModFlyButton.Use);
            yield return Wait(0.5f);
            Check("rund keys 4: the wall is picked up", BuildMode.HeldBy(pl) != null, Named(BuildMode.HeldBy(pl)));
            yield return LookAt(pl, p + new Vector3(5f, 0f, -2f));
            yield return Wait(1f);
            steps = Overlay.UndoCount(pl);
            yield return Tap(pl, ModFlyButton.Delete);
            yield return Wait(1.5f);
            Check("rund keys 4: Delete with it in the hand takes it", BuildMode.HeldBy(pl) == null && RunaItem("st-keys-wall") == null,
                $"held {Named(BuildMode.HeldBy(pl))}, {RundSays(RunaItem("st-keys-wall"))}");
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            back = RunaItem("st-keys-wall");
            Check("rund keys 4: one undo puts it where it stood first", back?.Pos != null && Vector3.Distance(RundPoint(back.Pos), place) <= 0.001f && KeysStands("st-keys-wall", place), RundSays(back));

            // Held: one thing only.
            var two = KeysRoom(p);
            KeysLine(two, "st-keys-behind", "wall", p + new Vector3(0f, 0f, 3.5f), KeysWall);
            yield return RundPlant("rund keys 4, two walls", two, ready);
            if (!ready.Ok) yield break;
            yield return KeysLook(pl, aim);
            int records = RunaRecords().Count;
            yield return PressHold(pl, ModFlyButton.Delete, 1f);
            yield return Wait(1f);
            Check("rund keys 4: held down, Delete takes one thing only", RunaRecords().Count == records - 1, $"{records} records before, {RunaRecords().Count} after");

            // A new thing in the hand.
            yield return RundPlant("rund keys 4, a wall again", KeysRoom(p), ready);
            if (!ready.Ok) yield break;
            steps = Overlay.UndoCount(pl);
            yield return KeysFurniture(pl, "rund keys 4");
            yield return Tap(pl, ModFlyButton.Delete);
            yield return Wait(3f);
            Check("rund keys 4: a new thing is simply gone, without an undo step and without a next one",
                BuildMode.HeldBy(pl) == null && Overlay.UndoCount(pl) == steps, $"held {Named(BuildMode.HeldBy(pl))}, {Overlay.UndoCount(pl)} steps after {steps}");

            // A double press over a wall.
            yield return KeysFurniture(pl, "rund keys 4, a double press");
            yield return KeysLook(pl, aim);
            yield return Frames(3);
            KitProbe.FlyPress(pl, ModFlyButton.Delete);
            yield return Frames(2);
            KitProbe.FlyPress(pl, ModFlyButton.Delete);
            yield return Frames(4);
            yield return Wait(1f);
            Check("rund keys 4: pressed twice at once, the wall behind the new thing stays",
                BuildMode.HeldBy(pl) == null && RunaItem("st-keys-wall") != null, $"held {Named(BuildMode.HeldBy(pl))}, {RundSays(RunaItem("st-keys-wall"))}");
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 5

        // Where the things themselves hang, not the file: a building in the hand leaves its records as they are. Null: no object.
        private static Dictionary<string, Vector3?> KeysPlaces(IEnumerable<MapItem> records) =>
            records.Where(r => r.Pos != null).ToDictionary(r => r.Id, r => KeysAt(r.Id));

        private static Vector3? KeysAt(string id)
        {
            var go = RundLive(id)?.GameObject;
            return go != null ? go.transform.position : (Vector3?)null;
        }

        private static bool KeysStands(string id, Vector3 place) => KeysAt(id) is Vector3 at && Vector3.Distance(at, place) <= 0.001f;

        private IEnumerator KeysAsks(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var answer = new Outcome();

            var deck = new StringBuilder();
            var size = Shapes.Find("deck.pool").Sizes[0];
            KeysLine(deck, "st-keys-deck", "deck.pool", p + new Vector3(0f, 1f, 2f), size);
            yield return RundPlant("rund keys 5, a pool deck", deck, ready);
            if (!ready.Ok) yield break;
            var aim = RundLive("st-keys-deck").GameObject.transform.position + new Vector3(0f, size[1] / 2f, 0f);
            yield return KeysLook(pl, aim);
            yield return Tap(pl, ModFlyButton.Delete);
            yield return RundAnswerPrompt(new[] { DeleteQuestion.Keep, DeleteQuestion.Yes }, 0, answer);
            yield return Wait(1f);
            Check("rund keys 5: a pool deck asks first, and 'Keep it' leaves it", answer.Ok && RunaItem("st-keys-deck") != null, answer.Detail);

            yield return RundPlant("rund keys 5, a house", RundRoomLines(p, TileFour), ready);
            if (!ready.Ok) yield break;
            var places = KeysPlaces(RunaRecords());
            var wall = RunaRecords().First(r => r.Key == "wall").Id;
            var middle = p + new Vector3(2f, 0f, 2f);
            var held = new Outcome();
            yield return RundTakeBuilding(pl, wall, middle, p.y + 18f, places.Count, "rund keys 5", held);
            if (!held.Ok) { Check("rund keys 5: the house is in the hand", false, held.Detail); yield break; }
            yield return RundAimBuilding(pl, middle + new Vector3(0f, 0f, 8f));
            yield return Tap(pl, ModFlyButton.Delete);
            yield return RundAnswerPrompt(BuildingRules.DeleteChoices(0), 0, answer);
            yield return Wait(2f);
            var now = KeysPlaces(RunaRecords());
            float off = places.Max(x => x.Value is Vector3 was && now.TryGetValue(x.Key, out var at) && at is Vector3 stands ? Vector3.Distance(stands, was) : 999f);
            Check("rund keys 5: a whole house in the hand goes back, asks, and 'Keep it' leaves every part", answer.Ok && off <= 0.001f
                && BuildMode.SessionOf(pl)?.Building.Move == null, $"{answer.Detail}; {now.Count} of {places.Count} parts, up to {off * 1000f:F2} mm off");
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 6

        private IEnumerator KeysTuned(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            yield return RundPlant("rund keys 6, a wall", KeysRoom(p), ready);
            if (!ready.Ok) yield break;
            var place = RundPoint(RunaItem("st-keys-wall").Pos);
            yield return KeysLook(pl, KeysWallAim(p));
            FineTune.Ask(pl, RundLive("st-keys-wall"), false);
            var got = new Outcome();
            yield return RunaWait(() => RundTuning(pl), 5f, "rund keys 6: fine tuning", got);
            if (!got.Ok) { Check("rund keys 6: fine tuning starts", false, RundTitle(pl)); yield break; }
            yield return Wait(0.5f);
            float t0 = Time.realtimeSinceStartup;
            while (RundTuning(pl) && Vector3.Distance(BuildMode.SessionOf(pl).Fine.Tune.Position, place) < 0.5f && Time.realtimeSinceStartup - t0 < 6f)
            {
                KitProbe.FlyMove(pl, new Vector3(1f, 0f, 0f), Vector2.zero);
                yield return null;
            }
            float moved = RundTuning(pl) ? Vector3.Distance(BuildMode.SessionOf(pl).Fine.Tune.Position, place) : 0f;
            yield return Tap(pl, ModFlyButton.Delete);
            yield return Wait(1.5f);
            Check("rund keys 6: Delete while tuning takes it", moved >= 0.5f && RunaItem("st-keys-wall") == null, $"moved {moved:F2} m, {RundSays(RunaItem("st-keys-wall"))}");
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            var back = RunaItem("st-keys-wall");
            Check("rund keys 6: undo puts it where it stood before the tuning", back?.Pos != null && Vector3.Distance(RundPoint(back.Pos), place) <= 0.001f && KeysStands("st-keys-wall", place), RundSays(back));
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 7

        // One notch of the wheel, and what it did to what's in the hand.
        private IEnumerator KeysNotch(ModPlayer p, float notch, bool shift, bool ctrl, float[] did)
        {
            var s = BuildMode.SessionOf(p);
            float turn = s.Turn + s.Snap, raise = s.Raise;
            KitProbe.FlyWheel(p, notch, shift, ctrl);
            yield return Frames(4);
            did[0] = s.Turn + s.Snap - turn;
            did[1] = s.Raise - raise;
        }

        private IEnumerator KeysWheel(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var did = new float[2];
            yield return RundPlant("rund keys 7, a floor", KeysRoom(p), ready);
            if (!ready.Ok) yield break;

            yield return KeysFurniture(pl, "rund keys 7");
            if (BuildMode.HeldBy(pl) == null) yield break;
            yield return KeysLook(pl, p + new Vector3(8f, 0f, -2f));
            yield return Wait(1f);
            foreach (var (name, shift, ctrl, turn, raise) in new[] { ("the wheel", false, false, 15f, 0f), ("Shift and the wheel", true, false, 5f, 0f),
                         ("Ctrl and the wheel", false, true, 0f, 0.1f), ("Ctrl, Shift and the wheel", true, true, 0f, 0.1f) })
            {
                yield return KeysNotch(pl, 1f, shift, ctrl, did);
                Check($"rund keys 7: {name} turns {turn:F0} degrees and raises {raise:F1} m", Mathf.Abs(Mathf.Abs(did[0]) - turn) < 0.1f && Mathf.Abs(did[1] - raise) < 0.01f,
                    $"turned {did[0]:F1}, raised {did[1]:F2}");
            }
            // A touchpad: ten small amounts are one notch.
            foreach (var (name, shift, ctrl, turn, raise) in new[] { ("ten tenths", false, false, 15f, 0f), ("ten tenths with Shift", true, false, 5f, 0f),
                         ("ten tenths with Ctrl", false, true, 0f, 0.1f) })
            {
                var s = BuildMode.SessionOf(pl);
                float turned0 = s.Turn + s.Snap, raised0 = s.Raise;
                for (int i = 0; i < 10; i++)
                {
                    KitProbe.FlyWheel(pl, 0.1f, shift, ctrl);
                    yield return null;
                }
                yield return Frames(4);
                Check($"rund keys 7: {name} turn {turn:F0} degrees and raise {raise:F1} m, once",
                    Mathf.Abs(Mathf.Abs(s.Turn + s.Snap - turned0) - turn) < 0.1f && Mathf.Abs(s.Raise - raised0 - raise) < 0.01f,
                    $"turned {s.Turn + s.Snap - turned0:F1}, raised {s.Raise - raised0:F2}");
            }
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(1f);

            // A wall part in a slot: Shift and the wheel leaves it there.
            var ready2 = new Outcome();
            yield return RundHold(pl, "wall", ready2);
            if (!ready2.Ok) yield break;
            yield return KeysLook(pl, p + new Vector3(2f, 0.2f, 0f));
            yield return Wait(1f);
            var held = BuildMode.HeldBy(pl).GameObject.transform;
            var at = held.position;
            var rot = held.rotation;
            yield return KeysNotch(pl, 1f, true, false, did);
            yield return Wait(0.5f);
            held = BuildMode.HeldBy(pl).GameObject.transform;
            Check("rund keys 7: in a slot, Shift and the wheel does nothing", Vector3.Distance(at, held.position) < 0.01f && Quaternion.Angle(rot, held.rotation) < 1f,
                $"{Vector3.Distance(at, held.position):F2} m, {Quaternion.Angle(rot, held.rotation):F0} degrees, '{RundTitle(pl)}'");
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(1f);

            // One of the game's fences in a slot: Ctrl and the wheel turns it round. A toothed wall's teeth would no longer fit.
            yield return KeysCtrlWheel(pl, p, "st-keys-piece", GuideFence, "the game's fence", 180f);
            yield return KeysCtrlWheel(pl, p, "st-keys-toothed", BrickWindow, "the game's toothed wall", 0f);
            _keysDone = true;
        }

        // The piece is put into the place beside one of its own kind; Ctrl and the wheel turns it by so many degrees there.
        private IEnumerator KeysCtrlWheel(ModPlayer pl, Vector3 p, string id, string key, string name, float turns)
        {
            var piece = Pieces.Find(key);
            var records = new StringBuilder();
            var first = p + new Vector3(-(float)piece.Pitch, 0f, -10f);
            first.y = RundBare(first).y;
            PieceLine(records, id, piece, first);
            Check($"rund keys 7: {name} is written", UseFile(WithRecords(RundBaseText(), records)));
            var ready = new Outcome();
            yield return RunaWait(() => RundLive(id) != null, 30f, name);
            yield return Wait(1f);
            var slot = WallSlot(piece.Key, first + Vector3.right * (float)piece.Pitch);
            if (slot == null) { Check($"rund keys 7: there's a place beside {name}", false); yield break; }
            yield return RundHold(pl, piece.Key, ready);
            if (!ready.Ok) yield break;
            var line = RundFace(slot);
            yield return RundCamera(pl, line + new Vector3(0f, 5f, -7f), line, "rund keys 7");
            yield return Wait(1f);
            RundMeant(pl, slot);
            var held = BuildMode.HeldBy(pl).GameObject.transform;
            var at = held.position;
            var rot = held.rotation;
            Overlay.PiecePose(piece.Key, slot, RundPoint(slot.Pos), false, out var there, out var facing);
            bool inSlot = Flat2(at, there) < 0.05f && Quaternion.Angle(rot, facing) < 1f;
            Check($"rund keys 7: {name} is in the place before the wheel turns", inSlot,
                $"{Flat2(at, there):F2} m and {Quaternion.Angle(rot, facing):F0} degrees from it, '{RundTitle(pl)}'");
            KitProbe.FlyWheel(pl, 1f, false, true);
            yield return Wait(1f);
            held = BuildMode.HeldBy(pl).GameObject.transform;
            float by = Quaternion.Angle(rot, held.rotation), off = Flat2(at, held.position);
            Check($"rund keys 7: Ctrl and the wheel turns {name} {turns:F0} degrees in its place", inSlot && Mathf.Abs(by - turns) < 1f && off < 0.05f,
                $"{by:F0} degrees, {off:F2} m, '{RundTitle(pl)}'");
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ 8

        private IEnumerator KeysShot(ModPlayer p, string name)
        {
            foreach (bool pad in new[] { false, true })
            {
                KitProbe.ForcePad(pad);
                yield return Wait(0.8f);
                Info($"[rund] keys, the hint line {name}, {(pad ? "pad" : "keys")}: {KitProbe.FlyHints(p)}");
                yield return Shot($"rund-keys-{name}-{(pad ? "pad" : "keys")}");
            }
            KitProbe.ForcePad(null);
        }

        private IEnumerator KeysPictures(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            yield return RundPlant("rund keys 8, a wall", KeysRoom(p), ready);
            if (!ready.Ok) yield break;
            yield return KeysLook(pl, KeysWallAim(p));
            yield return KeysShot(pl, "pointing");

            yield return KeysFurniture(pl, "rund keys 8");
            yield return KeysLook(pl, p + new Vector3(8f, 0f, -2f));
            yield return KeysShot(pl, "holding");
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(0.5f);

            yield return RundHold(pl, "wall", ready);
            if (!ready.Ok) yield break;
            yield return KeysLook(pl, p + new Vector3(2f, 0.2f, 0f));
            yield return KeysShot(pl, "slot");
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(0.5f);

            yield return KeysLook(pl, KeysWallAim(p));
            FineTune.Ask(pl, RundLive("st-keys-wall"), false);
            yield return Wait(1.5f);
            yield return KeysShot(pl, "tuning");
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(0.5f);

            var players = new List<ModPlayer>();
            yield return RunbPlayers(4, _field, players);
            if (players.Count < 4) yield break;
            foreach (var x in players) yield return KeysFurniture(x, "rund keys 8, four players");
            yield return KeysShot(players[0], "four");
            foreach (var x in players)
            {
                if (BuildMode.HeldBy(x) != null) yield return Tap(x, ModFlyButton.Back);
                if (x.LocalIndex != 0) BuildMode.CameraOf(x)?.Stop();
            }
            _keysDone = true;
        }

        // ------------------------------------------------------------------ 9

        private IEnumerator KeysRoof(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var mock = TileMockCamera(p);
            var lines = RundRoomLines(p, TileFour);
            KeysLine(lines, "st-fitted", "roof", TileAt(p, 0.5f, 0.5f, TileWalls), new[] { 8f, 3f, 8f }, "red");
            yield return TilePlant("rund keys 9, a red roof", lines, ready);
            if (!ready.Ok) yield break;
            var on = TileAt(p, 0f, 0f, TileWalls);
            var beside = TileAt(p, 2f, 0f, TileWalls);
            yield return TileInHand(mock.From, TileAim(beside), "rund keys 9", ready);
            if (!ready.Ok) yield break;
            Check("rund keys 9: the held tile takes green", Overlay.SetColour(BuildMode.HeldBy(pl), 1, "green"));
            yield return Wait(0.5f);
            string Colour() => BuildMode.HeldBy(pl) is ModWorldObject h ? Overlay.LookOf(h).Colour : "nothing held";
            foreach (var (where, place, wanted, shot) in new[] { ("beside the roof", beside, "green", "beside"), ("on the red roof", on, "red", "on"),
                         ("beside it again", beside, "green", null), ("on it again", on, "red", null) })
            {
                yield return RundCamera(pl, mock.From, TileAim(place), "rund keys 9");
                yield return TileSnaps(place, "rund keys 9, " + where, ready);
                yield return Wait(0.5f);
                Check($"rund keys 9: {where} the held tile is {wanted}", Colour() == wanted, Colour());
                if (shot != null) yield return Shot("rund-keys-roof-" + shot);
            }
            var added = new List<string>();
            yield return TilePress(added);
            var tiles = TileRecords();
            Check("rund keys 9: after the press every tile is red", tiles.Count == 4 && tiles.All(r => r.Colour == "red"),
                $"{tiles.Count} tiles: {string.Join(", ", tiles.Select(r => r.Colour).ToArray())}");
            yield return Wait(1f);
            Check("rund keys 9: the next one keeps the player's green", Colour() == "green", Colour());
            yield return Shot("rund-keys-roof-after");
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("rund keys 9: undo brings the fitted roof back, red", TileRecords().Count == 0 && RunaItem("st-fitted")?.Colour == "red",
                $"{TileRecords().Count} tiles, {RundSays(RunaItem("st-fitted"))}");
            yield return Shot("rund-keys-roof-undone");
            _keysDone = true;
        }
    }
}
