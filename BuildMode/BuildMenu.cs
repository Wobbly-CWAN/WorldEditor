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
    /// <summary>
    /// Build mode's window of what can be added, in one player's view: a search line with Settings, a tab a category, its
    /// groups, a picture a thing. A refresh must take under 2 ms: <see cref="MenuView"/> keeps what it makes.
    /// </summary>
    internal static class BuildMenu
    {
        internal const string Title = "Build";
        internal const string SettingsLabel = "Settings";
        /// <summary>The Settings button's id, and the name of its line of chips.</summary>
        internal const string SettingsChip = "settings";
        internal const string PaintLabel = "Paint";
        internal const string AllLabel = "All";
        internal const string NarrowedTitle = "All kinds";
        internal const string FilterChip = "filter";
        internal const string FilterLabel = "Filter";
        internal const string ShowLabel = "Show them";
        internal const string ClearLabel = "Clear all";
        internal const string NothingFitsLine = "Nothing fits all of these.";
        internal const string UnknownLine = "Your version of the game doesn't have this one.";
        internal const string NoRecentLine = "What you pick shows up here.";

        private const string RecentTab = Catalogue.Recent, AllTab = Catalogue.Everything;
        private const string GroupLine = "groups", NarrowLine = "narrow", FoundLine = "found";
        private const string ShowChip = "show", ClearChip = "clear", WordsChip = "words";
        private const int Players = 4;
        private const float WarmAfterSeconds = 10f;
        private const double WarmMsAFrame = 1.0;
        private static readonly Color BadgeBack = new Color(0.18f, 0.12f, 0.05f, 0.75f);

        private sealed class State
        {
            internal ModWindow Window;
            internal int Index;
            internal string Tab;
            internal string Group = MenuView.AllGroups;
            internal Narrowing Narrowed;
            internal bool Back;       // the tags changed on the funnel's page: going back from it goes to Everything
            internal bool Changes;   // Settings was opened: it shows the map file, the pictures don't
            internal List<MenuChip> TopChips;
            internal List<MenuChip> GroupChips;
            internal IReadOnlyList<string> GroupChipsFor;
            internal List<MenuChip> NarrowChips = new List<MenuChip>();
            internal Wanted NarrowFor;
            internal string NarrowWords;
            internal List<MenuChip> FoundChips;
            internal List<MenuChip>[] FilterChips;
        }

        /// <summary>A player's tags and search. They stay when the window closes and go with Build mode or the world.</summary>
        internal sealed class Narrowing
        {
            internal Wanted Wanted;
            internal string Words = "";
            internal bool Any => Wanted.Any || Words.Length > 0;

            internal void Clear()
            {
                Wanted = default(Wanted);
                Words = "";
            }
        }

        // ConfigurationManager's convention, which the Mods window follows too.
        internal sealed class ConfigurationManagerAttributes
        {
            public bool Browsable;
        }

        private static readonly Dictionary<ModPlayer, State> Windows = new Dictionary<ModPlayer, State>();
        private static readonly Dictionary<string, ModIcon> Drawings = new Dictionary<string, ModIcon>();
        private static readonly MenuView View = new MenuView(Listed, item => item.Kind == Catalogue.Part || ModWorldObjects.IsKnown(item.Key), MakeCell, Dress);
        private static readonly ConfigEntry<string>[] Saved = new ConfigEntry<string>[Players];
        private static readonly Recent[] Last = new Recent[Players];
        private static readonly Narrowing[] Narrowings = Enumerable.Range(0, Players).Select(_ => new Narrowing()).ToArray();
        private static float _warmAt = float.PositiveInfinity;
        private static WarmRefresh _warmRefresh = new WarmRefresh();
        private static readonly Stopwatch Watch = new Stopwatch(), WarmWatch = new Stopwatch();

        /// <summary>For Paint Mode: with it set the window has a Paint button.</summary>
        internal static Action<ModPlayer> PaintStart;

        /// <summary>How long the last build of the window's page took, and the longest so far, in milliseconds.</summary>
        internal static (double Last, double Worst) Cost { get; private set; }

        internal static void ResetCost() => Cost = default((double, double));

        internal static bool AnyOpen => Windows.Count > 0;

        /// <summary>What the players took last: their pictures are made first.</summary>
        internal static IEnumerable<string> RecentKeys() => Last.SelectMany(l => l.Keys);

        internal static bool IsOpen(ModPlayer player) => player != null && Windows.ContainsKey(player);

        internal static void Init(ConfigFile config)
        {
            for (int i = 0; i < Players; i++)
            {
                Saved[i] = config.Bind("Build menu", "Player " + (i + 1), "",
                    new ConfigDescription("What this player took last.", null, new ConfigurationManagerAttributes { Browsable = false }));
                Last[i] = Recent.From(Saved[i].Value);
            }
            Icons.OwnParts = OwnParts;
            Icons.Ready += key =>
            {
                foreach (var state in Windows.Values.ToList()) state.Window.RedrawCells(key);
            };
        }

        /// <summary>One of the menu's own pictures, made once.</summary>
        internal static ModIcon TabIcon(string id)
        {
            if (!Drawings.TryGetValue(id, out var icon))
                Drawings[id] = icon = ModIcon.FromResource(typeof(BuildMenu).Assembly, id + ".png");
            return icon;
        }

        internal static void Open(ModPlayer player)
        {
            if (player == null || Windows.TryGetValue(player, out var old) && old.Window.Active) return;
            _warmAt = 0f;
            int index = Mathf.Clamp(player.LocalIndex, 0, Players - 1);
            var state = new State { Index = index, Narrowed = Narrowings[index] };
            var tabs = new[] { RecentTab, AllTab }.Concat(Catalogue.Categories()).Concat(new[] { Catalogue.Mine }).Where(Shows)
                .Select(id => new ModIconTab(id, Catalogue.TitleOf(id), TabIcon(id), page => Timed(() => Page(page, state, id)))
                {
                    Dim = () => Empty(state, id),
                })
                .ToList();
            var options = new ModWindowOptions
            {
                IconTabs = tabs,
                FocusLine = true,
                TabsText = MenuKeys.TabsText,
                TabCloses = true,
                Tab = Math.Max(0, tabs.FindIndex(t => t.Id == Last[index].Tab)),
                Size = ModWindowSize.ExtraWide,
                Placement = ModWindowPlacement.Centered,
            };
            var window = ModUI.OpenWindow(Plugin.Instance, player, Title, (IList<ModWindowTab>)null, w => Closed(player, state), options);
            if (!window.Active)
            {
                Plugin.L.LogWarning("The Build menu didn't open: " + window.Error);
                return;
            }
            state.Window = window;
            Windows[player] = state;
        }

        internal static void Close(ModPlayer player)
        {
            if (player != null && Windows.TryGetValue(player, out var state)) state.Window.Close();
        }

        internal static void Tick()
        {
            FurniturePage.TickPictures();
            Warm();
            ForgetNarrowing();
            if (Windows.Count == 0) return;
            foreach (var pair in Windows.ToList())
                if (!Overlay.CanEdit || !BuildMode.IsBuilding(pair.Key)) pair.Value.Window.Close();
        }

        /// <summary>The map file changed. Only for windows that show it: each put-down would build the other player's grid again.</summary>
        internal static void RefreshAll()
        {
            foreach (var state in Windows.Values.ToList())
                if (state.Changes) state.Window.Refresh();
        }

        /// <summary>As Enter in the search line does it, for the self-test, which can't type.</summary>
        internal static void SearchIn(ModPlayer player, string words)
        {
            if (player == null || !Windows.TryGetValue(player, out var state)) return;
            SearchFor(state, words);
            state.Window.Refresh();
        }

        internal static void Refresh(ModPlayer player)
        {
            if (player != null && Windows.TryGetValue(player, out var state)) state.Window.Refresh();
        }

        /// <summary>A world has loaded: in a while the window's things are got ready, a little each frame.</summary>
        internal static void WorldLoaded() => _warmAt = Time.realtimeSinceStartup + WarmAfterSeconds;

        /// <summary>The world unloads.</summary>
        internal static void ForgetWorld()
        {
            _warmAt = float.PositiveInfinity;
            _warmRefresh = new WarmRefresh();
            View.Forget();
            foreach (var narrowing in Narrowings) narrowing.Clear();
        }

        // Tags and search go when their player stops building.
        private static void ForgetNarrowing()
        {
            for (int i = 0; i < Players; i++)
                if (Narrowings[i].Any && !Net.LocalPlayers.Any(p => p.LocalIndex == i && BuildMode.IsBuilding(p))) Narrowings[i].Clear();
        }

        private static void Warm()
        {
            if (View.Warmed || Time.realtimeSinceStartup < _warmAt) return;
            bool changed = false;
            WarmWatch.Restart();
            do changed |= View.Warm();
            while (!View.Warmed && WarmWatch.Elapsed.TotalMilliseconds < WarmMsAFrame);
            if (_warmRefresh.Due(changed, View.Warmed, Time.realtimeSinceStartup))
                foreach (var state in Windows.Values.ToList()) state.Window.Refresh();
        }

        private static void Closed(ModPlayer player, State state)
        {
            if (Windows.TryGetValue(player, out var current) && current == state) Windows.Remove(player);
            Save(state.Index);
            Icons.Closed(state.Index);
        }

        private static void Save(int index)
        {
            string text = Last[index].Text;
            if (Saved[index].Value != text) Saved[index].Value = text;
        }

        // Recent and Everything are there from the start; the others need something to offer.
        private static bool Shows(string tab) => tab == RecentTab || tab == AllTab || View.Items(tab).Count > 0;

        // Without the toolkit's respawn hook a spawn point would do nothing.
        private static bool Listed(CatalogueItem item) => item.Key != BuildMode.SpawnKey || ModPlayerRespawns.Available;

        private static MenuListItem MakeCell(CatalogueItem item)
        {
            var cell = new MenuListItem(item.Name) { Key = item.Key, Tag = item.Key };
            Dress(cell, item, true);
            return cell;
        }

        private static void Dress(MenuListItem cell, CatalogueItem item, bool known)
        {
            cell.Locked = !known;
            cell.Help = known ? MenuWords.Help(item) : UnknownLine;
            // A locked one keeps the kit's own mark.
            cell.Badge = known ? MenuWords.Size(item) : null;
            cell.BadgeColor = known ? BadgeBack : (Color?)null;
            cell.CrossMark = known && MenuWords.Broken(item);
        }

        // Recent and Everything are never grey; a category, when the tags and search leave nothing of it.
        private static bool Empty(State state, string tab) => state.Narrowed.Any && tab != RecentTab && tab != AllTab
            && View.Counts(state.Index, state.Narrowed.Wanted, state.Narrowed.Words).In(tab) == 0;

        private static void Timed(Action build)
        {
            Watch.Restart();
            build();
            double ms = Watch.Elapsed.TotalMilliseconds;
            Cost = (ms, Math.Max(ms, Cost.Worst));
        }

        // In this order, with nothing between: the toolkit keeps the search line and the chips above the scrolling pictures.
        private static void Page(MenuPage page, State state, string tab)
        {
            var player = page.Player;
            if (player == null) return;
            state.Changes = false;
            // Back from the funnel with other tags: Everything. A tab chosen from there is the player's own choice.
            if (state.Back && state.Tab == tab && tab != AllTab && state.Window != null) state.Window.TabId = AllTab;
            state.Back = false;
            if (state.Tab != tab)
            {
                state.Tab = tab;
                state.Group = MenuView.AllGroups;
                Last[state.Index].Tab = tab;
            }
            var narrowed = state.Narrowed;
            page.AddSearch(() => narrowed.Words, words => SearchFor(state, words), "Search", TopChips(state, player), chip =>
            {
                if (chip.Id != "paint") return;
                state.Window.Close();
                PaintStart(player);
            });

            var shown = View.Of(state.Index, tab, state.Group, narrowed.Wanted, narrowed.Words, Last[state.Index].Keys);
            state.Group = shown.Group;
            // Counted here, so that it's in the cost; the tabs ask after the build.
            if (narrowed.Any) View.Counts(state.Index, narrowed.Wanted, narrowed.Words);
            string title = tab == AllTab && narrowed.Any ? NarrowedTitle : Catalogue.TitleOf(tab);
            page.AddChips(GroupLine, title, GroupChips(state, shown), chip =>
            {
                state.Group = (string)chip.Tag;
                state.Window.Refresh();
            });
            if (narrowed.Any) page.AddChips(NarrowLine, null, NarrowChips(state), chip => TakeOff(state, chip));
            if (tab == "vehicles" && Overlay.VehiclesNear(player) > VehicleText.Many) page.AddNote(VehicleText.ManyLine);
            if (shown.Cells.Count > 0) Grid(page, state, shown.Cells, title);
            else if (tab == RecentTab && !Last[state.Index].Keys.Any(Catalogue.Offered)) page.AddNote(NoRecentLine);
            else if (narrowed.Wanted.Any) page.AddNote(NothingFitsLine);
            else if (narrowed.Words.Length > 0) page.AddNote($"Nothing called '{narrowed.Words}'. Try a shorter word.");
        }

        // A search finds in all categories, so Enter shows them all.
        private static void SearchFor(State state, string words)
        {
            state.Narrowed.Words = (words ?? "").Trim();
            if (state.Narrowed.Words.Length > 0 && state.Window != null) state.Window.TabId = AllTab;
        }

        // One chip with a cross for each tag and for the search, then one that takes all off.
        private static List<MenuChip> NarrowChips(State state)
        {
            var narrowed = state.Narrowed;
            if (state.NarrowWords == narrowed.Words && state.NarrowFor.Equals(narrowed.Wanted)) return state.NarrowChips;
            state.NarrowWords = narrowed.Words;
            state.NarrowFor = narrowed.Wanted;
            var chips = MenuFilter.Choices.Where(narrowed.Wanted.Has)
                .Select(c => new MenuChip(c.Id, c.Text) { Tag = c, Cross = true, On = true }).ToList();
            if (narrowed.Words.Length > 0) chips.Add(new MenuChip(WordsChip, "\"" + narrowed.Words + "\"") { Cross = true, On = true });
            chips.Add(new MenuChip(ClearChip, ClearLabel));
            return state.NarrowChips = chips;
        }

        private static void TakeOff(State state, MenuChip chip)
        {
            if (chip.Id == ClearChip) state.Narrowed.Clear();
            else if (chip.Id == WordsChip) state.Narrowed.Words = "";
            else state.Narrowed.Wanted = state.Narrowed.Wanted.With((MenuFilter.Choice)chip.Tag);
            state.Window.Refresh();
        }

        // The funnel's page: what there is now, then a block of chips a heading.
        private static void FilterPage(MenuPage page, State state)
        {
            if (page.Player == null) return;
            var narrowed = state.Narrowed;
            var counts = View.Counts(state.Index, narrowed.Wanted, narrowed.Words);
            if (state.FoundChips == null)
                state.FoundChips = new List<MenuChip> { new MenuChip(ShowChip, ShowLabel), new MenuChip(ClearChip, ClearLabel) };
            page.AddChips(FoundLine, counts.Total == 1 ? "1 thing" : counts.Total + " things", state.FoundChips, chip =>
            {
                if (chip.Id == ShowChip)
                {
                    state.Back = false;
                    state.Window.TabId = AllTab;   // a tab's own page, even the one that's open
                    return;
                }
                state.Back |= narrowed.Wanted.Any;
                narrowed.Clear();
                state.Window.Refresh();
            });
            if (state.FilterChips == null)
                state.FilterChips = Enumerable.Range(0, MenuFilter.Headings.Length)
                    .Select(h => MenuFilter.Choices.Where(c => c.Heading == h).Select(c => new MenuChip(c.Id, c.Text) { Tag = c }).ToList())
                    .ToArray();
            int at = 0;   // the choices are heading by heading, so the chips are in their order
            for (int h = 0; h < state.FilterChips.Length; h++)
            {
                foreach (var chip in state.FilterChips[h])
                {
                    chip.On = narrowed.Wanted.Has((MenuFilter.Choice)chip.Tag);
                    chip.Count = counts.Chip[at++];
                    // Nothing to gain: grey. One that's on can always be taken off.
                    chip.Enabled = chip.On || chip.Count > 0;
                }
                page.AddChips("heading:" + h, MenuFilter.Headings[h], state.FilterChips[h], chip =>
                {
                    narrowed.Wanted = narrowed.Wanted.With((MenuFilter.Choice)chip.Tag);
                    state.Back = true;
                    state.Window.Refresh();
                }, wrap: true);
            }
        }

        private static List<MenuChip> TopChips(State state, ModPlayer player)
        {
            if (state.TopChips == null)
            {
                state.TopChips = new List<MenuChip>
                {
                    new MenuChip(FilterChip, FilterLabel) { Icon = TabIcon("filter"), SubPage = filter => Timed(() => FilterPage(filter, state)) },
                    new MenuChip(SettingsChip, SettingsLabel)
                    {
                        Icon = TabIcon("settings"),
                        SubPage = changes =>
                        {
                            state.Changes = true;
                            FurniturePage.Build(changes);
                        },
                    },
                };
                if (PaintStart != null) state.TopChips.Add(new MenuChip("paint", PaintLabel) { Icon = TabIcon("paint") });
            }
            var wanted = state.Narrowed.Wanted;
            int on = wanted.Any ? MenuFilter.Choices.Count(wanted.Has) : 0;
            state.TopChips[0].Count = on > 0 ? on : (int?)null;
            return state.TopChips;
        }

        // All first, then the groups; none on a tab without groups, which leaves the tab's name on the line.
        private static List<MenuChip> GroupChips(State state, MenuView.Shown shown)
        {
            if (state.GroupChipsFor != shown.Groups)
            {
                state.GroupChipsFor = shown.Groups;
                state.GroupChips = shown.Groups.Count == 0 ? new List<MenuChip>()
                    : new[] { MenuView.AllGroups }.Concat(shown.Groups)
                        .Select(g => new MenuChip("group:" + g, g.Length == 0 ? AllLabel : g) { Tag = g }).ToList();
            }
            foreach (var chip in state.GroupChips) chip.On = (string)chip.Tag == shown.Group;
            return state.GroupChips;
        }

        private static void Grid(MenuPage page, State state, IReadOnlyList<MenuListItem> cells, string title)
        {
            var player = page.Player;
            // IList for the kit, which takes its own copy.
            page.AddIconGrid((IList<MenuListItem>)cells, cell => Pick(page.Window, player, state.Index, (string)cell.Tag, false), new MenuIconGridOptions
            {
                CellSize = 400f,   // as large as fits: the window has a cap for each view
                FitLines = 3,
                PickText = MenuKeys.PickText,
                RestText = MenuKeys.RestText(title, cells.Count),
                OptionsText = MenuKeys.ColoursText,
                OnOptions = cell =>
                {
                    if (!cell.Locked) Pick(page.Window, player, state.Index, (string)cell.Tag, true);
                },
                Icon = cell =>
                {
                    var item = Catalogue.Find((string)cell.Tag);
                    // Asked here for a thing the work ahead hasn't come to. The kit has read the cell already: once more.
                    if (View.Ask(item)) page.Window?.Refresh();
                    // Never asked for a picture of one the game hasn't: there's nothing to load.
                    return View.Has(item) ? Icons.For(item, state.Index, TabIcon) : TabIcon(item.Tab);
                },
            });
        }

        // colour: X on the cell, which takes it and opens its colours.
        private static void Pick(ModWindow window, ModPlayer player, int index, string key, bool colour)
        {
            var item = Catalogue.Find(key);
            if (item == null || !View.Has(item)) return;
            Last[index].Took(key);
            View.Changed();
            window?.Close();
            Save(index);
            if (colour) BuildMode.TakeForColour(player, key);
            else if (item.Kind == Catalogue.Part) BuildMode.TakeShape(player, key);
            else BuildMode.Take(player, key);
        }

        private static IconParts OwnParts(string key)
        {
            var found = new List<(Mesh, Material, Matrix4x4)>();
            if (!Overlay.PreviewOf(key, found)) return null;
            var parts = new IconParts();
            foreach (var (mesh, material, matrix) in found) parts.Add(mesh, new[] { material }, matrix);
            return parts;
        }
    }
}
