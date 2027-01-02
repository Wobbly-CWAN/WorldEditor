// The catalogue probe. Only = catalogue, the automatic run only; no other section runs with it.
// It logs and takes pictures (BuildModeSelfTest-shots: catalogue.log, the icon sheet), never adds a PASS except for having run.
// Save rules (2.0): a world made new for this run: before the slot loads, CatNewWorld moves the copy's slot folder aside (the
// runner puts the copy's saves back) and blocks every achievement for the whole process; if either fails, no world loads at all.
// CatArm checks both again in the world, and that achievements are off in it, before the first spawn;
// player 1's saved values compared after every object, the first change ending all spawning; a name is written and flushed
// before its spawn; every spawn goes through CatHarmless in its callback before anything else; everything is taken away after.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HawkNetworking;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Profiling;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // "what|id|name", picked from the scan. Ids and names only.
        private static readonly string[] CatSpawns =
        {
            "money|46352a69b4f986940bf8a1677107f68a|MoneyBag",
            "museum|c099f312e60a301469d5eff5b81bf869|Artifact_AncientFossils_Ammonite",
            "coin|a7b2f5a3d1864e24ca26f10c44a312b9|Coin_Moon",
            "key|bcc462517910685488915a789edd6faf|Cave_Maze_Key_Orb",
            "fish|a2b6e523fc9d0c4449fd9ba7ce629b1f|Angel Fish_Dynamic",
            "ore|cc4a68541a8d2c04b8a75cb7e0afc203|Gold_Rock_Small",
            "bomb|3a1cac1a6586a504e8dec2a056e20568|Cannon_Ball",
            "beatbox|7ef2a4841e326564ab75db79433f0877|RecordPlayer",
            "umbrella|65e19a3c5fb92df4cb0d99daca342cec|Prop_Umbrella_01",
            "trampoline|70945b696eb0a1848a75fe1904937899|Bed_BeachHut",
            "two-bodies|47fecd2f235b49e4a9eafdadb734fb25|BouncyCastle",
            "named|4bef11561118bdc41bf53cb7717f2b71|GolfBall",
            "named|c70b32cd633d0db429dc569a8e097c60|FlashLight",
            "named|b61a5ed89b48be84b8f9615f9ef243ed|Lamp Post",
            "named|977ba7db43f4fea448dc4f212e4c190e|Fence_Panel",
            "named|4381f40acd9ff0144888c393bf79e499|Double Bed Green",
            "named|dbec9782052ba3246871218035b889eb|KnightDoor",
            "named|16e805abc592410438bc57951885ac00|WaterFountain",
            "named|e86c97944c0fdb047a70e0911b5060ee|WindMill",
            "named|5bb8dfe86cc786242b917b0aa1d25f3b|Bridge",
            "named|c858ae6c5507f8143911e1bcc182fcb2|MallElevator",
            "named|89fc09481c7b8754e98d986233c60db7|Animal_Cat",
            "named|1d9adae2d47ad15479f0020a9e13e7fc|Vehicle_Convertable",
            "space|8982fc3e8c6730141af1d160afa3c66a|Bobblehead_RobotChef",
            "space|9b8bc34a1d78ed8408d0bd6862c1990e|SpaceFish_Mecha Piranha",
        };

        private static readonly string[] CatIcons =
        {
            "loose|3f4285fa7e0711943ae5ad9272506563|Axe_Woodland",
            "loose|ef0c9dba11f2702438414876a1515ba2|Horse on stick",
            "loose|7300973ddd96cbc4598aa606edab2928|Ceiling.002",
            "loose|ec63b3f6118cd59439f689a7b05022ad|Roof Dynamic.006",
            "loose|94445dc3990f0734e99ed91a8cfafdf2|Prop_Lamp_03",
            "loose|a78134aa082b3f34d907410841558b32|Prop_Tv_01",
            "loose|2843d31398c7abb408f1b2f9bc3ee7a5|Treasure_Silver_Ring",
            "loose|16ee4494b9018f94ca782b358cce3583|PropShop_Prop_SeaWeed",
            "loose|951449c3b12847f4b951869e3c1b9603|FirstAidKit",
            "loose|deb5e19d6896c72438ee20ae98cbeebc|BobSled",
            "loose|efa8f9b95e9489e49a60ff4068ac692f|RemoteExplosive",
            "loose|216a44d65b5f5fa4da0cb14153b4ce50|Artifact_IceCave_Mamoth Tusk",
            "loose|b34a1078dd9b3bb41bee2046d8da3360|PropShop_SweetCorn",
            "loose|8548ad585431ecc428b595bf711ccef2|Prop_Draw_03",
            "loose|5b1d7c25daaeec648bc6063bd0768c6a|StoryCounter_3",
            "loose|3f3d08e3430e6974996ef97dc1ae76f3|Alien Proof",
            "loose|a778025dc39a535419a53b322ea8ff3e|WickerBasket_1",
            "loose|8a032fee58f90f4438a2ec85d30f5d66|Prop_Game_Pad",
            "loose|6c3bcbf412ef79541961848624b6d2d7|IdeaBulb_SofaUnlock",
            "loose|7b6ba84a4234b9a4b891a5eb01005d7c|WrongSword_1",
            "skinned|51b36a7929eb3a444a1549d049a57ada|LostCow_Cow",
            "skinned|1153854968e6bd544b558107e95ef340|TreeTop Road",
            "skinned|b09924a186b0dc94da2a683b63099235|Electric Avenue",
            "skinned|9279968056b0fad4cb29f8c77175e556|Sandy Street",
            "skinned|8d5d276824787e84ba6b4a764fe3b1dd|Blueberry Street",
            "standing|605c3874cab20ff449d162204b3f434f|BankDoor",
            "standing|aa6fb1eead16ba347adc0663416542c7|BankVase_Parts",
            "standing|2493101ae2dc15947962144ea3fbfbe2|Treasure_Present",
            "standing|386d594d60ee6d246a866b3ecec93bd4|Slippery Street",
            "standing|3fa864eeff6e6be4b92205b874d30a2b|4_Green_ShoppingBasket",
            "standing|95be6c06d6a82fa448cac3470b13e16c|Mineral_Wall_Diamond",
            "standing|f009c72ac47b0fe419268d18deb338c0|Wizard_Cape_TeleportDoorway",
            "standing|6eaf3a4e90908314b81c9f4beaad3664|Fire Hose",
            "standing|8d82bd4988a0a7c46b3637f7af990cb9|PaintTube_Pushable",
            "standing|044de17b256beef41ace934b011ac0e4|BankVaultDoor",
            "big|e4155f25bd07d194daa7a47b9600cfe5|Sewer_Map_V4",
            "big|03e94b4dc4ec69f41a1a749b2dbfe7bf|JellyCarMachine",
            "big|c226cd69aef1dc5459d983ea983dfa64|Sewer_Dud_V3 Variant 06",
            "big|e905c487bb9d092458db45edc2e754b2|Sewer_Dud_V5 Variant 03",
            "big|e24e0d6118fcbc5479f7cfa339b3e562|Sewer_Museum_V1",
            "vehicle|3176cf2bf045fa64d9c103f09291b064|Vehicle_GarbageTruck",
            "vehicle|93a6343ca380f324ba25bdf35e863ebc|Vehicle_LargePlane",
            "vehicle|fc59ed63ae106044ea50e184628cde69|Vehicle_TreeCutter",
            "vehicle|a5012231fba844f499001795e8c532ca|Vehicle_FormulaWobbly",
            "vehicle|c88b6fbb4fa297d4ea77e18f258d9c95|Vehicle_RocketBike",
            "reward|170258e251ce1484189b44234c9c1894|Artifact_ParadiseIsland_Flower",
            "reward|61cfa9519675fe94d84f4e5f98099fd4|Arctic Cod_Dynamic",
            "reward|10d11287319e42c41b4959709975e63b|Artifact_Trex_TailPart",
            "reward|8d7f2c47b78cadb41ba4c1c2cd693874|Treasure_Bronze_Ingot",
            "reward|70414e6478db30e42891662095cc848a|Worm_Dynamic",
        };

        // Components a copy must not keep, the museum piece first while its GUID is still the old one.
        private static readonly string[] CatRemove =
        {
            "MuseumArtifact", "MoneyBag", "PuzzleCoin", "MineOre", "IceCreamScoop", "CandyCane", "GarbageBag",
            "ConstructionResourceBag", "MountainBaseScienceSmallContainer", "LumberTreeCut",
        };

        private const float CatPadX = 625f, CatPadZ = -1171.9f;   // flat open ground, as ToolkitSelfTest's pad

        private sealed class CatMade
        {
            internal string What, Id, Name;
            internal HawkNetworkBehaviour Nb;
            internal GameObject Go;
            internal Vector3 At;
            internal List<Guid> PrefabGuids = new List<Guid>();
            internal string Failed;
        }

        private readonly List<HawkNetworkBehaviour> _catMade = new List<HawkNetworkBehaviour>();
        private readonly List<Type> _catRemoveTypes = new List<Type>();
        private Dictionary<string, string> _catValues;
        private string _catStop;   // not null: nothing more is spawned
        private int _catRound;

        private static string CatDir => Path.Combine(BepInEx.Paths.GameRootPath, "BuildModeSelfTest-shots");

        // ------------------------------------------------------------------ the log

        /// <summary>To BepInEx's log and to catalogue.log, both on disk when this returns, so a crash names what was being done.</summary>
        private static void CatSay(string line)
        {
            Info("[cat] " + line);
            try
            {
                Directory.CreateDirectory(CatDir);
                File.AppendAllText(Path.Combine(CatDir, "catalogue.log"), $"{Time.realtimeSinceStartup:F1} {line}\n");
                foreach (var listener in BepInEx.Logging.Logger.Listeners)
                {
                    var writer = listener.GetType().GetProperty("LogWriter")?.GetValue(listener) as TextWriter
                        ?? listener.GetType().GetField("LogWriter")?.GetValue(listener) as TextWriter;
                    writer?.Flush();
                }
            }
            catch (Exception e) { Info("[cat] the log couldn't be flushed: " + e.Message); }
        }

        // ------------------------------------------------------------------ a world of its own, before any world loads

        private const string CatMarkFile = "catalogue-probe.txt";
        private static bool _catNoAchievements;
        private static readonly List<string> _runaTried = new List<string>();
        private string _catMark;   // what this run wrote into its new slot folder; null: it didn't make one

        /// <summary>The kit calls this right before it loads the slot. It loads it even when this throws (only a FAIL is
        /// counted), so every Run list checks again in the world (RunLocked).</summary>
        protected override void BeforeWorld()
        {
            if (Words.Contains("migcheck")) { MigBefore(); return; }
            if (Words.Contains("guide")) { GuideBefore(); return; }
            if (!RunWords.NewWorld(_only.Value)) return;
            CatSay($"run-word-rule: '{_only.Value}' plays a world of its own");
            // The kit loads the slot even when this throws, so the gate goes in whatever happens before it.
            try
            {
                CatNewWorld();
                if (Words.Contains("runa2")) RunaPlantSettings();
            }
            finally { if (RunWords.Gated(_only.Value)) RunaGate(); }
        }

        /// <summary>
        /// The test PC's Steam copy holds the player's worlds in every slot, so the slot is emptied first: its folder is moved out
        /// of the save folder (never deleted), and the game then makes a new world. Throws when anything isn't as expected.
        /// </summary>
        private void CatNewWorld()
        {
            _catMark = null;
            if (!Auto.Value) throw new InvalidOperationException("the catalogue probe is for the automatic run only");
            CatBlockAchievements();

            string slot = CatSlotDir(SaveSlot.Value, out string copy);
            if (Directory.Exists(slot))
            {
                string aside = Path.Combine(Path.Combine(copy, "CWAN-backups"), $"SaveSlot_{SaveSlot.Value}-before-catalogue-{DateTime.Now:yyyyMMdd-HHmmss}");
                Directory.CreateDirectory(Path.GetDirectoryName(aside));
                Directory.Move(slot, aside);
                CatSay($"slot {SaveSlot.Value} moved aside to {aside}");
            }
            if (Directory.Exists(slot)) throw new IOException("the slot's folder is still there: " + slot);
            Directory.CreateDirectory(slot);
            string mark = Guid.NewGuid().ToString("N");
            File.WriteAllText(Path.Combine(slot, CatMarkFile), mark);
            _catMark = mark;
            CatSay($"slot {SaveSlot.Value} is empty: the game makes a new world in {slot}");
        }

        /// <summary>The slot's folder, only when it's inside a modded copy's own save folder (CWAN/&lt;id&gt;/Save); throws otherwise.</summary>
        private static string CatSlotDir(int slot, out string copy)
        {
            string saves = Path.GetFullPath(SaveGameManager.InstanceRaw.GetFullSavePath());
            string copies = Path.GetFullPath(Application.persistentDataPath + "/CWAN/");
            if (!saves.StartsWith(copies, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("the save folder isn't a modded copy's own: " + saves);
            var parts = saves.Substring(copies.Length).Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !parts[1].Equals("Save", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("not a copy's save folder: " + saves);
            if (slot < 1 || slot > 5) throw new InvalidOperationException("no slot " + slot);
            copy = Path.Combine(copies, parts[0]);
            return Path.Combine(Path.Combine(saves, "GameSaves"), "SaveSlot_" + slot);
        }

        /// <summary>
        /// They go to the player's Steam or Xbox account, whatever the save. The toolkit's switch works per world, only once the
        /// world is in, and lets one through when its own check fails; this one covers loading too and lets nothing through.
        /// </summary>
        private static void CatBlockAchievements()
        {
            if (_catNoAchievements) return;
            var harmony = new Harmony("cwan.buildmodeselftest.noachievements");
            foreach (var name in new[] { "UnlockAchievement", "LockAchievement" })   // the only two that queue one, on both editions
            {
                var method = AccessTools.Method(typeof(AchievementManager), name, new[] { typeof(WobblyAchievement), typeof(PlayerController) })
                    ?? throw new MissingMethodException("AchievementManager", name);
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(SelfTest), nameof(CatNoAchievement)));
                var info = Harmony.GetPatchInfo(method);
                if (info == null || !info.Prefixes.Any(p => p.owner == harmony.Id)) throw new InvalidOperationException(name + " couldn't be blocked");
            }
            _catNoAchievements = true;
            CatSay("achievements blocked for this whole run");
        }

        private static bool CatNoAchievement(WobblyAchievement achievement)
        {
            try { _runaTried.Add(achievement.ToString()); CatSay("achievement blocked: " + achievement); } catch { }
            return false;
        }

        /// <summary>Null when the loaded world is the one this run made, else why not. Never throws.</summary>
        private string CatNotOurs()
        {
            try
            {
                if (_catMark == null) return "this run made no new world";
                if (!_catNoAchievements) return "achievements aren't blocked";
                var active = SaveGameManager.InstanceRaw.GetActiveSlotData();
                int slot = active == null ? 0 : active.GetSaveSlot();
                if (slot != SaveSlot.Value) return $"slot {slot} is loaded, not {SaveSlot.Value}";
                string file = Path.Combine(CatSlotDir(slot, out _), CatMarkFile);
                if (!File.Exists(file) || File.ReadAllText(file) != _catMark) return "the loaded slot doesn't hold this run's mark";
                return null;
            }
            catch (Exception e) { return "the world can't be checked: " + e.Message; }
        }

        // ------------------------------------------------------------------ the probe

        private IEnumerator CatalogueProbe()
        {
            if (!Auto.Value) { CatSay("only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            var back = new Outcome();
            yield return WaitCharacter(LocalPc(), back, 60f);
            if (!back.Ok) { Check("catalogue: a character to work with", false); yield break; }

            bool maySpawn = CatArm();   // before anything else: 2.0
            CatSay($"spawning {(maySpawn ? "allowed" : "NOT allowed: " + _catStop)}");
            CatList();
            yield return CatDrawIcons();
            if (maySpawn)
            {
                bool reload = false;
                try
                {
                    ComputeMask();
                    yield return CatSpawnAll();
                    yield return CatHarmlessHolds();
                    yield return CatVehicle();
                    reload = true;
                }
                finally { CatTakeAll(); }
                if (reload) yield return CatReload();
            }
            CatSay("end: " + (_catStop == null ? "no saved value changed" : "STOPPED: " + _catStop));
            Check("catalogue: the probe ran to its end (its answers are in catalogue.log)", true);
            Check("catalogue: player 1's saved values never changed, and spawning was possible", _catStop == null, _catStop ?? "");
        }

        /// <summary>2.0: the world is the one this run made, achievements are off in this world, the values can be read, and
        /// Harmless has everything it needs. False: parts 1 and 2 only.</summary>
        private bool CatArm()
        {
            try
            {
                CatSay($"save folder {SaveGameManager.InstanceRaw.GetFullSavePath()}, slot {SaveSlot.Value}, game {GameInfo.Version} ({GameInfo.Flavour})");
                _catStop = CatNotOurs();
                if (_catStop != null) return false;
                // Elsewhere, and on the way to it, no mission counts as done: every later look at the island would be a change.
                if (ModWorld.Kind != WorldKind.Island) { _catStop = "the island isn't loaded: " + ModWorld.Kind; return false; }
                if (!Net.IsAuthority || !ModWorldObjects.Available) { _catStop = "not the world's owner, or no ModWorldObjects"; return false; }
                if (!Achievements.Available) { _catStop = "achievements can't be switched off"; return false; }
                Achievements.SwitchOffInThisWorld(this, "catalogue probe");
                if (!Achievements.OffInThisWorld) { _catStop = "achievements didn't go off in this world"; return false; }
                CatSay("achievements off in this world: " + Achievements.OffReason);

                _catRemoveTypes.Clear();
                foreach (var name in CatRemove)
                {
                    var type = typeof(DynamicObject).Assembly.GetType(name);
                    if (type == null) { _catStop = "no game type " + name; return false; }
                    _catRemoveTypes.Add(type);
                }
                if (CatInfo(typeof(HawkNetworkBehaviour), "assetID") == null) { _catStop = "no assetID to clear"; return false; }

                _catValues = CatRead();
                CatSay("saved values: " + CatShow(_catValues));
                // A second proof that it's new, from what the game loaded.
                var old = new[] { "presents", "snowmen", "barrels", "candycanes", "vehicles", "pets", "museum found", "fish caught" }.Where(k => _catValues[k] != "0").ToArray();
                if (old.Length > 0) { _catStop = "not a new world: it already has " + string.Join(", ", old); return false; }
                return true;
            }
            catch (Exception e) { _catStop = "the checks before spawning threw: " + e; return false; }
        }

        // ------------------------------------------------------------------ the saved values

        private static MemberInfo CatInfo(Type type, string name)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (; type != null; type = type.BaseType)
            {
                var p = type.GetProperty(name, all);
                if (p != null) return p;
                var f = type.GetField(name, all);
                if (f != null) return f;
            }
            return null;
        }

        private static object CatGet(object o, string name)
        {
            var member = CatInfo(o.GetType(), name) ?? throw new MissingMemberException(o.GetType().Name, name);
            return member is PropertyInfo p ? p.GetValue(o) : ((FieldInfo)member).GetValue(o);
        }

        private static string CatCount(object list) => list == null ? "0" : CatGet(list, "Count").ToString();

        /// <summary>Player 1's saved values and the world's museum and missions. Throws when one can't be read.</summary>
        private Dictionary<string, string> CatRead()
        {
            var data = LocalPc().GetPlayerPersistentData();
            var misc = data.MiscData;
            var v = new Dictionary<string, string>
            {
                ["money"] = CatGet(misc, "money").ToString(),
                ["presents"] = CatCount(CatGet(misc, "presentsUnlocked")),
                ["snowmen"] = misc.GetWobblyStat(WobblyPlayerStat.SnowmanDestroyed).ToString(),
                ["barrels"] = misc.GetWobblyStat(WobblyPlayerStat.ToxicWasteBarrelsFed).ToString(),
                ["candycanes"] = misc.GetWobblyStat(WobblyPlayerStat.CandyCanes).ToString(),
                ["pets"] = data.PetData == null ? "0" : CatCount(CatGet(data.PetData, "unlockedPets")),
                ["vehicles"] = data.VehiclesData == null ? "0" : CatCount(CatGet(data.VehiclesData, "Vehicles")),
            };
            foreach (var list in new[] { "WardrobeHats", "WardrobeTops", "WardrobeBottoms", "WardrobeOutfits" })
                v[list] = data.WardrobeData == null ? "0" : CatCount(CatGet(data.WardrobeData, list));
            var manager = UnityEngine.Object.FindObjectOfType<WorldMissionManager>();
            v["missions completed"] = CatCount(manager.GetCompletedMissions());
            var museums = UnityEngine.Object.FindObjectsOfType<WorldMissionMuseum>(true);
            // A new world may not have started them yet; without its mission a find can't be recorded, so none is 0.
            v["museum found"] = museums.Sum(m => int.Parse(CatCount(CatGet(CatGet(m, "museumData"), "nonSerialized_foundArtifacts_GUIDs")))).ToString();
            v["fish caught"] = UnityEngine.Object.FindObjectsOfType<WorldMissionFishing>(true).Sum(CatFish).ToString();
            return v;
        }

        private static int CatFish(WorldMissionFishing mission)
        {
            mission.GetFishStats(out _, out _, out int total);
            return total;
        }

        private static string CatShow(Dictionary<string, string> v) => string.Join(", ", v.Select(p => $"{p.Key} {p.Value}").ToArray());

        /// <summary>Reads the values again. Any change, or a value that can't be read, ends all spawning and names what did it.</summary>
        private bool CatUnchanged(string after)
        {
            if (_catStop != null) return false;
            try
            {
                var now = CatRead();
                var changed = _catValues.Where(p => now[p.Key] != p.Value).Select(p => $"{p.Key} {p.Value} -> {now[p.Key]}").ToArray();
                if (changed.Length == 0) return true;
                _catStop = $"after {after}: {string.Join(", ", changed)}";
            }
            catch (Exception e) { _catStop = $"after {after}: the saved values can't be read: {e.Message}"; }
            CatSay("STOP " + _catStop);
            return false;
        }

        // ------------------------------------------------------------------ 1. which ids this version has

        private void CatList()
        {
            try
            {
                var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuildModeSelfTest.catalogue-ids.tsv");
                if (stream == null) { CatSay("list: no id list in this build"); return; }
                var all = new Dictionary<string, int[]>();
                using (var reader = new StreamReader(stream))
                    for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                    {
                        var p = line.Split('\t');
                        if (p.Length < 3) continue;
                        if (!all.TryGetValue(p[0], out var n)) all[p[0]] = n = new int[2];
                        n[0]++;
                        // What the game's own spawn asks (ModWorldObjects.IsKnown is this; not in the dev package the test builds with).
                        if (HawkNetworkManager.DefaultInstance.GetNetworkAssetReference(Guid.Parse(p[1]).ToGame()) != null) n[1]++;
                        else CatSay($"list: unknown {p[0]} {p[1]} {p[2]}");
                    }
                foreach (var p in all) CatSay($"list: {p.Key}: {p.Value[1]} of {p.Value[0]} ids known");
            }
            catch (Exception e) { CatSay("list: threw " + e); }
        }

        // ------------------------------------------------------------------ 2. icons (nothing of the game is created)

        private const int IconSize = 128;

        private sealed class CatLoad
        {
            internal AsyncOperationHandle<GameObject> Handle;
            internal bool Have, Released;
            internal GameObject Result;
            internal string Error;
            internal float Ms;

            internal void Release()
            {
                if (!Have || Released) return;
                Released = true;
                Addressables.Release(Handle);
            }
        }

        private static IEnumerator CatLoadAsset(string id, CatLoad load)
        {
            var watch = Stopwatch.StartNew();
            try { load.Handle = Addressables.LoadAssetAsync<GameObject>(id); load.Have = true; }
            catch (Exception e) { load.Error = e.Message; yield break; }
            while (!load.Handle.IsDone && watch.Elapsed.TotalSeconds < 30) yield return null;
            load.Ms = (float)watch.Elapsed.TotalMilliseconds;
            if (!load.Handle.IsDone) load.Error = "not loaded after 30 s";
            else if (load.Handle.Status != AsyncOperationStatus.Succeeded || !load.Handle.Result) load.Error = "status " + load.Handle.Status;
            else load.Result = ModInterop.Keep(load.Handle.Result);
        }

        private static string CatMemory()
        {
            var process = Process.GetCurrentProcess();
            process.Refresh();
            return $"Unity {Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, process working set {process.WorkingSet64 >> 20} MB, private {process.PrivateMemorySize64 >> 20} MB";
        }

        private IEnumerator CatDrawIcons()
        {
            int layer = Enumerable.Range(8, 24).Reverse().FirstOrDefault(i => LayerMask.LayerToName(i).Length == 0);
            if (layer == 0) { CatSay("icons: no free layer"); yield break; }
            CatSay($"icons: layer {layer}");
            var sheet = new Color32[CatIcons.Length][];
            // The first pass is cold and gives the times per object; the next two compare the handles, both with a warm disk.
            yield return CatIconPass("kept-4 (cold)", 4, layer, sheet, true);
            yield return CatIconPass("released at once", 0, layer, null, false);
            yield return CatIconPass("kept-4 (warm)", 4, layer, null, false);
            try { CatSheet(sheet); }
            catch (Exception e) { CatSay("icons: the sheet couldn't be written: " + e); }
        }

        private IEnumerator CatIconPass(string name, int keep, int layer, Color32[][] sheet, bool each)
        {
            var kept = new Queue<CatLoad>();
            CatSay($"icons, {name}: memory before {CatMemory()}");
            var total = Stopwatch.StartNew();
            float longest = 0f;
            int failed = 0;
            try
            {
                for (int i = 0; i < CatIcons.Length; i++)
                {
                    var p = CatIcons[i].Split('|');
                    if (each) CatSay($"icon {i} {p[0]} {p[2]} {p[1]}: loading");
                    var load = new CatLoad();
                    kept.Enqueue(load);
                    var loading = CatLoadAsset(p[1], load);
                    while (loading.MoveNext()) { yield return loading.Current; longest = Mathf.Max(longest, Time.unscaledDeltaTime); }
                    string line;
                    if (load.Result == null) { failed++; line = "FAILED " + load.Error; }
                    else
                    {
                        try
                        {
                            var pixels = CatRender(load.Result, layer, out int renderers, out float render, out float read);
                            if (pixels == null) { failed++; line = "nothing to draw"; }
                            else
                            {
                                if (sheet != null) sheet[i] = pixels;
                                line = $"load {load.Ms:F0} ms, render {render:F1} ms, read back {read:F1} ms, {renderers} renderers, {CatDeflated(pixels)} bytes";
                            }
                        }
                        catch (Exception e) { failed++; line = "threw " + e; }
                    }
                    if (each || line.StartsWith("threw") || line.StartsWith("FAILED")) CatSay($"icon {i} {p[2]}: {line}");
                    while (kept.Count > keep) kept.Dequeue().Release();
                    yield return null;
                    longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                }
                CatSay($"icons, {name}: {CatIcons.Length} in {total.Elapsed.TotalSeconds:F1} s, {failed} without a picture, longest frame {longest * 1000f:F0} ms; memory after {CatMemory()}");
            }
            finally { foreach (var load in kept) load.Release(); }
            yield return Wait(3f);
            CatSay($"icons, {name}: memory after releasing {CatMemory()}");
        }

        /// <summary>Plain copies of the prefab's meshes, drawn twice (on black and white) for the alpha; all put back in the same frame.</summary>
        private static Color32[] CatRender(GameObject prefab, int layer, out int renderers, out float renderMs, out float readMs)
        {
            renderers = 0;
            renderMs = readMs = 0f;
            var root = new GameObject("cat icon");
            var rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            try
            {
                var lower = new HashSet<int>();
                var first = new HashSet<int>();
                foreach (var group in prefab.GetComponentsInChildren<LODGroup>(true))
                {
                    var lods = group.GetLODs();
                    for (int l = 0; l < lods.Length; l++)
                        foreach (var r in lods[l].renderers)
                            if (r != null) (l == 0 ? first : lower).Add(r.GetInstanceID());
                }
                lower.ExceptWith(first);
                var bounds = new Bounds();
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || lower.Contains(r.GetInstanceID()) || !CatShown(r.transform)) continue;
                    var skin = r.GetComponent<SkinnedMeshRenderer>();
                    var filter = r.GetComponent<MeshFilter>();
                    Mesh mesh = skin != null ? skin.sharedMesh : r.GetComponent<MeshRenderer>() != null && filter != null ? filter.sharedMesh : null;
                    if (mesh == null) continue;
                    var matrix = r.transform.localToWorldMatrix;
                    if (skin != null)
                    {
                        var bones = skin.bones;
                        var poses = mesh.bindposes;
                        if (bones.Length > 0 && bones[0] != null && poses.Length > 0) matrix = bones[0].localToWorldMatrix * poses[0];
                    }
                    var copy = new GameObject("part") { layer = layer };
                    copy.transform.SetParent(root.transform, false);
                    Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1), z = matrix.GetColumn(2);
                    copy.transform.position = (Vector3)matrix.GetColumn(3) + new Vector3(0f, -5000f, 0f);
                    copy.transform.rotation = Quaternion.LookRotation(z, y);
                    copy.transform.localScale = new Vector3(Vector3.Dot(Vector3.Cross(x, y), z) < 0f ? -x.magnitude : x.magnitude, y.magnitude, z.magnitude);
                    copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var drawn = copy.AddComponent<MeshRenderer>();
                    drawn.sharedMaterials = r.sharedMaterials;
                    if (renderers++ == 0) bounds = drawn.bounds; else bounds.Encapsulate(drawn.bounds);
                }
                if (renderers == 0) return null;

                bool flat = bounds.size.y < 0.15f * Mathf.Max(bounds.size.x, bounds.size.z);
                var turn = Quaternion.Euler(flat ? 50f : 20f, 35f, 0f);
                float half = 0.01f;
                for (int c = 0; c < 8; c++)
                {
                    var corner = Vector3.Scale(bounds.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                    var seen = Quaternion.Inverse(turn) * corner;
                    half = Mathf.Max(half, Mathf.Abs(seen.x), Mathf.Abs(seen.y));
                }
                var camera = new GameObject("cat camera").AddComponent<Camera>();
                camera.transform.SetParent(root.transform, false);
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = half * 1.08f;
                camera.aspect = 1f;
                float radius = bounds.extents.magnitude;
                camera.transform.position = bounds.center - turn * Vector3.forward * (radius + 10f);
                camera.transform.rotation = turn;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 2f * radius + 20f;
                camera.cullingMask = 1 << layer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.targetTexture = rt;

                var mode = RenderSettings.ambientMode;
                var ambient = RenderSettings.ambientLight;
                bool fog = RenderSettings.fog;
                var suns = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional && l.enabled).ToArray();
                var active = RenderTexture.active;
                Color32[] black, white;
                try
                {
                    foreach (var sun in suns) sun.enabled = false;
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
                    RenderSettings.fog = false;
                    var light = new GameObject("cat light").AddComponent<Light>();
                    light.transform.SetParent(root.transform, false);
                    light.transform.rotation = Quaternion.Euler(45f, 10f, 0f);
                    light.type = LightType.Directional;
                    light.intensity = 0.9f;
                    light.cullingMask = 1 << layer;
                    var watch = Stopwatch.StartNew();
                    float rendering = 0f, reading = 0f;
                    Color32[] Once(Color background)
                    {
                        watch.Restart();
                        camera.backgroundColor = background;
                        camera.Render();
                        rendering += (float)watch.Elapsed.TotalMilliseconds;
                        watch.Restart();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                        var got = tex.GetPixels32();
                        reading += (float)watch.Elapsed.TotalMilliseconds;
                        var copy = new Color32[got.Length];
                        for (int i = 0; i < copy.Length; i++) copy[i] = got[i];
                        return copy;
                    }
                    black = Once(Color.black);
                    white = Once(Color.white);
                    renderMs = rendering;
                    readMs = reading;
                }
                finally
                {
                    RenderTexture.active = active;
                    camera.targetTexture = null;
                    RenderSettings.ambientMode = mode;
                    RenderSettings.ambientLight = ambient;
                    RenderSettings.fog = fog;
                    foreach (var sun in suns) sun.enabled = true;
                }
                var result = new Color32[black.Length];
                for (int i = 0; i < result.Length; i++)
                {
                    Color32 b = black[i], w = white[i];
                    int alpha = Mathf.Clamp(255 - (w.r - b.r + w.g - b.g + w.b - b.b) / 3, 0, 255);
                    byte Over(byte c) => alpha == 0 ? (byte)0 : (byte)Mathf.Min(255, c * 255 / alpha);
                    result[i] = new Color32(Over(b.r), Over(b.g), Over(b.b), (byte)alpha);
                }
                return result;
            }
            finally
            {
                root.SetActive(false);   // Destroy alone would leave them for this frame's cameras
                UnityEngine.Object.Destroy(root);
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>A loaded prefab is never activeInHierarchy: each parent's own switch.</summary>
        private static bool CatShown(Transform t)
        {
            for (; t != null; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static long CatDeflated(Color32[] pixels)
        {
            var bytes = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                bytes[i * 4] = pixels[i].r; bytes[i * 4 + 1] = pixels[i].g; bytes[i * 4 + 2] = pixels[i].b; bytes[i * 4 + 3] = pixels[i].a;
            }
            var into = new MemoryStream();
            using (var deflate = new DeflateStream(into, CompressionMode.Compress, true)) deflate.Write(bytes, 0, bytes.Length);
            return into.Length;
        }

        /// <summary>The icons ten to a row on grey, in the list's order, the first at the top left. Our own PNG writer: no Unity encoding.</summary>
        private static void CatSheet(Color32[][] icons, string fileName = "catalogue-icons.png", int columns = 10, int IconSize = 128)
        {
            int rows = (icons.Length + columns - 1) / columns, width = columns * IconSize, height = rows * IconSize;
            var raw = new byte[height * (1 + width * 3)];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y / IconSize * columns + x / IconSize, at = y * (1 + width * 3) + 1 + x * 3;
                    int back = (x % IconSize < 2 || y % IconSize < 2) ? 40 : 128;
                    var icon = i < icons.Length ? icons[i] : null;
                    var c = icon == null ? default : icon[(IconSize - 1 - y % IconSize) * IconSize + x % IconSize];   // textures start at the bottom
                    raw[at] = (byte)((c.r * c.a + back * (255 - c.a)) / 255);
                    raw[at + 1] = (byte)((c.g * c.a + back * (255 - c.a)) / 255);
                    raw[at + 2] = (byte)((c.b * c.a + back * (255 - c.a)) / 255);
                }
            var zipped = new MemoryStream();
            zipped.WriteByte(0x78); zipped.WriteByte(0x9C);
            using (var deflate = new DeflateStream(zipped, CompressionMode.Compress, true)) deflate.Write(raw, 0, raw.Length);
            uint a = 1, b = 0;
            foreach (var v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
            var sum = CatBig(b << 16 | a);
            zipped.Write(sum, 0, 4);
            Directory.CreateDirectory(CatDir);
            using (var file = File.Create(Path.Combine(CatDir, fileName)))
            {
                file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                CatChunk(file, "IHDR", CatBig((uint)width).Concat(CatBig((uint)height)).Concat(new byte[] { 8, 2, 0, 0, 0 }).ToArray());
                CatChunk(file, "IDAT", zipped.ToArray());
                CatChunk(file, "IEND", new byte[0]);
            }
            CatSay($"icons: sheet {fileName}, {columns} to a row");
        }

        private static byte[] CatBig(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

        private static void CatChunk(Stream to, string kind, byte[] data)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(kind).Concat(data).ToArray();
            uint crc = 0xFFFFFFFF;
            foreach (var v in body)
            {
                crc ^= v;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
            to.Write(CatBig((uint)data.Length), 0, 4);
            to.Write(body, 0, body.Length);
            to.Write(CatBig(~crc), 0, 4);
        }

        // ------------------------------------------------------------------ spawning, harmless

        /// <summary>In the frame the object is made. Returns the GUIDs the prefab gave it. Throws when the object
        /// isn't harmless afterwards.</summary>
        private List<Guid> CatHarmless(GameObject go)
        {
            foreach (var type in _catRemoveTypes)
                foreach (var c in ModInterop.Components(go, type, true))
                    UnityEngine.Object.DestroyImmediate(c);
            var guids = go.GetComponentsInChildren<GUIDComponent>(true);
            var old = guids.Select(c => c.GetGUID().ToGuid()).ToList();
            foreach (var c in guids) c.SetGUID(Guid.NewGuid().ToString());
            var all = go.GetComponentsInChildren<HawkNetworkBehaviour>(true);
            var assetId = CatInfo(typeof(HawkNetworkBehaviour), "assetID");
            foreach (var b in all)
                if (assetId is PropertyInfo p) p.SetValue(b, ""); else ((FieldInfo)assetId).SetValue(b, "");

            foreach (var type in _catRemoveTypes)
                if (ModInterop.Components(go, type, true).Count > 0) throw new InvalidOperationException($"a {type.Name} is still there");
            if (go.GetComponentsInChildren<GUIDComponent>(true).Any(c => old.Contains(c.GetGUID().ToGuid())))
                throw new InvalidOperationException("a GUID of the prefab is still there");
            if (all.Any(b => !string.IsNullOrEmpty(b.GetAssetIdRaw()))) throw new InvalidOperationException("an asset id is still there");
            return old;
        }

        /// <summary>One object through the game's own spawn by id, harmless in the callback. Its name is on disk before.</summary>
        private IEnumerator CatSpawn(CatMade made, Vector3 at)
        {
            if (_catStop != null) { made.Failed = "stopped"; yield break; }
            var spawn = ModInterop.Method(typeof(NetworkPrefab), "SpawnNetworkPrefab",
                typeof(string), typeof(Action<HawkNetworkBehaviour>), typeof(Vector3?), typeof(Quaternion?));
            if (spawn == null) { made.Failed = "no SpawnNetworkPrefab by id"; yield break; }
            if (!Achievements.OffInThisWorld) { _catStop = "achievements are on again"; CatSay("STOP " + _catStop); made.Failed = "stopped"; yield break; }
            string notOurs = CatNotOurs();
            if (notOurs != null) { _catStop = notOurs; CatSay("STOP " + _catStop); made.Failed = "stopped"; yield break; }
            made.At = at;
            GameObject raw = null;
            bool back = false, late = false;
            int round = _catRound;
            CatSay($"SPAWNING {made.What} {made.Name} {made.Id} at {at:F1}");
            ModInterop.Call(spawn, null, made.Id, (Action<HawkNetworkBehaviour>)(nb =>
            {
                back = true;
                if (nb == null) return;
                raw = nb.gameObject;
                try { made.PrefabGuids = CatHarmless(nb.gameObject); made.Nb = nb; made.Go = nb.gameObject; _catMade.Add(nb); }
                catch (Exception e)
                {
                    made.Failed = "not harmless: " + e;
                    CatTake(nb);
                    if (raw != null) raw.SetActive(false);   // it goes at the end of the frame; until then nothing of it starts or touches
                    return;
                }
                if (late || round != _catRound) CatTake(nb);
            }), at, Quaternion.identity);
            try
            {
                float t0 = Time.realtimeSinceStartup;
                while (!back && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            }
            finally { late = !back; }
            if (made.Failed != null && raw != null)
            {
                yield return Wait(1f);
                if (raw != null) { _catStop = $"{made.Name} isn't harmless and couldn't be taken away"; CatSay("STOP " + _catStop); }
            }
            if (made.Go == null && made.Failed == null) made.Failed = back ? "the game gave nothing" : "nothing came within 20 s";
        }

        private static void CatTake(HawkNetworkBehaviour nb) => Safely("cat", () =>
        {
            if (nb == null) return;
            var vehicle = nb.GetComponent<PlayerVehicle>();
            if (vehicle != null) vehicle.DestroyGameObject();
            else if (nb.networkObject != null) nb.networkObject.Destroy();
        });

        /// <summary>After a grab: still the object that was made harmless. The game's replacement would be a raw copy, so that ends all spawning.</summary>
        private void CatStillHarmless(CatMade made)
        {
            string wrong = null;
            try
            {
                if (made.Go == null) wrong = "it's gone, perhaps replaced by a raw copy";
                else if (_catRemoveTypes.Any(t => ModInterop.Components(made.Go, t, true).Count > 0)) wrong = "a removed script is back";
                else if (made.Go.GetComponentsInChildren<GUIDComponent>(true).Any(c => made.PrefabGuids.Contains(c.GetGUID().ToGuid()))) wrong = "a GUID of the prefab is back";
                else if (made.Go.GetComponentsInChildren<HawkNetworkBehaviour>(true).Any(b => !string.IsNullOrEmpty(b.GetAssetIdRaw()))) wrong = "an asset id is back";
            }
            catch (Exception e) { wrong = "it can't be checked: " + e.Message; }
            if (wrong == null || _catStop != null) return;
            _catStop = $"after grabbing {made.Name}: {wrong}";
            CatSay("STOP " + _catStop);
        }

        private void CatTakeAll()
        {
            _catRound++;
            foreach (var nb in _catMade) CatTake(nb);
            _catMade.Clear();
        }

        private static CatMade CatPick(string what) => CatPicked(CatSpawns.First(s => s.StartsWith(what + "|", StringComparison.Ordinal)));

        private static CatMade CatPicked(string line)
        {
            var p = line.Split('|');
            return new CatMade { What = p[0], Id = p[1], Name = p[2] };
        }

        /// <summary>The GUIDs the prefab carries, read from the loaded asset, and how often the game knows each.</summary>
        private static IEnumerator CatKnownGuids(string id, List<(Guid guid, int known)> into, CatLoad load)
        {
            yield return CatLoadAsset(id, load);
            if (load.Result == null) yield break;
            foreach (var c in load.Result.GetComponentsInChildren<GUIDComponent>(true))
            {
                var guid = c.GetGUID();
                into.Add((guid.ToGuid(), CatKnows(guid.ToGuid())));
            }
        }

        private static int CatKnows(Guid guid)
        {
            var manager = UnityEngine.Object.FindObjectOfType<GUIDComponentManager>();
            var list = manager == null ? null : manager.GetGUIDComponents(guid.ToGame());
            return list == null ? 0 : list.Count;
        }

        private static string CatAssetId(GameObject go)
        {
            var nb = go.GetComponent<HawkNetworkBehaviour>();
            return nb == null ? "(no behaviour)" : $"'{nb.GetAssetIdRaw()}'";
        }

        private static Vector3 CatGround(float x, float z, float fallback) => Ground(x, z) ?? new Vector3(x, fallback, z);

        // ------------------------------------------------------------------ 3 and 5. odd objects, then streaming

        private IEnumerator CatSpawnAll()
        {
            var reached = new Outcome();
            yield return Travel(CatPadX, CatPadZ, () => Ground(CatPadX, CatPadZ), reached);
            if (!reached.Ok) { CatSay("spawn: the open field wasn't reached: " + reached.Detail); yield break; }
            yield return Wait(3f);
            if (!CatUnchanged("going to the field")) yield break;
            float level = LocalPc().GetPlayerTransform().position.y;
            var all = new List<CatMade>();
            for (int i = 0; i < CatSpawns.Length && _catStop == null; i++)
            {
                var made = CatPicked(CatSpawns[i]);
                all.Add(made);
                var guids = new List<(Guid guid, int known)>();
                var asset = new CatLoad();
                yield return CatKnownGuids(made.Id, guids, asset);
                asset.Release();
                var at = CatGround(CatPadX + (i % 5 - 2) * 15f, CatPadZ + 20f + i / 5 * 15f, level) + Vector3.up;
                using (var log = new LogCapture(true))
                {
                    yield return CatSpawn(made, at);
                    Vector3 from = made.Go != null ? made.Go.transform.position : at;
                    yield return Wait(5f);
                    var errors = log.Lines.Where(l => l.Contains("Exception") || l.StartsWith("[Error", StringComparison.Ordinal)).ToList();
                    string guidsNow = string.Join(", ", guids.Select(g => $"{g.known} -> {CatKnows(g.guid)}").ToArray());
                    CatSay($"spawn {made.Name}: " + (made.Failed != null ? "FAILED " + made.Failed
                        : made.Go == null ? "gone within 5 s"
                        : $"moved {Vector3.Distance(from, made.Go.transform.position):F2} m, assetID {CatAssetId(made.Go)}, bodies {made.Go.GetComponentsInChildren<Rigidbody>().Length}")
                        + $"; prefab GUIDs known [{guidsNow}]; {errors.Count} error lines");
                    foreach (var line in errors.Take(5)) CatSay("  " + (line.Length > 400 ? line.Substring(0, 400) : line));
                }
                if (made.Go != null)
                {
                    var box = Box(made.Go);
                    float far = Mathf.Clamp(box.extents.magnitude * 2f, 3f, 25f);
                    yield return Look("cat", box.center + new Vector3(-0.6f, 0.45f, -0.65f) * far, box.center, 0.5f);
                    yield return Shot($"cat-{i:00}-{made.What}");
                }
                if (!CatUnchanged(made.Name)) break;
            }
            yield return EndCamera();

            var there = all.Where(m => m.Go != null).ToList();
            yield return Travel(CatPadX, CatPadZ + 1000f, () => Ground(CatPadX, CatPadZ + 1000f), reached);
            yield return Wait(15f);
            CatSay($"streaming: 1,000 m away {(reached.Ok ? "" : "NOT REACHED ")}with {there.Count} objects behind; removed by the game: {CatGone(there)}");
            yield return Travel(CatPadX, CatPadZ, () => Ground(CatPadX, CatPadZ), reached);
            yield return Wait(5f);
            CatSay($"streaming: back; removed by the game: {CatGone(there)}");
            CatUnchanged("streaming away and back");
            CatTakeAll();
            yield return Wait(2f);
        }

        private static string CatGone(List<CatMade> there)
        {
            var gone = there.Where(m => m.Go == null).Select(m => m.Name).ToArray();
            return gone.Length == 0 ? "none" : $"{gone.Length}: {string.Join(", ", gone)}";
        }

        // ------------------------------------------------------------------ 4. does harmless hold

        private IEnumerator CatHarmlessHolds()
        {
            foreach (var what in new[] { "money", "museum", "fish", "key" })
            {
                if (_catStop != null) yield break;
                var made = CatPick(what);
                var from = LocalPc().GetPlayerTransform().position;
                yield return CatSpawn(made, CatGround(from.x, from.z + 3f, from.y) + Vector3.up);
                if (made.Failed != null) { CatSay($"grab {made.Name}: not spawned: {made.Failed}"); continue; }
                yield return Wait(3f);
                if (made.Go == null) { CatSay($"grab {made.Name}: gone before the grab"); continue; }
                var stand = Stand(made.Go, 0f);
                if (stand != null) yield return Place(stand.Value, Box(made.Go).center);
                var body = LocalPc().GetPlayerCharacter().GetPlayerBody();
                if (made.Go != null)
                {
                    ForceGrab(body.GetLeftHand(), made.Go);
                    ForceGrab(body.GetRightHand(), made.Go);
                }
                yield return Wait(2f);
                body.GetLeftHand().ForceUngrab();
                body.GetRightHand().ForceUngrab();
                yield return Wait(2f);
                CatSay($"grab {made.Name}: the same object still there {made.Go != null}{(made.Go != null ? ", assetID " + CatAssetId(made.Go) : "")}");
                CatStillHarmless(made);
                CatUnchanged("grabbing " + made.Name);
                CatTakeAll();
                yield return Wait(1f);
            }
            // The bag into a cash machine, the museum piece into the museum's deposit (places from the scene files).
            yield return CatDrop("money", "cash machine", new Vector3(535f, 34.9f, 67.2f),
                () => UnityEngine.Object.FindObjectsOfType<Bank>().Select(b => b.transform));
            yield return CatDrop("museum", "museum deposit", new Vector3(-620f, 58.2f, -286.2f),
                () => UnityEngine.Object.FindObjectsOfType<ServerMuseumArtifactDeposit>().Select(d => d.transform));
        }

        private IEnumerator CatDrop(string what, string where, Vector3 near, Func<IEnumerable<Transform>> find)
        {
            if (_catStop != null) yield break;
            var reached = new Outcome();
            yield return Travel(near.x, near.z, () => near + new Vector3(0f, 0.5f, 3f), reached);
            yield return Wait(5f);
            var target = find().OrderBy(t => Vector3.Distance(t.position, near)).FirstOrDefault();
            if (!reached.Ok || target == null) { CatSay($"drop: the {where} wasn't reached ({reached.Detail}); not answered"); yield break; }
            if (!CatUnchanged("going to the " + where)) yield break;
            var trigger = target.GetComponentsInChildren<Collider>().FirstOrDefault(c => c.isTrigger);
            var into = trigger != null ? trigger.bounds.center : target.position + Vector3.up;
            var made = CatPick(what);
            using (var log = new LogCapture(true))
            {
                yield return CatSpawn(made, into + Vector3.up);
                if (made.Failed != null) { CatSay($"drop {made.Name}: not spawned: {made.Failed}"); yield break; }
                var body = made.Go != null ? made.Go.GetComponentInChildren<Rigidbody>() : null;
                if (body != null) { body.position = into; body.velocity = Vector3.zero; made.Go.transform.position = into; }
                yield return Wait(6f);
                CatSay($"drop {made.Name} into the {where}: trigger {trigger != null}, still there {made.Go != null}, "
                    + $"{log.Lines.Count(l => l.Contains("Exception"))} lines with an exception");
            }
            CatUnchanged($"dropping {made.Name} into the {where}");
            CatTakeAll();
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ 6. a vehicle

        private IEnumerator CatVehicle()
        {
            if (_catStop != null) yield break;
            var reached = new Outcome();
            yield return Travel(CatPadX, CatPadZ, () => Ground(CatPadX, CatPadZ), reached);
            yield return Wait(3f);
            if (!reached.Ok || !CatUnchanged("going back to the field")) yield break;
            var made = CatPicked(CatSpawns.First(s => s.EndsWith("|Vehicle_Convertable", StringComparison.Ordinal)));
            var from = LocalPc().GetPlayerTransform().position;
            yield return CatSpawn(made, CatGround(from.x, from.z + 6f, from.y) + Vector3.up);
            var vehicle = made.Go == null ? null : made.Go.GetComponent<PlayerVehicle>();
            if (vehicle == null) { CatSay($"vehicle: none: {made.Failed ?? "no PlayerVehicle on it"}"); yield break; }
            made.Go.SendMessage("WakeUp", SendMessageOptions.DontRequireReceiver);   // 0.9.6.5 has no such component
            vehicle.AddNotAllowedOptimizationHandle(vehicle);
            yield return Wait(5f);
            if (made.Go == null) { CatSay("vehicle: gone within 5 s"); yield break; }
            CatSay($"vehicle: {CatBodies(made.Go)}");
            var stand = Stand(made.Go, 0f);
            if (stand != null) yield return Place(stand.Value, Box(made.Go).center);
            var seat = vehicle.GetActionEnterExitInteract();
            if (seat != null) seat.RequestEnter(LocalPc());
            yield return Wait(3f);
            var interactor = LocalPc().GetPlayerControllerInteractor();
            CatSay($"vehicle: entered {interactor.GetEnteredAction() != null}");
            var body = made.Go != null ? made.Go.GetComponentInChildren<Rigidbody>() : null;
            if (body != null)
            {
                // Pushed along, not driven by input: what counts here is that it can move and that nothing is written.
                var start = body.position;
                var forward = made.Go.transform.forward;
                float t0 = Time.realtimeSinceStartup;
                while (made.Go != null && Vector3.Distance(start, body.position) < 10f && Time.realtimeSinceStartup - t0 < 8f)
                {
                    body.velocity = forward * 4f + Vector3.up * body.velocity.y;
                    yield return new WaitForFixedUpdate();
                }
                CatSay(made.Go == null ? "vehicle: gone while moving" : $"vehicle: moved {Vector3.Distance(start, body.position):F1} m; {CatBodies(made.Go)}");
                yield return Shot("cat-vehicle");
            }
            interactor.ForceRequestExit();
            yield return Wait(3f);
            CatSay($"vehicle: left {interactor.GetEnteredAction() == null}");
            CatUnchanged("driving " + made.Name);
            CatTakeAll();
            yield return Wait(2f);
        }

        private static string CatBodies(GameObject go)
        {
            var bodies = go.GetComponentsInChildren<Rigidbody>();
            return $"{bodies.Length} bodies: " + string.Join("; ", bodies.Select(b => $"{b.name} kinematic {b.isKinematic}, constraints {b.constraints}").ToArray());
        }

        // ------------------------------------------------------------------ after a save and reload

        private IEnumerator CatReload()
        {
            var before = _catStop;
            yield return Wait(2f);
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            var back = new Outcome();
            yield return ReloadWorld(back);
            if (!back.Ok) { CatSay("reload: the world didn't come back"); _catStop = before ?? "the values couldn't be compared after a reload"; yield break; }
            yield return Wait(5f);
            _catStop = null;
            bool same = CatUnchanged("a save and reload");
            CatSay($"reload: saved {saved}, values the same {same}: {(same ? CatShow(_catValues) : _catStop)}");
            if (same && !saved) _catStop = "the save didn't answer";
            if (before != null) _catStop = before;
        }
    }
}
