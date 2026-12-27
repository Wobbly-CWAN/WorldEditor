using System;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using Xunit;

// The funnel: what fits, and the number on each chip.
public class MenuFilterTests
{
    private static readonly List<CatalogueItem> All = Catalogue.All.SelectMany(p => p.Items).Where(i => Catalogue.Offered(i.Key)).ToList();

    private static MenuFilter.Choice Chip(string text) => MenuFilter.Choices.Single(c => c.Text == text);

    private static Wanted On(params string[] texts) => texts.Aggregate(default(Wanted), (w, t) => w.With(Chip(t)));

    private static bool Has(CatalogueItem i, string tag) => (i.Tags & Catalogue.TagBit(tag)) != 0;

    private static List<CatalogueItem> Fitting(Wanted wanted) => All.Where(i => MenuFilter.Fits(i, wanted)).ToList();

    [Fact]
    public void TheHeadingsAndTheirChips()
    {
        Assert.Equal(new[] { "Size", "Themes", "Places", "What it does", "Good to know" }, MenuFilter.Headings);
        Assert.Equal(new[] { 6, 14, 7, 9, 5 }, MenuFilter.Headings.Select((_, h) => MenuFilter.Choices.Count(c => c.Heading == h)));
        Assert.Equal("fits in your arms, to 1.2 m", MenuFilter.Choices[0].Text);
        Assert.Equal("giant, over 25 m", MenuFilter.Choices[5].Text);
        Assert.Equal(MenuFilter.Choices.OrderBy(c => c.Heading).ToList(), MenuFilter.Choices);
        Assert.Equal(MenuFilter.Choices.Count, MenuFilter.Choices.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void WithinAHeadingAnyFitsAndBetweenHeadingsAllMust()
    {
        Assert.Equal(All.Where(i => Has(i, "Jungle") || Has(i, "Pirate")), Fitting(On("Jungle", "Pirate")));
        Assert.Equal(All.Where(i => Has(i, "Jungle") && Has(i, "bouncy")), Fitting(On("Jungle", "bouncy")));
        Assert.NotEmpty(Fitting(On("Jungle", "bouncy")));
        Assert.Equal(All.Where(i => i.Band == 2 && Has(i, "Castle")), Fitting(On("door or sofa, to 4.5 m", "Castle")));
        Assert.Equal(All.Where(i => i.Band == 0 || i.Band == 5), Fitting(On("fits in your arms, to 1.2 m", "giant, over 25 m")));
        Assert.Equal(All, Fitting(On("works", "doesn't work")));
        Assert.Equal(All, Fitting(default(Wanted)));
        Assert.False(On("Jungle", "Jungle").Any);
    }

    // Against the plain meaning of the number: what has the chip and fits everything outside its heading.
    [Theory]
    [InlineData("")]
    [InlineData("Jungle")]
    [InlineData("Jungle|bouncy")]
    [InlineData("Jungle|Pirate|glows|car, to 9 m")]
    [InlineData("Kitchen|can be painted|your size, to 2.2 m")]
    public void TheNumbersAreWhatFitsTheOtherHeadings(string on)
    {
        var wanted = On(on.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        var counts = MenuFilter.Count(All, wanted);
        for (int c = 0; c < MenuFilter.Choices.Count; c++)
        {
            var chip = MenuFilter.Choices[c];
            var others = MenuFilter.Choices.Where(o => o.Heading != chip.Heading && wanted.Has(o)).Aggregate(default(Wanted), (w, o) => w.With(o));
            var alone = default(Wanted).With(chip);
            Assert.True(All.Count(i => MenuFilter.Fits(i, others) && MenuFilter.Fits(i, alone)) == counts.Chip[c], chip.Text);
        }
        var fitting = Fitting(wanted);
        Assert.Equal(fitting.Count, counts.Total);
        Assert.All(Catalogue.Categories(), tab => Assert.Equal(fitting.Count(i => i.Tab == tab), counts.In(tab)));
    }

    private static MenuView View() => new MenuView(_ => true, _ => true, item => new MenuListItem(item.Name) { Key = item.Key },
        (cell, item, known) => { });

    [Fact]
    public void TheViewShowsWhatFitsAndKeepsItsNumbers()
    {
        var view = View();
        var none = new string[0];
        var wanted = On("Jungle", "bouncy");
        var all = view.Of(0, Catalogue.Everything, "", wanted, "", none);
        Assert.Equal(Fitting(wanted).Select(i => i.Key).OrderBy(k => k), all.Cells.Select(c => c.Key).OrderBy(k => k));
        var counts = view.Counts(0, wanted, "");
        Assert.Same(counts, view.Counts(0, wanted, ""));
        Assert.Equal(all.Cells.Count, counts.Total);
        Assert.NotSame(counts, view.Counts(0, On("Jungle"), ""));
        // A category with nothing of it has no groups and no cells.
        string empty = Catalogue.Categories().First(t => counts.In(t) == 0);
        var shown = view.Of(0, empty, "", wanted, "", none);
        Assert.Equal((0, 0), (shown.Cells.Count, shown.Groups.Count));
        // A search is made once, whatever tags and tabs look at it after.
        Assert.Same(view.Found("boat"), view.Found("boat"));
        // The search counts too, and Recent is narrowed like the rest.
        var boats = view.Counts(0, default(Wanted), "boat");
        Assert.Equal(Catalogue.Search("boat", int.MaxValue).Count, boats.Total);
        var took = new[] { all.Cells[0].Key, Catalogue.Tab("food")[0].Key };
        view.Changed();
        Assert.Equal(new[] { took[0] }, view.Of(0, Catalogue.Recent, "", wanted, "", took).Cells.Select(c => c.Key));
    }
}
