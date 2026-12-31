// Run D, the new Build window: pictures made ahead, what a refresh of the window costs, the window
// at 1920 x 1080 and 1280 x 720 and split, the paths by keyboard and pad, things that left the menu, and the turned pictures.
// Pictures are rund-window-*, to be judged by eye; what a number can say is checked here.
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
        private const int RundWindowNumber = 15;
        private const string WinSewer = "64aa836dd2c548d4f920d0ca7958833f", WinCube = "317e1992e41701f4e970358a2152bca2";

        private (int w, int h, FullScreenMode mode) _winScreen;
        private bool _winScreenKept;

        private SplitscreenMode? _winSplit;   // the player's own, while the test has changed it

        /// <summary>The screen split as this setting does it: the game's options in memory and its cameras. The options aren't saved.</summary>
        private bool WinSplitMode(SplitscreenMode mode)
        {
            var data = SaveGameManager.InstanceRaw ? SaveGameManager.InstanceRaw.GetOptionsData() : null;
            var apply = AccessTools.Method(typeof(GameplayCameraManager), "UpdateCamerasViewRect");
            if (data == null || apply == null) return false;
            if (_winSplit == null) _winSplit = data.splitScreenMode;
            data.splitScreenMode = mode;
            apply.Invoke(UnitySingleton<GameplayCameraManager>.Instance, null);
            return true;
        }

        private void WinSplitBack()
        {
            if (_winSplit == null) return;
            WinSplitMode(_winSplit.Value);
            _winSplit = null;
        }

        private IEnumerator WinLayoutIs(SplitscreenMode mode)
        {
            if (!WinSplitMode(mode)) Check("rund window: the split screen's layout can be set", false, $"{mode}; {ViewportRects()}");
            yield return Wait(1f);
        }

        /// <summary>Also called after the section, so that a section that failed or was cut off leaves no other resolution or split.</summary>
        private IEnumerator RundWindowRestore()
        {
            WinSplitBack();
            if (!_winScreenKept) yield break;
            _winScreenKept = false;
            Screen.SetResolution(_winScreen.w, _winScreen.h, _winScreen.mode);
            yield return Wait(3f);
            Check("rund window: the resolution is back", Screen.width == _winScreen.w && Screen.height == _winScreen.h,
                $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}, was {_winScreen.w}x{_winScreen.h} {_winScreen.mode}");
        }

        private IEnumerator RundWindowSection()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) { Check("rund window: open ground to stand on", false, at.Detail); yield break; }
            _winScreen = (Screen.width, Screen.height, Screen.fullScreenMode);
            _winScreenKept = true;
            Info($"[rund] window: screen {Screen.width}x{Screen.height} {Screen.fullScreenMode}; toolkit and mods as launched");
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            // The first builds of the run (the start opened the window) are in this.
            Info($"[rund] window cost: since the plugin loaded, last {BuildMenu.Cost.Last:F2} ms, worst {BuildMenu.Cost.Worst:F2} ms");
            try
            {
                using (var log = new LogCapture(true))
                {
                    yield return Guard("rund window: pictures made ahead", WinAhead(), 120f);
                    yield return Guard("rund window: what a refresh costs", WinCosts(), 120f);
                    yield return Guard("rund window: busy, and Make them all now", WinMakeAll(), 180f);
                    yield return Guard("rund window: 1920 x 1080", WinViews(1920, 1080), 180f);
                    yield return Guard("rund window: 1280 x 720", WinViews(1280, 720), 180f);
                    yield return Guard("rund window: two, three and four players", WinSplit(), 480f);
                    yield return Guard("rund window: the paths by keyboard and pad", WinPaths(), 150f);
                    var slow = log.Lines.Where(l => l.Contains("ms to build") && l.Contains("'" + BuildMenu.Title + "'")).ToList();
                    foreach (var line in slow.Take(5)) Info("[rund] window: " + line);
                    Check("rund window: the toolkit never names the Build page as slow to build", slow.Count == 0, $"{slow.Count} lines");
                    foreach (var line in log.Lines.Where(l => l.Contains("an ExtraWide window's rows are in") || l.Contains("no picture (yet) for")).Distinct().Take(8))
                        Info("[rund] window: " + line);
                }
                yield return Guard("rund window: the turned pictures", WinTurned(), 150f);
                // Last: it reloads the world.
                yield return Guard("rund window: things that left the menu", WinRetired(), 300f);
            }
            finally
            {
                Icons.MakeAll = false;
                WinSplitBack();
                if (_winScreenKept) Screen.SetResolution(_winScreen.w, _winScreen.h, _winScreen.mode);
            }
            _rundDone = true;
        }

        // ------------------------------------------------------------------ helpers

        private static float WinAt(List<float> sorted, float share) => sorted.Count == 0 ? 0f : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];

        private static string WinSpread(List<float> ms)
        {
            var s = ms.OrderBy(x => x).ToList();
            return $"median {WinAt(s, 0.5f):F2}, p95 {WinAt(s, 0.95f):F2}, max {(s.Count == 0 ? 0f : s[s.Count - 1]):F2} ms of {s.Count}";
        }

        private static GameObject WinSelected(ModPlayer p) =>
            AccessTools.Method(typeof(ModUI).Assembly.GetType("ModdingToolkit.KitWindowProbe"), "Selected")?.Invoke(null, new object[] { p }) as GameObject;

        private static Rect WinOnScreen(RectTransform rt) =>
            (Rect)AccessTools.Method(typeof(ModUI).Assembly.GetType("ModdingToolkit.KitHost"), "OnScreen").Invoke(null, new object[] { rt });

        private static Rect WinFrame(ModPlayer p)
        {
            var f = (KitProbe.Frame(p) ?? "0 0 0 0").Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return new Rect(f[0], f[1], f[2], f[3]);
        }

        // The window's buttons with this start of a name, this player's: their middle is in the window's frame.
        private static List<(string name, Rect at)> WinButtons(ModPlayer p, string start)
        {
            var frame = WinFrame(p);
            var found = new List<(string, Rect)>();
            foreach (var b in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>())
            {
                if (!b.isActiveAndEnabled || !b.name.StartsWith(start, StringComparison.Ordinal)) continue;
                var at = WinOnScreen(ModInteropRect(b.transform));
                if (frame.Contains(at.center)) found.Add((b.name, at));
            }
            return found;
        }

        private static RectTransform ModInteropRect(Transform t) => t.GetComponent<RectTransform>();

        // A chip of this player's window, pressed by its name.
        private IEnumerator WinChip(ModPlayer p, string id)
        {
            var frame = WinFrame(p);
            var chip = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>().FirstOrDefault(b => b.isActiveAndEnabled && b.name == "Chip " + id
                && frame.Contains(WinOnScreen(ModInteropRect(b.transform)).center));
            if (chip == null) Check($"rund window: the chip '{id}' is there", false, string.Join(", ", WinButtons(p, "Chip ").Select(x => x.name).Take(30).ToArray()));
            else chip.onClick.Invoke();
            yield return Frames(5);
        }

        private IEnumerator WinPlayers(int count, List<ModPlayer> got)
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) { got.Clear(); yield break; }
            yield return RunbPlayers(count, _field, got);
        }

        private IEnumerator WinOpen(ModPlayer p, string tab)
        {
            if (KitProbe.Window(p)?.Title != BuildMenu.Title) BuildMenu.Open(p);
            yield return RunaWait(() => KitProbe.Window(p)?.Title == BuildMenu.Title, 5f, "the Build window");
            var w = KitProbe.Window(p);
            if (w == null) { Check("rund window: the Build window opens", false, tab); yield break; }
            // Out of the funnel and Settings.
            for (int i = 0; i < 3 && KitProbe.Depth(p) > 1; i++) { KitProbe.Back(p); yield return Frames(3); }
            if (tab != null) w.TabId = tab;
            yield return Frames(5);
        }

        private IEnumerator WinStop()
        {
            foreach (var p in Net.LocalPlayers.ToList())
            {
                KitProbe.Window(p)?.Close();
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                BuildMode.CameraOf(p)?.Stop();
            }
            yield return Wait(1f);
        }

        // Whether a picture's prefab is loading now: the pictures keep it to themselves.
        private static bool WinLoading()
        {
            var job = AccessTools.Field(typeof(Icons), "_job").GetValue(null);
            return job != null && AccessTools.Field(job.GetType(), "Loading").GetValue(job) != null;
        }

        // Every frame's time, and besides them those a load was under way in (a frame's time is read at the next one).
        private static IEnumerator WinFrames(float seconds, List<float> all, List<float> loads)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                bool before = WinLoading();
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                all.Add(ms);
                if (before || WinLoading()) loads.Add(ms);
            }
        }

        // Stutter is judged by all frames: over twice the median of all of them is a hitch, during a load or not.
        private static string WinStutter(List<float> all, List<float> loads)
        {
            float twice = 2f * WinAt(all.OrderBy(x => x).ToList(), 0.5f);
            return $"all frames {WinSpread(all)}, {all.Count(x => x > twice)} over {twice:F0} ms; during loads {WinSpread(loads)}, {loads.Count(x => x > twice)} over {twice:F0} ms";
        }

        // ------------------------------------------------------------------ 1. pictures made ahead

        private IEnumerator WinAhead()
        {
            yield return WinStop();
            yield return Wait(11f);   // nothing is made in the first 10 s after a load, nor 5 s after the last one acted
            bool known = Icons.Progress(out int have0, out int total);
            int missing = total - have0;
            int made0 = Icons.Stats.Made;
            Icons.Stats.LongestStepMs = 0f;
            Icons.Stats.LongestFrameMs = 0f;
            var frames = new List<float>();
            var loads = new List<float>();
            yield return WinFrames(60f, frames, loads);
            Icons.Progress(out int have1, out _);
            Info($"[rund] window ahead: {Icons.Stats.Made - made0} made in 60 s ({have0} to {have1} of {total}), longest step {Icons.Stats.LongestStepMs:F1} ms, "
                + $"longest frame with a step {Icons.Stats.LongestFrameMs:F1} ms, usual {Icons.UsualMs:F1} ms");
            Info($"[rund] window ahead: {WinStutter(frames, loads)}");
            // With every picture there already, none is to be made.
            Check("rund window: pictures are made ahead with no window open", known && (missing <= 0 || Icons.Stats.Made > made0),
                $"{missing} missing at the start, {Icons.Stats.Made - made0} made, {have1} of {total}");

            var players = new List<ModPlayer>();
            yield return WinPlayers(1, players);
            if (players.Count < 1) { Check("rund window: a flying player for the hand", false); yield break; }
            var p = players[0];
            BuildMode.TakeShape(p, "wall");
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 10f, "a wall in hand");
            if (BuildMode.HeldBy(p) == null) { Check("rund window: something is in the hand", false); yield break; }
            yield return Wait(1f);
            int held = Icons.Stats.Made;
            var carrying = new List<float>();
            yield return RunaFrames(10f, carrying);
            Check("rund window: nothing is made while something is in the hand", Icons.Stats.Made == held, $"{Icons.Stats.Made - held} made in 10 s");
            Info($"[rund] window ahead: with a wall in hand, frames {WinSpread(carrying)}");
            yield return WinStop();
        }

        // ------------------------------------------------------------------ 2. refresh times

        private IEnumerator WinCostOf(ModPlayer p, string what, Action show)
        {
            BuildMenu.ResetCost();
            show();
            yield return Frames(5);
            float first = (float)BuildMenu.Cost.Worst;
            var ms = new List<float>();
            for (int i = 0; i < 30; i++)
            {
                BuildMenu.ResetCost();
                BuildMenu.Refresh(p);
                yield return Frames(3);
                if (BuildMenu.Cost.Last > 0) ms.Add((float)BuildMenu.Cost.Last);
            }
            Info($"[rund] window cost: {what}: first build of the view {first:F2} ms; refreshes {WinSpread(ms)}");
            Check($"rund window: {what} builds in under 2 ms, first build included", ms.Count >= 25 && first > 0f && first < 2f && ms.All(x => x < 2f),
                $"first {first:F2}, {ms.Count} refreshes, {WinSpread(ms)}");
        }

        private IEnumerator WinCosts()
        {
            var players = new List<ModPlayer>();
            yield return WinPlayers(1, players);
            if (players.Count < 1) yield break;
            var p = players[0];
            yield return WinOpen(p, "house");
            if (KitProbe.Window(p) == null) yield break;
            yield return WinCostOf(p, "All", () => KitProbe.Window(p).TabId = "all");
            yield return WinCostOf(p, "Furniture", () => KitProbe.Window(p).TabId = "furniture");
            yield return WinChip(p, BuildMenu.FilterChip);
            yield return WinChip(p, "tag:Jungle");
            yield return WinChip(p, "tag:bouncy");
            yield return WinCostOf(p, "Jungle and bouncy", () => { foreach (var b in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>()) if (b.name == "Chip show") { b.onClick.Invoke(); break; } });
            yield return WinChip(p, "clear");
            yield return WinStop();
        }

        // ------------------------------------------------------------------ 3. busy, Make them all now

        private IEnumerator WinMakeAll()
        {
            var players = new List<ModPlayer>();
            yield return WinPlayers(1, players);
            if (players.Count < 1) yield break;
            var p = players[0];
            yield return Wait(6f);
            Info($"[rund] window busy: after 6 s of nothing {BuildMode.AnyoneBusy()}");
            yield return WinOpen(p, "furniture");
            var closed = new List<float>();
            yield return RunaFrames(5f, closed);
            foreach (var key in new[] { KeyCode.DownArrow, KeyCode.RightArrow, KeyCode.E, KeyCode.Q })
            {
                KitProbe.FeedKeys("", key);
                yield return Frames(3);
            }
            KitProbe.FeedPad(p, "RB");
            yield return Frames(3);
            KitProbe.FeedPad(p, "LB");
            yield return Frames(3);
            Info($"[rund] window busy: right after keys and bumpers in the window {BuildMode.AnyoneBusy()} (false: presses in the menu don't count); "
                + $"frames with the window open {WinSpread(closed)}");
            yield return WinChip(p, BuildMenu.SettingsChip);
            yield return Wait(1f);
            Icons.Progress(out int have0, out int total);
            bool pressed = KitProbe.Press(p, MenuWords.MakeAllLabel);
            yield return Wait(8f);
            Icons.Progress(out int have1, out _);
            Check("rund window: Make them all now starts, the window's presses don't count as busy", have0 == total || (pressed && Icons.MakeAll && have1 > have0),
                $"pressed {pressed}, {have0} to {have1} of {total} in 8 s");
            yield return Shot("rund-window-settings-making");
            bool stopped = KitProbe.Press(p, MenuWords.StopLabel);
            yield return Wait(3f);
            Icons.Progress(out int still, out _);
            yield return Wait(5f);
            Icons.Progress(out int after, out _);
            // Ahead work goes on only with no window open, and this one is open.
            Check("rund window: Stop stops it", have0 == total || (stopped && !Icons.MakeAll && after - still <= 1), $"pressed {stopped}, {still} then {after}");
            KitProbe.Press(p, MenuWords.MakeAllLabel);
            float t0 = Time.realtimeSinceStartup;
            int from = after, now = after;
            Icons.Stats.LongestStepMs = 0f;
            Icons.Stats.LongestFrameMs = 0f;
            var frames = new List<float>();
            var loads = new List<float>();
            while (now < total && Time.realtimeSinceStartup - t0 < 120f)
            {
                yield return WinFrames(5f, frames, loads);
                Icons.Progress(out now, out _);
            }
            float took = Time.realtimeSinceStartup - t0;
            Info($"[rund] window make all: {now - from} more in {took:F0} s, {now} of {total}{(now < total ? ", not finished in 120 s" : "")}; longest step "
                + $"{Icons.Stats.LongestStepMs:F1} ms, longest frame with a step {Icons.Stats.LongestFrameMs:F1} ms, usual {Icons.UsualMs:F1} ms");
            Info($"[rund] window make all: {WinStutter(frames, loads)}");
            foreach (var name in Icons.Stats.Failed.Take(20)) Info("[rund] window: picture failed: " + name);
            yield return Shot("rund-window-settings");
            Icons.MakeAll = false;
            yield return WinStop();
        }

        // ------------------------------------------------------------------ 4. one player, the views and pictures

        private IEnumerator WinResolution(int w, int h)
        {
            Screen.SetResolution(w, h, _winScreen.mode);
            yield return Wait(4f);
            Check($"rund window: the screen is {w} x {h}", Screen.width == w && Screen.height == h, $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}");
        }

        private IEnumerator WinPicture(ModPlayer p, string name)
        {
            yield return Wait(3f);   // the drawn cells' pictures
            yield return Shot("rund-window-" + name);
        }

        // What a number can say about the layout; the pictures say the rest. The sizes are the expected ones for each view, and the
        // window's own frame says which view it is in.
        private void WinLayout(ModPlayer p, string what, int lines)
        {
            bool large = Screen.height >= 1000;
            var frame = WinFrame(p);
            bool wide = frame.width >= 0.6f * Screen.width, high = frame.height >= 0.6f * Screen.height, low = wide && !high;
            string kind = wide ? (high ? "whole" : "low") : high ? "tall half" : "quarter";
            float wantCell = wide ? (high ? (large ? 200f : 133f) : large ? 139f : 93f) : high ? (large ? 190f : 127f) : large ? 120f : 80f;
            float wantTab = wide ? (high ? (large ? 61f : 41f) : large ? 45f : 30f) : large ? 40f : 30f;
            float wantRows = low ? 1.95f : !wide && !high ? 2.3f : 2.5f;
            int wantColumns = low ? 12 : !wide && high ? 4 : 6;
            var objects = KitProbe.Rows(p).Where(r => r.Kind == "cell" && r.Object is GameObject).Select(r => (GameObject)r.Object).ToList();
            var cells = objects.Select(o => WinOnScreen(ModInteropRect(o.transform))).ToList();
            var chips = WinButtons(p, "Chip ");
            var tabs = WinButtons(p, "Tab ");
            var list = KitProbe.List(p);
            float cell = cells.Count == 0 ? 0f : cells.Max(c => c.width), tab = tabs.Count == 0 ? 0f : tabs.Max(t => t.at.width);
            var scroll = objects.Count == 0 ? null : objects[0].GetComponentInParent<UnityEngine.UI.ScrollRect>();
            float view = scroll == null ? 0f : WinOnScreen(scroll.viewport != null ? scroll.viewport : ModInteropRect(scroll.transform)).height;
            // From one row's top to the next's; one row only: the cell itself.
            var tops = cells.Select(c => Mathf.Round(c.yMax)).Distinct().OrderByDescending(y => y).ToList();
            float pitch = tops.Count > 1 ? tops[0] - tops[1] : cell;
            float rows = pitch > 0f ? view / pitch : 0f;
            Info($"[rund] window layout: {what}: {kind} view; frame {frame.width:F0}x{frame.height:F0} at {frame.x:F0},{frame.y:F0}; cells {cell:F0} px, {rows:F2} rows in view, "
                + $"{list?.ToString() ?? "no grid"}; tabs {tab:F0} px, {tabs.Count} of them; {chips.Count} chips; band {KitProbe.BandHeight(p):F0}, hud inset {KitProbe.HudInset(p)}");
            if (list != null)
            {
                Check($"rund window: {what}: no more cells drawn than lines in view ask for", list.Drawn <= (lines + 5) * Math.Max(6, list.Columns), list.ToString());
                Check($"rund window: {what}: {wantColumns} cells across", list.Columns == wantColumns, list.ToString());
            }
            if (cells.Count > 0)
            {
                Check($"rund window: {what}: cells are about {wantCell:F0} px", Math.Abs(cell - wantCell) <= 4f, $"{cell:F0}");
                Check($"rund window: {what}: at least {wantRows:0.##} rows of pictures in view", rows >= wantRows, $"{rows:F2}: {view:F0} px of view, a row is {pitch:F0}");
            }
            Check($"rund window: {what}: tabs are about {wantTab:F0} px", tab > 0f && Math.Abs(tab - wantTab) <= 3f, $"{tab:F0}");
            if (low)
            {
                var name = WinNameText(p);
                var at = name == null ? default(Rect) : WinOnScreen(name.rectTransform);
                float last = tabs.Count == 0 ? 0f : tabs.Max(t => t.at.xMax), first = tops.Count == 0 ? 0f : tops[0];
                Check($"rund window: {what}: the name is beside the tabs",
                    name != null && tabs.Count > 0 && tops.Count > 0 && at.xMin >= last && at.center.y < frame.yMax && at.center.y > first,
                    name == null ? "no name line" : $"the name at x {at.xMin:F0}, y {at.center.y:F0}; the last tab ends at {last:F0}, the frame's top {frame.yMax:F0}, the pictures' {first:F0}");
            }
            // A line of chips slides on purpose and is cut off at its view's edges: the view has to be in the frame, not each chip.
            var outside = tabs.Where(b => b.at.xMin < frame.xMin - 2f || b.at.xMax > frame.xMax + 2f).Select(b => b.name)
                .Concat(WinChipViews(p).Select(v => WinOnScreen(v)).Where(r => r.xMin < frame.xMin - 2f || r.xMax > frame.xMax + 2f).Select(r => $"the chips' view at {r.x:F0}, {r.width:F0} wide")).ToList();
            Check($"rund window: {what}: no tab or line of chips outside the frame", outside.Count == 0, string.Join(", ", outside.ToArray()));
            Check($"rund window: {what}: the close button is an x, no band under the grid, the window not moved for the money",
                KitProbe.CloseLabel(p) == "x" && KitProbe.BandHeight(p) == 0f && KitProbe.HudInset(p) == "0",
                $"'{KitProbe.CloseLabel(p)}', band {KitProbe.BandHeight(p):F0}, inset {KitProbe.HudInset(p)}");
        }

        private static List<RectTransform> WinChipViews(ModPlayer p)
        {
            var frame = WinFrame(p);
            return UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.RectMask2D>().Where(m => m.name == "Chips" && m.isActiveAndEnabled)
                .Select(m => ModInteropRect(m.transform)).Where(r => r.rect.width > 1f && frame.Contains(WinOnScreen(r).center)).ToList();
        }

        // The name line over the hints: the hovered cell's, the cursor's cell's, else what the page is.
        private static TMPro.TMP_Text WinNameText(ModPlayer p)
        {
            var frame = WinFrame(p);
            return UnityEngine.Object.FindObjectsOfType<TMPro.TMP_Text>().FirstOrDefault(t => t.name == "Name" && t.transform.parent != null
                && t.transform.parent.name.StartsWith("Kit focus line", StringComparison.Ordinal) && frame.Overlaps(WinOnScreen(t.rectTransform)));
        }

        private static string WinName(ModPlayer p)
        {
            var line = WinNameText(p);
            return line == null ? null : System.Text.RegularExpressions.Regex.Replace(line.text, "<.*?>", "");
        }

        // The key pictures the game's own buttons carry: none may show to a keyboard.
        private static List<string> WinGlyphs(ModPlayer p)
        {
            var frame = WinFrame(p);
            return UnityEngine.Object.FindObjectsOfType<RectTransform>().Where(t => t.name.IndexOf("Glyp", StringComparison.OrdinalIgnoreCase) >= 0
                && t.gameObject.activeInHierarchy && t.GetComponentInParent<Canvas>() != null && frame.Contains(WinOnScreen(t).center)
                && t.GetComponentsInChildren<UnityEngine.UI.Graphic>().Any(g => g.enabled && g.color.a > 0.05f)).Select(t => t.name).ToList();
        }

        // The pill's words, "Click Take it, Right click Its colours, ...": the pad's buttons that lead a part of them.
        private static List<string> WinPadWords(ModPlayer p) => (KitProbe.Hints(p) ?? "").Split(',').Select(s => s.Trim())
            .Where(s => System.Text.RegularExpressions.Regex.IsMatch(s, "^(A|B|X|Y) ")).ToList();

        // The page of filters fits without scrolling.
        private void WinFunnelFits(ModPlayer p, string what)
        {
            var frame = WinFrame(p);
            var scroll = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.ScrollRect>().Where(s => s.isActiveAndEnabled && s.content != null
                && frame.Contains(WinOnScreen(ModInteropRect(s.transform)).center)).OrderByDescending(s => s.content.rect.height).FirstOrDefault();
            float content = scroll == null ? -1f : scroll.content.rect.height;
            float view = scroll == null ? -1f : (scroll.viewport != null ? scroll.viewport : ModInteropRect(scroll.transform)).rect.height;
            Check($"rund window: {what}: the funnel fits in view", KitProbe.Depth(p) == 2 && scroll != null && content <= view + 1f,
                $"depth {KitProbe.Depth(p)}, content {content:F0} u, view {view:F0} u");
        }

        // A line of chips that doesn't fit: with the cursor on the last whole one, part of the next shows. Done once per size.
        private IEnumerator WinPeek(ModPlayer p, string what)
        {
            foreach (var tab in new[] { "house", "food", "street", "furniture" })
            {
                yield return WinOpen(p, tab);
                foreach (var view in WinChipViews(p))
                {
                    var edge = WinOnScreen(view);
                    var chips = Enumerable.Range(0, view.childCount).Select(i => view.GetChild(i)).Where(t => t.gameObject.activeInHierarchy && t.name.StartsWith("Chip ", StringComparison.Ordinal))
                        .Select(t => ModInteropRect(t)).OrderBy(t => WinOnScreen(t).x).ToList();
                    int whole = chips.Count(c => WinOnScreen(c).xMax <= edge.xMax + 1f);
                    if (whole == 0 || whole >= chips.Count) continue;
                    var last = chips[whole - 1];
                    var next = chips[whole];
                    var got = new Outcome();
                    yield return WinWalk(p, "the last chip in view", WinOnChip(p, last.name.Substring(5)), got);
                    if (!got.Ok) yield break;
                    yield return Frames(5);
                    var now = WinOnScreen(view);
                    var n = WinOnScreen(next);
                    float u = view.rect.width > 0f ? now.width / view.rect.width : 1f;
                    float shows = (Mathf.Min(n.xMax, now.xMax) - Mathf.Max(n.xMin, now.xMin)) / u;
                    Check($"rund window: {what}: part of the next chip stays in view", shows >= 39f, $"{tab}: {next.name} shows {shows:F0} u beside {last.name}");
                    yield return Shot($"rund-window-{what}-chips-slid");
                    yield break;
                }
            }
            Info($"[rund] window: {what}: every line of chips fits, no slide to look at");
        }

        private IEnumerator WinViews(int w, int h)
        {
            yield return WinStop();
            yield return WinResolution(w, h);
            var players = new List<ModPlayer>();
            yield return WinPlayers(1, players);
            if (players.Count < 1) yield break;
            var p = players[0];
            string at = h + "p";
            foreach (var (label, id) in new[] { ("house", "house"), ("furniture", "furniture"), ("lights", "lights"), ("buttons", "buttons") })
            {
                yield return WinOpen(p, id);
                string name = WinName(p);
                Check($"rund window: {at} {label}: the name line says something from the start", !string.IsNullOrEmpty(name), name ?? "no name line");
                yield return WinPicture(p, $"{at}-{label}");
                WinLayout(p, $"{at} {label}", 3);
            }
            yield return WinOpen(p, "furniture");
            var hovered = KitProbe.Rows(p).LastOrDefault(r => r.Kind == "cell" && r.Object is GameObject && !r.Focused);
            if (hovered == null) Check($"rund window: {at}: a cell to hover", false, "no cell");
            else
            {
                // A made-up pointer that moves there: one that only rests on a cell doesn't count since toolkit b8cfbfa.
                bool fed = KitProbe.FeedPointer(p, hovered.Label, 1);
                yield return Frames(5);
                string over = WinName(p);
                Check($"rund window: {at}: the name line names the hovered cell", fed && over != null && over.StartsWith(hovered.Label, StringComparison.Ordinal),
                    $"'{over}' over '{hovered.Label}', fed {fed}");
                KitProbe.FeedPointer(p, null, -1);   // the real mouse again
                yield return Frames(3);
            }
            var glyphs = WinGlyphs(p);
            Check($"rund window: {at}: no pad key pictures on keyboard", glyphs.Count == 0, string.Join(", ", glyphs.Take(8).ToArray()));
            var words = WinPadWords(p);
            Check($"rund window: {at}: the hints name no pad button on keyboard", !string.IsNullOrEmpty(KitProbe.Hints(p)) && words.Count == 0, KitProbe.Hints(p) ?? "no hints");
            yield return WinPeek(p, at);
            yield return WinOpen(p, "street");
            yield return WinChip(p, "group:Street name signs");
            yield return WinPicture(p, $"{at}-signs");
            yield return WinOpen(p, "furniture");
            yield return WinChip(p, BuildMenu.FilterChip);
            WinFunnelFits(p, at);
            yield return WinPicture(p, $"{at}-funnel");
            yield return WinChip(p, "tag:Jungle");
            yield return WinChip(p, "tag:bouncy");
            yield return WinPicture(p, $"{at}-funnel-chosen");
            yield return WinChip(p, "show");
            yield return WinPicture(p, $"{at}-jungle-bouncy");
            WinLayout(p, $"{at} Jungle and bouncy", 3);
            yield return WinChip(p, "clear");
            BuildMenu.SearchIn(p, "couch");
            yield return Frames(5);
            var cells = KitProbe.List(p);
            Check($"rund window: {at}: 'couch' finds things", cells != null && cells.Shown > 0, cells?.ToString() ?? "no grid");
            yield return WinPicture(p, $"{at}-search");
            yield return WinChip(p, "clear");
            yield return WinOpen(p, "furniture");
            yield return WinChip(p, BuildMenu.SettingsChip);
            yield return WinPicture(p, $"{at}-settings");
            yield return WinStop();
        }

        // ------------------------------------------------------------------ 5. split screen

        // Every view a split screen can have. A join sets the saved resolution back, so the players join first.
        private IEnumerator WinSplit()
        {
            yield return WinStop();
            var players = new List<ModPlayer>();
            foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
            {
                yield return WinPlayers(2, players);
                if (players.Count < 2) { Check("rund window: two players", false, $"{players.Count}"); break; }
                yield return WinResolution(w, h);
                yield return WinLayoutIs(SplitscreenMode.Horizontal);
                string at = "2p-low-" + h + "p";
                Check($"rund window: {at}: the screen is split top and bottom", ViewportRects().Contains("1x0.5"), ViewportRects());
                foreach (var p in players) yield return WinOpen(p, "food");
                yield return WinOpen(players[1], "furniture");
                yield return WinChip(players[1], BuildMenu.FilterChip);
                WinFunnelFits(players[1], at);
                yield return WinPicture(players[0], $"{at}-food-and-funnel");
                WinLayout(players[0], at + " Food", 2);
                yield return WinChip(players[1], "tag:Jungle");
                yield return WinChip(players[1], "tag:bouncy");
                yield return WinChip(players[1], "show");
                yield return WinOpen(players[0], "buttons");
                yield return WinPicture(players[0], $"{at}-buttons-and-jungle-bouncy");
                yield return WinChip(players[1], "clear");
                yield return WinOpen(players[0], "house");
                yield return WinOpen(players[1], "furniture");
                yield return WinPicture(players[0], $"{at}-house-and-furniture");
                BuildMenu.SearchIn(players[0], "couch");
                yield return WinChip(players[1], BuildMenu.SettingsChip);
                yield return WinPicture(players[0], $"{at}-search-and-settings");
                yield return WinChip(players[0], "clear");
                yield return WinOpen(players[0], "lights");
                yield return WinPicture(players[0], $"{at}-lights");
                if (h == 1080)
                {
                    yield return WinOpen(players[0], "food");
                    yield return WinLowSteps(players[0], at);
                    yield return WinSplitKeepsTheCursor(players[0], at);
                    // The same two beside each other.
                    yield return WinLayoutIs(SplitscreenMode.Vertical);
                    const string tall = "2p-tall-1080p";
                    Check($"rund window: {tall}: the screen is split left and right", ViewportRects().Contains("0.5x1"), ViewportRects());
                    yield return WinOpen(players[0], "food");
                    yield return WinOpen(players[1], "furniture");
                    yield return WinChip(players[1], BuildMenu.FilterChip);
                    WinFunnelFits(players[1], tall);
                    yield return WinPicture(players[0], $"{tall}-food-and-funnel");
                    WinLayout(players[0], tall + " Food", 2);
                }
                yield return WinStop();
            }
            yield return WinThree(players);
            foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
            {
                yield return WinPlayers(4, players);
                if (players.Count < 4) { Check("rund window: four players", false, $"{players.Count}"); break; }
                yield return WinResolution(w, h);
                string at = "4p-" + h + "p";
                for (int i = 0; i < 4; i++) yield return WinOpen(players[i], new[] { "house", "furniture", "lights", "food" }[i]);
                yield return WinPicture(players[0], at);
                for (int i = 0; i < 4; i++)
                {
                    var list = KitProbe.List(players[i]);
                    Check($"rund window: {at}, player {i + 1} has a grid", list != null && list.Drawn > 0, list?.ToString() ?? "no grid");
                }
                WinLayout(players[1], at + " Furniture", 2);
                yield return WinChip(players[1], BuildMenu.FilterChip);
                WinFunnelFits(players[1], at);
                yield return WinPicture(players[0], at + "-funnel");
                yield return WinStop();
            }
            yield return WinStop();
            yield return DropJoinedPlayers();
            WinSplitBack();
            yield return RundWindowRestore();
            _winScreenKept = true;
        }

        private IEnumerator WinThree(List<ModPlayer> players)
        {
            yield return WinPlayers(3, players);
            if (players.Count < 3) Check("rund window: three players", false, $"{players.Count}");
            else
            {
                yield return WinResolution(1920, 1080);
                foreach (var (mode, at) in new[] { (SplitscreenMode.Horizontal, "3p-low-1080p"), (SplitscreenMode.Vertical, "3p-tall-1080p") })
                {
                    yield return WinLayoutIs(mode);
                    for (int i = 0; i < 3; i++) yield return WinOpen(players[i], new[] { "food", "furniture", "lights" }[i]);
                    yield return WinPicture(players[0], at);
                    for (int i = 0; i < 3; i++) WinLayout(players[i], $"{at} player {i + 1}", 2);
                }
                yield return WinStop();
            }
        }

        // The pad's links in a low view's many columns: a line to the right, then down from its fifth picture. No pad is pressed.
        private IEnumerator WinLowSteps(ModPlayer p, string what)
        {
            yield return Frames(5);
            var list = KitProbe.List(p);
            var cells = KitProbe.Rows(p).Where(r => r.Kind == "cell" && r.Object is GameObject)
                .Select(r => ((GameObject)r.Object).GetComponentInChildren<UnityEngine.UI.Selectable>()).Where(s => s != null).ToList();
            Rect At(UnityEngine.UI.Selectable s) => WinOnScreen(ModInteropRect(s.transform));
            var first = cells.OrderByDescending(s => Mathf.Round(At(s).yMax)).ThenBy(s => At(s).xMin).FirstOrDefault();
            if (first == null || list == null) { Check($"rund window: {what}: cells to step along", false, $"{cells.Count} cells, {list?.ToString() ?? "no grid"}"); yield break; }
            var line = new List<UnityEngine.UI.Selectable> { first };
            for (var s = first.navigation.selectOnRight; s != null && line.Count <= 2 * list.Columns; s = s.navigation.selectOnRight) line.Add(s);
            var off = line.Count(s => Math.Abs(At(s).yMax - At(first).yMax) > 2f);
            Check($"rund window: {what}: right goes along the whole line and stops", line.Count == list.Columns && off == 0,
                $"{line.Count - 1} steps of {list.Columns} columns, {off} on another line");
            var from = line.Count > 4 ? line[4] : null;
            var down = from == null ? null : from.navigation.selectOnDown;
            Check($"rund window: {what}: down from the fifth goes to the one under it",
                down != null && Math.Abs(At(down).xMin - At(from).xMin) <= 2f && At(down).yMax < At(from).yMax,
                from == null ? $"a line of {line.Count}" : down == null ? "nothing below" : $"from {At(from).xMin:F0},{At(from).yMax:F0} to {At(down).xMin:F0},{At(down).yMax:F0}");
        }

        // The split changes under the open window, with the cursor well along a line: the page is made again with the new view's
        // cells, and the cursor stays on its thing, in view. No WinOpen between: that would make the page again by itself.
        private IEnumerator WinSplitKeepsTheCursor(ModPlayer p, string what)
        {
            Func<KitProbeRow> focused = () => KitProbe.Rows(p).FirstOrDefault(r => r.Focused && r.Kind == "cell");
            for (int i = 0; i < 14 && focused() == null; i++) yield return WinKey(KeyCode.RightArrow);
            for (int i = 0; i < 5; i++) yield return WinKey(KeyCode.RightArrow);
            string label = focused()?.Label;
            if (label == null) { Check($"rund window: {what}: a cell for the cursor", false, WinSelected(p)?.name ?? "nothing selected"); yield break; }
            foreach (var (mode, columns, wide, name) in new[] { (SplitscreenMode.Vertical, 4, 190f, "tall"), (SplitscreenMode.Horizontal, 12, 139f, "low") })
            {
                yield return WinLayoutIs(mode);
                string at = $"{what}: the split changed to {name} under the open window";
                var row = focused();
                Check($"rund window: {at}: the cursor is on the same thing", row?.Label == label, $"{label}, then {row?.Label ?? "no cell"}");
                var cell = row?.Object as GameObject;
                var scroll = cell == null ? null : cell.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                var view = scroll == null ? default(Rect) : WinOnScreen(scroll.viewport != null ? scroll.viewport : ModInteropRect(scroll.transform));
                var r = cell == null ? default(Rect) : WinOnScreen(ModInteropRect(cell.transform));
                Check($"rund window: {at}: the cursor's cell is in view",
                    scroll != null && r.xMin >= view.xMin - 2f && r.xMax <= view.xMax + 2f && r.yMin >= view.yMin - 2f && r.yMax <= view.yMax + 2f,
                    scroll == null ? "no cell or no scroll view" : $"the cell {r}, the view {view}");
                var list = KitProbe.List(p);
                Check($"rund window: {at}: {columns} cells across", list != null && list.Columns == columns, list?.ToString() ?? "no grid");
                Check($"rund window: {at}: the cell is about {wide:F0} px", cell != null && Math.Abs(r.width - wide) <= 4f, $"{r.width:F0}");
            }
        }

        private IEnumerator WinKey(KeyCode key)
        {
            KitProbe.FeedKeys("", key);
            yield return Frames(3);
        }

        // By the arrow keys only, line by line, until the cursor is on what's wanted.
        private IEnumerator WinWalk(ModPlayer p, string what, Func<bool> there, Outcome got)
        {
            got.Ok = false;
            for (int i = 0; i < 14 && !there(); i++) yield return WinKey(KeyCode.UpArrow);
            for (int line = 0; line < 24 && !there(); line++)
            {
                for (int i = 0; i < 9 && !there(); i++) yield return WinKey(KeyCode.LeftArrow);
                for (int i = 0; i < 9 && !there(); i++) yield return WinKey(KeyCode.RightArrow);
                if (!there()) yield return WinKey(KeyCode.DownArrow);
            }
            got.Ok = there();
            got.Detail = WinSelected(p)?.name ?? "nothing selected";
            if (!got.Ok) Check($"rund window keys: the arrows reach {what}", false, got.Detail);
        }

        private Func<bool> WinOnChip(ModPlayer p, string id) => () => WinSelected(p)?.name == "Chip " + id;

        private IEnumerator WinPaths()
        {
            var players = new List<ModPlayer>();
            yield return WinPlayers(1, players);
            if (players.Count < 1) yield break;
            var p = players[0];
            var got = new Outcome();
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(1f);
            Check("rund window keys: the menu button opens it", KitProbe.Window(p)?.Title == BuildMenu.Title, KitProbe.Window(p)?.Title ?? "none");
            var w = KitProbe.Window(p);
            if (w == null) yield break;
            w.TabId = "furniture";
            yield return Frames(5);
            yield return WinKey(KeyCode.E);
            string next = w.TabId;
            yield return WinKey(KeyCode.Q);
            Check("rund window keys: E and Q change the tab and come back", next != "furniture" && w.TabId == "furniture", $"{next} then {w.TabId}");

            yield return WinWalk(p, "the group Chairs", WinOnChip(p, "group:Chairs"), got);
            if (got.Ok)
            {
                int all = KitProbe.List(p)?.Shown ?? 0;
                yield return WinKey(KeyCode.Return);
                yield return Frames(5);
                int some = KitProbe.List(p)?.Shown ?? 0;
                Check("rund window keys: Enter on a group narrows the grid", some > 0 && some < all, $"{all} to {some}");
            }
            yield return WinWalk(p, "a cell", () => KitProbe.Rows(p).Any(r => r.Focused && r.Kind == "cell"), got);
            if (got.Ok)
            {
                string name = KitProbe.Rows(p).First(r => r.Focused && r.Kind == "cell").Label;
                yield return WinKey(KeyCode.Return);
                yield return RunaWait(() => BuildMode.HeldBy(p) != null, 25f, "the picked thing in hand");
                Check("rund window keys: Enter on a cell takes it and closes the window", BuildMode.HeldBy(p) != null && KitProbe.Window(p) == null, $"{name}, held {Named(BuildMode.HeldBy(p))}");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            yield return WinOpen(p, "furniture");
            yield return WinWalk(p, "the Filter chip", WinOnChip(p, BuildMenu.FilterChip), got);
            if (got.Ok)
            {
                // The name line shows what's under the mouse first, and on a test PC it rests on a cell: off all of them.
                var away = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                foreach (var cell in KitProbe.Rows(p).Where(x => x.Kind == "cell" && x.Object is GameObject).ToList())
                    UnityEngine.EventSystems.ExecuteEvents.Execute((GameObject)cell.Object, away, UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
                yield return Frames(3);
                string rest = WinName(p);
                Check("rund window keys: with the cursor on Filter the name line says what the tab holds",
                    rest != null && System.Text.RegularExpressions.Regex.IsMatch(rest, "^Furniture: \\d+ things$"), rest ?? "no name line");
                yield return WinKey(KeyCode.Return);
                yield return Frames(5);
                Check("rund window keys: Enter on Filter opens the funnel", KitProbe.Depth(p) == 2, $"depth {KitProbe.Depth(p)}");
                yield return WinWalk(p, "the chip Jungle", WinOnChip(p, "tag:Jungle"), got);
                if (got.Ok) yield return WinKey(KeyCode.Return);
                yield return WinKey(KeyCode.Escape);
                yield return Frames(5);
                Check("rund window keys: Esc goes back to Everything", KitProbe.Depth(p) == 1 && KitProbe.Window(p)?.TabId == "all",
                    $"depth {KitProbe.Depth(p)}, tab {KitProbe.Window(p)?.TabId}");
                yield return WinChip(p, "clear");
            }
            yield return WinKey(KeyCode.Escape);
            yield return Wait(0.5f);
            Check("rund window keys: Esc closes it", KitProbe.Window(p) == null);

            yield return WinOpen(p, "furniture");
            string keys = KitProbe.Hints(p);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.5f);
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            // The pad: the kit can be fed B, LB and RB and nothing that moves the cursor or presses A.
            KitProbe.ForcePad(true);
            try
            {
                yield return Tap(p, MenuKeys.Open);
                yield return Wait(1f);
                w = KitProbe.Window(p);
                Check("rund window pad: the menu button opens it", w?.Title == BuildMenu.Title, w?.Title ?? "none");
                if (w == null) yield break;
                w.TabId = "furniture";
                KitProbe.FeedPad(p, "RB");
                yield return Frames(4);
                KitProbe.FeedPad(p, "LB");
                yield return Frames(4);
                Check("rund window pad: the hints change to the pad's buttons", KitProbe.Hints(p) != keys && WinPadWords(p).Any(s => s.StartsWith("B ", StringComparison.Ordinal)),
                    $"keys '{keys}', pad '{KitProbe.Hints(p)}'");
                yield return Shot("rund-window-pad-hints");
                var seen = new HashSet<string>();
                int tabs = 2 + Catalogue.Categories().Count;   // Recent, All and the categories
                for (int i = 0; i < tabs + 2; i++)
                {
                    seen.Add(w.TabId);
                    KitProbe.FeedPad(p, "RB");
                    yield return Frames(4);
                }
                Info($"[rund] window pad: RB visited {string.Join(", ", seen.ToArray())}");
                // My objects is hidden while empty: Recent, All and the eighteen.
                Check("rund window pad: RB reaches every tab", seen.Count >= tabs, $"{seen.Count} of {tabs}");
                string before = w.TabId;
                KitProbe.FeedPad(p, "LB");
                yield return Frames(4);
                Check("rund window pad: LB goes the other way", w.TabId != before, $"{before} to {w.TabId}");
                yield return WinChip(p, BuildMenu.FilterChip);
                yield return Shot("rund-window-pad-funnel");
                KitProbe.FeedPad(p, "B");
                yield return Frames(8);
                Check("rund window pad: B leaves the funnel", KitProbe.Window(p) != null && KitProbe.Depth(p) == 1, $"depth {KitProbe.Depth(p)}");
                KitProbe.FeedPad(p, "B");
                yield return Frames(8);
                Check("rund window pad: B closes it", KitProbe.Window(p) == null);
                Check("rund window pad: cursor and A on a chip, a group and a cell", false, "not run: the test kit can feed only B, LB and RB");
            }
            finally { KitProbe.ForcePad(null); }
            yield return WinStop();
        }

        // ------------------------------------------------------------------ 7. the turned pictures

        private IEnumerator WinTurned()
        {
            var named = new[] { "Jelly Blob", "Slow Jelly Puddle", "Breakable Ice Wall", "Small Clothes Shop", "Race Arrows", "Raining Cows Spell Book" };
            var items = RunaItems().Where(i => i.Turn == "?" || IconMath.Turn(i.Turn, i.Width, i.Depth) != 0 || named.Contains(i.Name)).OrderBy(i => i.Name).ToList();
            foreach (var name in named)
                if (!items.Any(i => i.Name == name)) Info($"[rund] window turned: no offered thing is called {name}");
            // Those not made yet are asked for, without the waits between.
            bool noPace = Icons.NoPace;
            Icons.NoPace = true;
            try
            {
                var missing = items.Where(i => Icons.LastPixels(i.Key) == null).ToList();
                float t0 = Time.realtimeSinceStartup;
                while (missing.Count > 0 && Time.realtimeSinceStartup - t0 < 90f)
                {
                    foreach (var i in missing) Icons.For(i, 0, BuildMenu.TabIcon);
                    yield return Wait(3f);
                    missing = missing.Where(i => Icons.LastPixels(i.Key) == null).ToList();
                }
                Info($"[rund] window turned: {items.Count} on the sheet, {missing.Count} without a picture after {Time.realtimeSinceStartup - t0:F0} s more");
            }
            finally
            {
                Icons.NoPace = noPace;
                Icons.Closed(0);
            }
            var sheet = items.Select(i => RunaSmall(RunaColours(Icons.LastPixels(i.Key)))).ToArray();
            CatSheet(sheet, "rund-window-turned.png", 16, 64);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(CatDir, "rund-window-turned.txt"),
                items.Select((i, n) => $"{n} {i.Name}, turn '{i.Turn}' is {IconMath.Turn(i.Turn, i.Width, i.Depth)}{(sheet[n] == null ? ", NO PICTURE" : "")}").ToArray());
            var without = items.Where((i, n) => sheet[n] == null).Select(i => i.Name).ToList();
            foreach (var name in without) Info($"[rund] window turned: no picture of {name}");
            Check("rund window: the sheet of the turned pictures has them", items.Count > 0 && without.Count == 0,
                $"{items.Count - without.Count} of {items.Count}; without: {string.Join(", ", without.ToArray())}");

            // A street name sign and a car, seen as the prefab stands and as the menu turns them.
            var sign = RunaItems().FirstOrDefault(i => i.Group == "Street name signs" && IconMath.Turn(i.Turn, i.Width, i.Depth) != 0 && ModWorldObjects.IsKnown(i.Key));
            var car = RunaItems().Where(i => i.Kind == 'V' && IconMath.Turn(i.Turn, i.Width, i.Depth) != 0 && ModWorldObjects.IsKnown(i.Key))
                .OrderByDescending(i => i.Name.IndexOf("car", StringComparison.OrdinalIgnoreCase) >= 0).FirstOrDefault();
            var pair = new Color32[4][];
            var camera = new IconCamera();
            int at = 0;
            foreach (var item in new[] { sign, car })
            {
                if (item == null) { Check("rund window: a turned street sign and car", false, at == 0 ? "no sign" : "no car"); at += 2; continue; }
                var load = new CatLoad();
                yield return CatLoadAsset(item.Key, load);
                try
                {
                    if (load.Result == null) Check($"rund window: {item.Name} loads for before and after", false, load.Error);
                    else
                    {
                        int turn = IconMath.Turn(item.Turn, item.Width, item.Depth);
                        pair[at] = RunaColours(RunaDraw(camera, IconParts.FromPrefab(load.Result), out _));
                        pair[at + 1] = RunaColours(RunaDraw(camera, IconParts.FromPrefab(load.Result, turn), out _));
                        Info($"[rund] window turned: row {at / 2 + 1} is {item.Name}, before and after a turn of {turn}");
                        Check($"rund window: {item.Name} is drawn before and after", pair[at] != null && pair[at + 1] != null);
                    }
                }
                finally { load.Release(); }
                at += 2;
            }
            camera.Forget();
            CatSheet(pair, "rund-window-sign-and-car.png", 2);
        }

        // ------------------------------------------------------------------ 8. what left the menu

        // A sewer tunnel is some 90 m long, and a parked car anywhere under it blocks it: the place with the most room.
        private Vector3 WinClearOfCars()
        {
            var cars = UnityEngine.Object.FindObjectsOfType<PlayerVehicle>();
            float Room(Vector3 offset) => cars.Select(c => Vector3.Distance(c.transform.position, _field + offset)).DefaultIfEmpty(1000f).Min();
            var places = new[] { new Vector3(-12f, 0f, 14f), new Vector3(-12f, 0f, 60f), new Vector3(30f, 0f, 60f), new Vector3(60f, 0f, 14f),
                new Vector3(-12f, 0f, -55f), new Vector3(40f, 0f, -45f) };
            var best = places.Where(o => Room(o) > 60f).Concat(places.OrderByDescending(Room)).First();
            Info($"[rund] window: the sewer tunnel goes {best} from the open ground, the nearest of {cars.Length} cars {Room(best):F0} m off");
            return best;
        }

        // s:win3: the window with three players alone.
        private IEnumerator RundWinThreeSection()
        {
            _winScreen = (Screen.width, Screen.height, Screen.fullScreenMode);
            _winScreenKept = true;
            yield return Guard("rund window: three players", WinThree(new List<ModPlayer>()), 180f);
            yield return WinStop();
            yield return DropJoinedPlayers();
            _rundDone = true;
        }

        // s:winleft: that part of s:win alone.
        private IEnumerator RundWinLeftSection()
        {
            yield return Guard("rund window: things that left the menu", WinRetired(), 300f);
            _rundDone = true;
        }

        private IEnumerator WinRetired()
        {
            yield return WinStop();
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var things = new[] { (WinSewer, "a sewer tunnel", WinClearOfCars()), (WinCube, "a White Cube", new Vector3(8f, 0f, 8f)) };
            var spots = new Dictionary<string, Vector3>();
            foreach (var (key, what, offset) in things)
            {
                Check($"rund window left the menu: {what} may still be made and isn't offered", Catalogue.MayBeMade(key) && !Catalogue.Offered(key));
                var got = new List<ModWorldObject>();
                yield return RunaPut(Player(0), key, OnGround(_field + offset), got);
                if (got.Count == 1) spots[key] = got[0].GameObject.transform.position;
            }
            // The file holds them wherever the character is; the things themselves only live within 100 m.
            bool Kept(string key) { _store.Flush(); return RunaRecords().Any(r => r.Key == key); }
            foreach (var (key, what, _) in things)
                Check($"rund window left the menu: {what} is in the map file before loading", Kept(key));
            yield return CatReload();
            ComputeMask();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            if (_store == null || _catStop != null) { Check("rund window left the menu: the world is back after the reload", false, _catStop ?? "no store"); yield break; }
            yield return Wait(3f);
            foreach (var (key, what, _) in things)
                Check($"rund window left the menu: {what} is in the map file after loading", Kept(key));
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            yield return Wait(3f);
            var p = Player(0);
            foreach (var (key, what, _) in things)
            {
                if (!spots.TryGetValue(key, out var spot)) { Check($"rund window left the menu: {what} was placed", false); continue; }
                yield return RunaWait(() => RunaNewNear(key, spot, 3f) != null, 30f, what + " after the reload");
                var o = RunaNewNear(key, spot, 3f);
                if (o == null)
                    Info($"[rund] window: {what} was at {spot:F1}; of its kind now: " + string.Join("; ", NewOnes().Concat(ModWorldObjects.All)
                        .Where(x => x.IsValid && Overlay.CopyKey(x) == key).Distinct().Select(x => x.GameObject.transform.position.ToString("F1")).ToArray()));
                Check($"rund window left the menu: {what} is there after loading", o != null);
                if (o == null) continue;
                o.Hold();   // picked up
                var moved = new Outcome();
                var to = o.GameObject.transform.position + new Vector3(0f, 0f, 3f);
                yield return RunaMove(o, to, o.GameObject.transform.rotation, p, moved);
                Check($"rund window left the menu: {what} is picked up and moved", moved.Ok, moved.Detail);
                yield return Wait(1f);
                bool deleted;
                using (Overlay.Step(p, what + " deleted")) deleted = Overlay.Delete(o);
                yield return Wait(2f);
                Check($"rund window left the menu: {what} is deleted", deleted && RunaNewNear(key, to, 3f) == null, $"{deleted}");
                var done = new Outcome();
                yield return RunaStep(p, true, done);
                yield return RunaWait(() => RunaNewNear(key, to, 3f) != null, 20f, what + " after the undo");
                Check($"rund window left the menu: {what} is back after an undo", done.Ok && RunaNewNear(key, to, 3f) != null, done.Detail);
            }
        }
    }
}
