// s:paint, part 7: fixes to Paint Mode's feel (the wheel on the bar, no rainbow, the real Tab key,
// quick clicks and the first click after a choice, the sounds and the splash, two-part things painted whole).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
        private const int PfWalls = 10;

        private static string PfId(int i) => "pf-" + i;
        private static float PfX(int i) => -9f + 2f * i;
        private Vector3 PfFrom(int i) => _ptAt + new Vector3(PfX(i), 2f, -3f);
        private static int[] PfSoundsNow() => (int[])Overlay.PaintSounds.Clone();
        private static int[] PfSince(int[] then) => Overlay.PaintSounds.Select((n, i) => n - then[i]).ToArray();
        private static string PfSaid(int[] sounds) => $"sounds on {sounds[0]}, off {sounds[1]}, nothing {sounds[2]}";
        private static float PfSplashAt(ModPlayer p) => PtSession(p)?.Paint.Hud?.SplashAt ?? float.MinValue;
        private int PfPainted(string colour) => Enumerable.Range(0, PfWalls).Count(i => PtFront(PfId(i)) == colour);
        private string PfRow() => string.Join(" ", Enumerable.Range(0, PfWalls).Select(i => PtFront(PfId(i)) ?? "-").ToArray());

        private IEnumerator PaintFeedback(ModPlayer p)
        {
            yield return Guard("paint 7: the wheel and the bar", PfBar(p), 120f);
            yield return Guard("paint 7: the Tab key", PfTabKey(p), 120f);
            yield return Guard("paint 7: clicks", PfClicks(p), 240f);
            yield return Guard("paint 7: sounds and splash", PfSounds(p), 240f);
            yield return Guard("paint 7: a two-part chair", PfChair(p), 180f);
            yield return Guard("paint 7: a chair just put down", PfJustPut(p), 120f);
        }

        /// <summary>Ten walls 2 m wide in a row, fronts to -z; the view square on the first one.</summary>
        private IEnumerator PfRowOfWalls(ModPlayer p, string tag, Outcome result)
        {
            yield return PtBuildMode(p);
            result.Ok = UseFile(RundEmpty());
            yield return Wait(1f);
            _ptAt = RundBare(_field + new Vector3(0f, 0f, 16f)) + Vector3.up * 0.3f;
            var records = new StringBuilder();
            for (int i = 0; i < PfWalls; i++)
                RundLine(records, PfId(i), "wall", _ptAt + new Vector3(PfX(i), 0f, 0f), 180f, 2f, 4f, 0.25f);
            yield return RundPlant(tag, records, result);
            if (result.Ok) yield return PtEnter(p, result);
            if (!result.Ok) yield break;
            PtFreshBar(p);
            yield return PtStep(p, 0);
            yield return PtCell(p, 1);
            yield return PfAim(p, 0);
        }

        private IEnumerator PfAim(ModPlayer p, int wall)
        {
            yield return RundCamera(p, PfFrom(wall), _ptAt + new Vector3(PfX(wall), 2f, 0f), "paint 7, wall " + wall);
            yield return Wait(0.6f);
        }

        /// <summary>Tab as a keyboard gives it: the fly camera's button, and in the same frame the key the windows read.</summary>
        private static IEnumerator PfTab(ModPlayer p)
        {
            yield return Frames(3);
            KitProbe.FlyPress(p, ModFlyButton.Menu);
            yield return null;   // the frame the button is seen in
            KitProbe.FeedKeys("", KeyCode.Tab);
            yield return Frames(5);
        }

        // ------------------------------------------------------------------ the wheel and the bar

        private IEnumerator PfBar(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            var brush = PaintMode.BrushOf(p);
            yield return PtCell(p, 3);
            KitProbe.FlyWheel(p, -1f, false, false);
            yield return Frames(4);
            Check("paint 7: the wheel down takes the next paint to the right", brush.At == 4, $"{brush.At} after 3");
            KitProbe.FlyWheel(p, 1f, false, false);
            yield return Frames(4);
            Check("paint 7: the wheel up goes back", brush.At == 3, $"{brush.At}");

            var seen = new List<int>();
            int droppers = 0;
            for (int i = 0; i <= PaintBar.Size; i++)
            {
                yield return Tap(p, ModFlyButton.TurnRight);
                seen.Add(brush.At);
                if (brush.Tool == PaintTool.Dropper) droppers++;
            }
            var hud = PtSession(p).Paint.Hud;
            Check("paint 7: the bar is the dropper and ten paints, no rainbow cell", brush.At == 3 && droppers == 1
                && seen.Distinct().Count() == PaintBar.Size + 1 && hud != null && hud.Bar.Length == PaintBar.Size + 1,
                $"{string.Join(" ", seen.Select(x => x.ToString()).ToArray())}; droppers {droppers}, {hud?.Bar.Length ?? -1} cells drawn");
        }

        // ------------------------------------------------------------------ Tab

        private IEnumerator PfTabKey(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: Tab is fed as the fly camera's menu button and, a frame on, the key the windows read");
            yield return PfTab(p);
            yield return Wait(0.5f);
            Check("paint 7: Tab opens the paint window and it stays", PaintWindow.IsOpen(p) && KitProbe.Window(p)?.Title == PaintWindow.Title,
                $"open {PaintWindow.IsOpen(p)}, window {KitProbe.Window(p)?.Title ?? "none"}");
            yield return PfTab(p);
            yield return Wait(0.8f);
            Check("paint 7: Tab again closes it and the player still paints", !PaintWindow.IsOpen(p) && KitProbe.Window(p) == null && PtPainting(p),
                $"window {KitProbe.Window(p)?.Title ?? "gone"}, painting {PtPainting(p)}");

            yield return PtBuildMode(p);
            yield return PfTab(p);
            yield return Wait(0.5f);
            bool opened = BuildMenu.IsOpen(p);
            yield return PfTab(p);
            yield return Wait(0.8f);
            Check("paint 7: in building Tab opens the Build menu, and closes it", opened && !BuildMenu.IsOpen(p) && Flying(p),
                $"opened {opened}, still open {BuildMenu.IsOpen(p)}, flying {Flying(p)}");
            KitProbe.Window(p)?.Close();
        }

        // ------------------------------------------------------------------ clicks

        private IEnumerator PfClicks(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PfRowOfWalls(p, "paint 7, clicks", ready);
            if (!ready.Ok) yield break;
            var brush = PaintMode.BrushOf(p);
            bool logged = ClickLog.Entry.Value;
            Info("[paint] bypass: the hidden click log is switched on by a call, and the aim is moved by writing the camera's place in the frame of each press");
            try
            {
                ClickLog.Entry.Value = true;
                int lines = ClickLog.Lines, steps = Overlay.UndoCount(p);
                for (int up = 1; up <= 2; up++)
                {
                    if (up == 2)
                    {
                        yield return PtCell(p, 2);
                        yield return PfAim(p, 0);
                        lines = ClickLog.Lines;
                        steps = Overlay.UndoCount(p);
                    }
                    string colour = brush.Now().Colour;
                    yield return Frames(3);
                    for (int i = 0; i < PfWalls; i++)
                    {
                        PtPlace(p, PfFrom(i));
                        KitProbe.FlyPress(p, ModFlyButton.Use);
                        yield return Frames(1 + up);
                    }
                    yield return Wait(1f);
                    Check($"paint 7: ten quick clicks, {up} frame(s) up between, the aim moving with them: ten walls painted, ten undo steps",
                        PfPainted(colour) == PfWalls && Overlay.UndoCount(p) == steps + PfWalls,
                        $"{PfPainted(colour)} painted, {Overlay.UndoCount(p) - steps} steps; {PfRow()}");
                    if (up == 1)
                        Check("paint 7: the click log has a press and a release line for each", ClickLog.Lines - lines == 2 * PfWalls, $"{ClickLog.Lines - lines} lines");
                }

                // The same paint again: nothing changes, and it says so by sound and shake only.
                var bytes = RundBytes();
                int before = Overlay.UndoCount(p);
                var sounds = PfSoundsNow();
                var line = PtSession(p).Paint.Line;
                yield return PtClick(p);
                var got = PfSince(sounds);
                Check("paint 7: a second click on a wall with this paint changes nothing, one tick, no ding",
                    RundBytes().SequenceEqual(bytes) && Overlay.UndoCount(p) == before && Overlay.LastSkips.Same == 1 && got[0] == 0 && got[2] == 1
                    && PtSession(p).Paint.Line == line && PtSession(p).Paint.Hud?.SplashWhat == PaintDone.Nothing,
                    $"{PfSaid(got)}, same {Overlay.LastSkips.Same}, steps {Overlay.UndoCount(p) - before}, line '{PtSession(p).Paint.Line ?? "-"}'");
            }
            finally { ClickLog.Entry.Value = logged; }

            // The first click after the window closes, no wait.
            yield return PfAim(p, 2);
            var open = new Outcome();
            yield return PtOpenWindow(p, open);
            if (open.Ok)
            {
                KitProbe.Press(p, "Pink");
                for (float until = Time.unscaledTime + 3f; PaintWindow.IsOpen(p) && Time.unscaledTime < until;) yield return null;
                float closed = Time.unscaledTime;
                yield return Frames(2);
                KitProbe.FlyPress(p, ModFlyButton.Use);
                float after = Time.unscaledTime - closed;
                yield return Wait(0.8f);
                Check("paint 7: the first click right after the window closes paints", PtFront(PfId(2)) == brush.Now().Colour && after < 0.4f,
                    $"{PtFront(PfId(2))} for {brush.Now().Text}, pressed {after:F3} s after");
            }

            // The same after the dropper took a colour.
            yield return PtCell(p, 1);
            yield return PtCell(p, 0);
            yield return Wait(0.6f);
            KitProbe.FlyPress(p, ModFlyButton.Use);
            float took = Time.unscaledTime;
            yield return Frames(2);
            string taken = brush.Tool == PaintTool.Brush ? brush.Now().Colour : null, had = PtFront(PfId(3));
            PtPlace(p, PfFrom(3));
            yield return Frames(1);
            KitProbe.FlyPress(p, ModFlyButton.Use);
            float since = Time.unscaledTime - took;
            yield return Wait(0.8f);
            Check("paint 7: the first click right after the dropper took a colour paints", taken != null && taken != had && PtFront(PfId(3)) == taken && since < 0.4f,
                $"{PtFront(PfId(3))} for {taken ?? "-"} (had {had}), pressed {since:F3} s after, brush {brush.Now()?.Text ?? "-"}");

            // And after entering by the Build menu's chip.
            yield return PtBuildMode(p);
            yield return PtLook(p, new Vector3(PfX(4), 2f, -3f), new Vector3(PfX(4), 2f, 0f), "the chip's wall");
            yield return PfBare4(p);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            bool chip = PressChip("paint");
            for (float until = Time.unscaledTime + 3f; !PtPainting(p) && Time.unscaledTime < until;) yield return null;
            float entered = Time.unscaledTime;
            yield return Frames(3);
            KitProbe.FlyPress(p, ModFlyButton.Use);
            float waited = Time.unscaledTime - entered;
            yield return Wait(0.8f);
            string shown = PtPainting(p) ? brush.Now()?.Colour : null;
            Check("paint 7: the first click right after the Paint chip paints", chip && shown != null && PtFront(PfId(4)) == shown && waited < 0.4f,
                $"pressed {chip}, {PtFront(PfId(4)) ?? "-"} for {shown ?? "-"}, {waited:F3} s after");
        }

        // The wall under the chip click is bared first, so that the click can be seen.
        private IEnumerator PfBare4(ModPlayer p)
        {
            Info("[paint] bypass: the chip's wall has its paint taken off by Overlay.PaintAll");
            Overlay.PaintAll(new List<Overlay.PaintTarget> { new Overlay.PaintTarget { Id = PfId(4), Side = 1 } }, i => null, p);
            yield return Frames(3);
        }

        // ------------------------------------------------------------------ sounds and the splash

        private IEnumerator PfSounds(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PfRowOfWalls(p, "paint 7, sounds", ready);
            if (!ready.Ok) yield break;
            var brush = PaintMode.BrushOf(p);
            var hud = PtSession(p).Paint;

            var sounds = PfSoundsNow();
            float splash = PfSplashAt(p);
            yield return PtClick(p);
            var got = PfSince(sounds);
            Check("paint 7: one tile painted: one ding and a splash", got[0] == 1 && got[1] == 0 && got[2] == 0 && PfSplashAt(p) > splash
                && hud.Hud?.SplashWhat == PaintDone.On, $"{PfSaid(got)}, splash moved {PfSplashAt(p) > splash}");

            // A held sweep over the ten, half a second and more.
            yield return PtCell(p, 2);
            yield return PfAim(p, 0);
            yield return Frames(3);
            string colour = brush.Now().Colour;
            sounds = PfSoundsNow();
            float start = Time.unscaledTime;
            for (int i = 0; i < PfWalls; i++)
            {
                float until = Time.unscaledTime + 0.05f;
                int frames = 0;
                do
                {
                    PtPlace(p, PfFrom(i));
                    KitProbe.FlyPress(p, ModFlyButton.Use);
                    yield return null;
                }
                while (++frames < 3 || Time.unscaledTime < until);
            }
            float held = Time.unscaledTime - start;
            yield return Wait(0.8f);
            got = PfSince(sounds);
            int most = (int)(held / PaintRules.ConfirmGap) + 1;
            Check("paint 7: a sweep over ten tiles dings a few times, not once a tile", PfPainted(colour) == PfWalls && got[0] >= 2 && got[0] <= most
                    // Tiles that come slower than the gap may each ding.
                    && (got[0] < PfWalls || held >= PfWalls * PaintRules.ConfirmGap) && got[2] == 0,
                $"{PfSaid(got)} in {held:F2} s (at most {most}), {PfPainted(colour)} painted");

            // Take off, undo, redo.
            yield return PfAim(p, 0);
            sounds = PfSoundsNow();
            splash = PfSplashAt(p);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(0.8f);
            got = PfSince(sounds);
            Check("paint 7: taking paint off: the off sound and a splash going in", got[1] == 1 && got[0] == 0 && PfSplashAt(p) > splash
                && hud.Hud?.SplashWhat == PaintDone.Off, $"{PfSaid(got)}, {PtFront(PfId(0))}");
            sounds = PfSoundsNow();
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(0.8f);
            var undone = PfSince(sounds);
            yield return Tap(p, ModFlyButton.Redo);
            yield return Wait(0.8f);
            got = PfSince(sounds);
            Check("paint 7: undo sounds as paint off, redo as paint on", undone[1] == 1 && undone[0] == 0 && got[1] == 1 && got[0] == 1,
                $"after undo {PfSaid(undone)}; after redo {PfSaid(got)}");

            // The sky.
            yield return LookAt(p, CameraAt(p) + new Vector3(0f, 10f, -3f));
            yield return Wait(0.6f);
            sounds = PfSoundsNow();
            splash = PfSplashAt(p);
            yield return PtClick(p);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(0.5f);
            got = PfSince(sounds);
            Check("paint 7: a click at the sky: no sound, no splash", got.All(n => n == 0) && PfSplashAt(p) == splash, PfSaid(got));

            // A building at once: one ding for all of it, and the count in the ring.
            yield return PtBuildMode(p);
            yield return PtHouse("paint 7, the house", ready);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtCell(p, 1);
            yield return PtLook(p, new Vector3(-6f, 2f, -10f), new Vector3(-6f, 2f, -4f), "the building from outside");
            yield return PtStep(p, 2);
            yield return Wait(1f);
            sounds = PfSoundsNow();
            yield return Frames(3);
            KitProbe.FlyPress(p, ModFlyButton.Use);
            yield return Wait(0.1f);
            hud = PtSession(p).Paint;
            bool ring = hud.Hud?.Splash && hud.Hud.Splash.gameObject.activeInHierarchy;
            int count = hud.Hud?.SplashN ?? 0;
            yield return Shot("paint-pic-splash-building");
            yield return Wait(0.8f);
            got = PfSince(sounds);
            Check("paint 7: the whole building at once: one ding, one ring with the count", got[0] == 1 && got[1] == 0 && ring && count >= PtOutside.Length,
                $"{PfSaid(got)}, ring {ring}, count {count} for {PtOutside.Length} walls");

            var silent = (HashSet<string>)typeof(Overlay).Assembly.GetType("MapOverlay.GameFields")
                .GetField("Silent", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Check("paint 7: the game has the three paint sounds", !silent.Any(s => s.StartsWith("event:/UI/", StringComparison.Ordinal)),
                string.Join(", ", silent.ToArray()));
        }

        // ------------------------------------------------------------------ two-part things

        private CatalogueItem PfTwoPartChair() => RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 2.5f
            && i.Name.StartsWith("Chair", StringComparison.Ordinal) && Colours.Parts(i.Key) == 2 && ModWorldObjects.IsKnown(i.Key));

        private static string PfParts(MapOverlay.Paint paint) => paint == null ? "-" : $"{paint.Colour ?? "-"}+{paint.Colour2 ?? "-"}";

        private IEnumerator PfChair(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtHouse("paint 7, the chair", ready, false);
            if (!ready.Ok) yield break;
            var item = PfTwoPartChair();
            if (item == null) { Check("paint 7: the menu has a chair with two parts", false); yield break; }
            var id = new List<string>();
            Info("[paint] bypass: the chair is put down by BuildMode.Put");
            yield return PtThing(p, item, new Vector3(-4f, 0f, 0f), id);
            var live = id.Count == 1 ? RundLive(id[0]) : null;
            if (live == null) { Check("paint 7: the chair stands", false); yield break; }
            var at = Box(live.GameObject).center - _ptAt;
            Vector3 from = at + new Vector3(1f, 1.1f, -1.3f);
            yield return PtBuildMode(p);
            yield return PtLook(p, from, at, "the chair as it is");
            yield return PpShot("paint-pic-chair-before");

            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            PtFreshBar(p);
            var brush = PaintMode.BrushOf(p);
            yield return PtStep(p, 0);
            yield return PtCell(p, 1);
            yield return PtLook(p, from, at, "painting the chair");
            yield return Wait(0.6f);
            string colour = brush.Now().Colour;
            yield return PtClick(p);
            var rec = PtRec(id[0])?.Paint;
            Check($"paint 7: a plain paint paints both parts of {item.Name}", rec != null && rec.Colour == colour && rec.Colour2 == colour,
                $"{PfParts(rec)} for {colour}");

            // The dropper on it: one colour, not two the same.
            yield return PtCell(p, 2);
            yield return PtCell(p, 0);
            yield return Wait(0.8f);
            string shown = Overlay.ShownPaint(RundLive(id[0]), 0).Colour;
            yield return PtClick(p);
            var took = brush.Tool == PaintTool.Brush ? brush.Bar.Paints[brush.Cell] : null;
            Check("paint 7: the dropper on a thing of one colour in both parts takes a plain paint", took != null && took.Colour == MapOverlay.Paint.Plain(shown).Colour && took.Colour2 == null,
                $"{PfParts(took)}, shown {shown}");
            yield return PtBuildMode(p);
            yield return PtLook(p, from, at, "the painted chair");
            yield return PpShot("paint-pic-chair-after");

            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: a two-colour paint is put in the bar's first cell by a call");
            brush.Bar.Paints[0] = new MapOverlay.Paint(PtBlue, PtGreen);
            yield return PtCell(p, 1);
            yield return PtStep(p, 0);
            yield return PtLook(p, from, at, "two colours on the chair");
            yield return Wait(0.6f);
            yield return PtClick(p);
            rec = PtRec(id[0])?.Paint;
            Check("paint 7: a two-colour paint gives each part its own", rec != null && rec.Colour == PtBlue && rec.Colour2 == PtGreen, PfParts(rec));
            yield return PtBuildMode(p);
            yield return PtLook(p, from, at, "the chair in two colours");
            yield return PpShot("paint-pic-chair-two");
            PtFreshBar(p);
        }

        // A thing just put down takes paint only once it is fixed: the click paints, or says it isn't ready.
        private IEnumerator PfJustPut(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            yield return PtHouse("paint 7, just put", ready, false);
            if (!ready.Ok) yield break;
            var item = PfTwoPartChair();
            if (item == null) yield break;
            var to = new Vector3(-4f, 0f, 0f);
            yield return PtLook(p, to + new Vector3(0f, 2f, -2.5f), to + Vector3.up * 0.4f, "where the chair goes");
            var before = RunaIds();
            yield return RunaPick(p, item);
            var s = PtSession(p);
            if (s?.Held == null) { Check("paint 7: the chair is in the hand", false, RundWhy(p)); yield break; }
            Info("[paint] bypass: the chair is put by BuildMode.Put and Paint Mode entered by a call, with no wait between");
            BuildMode.Put(s, s.Held, _ptAt + to, Quaternion.identity);
            string id = null;
            for (float until = Time.unscaledTime + 3f; id == null && Time.unscaledTime < until;)
            {
                id = RunaIds().FirstOrDefault(i => !before.Contains(i));
                if (id == null) yield return null;
            }
            if (id == null) { Check("paint 7: the chair just put has a record", false); yield break; }
            PaintMode.Enter(s, false);
            yield return Frames(3);
            PtFreshBar(p);
            var brush = PaintMode.BrushOf(p);
            brush.Step = 0;
            yield return PtCell(p, 1);
            string colour = brush.Now().Colour;
            int frame = Time.frameCount, taps = 0, notReady = 0;
            // At the chair itself: a ray at the spot picked before it stood can pass between its legs.
            var live = RundLive(id);
            if (live != null)
            {
                var at = Box(live.GameObject).center - _ptAt;
                yield return PtLook(p, at + new Vector3(1f, 1.1f, -1.3f), at, "the chair just put");
            }
            string said = null;
            bool painted = false;
            for (float until = Time.unscaledTime + 8f; !painted && Time.unscaledTime < until;)
            {
                yield return Tap(p, ModFlyButton.Use);
                taps++;
                painted = PtFront(id) == colour;
                if (!painted && Overlay.LastSkips.NotReady > 0)
                {
                    notReady++;
                    said = PtSession(p).Paint.Line;
                }
            }
            var st = PtSession(p).Paint;
            Info($"[paint] 7 a chair just put: painted {painted} after {taps} tap(s), {Time.frameCount - frame} frames; {notReady} found it not ready; " +
                $"aimed '{st.Name}', why '{st.Why ?? "-"}', set {st.Set?.Targets.Count.ToString() ?? "-"}, record {PfParts(PtRec(id)?.Paint)}, holding {PtSession(p).Held != null}");
            Check("paint 7: a chair just put down is painted, and a click too early says so", painted
                && (notReady == 0 || said != null && said.EndsWith("isn't ready yet. Try again in a moment.", StringComparison.Ordinal)),
                $"{taps} tap(s), {notReady} not ready, line '{said ?? "-"}'");
            BuildMode.CameraOf(p)?.Stop();
        }
    }
}
