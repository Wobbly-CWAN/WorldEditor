// What Paint Mode draws in a player's view: the sign, the bar, how much, the name and the brush at the aim. Built on the
// game's canvas the toolkit's hints use; where things stand is PaintRules'.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MapOverlay;
using ModdingToolkit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BuildModeMod
{
    internal static class PaintHud
    {
        private const string RootName = "BuildMode paint";
        private const string HintsName = "ModHints P", HintPlate = "Back";   // the toolkit's own objects, read by name
        private const float HintsFull = 80f, HintsSplit = 124f, OverHints = 14f;
        private const float LookEvery = 0.5f;
        private const int Slots = PaintBar.Size + 1, Steps = 3;

        private static readonly Color32 Brown = new Color32(84, 44, 8, 255), Pan = new Color32(219, 161, 31, 255);
        private static readonly Color32 Button = new Color32(240, 184, 56, 255), Cream = new Color32(255, 246, 214, 255);
        private static readonly Color32 Line = new Color32(150, 100, 40, 255), White = new Color32(255, 255, 255, 255);
        private static readonly Color32 Grey = new Color32(150, 150, 150, 255), Red = new Color32(222, 58, 50, 255);
        private static readonly Color32 Own = new Color32(236, 232, 222, 255);    // a paint without a first colour
        private static readonly Color32 Pink = new Color32(246, 120, 172, 255);   // the icons' colour with no paint in the brush

        private static bool _off, _noHintsSaid, _textSaid;

        /// <summary>False once building it failed: the hint line says the name then, and painting goes on.</summary>
        internal static bool Works => !_off;

        internal sealed class Slot
        {
            internal Image Rim, Fill, Over, Mask, Pin;
            internal TextMeshProUGUI Number;
        }

        /// <summary>One player's objects.</summary>
        internal sealed class View
        {
            internal GameObject Root;
            internal RectTransform Rect;
            internal Canvas Canvas;
            internal Image Sign, SignPlate, SignIcon, BarPlate, BarFill, Divider, PinDivider, Chosen, ScopePlate, ScopeFill, StepChosen, Brush, Drop, Slash;
            internal TextMeshProUGUI SignText, StepText, Name;
            // The splash at the aim after paint went on or came off; "nothing changed" shakes the brush instead.
            internal Image Splash, SplashRim;
            internal TextMeshProUGUI SplashCount;
            internal float SplashAt = float.MinValue;
            internal PaintDone SplashWhat;
            internal int SplashN;
            internal string SplashSaid;
            internal Color32 SplashColour;
            internal bool Shaking;
            internal readonly Slot[] Bar = new Slot[Slots], Scope = new Slot[Steps];
            internal float LookedAt = float.MinValue, TriedAt = float.MinValue, HintsTop;
            internal int Misses;
            internal StepShow StepShow;   // when the step's name shows

            // What was drawn last: a frame in which none of it differs only compares.
            internal bool Drawn;
            internal (float, float, float, int, float, int, PaintKind, int, int, bool, bool, bool, bool) Key;
            internal string Said;
            internal TMP_FontAsset Font;
            internal readonly Paint[] Paints = new Paint[PaintBar.Size];
            internal readonly bool[] Pinned = new bool[PaintBar.Size];

            internal void Hide()
            {
                SplashAt = float.MinValue;
                if (Root && Root.activeSelf) Root.SetActive(false);
            }
        }

        internal static void Hide(PaintMode.State st) => st.Hud?.Hide();

        /// <summary>Paint went on or came off, on that many things, or a click changed nothing.</summary>
        internal static void Splash(PaintMode.State st, PaintDone what, int count, string colour)
        {
            var view = st.Hud;
            if (view == null) return;
            view.SplashAt = Time.unscaledTime;
            view.SplashWhat = what;
            view.SplashN = count;
            view.SplashSaid = "x" + count;
            view.SplashColour = Colour(colour, White);
        }

        /// <summary>The player's objects are destroyed; the pictures, made once, stay.</summary>
        internal static void Remove(PaintMode.State st)
        {
            var view = st.Hud;
            st.Hud = null;
            if (view == null) return;
            try
            {
                if (view.Root)
                {
                    view.Root.SetActive(false);
                    UnityEngine.Object.Destroy(view.Root);
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Paint Mode: removing what it drew failed: " + e.Message); }
        }

        internal static void Show(BuildMode.Session s, Brush brush, PaintKind kind, int steps, int step, bool noRoom, bool outside, string name,
            bool aimed, bool canPaint)
        {
            if (_off) return;
            try { Draw(s, brush, kind, steps, step, noRoom, outside, name ?? "", aimed, canPaint); }
            catch (Exception e)
            {
                _off = true;
                Remove(s.Paint);
                Plugin.L.LogError("Paint Mode: its picture in the view failed and stays off; painting goes on: " + e);
            }
        }

        private static void Draw(BuildMode.Session s, Brush brush, PaintKind kind, int steps, int step, bool noRoom, bool outside, string name,
            bool aimed, bool canPaint)
        {
            var view = s.Paint.Hud ?? (s.Paint.Hud = new View());
            float now = Time.unscaledTime;
            if (!view.Root)
            {
                if (now - view.TriedAt < LookEvery) return;   // the player's canvas isn't there yet
                view.TriedAt = now;
                var parent = Parent(s.Player);
                if (!parent) return;
                Build(view, parent);
            }
            if (!view.Root.activeSelf) view.Root.SetActive(true);

            float wide = view.Rect.rect.width, high = view.Rect.rect.height, scale = view.Canvas.scaleFactor;
            if (wide <= 0f || high <= 0f || scale <= 0f) return;
            // The step's name is timed, so it is looked at in every frame; the rest only when something differs.
            bool named = canPaint && PaintRules.Scoped(brush.Tool, aimed, canPaint);
            if (named) view.StepShow.Saw(kind, step, outside, now);
            StepName(view, named ? view.StepShow.Alpha(now) : 0f);
            float unit = Screen.height / 1080f / scale;   // canvas units in a 1080th of the screen's height
            bool split = wide * scale < Screen.width * 0.75f || high * scale < Screen.height * 0.75f;
            if (now - view.LookedAt >= LookEvery)
            {
                view.LookedAt = now;
                view.HintsTop = HintsTop(view, unit, split);
            }
            Pulse(view, wide / unit, high / unit, unit, split ? PaintRules.SplitScale : 1f, now);
            var font = Font();
            var key = (wide, high, unit, Screen.height, view.HintsTop, brush.At, kind, steps, step, noRoom, outside, aimed, canPaint);
            bool same = view.Drawn && key.Equals(view.Key) && name == view.Said && font == view.Font;
            for (int i = 0; same && i < PaintBar.Size; i++)
                same = ReferenceEquals(view.Paints[i], brush.Bar.Paints[i]) && view.Pinned[i] == brush.Bar.Pinned[i];
            if (same) return;

            if (font != view.Font) Fonts(view, font);
            Place(view, brush, kind, steps, step, noRoom, outside, name, aimed, canPaint, wide / unit, high / unit, unit, split);
            view.Drawn = true;
            view.Key = key;
            view.Said = name;
            view.Font = font;
            Array.Copy(brush.Bar.Paints, view.Paints, PaintBar.Size);
            Array.Copy(brush.Bar.Pinned, view.Pinned, PaintBar.Size);
        }

        private static void StepName(View view, float alpha)
        {
            Active(view.StepText, alpha > 0f);
            if (alpha > 0f && view.StepText.alpha != alpha) view.StepText.alpha = alpha;
        }

        // What moves at the aim, every frame it does.
        private static void Pulse(View view, float wide, float high, float u, float k, float now)
        {
            float since = now - view.SplashAt;
            bool went = view.SplashWhat != PaintDone.Nothing;
            bool ring = went && since < PaintRules.SplashSeconds;
            bool counted = went && view.SplashN > 1 && since < PaintRules.SplashSeconds + PaintRules.CountHold;
            Active(view.Splash, ring);
            Active(view.SplashRim, ring);
            Active(view.SplashCount, counted);
            float x = wide / 2f, y = high / 2f;
            if (ring)
            {
                bool off = view.SplashWhat == PaintDone.Off;
                float t = since / PaintRules.SplashSeconds, size = PaintRules.SplashSize(t, off) * k, alpha = PaintRules.SplashAlpha(t);
                float rim = size + 6f * k;
                Put(view.SplashRim, x - rim / 2f, y - rim / 2f, rim, rim, u);
                Put(view.Splash, x - size / 2f, y - size / 2f, size, size, u);
                view.SplashRim.color = Faint(White, alpha);
                view.Splash.color = Faint(off ? White : view.SplashColour, alpha);
            }
            if (counted) Write(view.SplashCount, view.SplashSaid, 30f * k, x - 100f * k, y - 25f * k, 200f * k, 50f * k, u);
            if (view.SplashWhat == PaintDone.Nothing && since < PaintRules.ShakeSeconds)
            {
                view.Shaking = true;
                PutBrush(view, x + PaintRules.Shake(since / PaintRules.ShakeSeconds) * k, y, k, u);
            }
            else if (view.Shaking)
            {
                view.Shaking = false;
                view.Drawn = false;   // placed again, exactly
            }
        }

        // The small brush and its drop, beside the middle of the view.
        private static void PutBrush(View view, float x, float y, float k, float u)
        {
            Put(view.Brush, x + (32f - 23f) * k, y + (30f - 23f) * k, 46f * k, 46f * k, u);
            Put(view.Drop, x + (12f - 9f) * k, y + (8f - 9f) * k, 18f * k, 18f * k, u);
        }

        // ------------------------------------------------------------------ where things stand

        // All in 1080ths of the screen's height, from the view's bottom left; u turns them into the canvas's units.
        private static void Place(View view, Brush brush, PaintKind kind, int steps, int step, bool noRoom, bool outside, string name,
            bool aimed, bool canPaint, float wide, float high, float u, bool split)
        {
            float k = split ? PaintRules.SplitScale : 1f;

            float signLeft = 29f * k, signBottom = high - (24f + 55f) * k;
            Plate(view.SignPlate, view.Sign, signLeft, signBottom, 278f * k, 55f * k, 3f * k, u);
            Put(view.SignIcon, signLeft + 12f * k, signBottom + 12f * k, 31f * k, 31f * k, u);
            Write(view.SignText, "Paint Mode", 30f * k, signLeft + 53f * k, signBottom, 220f * k, 55f * k, u);

            var lay = PaintRules.Lay(wide - PaintRules.ClearOfMap - PaintRules.RightEdge, split);
            float left = PaintRules.Left(wide, lay.Width), bottom = view.HintsTop + OverHints;
            float barWide = PaintRules.BarWidth(lay.Cells, k), barHigh = PaintRules.BarHeight * k;
            Plate(view.BarPlate, view.BarFill, left, bottom, barWide, barHigh, 3f * k, u);
            Bar(view, brush, lay.Cells, PaintRules.CellLeft(left, 0, k), PaintRules.CellBottom(bottom, k), k, u);

            float scopeWide = PaintRules.ScopeWidth * k, scopeHigh = PaintRules.ScopeHeight * k;
            float scopeLeft = PaintRules.ScopeLeft(lay, left, k), scopeBottom = PaintRules.ScopeBottom(lay, bottom, k);
            // Over a thing that can't be painted only the sentence shows; the dropper paints nothing.
            bool scoped = PaintRules.Scoped(brush.Tool, aimed, canPaint);
            ScopeShown(view, scoped);
            if (scoped)
            {
                Plate(view.ScopePlate, view.ScopeFill, scopeLeft, scopeBottom, scopeWide, scopeHigh, 3f * k, u);
                Scope(view, brush, kind, steps, step, noRoom, canPaint, scopeLeft, scopeBottom, k, u);
            }
            float nameSize = split ? 30f : 40f;
            if (scoped && canPaint)
            {
                // Outside the plate, in the aimed thing's name's style.
                // Over the plate; left of it, on its line, where the plate is over the bar.
                var box = PaintRules.StepNameBox(wide, lay, scopeLeft, k);
                view.StepText.alignment = lay.ScopeAbove ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Bottom;
                Write(view.StepText, PaintRules.StepName(kind, step, outside), nameSize, box.Left,
                    lay.ScopeAbove ? scopeBottom : scopeBottom + scopeHigh + 12f * k, box.Width,
                    lay.ScopeAbove ? scopeHigh : nameSize * 2.6f, u);
            }

            float over = scoped ? Mathf.Max(bottom + barHigh, scopeBottom + scopeHigh) : bottom + barHigh;
            Active(view.Name, name.Length > 0);
            Write(view.Name, name, nameSize, left + barWide / 2f - 600f, over + 12f * k, 1200f, nameSize * 1.3f, u);

            bool brushed = brush.Tool != PaintTool.Dropper;
            Active(view.Brush, brushed);
            Active(view.Drop, brushed);
            Active(view.Slash, brushed && PaintRules.Slashed(aimed, canPaint));
            if (!brushed) return;
            float x = wide / 2f, y = high / 2f;
            PutBrush(view, x, y, k, u);
            view.Drop.color = PaintRules.Slashed(aimed, canPaint) ? Grey : BrushColour(brush, White);
            Put(view.Slash, x + (32f - 24f) * k, y + (30f - 24f) * k, 48f * k, 48f * k, u);
        }

        private static void ScopeShown(View view, bool on)
        {
            Active(view.ScopePlate, on);
            if (on) return;   // Scope() sets the rest as it draws
            foreach (var slot in view.Scope) Active(slot.Rim, false);
            Active(view.StepChosen, false);
        }

        private static void Bar(View view, Brush brush, int cells, float left, float bottom, float k, float u)
        {
            float cell = PaintRules.Cell * k, step = (PaintRules.Cell + PaintRules.Between) * k;
            int first = PaintRules.First(brush.Cell, cells);
            Put(view.Divider, left + 1f * step - (PaintRules.Between / 2f + 1.5f) * k, bottom + 4f * k, 3f * k, cell - 8f * k, u);
            // Between the pinned paints and the others, where both are in view.
            int apart = PaintRules.PinsShown(Array.FindAll(brush.Bar.Pinned, p => p).Length, first, cells);
            Active(view.PinDivider, apart > 0);
            if (apart > 0)
                Put(view.PinDivider, left + (1 + apart) * step - (PaintRules.Between / 2f + 1.5f) * k, bottom + 4f * k, 3f * k, cell - 8f * k, u);
            float chosen = 0f;
            for (int i = 0; i < Slots; i++)
            {
                var slot = view.Bar[i];
                bool shown = i < 1 + cells;
                Active(slot.Rim, shown);
                if (!shown) continue;
                int at = i < 1 ? i : 1 + first + (i - 1);   // as Brush.At counts
                float x = left + i * step;
                if (at == brush.At) chosen = x;
                Put(slot.Rim, x, bottom, cell, cell, u);
                Inside(slot.Fill, cell, 3f * k, u);
                bool two = false, pinned = false;
                if (at == 0)
                {
                    slot.Fill.sprite = Round();
                    slot.Fill.color = Button;
                    var dropper = BuildMenu.TabIcon("colour_pick").Sprite;
                    slot.Over.sprite = dropper;
                    slot.Over.color = White;
                    Inside(slot.Over, cell, 12f * k, u);
                    two = dropper;
                }
                else
                {
                    var paint = brush.Bar.Paints[at - 1];
                    slot.Fill.sprite = Round();
                    // Nothing this version can show: an empty cell.
                    slot.Fill.color = paint.Unshown ? Button : Colour(paint.Colour, Own);
                    // A later version's paint is shown plain.
                    two = paint.Colour2 != null && paint.Rest == null;
                    if (two)
                    {
                        slot.Over.sprite = Split();
                        slot.Over.color = Colour(paint.Colour2, Own);
                        Inside(slot.Over, cell, 3f * k, u);
                    }
                    pinned = brush.Bar.Pinned[at - 1];
                }
                Active(slot.Over, two);
                var pin = pinned ? BuildMenu.TabIcon("pin").Sprite : null;
                Active(slot.Pin, pin);
                if (pin)
                {
                    float size = Mathf.Max(18f, 22f * k);
                    slot.Pin.sprite = pin;
                    Put(slot.Pin, cell - 5f * k - size / 2f, cell - 5f * k - size / 2f, size, size, u);
                }
            }
            Put(view.Chosen, chosen - 7f * k, bottom - 7f * k, cell + 14f * k, cell + 14f * k, u);
        }

        private static void Scope(View view, Brush brush, PaintKind kind, int steps, int step, bool noRoom, bool canPaint,
            float left, float bottom, float k, float u)
        {
            // Nothing to paint at the aim: a wall's three, faint, and no name.
            if (!canPaint)
            {
                kind = PaintKind.Wall;
                steps = Steps;
            }
            var colour = BrushColour(brush, Pink);
            bool pale = PaintRules.Pale(colour.r << 16 | colour.g << 8 | colour.b);
            float cell = PaintRules.Cell * k, y = PaintRules.CellBottom(bottom, k);
            for (int i = 0; i < Steps; i++)
            {
                var slot = view.Scope[i];
                bool shown = i < steps;
                Active(slot.Rim, shown);
                if (!shown) continue;
                bool chosen = canPaint && i == step;
                float faint = !canPaint ? 0.6f : chosen ? noRoom ? 0.3f : 1f : 0.6f;
                float x = PaintRules.CellLeft(left, i, k);
                Put(slot.Rim, x, y, cell, cell, u);
                Inside(slot.Fill, cell, 3f * k, u);
                slot.Rim.color = Faint(Brown, faint);
                slot.Fill.color = Faint(chosen ? Cream : Button, faint);
                string icon = PaintRules.StepIcon(kind, i);
                var picture = BuildMenu.TabIcon(icon).Sprite;
                Sprite mask = null;
                if (picture)
                {
                    mask = BuildMenu.TabIcon(icon + "_mask").Sprite;
                    if (pale)
                    {
                        var dark = BuildMenu.TabIcon(icon + "_dark").Sprite;
                        if (dark) picture = dark;
                    }
                }
                Active(slot.Over, picture);
                Active(slot.Mask, mask);
                Active(slot.Number, !picture);
                if (picture)
                {
                    slot.Over.sprite = picture;
                    slot.Over.color = Faint(White, faint);
                    Inside(slot.Over, cell, 5f * k, u);
                }
                else
                {
                    Missing(icon);
                    Write(slot.Number, (i + 1).ToString(), 40f * k, 0f, 0f, cell, cell, u);
                }
                if (mask)
                {
                    slot.Mask.sprite = mask;
                    slot.Mask.color = Faint(colour, faint);
                    Inside(slot.Mask, cell, 5f * k, u);
                }
            }
            Active(view.StepChosen, canPaint);
            if (canPaint) Put(view.StepChosen, PaintRules.CellLeft(left, step, k) - 7f * k, y - 7f * k, cell + 14f * k, cell + 14f * k, u);
        }

        private static readonly HashSet<string> Gone = new HashSet<string>();

        private static void Missing(string icon)
        {
            if (Gone.Add(icon)) Plugin.L.LogWarning("Paint Mode: no picture " + icon + "; its number stands instead.");
        }

        // The paint the brush would put on next.
        private static Color32 BrushColour(Brush brush, Color32 none)
        {
            var paint = brush.Now();
            return paint == null ? none : Colour(paint.Colour, White);
        }

        private static Color32 Colour(string id, Color32 none)
        {
            int rgb = id == null ? -1 : MapOverlay.Colours.Rgb(id);
            return rgb < 0 ? none : new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        private static Color32 Faint(Color32 c, float alpha) => new Color32(c.r, c.g, c.b, (byte)(c.a * alpha));

        // ------------------------------------------------------------------ the hint lines

        // The top of the toolkit's hint lines, so the bar stands over them. A toolkit update may move them: then a fixed height.
        private static float HintsTop(View view, float unit, bool split)
        {
            float top = 0f;
            try
            {
                var parent = view.Rect.parent;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var hints = parent.GetChild(i);
                    if (!hints.gameObject.activeSelf || !hints.name.StartsWith(HintsName, StringComparison.Ordinal)) continue;
                    for (int j = 0; j < hints.childCount; j++)
                    {
                        var plate = hints.GetChild(j);
                        if (!plate.gameObject.activeSelf || plate.name != HintPlate) continue;
                        var rect = plate.GetComponent<RectTransform>();
                        top = Mathf.Max(top, rect.anchoredPosition.y + rect.sizeDelta.y);
                    }
                }
            }
            catch { top = 0f; }
            if (top > 0f)
            {
                view.Misses = 0;
                return top / unit;
            }
            // In the first frames the lines aren't drawn yet: said only when they stay away.
            if (++view.Misses >= 3 && !_noHintsSaid)
            {
                _noHintsSaid = true;
                Plugin.L.LogWarning("Paint Mode: the hint lines weren't found; the bar stands at a fixed height.");
            }
            return split ? HintsSplit : HintsFull;
        }

        // ------------------------------------------------------------------ making it

        // The canvas the toolkit's hints are on, one per player's view.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static RectTransform Parent(ModPlayer player)
        {
            var controller = player.GameController as PlayerController;
            if (!controller) return null;
            var based = controller.GetPlayerBasedUI();
            if (!based) return null;
            var gameplay = based.GetUIGameplayCanvas();
            if (!gameplay) return null;
            var external = gameplay.GetExternalCanvas();
            return external ? external.GetComponent<RectTransform>() : null;
        }

        private static void Build(View view, RectTransform parent)
        {
            var root = new GameObject(RootName);
            view.Root = root;   // first: a failure further on still removes it
            var rect = root.AddComponent<RectTransform>();
            root.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetAsLastSibling();
            view.Rect = rect;
            view.Canvas = root.GetComponentInParent<Canvas>().rootCanvas;
            view.Drawn = false;
            view.Font = null;
            view.LookedAt = float.MinValue;
            view.Misses = 0;

            view.SignPlate = PlateImage(rect, "Sign", Brown);
            view.Sign = PlateImage(view.SignPlate.rectTransform, "Inside", Pan);
            view.SignIcon = Picture(rect, "Brush sign", BuildMenu.TabIcon("paint").Sprite, White);
            view.SignText = Text(rect, "Title", TextAlignmentOptions.MidlineLeft, false);

            view.BarPlate = PlateImage(rect, "Bar", Brown);
            view.BarFill = PlateImage(view.BarPlate.rectTransform, "Inside", Pan);
            view.Divider = Picture(rect, "Line", null, Line);
            view.PinDivider = Picture(rect, "Pin line", null, Line);
            for (int i = 0; i < Slots; i++)
            {
                var slot = view.Bar[i] = new Slot();
                slot.Rim = Picture(rect, "Cell", Round(), Brown);
                slot.Fill = Picture(slot.Rim.rectTransform, "Fill", Round(), White);
                slot.Over = Picture(slot.Rim.rectTransform, "Over", null, White);
                slot.Pin = Picture(slot.Rim.rectTransform, "Pin", null, White);
            }
            view.Chosen = Picture(rect, "Chosen", Ring(), White);

            view.ScopePlate = PlateImage(rect, "How much", Brown);
            view.ScopeFill = PlateImage(view.ScopePlate.rectTransform, "Inside", Pan);
            for (int i = 0; i < Steps; i++)
            {
                var slot = view.Scope[i] = new Slot();
                slot.Rim = Picture(rect, "Step", Round(), Brown);
                slot.Fill = Picture(slot.Rim.rectTransform, "Fill", Round(), White);
                slot.Over = Picture(slot.Rim.rectTransform, "Icon", null, White);
                slot.Mask = Picture(slot.Rim.rectTransform, "Colour", null, White);
                slot.Number = Text(slot.Rim.rectTransform, "Number", TextAlignmentOptions.Midline, false);
            }
            view.StepChosen = Picture(rect, "Chosen step", Ring(), White);
            view.StepText = Text(rect, "Step name", TextAlignmentOptions.Bottom, true);

            view.Name = Text(rect, "Name", TextAlignmentOptions.Bottom, false);
            // Under the brush.
            view.SplashRim = Picture(rect, "Splash rim", Ring(), White);
            view.Splash = Picture(rect, "Splash", Ring(), White);
            view.SplashCount = Text(rect, "Splash count", TextAlignmentOptions.Midline, false);
            Active(view.SplashRim, false);
            Active(view.Splash, false);
            Active(view.SplashCount, false);
            view.Shaking = false;
            view.Brush = Picture(rect, "Brush", BuildMenu.TabIcon("paint").Sprite, White);
            view.Drop = Picture(rect, "Drop", Drop(), White);
            view.Slash = Picture(rect, "Slash", Slash(), Red);
        }

        private static Image Picture(RectTransform parent, string name, Sprite sprite, Color32 colour)
        {
            var go = new GameObject(name);
            go.AddComponent<RectTransform>();
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static Image PlateImage(RectTransform parent, string name, Color32 colour)
        {
            var sliced = Sliced();
            var image = Picture(parent, name, sliced, colour);
            if (sliced) image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A short line in the middle of its place, in the game's font with a dark outline.</summary>
        internal static TextMeshProUGUI Name(RectTransform parent, string name)
        {
            var text = Text(parent, name, TextAlignmentOptions.Center, false);
            var font = Font();
            text.font = font;
            text.fontSize = 20f;
            text.color = Color.white;
            if (font && font.material)
            {
                try
                {
                    if (!_outline || _outlineOf != font)
                    {
                        if (_outline) UnityEngine.Object.Destroy(_outline);
                        _outline = Outlined(font);
                        _outlineOf = font;
                    }
                    text.fontSharedMaterial = _outline;
                }
                catch (Exception e) { Plugin.L.LogWarning("A name's outline failed: " + e.Message); }
            }
            return text;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, TextAlignmentOptions align, bool wrap)
        {
            var go = new GameObject(name);
            go.AddComponent<RectTransform>();
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.alignment = align;
            // The toolkit sets none of these on Game Pass: a missing one costs a look, not the hud.
            try { Lines(text, wrap); }
            catch (Exception e)
            {
                if (!_textSaid) Plugin.L.LogWarning("Paint Mode: setting up its texts failed: " + e.Message);
                _textSaid = true;
            }
            return text;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Lines(TextMeshProUGUI text, bool wrap)
        {
            text.richText = false;
            text.enableWordWrapping = wrap;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        // ------------------------------------------------------------------ the game's font

        private static TMP_FontAsset _font, _outlineOf;
        private static Material _outline;
        private static bool _looked;

        private static TMP_FontAsset Font()
        {
            if (_font) return _font;
            if (_looked && Time.frameCount % 120 != 0) return TMP_Settings.defaultFontAsset;
            _looked = true;
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if (font && font.name == "Lavi SDF")
                {
                    _font = font;
                    return font;
                }
            return TMP_Settings.defaultFontAsset;
        }

        private static void Fonts(View view, TMP_FontAsset font)
        {
            view.SignText.font = view.StepText.font = view.Name.font = view.SplashCount.font = font;
            foreach (var slot in view.Scope) slot.Number.font = font;
            if (!font || !font.material) return;
            try
            {
                if (!_outline || _outlineOf != font)
                {
                    if (_outline) UnityEngine.Object.Destroy(_outline);
                    _outline = Outlined(font);
                    _outlineOf = font;
                }
                view.Name.fontSharedMaterial = view.StepText.fontSharedMaterial = view.SplashCount.fontSharedMaterial = _outline;
            }
            catch (Exception e) { Plugin.L.LogWarning("Paint Mode: the name's outline failed: " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Material Outlined(TMP_FontAsset font)
        {
            var material = new Material(font.material) { hideFlags = HideFlags.HideAndDontSave };
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(40, 22, 6, 255));
            return material;
        }

        // ------------------------------------------------------------------ placing

        private static void Active(Component c, bool on)
        {
            if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        private static void Put(Graphic g, float x, float y, float width, float height, float u)
        {
            var rect = g.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x * u, y * u);
            rect.sizeDelta = new Vector2(width * u, height * u);
        }

        // Within a square cell, that far from its sides.
        private static void Inside(Graphic g, float cell, float inset, float u) => Put(g, inset, inset, cell - 2f * inset, cell - 2f * inset, u);

        private static void Plate(Image rim, Image fill, float x, float y, float width, float height, float border, float u)
        {
            Put(rim, x, y, width, height, u);
            Put(fill, border, border, width - 2f * border, height - 2f * border, u);
            if (_noBorders)
            {
                rim.sprite = Whole(width * u, height * u);
                fill.sprite = Whole((width - 2f * border) * u, (height - 2f * border) * u);
            }
        }

        private static void Write(TextMeshProUGUI text, string said, float size, float x, float y, float width, float height, float u)
        {
            Put(text, x, y, width, height, u);
            text.fontSize = size * u;
            text.text = said;
        }

        // ------------------------------------------------------------------ the pictures drawn in code, once each

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, ModIcon> Pictures = new Dictionary<string, ModIcon>();
        private static bool _noBorders;

        /// <summary>A paint as one picture, for a window's cell.</summary>
        internal static ModIcon Picture(Paint p, bool pinned)
        {
            string key = p.Text + (pinned ? "*" : "");
            if (Pictures.TryGetValue(key, out var icon) && icon.Sprite) return icon;
            const int size = 64, rim = 5;
            Color32 first = Colour(p.Colour, Own), second = p.Colour2 != null && p.Rest == null ? Colour(p.Colour2, Own) : first;
            var dark = new Color32(84, 46, 12, 255);
            return Pictures[key] = ModIcon.FromSprite(Plain(Texture(size, size, (x, y) =>
            {
                if (pinned)
                {
                    float far = Mathf.Sqrt((x - 51f) * (x - 51f) + (y - 51f) * (y - 51f));
                    if (far <= 9f) return Red;
                    if (far <= 12f) return White;
                }
                if (x < rim || y < rim || x > size - rim || y > size - rim) return dark;
                return y < x ? second : first;
            })));
        }

        private static Sprite Kept(string key, Func<Sprite> make)
        {
            if (!Sprites.TryGetValue(key, out var sprite) || !sprite) Sprites[key] = sprite = make();
            return sprite;
        }

        private static Texture2D Texture(int width, int height, Func<float, float, Color32> at)
        {
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = at(x + 0.5f, y + 0.5f);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        private static Sprite Plain(Texture2D texture)
        {
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // How much of a pixel lies inside a rounded rectangle that fills width x height, pulled in by inset.
        private static float Cover(float x, float y, float width, float height, float radius, float inset)
        {
            float r = Mathf.Max(0f, radius - inset);
            float dx = Mathf.Abs(x - width / 2f) - (width / 2f - inset - r), dy = Mathf.Abs(y - height / 2f) - (height / 2f - inset - r);
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            float far = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
            return Mathf.Clamp01(0.5f - far);
        }

        private static Color32 Alpha(Color32 c, float a) => new Color32(c.r, c.g, c.b, (byte)(a * 255f));

        private static Sprite Round() => Kept("round", () => Plain(Texture(64, 64, (x, y) => Alpha(White, Cover(x, y, 64, 64, 10, 0)))));

        private static Sprite Ring() => Kept("ring", () => Plain(Texture(128, 128,
            (x, y) => Alpha(White, Cover(x, y, 128, 128, 22, 0) - Cover(x, y, 128, 128, 22, 9)))));

        // The half below the diagonal, for a paint's second colour.
        private static Sprite Split() => Kept("split", () => Plain(Texture(64, 64,
            (x, y) => Alpha(White, Cover(x, y, 64, 64, 10, 0) * Mathf.Clamp01(0.5f + x - y)))));

        // A white drop with a dark rim: tinted, the rim stays dark.
        private static Sprite Drop() => Kept("drop", () => Plain(Texture(64, 64, (x, y) =>
        {
            float whole = Cover(x, y, 64, 64, 32, 0), inside = Cover(x, y, 64, 64, 32, 7);
            byte shade = (byte)(30f + 225f * inside);
            return new Color32(shade, shade, shade, (byte)(whole * 255f));
        })));

        // From the top left to the bottom right.
        private static Sprite Slash() => Kept("slash", () => Plain(Texture(64, 64, (x, y) =>
        {
            float along = Mathf.Clamp((x + (64f - y)) / 2f, 6f, 58f);
            float dx = x - along, dy = y - (64f - along);
            return Alpha(White, Mathf.Clamp01(4.5f - Mathf.Sqrt(dx * dx + dy * dy)));
        })));

        // The plates' picture, stretched by its middle so the corners keep their shape. Null without that call.
        private static Sprite Sliced()
        {
            if (_noBorders) return null;
            try { return Kept("plate", Bordered); }
            catch (Exception e)
            {
                _noBorders = true;
                Plugin.L.LogWarning("Paint Mode: the plates are drawn whole: " + e.Message);
                return null;
            }
        }

        // The one call with a border: the game itself may never make it on Game Pass.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Sprite Bordered()
        {
            var texture = Texture(48, 48, (x, y) => Alpha(White, Cover(x, y, 48, 48, 14, 0)));
            var sprite = Sprite.Create(texture, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(16, 16, 16, 16));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // A plate at its own size, one picture per size.
        private static Sprite Whole(float width, float height)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(width)), h = Mathf.Max(1, Mathf.RoundToInt(height));
            return Kept("plate " + w + " " + h, () => Plain(Texture(w, h, (x, y) => Alpha(White, Cover(x, y, w, h, 14, 0)))));
        }
    }
}
