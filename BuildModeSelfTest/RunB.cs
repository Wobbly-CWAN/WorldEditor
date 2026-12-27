// Run B: two launches per edition, Only = runb and Only = runb loop.
// The same safety as Run A (RunA.cs): a world of this run with its mark, the spawn gate, achievements blocked, saved
// values compared after every section. Each section sets up what it needs itself. Sections 1 and 2 reuse Run A2's and
// the toolkit's; 3 to 7 are the colours; 8 is standing things by hand (RunBStanding.cs); 10 is away and back. 9, every object once, is the
// second launch (RunBLoop.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        // Free colours from the swatches, and one no swatch or game surface has.
        private const string RunbRed = "#b72d2d", RunbGreen = "#2db767", RunbBlue = "#2d6eb7", RunbPurple = "#7e2db7",
            RunbYellow = "#e6c255", RunbTeal = "#55e6e1", RunbMagenta = "#ff00ff";
        private static readonly string[] RunbSix = { RunbRed, RunbGreen, RunbBlue, RunbPurple, RunbYellow, RunbTeal };

        private const string RunbGuest = "a guest came";   // what the test's own guest makes MapOverlay throw
        private static float _runbWheelSeconds = 60f;      // Run B2's full list cuts it

        private static readonly List<float> _runbPaintMs = new List<float>(), _runbReadMs = new List<float>();

        private IEnumerator RunB()
        {
            if (!Auto.Value) { Info("[runb] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("runb")) yield break;
            BuildMode.NoMenuAtStart = true;
            _runaPlaced.Clear();
            yield return RunaTimed(0, "start", RunaStart(false), 240f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("runb: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            if (Words.Contains("loop")) { yield return RunbLoopLaunch(); yield break; }   // RunBLoop.cs
            _runbPaintMs.Clear();
            _runbReadMs.Clear();
            var harmony = new Harmony("cwan.buildmodeselftest.runbcost");
            using (var log = new LogCapture(true))
            {
                try
                {
                    RunbTime(harmony, typeof(Overlay), "PreviewColour", nameof(RunbPainted));
                    RunbTime(harmony, typeof(ScreenColour), "Middle", nameof(RunbRead));
                    yield return RunaTimed(1, "L: couch undo", RunbCouchUndo(), 180f);
                    yield return RunaTimed(1, "L: unsafe in the hand", RunbOnEmpty(RunaUnsafe()), 240f);
                    yield return RunaTimed(1, "L: World 5's objects", RunbOnEmpty(RunaA2World5()), 300f);
                    yield return RunaTimed(1, "L: frame time", RunbFrames(), 240f);
                    yield return RunaTimed(2, "toolkit: icongrid and colour", RunbToolkit(), 480f);
                    yield return RunaTimed(3, "colours", RunbColours(), 420f);
                    yield return RunaTimed(4, "in the hand", RunbHand(), 360f);
                    yield return RunaTimed(5, "same ones", RunbSameOnes(), 300f);
                    yield return RunaTimed(6, "eyedropper", RunbDropper(), 420f);
                    yield return RunaTimed(7, "two players", RunbTwo(), 240f);
                    yield return RunaTimed(7, "split screen pictures", RunbSplit(), 780f);
                    yield return RunbStanding();   // section 8 (RunBStanding.cs); 9 is its own launch
                    yield return RunaTimed(10, "away and back", RunbAway(), 360f);
                }
                finally { harmony.UnpatchSelf(); }
                var aside = log.Lines.Where(l => l.Contains("setting it aside") || l.Contains("set aside as")).ToList();
                Check("runb: no file of the loaded world was set aside", aside.Count == 0, string.Join(" | ", aside.Take(3).ToArray()));
                var errors = log.Lines.Where(l => l.Contains("Exception") && (l.Contains("BuildModeMod.") || l.Contains("MapOverlay.")) && !l.Contains(SbOnPurpose) && !l.Contains(RunbGuest)).ToList();
                foreach (var line in errors.Take(10)) Info("[runb] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                Check("runb: no exception from our code", errors.Count == 0, $"{errors.Count} lines");
            }
            RunbCost("preview paint", _runbPaintMs, 8f);
            RunbCost("pixel read", _runbReadMs, 0f);
            Info($"[runb] sections done {DateTime.Now:HH:mm:ss}: {(_catStop == null ? "no saved value changed" : "STOPPED: " + _catStop)}");
            Check("runb: no achievement was tried", _runaTried.Count == 0, string.Join(", ", _runaTried.ToArray()));
            Check("runb: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
        }

        // ------------------------------------------------------------------ what a paint and a read cost

        private static void RunbTime(Harmony harmony, Type type, string method, string record)
        {
            var found = type.GetMethod(method, RunaStatic);
            if (found == null) { Check($"runb cost: {type.Name}.{method} is there to time", false); return; }
            harmony.Patch(found, new HarmonyMethod(typeof(SelfTest), nameof(RunaTickStart)), new HarmonyMethod(typeof(SelfTest), record));
        }

        private static void RunbPainted(long __state) => _runbPaintMs.Add((float)RunaTickMs(__state));

        private static void RunbRead(long __state) => _runbReadMs.Add((float)RunaTickMs(__state));

        private static void RunbCost(string what, List<float> ms, float limit)
        {
            if (ms.Count == 0) { Check($"runb cost: {what} was timed", false, "none happened"); return; }
            var sorted = ms.OrderBy(v => v).ToList();
            float p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
            RunaValue($"{what} ms", $"95th percentile {p95:F2}, max {sorted[sorted.Count - 1]:F2}, {sorted.Count} times", limit > 0f ? limit.ToString("F0") : "reported");
            if (limit > 0f) Check($"runb cost: {what} takes at most {limit:F0} ms at the 95th percentile", p95 <= limit, $"{p95:F2} ms");
        }

        // ------------------------------------------------------------------ helpers

        private static string RunbHex(Color32? c) => c is Color32 v ? ColourText.Hex(v.r, v.g, v.b) : "none";

        private static Color32 RunbRgb(string id)
        {
            ColourText.TryParse(id, out byte r, out byte g, out byte b);
            return new Color32(r, g, b, 255);
        }

        private static bool RunbNear(Color32 a, Color32 b, int by) =>
            Mathf.Abs(a.r - b.r) <= by && Mathf.Abs(a.g - b.g) <= by && Mathf.Abs(a.b - b.b) <= by;

        private static bool RunbIsMagenta(Color32 c) => c.r > 60 && c.b > 60 && c.r > c.g * 1.4f && c.b > c.g * 1.4f;

        private static string RunbColour(ModWorldObject o, int part = 1)
        {
            if (o == null || !o.IsValid) return "gone";
            var look = Overlay.LookOf(o);
            return (part == 1 ? look.Colour : look.Colour2) ?? "-";
        }

        /// <summary>
        /// What the piece is drawn with: its mesh, and for furniture which colours its renderer shows (the preview's and the
        /// kept texture are different objects); for shapes the pixels of the block's texture when readable.
        /// </summary>
        private static string RunbDrawn(ModWorldObject o)
        {
            if (o == null || !o.IsValid) return "gone";
            var renderer = o.GameObject.GetComponent<MeshRenderer>();
            if (renderer == null) return "no renderer";
            var filter = o.GameObject.GetComponent<MeshFilter>();
            int mesh = filter != null && filter.sharedMesh != null ? filter.sharedMesh.GetInstanceID() : 0;
            if (!o.IsPlain) return mesh + ":" + Painter.ShownKey(o.GameObject);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, 0);
            var texture = block.GetTexture("_MainTexture") as Texture2D;
            if (texture == null) return mesh + ":-";
            if (!texture.isReadable) return mesh + ":" + texture.GetInstanceID();
            int hash = 17;
            foreach (var c in texture.GetPixels32()) hash = unchecked(hash * 31 + (c.r << 16 | c.g << 8 | c.b));
            return mesh + ":" + hash;
        }

        private static CatalogueItem RunbItem(Func<CatalogueItem, bool> fits, string what)
        {
            var item = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 4f && ModWorldObjects.IsKnown(i.Key) && fits(i));
            if (item == null) Check($"runb: the catalogue has {what}", false, "none found");
            return item;
        }

        private static bool RunbNamed(CatalogueItem i, string word) => i.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;

        private static CatalogueItem RunbChair() => RunbItem(i => RunbNamed(i, "chair") && Colours.Parts(i.Key) > 0, "a chair that takes a colour");

        private static CatalogueItem RunbSofa() => RunbItem(i => i.Key == RundBenchSofa && Colours.Parts(i.Key) == 2, "a couch with two parts");

        private static CatalogueItem RunbLamp() => RunbItem(i => RunbNamed(i, "lamp") && Colours.Parts(i.Key) > 0, "a lamp that takes a colour");

        private bool RunbReady(string what)
        {
            if (_runaArmed && _catStop == null) return true;
            Check($"runb {what}: spawning is allowed", false, _catStop ?? "not armed");
            return false;
        }

        /// <summary>No record at all: the next section starts from the game's own world.</summary>
        private IEnumerator RunbEmpty()
        {
            var type = typeof(Overlay).Assembly.GetType("MapOverlay.MapFile");
            var write = type.GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Check("runb: an empty list is written", UseFile((string)write.Invoke(Activator.CreateInstance(type, true), null)));
            float until = Time.realtimeSinceStartup + 2f;
            while (_useLeft.Count > 0 && Time.realtimeSinceStartup < until)
            {
                yield return null;
                _useLeft.RemoveAll(o => !o.IsValid || o.Delete());
            }
            yield return Wait(2f);
            var left = NewOnes().Concat(_useLeft).Where(o => o.IsValid).Distinct().ToList();
            _useLeft.Clear();
            Check("runb: nothing of ours is left", left.Count == 0, $"{left.Count}: {string.Join(", ", left.Take(6).Select(Named).ToArray())}");
        }

        /// <summary>An empty file, then flying over the open ground.</summary>
        private IEnumerator RunbField(Outcome result)
        {
            yield return RunbEmpty();
            yield return RunaField(result);
            BuildMode.NoAgain = true;
        }

        /// <summary>Added to <paramref name="got"/> when it's there; nothing without the item.</summary>
        private IEnumerator RunbPut(CatalogueItem item, Vector3 spot, List<ModWorldObject> got)
        {
            if (item == null) { got.Add(null); yield break; }
            int before = got.Count;
            yield return RunaPut(Player(0), item.Key, OnGround(spot), got);
            if (got.Count == before) got.Add(null);
        }

        /// <summary>A shape or a house from <c>TakeShape</c>, put down by this flying player; the new records' pieces.</summary>
        private IEnumerator RunbBuild(ModPlayer p, string key, Vector3 spot, List<ModWorldObject> got)
        {
            var under = new List<ModWorldObject>();
            if (key == "wall") yield return RunFloor(p, spot, under);
            var before = RunaIds();
            BuildMode.TakeShape(p, key);
            yield return Wait(0.5f);
            if (BuildMode.HeldBy(p) == null) { Check($"runb: a {key} is carried", false); yield return RunFloorAway(under); yield break; }
            yield return PutNew(p, RunEdge(under, spot));
            yield return Wait(0.5f);
            var parts = RunaIds().Where(id => !before.Contains(id)).Select(id => RunaBuilt().Get(id)).Where(o => o != null && o.IsValid).ToList();
            if (parts.Count == 0) { Check($"runb: a {key} is put down", false, $"held {Named(BuildMode.HeldBy(p))}"); yield return Tap(p, ModFlyButton.Back); }
            got.AddRange(parts);
            yield return RunFloorAway(under);
        }

        /// <summary>The colour window on this piece, opened and past the frames where the cursor's own colour isn't shown.</summary>
        private IEnumerator RunbWindow(ModPlayer p, ModWorldObject o, Outcome result)
        {
            result.Ok = false;
            if (o == null || !o.IsValid) { Check("runb: there is a piece to colour", false, "it's missing"); yield break; }
            KitProbe.Window(p)?.Close();
            yield return Frames(3);
            ColourWindow.Open(p, o, null);
            yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "the colour window for " + Overlay.NameOf(o));
            yield return Frames(10);
            result.Ok = ColourWindow.IsOpen(p);
            if (!result.Ok) Check($"runb: the colour window opens for {Overlay.NameOf(o)}", false, ColourWindow.WhyNot(p, o) ?? "no reason given");
        }

        private IEnumerator RunbSwatch(ModPlayer p, string colour, bool press)
        {
            int index = Colours.Swatches.ToList().IndexOf(colour);
            bool there = index >= 0 && KitProbe.Swatch(p, "all", index, press);
            if (!there) Check($"runb: there is a swatch {colour}", false, $"index {index}, window '{KitProbe.Window(p)?.Title}'");
            yield return Frames(5);
        }

        private IEnumerator RunbMoreColours(ModPlayer p)
        {
            bool pressed = KitProbe.Press(p, ColourWindow.MoreLabel);
            yield return Frames(8);
            if (!pressed || KitProbe.WheelColor(p) == null) Check("runb: 'More colours' shows the wheel", false, $"pressed {pressed}");
        }

        private IEnumerator RunbTurnWheel(ModPlayer p, Vector2 stick, float light, float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) { KitProbe.Wheel(p, stick, light); yield return null; }
            yield return Frames(3);
        }

        private IEnumerator RunbStartPick(ModPlayer p, ModWorldObject target, Outcome result)
        {
            result.Ok = false;
            yield return RunbWindow(p, target, result);
            if (!result.Ok) yield break;
            bool pressed = KitProbe.Press(p, ColourWindow.PickLabel);
            yield return RunaWait(() => BuildMode.IsPicking(p), 5f, "the eyedropper");
            yield return Frames(5);
            result.Ok = BuildMode.IsPicking(p);
            if (!result.Ok) Check("runb: 'Pick' starts the eyedropper", false, $"pressed {pressed}, flying {Flying(p)}");
        }

        /// <summary>The middle of this player's view, as the eyedropper reads it.</summary>
        private IEnumerator RunbScreen(ModPlayer p, List<Color32?> got)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            var middle = typeof(ScreenColour).GetMethod("Middle", RunaStatic);
            got.Add((Color32?)middle.Invoke(null, new object[] { p }));
        }

        // ------------------------------------------------------------------ 1. the leftovers that need a set-up here

        private IEnumerator RunbCouchUndo()
        {
            var at = new Outcome();
            yield return GoHome(at);
            if (!at.Ok) { Check("runb couch: the couch house is reached", false, at.Detail); yield break; }
            yield return RunbEmpty();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), at);
            yield return GoHome(at);
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
            yield return RunaUndoCouch();
        }

        // Run A's parts add their records to the file as it is.
        private IEnumerator RunbOnEmpty(IEnumerator part)
        {
            yield return RunbEmpty();
            yield return part;
        }

        private IEnumerator RunbFrames()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (at.Ok) yield return RunaFrameTimes();
        }

        // ------------------------------------------------------------------ 2. the toolkit's parts

        private IEnumerator RunbToolkit()
        {
            yield return RunaToolkit("IconGridChecks");
            yield return RunaToolkit("ColourChecks");
            yield return DropJoinedPlayers();
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            using (var log = new LogCapture(true))
            {
                BuildMenu.Open(p);
                yield return Wait(3f);
                var most = log.Lines.Select(l => System.Text.RegularExpressions.Regex.Match(l, @"most on one cell (\d+)"))
                    .Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();
                foreach (var line in log.Lines.Where(l => l.Contains("icon cells made"))) Info("[runb] " + line);
                Check("runb menu: no cell is bound more than twice on opening", most.Count > 0 && most.All(n => n <= 2),
                    most.Count == 0 ? "no opening line" : string.Join(", ", most.Select(n => n.ToString()).ToArray()));
                KitProbe.Window(p)?.Close();
            }
        }

        // ------------------------------------------------------------------ 3. colours

        private IEnumerator RunbColours()
        {
            if (!RunbReady("colours")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return RunbPut(RunbSofa(), _field + new Vector3(-3f, 0f, 6f), got);
            yield return RunbPut(RunbLamp(), _field + new Vector3(3f, 0f, 6f), got);
            var walls = new List<ModWorldObject>();
            yield return RunbBuild(p, "wall", _field + new Vector3(0f, 0f, 9f), walls);
            var sofa = got[0];
            var lamp = got[1];
            var wall = walls.FirstOrDefault();

            foreach (var (piece, name) in new[] { (wall, "wall"), (sofa, "couch"), (lamp, "lamp") })
            {
                if (piece == null || !piece.IsValid) { Check($"runb colours: the {name} is there", false, "it's missing"); continue; }
                yield return LookAt(p, Box(piece.GameObject).center);
                // The first one by the way a player goes: the Change window's "Colour" row.
                if (name == "couch")
                {
                    FurnitureWindow.Open(p, piece);
                    yield return Wait(0.5f);
                    bool pressed = KitProbe.Press(p, ColourWindow.Title);
                    yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "the colour window from the Change window");
                    yield return Frames(10);
                    Check("runb colours: 'Colour' in the Change window opens the colours", pressed && ColourWindow.IsOpen(p), $"pressed {pressed}");
                }
                else yield return RunbWindow(p, piece, at);
                if (!ColourWindow.IsOpen(p)) continue;

                var lines = RunaSnapshot();
                int steps = Overlay.UndoCount(p);
                string own = RunbDrawn(piece);
                yield return RunbSwatch(p, RunbGreen, false);
                string hovered = RunbDrawn(piece);
                Check($"runb colours: the cursor on a swatch shows it on the {name} and keeps nothing",
                    hovered != own && RunaSame(lines, RunaSnapshot()) && Overlay.UndoCount(p) == steps,
                    $"drawn {own} then {hovered}, steps {steps} then {Overlay.UndoCount(p)}; {RunaDiff(lines)}");
                yield return Shot($"runb-ui-preview-{name}");
                // The cursor itself, as the arrows move it.
                KitProbe.Swatch(p, "all", -1, false);
                yield return Frames(3);
                KitProbe.FeedKeys("", KeyCode.RightArrow);
                yield return Frames(8);
                Check($"runb colours: the cursor moved by the arrows shows its colour on the {name}",
                    RunbDrawn(piece) != own && RunaSame(lines, RunaSnapshot()) && Overlay.UndoCount(p) == steps, $"drawn {RunbDrawn(piece)}, own {own}");
                yield return RunbSwatch(p, RunbRed, true);
                Check($"runb colours: A on a swatch colours the {name} in one step",
                    RunbColour(piece) == RunbRed && Overlay.UndoCount(p) == steps + 1, $"{RunbColour(piece)}, {Overlay.UndoCount(p) - steps} steps");
                if (Overlay.ColourParts(piece) == 2)
                {
                    bool tab = KitProbe.ClickTab(p, 1);
                    yield return Frames(10);
                    yield return RunbSwatch(p, RunbBlue, true);
                    Check("runb colours: the second tab colours the couch's second part", tab && RunbColour(piece, 2) == RunbBlue && RunbColour(piece) == RunbRed,
                        $"tab {tab}, {RunbColour(piece)} and {RunbColour(piece, 2)}");
                }
                string kept = RunbDrawn(piece);
                yield return RunbSwatch(p, RunbYellow, false);
                KitProbe.Back(p);
                yield return Frames(8);
                Check($"runb colours: B closes and the {name} is as it was kept",
                    !ColourWindow.IsOpen(p) && RunbDrawn(piece) == kept && Overlay.UndoCount(p) >= steps + 1, $"open {ColourWindow.IsOpen(p)}, drawn {RunbDrawn(piece)} for {kept}");
            }

            // ---- the wheel by a fed stick ----
            if (sofa != null && sofa.IsValid)
            {
                yield return LookAt(p, Box(sofa.GameObject).center);
                yield return RunbWindow(p, sofa, at);
                if (at.Ok)
                {
                    int steps = Overlay.UndoCount(p);
                    string before = RunbColour(sofa);
                    yield return RunbMoreColours(p);
                    var lines = RunaSnapshot();
                    yield return RunbTurnWheel(p, Vector2.right, 0f, 1.6f);
                    for (int i = 0; i < 20; i++)
                    {
                        float a = i * 18f * Mathf.Deg2Rad;
                        KitProbe.Wheel(p, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0f);
                        yield return Frames(2);
                    }
                    yield return RunbTurnWheel(p, Vector2.left, 0f, 0.5f);
                    var chosen = KitProbe.WheelColor(p);
                    Check("runb wheel: moving it shows colours and keeps nothing", chosen != null && Overlay.UndoCount(p) == steps && RunaSame(lines, RunaSnapshot()),
                        $"at {RunbHex(chosen)}, {Overlay.UndoCount(p) - steps} steps; {RunaDiff(lines)}");
                    yield return Shot("runb-ui-wheel");
                    KitProbe.FeedPad(p, "A");
                    yield return Frames(10);
                    Check("runb wheel: 20 moves and A are one step", RunbColour(sofa) == RunbHex(chosen) && Overlay.UndoCount(p) == steps + 1,
                        $"{RunbColour(sofa)} for {RunbHex(chosen)}, {Overlay.UndoCount(p) - steps} steps");
                    KitProbe.Window(p)?.Close();
                    yield return Frames(5);
                    var done = new Outcome();
                    yield return RunaStep(p, true, done);
                    yield return Wait(0.5f);
                    Check("runb wheel: undo brings the colour before back", done.Ok && RunbColour(sofa) == before, $"'{done.Detail}', {RunbColour(sofa)} for {before}");
                    yield return RunaStep(p, false, done);
                    yield return Wait(0.5f);
                    Check("runb wheel: redo gives the wheel's colour again", done.Ok && RunbColour(sofa) == RunbHex(chosen), $"'{done.Detail}', {RunbColour(sofa)}");

                    // ---- a minute on the wheel: textures ----
                    yield return RunbWindow(p, sofa, at);
                    if (at.Ok)
                    {
                        yield return RunbMoreColours(p);
                        int textures = Textures();
                        float t0 = Time.unscaledTime;
                        while (Time.unscaledTime - t0 < _runbWheelSeconds)
                        {
                            float a = (Time.unscaledTime - t0) * 2f;
                            KitProbe.Wheel(p, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), Mathf.Sin(a * 0.3f));
                            yield return null;
                        }
                        int after = Textures();
                        RunaValue($"colour textures before and after {_runbWheelSeconds:F0} s on the wheel", $"{textures} and {after}", "one more at most");
                        Check("runb wheel: a minute on it leaves at most one texture more", after <= textures + 1, $"{textures} then {after}");
                        KitProbe.FeedPad(p, "B");
                        yield return Frames(8);
                        KitProbe.Window(p)?.Close();
                        Check("runb wheel: B keeps the colour from before", RunbColour(sofa) == RunbHex(chosen), RunbColour(sofa));
                    }
                }
            }

            // ---- a thing that keeps its colour ----
            var tree = WobblyHolidayScriptableObject.GetCurrentHoliday() == WobblyHoliday.Christmas ? Tree() : null;
            ModWorldObject grey = tree;
            if (grey == null)
            {
                var plain = new List<ModWorldObject>();
                yield return RunbPut(RunbItem(i => Colours.Parts(i.Key) == 0, "a thing without colours"), _field + new Vector3(6f, 0f, 5f), plain);
                grey = plain[0];
                Info("[runb] greyed: no tree here (not Christmas, or not at home); " + (grey == null ? "nothing" : Overlay.NameOf(grey)) + " instead");
            }
            else Info("[runb] greyed: the tree");
            if (grey != null)
            {
                FurnitureWindow.Open(p, grey);
                yield return Wait(0.8f);
                var row = Row(p, ColourWindow.KeepsLine);
                Check($"runb colours: {Overlay.NameOf(grey)} has a greyed row that it keeps its colour", row != null && (row.Greyed || !row.Enabled),
                    row == null ? "no row: " + string.Join(", ", KitProbe.Rows(p).Select(r => r.Label).ToArray()) : $"greyed {row.Greyed}, enabled {row.Enabled}");
                yield return Shot("runb-ui-greyed");
                KitProbe.Window(p)?.Close();
                yield return Frames(5);
            }
            else Check("runb colours: there is a thing that keeps its colour", false);

            yield return RunbSixColours(p);
        }

        /// <summary>Six free colours on furniture and on walls, seen beside the swatches.</summary>
        private IEnumerator RunbSixColours(ModPlayer p)
        {
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var chair = RunbChair();
            var chairs = new List<ModWorldObject>();
            var walls = new List<ModWorldObject>();
            for (int i = 0; i < 6; i++)
            {
                float x = (i - 3) * 2.2f;
                yield return RunbPut(chair, _field + new Vector3(x, 0f, 6f), chairs);
                var one = new List<ModWorldObject>();
                yield return RunbBuild(p, "wall", _field + new Vector3(x * 2f, 0f, 11f), one);
                walls.Add(one.FirstOrDefault());
            }
            int painted = 0;
            for (int i = 0; i < 6; i++)
                foreach (var o in new[] { chairs[i], walls[i] })
                    if (o != null && o.IsValid && Overlay.SetColour(o, 1, RunbSix[i])) painted++;
            Check("runb colours: six chairs and six walls take six free colours", painted == 12, $"{painted} of 12");
            yield return Wait(1f);
            yield return FlyTo(p, _field + new Vector3(0f, 4f, -1f));
            yield return LookAt(p, _field + new Vector3(1.5f, 0.5f, 8f));
            yield return Shot("runb-world-six");
            if (chairs[0] != null)
            {
                yield return RunbWindow(p, chairs[0], at);
                yield return Shot("runb-ui-six-swatches");
                KitProbe.Window(p)?.Close();
            }
        }

        // ------------------------------------------------------------------ 4. in the hand

        private IEnumerator RunbHand()
        {
            if (!RunbReady("hand")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var chair = RunbChair();
            if (chair != null)
            {
                BuildMode.NoAgain = false;
                yield return RunaPick(p, chair);
                var first = BuildMode.HeldBy(p);
                if (first == null) Check("runb hand: a chair is carried", false);
                else
                {
                    var lines = RunaSnapshot();
                    yield return Tap(p, ModFlyButton.Extra1);
                    yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "X with a thing in the hand");
                    yield return Frames(10);
                    Check("runb hand: X with a chair in the hand opens its colours", ColourWindow.IsOpen(p));
                    yield return RunbSwatch(p, RunbPurple, true);
                    yield return Shot("runb-ui-hand");
                    KitProbe.Back(p);
                    yield return Frames(10);
                    Check("runb hand: B closes, the chair is still carried and nothing is put down",
                        !ColourWindow.IsOpen(p) && BuildMode.HeldBy(p) == first && RunaSame(lines, RunaSnapshot()), $"held {Named(BuildMode.HeldBy(p))}; {RunaDiff(lines)}");
                    yield return PutNew(p, OnGround(_field + new Vector3(2f, 0f, 6f)));
                    yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject n && n != first, 22f, "the next chair");
                    var next = BuildMode.HeldBy(p);
                    Check("runb hand: the chair put down and the next one have the colour",
                        next != null && next != first && RunbColour(first) == RunbPurple && RunbColour(next) == RunbPurple,
                        $"first {RunbColour(first)}, next {(next == null ? "none" : RunbColour(next))}");
                    yield return Wait(0.5f);
                    yield return Shot("runb-world-chairs");
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(1f);
                }
                BuildMode.NoAgain = true;

                // ---- X on a cell of the Build menu ----
                yield return Tap(p, MenuKeys.Open);
                yield return RunaWait(() => RunaMenuOpen(p), 5f, "the Build menu");
                if (!RunaMenuOpen(p)) Check("runb hand: the Build menu opens", false);
                else
                {
                    KitProbe.Window(p).TabId = chair.Tab;
                    yield return Wait(0.8f);
                    bool focused = KitProbe.Focus(p, chair.Name);
                    yield return Frames(3);
                    KitProbe.FeedPad(p, "X");
                    yield return RunaWait(() => BuildMode.HeldBy(p) != null && ColourWindow.IsOpen(p), 22f, "X on a cell to bring the thing and its colours");
                    Check("runb hand: X on a menu cell takes the thing and opens its colours", BuildMode.HeldBy(p) != null && ColourWindow.IsOpen(p),
                        $"focused {focused}, held {Named(BuildMode.HeldBy(p))}, open {ColourWindow.IsOpen(p)}");
                    yield return Shot("runb-ui-cell-x");
                    KitProbe.Window(p)?.Close();
                    yield return Frames(5);
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(1f);
                }
            }
            yield return RunbGameCouch();
        }

        /// <summary>The game's couch picked up, coloured, put down; two undos bring it home in its own colours.</summary>
        private IEnumerator RunbGameCouch()
        {
            var at = new Outcome();
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return GoHome(at);
            if (!at.Ok) { Check("runb game couch: home is reached", false, at.Detail); yield break; }
            yield return RunbEmpty();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), at);
            yield return GoHome(at);
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var shift = stand != null
                ? RoomBeside(couch.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(couch.GameObject, 1.5f, stand.Value, false)
                : null;
            if (shift == null) { Check("runb game couch: there is a couch and room beside it", false, $"couch {couch != null}, stand {stand != null}"); yield break; }
            yield return StandUp(LocalPc(), stand.Value, Box(couch.GameObject).center);
            yield return RunaClearHelicopter(couch.GameObject.transform.position);
            var home = couch.GameObject.transform.position;
            var floor = Box(couch.GameObject);
            var aim = new Vector3(floor.center.x, floor.min.y, floor.center.z) + shift.Value;
            var flying = new Outcome();
            yield return Begin(p, flying);
            if (!flying.Ok) yield break;
            int steps = Overlay.UndoCount(p);
            var picked = new Outcome();
            yield return PickUp(LocalPc(), p, couch, picked);
            if (!picked.Ok) { Check("runb game couch: it is picked up", false, Named(BuildMode.HeldBy(p))); yield break; }
            yield return Tap(p, ModFlyButton.Extra1);
            yield return RunaWait(() => ColourWindow.IsOpen(p), 5f, "the couch's colours");
            yield return Frames(10);
            yield return RunbSwatch(p, RunbGreen, true);
            KitProbe.Window(p)?.Close();
            yield return Frames(8);
            yield return PutNew(p, aim);
            yield return Wait(1f);
            float moved = Vector3.Distance(couch.GameObject.transform.position, home);
            Check("runb game couch: coloured in the hand and put down somewhere else",
                BuildMode.HeldBy(p) == null && moved > 0.5f && RunbColour(couch) == RunbGreen, $"moved {moved:F2} m, {RunbColour(couch)}, held {Named(BuildMode.HeldBy(p))}");
            yield return Look("runb", home + new Vector3(0f, 2.2f, 0f) + (stand.Value - home).normalized * 2.5f, couch.GameObject.transform.position, 1f);
            yield return Shot("runb-world-game-couch");
            _probeCamera?.Stop();
            _probeCamera = null;
            var done = new Outcome();
            int undone = 0;
            for (int i = 0; i < 2 && Overlay.UndoCount(p) > steps; i++)
            {
                yield return RunaStep(p, true, done);
                if (done.Ok) undone++;
                else Info("[runb] game couch undo: " + done.Detail);
                yield return Wait(2f);
            }
            var now = Couch();
            float off = now == null ? -1f : Vector3.Distance(now.GameObject.transform.position, home);
            Check("runb game couch: two undos bring it home in its own colours", undone == 2 && now != null && off <= 0.05f && Overlay.LookOf(now).Colour == null,
                $"{undone} undos, {off:F3} m off, colour {(now == null ? "gone" : RunbColour(now))}");
        }

        // ------------------------------------------------------------------ 5. all the same ones

        private IEnumerator RunbSameOnes()
        {
            if (!RunbReady("same ones")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var house = new List<ModWorldObject>();
            yield return RunbBuild(p, "kit.house", _field + new Vector3(0f, 0f, 14f), house);
            var walls = house.Where(o => Overlay.CopyKey(o) == "wall").ToList();
            if (walls.Count < 2) Check("runb same: a house with walls is put down", false, $"{house.Count} parts, {walls.Count} walls");
            else
            {
                yield return Look("runb", _field + new Vector3(10f, 8f, 2f), _field + new Vector3(0f, 1f, 14f), 1f);
                yield return Shot("runb-world-house-before");
                _probeCamera?.Stop();
                _probeCamera = null;
                yield return OverField(_field, at);
                if (at.Ok) yield return RunbSameStep(p, walls[0], walls.Skip(1).ToList(), new List<ModWorldObject>(), RunbTeal, "a house's walls", "house");
            }

            yield return RunbField(at);
            if (!at.Ok) yield break;
            var chair = RunbChair();
            var near = new List<ModWorldObject>();
            foreach (var x in new[] { -3f, 0f, 3f }) yield return RunbPut(chair, _field + new Vector3(x, 0f, 6f), near);
            var far = new List<ModWorldObject>();
            yield return RunbPut(chair, _field + new Vector3(0f, 0f, 42f), far);
            if (near.Any(o => o == null) || far[0] == null) { Check("runb same: three chairs near and one 40 m away", false); yield break; }
            yield return RunbSameStep(p, near[0], near.Skip(1).ToList(), far, RunbYellow, "chairs within 30 m", "chairs");
        }

        /// <summary>The first coloured, then "all the same ones": the others get it, the far ones don't, one undo takes that back.</summary>
        private IEnumerator RunbSameStep(ModPlayer p, ModWorldObject first, List<ModWorldObject> others, List<ModWorldObject> not, string colour, string what, string shot)
        {
            var at = new Outcome();
            yield return LookAt(p, Box(first.GameObject).center);
            yield return RunbWindow(p, first, at);
            if (!at.Ok) yield break;
            yield return RunbSwatch(p, colour, true);
            int steps = Overlay.UndoCount(p);
            var was = others.Select(o => RunbColour(o)).ToList();   // a house's walls have a colour of their own
            bool pressed = KitProbe.Press(p, ColourWindow.SameLabel);
            yield return Wait(1.5f);
            string told = string.Join(" | ", NotifyFeed(LocalPc()).ToArray());
            Check($"runb same: {what} all take the colour, in one step",
                pressed && others.All(o => RunbColour(o) == colour) && not.All(o => RunbColour(o) == "-") && Overlay.UndoCount(p) == steps + 1,
                $"pressed {pressed}, others [{string.Join(" ", others.Select(o => RunbColour(o)).ToArray())}], far [{string.Join(" ", not.Select(o => RunbColour(o)).ToArray())}], {Overlay.UndoCount(p) - steps} steps, told '{told}'");
            yield return Shot($"runb-ui-same-{shot}");
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
            yield return Look("runb", _field + new Vector3(10f, 8f, 0f), Box(first.GameObject).center, 1f);
            yield return Shot($"runb-world-same-{shot}");
            _probeCamera?.Stop();
            _probeCamera = null;
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(1f);
            Check($"runb same: one undo takes {what} back and keeps the first one's",
                done.Ok && others.Select(o => RunbColour(o)).SequenceEqual(was) && RunbColour(first) == colour,
                $"'{done.Detail}', first {RunbColour(first)}, others [{string.Join(" ", others.Select(o => RunbColour(o)).ToArray())}]");
            yield return Wait(0.5f);
        }

        // ------------------------------------------------------------------ 6. the eyedropper

        private IEnumerator RunbDropper()
        {
            if (!RunbReady("eyedropper")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return RunbPut(RunbChair(), _field + new Vector3(-3f, 0f, 6f), got);
            var walls = new List<ModWorldObject>();
            yield return RunbBuild(p, "wall", _field + new Vector3(2f, 0f, 9f), walls);
            var target = got[0];
            var wall = walls.FirstOrDefault();
            if (target == null || wall == null || !Overlay.SetColour(wall, 1, RunbRed)) { Check("runb eyedropper: a chair and a red wall", false); }
            else
            {
                yield return RunbStartPick(p, target, at);
                if (at.Ok)
                {
                    yield return LookAt(p, Box(wall.GameObject).center);
                    yield return Wait(1f);
                    var hints = KitProbe.FlyHints(p) ?? "";
                    Check("runb eyedropper: on the red wall the square has its exact colour", hints.Contains("swatch " + RunbRed.Substring(1)), hints);
                    yield return Shot("runb-ui-eyedropper-wall");
                    yield return Tap(p, ModFlyButton.Use);
                    yield return Wait(1f);
                    Check("runb eyedropper: A gives the chair the wall's exact colour and the window comes back",
                        RunbColour(target) == RunbRed && ColourWindow.IsOpen(p) && !BuildMode.IsPicking(p), $"{RunbColour(target)}, open {ColourWindow.IsOpen(p)}");
                    KitProbe.Window(p)?.Close();
                    yield return Frames(5);
                }
                yield return RunbStartPick(p, target, at);
                if (at.Ok)
                {
                    yield return LookAt(p, OnGround(_field + new Vector3(-7f, 0f, 6f)));
                    yield return Wait(1.5f);
                    var read = new List<Color32?>();
                    yield return RunbScreen(p, read);
                    yield return Shot("runb-ui-eyedropper-ground");
                    yield return Tap(p, ModFlyButton.Use);
                    yield return Wait(1f);
                    string now = RunbColour(target);
                    Check("runb eyedropper: on the ground A takes the screen's colour",
                        now != RunbRed && now.StartsWith("#", StringComparison.Ordinal) && read[0] != null && RunbNear(RunbRgb(now), read[0].Value, 30),
                        $"took {now}, the screen's middle is {RunbHex(read[0])}");
                    KitProbe.Window(p)?.Close();
                    yield return Frames(5);
                }
            }
            yield return RunbNotDrawn();
        }

        /// <summary>Under the eyedropper the held thing isn't drawn, and it comes back however the picking ends.</summary>
        private IEnumerator RunbNotDrawn(params string[] ways)
        {
            if (ways.Length == 0) ways = new[] { "A", "B", "leaving Build mode", "a guest joining", "a delete" };
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            var had = new HashSet<string>(NewRecords().Select(c => c.Id));
            yield return RunbPut(RunbSofa(), _field + new Vector3(0f, 0f, 6f), got);
            var piece = got[0];
            if (piece == null) { Check("runb hidden: a couch to hold", false); yield break; }
            var id = NewRecords().Select(c => c.Id).FirstOrDefault(i => !had.Contains(i));

            var key = RunbSofa()?.Key;
            foreach (var how in ways)
            {
                if (piece == null || !piece.IsValid) piece = RunaNewNear(key, _field, 20f);
                if (piece == null) { Check($"runb hidden, {how}: the couch is there", false, "no couch left"); continue; }
                KitProbe.Window(p)?.Close();
                if (!Flying(p)) { yield return Begin(p, at); if (!at.Ok) continue; }
                yield return FlyTo(p, _field + Vector3.up * 2.5f);
                if (BuildMode.HeldBy(p) != piece)
                {
                    var picked = new Outcome();
                    yield return PickUp(LocalPc(), p, piece, picked);
                    if (!picked.Ok) { Check($"runb hidden, {how}: the couch is picked up", false, Named(BuildMode.HeldBy(p))); continue; }
                }
                Overlay.SetColour(piece, 1, RunbMagenta);
                Overlay.SetColour(piece, 2, RunbMagenta);
                yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 7f)));
                yield return Wait(0.5f);
                var drawn = piece.GameObject.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToList();
                yield return RunbStartPick(p, piece, at);
                if (!at.Ok) continue;
                yield return LookAt(p, drawn.Count > 0 ? drawn[0].bounds.center : Box(piece.GameObject).center);
                yield return Wait(1f);
                var read = new List<Color32?>();
                yield return RunbScreen(p, read);
                Check($"runb hidden, {how}: under the eyedropper the held couch isn't drawn",
                    drawn.Count > 0 && drawn.All(r => r != null && !r.enabled) && read[0] != null && !RunbIsMagenta(read[0].Value),
                    $"{drawn.Count(r => r != null && r.enabled)} of {drawn.Count} still on, the middle of the screen is {RunbHex(read[0])}");
                if (how == "B") yield return Shot("runb-ui-eyedropper-hidden");

                var deleted = false;
                if (how == "A") yield return Tap(p, ModFlyButton.Use);
                else if (how == "B") yield return Tap(p, ModFlyButton.Back);
                else if (how == "leaving Build mode") BuildMode.CameraOf(p)?.Stop();
                else if (how == "a guest joining")
                {
                    Hook("PretendGuest").SetValue(null, true);
                    yield return Wait(2f);
                    Info($"[runb] hidden: with a guest, picking {BuildMode.IsPicking(p)}, held {Named(BuildMode.HeldBy(p))}");
                    if (BuildMode.IsPicking(p)) yield return Tap(p, ModFlyButton.Back);
                }
                else
                {
                    // Overlay.Delete(piece) refuses a held one on purpose: a player gets here through the change list.
                    var record = Overlay.Changes.FirstOrDefault(c => c.Id == id);
                    using (Overlay.Step(p, "Couch deleted")) deleted = record != null && Overlay.Delete(record);
                    Check("runb hidden, a delete: the held couch can be deleted under the eyedropper", deleted);
                }
                yield return Wait(1.5f);

                if (how == "a delete" && deleted)
                {
                    Check("runb hidden, a delete: the picking ends and nothing is held", !BuildMode.IsPicking(p) && BuildMode.HeldBy(p) == null,
                        $"picking {BuildMode.IsPicking(p)}, held {Named(BuildMode.HeldBy(p))}");
                    var done = new Outcome();
                    yield return RunaStep(p, true, done);
                    yield return RunaWait(() => RunaNewNear(key, _field, 20f) != null, 25f, "the deleted couch to come back");
                    var back = RunaNewNear(key, _field, 20f);
                    Check("runb hidden, a delete: undone, the couch is drawn", back != null && back.GameObject.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                        $"'{done.Detail}', there {back != null}");
                }
                else
                {
                    if (BuildMode.IsPicking(p)) yield return Tap(p, ModFlyButton.Back);
                    Check($"runb hidden, {how}: the couch is drawn again", drawn.All(r => r == null || r.enabled) && piece.IsValid
                        && piece.GameObject.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                        $"{drawn.Count(r => r != null && !r.enabled)} of {drawn.Count} still off, valid {piece.IsValid}, picking {BuildMode.IsPicking(p)}");
                    if (how == "B" && ColourWindow.IsOpen(p))
                    {
                        // The same read with it drawn: otherwise "not magenta" says nothing.
                        read.Clear();
                        yield return RunbScreen(p, read);
                        Check("runb hidden, B: the screen's middle shows the couch again", read[0] != null && RunbIsMagenta(read[0].Value), RunbHex(read[0]));
                        yield return Shot("runb-ui-eyedropper-back");
                    }
                }
                Hook("PretendGuest").SetValue(null, false);
                KitProbe.Window(p)?.Close();
                yield return Frames(5);
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
        }

        // ------------------------------------------------------------------ 7. two players

        private IEnumerator RunbTwo()
        {
            if (!RunbReady("two players")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var chair = RunbChair();
            var got = new List<ModWorldObject>();
            yield return RunbPut(chair, _field + new Vector3(-3f, 0f, 6f), got);
            yield return RunbPut(chair, _field + new Vector3(3f, 0f, 6f), got);
            if (got[0] == null || got[1] == null) { Check("runb two: two chairs", false); yield break; }
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, _field, players);
            if (players.Count < 2) yield break;
            var p = players[0];
            var p2 = players[1];
            var a = got[0];
            var b = got[1];
            yield return LookAt(p, Box(a.GameObject).center);
            yield return LookAt(p2, Box(b.GameObject).center);
            yield return RunbWindow(p, a, at);
            var other = new Outcome();
            yield return RunbWindow(p2, b, other);
            if (!at.Ok || !other.Ok) yield break;
            string why = ColourWindow.WhyNot(p2, a);
            KitProbe.Window(p2)?.Close();
            yield return Frames(5);
            ColourWindow.Open(p2, a, null);
            yield return Frames(5);
            Check("runb two: player 2 can't open player 1's chair and is told why",
                why != null && why.EndsWith(ColourWindow.ChangingLine, StringComparison.Ordinal) && !ColourWindow.IsOpen(p2) && ColourWindow.IsOpen(p),
                $"'{why ?? "no reason"}', open {ColourWindow.IsOpen(p2)}");
            yield return RunbWindow(p2, b, other);
            if (!other.Ok) yield break;
            int steps = Overlay.UndoCount(p), steps2 = Overlay.UndoCount(p2);
            string own1 = RunbHex(Overlay.ShownColour(a, 1)), own2 = RunbHex(Overlay.ShownColour(b, 1));
            yield return RunbMoreColours(p);
            yield return RunbMoreColours(p2);
            float until = Time.unscaledTime + 1.6f;
            while (Time.unscaledTime < until)
            {
                KitProbe.Wheel(p, Vector2.right, 0f);
                KitProbe.Wheel(p2, Vector2.left, 0f);
                yield return null;
            }
            yield return Frames(3);
            var one = KitProbe.WheelColor(p);
            var two = KitProbe.WheelColor(p2);
            Check("runb two: each player's wheel is their own, and each was turned", one != null && two != null && RunbHex(one) != RunbHex(two) && RunbHex(one) != own1 && RunbHex(two) != own2,
                $"{RunbHex(one)} and {RunbHex(two)}, the chairs' own {own1} and {own2}");
            yield return Shot("runb-split2-two-wheels");
            KitProbe.FeedPad(p, "A");
            yield return Frames(10);
            KitProbe.FeedPad(p2, "A");
            yield return Frames(10);
            Check("runb two: A on each gives each chair its own colour, one step each",
                RunbColour(a) == RunbHex(one) && RunbColour(b) == RunbHex(two) && Overlay.UndoCount(p) == steps + 1 && Overlay.UndoCount(p2) == steps2 + 1,
                $"{RunbColour(a)} and {RunbColour(b)}, steps +{Overlay.UndoCount(p) - steps} and +{Overlay.UndoCount(p2) - steps2}");
            foreach (var x in players) KitProbe.Window(x)?.Close();
            yield return Frames(5);
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(0.5f);
            Check("runb two: player 1's undo takes only their colour", done.Ok && RunbColour(a) == "-" && RunbColour(b) == RunbHex(two), $"'{done.Detail}', {RunbColour(a)} and {RunbColour(b)}");
            yield return RunaStep(p2, true, done);
            yield return Wait(0.5f);
            Check("runb two: and player 2's takes theirs", done.Ok && RunbColour(b) == "-", $"'{done.Detail}', {RunbColour(b)}");
        }

        /// <summary>This many local players, all flying over <paramref name="centre"/>, side by side.</summary>
        // <paramref name="floor"/>: the height they stand at; without it the highest ground, which under a roof is the roof.
        private IEnumerator RunbPlayers(int count, Vector3 centre, List<ModPlayer> got, float? floor = null)
        {
            got.Clear();
            while (LocalPcs().Count < count)
            {
                var joined = new Outcome();
                yield return JoinLocalPlayer(joined);
                if (!joined.Ok) { Check($"runb split: {count} players", false, "no player joined"); yield break; }
            }
            yield return Wait(3f);
            var pcs = LocalPcs();
            var all = Net.LocalPlayers.OrderBy(x => x.LocalIndex).ToList();
            if (all.Count < count) { Check($"runb split: {count} players", false, $"{all.Count} listed; {ViewportRects()}"); yield break; }
            foreach (var x in all) BuildMode.CameraOf(x)?.Stop();
            for (int i = 0; i < count; i++)
            {
                var stand = centre + new Vector3((i - (count - 1) / 2f) * 1.5f, 0f, -1f);
                if (floor != null) stand.y = floor.Value;
                yield return StandUp(pcs[i], floor != null ? stand : OnGround(stand), centre + Vector3.forward * 6f);
            }
            for (int i = 0; i < count; i++)
            {
                var flying = new Outcome();
                yield return Begin(all[i], flying);
                if (!flying.Ok) yield break;
                yield return FlyTo(all[i], centre + new Vector3((i - (count - 1) / 2f) * 1.5f, 2.5f, 0f));
                got.Add(all[i]);
            }
        }

        // The game's own couch in free colours as 2 and 4 players see it, then our things, the colour window's pages and
        // the change list; with 4, the eyedropper as player 3.
        private IEnumerator RunbSplit(params int[] counts)
        {
            if (counts.Length == 0) counts = new[] { 2, 4 };
            if (!RunbReady("split")) yield break;
            var at = new Outcome();
            yield return RunbEmpty();
            yield return GoHome(at);
            if (!at.Ok) Check("runb split: home is reached", false, at.Detail);
            else
            {
                yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
                var couch = Couch();
                if (couch == null || !Overlay.SetColour(couch, 1, RunbPurple)) Check("runb split: the game's couch takes a colour", false);
                else
                    foreach (int count in counts)
                    {
                        var stand = PointingStand(couch.GameObject);
                        if (stand == null) { Check("runb split: a place to see the game's couch from", false); break; }
                        var players = new List<ModPlayer>();
                        yield return RunbPlayers(count, stand.Value, players);
                        if (players.Count < count) continue;
                        foreach (var x in players)
                        {
                            yield return FlyTo(x, stand.Value + Vector3.up * 1.6f, 3f);
                            yield return LookAt(x, Box(couch.GameObject).center);
                        }
                        yield return Wait(1f);
                        yield return Shot($"runb-split{count}-game-couch");
                        foreach (var x in players) BuildMode.CameraOf(x)?.Stop();
                        yield return Wait(1f);
                    }
                yield return DropJoinedPlayers();
            }

            yield return RunbField(at);
            if (!at.Ok) yield break;
            var one = Player(0);
            var sofa = RunbSofa();
            var got = new List<ModWorldObject>();
            yield return RunbPut(sofa, _field + new Vector3(-6f, 0f, 6f), got);
            var walls = new List<ModWorldObject>();
            yield return RunbBuild(one, "wall", _field + new Vector3(-2f, 0f, 9f), walls);
            got.Add(walls.FirstOrDefault());
            yield return RunbPut(RunbChair(), _field + new Vector3(2f, 0f, 6f), got);
            yield return RunbPut(RunbLamp(), _field + new Vector3(6f, 0f, 6f), got);
            yield return RunbPut(sofa, _field + new Vector3(-6f, 0f, 12f), got);   // one more, for "the same ones"
            var colours = new[] { RunbRed, RunbGreen, RunbBlue, RunbYellow };
            for (int i = 0; i < 4; i++)
                if (got[i] == null || !Overlay.SetColour(got[i], 1, colours[i])) Check($"runb split: thing {i + 1} takes a colour", false);

            foreach (int count in counts)
            {
                var players = new List<ModPlayer>();
                yield return RunbPlayers(count, _field, players);
                if (players.Count < count) continue;
                var things = got.Take(count).ToList();
                for (int i = 0; i < count; i++)
                    if (things[i] != null) yield return LookAt(players[i], Box(things[i].GameObject).center);
                yield return Wait(1f);
                yield return Shot($"runb-split{count}-things");
                for (int i = 0; i < count; i++) yield return RunbWindow(players[i], things[i], at);
                yield return Shot($"runb-split{count}-swatches");
                Check($"runb split: {count} players have the colour window", players.All(ColourWindow.IsOpen), $"{players.Count(ColourWindow.IsOpen)} of {count}");
                foreach (var x in players.Where(ColourWindow.IsOpen)) yield return RunbMoreColours(x);
                yield return Shot($"runb-split{count}-wheel");
                foreach (var x in players) KitProbe.Window(x)?.Close();
                yield return Frames(8);

                for (int i = 0; i < count; i++) yield return RunbStartPick(players[i], things[i], at);
                for (int i = 0; i < count; i++) yield return LookAt(players[i], OnGround(_field + new Vector3((i - 1.5f) * 2f, 0f, 4f)));
                yield return Wait(1.5f);
                yield return Shot($"runb-split{count}-eyedropper");
                Check($"runb split: {count} players pick, each with their own square", players.All(x => KitProbe.FlyHints(x)?.Contains("swatch ") == true),
                    string.Join(" | ", players.Select(x => KitProbe.FlyHints(x) ?? "none").ToArray()));
                foreach (var x in players) yield return Tap(x, ModFlyButton.Back);
                yield return Wait(1f);
                foreach (var x in players) KitProbe.Window(x)?.Close();
                yield return Frames(8);

                if (count == 4) yield return RunbThirdPicks(players, got[2], got[1]);

                // ---- the same ones, and the change list, in a part of the screen ----
                if (got[0] != null)
                {
                    yield return LookAt(players[0], Box(got[0].GameObject).center);
                    yield return RunbWindow(players[0], got[0], at);
                    if (at.Ok)
                    {
                        bool pressed = KitProbe.Press(players[0], ColourWindow.SameLabel);
                        yield return Wait(1.5f);
                        Check($"runb split {count}: 'the same ones' can be pressed", pressed && RunbColour(got[4]) == RunbColour(got[0]),
                            $"pressed {pressed}, the other couch {RunbColour(got[4])}");
                        yield return Shot($"runb-split{count}-same");
                        KitProbe.Window(players[0])?.Close();
                        yield return Frames(8);
                    }
                }
                yield return RunbList(players[0], $"runb-split{count}-list");
                foreach (var x in players) BuildMode.CameraOf(x)?.Stop();
                yield return Wait(1f);
            }
            yield return DropJoinedPlayers();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var alone = new List<ModWorldObject>();
            yield return RunbPut(sofa, _field + new Vector3(0f, 0f, 6f), alone);
            if (alone[0] != null && Overlay.SetColour(alone[0], 1, RunbRed)) yield return RunbList(Player(0), "runb-ui-list");
        }

        /// <summary>Player 3 of 4 takes a wall's exact colour, then a pixel colour of their own view.</summary>
        private IEnumerator RunbThirdPicks(List<ModPlayer> players, ModWorldObject target, ModWorldObject wall)
        {
            var third = players[2];
            if (target == null || wall == null) { Check("runb split: player 3 has a chair and a wall", false); yield break; }
            string exact = RunbColour(wall);
            var at = new Outcome();
            yield return RunbStartPick(third, target, at);
            if (!at.Ok) yield break;
            yield return LookAt(third, Box(wall.GameObject).center);
            yield return Wait(1f);
            yield return Tap(third, ModFlyButton.Use);
            yield return Wait(1f);
            Check("runb split: player 3 takes the wall's exact colour", RunbColour(target) == exact, $"{RunbColour(target)} for {exact}");
            KitProbe.Window(third)?.Close();
            yield return Frames(5);
            // Player 1 looks at the sky meanwhile, so a read of the wrong view shows.
            yield return Turn(players[0], 0f, -60f);
            yield return RunbStartPick(third, target, at);
            if (!at.Ok) yield break;
            yield return LookAt(third, OnGround(_field + new Vector3(3f, 0f, 3f)));
            yield return Wait(1.5f);
            var read = new List<Color32?>();
            yield return RunbScreen(third, read);
            yield return RunbScreen(players[0], read);
            yield return Shot("runb-split4-eyedropper-player3");
            yield return Tap(third, ModFlyButton.Use);
            yield return Wait(1f);
            string took = RunbColour(target);
            Check("runb split: player 3's pixel colour is from their own view",
                took.StartsWith("#", StringComparison.Ordinal) && read[0] != null && RunbNear(RunbRgb(took), read[0].Value, 30),
                $"took {took}; player 3's middle {RunbHex(read[0])}, player 1's {RunbHex(read[1])}");
            KitProbe.Window(third)?.Close();
            yield return Frames(5);
        }

        // The test kit has no press for a chip, so its button is found by the name the kit gives it.
        private static bool PressChip(string id)
        {
            var chip = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>().FirstOrDefault(b => b.isActiveAndEnabled && b.name == "Chip " + id);
            if (chip == null) return false;
            chip.onClick.Invoke();
            return true;
        }

        /// <summary>The Settings page: a free colour is listed as the player's own.</summary>
        private IEnumerator RunbList(ModPlayer p, string shot)
        {
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
            BuildMenu.Open(p);
            yield return Wait(1.5f);
            var window = KitProbe.Window(p);
            if (window == null) { Check($"{shot}: the Build menu opens", false); yield break; }
            yield return Wait(1f);
            bool pressed = PressChip(BuildMenu.SettingsChip);
            yield return Wait(1.5f);
            // The list is one page further, behind "Your changes (n)".
            var further = KitProbe.Rows(p).FirstOrDefault(r => r.Label.StartsWith("Your changes (", StringComparison.Ordinal));
            if (further != null) { KitProbe.Press(p, further.Label); yield return Wait(1f); }
            var rows = KitProbe.Rows(p);
            Check($"{shot}: the change list says 'Own colour'",
                rows.Any(r => new[] { r.Label, r.Value, r.Help, r.Badge }.Any(t => t != null && t.IndexOf("own colour", StringComparison.OrdinalIgnoreCase) >= 0)),
                $"pressed {pressed}; {string.Join(", ", rows.Take(12).Select(r => r.Label + " " + r.Value).ToArray())}");
            yield return Shot(shot);
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
        }

        // ------------------------------------------------------------------ 10. away and back, save and reload

        private IEnumerator RunbAway()
        {
            if (!RunbReady("away")) yield break;
            var at = new Outcome();
            yield return RunbEmpty();
            yield return GoHome(at);
            if (!at.Ok) { Check("runb away: home is reached", false, at.Detail); yield break; }
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
            bool couched = Couch() != null && Overlay.SetColour(Couch(), 1, RunbTeal);
            yield return RunaField(at);
            if (!at.Ok) yield break;
            BuildMode.NoAgain = true;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return RunbPut(RunbChair(), _field + new Vector3(-3f, 0f, 6f), got);
            var walls = new List<ModWorldObject>();
            yield return RunbBuild(p, "wall", _field + new Vector3(3f, 0f, 9f), walls);
            bool coloured = couched && got[0] != null && walls.Count == 1 && Overlay.SetColour(got[0], 1, RunbRed) && Overlay.SetColour(walls[0], 1, RunbBlue);
            yield return Wait(2f);
            var lines = RunaSnapshot();
            int free = lines.Values.Count(l => l.Contains("\"#"));
            Check("runb away: the couch, a chair and a wall are recorded in free colours", coloured && free >= 3, $"{free} of {lines.Count} records have one");
            if (!coloured) yield break;

            yield return RunbThere(lines, "after going away and back", false);
            CatUnchanged("away and back");
            yield return RunbThere(lines, "after a save and reload", true);
        }

        private IEnumerator RunbThere(Dictionary<string, string> lines, string when, bool reload)
        {
            var at = new Outcome();
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return GoHome(at);
            if (!at.Ok) { Check($"runb away: home {when}", false, at.Detail); yield break; }
            if (reload)
            {
                yield return CatReload();
                yield return GoHome(at);
            }
            yield return RunaWait(() => Couch() != null && Couch().IsReady && RunbColour(Couch()) == RunbTeal, 30f, "the couch in its colour");
            string couch = Couch() == null ? "gone" : RunbHex(Overlay.ShownColour(Couch(), 1));
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var shapes = lines.Keys.Where(id => lines[id].Contains("\"shape\"")).ToList();
            yield return RunaWait(() => NewOnes().Count > 0 && shapes.All(id => RunaBuilt().Has(id)), 40f, "the chair and the wall " + when);
            yield return Wait(2f);
            string chair = string.Join(" ", NewOnes().Where(o => !o.IsPlain).Select(o => RunbHex(Overlay.ShownColour(o, 1))).ToArray());
            string wall = string.Join(" ", shapes.Select(id => RunaBuilt().Get(id)).Select(o => o == null ? "gone" : RunbHex(Overlay.ShownColour(o, 1))).ToArray());
            var now = RunaSnapshot();
            Check($"runb away: the records are the same {when}", RunaSame(lines, now), RunaDiff(lines));
            Check($"runb away: couch, chair and wall show their colours {when}", couch == RunbTeal && chair == RunbRed && wall == RunbBlue,
                $"couch {couch}, chair {chair}, wall {wall}");
            var p = Player(0);
            yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 7f)));
            yield return Shot(reload ? "runb-world-reload" : "runb-world-away");
        }
    }
}
