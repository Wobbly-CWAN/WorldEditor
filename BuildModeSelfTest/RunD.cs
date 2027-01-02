// Run D: building in the game, its own launch (Only = rund), in a world
// the run makes new and behind the spawn gate (RunWords). Words: mods:both or mods:build say which mods the launch
// installs, s:N names a section (RunDWords; s:7b, s:mark, s:pose, s:lamps, s:win, s:walls, s:doors, s:hung, s:doorsfix, s:hungfix, s:btnprobe, s:winleft, s:roofs, s:roofsa, s:roofsb, s:roofsc, s:buttons, s:buttons2, s:buttonsfix, s:buttonsfix2, s:buttonsfix3, s:buttonsfix4, s:keys, s:near, s:nearcost, s:again, s:grass and s:storey besides). Pictures are named rund-<sheet>-<label> for the contact sheets.
// The launch with Map Editor only is RunDMap.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private bool _rundDone;

        private IEnumerator RunD()
        {
            if (!Auto.Value) { Info("[rund] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("rund")) yield break;
            var unknown = RunDWords.Unknown(Words);
            var mods = RunDWords.Mods(Words);
            if (unknown.Length > 0 || mods == null)
            {
                Check("rund: every word names something, and one says which mods are installed", false, _only.Value);
                yield break;
            }
            BuildMode.NoMenuAtStart = true;
            _runaPlaced.Clear();
            yield return RundSection(0, RundStart(mods), 420f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("rund: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            _flyShort.Clear();
            using (var log = new LogCapture(true))
            {
                foreach (int n in RunDWords.Asked(Words))
                {
                    IEnumerator code = null;
                    float limit = 0f;
                    switch (n)
                    {
                        case 1: code = RundWorld5(); limit = 420f; break;
                        case 2: code = RundFirstHouse(); limit = 420f; break;
                        case 3: code = RundChoosing(); limit = 420f; break;
                        case 4: code = RundGround(); limit = 600f; break;
                        case 5: code = RundUpstairs(); limit = 600f; break;
                        case 6: code = RundRoofs(); limit = 420f; break;
                        case 7: code = RundBuilding(); limit = 900f; break;
                        case 8: code = RundTuneSection(); limit = 600f; break;
                        case 9: code = RundReload(); limit = 600f; break;
                        case 10: code = RundFourPlayers(); limit = 420f; break;
                        case 11: code = RundCost(); limit = 900f; break;
                    }
                    if (code == null || !RunDWords.Written.Contains(n)) { Check($"rund {n} {RunDWords.Names[n]}: written", false, "not written yet: nothing tried"); continue; }
                    RundWhere(n == 7 || n == 10 || n == 11, n);
                    yield return RundSection(n, code, limit);
                    yield return RundAfter(n);
                    foreach (var (name, extra, sea, most) in RundExtras(n))
                    {
                        RundWhere(sea, n);
                        yield return RundSection(n, extra, most, name);
                        yield return RundAfter(n);
                    }
                }
                // Before the others that are named: it measures the pictures made ahead, which run out after a while.
                if (RunDWords.RunsWin(Words))
                {
                    RundWhere(false, RundWindowNumber);
                    yield return RundSection(RundWindowNumber, RundWindowSection(), 1400f, "the Build window");
                    yield return RundWindowRestore();
                    yield return RundAfter(RundWindowNumber);
                }
                if (RunDWords.RunsWinThree(Words))
                {
                    RundWhere(false, RundWindowNumber);
                    yield return RundSection(RundWindowNumber, RundWinThreeSection(), 300f, "the Build window, three players");
                    yield return RundWindowRestore();
                    yield return RundAfter(RundWindowNumber);
                }
                if (RunDWords.RunsRamp(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundRampSection(), 1300f, "ramps, fine tuning, spawn points");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsNear(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundNearSection(), 1200f, "which place wins");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsCopyAgain(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundAgainSection(), 900f, "Copy and the last thing again");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsLink(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundLinkSection(), 900f, "linking buttons");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsStorey(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundStoreySection(), 600f, "walls under an upper floor");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsStack(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundStackSection(), 1200f, "walls on walls");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsGrass(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundGrassSection(), 900f, "grass under floors");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsRampRest(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundRampRest(), 1500f, "what the ramp run left");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsKeys(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundKeysSection(), 1000f, "keys and the roof's colour");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsBuilding7(Words))
                {
                    RundWhere(true, 7);
                    yield return RundSection(7, RundBuilding(), 900f);
                    yield return RundAfter(7);
                }
                if (RunDWords.RunsCarWay(Words))
                    foreach (var (name, extra, sea, most) in RundExtras(7).Where(x => x.Item1 == "building: B with a car in the way"))
                    {
                        RundWhere(sea, 7);
                        yield return RundSection(7, extra, most, name);
                        yield return RundAfter(7);
                    }
                if (RunDWords.RunsSpot(Words))
                    foreach (var (name, extra, sea, most) in RundExtras(11).Where(x => x.Item1 == "a building moved onto a mission's place"))
                    {
                        RundWhere(sea, 11);
                        yield return RundSection(11, extra, most, name);
                        yield return RundAfter(11);
                    }
                if (RunDWords.RunsDoorPick(Words))
                {
                    RundWhere(false, RundWallsNumber);
                    yield return RundSection(RundWallsNumber, RundDoorPickSection(), 400f, "doors picked up open");
                    yield return RundAfter(RundWallsNumber);
                }
                if (RunDWords.RunsShortB(Words))
                    foreach (var (name, extra, sea, most) in RundExtras(7).Where(x => x.Item1.Contains(": B with ")))
                    {
                        RundWhere(sea, 7);
                        yield return RundSection(7, extra, most, name);
                        yield return RundAfter(7);
                    }
                if (RunDWords.RunsWalls(Words))
                {
                    RundWhere(false, RundWallsNumber);
                    yield return RundSection(RundWallsNumber, RundWallsSection(), 2000f, "walls and fences");
                    yield return RundAfter(RundWallsNumber);
                }
                if (RunDWords.RunsDoors(Words))
                {
                    RundWhere(false, RundWallsNumber);
                    yield return RundSection(RundWallsNumber, RundDoorsSection(), RunDWords.OnlyDoorsFix(Words) ? 1500f : 3000f, "doors in walls");
                    yield return RundAfter(RundWallsNumber);
                }
                if (RunDWords.RunsHung(Words))
                {
                    RundWhere(false, RundWallsNumber);
                    yield return RundSection(RundWallsNumber, RundHungSection(), RunDWords.OnlyHungFix(Words) ? 1100f : 2300f, "things on walls");
                    yield return RundAfter(RundWallsNumber);
                }
                if (RunDWords.RunsMark(Words))
                {
                    RundWhere(false, RundMarkNumber);
                    yield return RundSection(RundMarkNumber, RundMark(), 700f, "mission mark");
                    yield return RundAfter(RundMarkNumber);
                }
                if (RunDWords.RunsPose(Words))
                {
                    RundWhere(false, RundPoseNumber);
                    yield return RundSection(RundPoseNumber, RundPoseSection(), 500f, "poses");
                    yield return RundAfter(RundPoseNumber);
                }
                if (RunDWords.RunsLamps(Words))
                {
                    RundWhere(false, RundLampsNumber);
                    yield return RundSection(RundLampsNumber, RundLampsSection(), 1500f, "ceiling lamps");
                    yield return RundAfter(RundLampsNumber);
                }
                if (RunDWords.RunsBtnProbe(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundButtonsSection(), 1300f, "the buttons' probe");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsRoofs(Words))
                {
                    RundWhere(false, RundTilesNumber);
                    yield return RundSection(RundTilesNumber, RundTilesSection(), 4400f, "roof tiles");
                    yield return RundAfter(RundTilesNumber);
                }
                if (RunDWords.RunsButtons(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(0), 2800f, "buttons that switch things");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsButtons2(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(1), 2400f, "buttons that switch things, what is kept");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsButtonsFix(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(2), 1900f, "buttons: nothing shuts on anyone");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsButtonsFix2(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(3), 1500f, "buttons: leaves that aren't solid while they move");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsButtonsFix3(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(4), 1500f, "buttons: the other doors, a car, a second player");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsButtonsFix4(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(5), 900f, "buttons: what was still unproven");
                    yield return RundAfter(RundButtonsNumber);
                }
                if (RunDWords.RunsIronRun(Words))
                {
                    RundWhere(false, RundButtonsNumber);
                    yield return RundSection(RundButtonsNumber, RundSwitchingSection(6), 200f, "buttons: through the Iron Doors");
                    yield return RundAfter(RundButtonsNumber);
                }
                // Last: it reloads the world.
                if (RunDWords.RunsWinLeft(Words))
                {
                    RundWhere(false, RundWindowNumber);
                    yield return RundSection(RundWindowNumber, RundWinLeftSection(), 400f, "things that left the menu");
                    yield return RundAfter(RundWindowNumber);
                }
                if (RunDWords.RunsShowcase(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundShowcaseSection(), 700f, "release pictures");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsNaming(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundNameSection(), 500f, "names");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsMarkers(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundMarkerSection(), 1600f, "markers and start places");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsLooks(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundLookSection(), 1200f, "looks, blocks, height and course lines");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsGameLooks(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundGameLooksSection(), 1800f, "the game's column and ring");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsKill(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundKillSection(), 1200f, "kill zones and checkpoints");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsLights(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundLightSection(), 500f, "a lamp's own light");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsScripting(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundScriptedSection(), 500f, "what a script sets");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsScriptPack(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundScriptSection(), 500f, "a script pack");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsScriptFail(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundScriptFailSection(), 900f, "failing scripts");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsPress(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundPressSection(), 500f, "buttons stood on");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsBall(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundBallSection(), 600f, "a ball and the markers");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsTags(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundTagsSection(), 700f, "tags and values");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsTestMaps(Words) || RunDWords.RunsTestRoleplay(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundTestMapsSection(), 600f, "the three test maps");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsFirstLoad(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundFirstLoadSection(), 900f, "the first map loaded");
                    yield return RundAfter(RundKeysNumber);
                }
                // The shared round's rows (RunDRoundMaps.cs and the two beside it) on their own.
                if (Words.Contains(RunDWords.RoundMaps))
                {
                    yield return Row_M26(new Outcome());
                    yield return Row_M27(new Outcome());
                    yield return Row_M28(new Outcome());
                }
                if (Words.Contains(RunDWords.Rings)) yield return Row_M29(new Outcome());
                if (Words.Contains(RunDWords.SaveAs)) yield return Row_M30(new Outcome());
                if (RunDWords.RunsRace(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundRaceSection(), 2700f, "the race track");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsFarSites(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundFarSitesSection(), 300f, "the sites of s:far");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsPoster(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundPosterSection(), 1500f, "website pictures");
                    yield return RundAfter(RundKeysNumber);
                }
                if (RunDWords.RunsSurvey(Words))
                {
                    RundWhere(false, RundSurveyNumber);
                    yield return RundSection(RundSurveyNumber, RundSurveySection(), 2400f, "survey of the game's objects");
                    yield return RundAfter(RundSurveyNumber);
                }
                // After every other: the world it saves is for a later launch.
                if (RunDWords.RunsPaint(Words) || RunDWords.OnlyPaintCost(Words) || RunDWords.OnlyPaintOutside(Words))
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, RundPaintSection(), 3600f, "Paint Mode");
                    yield return RundAfter(RundKeysNumber);
                    if (RunDWords.RunsPaint(Words)) yield return Guard("paint: the world for a later launch", RundPaintKeep(), 150f);
                }
                Check("rund: the camera got everywhere it flew", _flyShort.Count == 0,
                    $"{_flyShort.Count} flights ended over 1 m short: {string.Join("; ", _flyShort.Take(8).ToArray())}");
                RundErrors("rund", log);
            }
            var tried = RuncOtherAchievements();
            Check("rund: no achievement was tried but the known one at a world unload", tried.Length == 0, tried);
            Check("rund: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
            Info("[rund] reached its end");
        }

        /// <summary>A section sets <see cref="_rundDone"/> as its last step: cut off or left early, it is a FAIL.</summary>
        private IEnumerator RundSection(int n, IEnumerator code, float limit, string name = null)
        {
            name = name ?? RunDWords.Names[n];
            _rundDone = false;
            float t0 = UnityEngine.Time.realtimeSinceStartup;
            yield return RunaSection(n, name, code, limit);
            Info($"[rund] section {n} '{name}' took {UnityEngine.Time.realtimeSinceStartup - t0:F0} s");
            Check($"rund {n} {name}: ran to its end", _rundDone, _catStop ?? "");
        }

        private IEnumerator RundAfter(int n)
        {
            RundRestoreWalk();
            // Whoever a section left in, its raw cars, and off the site before the decks go.
            yield return Guard($"rund {n}: leaving", RundLeaveSite(n), 200f);
            _rundSea = false;
            yield return Guard($"rund {n}: putting the game's own back", RundPutBack(n), 90f);
            yield return Guard($"rund {n}: clearing up", RundClear(n), 60f);
        }

        /// <summary>Whether the next part goes to the site at sea, and where the character stands on it.</summary>
        private void RundWhere(bool sea, int n)
        {
            _rundSea = sea;
            _rundStand = n == 7 ? new Vector3(0f, 0f, -10f) : n == 10 ? new Vector3(0f, 0f, -7f) : new Vector3(24f, 0f, -17f);
        }

        /// <summary>The checks that run after a section, under its number: at sea or on land, and each one's limit.</summary>
        private IEnumerable<(string, IEnumerator, bool, float)> RundExtras(int n)
        {
            if (n == 7)
            {
                yield return ("building: ends", RundLifeBuilding(), false, 600f);
                yield return ("building: spawn point on a slope", RundSpawnSlope(), false, 600f);
                yield return ("building: a house on a deck", RundDeckHouse(), false, 600f);
                yield return ("building: the game's own chair", RundGameChair(), false, 420f);
                yield return ("building: B with a car in the way", RundCancelHouse(), true, 900f);
                yield return ("one wall: B with something in the way", RundCancelPiece(), true, 600f);
                yield return ("fine tuning: B with something in the way", RundCancelTune(), true, 600f);
            }
            if (n == 8) yield return ("fine tuning: ends", RundLifeTuning(), false, 600f);
            if (n == 10)
            {
                yield return ("4 players: another's house", RundOtherBuilds(), true, 600f);
                yield return ("4 players: pause", RundPauseFour(), true, 600f);
            }
            if (n == 11) yield return ("cost: moving a building", RundProblemCost(), true, 1400f);
            if (n == 11) yield return ("a building moved onto a mission's place", RundMoveRefused(), false, 300f);
        }

        // The game's own obstacle asks for an arcade sound the island doesn't have, while it's being made; M54h counts these.
        private static bool ArcadeSound(string line) => line.Contains("Event not found") && line.Contains("Objects_Arcade");

        private static void RundErrors(string tag, LogCapture log)
        {
            var errors = log.Lines.Where(l => l.Contains("Exception") && (l.Contains("BuildModeMod.") || l.Contains("MapOverlay.")
                || l.Contains("MapEditorMod.") || l.Contains("ModdingToolkit.")) && !l.Contains(SbOnPurpose)
                && !ArcadeSound(l)).ToList();
            foreach (var line in errors.Take(10)) Info($"[{tag}] " + (line.Length > 400 ? line.Substring(0, 400) : line));
            Check($"{tag}: no exception from our code", errors.Count == 0, $"{errors.Count} lines");
        }

        private void RundMods(string tag, bool build, bool editor)
        {
            foreach (var (guid, wanted) in new[] { ("cwan.mapoverlay", true), ("cwan.buildmode", build), ("cwan.mapeditor", editor) })
            {
                bool loaded = PluginLoaded(guid);
                Info($"[{tag}] {guid} {(loaded ? "loaded" : "not there")}");
                Check($"{tag}: {guid} is {(wanted ? "loaded" : "not installed")}", loaded == wanted);
            }
        }

        // ------------------------------------------------------------------ 0

        private IEnumerator RundStart(string mods)
        {
            RundMods("rund", true, mods == "both");
            yield return RunaStart(true);   // the new world, achievements off, the store; old icons are moved aside
            if (_store == null || !_runaArmed || _catStop != null) yield break;
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            Func<int> icons = () => Directory.Exists(MapOverlay.Icons.StoreFolder) ? Directory.GetFiles(MapOverlay.Icons.StoreFolder, "*.icon").Length : 0;
            int before = icons();
            yield return Tap(p, MenuKeys.Open);
            yield return RunaWait(() => KitProbe.Window(p)?.Title == BuildMenu.Title, 5f, "the Build menu");
            // The tab it opens on has no things to take pictures of.
            if (KitProbe.Window(p) is var menu && menu != null) menu.TabId = "furniture";
            var made = new Outcome();
            // Pictures are made ahead now: some are there before the window opens, at times the tab's all.
            Func<bool> tab = () => RunaItems().Where(i => i.Tab == "furniture").All(i => MapOverlay.Icons.LastPixels(i.Key) != null);
            yield return RunaWait(() => icons() >= before + 5 || tab(), 120f, "five icons more, or the tab's all", made);
            Check("rund start: the Build menu is open and pictures get made", KitProbe.Window(p)?.Title == BuildMenu.Title && made.Ok,
                $"window '{KitProbe.Window(p)?.Title}', {before} before, {icons()} after {made.Seconds:F0} s");
            _rundDone = true;
        }
    }
}
