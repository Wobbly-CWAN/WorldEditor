// Run D's sections and words. No game and no Unity here:
// tests/BuildModeTests compiles this file too, and the launch script reads Names and Written from it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BuildModeSelfTest
{
    internal static class RunDWords
    {
        internal static readonly string[] Names = { "start", "World 5's records", "first house", "choosing", "ground", "upper floor and stairs", "roofs", "building", "fine tuning", "reload and streaming", "4 players", "cost" };

        /// <summary>The sections that have their code. Asking for another one is a FAIL.</summary>
        internal static readonly int[] Written = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };

        private const string Section = "s:", ModsWord = "mods:";

        /// <summary>Section 7's three "B with something in the way" parts alone, the mission mark's section, the poses', the lamps',
        /// the Build window's, the walls off the floors, the doors in walls, the things on them and the buttons' probe. s:doorsfix: extra doorways and six doors walked; s:hungfix: only the later wall fixes' checks
        /// of those two. s:winleft: the Build window's things that left the menu.</summary>
        internal const string ShortB = "s:7b", Mark = "s:mark", Pose = "s:pose", Lamps = "s:lamps", Win = "s:win", Walls = "s:walls", Doors = "s:doors", Hung = "s:hung", DoorsFix = "s:doorsfix", HungFix = "s:hungfix", BtnProbe = "s:btnprobe", WinLeft = "s:winleft", Buttons = "s:buttons", Buttons2 = "s:buttons2", ButtonsFix = "s:buttonsfix", ButtonsFix2 = "s:buttonsfix2", ButtonsFix3 = "s:buttonsfix3", ButtonsFix4 = "s:buttonsfix4";

        /// <summary>The four keys and the roof tile's colour on a fitted roof (RunDKeys.cs).</summary>
        internal const string Keys = "s:keys";

        /// <summary>One part each of the longer sections again: section 7's "building" alone, its "B with a car in the way",
        /// the streamed door, the Twister Ride and the ten lamps in a hall with the split screen. s:11spot: section 11's house moved
        /// onto a mission's place. s:doorpick: the three doors on a hinge picked up while open.</summary>
        internal const string Building7 = "s:7house", CarWay = "s:7car", Streamed = "s:doorstream", Twister = "s:twister", HallOnly = "s:lampten", Spot = "s:11spot", DoorPick = "s:doorpick";

        /// <summary>The doors section's part with things that stand beside a swinging door, and a window in its place.</summary>
        internal const string BesideDoor = "s:besidedoor";

        /// <summary>Version 0.1.1 (RunDRamp.cs): ramps and steps at a house's door, fine tuning's keys, hidden spawn points.</summary>
        internal const string Ramp = "s:ramp", RampRest = "s:ramp2";

        /// <summary>Version 0.2.0 (RunDNear.cs): which place a view means.</summary>
        internal const string Near = "s:near";

        /// <summary>s:near's cost part alone, "near 8: choosing a slot at 1000 parts".</summary>
        internal const string NearCost = "s:nearcost";

        /// <summary>Version 0.2.0 (RunDAgain.cs): Copy, and the last thing again.</summary>
        internal const string CopyAgain = "s:again";

        /// <summary>Version 0.2.0 (RunDLink.cs): the lines from a button, and link mode.</summary>
        internal const string Link = "s:link";

        /// <summary>Version 0.2.0 (RunDGrass.cs): the island's grass under floors.</summary>
        internal const string Grass = "s:grass";

        /// <summary>Version 0.2.0 (RunDStorey.cs): no upper wall shows under its floor.</summary>
        internal const string Storey = "s:storey";

        /// <summary>Version 0.4.0 (RunDStack.cs): walls on walls. Only when named.</summary>
        internal const string Stack = "s:stack";
        /// <summary>Version 0.3.0 (RunDPaint.cs): Paint Mode.</summary>
        internal const string Paint = "s:paint";

        /// <summary>The timing parts alone, for a quiet PC: s:paint's part 5, and s:link's "link 10".</summary>
        internal const string PaintCost = "s:paintcost", LinkCost = "s:linkcost";

        /// <summary>s:paint's room and building checks and the outside by the room step alone.</summary>
        internal const string PaintOutside = "s:paintoutside";

        /// <summary>A painted house and four full HD pictures of it for the release (RunDShowcase.cs): only when named.</summary>
        internal const string Showcase = "s:showcase";

        /// <summary>The website's pictures of a house being built (RunDPoster.cs): only when named.</summary>
        internal const string Poster = "s:poster";

        /// <summary>Which of the game's objects work when placed (RunDSurvey.cs): only when named.</summary>
        internal const string Survey = "s:survey";

        /// <summary>The roof tiles (RunDRoofs.cs): all of it, the points 1 to 5 with the pictures, or the rest. RoofsHigh is a
        /// part of its own that s:roofs doesn't have: against a higher wall (RunDRoofsHigh.cs).</summary>
        internal const string Roofs = "s:roofs", RoofsFirst = "s:roofsa", RoofsRest = "s:roofsb", RoofsHigh = "s:roofsc";

        /// <summary>The presses on 16 and 100 tiles alone, against a floor's (RunDRoofs.cs).</summary>
        internal const string RoofPress = "s:roofpress";

        /// <summary>One part each of s:win and of s:buttonsfix4: the window with three players, and the run through the opening Iron Doors.</summary>
        internal const string WinThree = "s:win3", IronRun = "s:ironrun";

        private static readonly string[] Parts = { Building7, CarWay, Streamed, Twister, HallOnly, Spot, DoorPick, WinThree, IronRun, BesideDoor };

        private static int? Number(string word) =>
            word.StartsWith(Section, StringComparison.Ordinal)
            && int.TryParse(word.Substring(Section.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
            && n < Names.Length ? n : (int?)null;

        /// <summary>The words that name nothing: a typing mistake would else leave its part out without a sound.</summary>
        internal static string[] Unknown(IEnumerable<string> words) =>
            words.Where(w => w.Length > 0 && w != "rund" && w != ModsWord + "both" && w != ModsWord + "build" && w != ShortB && w != Naming && w != Markers && w != Looks && w != GameLooks && w != Kill && w != Lights && w != Scripting && w != ScriptPack && w != ScriptFail && w != Press && w != Ball && w != Tags && w != TestMaps && w != FirstLoad && w != RoundMaps && w != Rings && w != SaveAs && w != TestRoleplay && w != FarSites && w != Race && w != RaceLap && w != Mark && w != Pose && w != Lamps && w != Win && w != Walls && w != Doors && w != Hung && w != DoorsFix && w != HungFix && w != BtnProbe && w != WinLeft && w != Roofs && w != RoofsFirst && w != RoofsRest && w != RoofsHigh && w != RoofPress && w != Buttons && w != Buttons2 && w != ButtonsFix && w != ButtonsFix2 && w != ButtonsFix3 && w != ButtonsFix4 && w != Keys && w != Ramp && w != RampRest && w != Near && w != NearCost && w != CopyAgain && w != Link && w != Grass && w != Storey && w != Stack && w != Paint && w != PaintCost && w != LinkCost && w != PaintOutside && w != Showcase && w != Poster && w != Survey && !Parts.Contains(w) && Number(w) == null).ToArray();

        /// <summary>The sections after the start (0, which always runs): the named ones, else all.</summary>
        internal static int[] Asked(IEnumerable<string> words)
        {
            var named = words.Select(Number).Where(n => n != null).Select(n => n.Value).Distinct().OrderBy(n => n).ToArray();
            return (named.Length == 0 && !words.Any(Lettered) ? Enumerable.Range(1, Names.Length - 1) : named).Where(n => n > 0).ToArray();
        }

        private static bool Lettered(string word) => word == ShortB || word == Naming || word == Markers || word == Looks || word == GameLooks || word == Kill || word == Lights || word == Scripting || word == ScriptPack || word == ScriptFail || word == Press || word == Ball || word == Tags || word == TestMaps || word == FirstLoad || word == RoundMaps || word == Rings || word == SaveAs || word == TestRoleplay || word == FarSites || word == Race || word == RaceLap || word == Mark || word == Pose || word == Lamps || word == Win || word == Walls || word == Doors || word == Hung || word == DoorsFix || word == HungFix || word == BtnProbe || word == WinLeft || word == Roofs || word == RoofsFirst || word == RoofsRest || word == RoofsHigh || word == RoofPress || word == Buttons || word == Buttons2 || word == ButtonsFix || word == ButtonsFix2 || word == ButtonsFix3 || word == ButtonsFix4 || word == Keys || word == Ramp || word == RampRest || word == Near || word == NearCost || word == CopyAgain || word == Link || word == Grass || word == Storey || word == Stack || word == Paint || Parts.Contains(word) || word == PaintCost || word == LinkCost || word == PaintOutside || word == Showcase || word == Poster || word == Survey;

        /// <summary>The short section 7 is asked for, and the whole one isn't (it has the same parts).</summary>
        internal static bool RunsShortB(IEnumerable<string> words) => words.Contains(ShortB) && !Asked(words).Contains(7);

        /// <summary>Section 7's "building" on its own: named, and the whole section isn't.</summary>
        internal static bool RunsBuilding7(IEnumerable<string> words) => words.Contains(Building7) && !Asked(words).Contains(7);

        /// <summary>"B with a car in the way" on its own: named, and neither section 7 nor its short form, which have it.</summary>
        internal static bool RunsCarWay(IEnumerable<string> words) => words.Contains(CarWay) && !words.Contains(ShortB) && !Asked(words).Contains(7);

        /// <summary>The mission's place on its own: named, and section 11, which has it, isn't.</summary>
        internal static bool RunsSpot(IEnumerable<string> words) => words.Contains(Spot) && !Asked(words).Contains(11);

        /// <summary>The doors picked up open: only when named.</summary>
        internal static bool RunsDoorPick(IEnumerable<string> words) => words.Contains(DoorPick);

        /// <summary>The doors section with the streamed door only: named, and no word for the doors.</summary>
        internal static bool OnlyStreamed(IEnumerable<string> words) => words.Contains(Streamed) && !words.Contains(Doors) && !words.Contains(DoorsFix);

        /// <summary>The doors section with the things beside a swinging door only: named, and no word for the doors.</summary>
        internal static bool OnlyBeside(IEnumerable<string> words) => words.Contains(BesideDoor) && !words.Contains(Doors) && !words.Contains(DoorsFix);

        /// <summary>The poses' section with the Twister Ride only.</summary>
        internal static bool OnlyTwister(IEnumerable<string> words) => words.Contains(Twister) && !words.Contains(Pose);

        /// <summary>The lamps' section with the hall of ten only.</summary>
        internal static bool OnlyHall(IEnumerable<string> words) => words.Contains(HallOnly) && !words.Contains(Lamps);

        /// <summary>The mission mark: when named, or when no section is named at all.</summary>
        internal static bool RunsMark(IEnumerable<string> words) =>
            words.Contains(Mark) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>What remembers its first pose: when named, or when no section is named at all.</summary>
        internal static bool RunsPose(IEnumerable<string> words) =>
            words.Contains(Pose) || words.Contains(Twister) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The ceiling lamps: when named, or when no section is named at all.</summary>
        internal static bool RunsLamps(IEnumerable<string> words) =>
            words.Contains(Lamps) || words.Contains(HallOnly) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>Walls and fences off the floors: when named, or when no section is named at all.</summary>
        internal static bool RunsWalls(IEnumerable<string> words) =>
            words.Contains(Walls) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The game's doors in walls: when named, or when no section is named at all.</summary>
        internal static bool RunsDoors(IEnumerable<string> words) =>
            words.Contains(Doors) || words.Contains(DoorsFix) || words.Contains(Streamed) || words.Contains(BesideDoor)
            || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The things on walls: when named, or when no section is named at all.</summary>
        internal static bool RunsHung(IEnumerable<string> words) =>
            words.Contains(Hung) || words.Contains(HungFix) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The short doors run (extra doorways, six doors walked): s:doorsfix without s:doors.</summary>
        internal static bool OnlyDoorsFix(IEnumerable<string> words) => words.Contains(DoorsFix) && !words.Contains(Doors);

        /// <summary>The same for the things on walls.</summary>
        internal static bool OnlyHungFix(IEnumerable<string> words) => words.Contains(HungFix) && !words.Contains(Hung);

        /// <summary>What the game can do for switching buttons: when named, or when no section is named at all.</summary>
        internal static bool RunsBtnProbe(IEnumerable<string> words) =>
            words.Contains(BtnProbe) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The buttons that switch things: when named, or when no section is named at all.</summary>
        internal static bool RunsButtons(IEnumerable<string> words) =>
            words.Contains(Buttons) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));
        internal static bool RunsButtons2(IEnumerable<string> words) =>
            words.Contains(Buttons2) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>That nothing shuts on anyone: only when named, s:buttons has its doors too.</summary>
        internal static bool RunsButtonsFix(IEnumerable<string> words) => words.Contains(ButtonsFix);

        /// <summary>Leaves that aren't solid while they move: only when named.</summary>
        internal static bool RunsButtonsFix2(IEnumerable<string> words) => words.Contains(ButtonsFix2);

        /// <summary>The other half of it: only when named.</summary>
        internal static bool RunsButtonsFix3(IEnumerable<string> words) => words.Contains(ButtonsFix3);

        /// <summary>What the two before left unproven: only when named.</summary>
        internal static bool RunsButtonsFix4(IEnumerable<string> words) => words.Contains(ButtonsFix4);

        internal static bool RunsRamp(IEnumerable<string> words) => words.Contains(Ramp);
        internal static bool RunsNear(IEnumerable<string> words) => words.Contains(Near) || words.Contains(NearCost);

        /// <summary>The near section with its cost part only: named, and s:near isn't.</summary>
        internal static bool OnlyNearCost(IEnumerable<string> words) => words.Contains(NearCost) && !words.Contains(Near);
        internal static bool RunsCopyAgain(IEnumerable<string> words) => words.Contains(CopyAgain);
        internal static bool RunsLink(IEnumerable<string> words) => words.Contains(Link) || words.Contains(LinkCost);
        internal static bool OnlyLinkCost(IEnumerable<string> words) => words.Contains(LinkCost) && !words.Contains(Link);
        internal static bool RunsGrass(IEnumerable<string> words) => words.Contains(Grass);
        internal static bool RunsStorey(IEnumerable<string> words) => words.Contains(Storey);
        internal static bool RunsStack(IEnumerable<string> words) => words.Contains(Stack);
        internal static bool RunsPaint(IEnumerable<string> words) => words.Contains(Paint);
        internal static bool OnlyPaintCost(IEnumerable<string> words) => words.Contains(PaintCost) && !words.Contains(Paint);
        internal static bool OnlyPaintOutside(IEnumerable<string> words) => words.Contains(PaintOutside) && !words.Contains(Paint);
        internal static bool RunsShowcase(IEnumerable<string> words) => words.Contains(Showcase);
        internal static bool RunsPoster(IEnumerable<string> words) => words.Contains(Poster);
        internal static bool RunsSurvey(IEnumerable<string> words) => words.Contains(Survey);
        internal static bool RunsRampRest(IEnumerable<string> words) => words.Contains(RampRest);

        /// <summary>Version 0.4.0 (RunDName.cs): a placed thing's name. Only when named.</summary>
        internal const string Naming = "s:name";
        internal static bool RunsNaming(IEnumerable<string> words) => words.Contains(Naming);

        /// <summary>Version 0.4.0 (RunDMarker.cs): markers and start places, and map editing around them. Only when named.</summary>
        internal const string Markers = "s:marker";
        internal static bool RunsMarkers(IEnumerable<string> words) => words.Contains(Markers);

        /// <summary>Version 0.4.0 (RunDLook.cs): what's seen of a marker, its foam blocks, its height and the course lines. Only
        /// when named.</summary>
        internal const string Looks = "s:look";
        internal static bool RunsLooks(IEnumerable<string> words) => words.Contains(Looks);

        /// <summary>Version 0.5.0 (RunDGameLooks.cs): the game's light column and race ring as looks. Only when named.</summary>
        internal const string GameLooks = "s:gamelooks";
        internal static bool RunsGameLooks(IEnumerable<string> words) => words.Contains(GameLooks);

        /// <summary>Version 0.4.0 (RunDKill.cs): kill zones and checkpoints. Only when named.</summary>
        internal const string Kill = "s:kill";
        internal static bool RunsKill(IEnumerable<string> words) => words.Contains(Kill);

        /// <summary>Version 0.4.0 (RunDLight.cs): a ceiling lamp's own light colour and brightness. Only when named.</summary>
        internal const string Lights = "s:light";
        internal static bool RunsLights(IEnumerable<string> words) => words.Contains(Lights);

        /// <summary>Version 0.4.0 (RunDScripted.cs): what a script sets on lamps and a gate. Only when named.</summary>
        internal const string Scripting = "s:scripted";
        internal static bool RunsScripting(IEnumerable<string> words) => words.Contains(Scripting);

        /// <summary>Version 0.4.0 (RunDScript.cs): a Lua pack with WobblyScript in the plugins. Only when named.</summary>
        internal const string ScriptPack = "s:script";
        internal static bool RunsScriptPack(IEnumerable<string> words) => words.Contains(ScriptPack);

        /// <summary>Version 0.4.0 (RunDScriptFail.cs): Lua packs that fail, and map editing beside them. Only when named.</summary>
        internal const string ScriptFail = "s:scriptfail";
        internal static bool RunsScriptFail(IEnumerable<string> words) => words.Contains(ScriptFail);

        /// <summary>Version 0.4.0 (RunDHear.cs): the game's buttons stood on, and what a Lua pack hears. Only when named.</summary>
        internal const string Press = "s:press";
        internal static bool RunsPress(IEnumerable<string> words) => words.Contains(Press);

        /// <summary>Version 0.4.0 (RunDBall.cs): a football and the markers, and a Lua pack. Only when named.</summary>
        internal const string Ball = "s:ball";
        internal static bool RunsBall(IEnumerable<string> words) => words.Contains(Ball);

        /// <summary>Version 0.4.0 (RunDTags.cs): tags and values set in the For scripts page, and a Lua pack reads them. Only when named.</summary>
        internal const string Tags = "s:tags";
        internal static bool RunsTags(IEnumerable<string> words) => words.Contains(Tags);

        /// <summary>The three test maps (RunDTestMaps.cs), from the folder in [SelfTest] TestMaps. Only when named.</summary>
        /// <summary>The shared round's rows on their own: M26 to M28 (RunDRoundMaps.cs), M29 (RunDRings.cs), M30 (RunDSaveAs.cs).
        /// Only when named.</summary>
        internal const string RoundMaps = "s:roundmaps", Rings = "s:rings", SaveAs = "s:saveas";

        /// <summary>The first map loaded by a script (RunDFirstLoad.cs), with the test pack in the DLL. Only when named.</summary>
        internal const string FirstLoad = "s:firstload";
        internal static bool RunsFirstLoad(IEnumerable<string> words) => words.Contains(FirstLoad);

        internal const string TestMaps = "s:testmaps";
        internal static bool RunsTestMaps(IEnumerable<string> words) => words.Contains(TestMaps);

        /// <summary>Only the roleplaying map of s:testmaps, with the yard probe before it. Only when named.</summary>
        internal const string TestRoleplay = "s:testroleplay";
        internal static bool RunsTestRoleplay(IEnumerable<string> words) => words.Contains(TestRoleplay);

        /// <summary>The ground of the sites H, P and Q of s:far, on one PC (RunDFarSites.cs). Only when named.</summary>
        internal const string FarSites = "s:farsites";
        internal static bool RunsFarSites(IEnumerable<string> words) => words.Contains(FarSites);

        /// <summary>The race track's test map (RunDRace.cs), with its line, from the folder in [SelfTest] TestMaps. Only when named.</summary>
        internal const string Race = "s:race";
        internal static bool RunsRace(IEnumerable<string> words) => words.Contains(Race) || words.Contains(RaceLap);

        /// <summary>Of s:race only the map and one lap with its driver, to checkpoint 1 again.</summary>
        internal const string RaceLap = "s:racelap";

        /// <summary>The keys: when named, or when no section is named at all.</summary>
        internal static bool RunsKeys(IEnumerable<string> words) =>
            words.Contains(Keys) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The new Build window: when named, or when no section is named at all.</summary>
        internal static bool RunsWin(IEnumerable<string> words) =>
            words.Contains(Win) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>The things that left the menu, after a reload: named without s:win, which has them too.</summary>
        internal static bool RunsWinLeft(IEnumerable<string> words) => words.Contains(WinLeft) && !words.Contains(Win);

        /// <summary>The window with three players alone: named without s:win, which has it.</summary>
        internal static bool RunsWinThree(IEnumerable<string> words) => words.Contains(WinThree) && !words.Contains(Win);

        /// <summary>The run through the opening Iron Doors alone: named without s:buttonsfix4, which has it.</summary>
        internal static bool RunsIronRun(IEnumerable<string> words) => words.Contains(IronRun) && !words.Contains(ButtonsFix4);

        /// <summary>The roof tiles: when named, or when no section is named at all.</summary>
        internal static bool RunsRoofs(IEnumerable<string> words) => RunsRoofsFirst(words) || RunsRoofsRest(words) || RunsRoofsHigh(words) || RunsRoofPress(words);

        /// <summary>The roof's press alone: named, and s:roofs' rest, which has it, isn't run.</summary>
        internal static bool RunsRoofPress(IEnumerable<string> words) => words.Contains(RoofPress) && !RunsRoofsRest(words);

        internal static bool RunsRoofsHigh(IEnumerable<string> words) =>
            words.Contains(RoofsHigh) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        internal static bool RunsRoofsFirst(IEnumerable<string> words) =>
            words.Contains(Roofs) || words.Contains(RoofsFirst) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        internal static bool RunsRoofsRest(IEnumerable<string> words) =>
            words.Contains(Roofs) || words.Contains(RoofsRest) || !words.Any(w => w.StartsWith(Section, StringComparison.Ordinal));

        /// <summary>Which mods the launch installs, "both" or "build"; null when the words don't say it, or say both.</summary>
        internal static string Mods(IEnumerable<string> words)
        {
            var said = words.Where(w => w.StartsWith(ModsWord, StringComparison.Ordinal)).Distinct().ToArray();
            var mods = said.Length == 1 ? said[0].Substring(ModsWord.Length) : null;
            return mods == "both" || mods == "build" ? mods : null;
        }
    }
}
