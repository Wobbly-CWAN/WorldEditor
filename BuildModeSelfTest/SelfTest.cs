// Build Mode end to end on Steam 1.2. Edits go through MapOverlay's Overlay and
// Build Mode's page, prompt and window; reflection only sets things up (the store's reload and paths, the game's key).
//
// With ToolkitSelfTest installed beside it (Auto off), its worldobjects section runs first, in the same launch.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using ModdingToolkit;
using ModdingToolkit.Testing;
using BuildModeMod;

namespace BuildModeSelfTest
{
    [BepInPlugin("cwan.buildmodeselftest", "BuildModeSelfTest", "0.0.1")]
    [BepInDependency("cwan.moddingtoolkit")]
    // Soft, so a mod that failed to load is a FAIL line below instead of a silent skip of the whole test.
    [BepInDependency("cwan.mapoverlay", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("cwan.buildmode", BepInDependency.DependencyFlags.SoftDependency)]
    public partial class SelfTest : SelfTestPlugin
    {
        protected override float SectionLimit => 600f;
        protected override float WorldLimit => 15000f;

        private readonly ConfigEntry<string> _only, _loopDone, _loopSuspects, _loopStart;

        public SelfTest()
        {
            // Run B's loop after a crash (RunBLoop.cs); the launch script sets them.
            _loopDone = BindConfig("SelfTest", "LoopDone", "", "Run B's loop: ids (first 12 characters) that are done.");
            _loopSuspects = BindConfig("SelfTest", "LoopSuspects", "", "Run B's loop: ids to do one by one.");
            _loopStart = BindConfig("SelfTest", "LoopStart", "1", "Run B's loop: which start of the game this is, for the pictures' names.");
            _only = BindConfig("SelfTest", "Only", "", "Empty: everything. 'probes': only the game probes; 'shapes' or 'sea': only that one; 'spawn', 'platform' or 'missions': only those "
                + "tests; 'spawn:14' or 'sea:2': of that area only the listed numbers; 'new': only adding loose furniture (NewPieces.cs).");
        }

        private string[] Words => RunWords.Split(_only.Value);

        private bool Asked(string probe) => Words.Any(w => w == "probes" || w == probe);

        private bool ProbesOnly => _only.Value.Trim().Length > 0;

        private bool SpawnOnly => Words.Any(w => w == "spawn" || w.StartsWith("spawn:", StringComparison.Ordinal));

        private bool PlatformOnly => Words.Any(w => w == "platform" || w.StartsWith("sea:", StringComparison.Ordinal));

        private bool MissionsOnly => Words.Contains("missions");

        private bool NewOnly => Words.Contains("new");

        // Sections are named "spawn 14: ..." and "sea 2: ..."; the setups ("spawn: the world...") always run.
        protected override string SkipSection(string what)
        {
            var section = Regex.Match(what, @"^(spawn|sea) (\w+):");
            if (!section.Success) return null;
            string area = section.Groups[1].Value + ":";
            bool some = Words.Any(w => w.StartsWith(area, StringComparison.Ordinal));
            return some && !Words.Contains(area + section.Groups[2].Value) ? "not asked for" : null;
        }

        // They only log and take pictures (Probe.cs), so they add nothing to the RESULT.
        private IEnumerator Probes()
        {
            if (!ProbesOnly || Asked("shapes")) yield return Probe("shapes", "P0", ShapeProbe(), 1200f);
            if (!ProbesOnly || Asked("shapes")) yield return Probe("shapes", "a floor on grass", GrassProbe(), 400f);
            if (!ProbesOnly || Asked("sea")) yield return Probe("sea", "P-W", SeaProbe(), 900f);
        }

        // Not an iterator, and nothing of Build Mode in it: Run D's launch without that mod comes through here.
        protected override IEnumerator WorldChecks() =>
            RoundRows.Length > 0 ? RoundRun() :   // SelfTest.Round.cs
            Words.Contains("rundmap") ? Guard("rundmap", RunDMap(), 900f) : AllChecks();   // RunDMap.cs

        private IEnumerator AllChecks()
        {
            if (Words.Contains("runmigbuild"))   // RunDMigrate*.cs: nothing else runs in its launch
            {
                yield return Guard("runmigbuild", MigBuild(), 3500f);
                yield break;
            }
            if (Words.Contains("migcheck"))   // RunDMigrate*.cs: nothing else runs in its launch
            {
                yield return Guard("migcheck", MigCheck(), 3500f);
                yield break;
            }
            if (Words.Contains("guide"))   // RunDGuide.cs: nothing else runs in its launch
            {
                yield return Guard("guide", Guide(), 3500f);
                yield break;
            }
            if (Words.Contains("rund"))   // RunD.cs: nothing else runs in its launch
            {
                yield return Guard("rund", RunD(), 6500f);
                yield break;
            }
            if (Words.Contains("runc"))   // RunC.cs: nothing else runs in its launch
            {
                yield return Guard("runc", RunC(), 6500f);
                yield break;
            }
            if (Words.Contains("runb2"))   // RunB2.cs: nothing else runs in its launch
            {
                yield return Guard("runb2", RunB2(Words.Contains("full")), 5000f);
                yield break;
            }
            if (Words.Contains("runb"))   // RunB.cs: nothing else runs in its launch
            {
                yield return Guard("runb", RunB(), 5000f);
                yield break;
            }
            if (Words.Contains("runa2"))   // RunA2.cs: nothing else runs in its launch
            {
                yield return Guard("runa2", RunA2(), 2700f);
                yield break;
            }
            if (Words.Contains("runa"))   // RunA.cs: nothing else runs in its launch
            {
                yield return Guard("runa", RunA(), 2700f);
                yield break;
            }
            if (RunWords.Gated(_only.Value))   // never on into the older checks
            {
                Check("there is a section list for these words", false, _only.Value);
                yield break;
            }
            // The furniture page's parts were written when it was in the Tab menu, and the building ones before Build mode
            // opened its menu by itself.
            ModMenu.Add(this, "Furniture", BuildMenu.TabIcon("settings"), FurniturePage.Build);
            BuildMode.NoMenuAtStart = true;
            BuildMode.NoAgain = true;   // the older parts expect empty hands after a put-down
            if (Words.Contains("catalogue"))   // CatalogueProbe.cs: nothing else runs in its launch
            {
                yield return Guard("catalogue", CatalogueProbe(), 2700f);
                yield break;
            }
            var toolkitTest = PluginInstance("cwan.toolkitselftest");
            if (toolkitTest != null && !ProbesOnly)
            {
                // It ends with a world reload, so the checks below start with untouched furniture.
                var section = toolkitTest.GetType().GetMethod("WorldObjectsChecks060w", BindingFlags.NonPublic | BindingFlags.Instance);
                Check("ToolkitSelfTest has its worldobjects section", section != null);
                if (section != null) yield return Guard("worldobjects (ToolkitSelfTest)", (IEnumerator)section.Invoke(toolkitTest, null), 1100f);
            }
            bool loaded = PluginLoaded("cwan.mapoverlay") && PluginLoaded("cwan.buildmode");
            Check("MapOverlay and BuildMode are loaded", loaded);
            if (!loaded) yield break;
            if (ProbesOnly)
            {
                yield return Probes();
                if (NewOnly) yield return NewOnlyChecks();
                if (SpawnOnly) yield return Guard("spawn points", SpawnChecks(), 1800f);
                if (PlatformOnly) yield return PlatformChecks();
                if (MissionsOnly) yield return MissionChecks();
                yield break;
            }
            yield return EditorChecks();
            yield return BuildChecks();
            yield return HouseChecks();   // the shapes, then loading near the players
            yield return StreamChecks();
            yield return Probes();
            // A probe that failed half way may have left no character behind for a while.
            var back = new Outcome();
            yield return WaitCharacter(LocalPc(), back, 60f);
            if (!back.Ok) Info("[probe] no character after the probes");
            yield return Guard("spawn points", SpawnChecks(), 1800f);
            yield return PlatformChecks();
            yield return MissionChecks();   // last: it ends the test world's achievements
        }
    }
}
