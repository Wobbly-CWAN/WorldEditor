using BuildModeSelfTest;
using System.Linq;
using Xunit;

public class RunDWordsTests
{
    private static string[] W(string only) => RunWords.Split(only);

    // Both launches of Run D play a world of their own behind the spawn gate.
    [Theory]
    [InlineData("rund mods:both")]
    [InlineData("rund mods:build s:1")]
    [InlineData("rundmap")]
    public void RunDIsGated(string only)
    {
        Assert.True(RunWords.Gated(only));
        Assert.True(RunWords.NewWorld(only));
    }

    [Theory]
    [InlineData("rund s:12")]
    [InlineData("rund s:-1")]
    [InlineData("rund s:")]
    [InlineData("rund mods:map")]
    [InlineData("rund frist")]
    public void AWrongWordIsNamed(string only) => Assert.Single(RunDWords.Unknown(W(only)));

    [Fact]
    public void RightWordsAreKnown() => Assert.Empty(RunDWords.Unknown(W("rund mods:both s:0 s:1 s:11")));

    [Fact]
    public void WithoutNamedSectionsAllAreAsked()
    {
        Assert.Equal(12, RunDWords.Names.Length);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, RunDWords.Asked(W("rund mods:both")));
        Assert.Equal(new[] { 2, 7 }, RunDWords.Asked(W("rund s:7 s:2 s:0 s:7")));
        Assert.Empty(RunDWords.Asked(W("rund s:0")));
    }

    [Theory]
    [InlineData("rund mods:both", "both")]
    [InlineData("rund mods:build", "build")]
    [InlineData("rund", null)]
    [InlineData("rund mods:both mods:build", null)]
    [InlineData("rund mods:map", null)]
    public void TheModsAreSaidOnce(string only, string mods) => Assert.Equal(mods, RunDWords.Mods(W(only)));

    [Theory]
    [InlineData("rund s:lamps", true)]
    [InlineData("rund mods:both", true)]
    [InlineData("rund s:mark", false)]
    public void TheLampsRunWhenNamedOrWhenNoneIs(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsLamps(W(only)));
    }

    [Theory]
    [InlineData("rund s:winleft", true)]
    [InlineData("rund s:win s:winleft", false)]
    [InlineData("rund s:win", false)]
    [InlineData("rund mods:both", false)]
    public void TheThingsThatLeftTheMenuRunAloneWhenNamed(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsWinLeft(W(only)));
        if (only.Contains("winleft")) Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Theory]
    [InlineData("rund s:7house", true, false, false)]
    [InlineData("rund s:7car", false, true, false)]
    [InlineData("rund s:7 s:7house s:7car", false, false, false)]
    [InlineData("rund s:7b s:7car", false, false, false)]
    [InlineData("rund s:lampten s:twister s:doorstream", false, false, true)]
    public void ThePartsRunAloneWhenNamed(string only, bool building, bool car, bool others)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(building, RunDWords.RunsBuilding7(W(only)));
        Assert.Equal(car, RunDWords.RunsCarWay(W(only)));
        Assert.Equal(others, RunDWords.OnlyStreamed(W(only)) && RunDWords.RunsDoors(W(only)));
        Assert.Equal(others, RunDWords.OnlyTwister(W(only)) && RunDWords.RunsPose(W(only)));
        Assert.Equal(others, RunDWords.OnlyHall(W(only)) && RunDWords.RunsLamps(W(only)));
    }

    [Theory]
    [InlineData("rund s:7car s:11spot s:doorpick", true, true)]
    [InlineData("rund s:11 s:11spot", false, false)]
    [InlineData("rund s:doors", false, false)]
    [InlineData("rund", false, false)]
    public void TheMissionPlaceAndTheDoorsPickedUpRunAloneWhenNamed(string only, bool spot, bool doors)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(spot, RunDWords.RunsSpot(W(only)));
        Assert.Equal(doors, RunDWords.RunsDoorPick(W(only)));
    }

    [Theory]
    [InlineData("rund s:roofpress", true, true)]
    [InlineData("rund s:roofpress s:roofsc", true, true)]
    [InlineData("rund s:roofpress s:roofs", false, true)]
    [InlineData("rund s:roofpress s:roofsb", false, true)]
    [InlineData("rund s:roofsc", false, true)]
    [InlineData("rund", false, true)]
    [InlineData("rund s:7", false, false)]
    public void TheRoofsPressRunsAloneWhenNamed(string only, bool press, bool roofs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(press, RunDWords.RunsRoofPress(W(only)));
        Assert.Equal(roofs, RunDWords.RunsRoofs(W(only)));
        if (only == "rund s:roofpress") Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Theory]
    [InlineData("rund s:win3", true)]
    [InlineData("rund s:win s:win3", false)]
    [InlineData("rund mods:both", false)]
    public void TheWindowWithThreeRunsAloneWhenNamed(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsWinThree(W(only)));
        if (only.Contains("s:win3")) Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Theory]
    [InlineData("rund s:ironrun", true)]
    [InlineData("rund s:buttonsfix4 s:ironrun", false)]
    [InlineData("rund mods:both", false)]
    public void TheIronDoorsRunRunsAloneWhenNamed(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsIronRun(W(only)));
        if (only.Contains("s:ironrun")) Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Theory]
    [InlineData("rund s:besidedoor", true, true)]
    [InlineData("rund s:besidedoor s:win", true, true)]
    [InlineData("rund s:doors s:besidedoor", false, true)]
    [InlineData("rund s:doorsfix s:besidedoor", false, true)]
    [InlineData("rund s:lamps", false, false)]
    public void TheThingsBesideADoorRunAloneWhenNamed(string only, bool alone, bool doors)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(alone, RunDWords.OnlyBeside(W(only)));
        Assert.Equal(doors, RunDWords.RunsDoors(W(only)));
        if (only == "rund s:besidedoor") Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Fact]
    public void ThePartsAskForNoNumberedSection() =>
        Assert.Empty(RunDWords.Asked(W("rund s:7house s:7car s:doorstream s:twister s:lampten s:11spot s:doorpick s:win3 s:ironrun s:besidedoor")));

    [Theory]
    [InlineData("rund s:doorsfix s:doorstream")]
    [InlineData("rund s:pose s:twister")]
    [InlineData("rund s:lamps s:lampten")]
    public void AWholeSectionNamedBeatsItsPart(string only) =>
        Assert.False(RunDWords.OnlyStreamed(W(only)) || RunDWords.OnlyTwister(W(only)) || RunDWords.OnlyHall(W(only)));

    [Fact]
    public void NamingTheLampsAsksForNoNumberedSection() => Assert.Empty(RunDWords.Asked(W("rund s:lamps")));

    [Theory]
    [InlineData("rund s:win", true)]
    [InlineData("rund", true)]
    [InlineData("rund s:lamps", false)]
    public void TheWindowRunsWhenNamedOrWhenNoneIs(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsWin(W(only)));
    }

    [Fact]
    public void NamingTheWindowAsksForNoNumberedSection() => Assert.Empty(RunDWords.Asked(W("rund s:win")));

    [Theory]
    [InlineData("rund s:walls", true)]
    [InlineData("rund", true)]
    [InlineData("rund s:lamps", false)]
    public void TheWallsRunWhenNamedOrWhenNoneIs(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsWalls(W(only)));
    }

    [Fact]
    public void NamingTheWallsAsksForNoNumberedSection() => Assert.Empty(RunDWords.Asked(W("rund s:walls")));

    [Theory]
    [InlineData("rund s:doors", true)]
    [InlineData("rund s:doorsfix", true)]
    [InlineData("rund", true)]
    [InlineData("rund s:walls", false)]
    public void TheDoorsRunWhenNamedOrWhenNoneIs(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsDoors(W(only)));
        if (only.Contains("s:")) Assert.Empty(RunDWords.Asked(W(only)));
    }

    [Theory]
    [InlineData("rund s:hung", true)]
    [InlineData("rund s:hungfix", true)]
    [InlineData("rund", true)]
    [InlineData("rund s:doors", false)]
    public void TheWallThingsRunWhenNamedOrWhenNoneIs(string only, bool runs)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(runs, RunDWords.RunsHung(W(only)));
    }

    [Theory]
    [InlineData("rund s:doorsfix s:hungfix", true, true)]
    [InlineData("rund s:doorsfix s:doors s:hungfix s:hung", false, false)]
    [InlineData("rund", false, false)]
    public void TheShortDoorsAndWallThingsAreOnlyWithoutTheWholeOnes(string only, bool doors, bool hung)
    {
        Assert.Empty(RunDWords.Unknown(W(only)));
        Assert.Equal(doors, RunDWords.OnlyDoorsFix(W(only)));
        Assert.Equal(hung, RunDWords.OnlyHungFix(W(only)));
    }

    [Fact]
    public void TheButtonsProbeIsAWordOfItsOwn()
    {
        var words = new[] { "rund", "s:btnprobe" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsBtnProbe(words));
        Assert.False(RunDWords.RunsBtnProbe(new[] { "rund", "s:lamps" }));
        Assert.False(RunDWords.RunsLamps(words));
    }

    [Fact]
    public void TheButtonsFixRunIsAWordOfItsOwn()
    {
        var words = new[] { "rund", "s:buttonsfix" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsButtonsFix(words));
        Assert.False(RunDWords.RunsButtons(words));
        Assert.False(RunDWords.RunsButtonsFix(new[] { "rund" }));
    }

    [Fact]
    public void TheFourthButtonsFixRunIsAWordOfItsOwn()
    {
        var words = new[] { "rund", "s:buttonsfix4" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsButtonsFix4(words));
        Assert.False(RunDWords.RunsButtonsFix3(words));
        Assert.False(RunDWords.RunsButtons(words));
        Assert.False(RunDWords.RunsButtonsFix4(new[] { "rund" }));
    }

    [Fact]
    public void TheLinkRunIsAWordOfItsOwnAndRunsOnlyWhenNamed()
    {
        var words = new[] { "rund", "s:link" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsLink(words));
        Assert.False(RunDWords.RunsButtons(words));
        Assert.False(RunDWords.RunsLink(new[] { "rund" }));
    }

    [Fact]
    public void TheGrassRunIsAWordOfItsOwnAndRunsOnlyWhenNamed()
    {
        var words = new[] { "rund", "s:grass" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsGrass(words));
        Assert.False(RunDWords.RunsButtons(words));
        Assert.False(RunDWords.RunsGrass(new[] { "rund" }));
    }

    [Fact]
    public void ThePaintRunIsAWordOfItsOwnAndRunsOnlyWhenNamed()
    {
        var words = new[] { "rund", RunDWords.Paint };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.True(RunDWords.RunsPaint(words));
        Assert.False(RunDWords.RunsPaint(new[] { "rund" }));
    }

    [Fact]
    public void TheStoreyRunIsAWordOfItsOwnAndRunsOnlyWhenNamed()
    {
        var words = new[] { "rund", "s:storey" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsStorey(words));
        Assert.False(RunDWords.RunsGrass(words));
        Assert.False(RunDWords.RunsStorey(new[] { "rund" }));
    }

    [Fact]
    public void TheStackRunIsAWordOfItsOwnAndRunsOnlyWhenNamed()
    {
        var words = new[] { "rund", "s:stack" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsStack(words));
        Assert.False(RunDWords.RunsStorey(words));
        Assert.False(RunDWords.RunsStack(new[] { "rund" }));
    }

    [Fact]
    public void TheNearCostAloneRunsTheNearSectionWithItsCostPartOnly()
    {
        var words = new[] { "rund", "s:nearcost" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsNear(words));
        Assert.True(RunDWords.OnlyNearCost(words));
        Assert.False(RunDWords.OnlyNearCost(new[] { "rund", "s:near" }));
        Assert.False(RunDWords.OnlyNearCost(new[] { "rund", "s:near", "s:nearcost" }));
    }

    [Fact]
    public void TheSecondButtonsFixRunIsAWordOfItsOwn()
    {
        var words = new[] { "rund", "s:buttonsfix2" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsButtonsFix2(words));
        Assert.False(RunDWords.RunsButtonsFix(words));
        Assert.False(RunDWords.RunsButtonsFix2(new[] { "rund" }));
    }

    [Fact]
    public void TheNameSectionRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:name" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsNaming(words));
        Assert.False(RunDWords.RunsNaming(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

        [Fact]
        public void The_script_section_runs_only_when_named()
        {
            Assert.True(RunDWords.RunsScripting(new[] { "rund", "mods:both", "s:scripted" }));
            Assert.False(RunDWords.RunsScripting(new[] { "rund" }));
            Assert.True(RunDWords.RunsScriptPack(new[] { "rund", "mods:both", "s:script" }));
            Assert.False(RunDWords.RunsScriptPack(new[] { "rund", "s:scripted" }));
            Assert.True(RunDWords.RunsPress(new[] { "rund", "s:press" }));
            Assert.False(RunDWords.RunsPress(new[] { "rund", "s:script" }));
            Assert.Empty(RunDWords.Unknown(new[] { "rund", "s:press" }));
            Assert.True(RunDWords.RunsScriptFail(new[] { "rund", "s:scriptfail" }));
            Assert.False(RunDWords.RunsScriptFail(new[] { "rund", "s:script" }));
            Assert.False(RunDWords.RunsScriptPack(new[] { "rund", "s:scriptfail" }));
            Assert.Empty(RunDWords.Unknown(new[] { "rund", "s:scriptfail" }));
            Assert.Empty(RunDWords.Asked(new[] { "rund", "s:scriptfail" }));
        }

    [Fact]
    public void TheLookAndKillSectionsRunOnlyWhenAskedFor()
    {
        var look = new[] { "rund", "mods:both", "s:look" };
        var kill = new[] { "rund", "mods:both", "s:kill" };
        Assert.Empty(RunDWords.Unknown(look.Concat(kill)));
        Assert.Empty(RunDWords.Asked(look));
        Assert.Empty(RunDWords.Asked(kill));
        Assert.True(RunDWords.RunsLooks(look) && RunDWords.RunsKill(kill));
        Assert.False(RunDWords.RunsLooks(kill) || RunDWords.RunsKill(look) || RunDWords.RunsLooks(new[] { "rund" }) || RunDWords.RunsKill(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(look) || RunDWords.RunsKeys(kill));
    }

    [Fact]
    public void TheMarkerSectionRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:marker" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsMarkers(words));
        Assert.False(RunDWords.RunsMarkers(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheLightSectionRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:light" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsLights(words));
        Assert.False(RunDWords.RunsLights(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheTestMapsRunOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:testmaps" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsTestMaps(words));
        Assert.False(RunDWords.RunsTestMaps(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheBallRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:ball" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsBall(words));
        Assert.False(RunDWords.RunsBall(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheRaceRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:build", "s:race" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsRace(words));
        Assert.False(RunDWords.RunsRace(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheRoleplayingMapAloneRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:build", "s:testroleplay" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsTestRoleplay(words));
        Assert.False(RunDWords.RunsTestRoleplay(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheFarSitesRunOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:build", "s:farsites" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsFarSites(words));
        Assert.False(RunDWords.RunsFarSites(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Fact]
    public void TheTagsRunOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:tags" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsTags(words));
        Assert.False(RunDWords.RunsTags(new[] { "rund" }));
        Assert.False(RunDWords.RunsKeys(words));
    }

    [Theory]
    [InlineData("s:tags")]
    [InlineData("s:ball")]
    [InlineData("s:testmaps")]
    [InlineData("s:marker")]
    public void TheNewWordsStartAloneAndTogether(string word)
    {
        var all = new[] { "s:tags", "s:ball", "s:testmaps", "s:marker" };
        foreach (var words in new[] { new[] { "rund", "mods:both", word }, new[] { "rund", "mods:both" }.Concat(all).ToArray() })
        {
            Assert.Empty(RunDWords.Unknown(words));
            Assert.Empty(RunDWords.Asked(words));
            var runs = new[] { RunDWords.RunsTags(words), RunDWords.RunsBall(words), RunDWords.RunsTestMaps(words), RunDWords.RunsMarkers(words) };
            for (int i = 0; i < all.Length; i++) Assert.Equal(words.Contains(all[i]), runs[i]);
            Assert.False(RunDWords.RunsKeys(words));
            Assert.False(RunDWords.RunsMark(words));
        }
    }

    [Fact]
    public void TheSurveyRunsOnlyWhenAskedFor()
    {
        var words = new[] { "rund", "mods:both", "s:survey" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsSurvey(words));
        Assert.False(RunDWords.RunsSurvey(new[] { "rund" }));
    }

    [Fact]
    public void The_columns_section_runs_only_when_named()
    {
        var words = new[] { "rund", "mods:both", "s:gamelooks" };
        Assert.Empty(RunDWords.Unknown(words));
        Assert.Empty(RunDWords.Asked(words));
        Assert.True(RunDWords.RunsGameLooks(words));
        Assert.False(RunDWords.RunsGameLooks(new[] { "rund" }));
    }
}

// What the probe makes arrives held, as a copy of its looks without the game's scripts: it must be put down before anything
// is looked for on it (a test run: 25 things, no script on any).
public class ProbePutDownTests
{
    [Fact]
    public void TheProbePutsDownWhatItMakes()
    {
        string source = System.IO.File.ReadAllText(System.IO.Path.Combine(Here(), "..", "..", "BuildModeSelfTest", "RunDButtons.cs"));
        var methods = System.Text.RegularExpressions.Regex.Split(source, @"(?m)^(?=        (?:private|internal|public) )");
        var making = methods.Where(m => m.Contains("ModWorldObjects.Spawn(") || m.Contains("ModWorldObjects.SpawnStanding(")).ToList();
        Assert.NotEmpty(making);
        Assert.All(making, m => Assert.Contains(".PutDown(", m));
    }

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = null) => System.IO.Path.GetDirectoryName(file);
}
