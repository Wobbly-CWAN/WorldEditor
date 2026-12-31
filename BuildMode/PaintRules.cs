// Paint Mode's rules: the bar, the brush and the words. No Unity or game types: the offline tests compile it.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;

namespace BuildModeMod
{
    /// <summary>
    /// The bar's paints: the pinned ones together at the left, then the others. A new paint takes the place of the unpinned
    /// one used longest ago; nothing but pinning and unpinning moves a cell.
    /// </summary>
    internal sealed class PaintBar
    {
        internal const int Size = 10, MostPins = Size - 2;
        internal const string PinsFull = "The bar needs two free places. Unpin one first.";
        internal static readonly string[] Start =
            { "#e85656", "#ee9650", "#f0ce54", "#82d65a", "#54d6c8", "#569ae8", "#ac68e8", "#f678ac", "#ffffff", "#784c28" };

        internal readonly Paint[] Paints = new Paint[Size];
        internal readonly bool[] Pinned = new bool[Size];
        internal readonly long[] Used = new long[Size];   // a counter's value at the last use; 0: never
        private long _used;

        /// <summary>The cell that holds it; -1 for none.</summary>
        internal int IndexOf(Paint p) => Array.IndexOf(Paints, p);

        internal void Touch(int cell) => Used[cell] = ++_used;

        /// <summary>The cell the paint is in: where it already was, else in place of the unpinned one used longest ago.
        /// <paramref name="keep"/> is a cell it never takes; -1 for none.</summary>
        internal int Take(Paint p, int keep = -1)
        {
            int at = IndexOf(p);
            if (at < 0)
            {
                for (int i = 0; i < Size; i++)
                    if (i != keep && !Pinned[i] && (at < 0 || Used[i] < Used[at])) at = i;
                Paints[at] = p;
            }
            Touch(at);
            return at;
        }

        private bool Full => Pinned.Count(p => p) >= MostPins;

        /// <summary>
        /// Pins or unpins the paint without choosing it; one that isn't in the bar goes in first, never in place of
        /// <paramref name="brush"/>'s cell. The line to say when no more can be pinned: then the bar is left as it was.
        /// </summary>
        internal string PinPaint(Paint p, int brush)
        {
            int at = IndexOf(p);
            if (at < 0)
            {
                if (Full) return PinsFull;
                at = Take(p, brush);
            }
            return Pin(at);
        }

        /// <summary>
        /// Pins or unpins the cell; the line to say when no more can be pinned, else null. A pinned one moves to the end of
        /// the pinned group, an unpinned one to the first place after it; the others keep their order.
        /// </summary>
        internal string Pin(int cell)
        {
            if (!Pinned[cell] && Full) return PinsFull;
            bool pin = !Pinned[cell];
            Pinned[cell] = pin;
            int to = Pinned.Count(p => p) - (pin ? 1 : 0);
            for (int i = cell; i > to; i--) Swap(i, i - 1);
            for (int i = cell; i < to; i++) Swap(i, i + 1);
            return null;
        }

        private void Swap(int a, int b)
        {
            (Paints[a], Paints[b]) = (Paints[b], Paints[a]);
            (Pinned[a], Pinned[b]) = (Pinned[b], Pinned[a]);
            (Used[a], Used[b]) = (Used[b], Used[a]);
        }

        /// <summary>The cells in their places, joined with ","; a pinned one starts with "*".</summary>
        internal string Text => string.Join(",", Paints.Select((p, i) => (Pinned[i] ? "*" : "") + p.Text));

        /// <summary>Never null: what's missing or can't be read is filled from <see cref="Start"/>.</summary>
        internal static PaintBar From(string text)
        {
            var bar = new PaintBar();
            var fields = (text ?? "").Split(',');
            int pins = 0;
            for (int i = 0; i < Size && i < fields.Length; i++)
            {
                bool pinned = fields[i].StartsWith("*", StringComparison.Ordinal);
                var paint = Paint.Parse(pinned ? fields[i].Substring(1) : fields[i]);
                if (paint.IsNone && paint.Rest == null) continue;
                bar.Paints[i] = paint;
                bar.Pinned[i] = pinned && pins++ < MostPins;
            }
            int next = 0;
            for (int i = 0; i < Size; i++)
            {
                if (bar.Paints[i] != null) continue;
                while (bar.IndexOf(Paint.Plain(Start[next])) >= 0) next++;
                bar.Paints[i] = Paint.Plain(Start[next]);
            }
            // A bar saved with its pins apart: they stand together from now on.
            for (int i = 0, to = 0; i < Size; i++)
            {
                if (!bar.Pinned[i]) continue;
                for (int j = i; j > to; j--) bar.Swap(j, j - 1);
                to++;
            }
            return bar;
        }
    }

    internal enum PaintTool { Brush, Dropper }

    /// <summary>What one player paints with.</summary>
    internal sealed class Brush
    {
        private const int Tools = 1;   // the dropper stands before the bar's cells

        internal readonly PaintBar Bar;
        internal int At = Tools;   // 0 the dropper, then the bar's cells
        internal int Step;         // how much: 0, 1, 2

        internal Brush(PaintBar bar)
        {
            Bar = bar;
            Home();
        }

        /// <summary>The bar's first paint that can be shown; the dropper, which paints nothing, when none can.</summary>
        internal void Home()
        {
            int cell = Array.FindIndex(Bar.Paints, p => !p.Unshown);
            At = cell < 0 ? 0 : Tools + cell;
        }

        /// <summary>Pins or unpins a cell; the brush stays on its paint.</summary>
        internal string Pin(int cell) => Following(() => Bar.Pin(cell));

        /// <summary><see cref="PaintBar.PinPaint"/>; the brush stays on its paint.</summary>
        internal string PinPaint(Paint p) => Following(() => Bar.PinPaint(p, Cell));

        private string Following(Func<string> move)
        {
            var held = Cell >= 0 ? Bar.Paints[Cell] : null;
            string no = move();
            if (held != null) At = Tools + Array.FindIndex(Bar.Paints, p => ReferenceEquals(p, held));
            return no;
        }

        internal PaintTool Tool => At == 0 ? PaintTool.Dropper : PaintTool.Brush;

        /// <summary>The bar's cell that's chosen; -1 with the dropper.</summary>
        internal int Cell => At - Tools;

        internal void Turn(int way)
        {
            int all = PaintBar.Size + Tools;
            // A later version's paint with nothing to show is passed over.
            do At = ((At + way) % all + all) % all;
            while (way != 0 && Cell >= 0 && Bar.Paints[Cell].Unshown);
        }

        /// <summary>The paint the brush puts on; null with the dropper.</summary>
        internal Paint Now() => Tool == PaintTool.Brush ? Bar.Paints[Cell] : null;

        internal void Painted(int count)
        {
            if (Tool == PaintTool.Brush) Bar.Touch(Cell);
        }

        /// <summary>A paint from the dropper or the window goes into the bar and the brush.</summary>
        internal void Took(Paint p)
        {
            if (p != null && !p.IsNone && !p.Unshown) At = Tools + Bar.Take(p);
        }

        /// <summary>One step more or less of how much, from what shows for a thing with that many steps.</summary>
        internal int StepTo(int way, int steps) => Step = Math.Max(0, Math.Min(steps - 1, PaintRules.Shown(Step, steps) + way));
    }

    /// <summary>
    /// The press that paints: one made while painting, after whatever chose something was let go (the Paint chip, the menu,
    /// the dropper, the window).
    /// </summary>
    internal sealed class PaintPress
    {
        private bool _free, _on;

        /// <summary>A press just chose something: it, and one still held, never paints.</summary>
        internal void Spend() => _free = _on = false;

        /// <summary>Once a frame; true while such a press is held.</summary>
        internal bool Step(bool pressed, bool down)
        {
            if (!down)
            {
                _free = true;
                _on = false;
            }
            else if (pressed && _free) _on = true;
            return _on;
        }
    }

    /// <summary>How the bar and the how-much plate fit a view. Widths are in 1080ths of the screen's height.</summary>
    internal struct BarLayout
    {
        internal int Cells;        // of the bar's paints; the dropper is always there
        internal bool ScopeAbove;  // the how-much plate over the bar's right end instead of beside it
        internal float Width;      // of what stands in a row
    }

    /// <summary>What painting took of a frame, all painters together; the worst frame since it was reset.</summary>
    internal struct FrameSum
    {
        internal double Last, Worst;
        private int _frame;

        internal void Add(int frame, double ms)
        {
            Last = frame == _frame ? Last + ms : ms;
            _frame = frame;
            Worst = Math.Max(Worst, Last);
        }
    }

    /// <summary>When the step's name shows: for a while after the step, or the icons' kind, changed.</summary>
    internal struct StepShow
    {
        internal const float Seconds = 3f, FadeSeconds = 0.4f;

        private bool _seen;
        private PaintKind _kind;
        private int _step;
        private bool _outside;
        private float _at;

        /// <summary>What the how-much plate shows now, over a thing that can be painted.</summary>
        internal void Saw(PaintKind kind, int step, bool outside, float now)
        {
            if (_seen && kind == _kind && step == _step && outside == _outside) return;
            _seen = true;
            _kind = kind;
            _step = step;
            _outside = outside;
            _at = now;
        }

        /// <summary>How solid the name is: 1, then a short fade, then 0.</summary>
        internal float Alpha(float now) => !_seen ? 0f : Math.Max(0f, Math.Min(1f, (_at + Seconds - now) / FadeSeconds));
    }

    /// <summary>What "Build mode" or "Paint mode" in the mod menu does for a player who already flies.</summary>
    internal enum EntryTurn { Nothing, ToPaint, ToBuild, PutDown }

    /// <summary>What a click, a sweep or a step back did: paint went on, came off, or nothing changed.</summary>
    internal enum PaintDone { On, Off, Nothing }

    /// <summary>Holds the confirmations of a held sweep apart.</summary>
    internal struct Confirm
    {
        private float _at;

        internal static Confirm Fresh => new Confirm { _at = float.MinValue };

        /// <summary>True when the last one that was due is that long ago; then this one counts as the last.</summary>
        internal bool Due(float now, float gap)
        {
            if (now - _at < gap) return false;
            _at = now;
            return true;
        }
    }

    internal static class PaintRules
    {
        internal const string HandFull = "Put it down first.";

        internal static EntryTurn Entry(bool wantsPaint, bool painting, bool handFree) =>
            wantsPaint == painting ? EntryTurn.Nothing : !wantsPaint ? EntryTurn.ToBuild : handFree ? EntryTurn.ToPaint : EntryTurn.PutDown;

        internal static string Keeps(string name) => name + " keeps its colour.";

        internal static string StepName(PaintKind kind, int step, bool outside = false)
        {
            if (outside && kind == PaintKind.Wall && step == 1) return "The outside of these walls";
            if (kind == PaintKind.Wall) return step == 0 ? "This tile" : step == 1 ? "All walls in this room" : "All walls in this building";
            if (kind == PaintKind.Floor) return step == 0 ? "This tile" : step == 1 ? "All floors in this room" : "All floors in this building";
            if (kind == PaintKind.Roof) return step == 0 ? "This tile" : step == 1 ? "All connected pieces" : "All roofs of this building";
            return kind == PaintKind.Rail && step > 0 ? "The whole run" : "This one";
        }

        internal static string StepIcon(PaintKind kind, int step)
        {
            if (kind == PaintKind.Wall) return step <= 0 ? "scope_wall_tile" : step == 1 ? "scope_wall_room" : "scope_wall_building";
            if (kind == PaintKind.Floor) return step <= 0 ? "scope_floor_tile" : step == 1 ? "scope_floor_room" : "scope_floor_building";
            if (kind == PaintKind.Roof) return step <= 0 ? "scope_roof_tile" : step == 1 ? "scope_roof_joined" : "scope_roof_building";
            if (kind == PaintKind.Rail) return step > 0 ? "scope_rail_run" : "scope_rail_one";
            return "scope_one";
        }

        /// <summary>The red slash at the aim: only on a thing that can't be painted, not on sky, ground or nothing.</summary>
        internal static bool Slashed(bool aimed, bool canPaint) => aimed && !canPaint;

        /// <summary>The how-much plate: not over a thing that can't be painted, and not while the dropper is chosen.</summary>
        internal static bool Scoped(PaintTool tool, bool aimed, bool canPaint) => tool != PaintTool.Dropper && !Slashed(aimed, canPaint);

        /// <summary>The undo step's name.</summary>
        internal static string StrokeName(int count, string first, bool off) =>
            count <= 1 ? first + (off ? " back to its own colour" : " painted")
                : count + (off ? " things back to their own colour" : " things painted");

        /// <summary>The window's colours, eight to a line.</summary>
        internal static readonly (string Id, string Name)[] Colours =
        {
            ("#e85656", "Red"), ("#ee9650", "Orange"), ("#f0ce54", "Yellow"), ("#82d65a", "Green"), ("#54d6c8", "Turquoise"),
            ("#569ae8", "Blue"), ("#ac68e8", "Purple"), ("#f678ac", "Pink"),
            ("#962828", "Dark red"), ("#a05a28", "Rust"), ("#aa8c28", "Mustard"), ("#3c823c", "Dark green"), ("#288282", "Teal"),
            ("#2850a0", "Dark blue"), ("#643c96", "Dark purple"), ("#aa3c6e", "Berry"),
            ("#ffffff", "White"), ("#c8c8c8", "Light grey"), ("#8c8c8c", "Grey"), ("#505050", "Dark grey"), ("#1e1e1e", "Black"),
            ("#784c28", "Brown"), ("#ece8de", "Cream"), ("#ffc8d2", "Light pink"),
        };

        internal static string NameOf(Paint p)
        {
            string name = ColourName(p.Colour);
            return p.Colour2 == null ? name : name + " and " + ColourName(p.Colour2).ToLowerInvariant();
        }

        private static string ColourName(string id)
        {
            foreach (var colour in Colours)
                if (colour.Id == id) return colour.Name;
            string known = MapOverlay.Colours.NameOf(id);
            return string.IsNullOrEmpty(known) ? "Your colour" : known;
        }

        internal const float ConfirmGap = 0.15f, SplashSeconds = 0.25f, CountHold = 0.5f, ShakeSeconds = 0.15f;

        private static float Part(float t) => Math.Max(0f, Math.Min(1f, t));

        /// <summary>The splash ring's size, t from 0 to 1: it opens for paint that went on, and closes for paint that came off.</summary>
        internal static float SplashSize(float t, bool off)
        {
            float left = 1f - Part(t), eased = 1f - left * left;
            return off ? 120f - 74f * eased : 46f + 74f * eased;
        }

        internal static float SplashAlpha(float t) => 1f - Part(t);

        /// <summary>The brush's "no": twice left and right, dying away.</summary>
        internal static float Shake(float t) => t <= 0f || t >= 1f ? 0f : (float)(4.0 * Math.Sin(4.0 * Math.PI * t) * (1.0 - t));

        /// <summary>A notch of the wheel down is the next paint, as a list scrolls; R, RB next, LB previous.</summary>
        internal static int BarTurn(bool right, bool rightWheel, bool left, bool leftWheel) =>
            rightWheel ? -1 : leftWheel ? 1 : right ? 1 : left ? -1 : 0;

        /// <summary>The step that shows for a thing with that many.</summary>
        internal static int Shown(int step, int steps) => Math.Min(step, steps - 1);

        // The bar and its plates, in 1080ths of the screen's height, before the split screen's scale.
        internal const float SplitScale = 0.82f;
        internal const float Cell = 70f, Between = 10f, PadAcross = 19f, PadUp = 17f, BarHeight = Cell + 2f * PadUp;
        // How much: a plate as high as the bar's, with three cells like the bar's.
        internal const float ScopeWidth = 3f * Cell + 2f * Between + 2f * PadAcross, ScopeHeight = BarHeight, PlatesApart = 12f;
        internal const float ClearOfMap = 366f, RightEdge = 20f;   // the minimap's right edge is at 350

        /// <summary>A bar with that many paints and the dropper.</summary>
        internal static float BarWidth(int cells, float k) => k * ((cells + 1) * Cell + cells * Between + 2f * PadAcross);

        /// <summary><paramref name="room"/>: the view's width without the minimap's side and the right edge.</summary>
        internal static BarLayout Lay(float room, bool split)
        {
            float k = split ? SplitScale : 1f, beside = k * (PlatesApart + ScopeWidth);
            for (int n = PaintBar.Size; n >= 4; n -= 2)
                if (BarWidth(n, k) + beside <= room) return new BarLayout { Cells = n, Width = BarWidth(n, k) + beside };
            for (int n = PaintBar.Size; n > 4; n -= 2)
                if (BarWidth(n, k) <= room) return new BarLayout { Cells = n, ScopeAbove = true, Width = BarWidth(n, k) };
            return new BarLayout { Cells = 4, ScopeAbove = true, Width = BarWidth(4, k) };
        }

        /// <summary>The how-much plate's left: beside the bar, or over its right end.</summary>
        internal static float ScopeLeft(BarLayout lay, float left, float k) =>
            lay.ScopeAbove ? left + BarWidth(lay.Cells, k) - ScopeWidth * k : left + BarWidth(lay.Cells, k) + PlatesApart * k;

        /// <summary>Its bottom: the bar's, unless it stands over the bar.</summary>
        internal static float ScopeBottom(BarLayout lay, float bottom, float k) =>
            lay.ScopeAbove ? bottom + (BarHeight + PlatesApart) * k : bottom;

        /// <summary>The left of a plate's cell, the bar's and the how-much plate's alike.</summary>
        internal static float CellLeft(float plate, int i, float k) => plate + (PadAcross + i * (Cell + Between)) * k;

        internal static float CellBottom(float plate, float k) => plate + PadUp * k;

        internal const float StepNameWidth = 600f;

        /// <summary>
        /// The box of the step's name, centred over the how-much plate; narrower near the view's right edge, so a long name
        /// takes a second line and stays in the view. Where the plate stands over the bar, the aimed thing's name is over it:
        /// then the box ends left of the plate, clear of the minimap, and is as high as the plate.
        /// </summary>
        internal static (float Left, float Width) StepNameBox(float view, BarLayout lay, float scopeLeft, float k)
        {
            if (lay.ScopeAbove)
            {
                float right = scopeLeft - PlatesApart * k, left = Math.Max(ClearOfMap, right - StepNameWidth);
                return (left, right - left);
            }
            float centre = scopeLeft + ScopeWidth * k / 2f, width = Math.Min(StepNameWidth, 2f * (view - RightEdge - centre));
            return (centre - width / 2f, width);
        }

        /// <summary>The left of a row that wide: centred, clear of the minimap when the view is narrow.</summary>
        internal static float Left(float view, float width) =>
            Math.Max(ClearOfMap, Math.Min(view - RightEdge - width, (view - width) / 2f));

        /// <summary>The first paint shown of the bar's, so that the chosen one (-1: none) is among them.</summary>
        internal static int First(int chosen, int cells) => Math.Max(0, Math.Min(PaintBar.Size - cells, chosen - cells / 2));

        /// <summary>How many of the shown paints stand before the pins' divider; 0: no divider in view.</summary>
        internal static int PinsShown(int pins, int first, int cells) => pins > first && pins < first + cells ? pins - first : 0;

        /// <summary>A colour so light that the icons' unpainted parts go darker, as paint_icons.py has it.</summary>
        internal static bool Pale(int rgb) => (rgb >> 16 & 255) * 0.3 + (rgb >> 8 & 255) * 0.59 + (rgb & 255) * 0.11 > 190;
    }
}
