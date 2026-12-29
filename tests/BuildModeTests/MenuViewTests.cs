using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using Xunit;

// What the Build window keeps between two builds of its page.
public class MenuViewTests
{
    private static readonly string[] None = new string[0];

    private int _made, _asked;
    private readonly HashSet<string> _missing = new HashSet<string>();

    private MenuView View() => new MenuView(_ => true, item => { _asked++; return !_missing.Contains(item.Key); },
        item => { _made++; return new MenuListItem(item.Name) { Key = item.Key, Tag = item.Key }; },
        (cell, item, known) => cell.Locked = !known);

    private static IEnumerable<string> Keys(MenuView.Shown shown) => shown.Cells.Select(c => c.Key);

    [Fact]
    public void TheSameViewIsTheSameListAndMakesNothing()
    {
        var view = View();
        foreach (var tab in new[] { Catalogue.Everything, "furniture", Catalogue.Recent })
        {
            var first = view.Of(0, tab, MenuView.AllGroups, default(Wanted), "", None);
            view.Of(0, tab, MenuView.AllGroups, default(Wanted), "", None);   // once through, so that nothing is left to compile
            long before = GC.GetAllocatedBytesForCurrentThread();
            var again = view.Of(0, tab, MenuView.AllGroups, default(Wanted), "", None);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Same(first, again);
            Assert.True(bytes < 1024, tab + ": " + bytes + " bytes");
        }
    }

    [Fact]
    public void WhatChangesTheViewMakesANewListOfTheSameCells()
    {
        var view = View();
        var all = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        int made = _made;
        var chairs = view.Of(0, "furniture", "Chairs", default(Wanted), "", None);
        Assert.NotSame(all, chairs);
        Assert.Equal("Chairs", chairs.Group);
        Assert.InRange(chairs.Cells.Count, 1, all.Cells.Count - 1);
        Assert.Same(all.Cells[0], view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None).Cells[0]);
        var now = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        Assert.NotSame(now, view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "sofa", None));
        now = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        Assert.NotSame(now, view.Of(0, "furniture", MenuView.AllGroups, new Wanted { Tags = 2UL }, "", None));
        now = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        view.Changed();
        Assert.NotSame(now, view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None));
        Assert.Equal(made, _made);   // one cell to an object
        view.Forget();
        view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        Assert.Equal(made + all.Cells.Count, _made);
    }

    [Fact]
    public void TwoPlayersDontDisturbEachOther()
    {
        var view = View();
        var one = view.Of(0, "food", MenuView.AllGroups, default(Wanted), "", None);
        var two = view.Of(1, "furniture", "Chairs", default(Wanted), "", None);
        Assert.Same(one, view.Of(0, "food", MenuView.AllGroups, default(Wanted), "", None));
        Assert.Same(two, view.Of(1, "furniture", "Chairs", default(Wanted), "", None));
    }

    [Fact]
    public void GroupsAreTheOnesWithSomethingAndAGroupWithNothingIsAll()
    {
        var view = View();
        var furniture = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None);
        Assert.Equal(Catalogue.Tab("furniture").Select(i => i.Group).Distinct(), furniture.Groups);
        var sofas = view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "sofa", None);
        Assert.True(sofas.Groups.Count < furniture.Groups.Count);
        Assert.All(sofas.Groups, g => Assert.Contains(Keys(sofas), k => Catalogue.Find(k).Group == g));
        var gone = view.Of(0, "furniture", "Chairs", default(Wanted), "sofa", None);
        Assert.Equal(sofas.Groups.Contains("Chairs") ? "Chairs" : MenuView.AllGroups, gone.Group);
        var none = view.Of(0, "furniture", "Chairs", default(Wanted), "zzz", None);
        Assert.Equal((0, 0, MenuView.AllGroups), (none.Cells.Count, none.Groups.Count, none.Group));
        Assert.Same(none, view.Of(0, "furniture", "Chairs", default(Wanted), "zzz", None));   // asking again for the gone group is no change
    }

    [Fact]
    public void EverythingIsTheCategoriesInOrderAndNeitherItNorRecentHasGroups()
    {
        var view = View();
        var all = view.Of(0, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "", None);
        Assert.Equal(Catalogue.Categories().SelectMany(Catalogue.Tab).Select(i => i.Key), Keys(all));
        Assert.Equal(1261 + 18, all.Cells.Count);
        Assert.Empty(all.Groups);
        string gone = Catalogue.All.SelectMany(p => p.Items).First(i => !Catalogue.Offered(i.Key)).Key;
        var took = new[] { Keys(all).Last(), gone, "nothing of ours", Keys(all).First() };
        view.Changed();
        var recent = view.Of(0, Catalogue.Recent, MenuView.AllGroups, default(Wanted), "", took);
        Assert.Equal(new[] { took[0], took[3] }, Keys(recent));
        Assert.Empty(recent.Groups);
    }

    [Fact]
    public void ASearchFindsInAllCategoriesAndACategoryShowsItsShare()
    {
        var view = View();
        var found = view.Of(0, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "boat", None);
        Assert.Equal(Catalogue.Search("boat", int.MaxValue).Select(i => i.Key), Keys(found));
        Assert.True(found.Cells.Select(c => Catalogue.Find(c.Key).Tab).Distinct().Count() > 1);
        var vehicles = view.Of(0, "vehicles", MenuView.AllGroups, default(Wanted), "boat", None);
        Assert.Equal(Keys(found).Where(k => Catalogue.Find(k).Tab == "vehicles"), Keys(vehicles));
        Assert.NotEmpty(vehicles.Cells);
    }

    [Fact]
    public void TheWorkAheadMakesEveryCellAndAsksOnceAndAThingTheGameHasntIsLocked()
    {
        var chair = Catalogue.Tab("furniture").First(i => i.Kind != Catalogue.Part);
        _missing.Add(chair.Key);
        var view = View();
        int steps = 0, turnedOut = 0;
        while (!view.Warmed && steps++ < 10000)
            if (view.Warm()) turnedOut++;
        Assert.Equal(1, turnedOut);
        Assert.Equal((1279, 1261), (_made, _asked));
        var all = view.Of(0, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "", None);
        Assert.Equal((1279, 1261), (_made, _asked));
        Assert.True(all.Cells.Single(c => c.Key == chair.Key).Locked);
        Assert.False(view.Has(chair));
        _missing.Clear();   // a no isn't kept
        Assert.True(view.Ask(chair));
        Assert.False(view.Cell(chair).Locked);
        Assert.True(view.Has(chair));
        Assert.Equal((1279, 1263), (_made, _asked));
    }

    [Fact]
    public void AfterTheWorkAheadTheFirstBuildOfEverythingMakesNothing()
    {
        // Once through on another, so that nothing is left to compile.
        var other = View();
        while (!other.Warmed) other.Warm();
        foreach (var tab in new[] { Catalogue.Everything, "furniture" }) other.Of(0, tab, MenuView.AllGroups, default(Wanted), "", None);
        var view = View();
        while (!view.Warmed) view.Warm();
        long before = GC.GetAllocatedBytesForCurrentThread();
        var all = view.Of(0, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "", None);
        var counts = view.Counts(0, default(Wanted), "");
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(bytes < 2048, bytes + " bytes");   // a list of 1,279 cells alone is over 10,000
        Assert.Same(view.PlainCells(Catalogue.Everything), all.Cells);
        Assert.Same(counts, view.Counts(1, default(Wanted), ""));
        Assert.Same(all.Cells, view.Of(1, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "", None).Cells);
        view.Changed();   // what a player took changes Recent, not the other tabs
        Assert.Same(all.Cells, view.Of(0, Catalogue.Everything, MenuView.AllGroups, default(Wanted), "", None).Cells);
        var cells = view.PlainCells("furniture");
        Assert.Same(cells, view.Of(0, "furniture", MenuView.AllGroups, default(Wanted), "", None).Cells);
        Assert.NotSame(cells, view.Of(0, "furniture", "Chairs", default(Wanted), "", None).Cells);
        view.Forget();
        Assert.NotSame(cells, view.PlainCells("furniture"));
        Assert.NotSame(counts, view.Counts(0, default(Wanted), ""));
    }

    [Fact]
    public void TheWindowIsBuiltInTheOrderThatKeepsItsTopInPlace()
    {
        string menu = Source("BuildMenu.cs");
        int search = menu.IndexOf("page.AddSearch(", StringComparison.Ordinal), chips = menu.IndexOf("page.AddChips(GroupLine", StringComparison.Ordinal);
        int grid = menu.IndexOf("Grid(page, state, shown.Cells, title)", StringComparison.Ordinal);
        Assert.True(search > 0 && search < chips && chips < grid, $"{search} {chips} {grid}");
        foreach (var line in new[]
        {
            "Dim = () => Empty(state, id),", "Size = ModWindowSize.ExtraWide,", "Placement = ModWindowPlacement.Centered,", "CellSize = 400f,", "PickText = MenuKeys.PickText,", "TabsText = MenuKeys.TabsText,", "RestText = MenuKeys.RestText(title, cells.Count),",
            "OptionsText = MenuKeys.ColoursText,", "View.Of(state.Index, tab, state.Group, narrowed.Wanted,", "FurniturePage.Build(changes);",
            "new MenuChip(FilterChip, FilterLabel)", "page.AddChips(NarrowLine, null,", "Narrowings[i].Clear();", "narrowing.Clear();",
            "if (state.Back && state.Tab == tab && tab != AllTab && state.Window != null) state.Window.TabId = AllTab;",
            "state.Window.TabId = AllTab;", "new[] { RecentTab, AllTab }.Concat(Catalogue.Categories())",
        })
            Assert.Contains(line, menu);
        // Settings is the chip at the top, and there's no row or Paint button for it to fall back on.
        Assert.DoesNotContain("AddSubMenu(", menu);
        Assert.Contains("if (PaintStart != null)", menu);
        Assert.Contains("BuildMenu.WorldLoaded();", Source("Plugin.cs"));
        Assert.DoesNotContain("Settings and changes", Source("FurnitureWindow.cs"));
    }

    private static string Source(string file, [CallerFilePath] string here = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", file));
}
