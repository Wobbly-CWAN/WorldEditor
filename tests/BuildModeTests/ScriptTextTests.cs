using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BuildModeMod;
using MapOverlay;
using Xunit;

public class ScriptTextTests
{
    [Theory]
    [InlineData("", 0, "none")]
    [InlineData("checkpoint", 0, "checkpoint")]
    [InlineData("checkpoint,harbour", 0, "2 tags")]
    [InlineData("a,b,c", 0, "3 tags")]
    [InlineData("", 1, "1 value")]
    [InlineData("checkpoint", 1, "2 set")]
    [InlineData("a,b,c", 2, "5 set")]
    [InlineData("ice,mud", 0, "ice, mud")]
    [InlineData("WWWWWWWWWWWWWWWWWWWWWWWW", 0, "1 tag")]
    [InlineData("", 16, "16 values")]
    public void The_rows_value(string tags, int values, string text) =>
        Assert.Equal(text, ScriptText.Summary(tags.Split(',', StringSplitOptions.RemoveEmptyEntries), values));

    // The button row is 520 wide at most: label and value share 386 of it, and the value takes 260 at most.
    [Fact]
    public void The_rows_value_never_reaches_its_label()
    {
        Assert.Equal(179.0f, RowText.Width("For scripts", 36f), 0);
        Assert.Equal(324.7f, RowText.Width("checkpoint, 2 values  >", 32f), 0);
        var long_ = new string('W', 24);
        for (int tags = 0; tags <= 16; tags++)
            for (int values = 0; values <= 16; values++)
                foreach (var name in new[] { "a", "checkpoint", long_ })
                {
                    var text = ScriptText.Summary(Enumerable.Repeat(name, tags).ToList(), values) + "  >";
                    Assert.True(179f + RowText.Width(text, 32f) <= 386f, text);
                }
        Assert.True(RowText.Width(ScriptText.NewerShown + "  >", 32f) <= 207f);
    }

    [Theory]
    [InlineData("vehicle", "Ancient Hoverboard")]
    [InlineData("ground", "ice")]
    [InlineData("top speed of cars", "a very long text that somebody typed into this value, all of it")]
    [InlineData("ground", "a very long text that somebody typed into this value, all of it")]
    [InlineData("WWWWWWWWWWWWWWWWWWWWWWWW", "Ancient Hoverboard")]
    public void A_values_row_keeps_its_label_free(string label, string value)
    {
        string shown = RowText.Cut(value, 32f, RowText.ValueRoom(label));
        float width = RowText.Width(shown + "  >", 32f);
        Assert.True(width <= 258f, shown);
        Assert.True(width <= 118f || RowText.Width(label, 36f) + width <= 386f, shown);
        if (value == "ice") Assert.Equal("ice", shown);
        else Assert.EndsWith("...", shown);
    }

    [Fact]
    public void How_many_have_it()
    {
        Assert.Equal("Nothing has it yet.", ScriptText.Have(0));
        Assert.Equal("1 thing has it.", ScriptText.Have(1));
        Assert.Equal("12 things have it.", ScriptText.Have(12));
    }

    [Fact]
    public void A_markers_own_tags_come_first_and_once()
    {
        var used = new[] { ("Checkpoint", 4), ("harbour", 2), ("start", 1) };
        var offered = ScriptText.Offered(used, new[] { "checkpoint", "start", "change" });
        Assert.Equal(new[] { ("Checkpoint", 4), ("start", 1), ("change", 0), ("harbour", 2) }, offered.ToArray());
        Assert.Equal(used, ScriptText.Offered(used, new string[0]).ToArray());
    }

    [Fact]
    public void A_markers_ready_made_values_come_first_and_a_thing_keeps_its_own_kind()
    {
        var map = new[] { ("ground", ValueKind.Text), ("laps", ValueKind.Text) };
        var own = new (string, object)[] { ("ground", 2.0) };
        var added = new[] { ("boat", ValueKind.YesNo), ("ground", ValueKind.Text) };
        Assert.Equal(new (string, ValueKind, object)[]
        {
            ("circuit", ValueKind.YesNo, null), ("laps", ValueKind.Text, null), ("vehicle", ValueKind.Text, null),
            ("ground", ValueKind.Number, 2.0), ("boat", ValueKind.YesNo, null),
        }, ScriptText.ValueRows(true, map, own, added).ToArray());
        Assert.Equal(new[] { "ground", "laps", "boat" }, ScriptText.ValueRows(false, map, own, added).Select(r => r.Name));
    }

    [Fact]
    public void What_is_typed()
    {
        Assert.Null(ScriptText.WhyNotNumber(""));
        Assert.Null(ScriptText.WhyNotNumber("2,5"));
        Assert.Equal("A number, such as 3 or 2.5.", ScriptText.WhyNotNumber("three"));
        Assert.Null(ScriptText.WhyNotText("ice"));
        Assert.Equal("Leave out < and >.", ScriptText.WhyNotText("<b>"));
        Assert.Null(ScriptText.WhyNotName("", true));
        Assert.Null(ScriptText.WhyNotName("Boat start", false));
        Assert.Equal("At most 16 values.", ScriptText.WhyNotName("laps", true));
        Assert.Equal("Lua uses that word itself. Take another.", ScriptText.WhyNotName("end", false));
    }

    [Fact]
    public void Add_it_makes_one_row_per_name()
    {
        var draft = new ScriptDraft { Name = "laps", Kind = ValueKind.Number };
        draft.Add();
        Assert.Null(draft.Name);
        draft.Name = "laps";
        draft.Add();
        draft.Add();
        Assert.Equal(new[] { ("laps", ValueKind.Number) }, draft.Added.ToArray());
    }

    private static string Source(string file, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", file));

    // Every kind of thing's Change window has the row, directly above Delete, as many times as there are Delete rows.
    [Fact]
    public void For_scripts_is_directly_above_every_Delete_row()
    {
        var lines = Source("FurnitureWindow.cs").Split('\n').Select(l => l.Trim()).ToList();
        var deletes = Enumerable.Range(0, lines.Count).Where(i => lines[i].StartsWith("DeleteRow(page, o", StringComparison.Ordinal)).ToList();
        Assert.Equal(6, deletes.Count);
        Assert.All(deletes, i => Assert.Equal("ScriptRows.Row(page, o);", lines[i - 1]));
    }

    [Fact]
    public void Every_entry_of_the_page_has_a_picture()
    {
        string source = Source("ScriptRows.cs");
        Assert.Contains("BuildMenu.TabIcon(\"for_scripts\")", source);
        Assert.Contains("page.AddCheckbox(tag, BuildMenu.TabIcon(\"tag\")", source);
        Assert.Contains("input.Icon = BuildMenu.TabIcon(\"tag_new\");", source);
        // Every call that makes a value row or entry gives it a picture.
        foreach (var call in new[] { "AddChoice(name, BuildMenu.TabIcon(\"value_yes_no\")", "row.Icon = BuildMenu.TabIcon(\"value_number\");",
            "AddSubMenu(name, BuildMenu.TabIcon(vehicle ? \"vehicles\" : \"value_text\")", "AddButton(name, BuildMenu.TabIcon(\"value_text\")",
            "name.Icon = BuildMenu.TabIcon(\"value_new\");", "AddChoice(ScriptText.KindLabel, BuildMenu.TabIcon(\"value_new\")",
            "AddButton(ScriptText.AddLabel, BuildMenu.TabIcon(\"value_new\")", "AddCheckbox(label, BuildMenu.TabIcon(\"value_text\")",
            "another.Icon = BuildMenu.TabIcon(\"value_new\");", "Icon = BuildMenu.TabIcon(\"vehicles\")," })
            Assert.Contains(call, source);
        foreach (var name in new[] { "for_scripts", "tag", "tag_new", "value_yes_no", "value_number", "value_text", "value_new", "vehicles" })
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(Here()), "../../BuildMode/Icons", name + ".png")), name);
    }

    [Fact]
    public void Unticking_the_chosen_text_takes_the_value_off()
    {
        Assert.Equal("ice", ScriptText.Ticked("ice", true));
        Assert.Null(ScriptText.Ticked("ice", false));
        // "Not set" ticked is no value either.
        Assert.Null(ScriptText.Ticked(null, true));
        // The text page's boxes pass both ways of a press on to the map.
        Assert.Contains("on => Set(o, window, player, name, ScriptText.Ticked(text, on)), !can);", Source("ScriptRows.cs"));
    }

    private static string Here([CallerFilePath] string here = null) => here;
}
