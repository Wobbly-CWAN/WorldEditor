using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BuildModeMod;
using Xunit;

/// <summary>
/// Build Mode closes while a script's game mode is in control. The order of things runs here on stand-ins; that the mod's
/// own calls are the ones handed in is read from its sources. What happens to the map's file is in
/// Map Overlay's OverlayListTests/LeavingTests.
/// </summary>
public class ModeClosesTests
{
    // Two players' sessions, as Build Mode hands them over, and what was done in which order.
    private sealed class Stand
    {
        internal readonly List<string> Waiting = new List<string>(), Sessions = new List<string>(), Log = new List<string>();
        internal string Broken;   // "step player" that throws
        internal int Errors;

        private void Step(string what, string player)
        {
            if (Broken == what + " " + player) throw new InvalidOperationException(Broken);
            Log.Add(what + " " + player);
        }

        internal void Changed(bool allowed, string name) =>
            ModeRule.Changed(allowed, name, Waiting, Waiting.Clear, Sessions, s => s, p => Step("keep", p), p => Step("menu", p),
                s => { Step("leave", s); Sessions.Remove(s); }, (p, line) => Step("say[" + line + "]", p), e => Errors++);
    }

    private const string Line = "say[Build Mode closed: Race is starting.]";

    [Fact]
    public void What_was_typed_is_kept_before_anything_closes()
    {
        var stand = new Stand { Sessions = { "a" } };
        stand.Changed(false, "Race");
        Assert.Equal(new[] { "keep a", "menu a", "leave a", Line + " a" }, stand.Log);
    }

    [Fact]
    public void Two_builders_both_close_and_both_are_told()
    {
        var stand = new Stand { Sessions = { "a", "b" } };
        stand.Changed(false, "Race");   // leaving takes a session out of the list that was handed over
        Assert.Empty(stand.Sessions);
        Assert.Equal(new[] { "keep a", "menu a", "leave a", Line + " a", "keep b", "menu b", "leave b", Line + " b" }, stand.Log);
    }

    [Theory]
    [InlineData("keep a")]
    [InlineData("menu a")]
    [InlineData("leave a")]
    public void An_error_at_one_doesnt_stop_the_other(string broken)
    {
        var stand = new Stand { Sessions = { "a", "b" }, Broken = broken };
        stand.Changed(false, "Race");
        Assert.Equal(1, stand.Errors);
        Assert.Contains("leave b", stand.Log);
        Assert.Contains(Line + " a", stand.Log);
        if (broken != "leave a") Assert.Contains("leave a", stand.Log);
    }

    [Fact]
    public void A_waiting_request_is_forgotten_and_its_player_told()
    {
        var stand = new Stand { Waiting = { "a" } };
        stand.Changed(false, "Race");
        Assert.Empty(stand.Waiting);
        Assert.Equal(new[] { Line + " a" }, stand.Log);
    }

    [Fact]
    public void From_one_mode_to_the_next_nothing_more_is_said_and_the_refusal_names_the_new_one()
    {
        var stand = new Stand { Sessions = { "a" } };
        stand.Changed(false, "Race");
        stand.Log.Clear();
        stand.Changed(false, "Football");   // no free roam in between
        Assert.Empty(stand.Log);
        Assert.Equal("Build Mode is closed while Football is running.", ModeRule.Refusal(false, "Football"));
    }

    [Fact]
    public void Free_roam_closes_nothing_and_opens_nothing()
    {
        var stand = new Stand { Sessions = { "a" }, Waiting = { "b" } };
        stand.Changed(true, null);
        Assert.Empty(stand.Log);
        Assert.Equal((1, 1), (stand.Sessions.Count, stand.Waiting.Count));
    }

    [Fact]
    public void After_the_world_is_gone_nothing_happens()
    {
        var stand = new Stand();
        stand.Changed(false, "Race");
        Assert.Empty(stand.Log);
        Assert.Equal(0, stand.Errors);
    }

    [Fact]
    public void The_texts()
    {
        Assert.Null(ModeRule.Refusal(true, "Race"));
        Assert.Equal("Build Mode is closed while Race is running.", ModeRule.Refusal(false, "Race"));
        Assert.Equal("Build Mode is closed while a game mode is running.", ModeRule.Refusal(false, ""));
        Assert.Equal("Build Mode closed: a game mode is starting.", ModeRule.Closed(null));
        Assert.Equal("building", ModeRule.Feature);
    }

    [Fact]
    public void A_press_is_asked_when_it_is_made()
    {
        var log = new List<string>();
        void Press(bool allowed, string name) => ModeRule.Press(allowed, name, log.Add, () => log.Add("done"));
        Press(true, null);
        Press(false, "Race");
        Assert.Equal(new[] { "done", "Build Mode is closed while Race is running." }, log);
    }

    // ---- the mod's own calls

    private static string Here(string path, [CallerFilePath] string here = null) => Path.Combine(Path.GetDirectoryName(here), path);

    private static string Source(string file, [CallerFilePath] string here = null) =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", file)).Replace("\r\n", "\n");

    private const string Ask = "if (ModeRule.Refusal(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name) is string game) { Say(player, game); return; }";

    private static string Body(string source, string from, string to)
    {
        int at = source.IndexOf(from, StringComparison.Ordinal), end = source.IndexOf(to, at + from.Length, StringComparison.Ordinal);
        Assert.True(at >= 0 && end > at, from);
        return source.Substring(at, end - at);
    }

    [Fact]
    public void A_request_asks_after_the_open_maps_own_line_and_before_anything_else()
    {
        string request = Body(Source("BuildMode.cs"), "internal static void Request(", "private static void Switch(");
        int map = request.IndexOf("Overlay.SessionSays"), mode = request.IndexOf(Ask);
        Assert.True(map >= 0 && mode > map);
        Assert.True(mode < request.IndexOf("Sessions.TryGetValue"));
    }

    [Fact]
    public void A_start_asks_first() // a request can wait while a mode starts
    {
        string start = Body(Source("BuildMode.cs"), "internal static void Start(", "ModFlyCamera.Start(");
        int mode = start.IndexOf(Ask);
        Assert.True(mode >= 0 && mode < start.IndexOf("Overlay.CanEdit"));
    }

    [Fact]
    public void The_mods_own_calls_are_the_ones_handed_over()
    {
        Assert.Contains("ModeRule.Changed(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name, Pending.Keys, Pending.Clear,\n"
            + "                Sessions.Values, s => s.Player, p => FurnitureWindow.KeepTyped(p), BuildMenu.Close, Leave, Say,", Source("BuildMode.cs"));
        string plugin = Source("Plugin.cs");
        Assert.Contains("ModGameMode.Changed += BuildMode.CloseForMode;", plugin);
        Assert.Contains("ModGameMode.Changed -= BuildMode.CloseForMode;", plugin);
    }

    // The settings pages: each button that changes the world, once.
    [Theory]
    [InlineData("page.AddButton(OnButton, () => Press(player, () => Say(player, Overlay.TurnProtectionOn(player))));")]
    [InlineData("page.AddButton(OffButton, () => Press(player, () => Say(player, Overlay.TurnProtectionOff(player))));")]
    [InlineData("Action remove = () => Press(player, () =>")]
    [InlineData("Action press = () => Press(player, () =>")]
    [InlineData("BuildMenu.TabIcon(\"back_to_spot\"), () => Press(player, () =>")]
    [InlineData("\"Take off the list\" : \"Put back\", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));")]
    [InlineData("page.AddButton(\"Put it back\", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));")]
    [InlineData("page.AddButton(\"Let loose\", () => Press(page.Player, () => Overlay.Restore(c, page.Player)));")]
    [InlineData("page.AddButton(\"Original look\", () => Press(page.Player, () =>")]
    public void A_settings_button_that_changes_the_world_asks_at_the_press(string code) => Assert.Contains(code, Source("FurniturePage.cs"));

    [Fact]
    public void The_settings_pages_ask_the_one_rule()
    {
        string page = Source("FurniturePage.cs");
        Assert.Contains("ModeRule.Press(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name, why => Say(player, why), press);", page);
        // A new button is looked at: it changes the world (above) or only what the player sees.
        Assert.Equal(13, Regex.Matches(page, @"page\.AddButton\(").Count);
    }

    // The game tests' own packs are there while the test builds, so they have no game mode: one would close Build Mode.
    // Two files have modes on purpose: M74's failing one, and the looks a mode gives the markers.
    [Fact]
    public void The_self_tests_packs_have_no_mode_where_they_build()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(Here("../../BuildModeSelfTest/RunDHear.cs")));
        var files = Directory.GetFiles(dir, "*.cs");
        string[] With(string text) => files.Where(f => File.ReadAllText(f).Contains(text)).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "RunDGameLooks.cs", "RunDRoundModes.cs" }, With("modes.register{"));
        Assert.Equal(new[] { "RunDGameLooks.cs", "RunDRoundModes.cs" }, With("\"\"modes\"\""));
        Assert.Empty(With("leave_on"));
    }

    // Leave puts things back: the colour looked at, the question, the window, the stroke, the hand, then the camera.
    [Fact]
    public void Leaving_is_as_it_was()
    {
        string leave = Body(Source("BuildMode.cs"), "private static void Leave(Session s)", "internal static bool Idle(");
        var calls = new[] { "ColourWindow.Close", "DeleteQuestion.Close", "FurnitureWindow.Close", "PaintMode.Leave", "PutBack(s)", "Cancel(s)", "Camera.Stop" };
        var at = calls.Select(c => leave.IndexOf(c, StringComparison.Ordinal)).ToArray();
        Assert.All(at, i => Assert.True(i >= 0));
        Assert.Equal(at.OrderBy(i => i), at);
    }

    // A step that throws while Build Mode closes for a mode mustn't leave the builder flying and building.
    [Fact]
    public void The_camera_stops_whatever_fails_before_it()
    {
        string leave = Body(Source("BuildMode.cs"), "private static void Leave(Session s)", "internal static bool Idle(");
        int done = leave.IndexOf("finally", StringComparison.Ordinal);
        Assert.True(done > leave.IndexOf("Cancel(s)", StringComparison.Ordinal) && done < leave.IndexOf("Camera.Stop", StringComparison.Ordinal));
    }

    [Fact]
    public void A_builder_left_over_when_a_mode_runs_is_sent_out()
    {
        string tick = Body(Source("BuildMode.cs"), "internal static void Tick()", "private static void StartWaiting()");
        int mode = tick.IndexOf("if (!ModGameMode.Allows(ModeRule.Feature)) Leave(s);", StringComparison.Ordinal);
        Assert.True(mode >= 0 && mode < tick.IndexOf("Overlay.CanEdit", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("FurnitureWindow.cs", "if (!o.IsValid || !KeepTyped(player)) return;\n                window.Close();\n                FineTune.Ask(")]
    [InlineData("FurnitureWindow.cs", "() => { if (KeepTyped(player)) DeleteQuestion.Ask(player, \"the whole \" + kit,")]
    [InlineData("FurnitureWindow.cs", "if (!o.IsValid || !KeepTyped(player)) return;\n                window.Close();\n                BuildingHand.Ask(")]
    [InlineData("FurnitureWindow.cs", "if (!KeepTyped(player)) return;\n                window.Close();\n                ColourWindow.Open(player, o, () => Open(player, o), now);")]
    [InlineData("FurnitureWindow.cs", "() => { if (KeepTyped(player)) AskDelete(player, window, o); });")]
    [InlineData("FurnitureWindow.cs", "if (!KeepTyped(player)) return;\n                window.Close();\n                ColourWindow.Open(player, o, () => Open(player, o), null, Overlay.LightPart);")]
    [InlineData("FurnitureWindow.cs", "Action kept = () => { if (KeepTyped(player)) press(); };")]
    [InlineData("FurnitureWindow.cs", "if (!KeepTyped(player)) return;\n                window.Close();\n                ColourWindow.Open(player, o, () => Open(player, o));")]
    [InlineData("FurnitureWindow.cs", "if (!o.IsValid || !KeepTyped(player)) return;\n                string name = Overlay.NameOf(o);\n                if (!Overlay.BackToSpot(")]
    [InlineData("Linking.cs", "if (!o.IsValid || !FurnitureWindow.KeepTyped(player)) return;\n                window.Close();")]
    public void A_button_that_closes_the_pieces_window_keeps_what_was_typed(string file, string code) => Assert.Contains(code, Source(file));

    // A new button that closes the window belongs in the list above.
    [Fact]
    public void There_are_no_other_such_buttons()
    {
        Assert.Equal(9, Regex.Matches(Source("FurnitureWindow.cs"), @"KeepTyped\(player\)\) ").Count);
        Assert.Equal(9, Regex.Matches(Source("FurnitureWindow.cs"), @"window\??\.Close\b").Count);
        Assert.Single(Regex.Matches(Source("Linking.cs"), @"window\.Close\(\)"));
    }
}
