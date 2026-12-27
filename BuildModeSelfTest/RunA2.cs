// Run A2: one launch per edition, Only = runa2, nothing else runs. The same safety as
// Run A (RunA.cs): a world of this run with its mark, the spawn gate, achievements blocked, saved values compared.
// Each section sets up what it needs itself; section 8 (undo) is in RunA2Undo.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.UI;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // A settings file in the new slot before any world loads, as an abandoned world would leave one.
        private const string RunaLeftover = "# planted by BuildModeSelfTest: an abandoned world's settings";
        private const string RunaSettingsFile = "cwan.moddingtoolkit.cfg";

        private void RunaPlantSettings()
        {
            var mods = Path.Combine(CatSlotDir(SaveSlot.Value, out _), "Mods");
            Directory.CreateDirectory(mods);
            File.WriteAllText(Path.Combine(mods, RunaSettingsFile), RunaLeftover + "\n");
        }

        private IEnumerator RunaTimed(int n, string name, IEnumerator e, float limit)
        {
            float t0 = Time.realtimeSinceStartup;
            yield return RunaSection(n, name, e, limit);
            Info($"[runa] section {n} '{name}' took {Time.realtimeSinceStartup - t0:F0} s, ends {DateTime.Now:HH:mm:ss}");
        }

        private IEnumerator RunA2()
        {
            if (!Auto.Value) { Info("[runa] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("runa2")) yield break;
            BuildMode.NoMenuAtStart = true;
            _runaPlaced.Clear();
            yield return RunaTimed(0, "start", RunaStart(false), 240f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("runa: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            using (var log = new LogCapture(true))
            {
                yield return RunaTimed(1, "first save", RunaFirstSave(), 90f);
                yield return RunaTimed(2, "unsafe", RunaUnsafe(), 240f);
                yield return RunaTimed(3, "temple vase", RunaVase(), 180f);
                yield return RunaTimed(4, "menu", RunaA2Menu(), 360f);
                yield return RunaTimed(5, "placing and colours", RunaA2Placing(), 420f);
                yield return RunaTimed(6, "World 5's file", RunaA2World5(), 300f);
                yield return RunaTimed(7, "away and back", RunaA2Away(), 300f);
                yield return RunaTimed(8, "undo", RunaA2Undo(), 780f);
                yield return RunaTimed(9, "icongrid and split screen", RunaSplit(), 420f);
                var aside = log.Lines.Where(l => l.Contains("setting it aside") || l.Contains("set aside as")).ToList();
                Check("runa: no file of the loaded world was set aside", aside.Count == 0, string.Join(" | ", aside.Take(3).ToArray()));
            }
            Info($"[runa] sections done {DateTime.Now:HH:mm:ss}: {(_catStop == null ? "no saved value changed" : "STOPPED: " + _catStop)}");
            Check("runa: no achievement was tried", _runaTried.Count == 0, string.Join(", ", _runaTried.ToArray()));
            Check("runa: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
        }

        // ------------------------------------------------------------------ 1. the new world's first change

        private IEnumerator RunaFirstSave()
        {
            if (!_runaArmed || _catStop != null) { Check("runa first save: spawning is allowed", false, _catStop ?? "not armed"); yield break; }
            var slot = CatSlotDir(SaveSlot.Value, out _);
            var kept = Directory.GetFiles(Path.Combine(slot, "Mods"), RunaSettingsFile + ".old-*");
            Check("runa first save: the abandoned world's settings file is kept",
                kept.Any(f => File.ReadAllText(f).Contains(RunaLeftover)), $"{kept.Length} set-aside file(s)");
            var info = Path.Combine(slot, "SlotInfo.sav");
            Check("runa first save: the game hasn't saved the new world before the first change", !File.Exists(info));

            var chair = RunaSafe("chair");
            var start = LocalPc().GetPlayerTransform().position + Vector3.forward * 2f + Vector3.up * 0.3f;
            using (var log = new LogCapture(true))
            {
                ModWorldObject o = null;
                Overlay.Take(chair.Key, start, Quaternion.identity, (r, got) => o = got);
                yield return RunaWait(() => o != null && o.IsReady, 22f, "a chair to take");
                if (o == null) { Check("runa first save: a chair to change the world with", false); yield break; }
                var answers = new List<ModRespawnResult>();
                o.Hold();
                float t0 = Time.realtimeSinceStartup;
                Overlay.Move(o, start, Quaternion.identity, answers.Add);
                yield return RunaWait(() => answers.Count == 1 && NewRecords().Count == 1, 10f, "the first record");
                var id = NewRecords().Select(c => c.Id).FirstOrDefault();
                _store.Flush();
                // Read the file again while the world may still be unsaved: it's this world's own.
                bool already = File.Exists(info);
                StoreDo("UnloadNow");
                StoreDo("LoadNow");
                Info($"[runa] first save: read again {(already ? "after" : "before")} SlotInfo.sav was there");
                yield return RunaWait(() => File.Exists(info), Mathf.Max(1f, 10f - (Time.realtimeSinceStartup - t0)), "SlotInfo.sav");
                float after = Time.realtimeSinceStartup - t0;
                RunaValue("first change to SlotInfo.sav s", File.Exists(info) ? after.ToString("F1") : "not there", "10");
                Check("runa first save: SlotInfo.sav is there within 10 s of the first change", File.Exists(info) && after <= 10.5f, $"{after:F1} s");
                Check("runa first save: the record is still there after reading the file again", id != null && RunaItem(id) != null, $"id {id}");
                Check("runa first save: the store asked the game to save", log.Lines.Any(l => l.Contains("asking the game to save it")));
                Check("runa first save: the loaded world's file isn't set aside", !log.Lines.Any(l => l.Contains("setting it aside")));
            }
            foreach (var c in NewRecords()) Overlay.Delete(c);
            yield return Wait(2f);
        }

        // ------------------------------------------------------------------ 4. the menu: size and speed

        /// <summary>A shown cell's width and the height of the view it's in; zero without one.</summary>
        private static Vector2 RunaCellAndView()
        {
            foreach (var t in UnityEngine.Object.FindObjectsOfType<RectTransform>())
            {
                if (!t.name.StartsWith("Kit grid cell:", StringComparison.Ordinal)) continue;
                var scroll = t.GetComponentInParent<ScrollRect>();
                if (scroll && scroll.viewport) return new Vector2(t.rect.width, scroll.viewport.rect.height);
            }
            return Vector2.zero;
        }

        // Cells are 10 apart with 8 above and below.
        private static int RunaWholeRows(Vector2 size) => size.x > 0f ? Mathf.FloorToInt((size.y - 16f + 10f + 3f) / (size.x + 10f)) : 0;

        private static void RunaOpenings(LogCapture log, ref int seen)
        {
            var lines = log.Lines.Where(l => l.Contains("icon cells made")).ToList();
            foreach (var line in lines.Skip(seen)) Info("[runa] " + line);
            seen = lines.Count;
        }

        private IEnumerator RunaA2Menu()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            int seen = 0;
            using (var log = new LogCapture(true))
            {
                BuildMode.NoMenuAtStart = false;
                ModMenu.Open(p);
                yield return Wait(0.8f);
                bool pressed = KitProbe.OpenEntry(p, "Build mode");
                yield return RunaWait(() => Flying(p) && RunaMenuOpen(p), 8f, "flying with the Build menu open");
                Check("runa menu: 'Build mode' in the Tab menu starts flying and opens the menu", pressed && Flying(p) && RunaMenuOpen(p),
                    $"pressed {pressed}, flying {Flying(p)}, window '{KitProbe.Window(p)?.Title}'");
                if (!RunaMenuOpen(p)) yield break;
                yield return Wait(2f);
                RunaOpenings(log, ref seen);

                foreach (var tab in new[] { "furniture", "house" })
                {
                    KitProbe.Window(p).TabId = tab;
                    yield return Wait(4f);
                    var size = RunaCellAndView();
                    Info($"[runa] tab {tab}: {KitProbe.List(p)?.Items ?? 0} cells of {size.x:F0}, view {size.y:F0}, {RunaWholeRows(size)} whole rows, {KitProbe.List(p)?.Columns ?? 0} columns");
                    if (tab == "furniture")
                        Check("runa menu: at least three whole rows show", RunaWholeRows(size) >= 3, $"cells of {size.x:F0}, view {size.y:F1}");
                    yield return Shot("runa-tab-" + tab);
                }
                yield return RunaSearch(p, "couch");
                int found = KitProbe.List(p)?.Items ?? 0;
                yield return Shot("runa-search-couch");
                yield return RunaSearch(p, "zzz");
                int none = KitProbe.List(p)?.Items ?? 0;
                Check("runa menu: 'couch' finds cells and 'zzz' none", found > 0 && none == 0, $"{found} and {none}");
                yield return RunaSearch(p, "");
                KitProbe.Window(p).Close();
                yield return Wait(1f);

                var watch = System.Diagnostics.Stopwatch.StartNew();
                BuildMenu.Open(p);
                yield return null;
                double ms = watch.Elapsed.TotalMilliseconds;
                yield return Wait(2f);
                RunaOpenings(log, ref seen);
                RunaValue("menu second opening ms", ms.ToString("F0"), "150");
                Check("runa menu: it opens in under 150 ms the second time", RunaMenuOpen(p) && ms < 150.0, $"{ms:F0} ms");
                KitProbe.Window(p)?.Close();

                var opened = log.Lines.Where(l => l.Contains("icon cells made")).ToList();
                var most = opened.Select(l => Regex.Match(l, @"most on one cell (\d+)")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();
                Check("runa menu: no cell is bound more than twice on opening", most.Count > 0 && most.All(n => n <= 2),
                    $"{opened.Count} opening line(s), most on one cell [{string.Join(", ", most.Select(n => n.ToString()).ToArray())}]");
            }
            BuildMode.NoMenuAtStart = true;
            yield return RunaFrameTimes();
        }

        private static bool RunaMenuOpen(ModPlayer p) => KitProbe.Window(p)?.Title == BuildMenu.Title;

        private static double _buildModeMs, _buildMenuMs;

        private static void RunaTickStart(out long __state) => __state = System.Diagnostics.Stopwatch.GetTimestamp();

        private static double RunaTickMs(long start) => (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        private static void RunaBuildModeTicked(long __state) => _buildModeMs += RunaTickMs(__state);

        private static void RunaBuildMenuTicked(long __state) => _buildMenuMs += RunaTickMs(__state);

        /// <summary>The median and the ends of the middle half.</summary>
        private static (float median, float low, float high) RunaSpread(List<float> values)
        {
            var x = values.OrderBy(v => v).ToList();
            int n = x.Count;
            return ((x[(n - 1) / 2] + x[n / 2]) / 2f, x[n / 4], x[n - 1 - n / 4]);
        }

        /// <summary>
        /// What the open menu costs a frame. The test PC's own frame time swings by more than the limit, so closed and open
        /// take turns in short windows, two of them closed: their difference says how much of the result is noise.
        /// </summary>
        private IEnumerator RunaFrameTimes()
        {
            const int Rounds = 12;
            var p = Player(0);
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var harmony = new Harmony("cwan.buildmodeselftest.tickcost");
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                BuildMode.CameraOf(p)?.Stop();
                KitProbe.Window(p)?.Close();
                var at = new Outcome();
                yield return OverField(_field, at);
                if (!at.Ok) yield break;
                // Down at plain ground, where pointing finds nothing and casts the most.
                yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 6f)));
                var coming = (ICollection<string>)typeof(Overlay).GetField("Coming", RunaStatic).GetValue(null);
                yield return RunaWait(() => coming.Count == 0, 30f, "nothing of ours on its way");
                yield return Wait(10f);

                harmony.Patch(typeof(BuildMode).GetMethod("Tick", RunaStatic), new HarmonyMethod(typeof(SelfTest), nameof(RunaTickStart)),
                    new HarmonyMethod(typeof(SelfTest), nameof(RunaBuildModeTicked)));
                harmony.Patch(typeof(BuildMenu).GetMethod("Tick", RunaStatic), new HarmonyMethod(typeof(SelfTest), nameof(RunaTickStart)),
                    new HarmonyMethod(typeof(SelfTest), nameof(RunaBuildMenuTicked)));

                // 0 and 1: closed, twice. 2: open. Every order twice.
                var orders = new[] { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
                var noise = new List<float>();
                var menu = new List<float>();
                // Per frame, closed and open: build mode's tick, the menu's, MapOverlay's.
                var costs = new[] { new[] { new List<float>(), new List<float>(), new List<float>() }, new[] { new List<float>(), new List<float>(), new List<float>() } };
                int unopened = 0;
                bool open = false;
                for (int round = 0; round < Rounds; round++)
                {
                    var medians = new float[3];
                    foreach (int state in orders[round % orders.Length])
                    {
                        bool wanted = state == 2;
                        if (wanted && !open) KitProbe.FlyPress(p, MenuKeys.Open);
                        else if (!wanted && open) KitProbe.Window(p)?.Close();
                        open = wanted;
                        var frames = new List<float>();
                        float t0 = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - t0 < 2f)
                        {
                            _buildModeMs = _buildMenuMs = 0.0;
                            yield return null;
                            if (Time.realtimeSinceStartup - t0 < 0.5f) continue;
                            frames.Add(Time.unscaledDeltaTime * 1000f);
                            var into = costs[wanted ? 1 : 0];
                            into[0].Add((float)_buildModeMs);
                            into[1].Add((float)_buildMenuMs);
                            into[2].Add((float)((double[])Cost("Last"))[0]);
                        }
                        if (RunaMenuOpen(p) != wanted) unopened++;
                        medians[state] = RunaMedian(frames);
                    }
                    noise.Add(medians[1] - medians[0]);
                    menu.Add(medians[2] - (medians[0] + medians[1]) / 2f);
                    Info($"[runa] frame round {round + 1}: closed {medians[0]:F1} and {medians[1]:F1} ms, open {medians[2]:F1} ms");
                }
                KitProbe.Window(p)?.Close();
                Check("runa menu: the menu was open in every open window and in no other", unopened == 0, $"{unopened} of {Rounds * 3} windows wrong");
                var still = RunaSpread(noise);
                var added = RunaSpread(menu);
                RunaValue("frame noise, closed against closed, ms", $"median {still.median:F2}, middle half {still.low:F2} to {still.high:F2}", "width 2");
                RunaValue("frame cost of the open menu ms", $"median {added.median:F2}, middle half {added.low:F2} to {added.high:F2}", "median 2");
                for (int i = 0; i < 2; i++)
                {
                    var text = new[] { "BuildMode.Tick", "BuildMenu.Tick", "MapOverlay's tick" }
                        .Select((n, j) => $"{n} {(costs[i][j].Count == 0 ? 0f : costs[i][j].Average()):F3} (max {(costs[i][j].Count == 0 ? 0f : costs[i][j].Max()):F2})");
                    Info($"[runa] by itself, menu {(i == 0 ? "closed" : "open")}, ms a frame: {string.Join(", ", text.ToArray())}");
                }
                if (still.high - still.low > 2f) Info($"[runa] the open menu's frame cost NOT MEASURABLE here: closed against closed spreads {still.high - still.low:F1} ms");
                else Check("runa menu: the open menu adds at most 2 ms to flying", added.median <= 2f, $"{added.median:F2} ms");
            }
            finally
            {
                harmony.UnpatchSelf();
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
            }
        }

        // ------------------------------------------------------------------ 5. placing, colours and sizes

        private static ShapeStream<ModWorldObject> RunaBuilt() =>
            (ShapeStream<ModWorldObject>)typeof(Overlay).GetField("Built", RunaStatic).GetValue(null);

        private HashSet<string> RunaIds()
        {
            _store.Flush();
            return new HashSet<string>(RunaRecords().Select(r => r.Id));
        }

        private IEnumerator RunaA2Placing()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            _runaPlaced.Clear();
            BuildMode.NoAgain = true;
            // One of each of ten groups.
            var chosen = RunaItems().Where(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 3f && ModWorldObjects.IsKnown(i.Key)).GroupBy(i => i.Group).Select(g => g.First()).Take(10).ToList();
            var bad = new List<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (var log = new LogCapture(true))
            {
                for (int i = 0; i < chosen.Count && watch.Elapsed.TotalSeconds < 150 && _catStop == null; i++)
                {
                    var before = RunaIds();
                    yield return RunaPick(p, chosen[i]);
                    if (BuildMode.HeldBy(p) == null) { bad.Add(chosen[i].Name + " didn't arrive"); continue; }
                    yield return PutNew(p, OnGround(_field + new Vector3((i % 5 - 2) * 3f, 0f, 4f + i / 5 * 3f)));
                    var added = RunaIds().FirstOrDefault(id => !before.Contains(id));
                    if (added == null) { bad.Add($"{chosen[i].Name} not put down ('{NotifyText(LocalPc(), "Upper center")}')"); yield return Tap(p, ModFlyButton.Back); }
                    else _runaPlaced[added] = chosen[i].Key;
                }
                var errors = log.Lines.Where(l => l.Contains("Exception")).ToList();
                foreach (var line in errors.Take(10)) Info("[runa] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                Check("runa placing: no exception from our code", !errors.Any(l => l.Contains("BuildModeMod.") || l.Contains("MapOverlay.")), $"{errors.Count} lines");
            }
            RunaClean("taken from the menu");
            Check("runa placing: 10 loose objects are picked and put down", _runaPlaced.Count == 10, $"{_runaPlaced.Count}: {string.Join("; ", bad.ToArray())}");
            yield return Look("runa", _field + new Vector3(0f, 12f, -4f), _field + new Vector3(0f, 0f, 7f), 1f);
            yield return Shot("runa-placed");
            _probeCamera?.Stop();
            _probeCamera = null;
            yield return OverField(_field, at);
            if (!at.Ok) yield break;

            // ---- a couch in two colours: one record, the same again, Another one ----
            BuildMode.NoAgain = false;
            var couch = RunaItems().First(i => i.Key == RundBenchSofa && Colours.Parts(i.Key) == 2 && ModWorldObjects.IsKnown(i.Key));
            yield return RunaPick(p, couch);
            var first = BuildMode.HeldBy(p);
            if (first == null) Check("runa again: a couch is carried", false);
            else
            {
                var before = RunaIds();
                bool set = Overlay.SetColour(first, 1, "red") & Overlay.SetColour(first, 2, "blue");
                yield return PutNew(p, OnGround(_field + new Vector3(-10f, 0f, 2f)));
                yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject n && n != first, 22f, "the same again");
                var added = RunaIds().Where(id => !before.Contains(id)).Select(RunaItem).ToList();
                var rec = added.FirstOrDefault();
                Check("runa again: the couch in two colours makes exactly one record, with a place and both colours",
                    added.Count == 1 && rec.Pos != null && rec.Colour == "red" && rec.Colour2 == "blue",
                    $"{added.Count} new: {string.Join(" ", added.Select(r => r.Line.Trim()).ToArray())}");
                var again = BuildMode.HeldBy(p);
                var look = again != null ? Overlay.LookOf(again) : null;
                Check("runa again: after a put-down the same comes again in the same colours",
                    set && again != null && again.Origin.PrefabId == couch.Key && look?.Colour == "red" && look?.Colour2 == "blue",
                    $"set {set}, held {Named(again)}, colours {look?.Colour}/{look?.Colour2}");
                yield return Wait(1f);
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                Check("runa again: B stops it", BuildMode.HeldBy(p) == null && Flying(p), Named(BuildMode.HeldBy(p)));
                yield return Shot("runa-red-couch");
                yield return RunaAnother(p, first, couch.Key, "red", "blue", "a couch in two colours", "runa-red-couch-another");
            }

            // ---- "Another one" on a red wall ----
            BuildMode.NoAgain = true;
            var under = new List<ModWorldObject>();
            var by = _field + new Vector3(12f, 0f, 4f);
            yield return RunFloor(p, by, under);
            BuildMode.TakeShape(p, "wall");
            yield return Wait(0.5f);
            var wall = BuildMode.HeldBy(p);
            if (wall == null)
            {
                Check("runa another: a wall is carried", false);
                yield return RunFloorAway(under);
            }
            else
            {
                bool red = Overlay.SetColour(wall, 1, "red");
                yield return PutNew(p, RunEdge(under, by));
                yield return RunFloorAway(under);
                if (!red || BuildMode.HeldBy(p) != null) Check("runa another: a red wall is put down", false, $"red {red}, held {Named(BuildMode.HeldBy(p))}");
                else
                {
                    yield return Shot("runa-red-wall");
                    yield return RunaAnother(p, wall, Overlay.CopyKey(wall), "red", null, "a red wall");
                }
            }
            CatUnchanged("the wall");

            // ---- and on the floor of a house ----
            var had = RunaIds();
            BuildMode.TakeShape(p, "kit.house");
            yield return Wait(0.5f);
            if (BuildMode.HeldBy(p) == null) { Check("runa another: a house is carried", false); yield break; }
            yield return PutNew(p, OnGround(_field + new Vector3(16f, 0f, 16f)));
            var parts = RunaIds().Where(id => !had.Contains(id)).Select(RunaItem).Where(r => r.Kind == MapItem.Shape).ToList();
            var floorRecord = parts.FirstOrDefault(r => r.Key == "floor");
            var floor = floorRecord == null ? null : RunaBuilt().Get(floorRecord.Id);
            if (floor == null) { Check("runa another: a house with a floor is put down", false, $"{parts.Count} parts, held {Named(BuildMode.HeldBy(p))}"); yield break; }
            foreach (var part in parts.Where(r => r.Id != floorRecord.Id))
            {
                var o = RunaBuilt().Get(part.Id);
                if (o != null) Overlay.Delete(o);
            }
            yield return Wait(1f);
            bool painted = Overlay.SetColour(floor, 1, "red");
            yield return FlyTo(p, Box(floor.GameObject).center + new Vector3(0f, 6f, -8f));
            if (!painted) Check("runa another: the house's floor is coloured", false);
            else
            {
                yield return LookAt(p, Box(floor.GameObject).center);
                yield return Wait(0.5f);
                yield return Shot("runa-house-floor");
                yield return RunaAnother(p, floor, "floor", "red", null, "a house's floor");
            }
            CatUnchanged("placing");
        }

        // ------------------------------------------------------------------ 6. World 5's map file, with its shapes

        private IEnumerator RunaA2World5()
        {
            string text;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuildModeSelfTest.world5.wobblymap"))
            {
                if (stream == null) { Check("runa world 5: the file is in this build", false); yield break; }
                text = new StreamReader(stream).ReadToEnd();
            }
            var theirs = MapFile.Parse(text).Items.ToList();
            var shapes = theirs.Where(r => r.Kind == MapItem.Shape).ToList();
            var others = new HashSet<string>(theirs.Where(r => r.Kind != MapItem.Shape).Select(r => r.Id));
            var items = text.Substring(text.IndexOf('[') + 1, text.LastIndexOf(']') - text.IndexOf('[') - 1).Trim();
            var at = new Outcome();
            yield return GoHome(at);
            yield return RunaWait(() => NewOnes().Count == 0, 40f, "no piece of ours left in the world");
            int before = Overlay.ShapeCount;
            Check("runa world 5: its records are written", UseFile(WithRecords(CleanText(), new StringBuilder(items))));
            Func<List<OverlayChange>> list = () => Overlay.Changes.Where(c => others.Contains(c.Id)).ToList();
            // Its own furniture is two squares away, and waits for the game to bring it in.
            var settled = new Outcome();
            yield return RunaWait(() => list().Count == others.Count && list().All(c => c.Status != OverlayStatus.Waiting), 40f,
                "none of World 5's objects waiting", settled);
            RunaValue("world 5 objects no longer waiting after s", settled.Seconds.ToString("F1"), "40");
            var listed = list();
            Info($"[runa] world 5: {string.Join(", ", listed.Select(c => $"{c.Name} {c.Status}").ToArray())}");
            Check("runa world 5: its objects are listed, none unknown", listed.Count == others.Count && others.Count > 0
                && listed.All(c => c.Status != OverlayStatus.NotFound && c.Status != OverlayStatus.Failed && c.Status != OverlayStatus.Waiting), $"{listed.Count} of {others.Count}");
            Check("runa world 5: its shapes are counted", shapes.Count > 0 && Overlay.ShapeCount - before == shapes.Count, $"{Overlay.ShapeCount - before} more, {shapes.Count} in the file");
            if (shapes.Count == 0) yield break;
            var first = shapes[0].Pos;
            var house = new Vector3(shapes.Average(r => r.Pos[0]), first[1], shapes.Average(r => r.Pos[2]));
            var reached = new Outcome();
            yield return Travel(house.x, house.z - 14f, () => Ground(house.x, house.z - 14f), reached);
            if (!reached.Ok) { Check("runa world 5: the house is reached", false, reached.Detail); yield break; }
            var built = RunaBuilt();
            yield return RunaWait(() => shapes.All(r => built.Has(r.Id)), 40f, "all of the shapes to be built");
            Check("runa world 5: all of its shapes are built next to the builder", shapes.All(r => built.Has(r.Id)),
                $"{shapes.Count(r => built.Has(r.Id))} of {shapes.Count}");
            RunaClean("brought in from World 5's file");
            yield return Look("runa", house + new Vector3(0f, 14f, -20f), house, 2f);
            yield return Shot("runa-world5");
            _probeCamera?.Stop();
            _probeCamera = null;

            // ---- the player's new pieces, by id and place ----
            var placed = (Dictionary<string, ModWorldObject>)typeof(Overlay).GetField("Placed", RunaStatic).GetValue(null);
            var props = theirs.Where(r => r.Kind == MapItem.Prop).ToList();
            Func<string, bool> applied = id => Overlay.Changes.Any(c => c.Id == id && c.Status == OverlayStatus.Applied);
            yield return RunaWait(() => props.All(r => applied(r.Id)), 40f, "World 5's new pieces to be there");
            var wrong = new List<string>();
            foreach (var r in props)
            {
                var o = placed.TryGetValue(r.Id, out var found) && found.IsValid ? found : null;
                float off = o == null ? -1f : Vector3.Distance(o.GameObject.transform.position, RunaPoint(r.Pos));
                if (!applied(r.Id) || o == null || off > 0.3f) wrong.Add($"{r.Name}: applied {applied(r.Id)}, {(o == null ? "not there" : off.ToString("F3") + " m off")}");
            }
            Check("runa world 5: its five new pieces are there, each in its place", props.Count == 5 && wrong.Count == 0, $"{props.Count} listed; {string.Join("; ", wrong.ToArray())}");

            // ---- the game's own, which the player changed ----
            var own = theirs.Where(r => r.Kind == MapItem.WorldProp).ToList();
            if (own.Count == 0) { Check("runa world 5: it has changes to the game's own objects", false); yield break; }
            var middle = new Vector3(own.Average(r => r.At[0]), own.Average(r => r.At[1]), own.Average(r => r.At[2]));
            yield return Travel(middle.x, middle.z - 14f, () => Ground(middle.x, middle.z - 14f), reached);
            if (!reached.Ok) { Check("runa world 5: its own furniture is reached", false, reached.Detail); yield break; }
            var stood = LocalPc().GetPlayerTransform().position;
            var far = own.Where(r => Vector3.Distance(RunaPoint(r.At), stood) > 60f).Select(r => r.Name).ToArray();
            Check("runa world 5: the builder is within 60 m of the six", own.Count == 6 && far.Length == 0, $"{own.Count} listed; far: {string.Join(", ", far)}");
            Func<MapItem, ModWorldObject> game = r => Find(r.Key, RunaPoint(r.At));
            Func<MapItem, string> not = r =>
            {
                if (!applied(r.Id)) return $"{r.Name}: not applied";
                var o = game(r);
                if (r.Deleted == true) return o == null ? null : $"{r.Name}: still there";
                if (o == null) return $"{r.Name}: not found";
                if (r.Pos != null && Vector3.Distance(o.GameObject.transform.position, RunaPoint(r.Pos)) > 0.05f)
                    return $"{r.Name}: {Vector3.Distance(o.GameObject.transform.position, RunaPoint(r.Pos)):F3} m off its place";
                if (r.Colour != null && (o.GameObject.GetComponent<MeshRenderer>() == null || !Is(o, r.Colour, r.Colour2 ?? "")))
                    return $"{r.Name}: colour {Overlay.LookOf(o).Colour ?? "-"} isn't painted as {r.Colour}";
                return null;
            };
            yield return RunaWait(() => own.All(r => not(r) == null), 30f, "World 5's changes to the game's own objects");
            Func<MapItem, bool> gone = r => r.Deleted == true;
            string[] said = own.Where(gone).Select(not).Where(t => t != null).ToArray();
            Check("runa world 5: the three deleted ones aren't there", own.Count(gone) == 3 && said.Length == 0, string.Join("; ", said));
            said = own.Where(r => r.Pos != null).Select(not).Where(t => t != null).ToArray();
            Check("runa world 5: Trash Can and Jelly Sofa are where they were put", own.Count(r => r.Pos != null) == 2 && said.Length == 0, string.Join("; ", said));
            said = own.Where(r => !gone(r) && r.Pos == null && r.Colour != null).Select(not).Where(t => t != null).ToArray();
            Check("runa world 5: Big Clock has its colour", own.Any(r => r.Name == "Big Clock" && r.Colour != null) && said.Length == 0, string.Join("; ", said));
            foreach (var r in own)
            {
                var spot = RunaPoint(r.Pos ?? r.At);
                yield return Look("runa", spot + new Vector3(0f, 3f, -4f), spot, 1f);
                yield return Shot("runa-world5-" + r.Name.ToLowerInvariant().Replace(' ', '-'));
            }
            _probeCamera?.Stop();
            _probeCamera = null;
        }

        private static Vector3 RunaPoint(float[] at) => new Vector3(at[0], at[1], at[2]);

        // ------------------------------------------------------------------ 7. away and back, save and reload

        private Dictionary<string, string> RunaSnapshot()
        {
            _store.Flush();
            return RunaRecords().ToDictionary(r => r.Id, r => r.Line.Trim().TrimEnd(','));
        }

        private IEnumerator RunaStill(Dictionary<string, string> lines, string when)
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            Func<int> missing = () => _runaPlaced.Values.GroupBy(k => k).Sum(g => Math.Max(0, g.Count() - NewOnes().Count(o => o.Origin.PrefabId == g.Key)));
            yield return RunaWait(() => missing() == 0, 45f, "the placed ones " + when);
            var now = RunaSnapshot();
            var lost = lines.Keys.Where(id => !now.ContainsKey(id)).ToList();
            var changed = lines.Where(l => now.TryGetValue(l.Key, out var line) && line != l.Value).ToList();
            foreach (var l in changed.Take(3)) Info($"[runa] changed {when}: was {l.Value} is {now[l.Key]}");
            Check($"runa away: the {lines.Count} records are the same {when}, and the placed ones are there",
                lines.Count > 0 && lost.Count == 0 && changed.Count == 0 && now.Count == lines.Count && missing() == 0,
                $"{lost.Count} lost, {changed.Count} changed, {now.Count - lines.Count + lost.Count} added, {missing()} objects missing");
        }

        private IEnumerator RunaA2Away()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            if (_runaPlaced.Count == 0)   // section 5 placed none: two of its own
            {
                var chair = RunaSafe("chair");
                var records = new StringBuilder();
                for (int i = 0; i < 2; i++)
                {
                    if (i > 0) records.Append(',');
                    records.Append(RunaLine("st-away-" + i, chair.Key, chair.Name, OnGround(_field + new Vector3(i * 2f, 0f, 6f)) + Vector3.up * 0.1f));
                    _runaPlaced["st-away-" + i] = chair.Key;
                }
                UseFile(WithRecords(CleanText(), records));
                yield return RunaWait(() => NewOf(chair.Key) != null, 30f, "two chairs of its own");
            }
            var lines = RunaSnapshot();
            yield return GoHome(at);   // more than 1,000 m from the field
            if (!at.Ok) { Check("runa away: the couch house is reached", false, at.Detail); yield break; }
            yield return RunaWait(() => _runaPlaced.Values.All(k => NewOf(k) == null), 40f, "the field to unload");
            yield return RunaStill(lines, "after going away and back");
            CatUnchanged("away and back");
            yield return CatReload();
            yield return RunaStill(lines, "after a save and reload");
        }
    }
}
