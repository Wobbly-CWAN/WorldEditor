// Paint Mode: the Build camera with a brush. What's painted and how much of it is MapOverlay's; the bar's rules are PaintRules'.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BepInEx.Configuration;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class PaintMode
    {
        internal const string PutDownFirst = "Put it down first, then paint.";
        internal const float LightSeconds = 1f, LightRange = 25f;
        internal const int LightMost = 40, LightLooked = 200;
        internal const float Rest = 0.12f;       // seconds the aim rests on a new thing before a room or building is worked out
        internal const double PreviewMs = 2.0;   // per player and frame, for showing colours
        internal const int OutlineMost = 300;    // live things outlined at most, nearest first
        private const float Again = 0.1f;        // a set is worked out at most this often: a sweep, or changes in a row
        private const float LookEvery = 0.25f;   // what's known of the aimed thing is read this often
        private const int EndsMost = 60;         // previews taken off in one frame
        private const float Near = 0.5f;         // a set isn't worked out again for an aim this near the last one
        private const int Players = 4;

        /// <summary>One player's painting.</summary>
        internal sealed class State
        {
            // The aimed thing and what's known of it.
            internal ModWorldObject Aimed;
            internal int Side;
            internal float AimedAt, LookedAt = float.MinValue;
            internal string Why, Name = "", Line;
            internal PaintKind Kind;
            internal bool Off;
            internal Paint Known;   // the colours it shows, for the dropper
            internal int? WindowAt;   // the frame the paint window was asked for: it opens in a later one
            internal float? ClickedAt;   // when the press the click log waits to see let go was made
            internal Confirm Confirmed = Confirm.Fresh;
            internal bool PressNew;      // the stroke's press hasn't painted its first set yet
            internal bool Kept;   // a later version's paint: the dropper leaves it

            // The aimed thing alone, the set of more than that worked out last, and the one that would be painted now.
            internal Overlay.PaintSet One, Full, Set;
            internal int FullStep, FullSide;
            internal ModWorldObject FullFor;
            internal Vector3 FullPoint;
            internal float WorkedAt = float.MinValue;

            internal readonly PaintPress Press = new PaintPress();
            internal PaintHud.View Hud;   // what's drawn in the view; null until shown
            internal bool NoRoom;         // the chosen step has no room here
            internal bool Outside;        // the chosen step paints the outside of the joined walls here
            internal OverlayStroke Stroke;
            internal string StrokeFirst;
            internal Overlay.PaintSet PaintedSet;
            internal readonly HashSet<string> Done = new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<ModWorldObject> DoneLive = new HashSet<ModWorldObject>();

            // The colours shown before the click.
            internal Overlay.PaintSet PreviewOf;
            internal int PreviewAt;
            internal Paint PreviewWith;
            internal readonly List<(ModWorldObject Live, int Side)> Queue = new List<(ModWorldObject, int)>();
            internal int ShownNext;
            internal readonly HashSet<ModWorldObject> Shown = new HashSet<ModWorldObject>();
            internal readonly List<ModWorldObject> Ending = new List<ModWorldObject>();

            internal Overlay.PaintSet OutlineOf;
            internal List<ModWorldObject> Outline, Lit;
            internal float LightUntil;

            // The dropper.
            internal Color32? Seen, Got;
            internal float ReadAt;
            internal int ReadNo;   // an answer for a read that was forgotten counts for nothing
            internal bool Reading, Pressed;
        }

        internal static FrameSum Cost;
        internal static void ResetCost() => Cost = default;

        private static readonly Brush[] Brushes = new Brush[Players];
        private static readonly ConfigEntry<string>[] Saved = new ConfigEntry<string>[Players];
        private static readonly Stopwatch Watch = new Stopwatch(), Previewing = new Stopwatch();
        private static bool Ours;   // our own painting is under way: the sets stay right through it

        internal static void Init(ConfigFile config)
        {
            for (int i = 0; i < Players; i++)
            {
                Saved[i] = config.Bind("Build menu", "Player " + (i + 1) + " paints", "",
                    new ConfigDescription("This player's paint bar.", null, new BuildMenu.ConfigurationManagerAttributes { Browsable = false }));
                Brushes[i] = new Brush(PaintBar.From(Saved[i].Value));
            }
            ClickLog.Init(config);
        }

        internal static int IndexOf(ModPlayer p) => Mathf.Clamp(p.LocalIndex, 0, Players - 1);

        internal static Brush BrushOf(ModPlayer p) => Brushes[IndexOf(p)];

        internal static void Save(int index)
        {
            var entry = Saved[index];
            string text = Brushes[index].Bar.Text;
            if (entry.Value != text) entry.Value = text;
        }

        /// <summary>The Build menu's Paint chip; the menu has closed itself.</summary>
        internal static void FromBuilding(ModPlayer p)
        {
            var s = BuildMode.SessionOf(p);
            if (s == null || s.Painting) return;
            if (!BuildMode.CanPaintNow(s)) BuildMode.Say(p, PutDownFirst);
            else Enter(s, true);
        }

        internal static void Enter(BuildMode.Session s, bool fromBuild)
        {
            var st = s.Paint;
            Forget(st);
            s.Painting = true;
            s.PaintFromBuild = fromBuild;
            s.MenuAt = null;
            s.Wanted = null;
            s.LetGo = Time.unscaledTime;
            var brush = BrushOf(s.Player);
            brush.Step = 0;
            if (brush.At == 0) brush.Home();
            Linking.Show(s, null, null, null, null);   // Build Mode's outline and lines go
            st.Lit = LitNear(s.Camera.Aim.origin);
            st.LightUntil = Time.unscaledTime + LightSeconds;
        }

        // What can be painted round the camera: lit up for a moment on the way in.
        private static List<ModWorldObject> LitNear(Vector3 from)
        {
            var lit = new List<ModWorldObject>();
            var near = ModWorldObjects.All.Where(o => o.IsValid)
                .Select(o => (Thing: o, Far: (o.GameObject.transform.position - from).sqrMagnitude))
                .Where(o => o.Far <= LightRange * LightRange).OrderBy(o => o.Far).Take(LightLooked);
            foreach (var (o, _) in near)
            {
                if (Overlay.ColourParts(o) == 0 || Overlay.WhyLocked(o) != null) continue;
                lit.Add(o);
                if (lit.Count == LightMost) break;
            }
            return lit;
        }

        internal static void ToBuilding(BuildMode.Session s)
        {
            Drop(s);
            PaintHud.Remove(s.Paint);
            s.Painting = false;
            s.LetGo = Time.unscaledTime;
        }

        /// <summary>The stroke ends, and no preview and no outline stays. Safe to call twice, and for one who isn't painting.</summary>
        internal static void Drop(BuildMode.Session s)
        {
            if (!s.Painting) return;
            var st = s.Paint;
            PaintHud.Hide(st);
            st.Press.Spend();   // a click that's still held doesn't go on painting
            st.WindowAt = null;
            st.ClickedAt = null;
            EndStroke(st);
            EndLooks(st);
            st.Lit = null;
            st.LightUntil = 0f;
            ModWorldObjects.Highlight(s.Player, null);
            ForgetRead(st);
            ModHints.SetSwatch(Plugin.Instance, s.Player, null);
            st.One = st.Full = st.Set = null;
        }

        /// <summary>Out of Paint Mode, however the camera goes on. Never throws: the camera must still be let go of.</summary>
        internal static void Leave(BuildMode.Session s)
        {
            if (!s.Painting) return;
            try { PaintWindow.Close(s.Player); }
            catch (Exception e) { Plugin.L.LogError("Closing the paint window failed: " + e); }
            try { Drop(s); }
            catch (Exception e) { Plugin.L.LogError("Ending painting failed: " + e); }
            PaintHud.Remove(s.Paint);
            s.Painting = false;
        }

        /// <summary>Something in the world changed, maybe by another hand: what was worked out may be wrong.</summary>
        internal static void Changed()
        {
            if (Ours) return;
            foreach (var s in BuildMode.All)
            {
                var st = s.Paint;
                st.One = st.Full = null;
                st.LookedAt = float.MinValue;
            }
        }

        private static void Forget(State st)
        {
            st.Press.Spend();
            st.WindowAt = null;
            st.ClickedAt = null;
            st.Aimed = null;
            st.Side = 0;
            st.LookedAt = st.WorkedAt = float.MinValue;
            st.Why = st.Line = null;
            st.Outside = false;
            st.Name = "";
            st.Kind = PaintKind.Thing;
            st.Off = false;
            st.One = st.Full = st.Set = null;
        }

        // ------------------------------------------------------------------ a frame

        internal static void Step(BuildMode.Session s)
        {
            Watch.Restart();
            Frame(s);
            Cost.Add(Time.frameCount, Watch.Elapsed.TotalMilliseconds);
        }

        private static void Frame(BuildMode.Session s)
        {
            var st = s.Paint;
            var camera = s.Camera;
            var p = s.Player;
            var brush = BrushOf(p);
            float now = Time.unscaledTime;
            // Under the paint window the buttons are the window's.
            if (PaintWindow.IsOpen(p))
            {
                Drop(s);
                ModHints.Clear(Plugin.Instance, p);
                return;
            }
            // A frame after it was asked for: the toolkit would close a window on the Tab that opened it.
            if (st.WindowAt is int asked && Time.frameCount > asked)
            {
                st.WindowAt = null;
                if (st.Stroke == null)
                {
                    Drop(s);
                    PaintWindow.Open(s);
                    return;
                }
            }
            if (camera.AtRange) BuildMode.Say(p, BuildMode.LeashLine);
            bool soon = Presses.TooSoon(s.LetGo, now);

            if (!soon && camera.Pressed(ModFlyButton.Back))
            {
                if (brush.Tool == PaintTool.Dropper)
                {
                    brush.Home();
                    s.LetGo = now;
                    soon = true;
                    LeaveDropper(s);
                }
                else if (s.PaintFromBuild)
                {
                    ToBuilding(s);
                    return;
                }
                else
                {
                    Leave(s);
                    camera.Stop();
                    return;
                }
            }

            if (st.Stroke == null && st.WindowAt == null && MenuKeys.Pressed(camera)) st.WindowAt = Time.frameCount;

            if (st.Stroke == null)
            {
                string said = null;
                if (camera.Pressed(ModFlyButton.Undo)) { said = BuildMode.TakeBack(s, true); Changed(); }
                else if (camera.Pressed(ModFlyButton.Redo)) { said = BuildMode.TakeBack(s, false); Changed(); }
                if (said != null && said.StartsWith("Undone: ", StringComparison.Ordinal)) Done(s, PaintDone.Off, 1, null);
                else if (said != null && said.StartsWith("Redone: ", StringComparison.Ordinal)) Done(s, PaintDone.On, 1, null);
            }

            int at = brush.At;
            int turn = PaintRules.BarTurn(camera.Pressed(ModFlyButton.TurnRight), camera.Wheeled(ModFlyButton.TurnRight),
                camera.Pressed(ModFlyButton.TurnLeft), camera.Wheeled(ModFlyButton.TurnLeft));
            if (turn != 0) brush.Turn(turn);
            if (brush.At != at)
            {
                if (at == 0) LeaveDropper(s);
                else ForgetRead(st);
            }

            if (camera.Pressed(ModFlyButton.Extra1) && brush.Tool == PaintTool.Brush && st.Stroke == null)
            {
                string no = brush.Pin(brush.Cell);
                if (no != null) BuildMode.Say(p, no);
                else Save(IndexOf(p));
            }

            var o = Look(s, now);
            int steps = Overlay.StepsOf(st.Kind);
            int way = camera.Pressed(ModFlyButton.Raise) ? 1 : camera.Pressed(ModFlyButton.Lower) ? -1 : 0;
            if (way != 0 && steps > 1)
            {
                int was = PaintRules.Shown(brush.Step, steps);
                if (brush.StepTo(way, steps) != was) st.Line = null;
            }
            int step = PaintRules.Shown(brush.Step, steps);

            if (brush.Tool == PaintTool.Dropper)
            {
                Dropper(s, now, soon);
                return;
            }

            st.Set = SetFor(s, o, step, now);
            Outline(s, o, now);
            Colour(s, brush);
            Click(s, brush, step);
            Hints(s, brush, o, step, steps);
        }

        // What the middle of the view is on. What's known of it is read when the aim moves to it, not in every frame.
        private static ModWorldObject Look(BuildMode.Session s, float now)
        {
            var st = s.Paint;
            var eye = s.Camera.Aim;
            var o = ModWorldObjects.At(eye, Aim.Range);
            if (o != null && !o.IsValid) o = null;
            int side = o == null ? 0 : Overlay.SideSeen(o, eye.origin);
            if (o != st.Aimed || side != st.Side)
            {
                st.Aimed = o;
                st.Side = side;
                st.AimedAt = now;
                st.One = null;
                st.Line = null;
                st.LookedAt = float.MinValue;
            }
            if (o == null)
            {
                st.Why = null;
                st.Kind = PaintKind.Thing;
                st.Name = "";
                st.Off = false;
                st.Known = null;
                st.Kept = false;
            }
            else if (now - st.LookedAt >= LookEvery)
            {
                st.LookedAt = now;
                st.Why = Overlay.WhyNotPaint(o, s.Player);
                st.Kind = Overlay.KindOf(o);
                st.Name = Overlay.NameOf(o);
                st.Off = !Overlay.PaintOf(o, side).IsNone;
                var shown = Overlay.ColourParts(o) > 0 ? Overlay.ShownPaint(o, side) : null;
                st.Kept = Overlay.UnshownPaint(o, side);
                st.Known = st.Kept || shown?.Colour == null ? null : shown;
            }
            return o;
        }

        // What a click would paint now: the step's set once it's worked out, the aimed thing alone until then.
        private static Overlay.PaintSet SetFor(BuildMode.Session s, ModWorldObject o, int step, float now)
        {
            var st = s.Paint;
            st.NoRoom = false;
            if (o == null || st.Why != null) return null;
            var camera = s.Camera;
            var eye = camera.Aim.origin;
            if (st.One == null) st.One = Overlay.TargetsOf(o, 0, eye, o.GameObject.transform.position, s.Player);
            if (step == 0) return st.One;

            var point = o.GameObject.transform.position;
            if ((st.Kind == PaintKind.Wall || st.Kind == PaintKind.Floor) && ModWorldObjects.Surface(camera.Aim, Aim.Range, out var hit, out _))
                point = hit;
            var full = st.Full;
            if (full != null && !Right(st, o, step, point)) full = null;
            if (full == null)
            {
                // A press is answered at once: a click paints what the step says.
                bool press = camera.Pressed(ModFlyButton.Use) || camera.Pressed(ModFlyButton.Delete);
                // While a stroke is on the aim needn't rest.
                if (!press && (now - st.WorkedAt < Again || st.Stroke == null && now - st.AimedAt < Rest)) return st.One;
                full = st.Full = Overlay.TargetsOf(o, step, eye, point, s.Player);
                st.FullFor = o;
                st.FullSide = st.Side;
                st.FullStep = step;
                st.FullPoint = point;
                st.WorkedAt = now;
            }
            st.Line = full.Why;
            st.NoRoom = full.Why != null;
            st.Outside = full.Outside;
            // No room there: this thing alone, and why.
            return full.Why == null ? full : st.One;
        }

        // The set worked out before still counts: the aim sweeps along one room, or stays on what it was worked out for.
        private static bool Right(State st, ModWorldObject o, int step, Vector3 point)
        {
            if (st.FullStep != step) return false;
            var full = st.Full;
            bool same = st.FullFor == o && st.FullSide == st.Side;
            if (same && (point - st.FullPoint).sqrMagnitude < Near * Near) return true;
            if (!same)
            {
                if (full.Why != null || !full.Has.Contains(o)) return false;
                bool held = false;
                foreach (var t in full.Targets)
                    if (t.Live == o && t.Side == st.Side) { held = true; break; }
                if (!held) return false;
            }
            return full.Covers(o, st.Side, point);
        }

        // ------------------------------------------------------------------ before the click

        private static void Outline(BuildMode.Session s, ModWorldObject o, float now)
        {
            var st = s.Paint;
            if (st.Set != st.OutlineOf)
            {
                st.OutlineOf = st.Set;
                st.Outline = null;
                if (st.Set != null)
                {
                    st.Outline = new List<ModWorldObject>(st.Set.Live);
                    st.Outline.RemoveAll(Gone);
                    if (st.Outline.Count > OutlineMost)
                    {
                        var eye = s.Camera.Aim.origin;
                        st.Outline = st.Outline.OrderBy(t => (t.GameObject.transform.position - eye).sqrMagnitude).Take(OutlineMost).ToList();
                    }
                }
            }
            else st.Outline?.RemoveAll(Gone);
            if (now < st.LightUntil && o == null)
            {
                st.Lit.RemoveAll(Gone);
                ModWorldObjects.Highlight(s.Player, st.Lit, null);
            }
            else if (st.Outline != null) ModWorldObjects.Highlight(s.Player, st.Outline, null);
            else ModWorldObjects.Highlight(s.Player, null);
        }

        private static readonly Predicate<ModWorldObject> Gone = o => !o.IsValid;

        // The brush's paint on everything the click would paint, a little each frame.
        private static void Colour(BuildMode.Session s, Brush brush)
        {
            var st = s.Paint;
            var with = brush.Tool == PaintTool.Brush ? brush.Bar.Paints[brush.Cell] : null;
            if (st.Set != st.PreviewOf || brush.At != st.PreviewAt || !Equals(with, st.PreviewWith))
            {
                st.PreviewOf = st.Set;
                st.PreviewAt = brush.At;
                st.PreviewWith = with;
                Queue(st);
            }
            for (int n = 0; n < EndsMost && st.Ending.Count > 0; n++)
            {
                var o = st.Ending[st.Ending.Count - 1];
                st.Ending.RemoveAt(st.Ending.Count - 1);
                Overlay.EndPreview(o);
            }
            if (st.Ending.Count > 0) return;
            Previewing.Restart();
            while (st.ShownNext < st.Queue.Count && Previewing.Elapsed.TotalMilliseconds < PreviewMs)
            {
                var (o, side) = st.Queue[st.ShownNext++];
                if (!o.IsValid || st.Stroke != null && st.DoneLive.Contains(o) || Overlay.WhyNotPaint(o, s.Player) != null) continue;
                Overlay.PreviewPaint(o, MapOverlay.Paint.On(brush.Now(), Overlay.PaintOf(o, side), Overlay.ColourParts(o)), side);
                st.Shown.Add(o);
            }
        }

        // The set's live things, each once: a wall with both its sides in the set is shown on both (side 0).
        private static void Queue(State st)
        {
            var set = st.Set;
            foreach (var o in st.Shown)
                if (set == null || !set.Has.Contains(o)) st.Ending.Add(o);
            foreach (var o in st.Ending) st.Shown.Remove(o);
            st.Queue.Clear();
            st.ShownNext = 0;
            if (set == null) return;
            var placed = new Dictionary<ModWorldObject, int>();
            for (int i = 0; i < set.Targets.Count; i++)
            {
                var t = set.Targets[i];
                if (t.Live == null || !t.Live.IsValid) continue;
                if (!placed.TryGetValue(t.Live, out int at))
                {
                    placed[t.Live] = st.Queue.Count;
                    st.Queue.Add((t.Live, t.Side));
                }
                else if (st.Queue[at].Side != t.Side) st.Queue[at] = (t.Live, 0);
            }
        }

        // Every preview and the outline go at once.
        private static void EndLooks(State st)
        {
            var shown = st.Shown.Concat(st.Ending).ToList();
            st.Shown.Clear();
            st.Ending.Clear();
            bool warned = false;
            foreach (var o in shown)
            {
                try { Overlay.EndPreview(o); }
                catch (Exception e)
                {
                    if (!warned) Plugin.L.LogWarning("Paint Mode: taking a preview off failed: " + e);
                    warned = true;
                }
            }
            st.Queue.Clear();
            st.ShownNext = 0;
            st.PreviewOf = st.OutlineOf = null;
            st.PreviewWith = null;
            st.Outline = null;
        }

        // ------------------------------------------------------------------ painting

        // No wait after a choice here: the press that chose is spent (PaintPress), and a new one is a new one.
        private static void Click(BuildMode.Session s, Brush brush, int step)
        {
            var st = s.Paint;
            var camera = s.Camera;
            var p = s.Player;
            bool pressed = camera.Pressed(ModFlyButton.Use);
            bool down = pressed || camera.HeldFor(ModFlyButton.Use) > 0f;
            bool on = st.Press.Step(pressed, down), had = st.Stroke != null;
            var swept = (Todo: 0, Changed: 0);
            if (!on) EndStroke(st);
            else
            {
                if (pressed && st.Why != null) st.Line = st.Why;
                if (st.Set != null)
                {
                    if (st.Stroke == null)
                    {
                        st.Stroke = Overlay.BeginStroke(p);
                        st.StrokeFirst = st.Name;
                        st.Done.Clear();
                        st.DoneLive.Clear();
                        st.PaintedSet = null;
                        st.PressNew = true;
                    }
                    if (st.Stroke != null && st.PaintedSet != st.Set) swept = Sweep(s, brush);
                }
            }
            if (ClickLog.On) LogClick(s, pressed, down, on, had, step, swept);
            if (st.Stroke == null && st.Set != null && camera.Pressed(ModFlyButton.Delete)) TakeOff(s);
        }

        // One line for each press and one for its release: what the press found and what came of it.
        private static void LogClick(BuildMode.Session s, bool pressed, bool down, bool on, bool had, int step, (int Todo, int Changed) swept)
        {
            var st = s.Paint;
            float now = Time.unscaledTime;
            if (pressed)
            {
                st.ClickedAt = now;
                var skips = swept.Todo > 0 ? Overlay.LastSkips : default;
                string stroke = st.Stroke == null ? "none" : had ? "old" : "new";
                ClickLog.Line($"f={Time.frameCount} dt={Time.unscaledDeltaTime * 1000f:F0} soon={Presses.TooSoon(s.LetGo, now)} on={on} " +
                    $"aimed={(st.Name.Length > 0 ? st.Name : "-")} why={st.Why ?? "-"} step={step} set={st.Set?.Targets.Count.ToString() ?? "-"} " +
                    $"stroke={stroke} todo={swept.Todo} changed={swept.Changed} skips={skips.Same}/{skips.NotReady}/{skips.Other}");
            }
            else if (!down && st.ClickedAt is float at)
            {
                st.ClickedAt = null;
                ClickLog.Line($"up f={Time.frameCount} held={(now - at) * 1000f:F0}");
            }
        }

        // What of the set this stroke hasn't painted yet: each thing once per stroke, a wall's side by itself.
        private static (int Todo, int Changed) Sweep(BuildMode.Session s, Brush brush)
        {
            var st = s.Paint;
            bool first = st.PaintedSet == null;   // the press's first
            st.PaintedSet = st.Set;
            var todo = new List<Overlay.PaintTarget>();
            foreach (var t in st.Set.Targets)
            {
                string side = t.Side > 0 ? "+" : t.Side < 0 ? "-" : "";
                string byRecord = t.Id == null ? null : t.Id + side;
                // A game's own thing gets its record with the first paint: it's known by its object too.
                string byObject = t.Live != null && t.Live.IsValid ? "o" + t.Live.GameObject.GetInstanceID() + side : null;
                if (byRecord != null && st.Done.Contains(byRecord) || byObject != null && st.Done.Contains(byObject)) continue;
                if (byRecord != null) st.Done.Add(byRecord);
                if (byObject != null)
                {
                    st.Done.Add(byObject);
                    st.DoneLive.Add(t.Live);
                }
                todo.Add(t);
            }
            bool pressNew = st.PressNew;
            st.PressNew = false;
            if (todo.Count == 0)
            {
                if (pressNew) Done(s, PaintDone.Nothing, 0, null);
                return (0, 0);
            }
            int changed = 0;
            Ours = true;
            try
            {
                using (Overlay.StrokeStep(st.Stroke)) changed = Overlay.PaintAll(todo, i => brush.Now(), s.Player);
            }
            finally { Ours = false; }
            if (changed > 0) Done(s, PaintDone.On, changed, brush.Now());
            else if (pressNew) Done(s, PaintDone.Nothing, 0, null);
            if (changed <= 0)
            {
                // A thing just put down takes paint a moment later: said, or the click looks lost.
                if (first && Overlay.LastSkips.NotReady > 0) st.Line = st.Name + " isn't ready yet. Try again in a moment.";
                return (todo.Count, 0);
            }
            brush.Painted(changed);
            st.LookedAt = float.MinValue;
            return (todo.Count, changed);
        }

        // One press, no sweep.
        private static void TakeOff(BuildMode.Session s)
        {
            var st = s.Paint;
            var stroke = Overlay.BeginStroke(s.Player);
            if (stroke == null) return;
            Ours = true;
            int changed = 0;
            try
            {
                using (Overlay.StrokeStep(stroke)) changed = Overlay.PaintAll(st.Set.Targets, i => null, s.Player);
            }
            finally { Ours = false; }
            Done(s, changed > 0 ? PaintDone.Off : PaintDone.Nothing, changed, null);
            string name = st.Name;
            Overlay.EndStroke(stroke, n => PaintRules.StrokeName(n, name, true));
            st.LookedAt = float.MinValue;
        }

        // The sound and the splash at the aim. A held sweep doesn't give one for every tile.
        private static void Done(BuildMode.Session s, PaintDone what, int count, Paint paint)
        {
            var st = s.Paint;
            if (what != PaintDone.Nothing && !st.Confirmed.Due(Time.unscaledTime, PaintRules.ConfirmGap)) return;
            Overlay.PaintSound((int)what, s.Camera.Aim.origin);
            PaintHud.Splash(st, what, count, paint?.Colour);
        }

        private static void EndStroke(State st)
        {
            if (st.Stroke == null) return;
            var stroke = st.Stroke;
            string first = st.StrokeFirst;
            st.Stroke = null;
            st.PaintedSet = null;
            st.Done.Clear();
            st.DoneLive.Clear();
            Overlay.EndStroke(stroke, n => PaintRules.StrokeName(n, first, false));
        }

        // ------------------------------------------------------------------ the dropper

        private static void ForgetRead(State st)
        {
            st.ReadNo++;
            st.Seen = st.Got = null;
            st.Reading = st.Pressed = false;
        }

        private static void LeaveDropper(BuildMode.Session s)
        {
            s.Paint.Press.Spend();   // the click that took a colour, or one held on the way out
            ForgetRead(s.Paint);
            ModHints.SetSwatch(Plugin.Instance, s.Player, null);
        }

        // The logic of Build Mode's eyedropper: a thing we know says its colour, anything else is read off the screen.
        private static void Dropper(BuildMode.Session s, float now, bool soon)
        {
            var st = s.Paint;
            var camera = s.Camera;
            var p = s.Player;
            // An outline or a preview would be read with the colour.
            EndStroke(st);
            EndLooks(st);
            st.Set = null;
            st.LightUntil = 0f;
            ModWorldObjects.Highlight(p, null);

            var known = st.Known;
            if (known != null || st.Kept) st.Pressed = false;   // the aim moved onto a known thing before the read came
            Color32? seen = known != null ? Parse(known.Colour) : st.Kept ? null : st.Seen;
            ModHints.Set(Plugin.Instance, p, PaintHud.Works ? "" : st.Name, DropperHints, true);
            ModHints.SetSwatch(Plugin.Instance, p, seen);
            PaintHud.Show(s, BrushOf(p), PaintKind.Thing, 1, 0, false, false, st.Name, false, false);

            // Not read off the screen either: what shows there isn't its paint.
            if (st.Kept)
            {
                if (!soon && camera.Pressed(ModFlyButton.Use)) BuildMode.Say(p, PaintRules.Keeps(st.Name));
                return;
            }

            var take = st.Pressed && st.Got is Color32 got ? MapOverlay.Paint.Plain(Hex(got)) : null;
            if (!soon && camera.Pressed(ModFlyButton.Use) && !st.Pressed)
            {
                if (known != null) take = known;
                else
                {
                    st.Pressed = true;
                    st.Got = null;
                }
            }
            if (known == null && !st.Reading && (st.Pressed ? st.Got == null : now >= st.ReadAt)) Read(p, st);
            if (take == null) return;
            BrushOf(p).Took(take);
            LeaveDropper(s);
            s.LetGo = now;
            Save(IndexOf(p));
        }

        private static void Read(ModPlayer player, State st)
        {
            st.Reading = true;
            st.ReadAt = Time.unscaledTime + BuildMode.ReadEvery;
            bool pressed = st.Pressed;   // one asked for before the press isn't the press's
            int no = st.ReadNo;
            ScreenColour.Read(player, colour =>
            {
                if (no != st.ReadNo) return;
                st.Reading = false;
                if (colour == null)
                {
                    if (pressed) st.Pressed = false;   // nothing to take: press again
                    return;
                }
                st.Seen = colour;
                if (pressed) st.Got = colour;
            });
        }

        private static string Hex(Color32 c) => ColourText.Hex(c.r, c.g, c.b);

        private static Color32? Parse(string colour)
        {
            int rgb = Colours.Rgb(colour);
            return rgb < 0 ? (Color32?)null : new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        // ------------------------------------------------------------------ the hints

        private static readonly ModHint[] DropperHints =
        {
            new ModHint(ModFlyButton.Use, "Take this colour"), new ModHint(ModFlyButton.Back, "Back"),
        };

        private static readonly Dictionary<(bool, PaintKind, int, int, bool, bool, bool, PaintTool, bool), ModHint[]> Made =
            new Dictionary<(bool, PaintKind, int, int, bool, bool, bool, PaintTool, bool), ModHint[]>();

        private static void Hints(BuildMode.Session s, Brush brush, ModWorldObject o, int step, int steps)
        {
            var st = s.Paint;
            string name = st.Line ?? (o == null ? "" : st.Why ?? st.Name);
            bool can = o != null && st.Why == null;
            bool pinned = brush.Tool == PaintTool.Brush && brush.Bar.Pinned[brush.Cell];
            bool outside = can && st.Outside && st.Kind == PaintKind.Wall && step == 1;
            var key = (can, can ? st.Kind : PaintKind.Thing, can ? step : 0, can ? steps : 1, can && st.Off, s.PaintFromBuild, pinned, brush.Tool, outside);
            if (!Made.TryGetValue(key, out var hints)) Made[key] = hints = Build(key);
            // The hud writes the name; without it the hint line does.
            ModHints.Set(Plugin.Instance, s.Player, PaintHud.Works ? "" : name, hints, true);
            PaintHud.Show(s, brush, st.Kind, steps, step, st.NoRoom, outside, name, o != null, can);
        }

        private static ModHint[] Build((bool Can, PaintKind Kind, int Step, int Steps, bool Off, bool FromBuild, bool Pinned, PaintTool Tool, bool Outside) k)
        {
            var hints = new List<ModHint>();
            if (k.Can) hints.Add(new ModHint(ModFlyButton.Use, "Paint"));
            hints.Add(new ModHint(ModFlyButton.TurnLeft, ""));
            hints.Add(new ModHint(ModFlyButton.TurnRight, "Next paint"));
            if (k.Tool == PaintTool.Brush) hints.Add(new ModHint(ModFlyButton.Extra1, k.Pinned ? "Unpin" : "Pin"));
            if (k.Steps > 1)
            {
                hints.Add(new ModHint(ModFlyButton.Lower, ""));
                hints.Add(new ModHint(ModFlyButton.Raise, PaintRules.StepName(k.Kind, k.Step, k.Outside)));
            }
            if (k.Off) hints.Add(new ModHint(ModFlyButton.Delete, "Take paint off"));
            hints.Add(new ModHint(MenuKeys.Open, "All paints"));
            hints.Add(new ModHint(ModFlyButton.Back, k.FromBuild ? "Back to building" : "Leave"));
            return hints.ToArray();
        }
    }
}
