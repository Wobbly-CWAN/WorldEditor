// What the Build window shows, kept so that a refresh makes nothing new (no game or Unity types: the offline tests compile
// it). One picture cell to an object for the life of the world, and each player's last list.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;

namespace BuildModeMod
{
    /// <summary>
    /// When the open windows are built again for what the warm-up found: twice a second at most, and once it's done. On an
    /// old version of the game it finds something in nearly every frame.
    /// </summary>
    internal sealed class WarmRefresh
    {
        private const double Apart = 0.5;
        private bool _due;
        private double _last = double.NegativeInfinity;

        internal bool Due(bool changed, bool warmed, double now)
        {
            _due |= changed;
            if (!_due || !warmed && now - _last < Apart) return false;
            _due = false;
            _last = now;
            return true;
        }
    }

    internal sealed class MenuView
    {
        /// <summary>The group "All".</summary>
        internal const string AllGroups = "";

        /// <summary>One view of one player: the cells of a tab, and the groups that have something to show.</summary>
        internal sealed class Shown
        {
            internal string Tab, Group, Words;
            internal Wanted Wanted;
            internal int Version;
            internal string Asked;   // the group that was asked for: it may have had nothing
            internal IReadOnlyList<MenuListItem> Cells;
            /// <summary>Empty on a tab without a group line.</summary>
            internal IReadOnlyList<string> Groups;
        }

        private static readonly string[] NoGroups = new string[0];

        private readonly Func<CatalogueItem, bool> _listed, _known;
        private readonly Func<CatalogueItem, MenuListItem> _make;
        private readonly Action<MenuListItem, CatalogueItem, bool> _dress;
        private readonly Dictionary<string, MenuListItem> _cells = new Dictionary<string, MenuListItem>(StringComparer.Ordinal);
        private readonly HashSet<string> _inThisGame = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<CatalogueItem>> _tabs = new Dictionary<string, List<CatalogueItem>>(StringComparer.Ordinal);
        private readonly Shown[] _shown = new Shown[4];
        private readonly Counted[] _counted = new Counted[4];
        private readonly Dictionary<string, IReadOnlyList<CatalogueItem>> _found = new Dictionary<string, IReadOnlyList<CatalogueItem>>(StringComparer.Ordinal);

        private sealed class Counted
        {
            internal Wanted Wanted;
            internal string Words;
            internal int Version;
            internal MenuFilter.Counts Counts;
        }
        // A tab's cells with nothing narrowing them, and the counts with nothing chosen: the same for every player.
        private readonly Dictionary<string, MenuListItem[]> _plain = new Dictionary<string, MenuListItem[]>(StringComparer.Ordinal);
        private MenuFilter.Counts _plainCounts;
        private IEnumerator<bool> _warm;
        private bool _warmed;
        private int _version;

        /// <param name="listed">Offered things the menu shows at all.</param>
        /// <param name="known">Whether this version of the game has it; a no isn't kept.</param>
        /// <param name="make">A cell for something the game has.</param>
        /// <param name="dress">Makes a cell that of something the game has, or hasn't.</param>
        internal MenuView(Func<CatalogueItem, bool> listed, Func<CatalogueItem, bool> known, Func<CatalogueItem, MenuListItem> make,
            Action<MenuListItem, CatalogueItem, bool> dress)
        {
            _listed = listed;
            _known = known;
            _make = make;
            _dress = dress;
        }

        /// <summary>Something a list is made from changed, for example what a player took last.</summary>
        internal void Changed() => _version++;

        /// <summary>The world unloads.</summary>
        internal void Forget()
        {
            _cells.Clear();
            _inThisGame.Clear();
            _tabs.Clear();
            _found.Clear();
            _plain.Clear();
            _plainCounts = null;
            Array.Clear(_shown, 0, _shown.Length);
            Array.Clear(_counted, 0, _counted.Length);
            _warm = null;
            _warmed = false;
            _version++;
        }

        /// <summary>A category's things, or My objects', in the catalogue's order.</summary>
        internal IReadOnlyList<CatalogueItem> Items(string tab)
        {
            if (!_tabs.TryGetValue(tab, out var items))
                _tabs[tab] = items = Catalogue.Tab(tab).Where(_listed).ToList();
            return items;
        }

        /// <summary>The same object for the same view: tab, group, tags, words and no change in between.</summary>
        internal Shown Of(int player, string tab, string group, Wanted wanted, string words, IReadOnlyList<string> recent)
        {
            var last = _shown[player];
            if (last != null && last.Version == _version && last.Wanted.Equals(wanted) && last.Tab == tab && last.Words == words
                && (last.Group == group || last.Asked == group)) return last;

            var items = Source(tab, words, recent);
            if (wanted.Any) items = items.Where(i => MenuFilter.Fits(i, wanted)).ToList();
            var groups = NoGroups;
            string chosen = AllGroups;
            if (tab != Catalogue.Recent && tab != Catalogue.Everything)
            {
                var there = new HashSet<string>(items.Select(i => i.Group), StringComparer.Ordinal);
                // Only the groups with something left to show.
                groups = Items(tab).Select(i => i.Group).Distinct().Where(there.Contains).ToArray();
                if (there.Contains(group)) chosen = group;
                if (chosen != AllGroups) items = items.Where(i => i.Group == chosen).ToList();
            }
            var cells = !wanted.Any && words.Length == 0 && chosen == AllGroups && tab != Catalogue.Recent ? PlainCells(tab) : Cells(items);
            return _shown[player] = new Shown
            {
                Tab = tab, Group = chosen, Asked = group, Wanted = wanted, Words = words, Version = _version, Cells = cells, Groups = groups,
            };
        }

        /// <summary>
        /// The cells of a category, or of Everything, with no tags, no words and group All, kept until the world goes. The
        /// array is shared by the players: nobody writes to it.
        /// </summary>
        internal MenuListItem[] PlainCells(string tab)
        {
            if (!_plain.TryGetValue(tab, out var cells)) _plain[tab] = cells = Cells(tab == Catalogue.Everything ? Found("") : Items(tab));
            return cells;
        }

        private MenuListItem[] Cells(IReadOnlyList<CatalogueItem> items)
        {
            var cells = new MenuListItem[items.Count];
            for (int i = 0; i < cells.Length; i++) cells[i] = Cell(items[i]);
            return cells;
        }

        /// <summary>The funnel's numbers over all categories, kept as the view is.</summary>
        internal MenuFilter.Counts Counts(int player, Wanted wanted, string words)
        {
            if (!wanted.Any && words.Length == 0) return _plainCounts ?? (_plainCounts = MenuFilter.Count(Found(words), wanted));
            var last = _counted[player];
            if (last != null && last.Version == _version && last.Wanted.Equals(wanted) && last.Words == words) return last.Counts;
            _counted[player] = new Counted { Wanted = wanted, Words = words, Version = _version, Counts = MenuFilter.Count(Found(words), wanted) };
            return _counted[player].Counts;
        }

        // The menu's things, or those the words find, best first. A search goes over all of them, so the last few are kept:
        // one for each player.
        internal IReadOnlyList<CatalogueItem> Found(string words)
        {
            if (_found.TryGetValue(words, out var items)) return items;
            if (_found.Count >= 4) _found.Clear();
            items = words.Length == 0 ? Catalogue.Categories().Concat(new[] { Catalogue.Mine }).SelectMany(Items).ToList()
                : Catalogue.Search(words, int.MaxValue).Where(_listed).ToList();
            return _found[words] = items;
        }

        private IReadOnlyList<CatalogueItem> Source(string tab, string words, IReadOnlyList<string> recent)
        {
            // A search finds in all categories, best first.
            var found = words.Length == 0 ? null : Found(words);
            if (tab == Catalogue.Recent)
            {
                var took = recent.Where(Catalogue.Offered).Select(Catalogue.Find).Where(_listed);
                if (found != null) took = took.Where(new HashSet<CatalogueItem>(found).Contains);
                return took.ToList();
            }
            if (tab == Catalogue.Everything) return Found(words);
            return found != null ? found.Where(i => i.Tab == tab).ToList() : Items(tab);
        }

        /// <summary>The one cell of an object.</summary>
        internal MenuListItem Cell(CatalogueItem item)
        {
            if (!_cells.TryGetValue(item.Key, out var cell)) _cells[item.Key] = cell = _make(item);
            return cell;
        }

        /// <summary>
        /// Asks the game about one thing, once it has said yes. True when its cell changed. A part of ours is always there.
        /// </summary>
        internal bool Ask(CatalogueItem item)
        {
            if (item.Kind == Catalogue.Part || _inThisGame.Contains(item.Key)) return false;
            bool known = _known(item);
            if (known) _inThisGame.Add(item.Key);
            var cell = Cell(item);
            if (cell.Locked != known) return false;
            _dress(cell, item, known);
            return true;
        }

        /// <summary>Whether the game has it, by what was asked so far or by asking now.</summary>
        internal bool Has(CatalogueItem item)
        {
            Ask(item);
            return item.Kind == Catalogue.Part || _inThisGame.Contains(item.Key);
        }

        internal bool Warmed => _warmed;

        /// <summary>
        /// One small piece of the work ahead: a category's list, then a thing's cell, the game's answer and its words for the
        /// search. True when a cell turned out to be of something this version hasn't.
        /// </summary>
        internal bool Warm()
        {
            if (_warmed) return false;
            if (_warm == null) _warm = Steps();
            if (_warm.MoveNext()) return _warm.Current;
            _warmed = true;
            _warm = null;
            return false;
        }

        private IEnumerator<bool> Steps()
        {
            var tabs = Catalogue.Categories().Concat(new[] { Catalogue.Mine }).ToList();
            foreach (var tab in tabs)
            {
                Items(tab);
                yield return false;
            }
            foreach (var tab in tabs)
            {
                foreach (var item in Items(tab))
                {
                    Cell(item);
                    Catalogue.WarmSearch(item);
                    yield return Ask(item);
                }
            }
            // What the first build of Everything, and of each tab, would otherwise make.
            Found("");
            yield return false;
            foreach (var tab in tabs.Concat(new[] { Catalogue.Everything }))
            {
                PlainCells(tab);
                yield return false;
            }
            Counts(0, default(Wanted), "");
            yield return false;
        }
    }
}
