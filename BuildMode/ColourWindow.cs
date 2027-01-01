using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    /// <summary>
    /// The colours of one piece, in one player's view: swatches, a wheel behind "More colours", and "Pick" for the
    /// eyedropper (<see cref="BuildMode.StartPick"/>). What the cursor is on is shown on the piece; a press keeps it.
    /// </summary>
    internal static class ColourWindow
    {
        internal const string Title = "Colour";
        internal const string KeepsLine = "This one keeps its colour.";
        internal const string ChangingLine = " is changing this.";
        internal const string WholeHeader = "Whole building";
        internal const string MainTab = "Main colour", SecondTab = "Second colour";
        internal const string LastLine = "Last used";
        internal const string OriginalLabel = "Original colour", MoreLabel = "More colours", PickLabel = "Pick", SameLabel = "Use on all the same ones";

        /// <summary>The pictures of the four buttons, in Icons.</summary>
        internal const string OriginalPicture = "colour_original", MorePicture = "colour_more", PickPicture = "colour_pick", SamePicture = "colour_same";

        private const int Players = 4;
        private const float PaintEvery = 0.1f;   // furniture paints a texture; a shape's colour costs nothing
        private const int Settle = 3;   // frames after a page is built in which the cursor's first colour isn't shown

        private sealed class Shown
        {
            internal ModPlayer Player;
            internal ModWorldObject Object;
            internal Action Back;   // where B on the first page leads; null: nowhere
            internal ModWindow Window;
            internal int Index, Part = 1, BuiltAt;
            internal string Row;   // the swatch row whose colour is shown on the piece
            internal Color32? Want;   // the wheel's colour that hasn't been painted yet
            internal float PaintedAt;
            internal bool Picking;
            internal BuildingInfo Building;   // all its parts of one kind are coloured; null: the one piece
            internal string Kind;
            internal readonly List<ModWorldObject> Targets = new List<ModWorldObject>();   // what a preview paints
        }

        private static readonly Dictionary<ModPlayer, Shown> Windows = new Dictionary<ModPlayer, Shown>();
        private static readonly List<Action> Later = new List<Action>();
        private static readonly Dictionary<int, ModIcon> Squares = new Dictionary<int, ModIcon>();
        private static readonly ConfigEntry<string>[] Saved = new ConfigEntry<string>[Players];
        private static readonly LastColours[] Last = new LastColours[Players];

        internal static bool IsOpen(ModPlayer player) => player != null && Windows.ContainsKey(player);

        internal static void Init(ConfigFile config)
        {
            for (int i = 0; i < Players; i++)
            {
                Saved[i] = config.Bind("Build menu", "Player " + (i + 1) + " colours", "",
                    new ConfigDescription("The colours this player chose last.", null, new BuildMenu.ConfigurationManagerAttributes { Browsable = false }));
                Last[i] = LastColours.From(Saved[i].Value);
            }
        }

        /// <summary>The other player who has this piece's colours open, or null.</summary>
        internal static ModPlayer Changer(ModPlayer player, ModWorldObject o) =>
            Windows.Values.FirstOrDefault(s => s.Object == o && !s.Player.Equals(player))?.Player ?? BuildMode.PickerOf(player, o);

        /// <summary>Why it can't open for this piece, as said to the player; null when it can.</summary>
        internal static string WhyNot(ModPlayer player, ModWorldObject o)
        {
            if (Overlay.ColourParts(o) == 0) return KeepsLine;
            var other = Changer(player, o);
            return other == null ? null : other.Name + ChangingLine;
        }

        /// <summary>
        /// With <paramref name="building"/>: all its parts of the kind <paramref name="o"/> is. <paramref name="part"/>: the tab it
        /// opens on, 3 being a lamp's light; 0: the first.
        /// </summary>
        internal static void Open(ModPlayer player, ModWorldObject o, Action back, BuildingInfo building = null, int part = 0)
        {
            if (player == null || !player.IsValid || o == null || !o.IsValid || !Overlay.CanEdit || IsOpen(player)) return;
            string why = WhyNot(player, o);
            if (why != null)
            {
                ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, why, new ModNotifyOptions { Seconds = 3f });
                return;
            }
            Show(new Shown
            {
                Player = player, Object = o, Back = back, Index = Mathf.Clamp(player.LocalIndex, 0, Players - 1),
                Building = building, Kind = building == null ? null : Overlay.CopyKey(o), Part = part > 0 ? part : 1,
            });
        }

        // The pieces a preview paints: the one, or the building's of its kind that are there.
        private static void Aimed(Shown s)
        {
            s.Targets.Clear();
            if (s.Building == null)
            {
                s.Targets.Add(s.Object);
                return;
            }
            var members = new List<ModWorldObject>();
            Overlay.LiveMembers(s.Building, members);
            foreach (var m in members)
                if (m.IsPlain && Overlay.CopyKey(m) is string key && Overlay.SameColourKind(key, s.Kind)) s.Targets.Add(m);
        }

        private static void Preview(Shown s, string id)
        {
            foreach (var target in s.Targets)
                if (target.IsValid) Overlay.PreviewColour(target, s.Part, id);
        }

        private static void Show(Shown s)
        {
            var o = s.Object;
            // A building is painted in one colour.
            int parts = s.Building == null ? Overlay.ColourParts(o) : Math.Min(1, Overlay.ColourParts(o));
            if (parts == 0) return;
            Aimed(s);
            // A lamp's light has a tab of its own, after its two colours.
            bool light = s.Building == null && Overlay.HasLight(o);
            var options = new ModWindowOptions { Placement = ModWindowPlacement.DockedRight, Size = ModWindowSize.Small, Tab = Math.Min(s.Part, light ? Overlay.LightPart : parts) - 1 };
            Action<ModWindow> closed = w => Closed(w, s);
            ModWindow window;
            if (parts == 1) window = ModUI.OpenWindow(Plugin.Instance, s.Player, Title, page => Build(page, s, 1), closed, options);
            else
            {
                var tabs = new List<ModWindowTab>
                {
                    // A lamp's two colours have names of their own.
                    new ModWindowTab(Overlay.PartName(o, 1) ?? MainTab, page => Build(page, s, 1)),
                    new ModWindowTab(Overlay.PartName(o, 2) ?? SecondTab, page => Build(page, s, 2)),
                };
                if (light) tabs.Add(new ModWindowTab(Overlay.PartName(o, Overlay.LightPart), page => Build(page, s, Overlay.LightPart)));
                window = ModUI.OpenWindow(Plugin.Instance, s.Player, Title, tabs.ToArray(), closed, options);
            }
            if (!window.Active)
            {
                Plugin.L.LogWarning("The colour window didn't open: " + window.Error);
                return;
            }
            s.Window = window;
            Windows[s.Player] = s;
        }

        internal static void Tick()
        {
            if (Later.Count > 0)
            {
                var now = Later.ToArray();
                Later.Clear();
                foreach (var run in now) run();
            }
            if (Windows.Count == 0) return;
            foreach (var s in Windows.Values.ToList())
            {
                // Deleted, replaced or unloaded, or nothing can be changed any more.
                if (!s.Object.IsValid || !Overlay.CanEdit) { s.Window.Close(); continue; }
                if (s.Want != null) PaintWheel(s);
            }
        }

        /// <summary>The player stops building.</summary>
        internal static void Close(ModPlayer player)
        {
            if (player != null && Windows.TryGetValue(player, out var s)) s.Window.Close();
        }

        /// <summary>The world unloads.</summary>
        internal static void CloseAll()
        {
            foreach (var s in Windows.Values.ToList()) s.Window.Close();
            Later.Clear();
        }

        private static void Closed(ModWindow window, Shown s)
        {
            EndPreview(s);
            if (Windows.TryGetValue(s.Player, out var current) && current == s) Windows.Remove(s.Player);
            // In the next frame: a window isn't opened from another one's end.
            if (window.How == ModWindowEnd.ClosedByPlayer && !s.Picking && s.Back != null)
                Later.Add(() =>
                {
                    if (s.Object.IsValid && BuildMode.IsBuilding(s.Player)) s.Back();
                });
        }

        private static void EndPreview(Shown s)
        {
            s.Want = null;
            s.Row = null;
            foreach (var target in s.Targets)
                if (target.IsValid) Overlay.EndPreview(target);
        }

        private static void Build(MenuPage page, Shown s, int part)
        {
            var o = s.Object;
            if (!o.IsValid) return;
            EndPreview(s);
            s.Part = part;
            s.BuiltAt = Time.frameCount;
            // With two parts the tabs are there, and the rows need the room.
            if (s.Building != null) page.AddHeader(WholeHeader);
            else if (Overlay.ColourParts(o) < 2) page.AddHeader(Overlay.NameOf(o));
            // Beside the squares, so they show without scrolling.
            Squared(page, s, "all", Colours.Swatches.ToArray(), new List<MenuSwatchAction>
            {
                new MenuSwatchAction { Label = OriginalLabel, Icon = BuildMenu.TabIcon(OriginalPicture), OnPress = () => Choose(s, null) },
                new MenuSwatchAction { Label = MoreLabel, Icon = BuildMenu.TabIcon(MorePicture), SubPage = sub => Wheel(sub, s) },
                new MenuSwatchAction { Label = PickLabel, Icon = BuildMenu.TabIcon(PickPicture), OnPress = () => Pick(s) },
            });
            var last = Last[s.Index].Ids.ToArray();
            if (last.Length > 0)
            {
                page.AddNote(LastLine);
                Squared(page, s, "last", last);
            }
            if (s.Building != null) return;
            var same = page.AddButton(SameLabel, BuildMenu.TabIcon(SamePicture), () => Same(s));
            same.Enabled = !o.IsHeld;
        }

        private static void Squared(MenuPage page, Shown s, string row, string[] ids, IList<MenuSwatchAction> side = null)
        {
            var colours = ids.Select(Parsed).ToArray();
            page.AddSwatches(row, colours, i => Choose(s, ids[i]), new MenuSwatchOptions
            {
                Side = side,
                Selected = () =>
                {
                    if (!s.Object.IsValid || !(Overlay.ShownColour(s.Object, s.Part) is Color32 now)) return -1;
                    return Array.FindIndex(colours, c => c.r == now.r && c.g == now.g && c.b == now.b);
                },
                OnFocus = i =>
                {
                    // The cursor starts on the first square by itself: that isn't a wish to see it.
                    if (!s.Object.IsValid || Time.frameCount - s.BuiltAt <= Settle) return;
                    s.Row = row;
                    Preview(s, ids[i]);
                },
                // From one row to the other, the old one may say it was left after the new one's colour is up.
                OnLeave = () =>
                {
                    if (s.Row == row) EndPreview(s);
                },
            });
        }

        private static void Wheel(MenuPage page, Shown s)
        {
            var o = s.Object;
            if (!o.IsValid) return;
            EndPreview(s);
            var before = Overlay.ShownColour(o, s.Part) ?? new Color32(255, 255, 255, 255);
            page.AddHeader(Overlay.NameOf(o));
            page.AddColorWheel("wheel", before, colour =>
            {
                s.Want = colour;
                PaintWheel(s);
            }, colour =>
            {
                s.Want = null;
                if (colour.r == before.r && colour.g == before.g && colour.b == before.b) EndPreview(s);
                else Choose(s, ColourText.Hex(colour.r, colour.g, colour.b));
            }, () => EndPreview(s));
        }

        private static void PaintWheel(Shown s)
        {
            if (!(s.Want is Color32 c) || !s.Object.IsValid) return;
            if (!s.Object.IsPlain && Time.unscaledTime - s.PaintedAt < PaintEvery) return;   // Tick comes back for it
            s.Want = null;
            s.PaintedAt = Time.unscaledTime;
            Preview(s, ColourText.Hex(c.r, c.g, c.b));
        }

        // One choice, one step. The page isn't rebuilt: the cursor stays where it is.
        private static void Choose(Shown s, string id)
        {
            var o = s.Object;
            if (!o.IsValid) return;
            s.Want = null;
            s.Row = null;
            bool done;
            if (s.Building != null)
            {
                // Somebody may have taken a part of it away since the window opened.
                s.Building = Overlay.BuildingOf(o) ?? s.Building;
                EndPreview(s);
                done = Overlay.ColourBuilding(s.Building, s.Kind, id, s.Player);
                if (!done && Overlay.WhyNotColourBuilding(s.Building, s.Kind, s.Player) is string why) BuildMode.Say(s.Player, why);
            }
            else
                using (Overlay.Step(s.Player, Overlay.NameOf(o) + " coloured")) done = Overlay.SetColour(o, s.Part, id);
            if (!done)
            {
                Overlay.EndPreview(o);
                return;
            }
            if (id == null) return;
            Used(s.Index, id);
        }

        /// <summary>A colour this player chose, here or in the paint window: first of the "last used" row.</summary>
        internal static void Used(int index, string id)
        {
            Last[index].Took(id);
            if (Saved[index].Value != Last[index].Text) Saved[index].Value = Last[index].Text;
        }

        private static void Same(Shown s)
        {
            var o = s.Object;
            if (!o.IsValid) return;
            EndPreview(s);
            int changed = 0;
            using (Overlay.Step(s.Player, Overlay.NameOf(o) + " coloured"))
                for (int part = 1; part <= (Overlay.HasLight(o) ? Overlay.LightPart : Overlay.ColourParts(o)); part++)
                    changed = Math.Max(changed, Overlay.ColourSame(o, part));
            ModNotify.Show(Plugin.Instance, s.Player, ModNotifyPlace.Feed, changed == 0 ? "Nothing else to colour." : changed + " coloured.");
        }

        // The window goes out of the way, and comes back with what was picked, or without.
        private static void Pick(Shown s)
        {
            if (!s.Object.IsValid) return;
            bool picking = BuildMode.StartPick(s.Player, s.Object, id =>
            {
                Choose(s, id);
                Reopen(s);
            }, () => Reopen(s));
            if (!picking) return;
            s.Picking = true;
            s.Window.Close();
        }

        // In the next frame: the press that ended the picking isn't the window's.
        private static void Reopen(Shown s)
        {
            Later.Add(() =>
            {
                s.Picking = false;
                if (s.Object.IsValid && Overlay.CanEdit && BuildMode.IsBuilding(s.Player) && !IsOpen(s.Player)) Show(s);
            });
        }

        private static Color32 Parsed(string id)
        {
            ColourText.TryParse(id, out byte r, out byte g, out byte b);
            return new Color32(r, g, b, 255);
        }

        /// <summary>A flat square of one colour, as a row's picture.</summary>
        internal static ModIcon Square(Color32 colour)
        {
            int key = colour.r << 16 | colour.g << 8 | colour.b;
            if (Squares.TryGetValue(key, out var icon)) return icon;
            const int size = 32, rim = 3;
            var pixels = new Color32[size * size];
            var dark = new Color32(84, 46, 12, 255);
            var fill = new Color32(colour.r, colour.g, colour.b, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = x < rim || y < rim || x >= size - rim || y >= size - rim ? dark : fill;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return Squares[key] = ModIcon.FromSprite(sprite);
        }
    }
}
