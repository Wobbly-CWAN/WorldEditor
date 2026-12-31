// s:survey: which of the game's objects work when we place them. One row per
// object: it's made as the mod would make it, used, deleted, and judged by fixed numbers. Test code only; a control
// row that isn't WORKS voids the run. Every row writes one "[survey]" line, and all of them go to survey-table.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BuildModeMod;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RundSurveyNumber = 18;

        private const string SvCrate = "a6384f8447cbfc142a51e5f9000410e7", SvGolfBall = "4bef11561118bdc41bf53cb7717f2b71",
            SvBrush1 = "ac3ecdd3314516d4d9b3b1e9acdb06f6", SvTrayLarge = "b9111dd31fc288b46b0f7a6d882dda67", SvDoor = "325f2a80b763d8b4c8e8b91aca1a8b79";

        private enum SvGroup { Control, Scoped, Evidence }

        // Where a row is run: the open ground, the sea shore, the house for sale.
        private enum SvPlace { Ground, Shore, House }

        private sealed class SvRow
        {
            internal string No, Key, Name;
            internal SvGroup Group;
            internal SvPlace Place;
            internal Func<SvRun, IEnumerator> Poke;
            internal bool Icon;
        }

        private sealed class SvRun
        {
            internal SvRow Row;
            internal ModWorldObject Obj;
            internal GameObject Go;
            internal string Way = "raw";
            internal bool Loose, Made, Poked;
            internal string MadeWhy = "not reached";
            internal Vector3 Spot, Stand;
            internal Quaternion Rot = Quaternion.identity;
            internal Bounds Box;
            internal readonly List<ModWorldObject> Props = new List<ModWorldObject>();
            internal readonly List<GameObject> PropGos = new List<GameObject>();
            internal readonly List<Transform> Parts = new List<Transform>();
            internal readonly List<Rigidbody> Bodies = new List<Rigidbody>();
            internal List<string> ScriptsBefore, ScriptsAfter;
            internal bool Marked = true;
            internal readonly List<string> Effect = new List<string>();
            internal int Passed, Failed, Unread;
            internal float Threw;
            internal SvValues Before, After;
            internal HashSet<int> NetBefore, RootsBefore;
            internal readonly List<string> Raw = new List<string>(), Left = new List<string>(), NewRoots = new List<string>(), Notes = new List<string>();
            internal bool RawUnmarked;
            internal int Mark;
            internal List<string> Errors = new List<string>();
            internal bool Dead, Under, Stood = true;
            internal string PlayerAtEnd = "not read", Verdict = "NOT PROVEN";

            // Part of a family's rule: held, not held, or (null) a number it needs couldn't be read.
            internal void Part(string what, bool? ok, string numbers)
            {
                if (ok == null) Unread++; else if (ok.Value) Passed++; else Failed++;
                Effect.Add($"{what} {(ok == null ? "unread" : ok.Value ? "pass" : "FAIL")}: {numbers}");
            }
        }

        private sealed class SvValues
        {
            internal int? Money;
            internal string Job, Stats, Missions;
        }

        // What 0.3.0 ships of the rows below: each is in the menu, is run the product's way and works.
        private static readonly string[] SvShips = { "1a", "1b", "1c", "1d", "1f", "1g", "1h", "2a", "2b", "2c", "2f", "4b", "4c", "4d", "4e", "4f", "4g", "4h", "4i" };

        // With the house lock fix in the mod, rows 3a to 3u ship too.
        private static bool SvLockFixed() =>
            typeof(Overlay).Assembly.GetType("MapOverlay.GameFields").GetMethod("KeepOpen", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) != null;

        private static bool SvShipped(SvRow row) => SvShips.Contains(row.No) || row.Place == SvPlace.House && row.No[0] == '3' && SvLockFixed();

        private static SvRun _svCurrent;
        private LogCapture _svLog;
        private readonly HashSet<string> _svControlErrors = new HashSet<string>();
        private readonly List<SvRun> _svDone = new List<SvRun>();
        private readonly Dictionary<string, Color32[]> _svIcons = new Dictionary<string, Color32[]>();
        private Vector3 _svGround;
        private BuyableHousePropDetect _svHouse;
        private Vector3 _svHouseSpot, _svShoreStand, _svWater;

        // ------------------------------------------------------------------ the table

        private List<SvRow> SvTable()
        {
            var rows = new List<SvRow>();
            void Add(string no, SvGroup group, SvPlace place, string key, string name, Func<SvRun, IEnumerator> poke, bool icon = false) =>
                rows.Add(new SvRow { No = no, Group = group, Place = place, Key = key, Name = name, Poke = poke, Icon = icon });

            // Controls first: what they log is the baseline for the other rows' errors.
            Add("C1", SvGroup.Control, SvPlace.Ground, "c703d4bab776965448e3db3d6b9d9d3b", "Large Bouncy Castle", r => SvBounce(r, "B"));
            Add("C2", SvGroup.Control, SvPlace.Ground, "7bf9a00876d1c364498dd339f4cac142", "Bouncy Jelly", r => SvBounce(r, "B"));
            Add("C3", SvGroup.Control, SvPlace.Ground, "175a3842901226743a0f7762cd9120c4", "Single Bed Red", SvBedControl);
            Add("C4", SvGroup.Control, SvPlace.Ground, "9d84aa6c43c2a9443ad6c9e2bd39906b", "Football", SvHandling);
            Add("C5", SvGroup.Control, SvPlace.Ground, "6349f1b41731bab43a3f0d0491762bc5", "Crazy Golf Hole 1", SvGolfHole);
            Add("C6", SvGroup.Control, SvPlace.Shore, "917df3e3e7661c743af55f2325dfd8d6", "Rubber Duck", SvFloats);

            // 1. The nine loose things.
            Add("1a", SvGroup.Scoped, SvPlace.Ground, "893f5b8191ae64345ac00c51c65f7e76", "Trampoline", SvTrampoline, true);
            Add("1b", SvGroup.Scoped, SvPlace.Ground, "47fecd2f235b49e4a9eafdadb734fb25", "Bouncy Castle", SvTrampoline, true);
            Add("1c", SvGroup.Scoped, SvPlace.Ground, "b502bb782d662ba47a2475cb0e5fa9e0", "Pool Noodle", SvHandlingThenFloats, true);
            Add("1d", SvGroup.Scoped, SvPlace.Ground, "9574327dea164974995d7167fc17fde8", "Floating Bed", SvHandlingThenFloats, true);
            Add("1e", SvGroup.Scoped, SvPlace.Ground, "5b3c762d2feeb344bb015b3102634f3b", "Mop", SvHandling, true);
            Add("1f", SvGroup.Scoped, SvPlace.Ground, "19fd6e6466fe5744a95ba39087483c99", "Sandwich", SvHandling, true);
            Add("1g", SvGroup.Scoped, SvPlace.Ground, "e8d4f0071721d6c4f8a343594bf4966f", "Sandwich 2", SvHandling, true);
            Add("1h", SvGroup.Scoped, SvPlace.Ground, "f4c31d40b130bfa449bda8c5462244f2", "Jelly", SvHandling, true);
            Add("1i", SvGroup.Scoped, SvPlace.Ground, "ff1cc404e2c8cfb4a92cd409f1867b8f", "Portable Hosepipe", SvHosepipe, true);

            // 2. Playground.
            Add("2a", SvGroup.Scoped, SvPlace.Ground, "0ad3e4487faf19549b72a7fcbcfc651f", "Lily Pad", r => SvLily(r, false));
            Add("2b", SvGroup.Scoped, SvPlace.Ground, "a459526ef4d93d141a1b52727aa86362", "Bouncy Lily Pad", r => SvLily(r, true));
            Add("2c", SvGroup.Scoped, SvPlace.Ground, "4c6f0879b4cc4294d8726e1cd5227636", "Conveyor", SvConveyor);
            Add("2d", SvGroup.Scoped, SvPlace.Ground, "8b2cedee09275384ebb0ac0de04f81b1", "Monster Cave Belt", SvConveyor);
            Add("2e", SvGroup.Scoped, SvPlace.Ground, "de60cdba5012aca44b8b14b2b67e29d6", "Cannon", SvCannon);
            Add("2f", SvGroup.Scoped, SvPlace.Ground, "c9a7b058e51c3ad40bc318b5fda7a9dd", "Golf Tee", SvGolfTee);

            // 4. House things.
            Add("4a", SvGroup.Scoped, SvPlace.Ground, "f02aad7905701d4488854f5068f6aab0", "Quiz Stool", r => SvUse(r, "U"));
            Add("4b", SvGroup.Scoped, SvPlace.Ground, "1287f6e9522ffee41b4972bc739619e5", "Talking Sofa", SvSofa);
            Add("4c", SvGroup.Scoped, SvPlace.Ground, "bc366bd5b6f72ce4b89906bb0c1171a6", "Blue Telescope", SvTelescope);
            Add("4d", SvGroup.Scoped, SvPlace.Ground, "d1b6f61d8baa530408c823d211fed5a5", "Green Telescope", SvTelescope);
            Add("4e", SvGroup.Scoped, SvPlace.Ground, "1b7f4660105c62a43ae5d7196104c394", "Red Telescope", SvTelescope);
            Add("4f", SvGroup.Scoped, SvPlace.Ground, "7b3c308f70870f64ab77b94039cf8006", "Yellow Telescope", SvTelescope);
            Add("4g", SvGroup.Scoped, SvPlace.Ground, "6eaf3a4e90908314b81c9f4beaad3664", "Fire Hose", SvFireHose);
            Add("4h", SvGroup.Scoped, SvPlace.Ground, "91d344541760a47498a83b11cbb419a0", "Art Studio Hose", SvFireHose);
            Add("4i", SvGroup.Scoped, SvPlace.Ground, "3c7ce4fa63b32db4c971c4fb4a7a7cd3", "Gong", SvGong);
            Add("4j", SvGroup.Scoped, SvPlace.Ground, "0a2e28de672601f45b9c816779ef3cc9", "Wobbly Mirror", SvMirror);

            // 5. Paint (out of 0.3.0, the rows are kept as evidence).
            Add("5a", SvGroup.Scoped, SvPlace.Ground, SvTrayLarge, "Large Paint Tray", SvTray);
            Add("5c", SvGroup.Scoped, SvPlace.Ground, "8d82bd4988a0a7c46b3637f7af990cb9", "Paint Tube", SvTube);
            Add("5d", SvGroup.Scoped, SvPlace.Ground, SvBrush1, "Paint Brush 1", SvBrush);
            Add("5e", SvGroup.Scoped, SvPlace.Ground, "f01c5d3e15e2ab14c8aa4cccb88d2576", "Paint Brush 2", SvBrush);
            Add("5f", SvGroup.Scoped, SvPlace.Ground, "4f666bf63b9de194b840ff0612047a93", "Paint Brush 3", SvBrush);

            // Evidence.
            Add("E1", SvGroup.Evidence, SvPlace.Ground, "37a4a964a154f2b498304d3b8a8a9e9e", "Whirlpool Float", SvEvidence);
            Add("E2", SvGroup.Evidence, SvPlace.Ground, "57e4bc816ef894e45afc4b5df121c808", "Lab Hologram Machine", SvEvidence);
            Add("E3", SvGroup.Evidence, SvPlace.Ground, "0df7f5d9c6603c746916b8f2aacb050d", "Portable Hose Filler", SvEvidence);

            // 3. The house lock, last: one trip to a house for sale.
            foreach (var (no, key, name) in new[]
            {
                ("3a", "43d3e1d834d795d489416970bcad7944", "Double Bed Blue"), ("3b", "8fe88ae5750c7844fb4785610e1625d4", "Double Bed Yellow"),
                ("3c", "37fd9e9e60b193c4d867d26166cf2e75", "Double Bed Red"), ("3d", "4381f40acd9ff0144888c393bf79e499", "Double Bed Green"),
                ("3e", "3be7c6c7bbc510a49bd03f07b5b5aaf9", "Single Bed Yellow"), ("3f", "175a3842901226743a0f7762cd9120c4", "Single Bed Red"),
                ("3g", "4a06d57fd4869ae48ab21f6d4e435a97", "Single Bed Blue"), ("3h", "cd54d394c223a4c429cf49eabe572634", "Single Bed Green"),
                ("3i", "15163dd0674ff8849b77db6b3d11e2e2", "Cloud Bed"), ("3j", "a9b29a9ea519b4b44ae3b57e101e31ef", "Four Poster Bed"),
                ("3k", "0bc8134ec5bfb9d4c8291f4fd3d87583", "Jelly Man Bed"), ("3l", "70945b696eb0a1848a75fe1904937899", "Beach Hut Bed"),
                ("3m", "9966b85a893793746bc4a1dd823186ce", "Stone Wardrobe"), ("3n", "040a081664133fe43839cdd0e060434e", "Wardrobe 1"),
                ("3o", "d5e907dd31fb2ee48a72634432dfd913", "Wardrobe 2"), ("3p", "646e5d08c8a24f84baee560f0698be74", "Beach Hut Wardrobe"),
                ("3q", "8844717b7139fe54b8946f2225e14855", "Vehicle Telephone"), ("3r", "2b52b025aba923d4681e8b00e0fb6e60", "Jungle Vehicle Telephone"),
                ("3s", "17a9aa8ee2cb33e4abb3fdb2eed8758e", "Toilet"),
            })
                Add(no, SvGroup.Scoped, SvPlace.House, key, name, SvLockRow);
            Add("3t", SvGroup.Scoped, SvPlace.House, "b6ef8ddca8c4a954c83f446900382ec7", "Pet Bed", SvPetBed);
            Add("3u", SvGroup.Scoped, SvPlace.House, "4459566eaae452c4491dbd2c6486407e", "Beach Hut Pet Bed", SvPetBed);
            Add("E4", SvGroup.Evidence, SvPlace.House, SvDoor, "Brown Front Door", SvDoorEvidence);
            return rows;
        }

        // ------------------------------------------------------------------ the section

        private IEnumerator RundSurveySection()
        {
            var at = new Outcome();
            yield return RundOpenGround("survey", at);
            if (!at.Ok) yield break;
            yield return DoorOnFoot();
            _svGround = _field;
            var rows = SvTable();
            Check("survey: 61 rows, 6 of them controls and 4 for evidence", rows.Count == 61 && rows.Count(r => r.Group == SvGroup.Control) == 6
                && rows.Count(r => r.Group == SvGroup.Evidence) == 4, $"{rows.Count} rows");
            var ships = rows.Where(SvShipped).ToList();
            var missing = ships.Where(r => !Catalogue.Offered(r.Key) || Catalogue.Find(r.Key).Looks).Select(r => $"{r.No} {r.Name}").ToArray();
            Check("survey: what ships is in the menu as a working thing", ships.Count == (SvLockFixed() ? 40 : 19) && missing.Length == 0,
                $"{ships.Count} rows, house lock fix {SvLockFixed()}; not so: {string.Join(", ", missing)}");
            _svControlErrors.Clear();
            _svDone.Clear();
            _svIcons.Clear();
            _svHouse = null;
            _svWater = Vector3.zero;
            var harmony = new Harmony("cwan.buildmodeselftest.survey");
            using (_svLog = new LogCapture(true))
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Harmless), "Make"), new HarmonyMethod(typeof(SelfTest), nameof(SvPrepareBefore)),
                    new HarmonyMethod(typeof(SelfTest), nameof(SvPrepareAfter)));
                var place = SvPlace.Ground;
                foreach (var row in rows)
                {
                    if (_catStop != null) break;
                    if (row.Place != place)
                    {
                        var there = new Outcome();
                        yield return Guard($"survey: going to the {row.Place}", SvGo(row.Place, there), 150f);
                        place = row.Place;
                        if (!there.Ok) Check($"survey: the {row.Place} is reached", false, there.Detail ?? "");
                    }
                    var run = new SvRun { Row = row };
                    _svCurrent = run;
                    Info($"[survey] start {row.No} {row.Name}");
                    run.Mark = _svLog.Count;
                    yield return Guard($"survey {row.No} {row.Name}", SvMakeAndPoke(run), 240f);
                    yield return Guard($"survey {row.No} {row.Name}: clearing", SvRemove(run), 60f);
                    _svCurrent = null;
                    SvJudge(run);
                    if (row.Icon) yield return Guard($"survey {row.No} {row.Name}: its picture", SvIcon(row), 45f);
                    // A row may have travelled (the floating ones).
                    if (place == SvPlace.Ground && Flat2(LocalPc().GetPlayerTransform().position, _svGround) > 80f)
                        yield return Guard("survey: back to the open ground", SvGo(SvPlace.Ground, new Outcome()), 150f);
                    CatUnchanged($"survey {row.No} {row.Name}");
                }
            }
            finally
            {
                _svCurrent = null;
                harmony.UnpatchSelf();
                SvWrite(rows.Count);
            }
            var controls = _svDone.Where(r => r.Row.Group == SvGroup.Control).ToList();
            var bad = controls.Where(r => r.Verdict != "WORKS").Select(r => $"{r.Row.No} {r.Row.Name}: {r.Verdict}").ToArray();
            Check("survey: every control row works, else the whole run is void", controls.Count == 6 && bad.Length == 0,
                $"{controls.Count} run; {string.Join(", ", bad)}");
            if (controls.Count != 6 || bad.Length > 0) Info("[survey] VOID: a control row isn't WORKS, no row counts");
            var broken = ships.Where(s => !_svDone.Any(r => r.Row.No == s.No && r.Verdict == "WORKS" && r.Way == "product"))
                .Select(s => $"{s.No} {s.Name}: {_svDone.FirstOrDefault(r => r.Row.No == s.No)?.Verdict ?? "not run"}").ToArray();
            Check("survey: what ships works, made the product's way", broken.Length == 0, $"{ships.Count} rows; not so: {string.Join(", ", broken)}");
            Check("survey: every row was run", _svDone.Count == rows.Count, $"{_svDone.Count} of {rows.Count}");
            _rundDone = true;
        }

        private IEnumerator SvGo(SvPlace place, Outcome result)
        {
            result.Ok = false;
            if (place == SvPlace.Ground)
            {
                var back = new Outcome();
                yield return RundOpenGround("survey", back);
                yield return DoorOnFoot();
                if (back.Ok) _svGround = _field;
                result.Ok = back.Ok;
                yield break;
            }
            if (place == SvPlace.Shore)
            {
                var shore = Shores[0];
                var way = Forward(shore.z);
                var stand = new Vector3(shore.x, 0f, shore.y) + way * 3f;
                var there = new Outcome();
                yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), there);
                if (!there.Ok) { result.Detail = there.Detail; yield break; }
                for (float d = 15f; d <= 200f; d += 5f)
                {
                    var w = new Vector3(shore.x, SeaRules.Sea, shore.y) - way * d;
                    if (!(MapOverlay.Sea.Over(w.x, w.z) && MapOverlay.Sea.Floor(w.x, w.z, out float floor) && floor < SeaRules.Sea - 3f)) continue;
                    _svWater = w;
                    _svShoreStand = OnGround(stand);
                    yield return RunaWait(() => ModWorld.AreaAt(_svWater) != null, 20f, "the square out at sea");
                    yield return Wait(3f);
                    result.Ok = true;
                    yield break;
                }
                result.Detail = "no deep water off the shore";
                yield break;
            }
            yield return SvToHouse(result);
        }

        private IEnumerator SvToHouse(Outcome result)
        {
            Func<BuyableHousePropDetect> find = () => UnityEngine.Object.FindObjectsOfType<BuyableHousePropDetect>()
                .Where(d => d.GetComponent<Collider>() != null && (bool)SvRead(d, "bLocked"))
                .OrderBy(d => Flat2(d.transform.position, _svGround)).FirstOrDefault();
            var detect = find();
            // Where the buttons' probe found one, when none is loaded at the open ground.
            var near = detect != null ? detect.GetComponent<Collider>().bounds.center : new Vector3(-230f, 80f, -98f);
            var there = new Outcome();
            yield return Travel(near.x, near.z, () => Ground(near.x, near.z), there);
            if (!there.Ok) { result.Detail = there.Detail; yield break; }
            yield return Wait(3f);
            detect = find();
            if (detect == null) { result.Detail = "no house for sale is loaded"; yield break; }
            _svHouse = detect;
            var centre = detect.GetComponent<Collider>().bounds.center;
            _svHouseSpot = SvFloorUnder(centre) ?? centre;
            yield return PlaceUp(SvFloorUnder(centre + Vector3.back * 2.5f) ?? _svHouseSpot, _svHouseSpot);
            yield return Wait(3f);
            Info($"[survey] house for sale: '{detect.transform.root.name}' area middle {centre:F1}, floor {_svHouseSpot:F2}, {Flat2(centre, _svGround):F0} m from the open ground");
            result.Ok = true;
        }

        // The first surface below, not counting <paramref name="skip"/>'s own colliders.
        private static Vector3? SvFloorUnder(Vector3 from, Transform skip = null)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, 60f, _mask, QueryTriggerInteraction.Ignore)
                .Where(h => !Ignored(h.collider) && (skip == null || !h.collider.transform.IsChildOf(skip))).OrderBy(h => h.distance).ToList();
            return hits.Count == 0 ? (Vector3?)null : hits[0].point;
        }

        // ------------------------------------------------------------------ one row

        private static void SvPrepareBefore(GameObject go)
        {
            var run = _svCurrent;
            if (run == null || go == null || run.ScriptsBefore != null) return;
            run.ScriptsBefore = SvScripts(go);
            run.Parts.AddRange(go.GetComponentsInChildren<Transform>(true));
        }

        private static void SvPrepareAfter(GameObject go)
        {
            var run = _svCurrent;
            if (run != null && go != null && run.ScriptsAfter == null) run.ScriptsAfter = SvScripts(go);
        }

        private static List<string> SvScripts(GameObject go) => go.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null).Select(c =>
#if IL2CPP
            c.GetIl2CppType().Name
#else
            c.GetType().Name
#endif
            ).ToList();

        private IEnumerator SvMakeAndPoke(SvRun run)
        {
            var row = run.Row;
            var item = Catalogue.Find(row.Key);
            if (item == null || !ModWorldObjects.IsKnown(row.Key)) { run.MadeWhy = item == null ? "not in the catalogue" : "this version has no such thing"; yield break; }
            run.Way = Catalogue.Offered(row.Key) && !item.Looks ? "product" : "raw";
            run.Loose = item.Kind == 'L';
            if (row.Place == SvPlace.House)
            {
                if (_svHouse == null) { run.MadeWhy = "no house for sale"; yield break; }
                run.Spot = _svHouseSpot;
            }
            else if (row.Place == SvPlace.Shore)
            {
                if (_svWater == Vector3.zero) { run.MadeWhy = "no sea"; yield break; }
                run.Spot = _svWater;
            }
            else run.Spot = OnGround(_svGround + new Vector3(0f, 0f, 12f));

            // In the hand first, for its size: the player stands 1.5 m from its edge.
            yield return SvTake(run, row.Key, run.Spot, run.Rot);
            if (run.Obj == null) yield break;
            var box = run.Obj.LocalBox;
            var stand = run.Spot + Vector3.back * (Mathf.Max(box.extents.x, box.extents.z) + 1.5f);
            if (row.Place == SvPlace.Shore) stand = _svShoreStand;
            else if (row.Place == SvPlace.House) stand = SvFloorUnder(new Vector3(stand.x, _svHouse.GetComponent<Collider>().bounds.center.y, stand.z)) ?? run.Spot;
            else stand = OnGround(stand);
            run.Stand = stand;
            yield return PlaceUp(stand, run.Spot);
            yield return Wait(1f);

            run.Before = SvValuesNow();
            run.NetBefore = new HashSet<int>(UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>().Where(b => !SvOfRow(run, b.transform)).Select(b => b.GetInstanceID()));
            run.RootsBefore = new HashSet<int>(SvRoots().Select(g => g.GetInstanceID()));

            var from = LocalPc().GetPlayerTransform().position;
            var pos = run.Spot;
            if (row.Place == SvPlace.Shore) pos.y = SeaRules.Sea;
            else if (run.Loose) pos.y += 0.05f - box.min.y;
            var put = new Outcome();
            yield return SvPut(run, run.Obj, pos, run.Rot, put);
            if (!put.Ok) { run.MadeWhy = "put down: " + put.Detail; yield break; }
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f)
            {
                run.Threw = Mathf.Max(run.Threw, Vector3.Distance(from, LocalPc().GetPlayerTransform().position));
                yield return null;
            }
            if (!run.Obj.IsValid) { run.MadeWhy = "gone after the put-down"; yield break; }
            run.Go = run.Obj.GameObject;
            run.Made = true;
            run.MadeWhy = "yes";
            run.Box = Box(run.Go);
            run.Parts.AddRange(run.Go.GetComponentsInChildren<Transform>(true));
            run.Bodies.AddRange(run.Go.GetComponentsInChildren<Rigidbody>(true));
            run.Marked = run.Go.GetComponentsInChildren<HawkNetworkBehaviour>(true).All(Placed.Is);
            if (row.Place == SvPlace.Shore) yield return Guard($"survey {row.No}: poke", SvLoosen(run), 10f);
            yield return row.Poke(run);
            run.Poked = true;
        }

        private IEnumerator SvTake(SvRun run, string key, Vector3 pos, Quaternion rot)
        {
            bool done = false;
            string result = "no answer";
            ModWorldObject got = null;
            Action<ModRespawnResult, ModWorldObject> made = (r, o) => { done = true; result = r.ToString(); got = r == ModRespawnResult.Done ? o : null; };
            if (run.Way == "product") Overlay.Take(key, pos + Vector3.up, rot, made);
            else if (!run.Loose) ModWorldObjects.SpawnStanding(key, pos, rot, new ModStandingOptions { Works = true, Prepare = Harmless.Make }, made);
            else ModWorldObjects.Spawn(key, pos + Vector3.up, rot, Harmless.Make, made);
            yield return RunaWait(() => done, 25f, "the thing");
            if (got == null || !got.IsValid) { run.MadeWhy = "not made: " + result; yield break; }
            yield return RunaWait(() => got.IsReady || got.IsHeld, 10f, "the thing to be ready");
            run.Obj = got;
        }

        // Build Mode's own put-down for what it offers, else the toolkit's.
        private IEnumerator SvPut(SvRun run, ModWorldObject o, Vector3 pos, Quaternion rot, Outcome result)
        {
            bool answered = false;
            var put = ModRespawnResult.Failed;
            Action<ModRespawnResult> done = r => { put = r; answered = true; };
            if (run.Way == "product") Overlay.Move(o, pos, rot, done, _ => true, Player(0));
            else o.PutDown(pos, rot, done, _ => true);
            yield return RunaWait(() => answered, 20f, "the put-down");
            result.Ok = answered && put == ModRespawnResult.Done;
            result.Detail = answered ? put.ToString() : "no answer";
        }

        private IEnumerator SvLoosen(SvRun run)
        {
            bool ok = run.Way == "product" ? Overlay.Loosen(run.Obj) : run.Obj.Loosen();
            if (!ok) run.Notes.Add("loosen said no");
            yield return new WaitForFixedUpdate();
        }

        // One of the game's loose things for a row to use: a crate, a ball, a brush, a tray (standing).
        private IEnumerator SvProp(SvRun run, string key, Vector3 pos, bool loosen, ModWorldObject[] into)
        {
            into[0] = null;
            var item = Catalogue.Find(key);
            bool done = false;
            string result = "no answer";
            ModWorldObject got = null;
            Action<ModRespawnResult, ModWorldObject> made = (r, o) => { done = true; result = r.ToString(); got = r == ModRespawnResult.Done ? o : null; };
            // The row's own record of the prepare step is for the thing under test only.
            var keep = _svCurrent;
            _svCurrent = null;
            if (item != null && item.Kind == 'S')
                ModWorldObjects.SpawnStanding(key, pos, Quaternion.identity, new ModStandingOptions { Works = true, Prepare = Harmless.Make }, made);
            else ModWorldObjects.Spawn(key, pos, Quaternion.identity, Harmless.Make, made);
            yield return RunaWait(() => done, 25f, "a prop");
            if (got == null || !got.IsValid) { _svCurrent = keep; run.Notes.Add($"prop {item?.Name ?? key} not made: {result}"); yield break; }
            run.Props.Add(got);
            bool answered = false;
            var put = ModRespawnResult.Failed;
            got.PutDown(pos, Quaternion.identity, r => { put = r; answered = true; }, _ => true);
            yield return RunaWait(() => answered, 20f, "the prop's put-down");
            _svCurrent = keep;
            if (put != ModRespawnResult.Done) { run.Notes.Add($"prop {item?.Name ?? key} not put down: {put}"); yield break; }
            run.PropGos.Add(got.GameObject);
            if (loosen) got.Loosen();
            yield return new WaitForFixedUpdate();
            into[0] = got;
        }

        // The product's own delete for what was made its way.
        private static bool SvDelete(SvRun run) => run.Way == "product" ? Overlay.Delete(run.Obj) : run.Obj.Delete();

        private IEnumerator SvRemove(SvRun run)
        {
            foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
            var chr = LocalPc().GetPlayerCharacter();
            var body = chr.GetPlayerBody();
            body.GetLeftHand().ForceUngrab();
            body.GetRightHand().ForceUngrab();
            yield return Wait(0.5f);
            if (run.NetBefore != null) SvRawScan(run);
            if (run.Obj != null && run.Obj.IsValid)
            {
                if (!SvDelete(run)) run.Notes.Add("delete said no");
            }
            foreach (var p in run.Props)
                if (p != null && p.IsValid) p.Delete();
            yield return Wait(1f);
            if (run.Made)
            {
                if (run.Go != null) run.Left.Add("the object " + run.Go.name);
                int bodies = run.Bodies.Count(b => b != null);
                if (bodies > 0) run.Left.Add($"{bodies} bodies");
                var parts = run.Parts.Where(t => t != null).Select(t => t.name).Distinct().Take(8).ToList();
                if (parts.Count > 0) run.Left.Add("parts " + string.Join(",", parts.ToArray()));
            }
            if (run.NetBefore != null)
            {
                foreach (var b in SvNewNet(run)) run.Left.Add("network object " + b.gameObject.name);
                run.NewRoots.AddRange(SvRoots().Where(g => !run.RootsBefore.Contains(g.GetInstanceID())).Select(g => g.name).Distinct().Take(10));
            }
            // Where the player ends: alive, on their feet, not through the world.
            var rag = chr.GetRagdollController();
            var up = new Outcome();
            yield return Until(() => !chr.IsDead() && rag.IsActiveRagdoll(), 10f, up);
            var hips = LocalPc().GetPlayerTransform().position;
            run.Dead = chr.IsDead();
            run.Stood = up.Ok;
            var ground = Ground(hips.x, hips.z);
            run.Under = !Physics.Raycast(hips + Vector3.up * 0.3f, Vector3.down, 3f, _mask, QueryTriggerInteraction.Ignore)
                && ground != null && hips.y < ground.Value.y - 1f;
            float over = SvFloorUnder(hips + Vector3.up * 0.3f) is Vector3 f ? hips.y - f.y - HipsUp : float.NaN;
            run.PlayerAtEnd = $"{(run.Dead ? "dead" : "alive")}, standing {up.Ok} after {up.Seconds:F1} s, {Vector3.Distance(hips, run.Spot):F1} m from the spot, {over:F1} m over ground";
            if (!up.Ok || run.Dead) rag.Wakeup(true);
            if (run.Before != null) run.After = SvValuesNow();
        }

        private IEnumerable<HawkNetworkBehaviour> SvNewNet(SvRun run) =>
            UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>().Where(b => !run.NetBefore.Contains(b.GetInstanceID())
                && Vector3.Distance(b.transform.position, run.Spot) <= 15f && !SvOfRow(run, b.transform)
                && b.GetComponentInParent<PlayerCharacter>() == null && b.GetComponentInParent<PlayerController>() == null);

        // The thing under test or one of the test's own props.
        private static bool SvOfRow(SvRun run, Transform t) =>
            run.Go != null && t.IsChildOf(run.Go.transform) || run.Obj != null && run.Obj.IsValid && t.IsChildOf(run.Obj.GameObject.transform)
            || run.PropGos.Any(p => p != null && t.IsChildOf(p.transform));

        private void SvRawScan(SvRun run)
        {
            foreach (var b in SvNewNet(run))
            {
                bool marked = Placed.Is(b);
                if (!marked) run.RawUnmarked = true;
                run.Raw.Add($"{b.gameObject.name}{(marked ? " (marked)" : " (NO MARK)")}");
            }
        }

        private static IEnumerable<GameObject> SvRoots()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    yield return root;
        }

        private SvValues SvValuesNow()
        {
            var v = new SvValues { Money = Player(0).Money };
            var job = LocalPc().GetPlayerControllerEmployment()?.GetActiveJob();
            v.Job = job == null ? "none" : job.name;
            var misc = LocalPc().GetPlayerPersistentData().MiscData;
            v.Stats = $"{misc.GetWobblyStat(WobblyPlayerStat.SnowmanDestroyed)},{misc.GetWobblyStat(WobblyPlayerStat.ToxicWasteBarrelsFed)},{misc.GetWobblyStat(WobblyPlayerStat.CandyCanes)}";
            var missions = UnityEngine.Object.FindObjectOfType<WorldMissionManager>();
            v.Missions = missions == null ? "?" : CatCount(missions.GetCompletedMissions());
            return v;
        }

        // ------------------------------------------------------------------ the verdict (2.3), in its order

        private void SvJudge(SvRun run)
        {
            var row = run.Row;
            var logged = _svLog.Since(run.Mark).Where(l => l.StartsWith("[Error", StringComparison.Ordinal) || l.StartsWith("[Fatal", StringComparison.Ordinal)
                || l.Contains("Exception")).ToList();
            // Unity's line while the toolkit strips a held copy in passes: expected, and things already shipped log it too.
            run.Errors = logged.Where(l => !Regex.IsMatch(l, "Can't remove .+ because .+ depends on it")).ToList();
            if (logged.Count > run.Errors.Count) run.Notes.Add($"{logged.Count - run.Errors.Count} \"Can't remove\" lines left out");
            var normal = run.Errors.Select(l => Regex.Replace(l, "[0-9]+", "#")).ToList();
            // A control's own lines are the baseline: a control isn't thrown by what it logged.
            if (row.Group == SvGroup.Control) foreach (var l in normal) _svControlErrors.Add(l);
            var own = run.Errors.Where((l, i) => !_svControlErrors.Contains(normal[i])).ToList();
            var a = run.After;
            var b = run.Before;
            bool changed = a != null && b != null && (a.Money != b.Money || a.Job != b.Job || a.Stats != b.Stats || a.Missions != b.Missions);
            if (!run.Made || own.Count > 0) run.Verdict = "THREW";
            else if (changed || !run.Marked || run.RawUnmarked) run.Verdict = "UNSAFE";
            else if (run.Left.Count > 0) run.Verdict = "LEFTOVER";
            else if (run.Threw > 2f || run.Dead || run.Under || !run.Stood) run.Verdict = "PUSHED";
            else if (!run.Poked || run.Unread > 0 || a == null || b.Money == null || a.Money == null || run.Passed + run.Failed == 0) run.Verdict = "NOT PROVEN";
            else if (run.Failed > 0) run.Verdict = run.Passed == 0 ? "DEAD" : "PARTLY";
            else run.Verdict = "WORKS";
            _svDone.Add(run);

            string V(SvValues v, Func<SvValues, object> of) => v == null ? "?" : of(v)?.ToString() ?? "?";
            var alive = run.ScriptsAfter ?? (run.ScriptsBefore ?? new List<string>());
            var taken = (run.ScriptsBefore ?? new List<string>()).GroupBy(n => n).Where(g => g.Count() > alive.Count(n => n == g.Key)).Select(g => g.Key).ToArray();
            var size = run.Box.size;
            var line = new StringBuilder()
                .Append($"[survey] end {row.No} '{row.Name}' {row.Key.Substring(0, 8)} VERDICT={run.Verdict} | made={run.MadeWhy} | way={run.Way}")
                .Append($" | scripts=alive[{string.Join(",", alive.Distinct().ToArray())}] prefab={(run.ScriptsBefore == null ? "?" : run.ScriptsBefore.Count.ToString())} taken[{string.Join(",", taken)}]")
                .Append($" | marked={(run.Marked ? "yes" : "NO")} | effect={(run.Effect.Count == 0 ? "none" : string.Join("; ", run.Effect.ToArray()))}")
                .Append($" | money={V(b, v => v.Money)}/{V(a, v => v.Money)} job={V(b, v => v.Job)}/{V(a, v => v.Job)} stats={V(b, v => v.Stats)}/{V(a, v => v.Stats)} missions={V(b, v => v.Missions)}/{V(a, v => v.Missions)}")
                .Append($" | raw=[{string.Join(", ", run.Raw.Take(10).ToArray())}] | errors={own.Count} ({run.Errors.Count} with the controls' lines){(own.Count == 0 ? "" : " first: " + SvShort(own[0], 200))}")
                .Append($" | left={(run.Left.Count == 0 ? "nothing" : string.Join(", ", run.Left.Take(8).ToArray()))} newroots=[{string.Join(",", run.NewRoots.ToArray())}]")
                .Append($" | player={run.PlayerAtEnd} | threw={run.Threw:F2} | box={size.x:F2}x{size.y:F2}x{size.z:F2}");
            if (run.Notes.Count > 0) line.Append($" | notes={string.Join("; ", run.Notes.ToArray())}");
            Info(line.ToString().Replace('\n', ' '));
        }

        private static string SvShort(string s, int n) => (s.Length > n ? s.Substring(0, n) : s).Replace('\n', ' ').Replace('|', '/');

        private void SvWrite(int rows)
        {
            var text = new StringBuilder("# s:survey\n\n");
            var bad = _svDone.Where(r => r.Row.Group == SvGroup.Control && r.Verdict != "WORKS").Select(r => r.Row.No).ToArray();
            bool all = _svDone.Count(r => r.Row.Group == SvGroup.Control) == 6;
            text.Append(bad.Length == 0 && all ? "Controls: all WORKS.\n" : $"**VOID**: controls not WORKS or not run ({string.Join(", ", bad)}). No row counts.\n");
            text.Append($"\n{_svDone.Count} of {rows} rows run. The full line of each is in LogOutput.log: search `[survey] end <row>`.\n\n");
            text.Append("| row | object | group | way | verdict | effect | threw m | box m | money, job, stats | raw | errors | left |\n|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (var r in _svDone)
            {
                bool same = r.Before != null && r.After != null && r.Before.Money == r.After.Money && r.Before.Job == r.After.Job && r.Before.Stats == r.After.Stats;
                var s = r.Box.size;
                text.Append($"| {r.Row.No} | {r.Row.Name} | {r.Row.Group} | {r.Way} | {r.Verdict} | {SvShort(string.Join("; ", r.Effect.ToArray()), 300)} | {r.Threw:F2} "
                    + $"| {s.x:F1}x{s.y:F1}x{s.z:F1} | {(same ? "same" : "DIFFER or unread")} | {SvShort(string.Join(", ", r.Raw.ToArray()), 120)} | {r.Errors.Count} | {SvShort(string.Join(", ", r.Left.ToArray()), 120)} |\n");
            }
            try
            {
                Directory.CreateDirectory(CatDir);
                File.WriteAllText(Path.Combine(CatDir, "survey-table.md"), text.ToString());
                if (_svIcons.Count > 0)
                {
                    CatSheet(_svIcons.Values.ToArray(), "survey-icons.png", 3, 128);
                    File.WriteAllLines(Path.Combine(CatDir, "survey-icons.txt"), _svIcons.Keys.Select((k, i) => $"{i} {k}").ToArray());
                }
            }
            catch (Exception e) { Check("survey: the table is written", false, e.Message); }
        }

        private IEnumerator SvIcon(SvRow row)
        {
            var item = Catalogue.Find(row.Key);
            if (item == null) yield break;
            bool pace = Icons.NoPace;
            Icons.NoPace = true;
            float t0 = Time.realtimeSinceStartup;
            byte[] pixels = null;
            while (pixels == null && Time.realtimeSinceStartup - t0 < 30f)
            {
                Icons.For(item, 0, BuildMenu.TabIcon);
                yield return Wait(0.5f);
                pixels = Icons.LastPixels(row.Key);
            }
            Icons.Closed(0);
            Icons.NoPace = pace;
            _svIcons[row.Name] = RunaColours(pixels);
            Info($"[survey] {row.No} {row.Name}: picture {(pixels == null ? "none after 30 s" : "made")}");
        }

        // ------------------------------------------------------------------ reading the game

        // A field, or the property Game Pass has in its place.
        private static object SvRead(object of, string name)
        {
            var m = GameFields.Member(of.GetType(), name) ?? throw new MissingMemberException(of.GetType().Name, name);
            return m is PropertyInfo p ? p.GetValue(of) : ((FieldInfo)m).GetValue(of);
        }

        private static void SvSet(object of, string name, object value)
        {
            var m = GameFields.Member(of.GetType(), name) ?? throw new MissingMemberException(of.GetType().Name, name);
            if (m is PropertyInfo p) p.SetValue(of, value); else ((FieldInfo)m).SetValue(of, value);
        }

        private static List<T> SvAll<T>(GameObject go) where T : class =>
            go == null ? new List<T>() : ModInterop.Components(go, GameType(typeof(T).Name), true).Select(ModInterop.As<T>).Where(c => c != null).ToList();

        private static T SvOne<T>(GameObject go) where T : class => SvAll<T>(go).FirstOrDefault();

        private static string SvColour(object holder) => SvRead(holder, "currentColor") is UnityEngine.Object o && o != null ? o.name : "none";

        private PlayerCharacter SvChr() => LocalPc().GetPlayerCharacter();

        private void SvSetPlayer(Vector3 at) => SvChr().SetPlayerPositionAndRotation(at, Quaternion.identity, true);

        // ------------------------------------------------------------------ the families (2.4)

        // H: held and carried, put down fixed, picked up again, put down and let go.
        private IEnumerator SvHandling(SvRun run)
        {
            var o = run.Obj;
            Func<Transform> root = () => o.GameObject.transform;
            Func<List<Vector3>> offsets = () => o.GameObject.GetComponentsInChildren<Rigidbody>(true)
                .Select(b => Quaternion.Inverse(root().rotation) * (b.transform.position - root().position)).ToList();
            var first = offsets();
            var side = run.Box.size;
            float allow = Mathf.Min(0.5f * Mathf.Max(side.x, side.y, side.z), 1f);
            float worst = 0f;
            bool nan = false, counts = true;
            void Read()
            {
                var now = offsets();
                if (now.Count != first.Count) { counts = false; return; }
                for (int i = 0; i < now.Count; i++) worst = Mathf.Max(worst, Vector3.Distance(now[i], first[i]));
                nan |= o.GameObject.GetComponentsInChildren<Rigidbody>(true).Any(b => float.IsNaN(b.position.x) || float.IsNaN(b.position.y) || float.IsNaN(b.position.z));
            }
            Func<float> speed = () => o.GameObject.GetComponentsInChildren<Rigidbody>(true).Where(b => !b.isKinematic).Select(b => b.velocity.magnitude).DefaultIfEmpty(0f).Max();

            // (1) held, 6 m at 2 m/s, then a quarter turn.
            if (!o.Hold()) { run.Part("H", false, "it can't be held"); yield break; }
            var start = root().position;
            var up = Vector3.up * 0.5f;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f) { o.MoveHeld(start + up + Vector3.right * 2f * (Time.realtimeSinceStartup - t0), run.Rot); yield return null; }
            var turned = Quaternion.Euler(0f, 90f, 0f) * run.Rot;
            var there = start + Vector3.right * 6f;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1f) { o.MoveHeld(there + up, Quaternion.Slerp(run.Rot, turned, Time.realtimeSinceStartup - t0)); yield return null; }
            Read();

            // (2) put down, fixed.
            var spot2 = OnGround(there);
            spot2.y = there.y;
            var put = new Outcome();
            yield return SvPut(run, o, spot2, turned, put);
            if (!put.Ok) { run.Part("H", false, "first put-down: " + put.Detail); yield break; }
            yield return Wait(3f);
            Read();
            float off2 = Vector3.Distance(root().position, spot2), speed2 = speed();

            // (3) picked up, 4 m, put down and loosened.
            if (!o.Hold()) { run.Part("H", false, "it can't be picked up again"); yield break; }
            var from = root().position;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f) { o.MoveHeld(from + up + Vector3.left * 2f * (Time.realtimeSinceStartup - t0), turned); yield return null; }
            var spot3 = OnGround(spot2 + Vector3.left * 4f);
            spot3.y = spot2.y;
            yield return SvPut(run, o, spot3, turned, put);
            if (!put.Ok) { run.Part("H", false, "second put-down: " + put.Detail); yield break; }
            yield return SvLoosen(run);
            yield return Wait(3f);
            Read();
            float off3 = Vector3.Distance(root().position, spot3), speed3 = speed();
            var ground = SvFloorUnder(root().position + Vector3.up * 1f, root());
            float under = ground == null ? float.NaN : ground.Value.y - root().position.y;
            string numbers = $"bodies {first.Count}, offsets off by {worst:F2} m of {allow:F2}, fixed {off2:F3} m from its spot at {speed2:F2} m/s, loose {off3:F2} m from its spot at {speed3:F2} m/s, "
                + $"{under:F2} m under the ground{(nan ? ", NaN" : "")}";
            if (!counts || ground == null) run.Part("H", null, numbers + (counts ? ", no ground" : ", the body count changed"));
            else run.Part("H", !nan && off2 <= 0.05f && speed2 < 0.5f && speed3 < 0.5f && worst <= allow && off3 <= 1.5f && under <= 0.2f, numbers);
        }

        // B: set 2.0 m above the middle of its top and let fall.
        private IEnumerator SvBounce(SvRun run, string label)
        {
            var box = Box(run.Obj.GameObject);
            var top = new Vector3(box.center.x, box.max.y, box.center.z);
            SvChr().GetRagdollController().Wakeup(true);
            SvSetPlayer(top + Vector3.up * 2f);
            yield return null;
            float t0 = Time.realtimeSinceStartup, first = LocalPc().GetPlayerTransform().position.y, low = first, lowAt = t0, high = float.MinValue, touchAt = -1f;
            while (Time.realtimeSinceStartup - t0 < 8f)
            {
                yield return null;
                float y = LocalPc().GetPlayerTransform().position.y, now = Time.realtimeSinceStartup;
                if (touchAt < 0f)
                {
                    if (y < low - 0.02f) { low = y; lowAt = now; }
                    // Touched: it rises again, or stopped falling, after a real fall.
                    else if (first - low > 0.5f && (y > low + 0.05f || now - lowAt > 0.3f)) touchAt = lowAt;
                }
                else
                {
                    high = Mathf.Max(high, y);
                    if (now - touchAt > 3f) break;
                }
            }
            if (touchAt < 0f) run.Part(label, null, $"no touch seen: fell {first - low:F2} m from {first:F2}");
            else run.Part(label, high - low >= 1.5f, $"rose {high - low:F2} m above the touch at {low:F2} (at least 1.5), top {top.y:F2}");
            SvChr().GetRagdollController().Wakeup(true);
            yield return PlaceUp(run.Stand, run.Spot);
        }

        // Waits on the game's own clock, which runs slow when frames are long. game is in its seconds; real is the way out.
        private static IEnumerator SvUntilGame(Func<bool> cond, float game, float real, Outcome result)
        {
            float t0 = Time.time, r0 = Time.realtimeSinceStartup;
            bool ok;
            while (!(ok = cond()) && Time.time - t0 < game && Time.realtimeSinceStartup - r0 < real) yield return null;
            result.Ok = ok;
            result.Seconds = Time.time - t0;
            result.Detail = $"{Time.time - t0:F1} s of the game's clock, {Time.realtimeSinceStartup - r0:F1} s real";
        }

        // U: into its seat and out again.
        private IEnumerator SvUse(SvRun run, string label, Action<SvRun, Outcome> seated = null)
        {
            var seat = SvOne<ActionEnterExitInteract>(run.Obj.GameObject);
            if (seat == null) { run.Part(label, false, "it has no seat"); yield break; }
            var pc = LocalPc();
            var p = Player(0);
            // A bed is locked while the days go fast, which is until night.
            bool bed = SvOne<BedActionEnterExitInteract>(run.Obj.GameObject) != null;
            var sky = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
            if (bed)
            {
                yield return SetHour(270f);
                yield return Wait(3f);
            }
            // The game's own state: offered to the player as a key press would be, in use, free again, put out at the exit point.
            var hand = pc.GetPlayerControllerInteractor();
            bool offered = seat.IsAvaliableToEnter(pc) && !seat.IsLocked(pc);
            Func<bool> holds = () => seat.GetSeats().Any(s => s != null && s.GetOccupier() == pc);
            Func<bool> uses = () => p.IsSeated == true && holds() && ModInterop.As<ActionEnterExitInteract>(hand.GetEnteredAction()) == seat;
            // Where the game puts the player: read the first moment he's free. He keeps his speed out of the seat, so a
            // reading later (the game itself wakes and lets out a sleeper) measures where he has moved on to.
            Vector3? putOut = null;
            Func<bool> free = () =>
            {
                bool is_ = p.IsSeated != true && !holds() && !hand.HasEnteredAction();
                if (is_ && putOut == null) putOut = pc.GetPlayerTransform().position;
                return is_;
            };
            seat.RequestEnter(pc);
            var got = new Outcome();
            yield return Until(uses, 2f, got);
            float inAfter = got.Seconds;
            if (got.Ok) yield return Wait(1f);
            bool kept = got.Ok && uses();
            var exits = seat.GetSeats().Where(s => s != null).Select(s => s.GetSeatExitTransform().position).ToList();
            // At night the game puts everybody in bed to sleep and refuses to let them out until it has woken them.
            var slept = new Outcome();
            bool sleeping = bed && SvChr().IsSleeping();
            if (sleeping) yield return SvUntilGame(() => { if (got.Ok) free(); return !SvChr().IsSleeping(); }, 15f, 120f, slept);
            if (sleeping) { yield return Until(free, 0.5f, new Outcome()); run.Notes.Add($"{label}: FELL ASLEEP, slept, the game woke the player {slept.Ok} after {slept.Detail} more"); }
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            var left = new Outcome();
            yield return Until(free, 2f, left);
            // He can fall asleep just after the look above, and the game then refuses the exit: look again, and wait that
            // out as above. The same limits.
            if (!left.Ok && bed && !sleeping && SvChr().IsSleeping())
            {
                yield return SvUntilGame(() => !SvChr().IsSleeping(), 15f, 120f, slept);
                pc.GetPlayerControllerInteractor().ForceRequestExit();
                yield return Until(free, 2f, left);
                run.Notes.Add($"{label}: fell asleep as he was asked out, the game woke the player {slept.Ok} after {slept.Detail}; ASKED OUT A SECOND TIME, out {left.Ok}");
            }
            yield return Wait(0.5f);
            float away = Vector3.Distance(pc.GetPlayerTransform().position, seat.transform.position);
            float beside = Mathf.Sqrt(Box(run.Obj.GameObject).SqrDistance(pc.GetPlayerTransform().position));
            var later = pc.GetPlayerTransform().position;
            var hips = putOut ?? later;
            var exit = exits.OrderBy(e => Flat2(e, hips)).Cast<Vector3?>().FirstOrDefault();
            float level = exit == null ? float.NaN : Flat2(exit.Value, hips), high = exit == null ? float.NaN : hips.y - HipsUp - exit.Value.y;
            bool placed = level <= 1f && high <= 1f && high >= -1.5f;   // false for NaN
            if (bed)
            {
                yield return SetHour(90f);
                if (DayNightCycle.InstanceExists) DayNightCycle.Instance.SetSpeed(sky);
            }
            run.Part(label, offered && kept && left.Ok && placed, $"offered {offered}, kept {kept}, {level:F2} m level and {high:F2} m up from its exit point ({(exit == null ? float.NaN : Flat2(exit.Value, later)):F2} m level later), seated {got.Ok} after {inAfter:F1} s, out {left.Ok} after {left.Seconds:F1} s, {away:F2} m from the seat, {beside:F2} m from the thing's box{(bed ? ", at night" : "")}");
        }

        private IEnumerator SvBedControl(SvRun run)
        {
            var near = UnityEngine.Object.FindObjectsOfType<BuyableHousePropDetect>().Select(d => Vector3.Distance(d.transform.position, run.Spot)).DefaultIfEmpty(float.MaxValue).Min();
            run.Notes.Add($"nearest house area {(near == float.MaxValue ? "none loaded" : near.ToString("F0") + " m")}");
            if (near < 60f) { run.Part("U", null, $"a house's area is {near:F0} m away, under 60"); yield break; }
            yield return SvUse(run, "U");
        }

        private IEnumerator SvGolfHole(SvRun run)
        {
            var ball = new ModWorldObject[1];
            yield return SvProp(run, SvGolfBall, run.Box.center + Vector3.up * 1f, true, ball);
            yield return Wait(4f);
            var raw = SvNewNet(run).Select(b => b.gameObject.name).ToList();
            if (ball[0] == null) run.Part("golf", null, "no ball");
            else run.Part("golf", raw.Count == 0, $"made, a ball dropped in, {raw.Count} raw objects {string.Join(",", raw.Take(5).ToArray())}");
        }

        // F: loose on the sea; after 5 s it's there, at the water's height.
        private IEnumerator SvFloatsNow(SvRun run, ModWorldObject o)
        {
            yield return Wait(5f);
            if (o == null || !o.IsValid) { run.Part("F", false, "gone after 5 s"); yield break; }
            float off = o.GameObject.transform.position.y - SeaRules.Sea;
            run.Part("F", Mathf.Abs(off) <= 0.5f, $"root {off:F2} m from the water's height {SeaRules.Sea}");
        }

        private IEnumerator SvFloats(SvRun run) => SvFloatsNow(run, run.Obj);

        // Handling on the open ground, then the same thing picked up, taken to the sea and let go there.
        private IEnumerator SvHandlingThenFloats(SvRun run)
        {
            yield return SvHandling(run);
            SvRawScan(run);
            // The one on the open ground can't be picked up from the sea: it goes now, and a new one is made there.
            if (run.Obj == null || !run.Obj.IsValid || !SvDelete(run)) { run.Part("F", null, "the first one isn't deleted"); yield break; }
            yield return Wait(1f);
            run.Obj = null;
            run.Go = null;
            var there = new Outcome();
            yield return SvGo(SvPlace.Shore, there);
            if (!there.Ok) { run.Part("F", null, "no sea: " + there.Detail); yield break; }
            yield return SvTake(run, run.Row.Key, _svWater, run.Rot);
            if (run.Obj == null) { run.Part("F", null, "no new one at the sea: " + run.MadeWhy); yield break; }
            var put = new Outcome();
            yield return SvPut(run, run.Obj, _svWater, run.Rot, put);
            if (!put.Ok) { run.Part("F", null, "put down on the sea: " + put.Detail); yield break; }
            run.Go = run.Obj.GameObject;
            run.Parts.AddRange(run.Go.GetComponentsInChildren<Transform>(true));
            run.Bodies.AddRange(run.Go.GetComponentsInChildren<Rigidbody>(true));
            run.Marked &= run.Go.GetComponentsInChildren<HawkNetworkBehaviour>(true).All(Placed.Is);
            yield return SvLoosen(run);
            // What the sea's own square has isn't the row's.
            run.NetBefore.UnionWith(SvNewNet(run).Select(b => b.GetInstanceID()));
            run.Spot = _svWater;
            run.Stand = _svShoreStand;
            run.NetBefore.UnionWith(UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>().Where(b => !SvOfRow(run, b.transform)).Select(b => b.GetInstanceID()));
            run.RootsBefore.UnionWith(SvRoots().Select(g => g.GetInstanceID()));
            yield return SvFloatsNow(run, run.Obj);
        }

        private IEnumerator SvTrampoline(SvRun run)
        {
            yield return SvHandling(run);
            // Back where it was made, fixed, for the bounces.
            if (!run.Obj.Hold()) { run.Part("B fixed", null, "it can't be picked up"); yield break; }
            var put = new Outcome();
            var pos = run.Spot;
            pos.y += 0.05f - run.Obj.LocalBox.min.y;
            yield return SvPut(run, run.Obj, pos, run.Rot, put);
            if (!put.Ok) { run.Part("B fixed", null, "put down: " + put.Detail); yield break; }
            yield return Wait(1f);
            yield return SvBounce(run, "B fixed");
            yield return SvLoosen(run);
            yield return Wait(2f);
            yield return SvBounce(run, "B loose");
        }

        private IEnumerator SvHosepipe(SvRun run)
        {
            yield return SvHandling(run);
            var go = run.Obj.GameObject;
            var pipe = SvOne<PortableHosePipe>(go);
            var hose = SvOne<FireTruckHose>(go);
            if (pipe == null || hose == null) { run.Part("water", null, $"pipe {pipe != null}, hose {hose != null}"); yield break; }
            yield return PlaceUp(OnGround(go.transform.position + Vector3.back * 1.5f), go.transform.position);
            var use = SvOne<ActionInteractBasic>(go);
            Info($"[survey] {run.Row.No}: use allowed {(use == null ? "no interact" : use.IsAvaliableToEnter(LocalPc()).ToString())}, fuel {SvRead(pipe, "fuelLeft")}");
            pipe.Interact();
            // The hose is switched off until the pipe is deployed: no hand can be put on it before.
            var outNow = new Outcome();
            yield return Until(() => hose.gameObject.activeInHierarchy, 8f, outNow);
            if (!outNow.Ok) { run.Part("water", false, "the hose never came out"); yield break; }
            var on = new Outcome();
            yield return Until(() => (bool)SvRead(hose, "bWaterOn"), 2f, on);
            string how = "by its use alone";
            if (!on.Ok)
            {
                how = "after its use and a hand on the hose";
                yield return PlaceUp(OnGround(hose.transform.position + Vector3.back * 0.8f), hose.transform.position);
                ForceGrab(SvChr().GetPlayerBody().GetRightHand(), hose.gameObject);
                yield return Until(() => (bool)SvRead(hose, "bWaterOn"), 2f, on);
                SvChr().GetPlayerBody().GetRightHand().ForceUngrab();
            }
            run.Part("water", on.Ok, $"water on {on.Ok} {how}, fuel {SvRead(pipe, "fuelLeft")}");
        }

        private IEnumerator SvLily(SvRun run, bool bouncy)
        {
            var pad = SvOne<SewerLillyPad>(run.Obj.GameObject);
            var body = pad == null ? null : SvRead(pad, "rigidbody") as Rigidbody;
            var root = body != null ? body.transform : run.Obj.GameObject.transform;
            var placed = root.position;
            var box = Box(run.Obj.GameObject);
            SvSetPlayer(new Vector3(box.center.x, box.max.y + 0.3f, box.center.z));
            float low = placed.y, t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f) { low = Mathf.Min(low, root.position.y); yield return null; }
            yield return PlaceUp(OnGround(run.Spot + Vector3.back * 10f), run.Spot);
            yield return Wait(10f);
            float back = Vector3.Distance(root.position, placed);
            run.Part("sinks", placed.y - low >= 0.3f && back <= 0.02f, $"sank {placed.y - low:F2} m in 3 s (at least 0.3), {back:F3} m from its place 10 s after (at most 0.02), script {pad != null}");
            if (!bouncy) yield break;
            run.Stand = OnGround(run.Spot + Vector3.back * (box.extents.z + 1.5f));
            yield return SvBounce(run, "B");
        }

        private IEnumerator SvConveyor(SvRun run)
        {
            var belt = SvOne<ConveyorBeltPlatform>(run.Obj.GameObject);
            var moved = new Outcome();
            float best = 0f;
            var crate = new ModWorldObject[1];
            IEnumerator Ride()
            {
                // On the belt itself: the whole thing's box can stand many metres above it.
                var tops = belt == null ? new Collider[0] : ((Component)belt).GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
                var box = tops.Length == 0 ? Box(run.Obj.GameObject) : tops[0].bounds;
                for (int i = 1; i < tops.Length; i++) box.Encapsulate(tops[i].bounds);
                // A sloped belt's top is far above its middle, and a crate that falls that far breaks: the surface under the middle.
                float top = box.max.y;
                var down = new Ray(new Vector3(box.center.x, box.max.y + 1f, box.center.z), Vector3.down);
                var hits = tops.Select(c => c.Raycast(down, out var hit, box.size.y + 2f) ? hit.point.y : float.MinValue).Where(y => y > float.MinValue).ToArray();
                if (hits.Length > 0) top = hits.Max();
                Info($"[survey] {run.Row.No}: {tops.Length} belt colliders, box top {box.max.y:F2}, surface under the middle {(hits.Length > 0 ? top.ToString("F2") : "not found")}");
                yield return SvProp(run, SvCrate, new Vector3(box.center.x, top + 0.3f, box.center.z), true, crate);
                if (crate[0] == null) yield break;
                // A crate that breaks leaves the game's own unmarked bits, which would be read as the belt's.
                foreach (var d in SvAll<DestructableDynamicObject>(crate[0].GameObject)) SvSet(d, "breakForce", float.MaxValue);
                var from = crate[0].GameObject.transform.position;
                yield return Wait(3f);
                if (!crate[0].IsValid) { run.Notes.Add("the crate is gone"); yield break; }
                best = Mathf.Max(best, Flat2(from, crate[0].GameObject.transform.position));
                moved.Ok = true;
                crate[0].Delete();
                yield return Wait(0.5f);
            }
            yield return Ride();
            string on = belt == null ? "no belt script" : belt.IsOn().ToString();
            var buttons = SvAll<TouchInteractButton>(run.Obj.GameObject);
            if (belt != null && !belt.IsOn() && buttons.Count > 0)
            {
                foreach (var b in buttons) b.ButtonPressed();
                yield return Wait(1f);
                yield return Ride();
            }
            if (!moved.Ok) run.Part("belt", null, "no crate on it");
            else run.Part("belt", best > 2f, $"crate moved {best:F2} m in 3 s (more than 2), belt on {on}, {buttons.Count} buttons");
        }

        private IEnumerator SvCannon(SvRun run)
        {
            var cannon = SvOne<Cannon>(run.Obj.GameObject);
            var capsule = cannon == null ? null : SvRead(cannon, "fireCapsule") as Component;
            var area = capsule == null ? null : capsule.GetComponent<Collider>();
            if (area == null) { run.Part("fires", null, $"script {cannon != null}, fire capsule {capsule != null}"); yield break; }
            float fuse = Convert.ToSingle(SvRead(cannon, "fuseCountdown"), CultureInfo.InvariantCulture), far = 0f;
            var at = run.Obj.GameObject.transform.position;
            SvSetPlayer(area.bounds.center - Vector3.up * HipsUp);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < fuse + 6f)
            {
                far = Mathf.Max(far, Vector3.Distance(LocalPc().GetPlayerTransform().position, at));
                yield return null;
            }
            yield return Wait(10f);
            var rag = SvChr().GetRagdollController();
            bool standing = !SvChr().IsDead() && rag.IsActiveRagdoll();
            run.Part("fires", far > 10f && standing, $"fuse {fuse:F1} s, the player got {far:F1} m from it (more than 10), standing 10 s later {standing}");
        }

        private IEnumerator SvGolfTee(SvRun run)
        {
            var tee = SvOne<CrazyGolfTee>(run.Obj.GameObject);
            var place = tee == null ? null : SvRead(tee, "placementTransform") as Transform;
            if (place == null) { run.Part("tee", null, $"script {tee != null}"); yield break; }
            var ball = new ModWorldObject[1];
            yield return SvProp(run, SvGolfBall, place.position + Vector3.up * 0.3f, true, ball);
            if (ball[0] == null) { run.Part("tee", null, "no ball"); yield break; }
            var touched = new Outcome();
            yield return Until(() => SvRead(tee, "activeBall") is UnityEngine.Object o && o != null, 3f, touched);
            yield return Wait(0.5f);
            var go = ball[0].GameObject;
            float off = Flat2(go.transform.position, place.position);
            var body = go.GetComponentInChildren<Rigidbody>();
            var let = new Outcome();
            yield return SvUntilGame(() => body != null && !body.isKinematic, 3f, 30f, let);
            bool loose = let.Ok;
            run.Part("tee", touched.Ok && off <= 0.1f && loose, $"touched {touched.Ok}, {off:F3} m from the tee's place 0.5 s after (at most 0.1), let go {loose} after {let.Detail}");
        }

        private IEnumerator SvSofa(SvRun run)
        {
            var sofa = SvOne<DreamSofa>(run.Obj.GameObject);
            var animator = sofa == null ? null : SvRead(sofa, "sofaAnimator") as Animator;
            if (animator == null) { run.Part("talks", null, $"script {sofa != null}, no animator"); yield break; }
            var t = run.Obj.GameObject.transform;
            var front = OnGround(t.position + t.forward * (Box(run.Obj.GameObject).extents.z + 1f));
            yield return PlaceUp(front, t.position);
            var up = new Outcome();
            yield return Until(() => animator.GetBool("bVisible"), 1f, up);
            SvSetPlayer(OnGround(t.position + t.forward * 10f) + Vector3.up * 0.15f);
            var down = new Outcome();
            yield return Until(() => !animator.GetBool("bVisible"), 2f, down);
            run.Part("talks", up.Ok && down.Ok, $"bVisible true {up.Ok} within 1 s, false {down.Ok} within 2 s of 10 m away");
        }

        private IEnumerator SvTelescope(SvRun run)
        {
            var pc = LocalPc();
            var effects = pc.GetPlayerBasedUI().GetUIEffectsCanvas();
            Func<int> canvases = () => effects.GetComponentsInChildren<UIPlayerBasedCanvas>(true).Length;
            int before = canvases();
            var seat = SvOne<ActionEnterExitInteract>(run.Obj.GameObject);
            if (seat == null) { run.Part("U", false, "it has no seat"); yield break; }
            var p = Player(0);
            yield return SvUse(run, "U");
            // Again, for what the seat shows.
            seat.RequestEnter(pc);
            var view = new Outcome();
            yield return Until(() => canvases() > before, 3f, view);
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            var gone = new Outcome();
            yield return Until(() => canvases() <= before, 2f, gone);
            run.Part("view", view.Ok && gone.Ok, $"canvas there {view.Ok} within 3 s, gone {gone.Ok} within 2 s of getting out");
            yield return Wait(1f);
            seat.RequestEnter(pc);
            yield return Until(() => canvases() > before, 3f, view);
            bool said = SvDelete(run);
            var free = new Outcome();
            yield return Until(() => canvases() <= before && p.IsSeated != true, 2f, free);
            run.Part("deleted while seated", view.Ok && free.Ok, $"seated with the view {view.Ok}, delete {said}, canvas gone and player free {free.Ok} within 2 s");
        }

        private IEnumerator SvFireHose(SvRun run)
        {
            var hose = SvOne<FireTruckHose>(run.Obj.GameObject);
            if (hose == null) { run.Part("water", null, "no hose script"); yield break; }
            yield return PlaceUp(OnGround(hose.transform.position + Vector3.back * 0.8f), hose.transform.position);
            var chr = SvChr();
            var hand = chr.GetPlayerBody().GetRightHand();
            ForceGrab(hand, hose.gameObject);
            yield return Wait(0.3f);
            bool called = !hose.IsPlayersGrabbing();
            if (called) hose.OnPlayerArmGrab(chr, hand);
            var on = new Outcome();
            yield return Until(() => (bool)SvRead(hose, "bWaterOn"), 2f, on);
            if (called) hose.OnPlayerArmRelease(chr, hand);
            hand.ForceUngrab();
            var off = new Outcome();
            yield return Until(() => !(bool)SvRead(hose, "bWaterOn"), 2f, off);
            yield return Wait(5f);
            var at = hose.transform.position;
            var ground = SvFloorUnder(at + Vector3.up * 1f, run.Obj.GameObject.transform);
            float under = ground == null ? float.NaN : ground.Value.y - at.y;
            string numbers = $"{(called ? "grab and release by the hose's calls" : "a real hand grab")}, water on {on.Ok} within 2 s, off {off.Ok} within 2 s, {under:F2} m under the ground 5 s after";
            if (ground == null) run.Part("water", null, numbers);
            else run.Part("water", on.Ok && off.Ok && under <= 0.1f, numbers);
        }

        private IEnumerator SvGong(SvRun run)
        {
            var gong = SvOne<IceCaveGong>(run.Obj.GameObject);
            if (gong == null) { run.Part("gong", null, "no gong script"); yield break; }
            string prefab = SvRead(gong, "snowBlockerGUID") as string;
            // Made the product's way, the mod has emptied it already; a raw one is the test's to empty.
            if (run.Way != "product") SvSet(gong, "snowBlockerGUID", "");
            string now = SvRead(gong, "snowBlockerGUID") as string;
            Func<string> blockers = () => string.Join(",", UnityEngine.Object.FindObjectsOfType<IceCaveSnowBlocker>().Select(b => SvRead(b, "bPlayedCutscene").ToString()).ToArray());
            string was = blockers();
            var particle = SvRead(gong, "gongOneShotParticle") as BaseParticle;
            float rang = Convert.ToSingle(SvRead(gong, "timeSinceLastGong"), CultureInfo.InvariantCulture);
            var box = Box(run.Obj.GameObject);
            var crate = new ModWorldObject[1];
            var fwd = run.Obj.GameObject.transform.forward;
            yield return SvProp(run, SvCrate, box.center + fwd * 2f, true, crate);
            var body = crate[0] == null ? null : crate[0].GameObject.GetComponentInChildren<Rigidbody>();
            if (body == null) { run.Part("gong", null, "no crate to throw"); yield break; }
            body.velocity = (box.center - body.position).normalized * 6f;
            bool played = false;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f)
            {
                played |= particle != null && particle.IsPlaying()
                    || Convert.ToSingle(SvRead(gong, "timeSinceLastGong"), CultureInfo.InvariantCulture) != rang;
                yield return null;
            }
            yield return Wait(2f);
            string after = blockers();
            run.Part("gong", string.IsNullOrEmpty(now) && played && was == after,
                $"snowBlockerGUID as made '{prefab}', reads '{now}' ({(run.Way == "product" ? "emptied by the mod" : "emptied by the test")}), rang {played} within 1.5 s, snow blockers {(was.Length == 0 ? "none loaded" : was + " -> " + after)}");
        }

        private IEnumerator SvMirror(SvRun run)
        {
            var go = run.Obj.GameObject;
            var probes = go.GetComponentsInChildren<ReflectionProbe>(true).ToList();
            // Where the mirror's script moved its probe out of the prefab.
            var mirror = SvOne<PuzzleMirror>(go);
            if (mirror != null && SvRead(mirror, "reflectionProbe") is ReflectionProbe moved && moved != null) probes.Add(moved);
            var grab = SvOne<GrabStat>(go);
            if (grab == null) { run.Part("stays", null, "no grab"); yield break; }
            var root = go.transform;
            var placed = root.position;
            var parent = root.parent;
            yield return PlaceUp(OnGround(grab.transform.position + Vector3.back * 0.9f), grab.transform.position);
            var hand = SvChr().GetPlayerBody().GetRightHand();
            ForceGrab(hand, grab.gameObject);
            yield return Wait(0.3f);
            bool held = grab.IsPlayersGrabbing();
            var from = LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp;
            for (int i = 1; i <= 27; i++) { SvSetPlayer(from + Vector3.right * 1.5f * (i / 27f)); yield return Wait(0.1f); }
            hand.ForceUngrab();
            yield return Wait(2f);
            float off = Vector3.Distance(root.position, placed);
            bool sameParent = root.parent == parent;
            run.Obj.Delete();
            yield return Wait(1f);
            int left = probes.Count(r => r != null);
            string numbers = $"grabbed {held}, {off:F3} m from its place after (at most 0.05), same parent {sameParent}, {left} of {probes.Count} reflection probes left after delete";
            if (!held) run.Part("stays", null, numbers);
            else run.Part("stays", off <= 0.05f && sameParent && left == 0, numbers);
        }

        // A brush put into a tray's trigger.
        private IEnumerator SvDip(SvRun run, ArtStudioPaintHolder tray, ModWorldObject brush, Outcome result)
        {
            result.Ok = false;
            var trigger = SvRead(tray, "triggerEvent") as Component;
            var area = trigger == null ? null : trigger.GetComponentInChildren<Collider>(true);
            if (area == null || brush == null || !brush.IsValid) { result.Detail = $"trigger {area != null}, brush {brush != null}"; yield break; }
            if (!brush.Hold()) { result.Detail = "the brush can't be held"; yield break; }
            var put = ModRespawnResult.Failed;
            bool answered = false;
            brush.PutDown(area.bounds.center, Quaternion.identity, r => { put = r; answered = true; }, _ => true);
            yield return RunaWait(() => answered, 20f, "the brush's put-down");
            if (put != ModRespawnResult.Done) { result.Detail = "put down: " + put; yield break; }
            var script = SvOne<ArtStudioPaintBrush>(brush.GameObject);
            if (script == null) { result.Detail = "no brush script"; yield break; }
            yield return Until(() => SvColour(script) != "none", 1f, result);
            result.Detail = "brush colour " + SvColour(script);
        }

        private IEnumerator SvTray(SvRun run)
        {
            var tray = SvOne<ArtStudioPaintHolder>(run.Obj.GameObject);
            if (tray == null) { run.Part("paints", null, "no tray script"); yield break; }
            string colour = SvColour(tray);
            var brush = new ModWorldObject[1];
            yield return SvProp(run, SvBrush1, run.Box.center + Vector3.up * 1.5f, false, brush);
            var dipped = new Outcome();
            yield return SvDip(run, tray, brush[0], dipped);
            if (brush[0] == null) run.Part("paints", null, "no brush");
            else run.Part("paints", dipped.Ok, $"tray's colour {colour}, {dipped.Detail} within 1 s");
        }

        private IEnumerator SvTube(SvRun run)
        {
            var button = SvOne<PlayerStandButton>(run.Obj.GameObject);
            var tray = new ModWorldObject[1];
            yield return SvProp(run, SvTrayLarge, OnGround(run.Spot + Vector3.right * 3f), false, tray);
            var holder = tray[0] == null ? null : SvOne<ArtStudioPaintHolder>(tray[0].GameObject);
            if (button == null || holder == null) { run.Part("tube", null, $"stand button {button != null}, tray {holder != null}"); yield break; }
            string was = SvColour(holder);
            SvSetPlayer(button.transform.position + Vector3.up * 0.4f);
            var pressed = new Outcome();
            yield return Until(() => (bool)SvRead(button, "bPreviousPressing"), 3f, pressed);
            yield return Wait(3f);
            string now = SvColour(holder);
            // A tray only listens to the tubes its prefab names: at best it can be stood on.
            run.Part("stands", pressed.Ok, $"button pressed {pressed.Ok}");
            run.Part("fills a tray 3 m away", now != "none" && now != was, $"tray's colour {was} -> {now}");
        }

        private IEnumerator SvBrush(SvRun run)
        {
            var model = UnityEngine.Object.FindObjectOfType<ArtStudioModel>();
            var tray = new ModWorldObject[1];
            yield return SvProp(run, SvTrayLarge, OnGround(run.Spot + Vector3.right * 3f), false, tray);
            var holder = tray[0] == null ? null : SvOne<ArtStudioPaintHolder>(tray[0].GameObject);
            var dipped = new Outcome();
            if (holder != null) yield return SvDip(run, holder, run.Obj, dipped);
            if (model == null) { run.Part("model", null, $"no ArtStudioModel (the Art job isn't running); dipped {dipped.Ok}, {dipped.Detail}"); yield break; }
            if (!dipped.Ok) { run.Part("model", null, "not dipped: " + dipped.Detail); yield break; }
            Func<string> paint = () => string.Join(",", model.GetComponentsInChildren<Renderer>().SelectMany(r => r.materials).Where(m => m.HasProperty("_Color")).Select(m => m.color.ToString()).ToArray());
            string was = paint();
            if (run.Obj.Hold())
            {
                var put = new Outcome();
                yield return SvPut(run, run.Obj, model.transform.position + Vector3.up * 1f, run.Rot, put);
                if (!put.Ok) { run.Part("model", null, "put down at the model: " + put.Detail); yield break; }
                yield return Wait(2f);
                run.Part("model", was == paint(), $"the model's colour unchanged {was == paint()}");
            }
            else run.Part("model", null, "the brush can't be held");
        }

        // ------------------------------------------------------------------ the house lock

        private BuyableHouseActionInteractEnterExitLock SvLockOf(SvRun run) => SvOne<BuyableHouseActionInteractEnterExitLock>(run.Obj.GameObject);

        // The first lock the house's area knows that isn't ours.
        private BuyableHouseLock SvHouseThing() => ModInterop.Items<BuyableHouseProp>(_svHouse.GetProps())
            .Where(x => x != null).Select(x => ModInterop.As<BuyableHouseLock>(x))
            .FirstOrDefault(l => l != null && !Placed.Is(l.GetComponentInParent<HawkNetworkBehaviour>()));

        private IEnumerator SvLockUses(SvRun run, Outcome result)
        {
            var seat = SvOne<ActionEnterExitInteract>(run.Obj.GameObject);
            result.Ok = false;
            if (seat == null) { result.Detail = "no seat"; yield break; }
            var tried = new SvRun { Row = run.Row, Obj = run.Obj };
            yield return SvUse(tried, "U");
            // The bed rows' sleep and second ask have to reach the row's end line.
            run.Notes.AddRange(tried.Notes);
            result.Ok = tried.Passed == 1;
            result.Detail = string.Join("", tried.Effect.ToArray());
        }

        private IEnumerator SvLockRow(SvRun run)
        {
            // With the fix in (Run 2) the test leaves the lock to the mod.
            bool fixedIn = SvLockFixed();
            var ours = SvLockOf(run);
            var theirs = SvHouseThing();
            if (ours == null || theirs == null) { run.Part("lock", null, $"our lock {ours != null}, the house's {theirs != null}"); yield break; }
            bool theirsBefore = theirs.IsLocked();
            // The put-down is already 2 s ago.
            if (fixedIn) yield return Wait(1f);
            bool lockedAt = ours.IsLocked();
            var use = new Outcome();
            yield return SvLockUses(run, use);
            string a = $"a) locked {lockedAt}, U {use.Ok}";
            if (fixedIn) run.Part("lock", !lockedAt && use.Ok, a + $" ({use.Detail}), with the fix");
            else if (!lockedAt && use.Ok) run.Part("lock", true, a + ", no fix needed");
            else
            {
                run.Part("a", lockedAt && !use.Ok, $"{a} ({use.Detail}); expected locked");
                ours.Unlock();
                bool stayed = true;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 5f) { stayed &= !ours.IsLocked(); yield return null; }
                yield return SvLockUses(run, use);
                run.Part("b", stayed && use.Ok, $"unlocked for 5 s {stayed}, {use.Detail}");
            }
            bool houseLocked = (bool)SvRead(_svHouse, "bLocked"), theirsAfter = theirs.IsLocked();
            run.Part("c", theirsBefore && theirsAfter && houseLocked,
                $"the house's '{theirs.gameObject.name}' locked {theirsBefore} -> {theirsAfter}, house still not owned {houseLocked}");
        }

        private IEnumerator SvPetBed(SvRun run)
        {
            var bed = SvOne<BuyableHouseLock>(run.Obj.GameObject);
            var use = SvOne<PetBedActionInteract>(run.Obj.GameObject);
            run.Notes.Add($"its lock locked {(bed == null ? "no lock" : bed.IsLocked().ToString())}");
            if (use == null) run.Part("interact", null, "no PetBedActionInteract");
            else run.Part("interact", use.enabled, $"PetBedActionInteract enabled {use.enabled} 2 s after it was made");
            yield break;
        }

        // ------------------------------------------------------------------ evidence rows

        private IEnumerator SvEvidence(SvRun run)
        {
            yield return Wait(3f);
            run.Effect.Add("evidence only: no rule");
        }

        private IEnumerator SvDoorEvidence(SvRun run)
        {
            var go = run.Obj.GameObject;
            var theLock = SvOne<BuyableHouseLock>(go);
            var body = go.GetComponentInChildren<Rigidbody>();
            if (body == null) { run.Effect.Add($"evidence only: no body, lock locked {theLock?.IsLocked()}"); yield break; }
            var was = body.rotation;
            float swung = 0f, t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f)
            {
                body.AddForceAtPosition(body.transform.forward * 30f, body.worldCenterOfMass + body.transform.right * 0.5f, ForceMode.Acceleration);
                swung = Mathf.Max(swung, Quaternion.Angle(was, body.rotation));
                yield return new WaitForFixedUpdate();
            }
            run.Effect.Add($"evidence only: pushed 2 s, swung {swung:F1} degrees, lock locked {theLock?.IsLocked()}, body kinematic {body.isKinematic}");
        }
    }
}
