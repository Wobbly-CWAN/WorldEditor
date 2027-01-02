// The shared round's rows of Build Mode's test that load maps (M24 to M28, and P04 on Game Pass) and the ones that run older
// sections (M31, M32). The driver (Round/) finds them by name; "rund mods:build s:roundmaps" runs M26 to M28 alone. The
// maps are built in with -p:RoundData=<folder of round data>.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private bool _rwReady;

        /// <summary>A world of this run, its store and the values guarded: made once, and again if the store changed.</summary>
        private IEnumerator RwReady(Outcome result)
        {
            result.Ok = false;
            if (!_rwReady || CatNotOurs() != null || _store != (ModWorldStore)OverlayStore.GetValue(null))
            {
                _catStop = null;
                if (!RunLocked("rund")) yield break;
                BuildMode.NoMenuAtStart = true;
                _runaPlaced.Clear();
                yield return Guard("round: Build Mode's world", RunaStart(false), 200f);
                _rwReady = _store != null && _runaArmed && _catStop == null;
            }
            else
            {
                _file = StorePath();
                ComputeMask();
            }
            result.Ok = _rwReady;
        }

        private IEnumerator RwOpen(string id, Outcome result)
        {
            // The row before may have left the empty world a moment ago, or not at all.
            yield return FrWorld(id, WorldKind.Island, result);
            if (!result.Ok) yield break;
            yield return RwReady(result);
            if (!result.Ok) { Check($"{id}a: Build Mode's world for the row", false, _catStop ?? "not ready"); yield break; }
            RundWhere(false, RundKeysNumber);
        }

        /// <summary>One of rund's own sections as a row: its checks keep their names, and <paramref name="id"/>a sums them.</summary>
        private IEnumerator RwSection(string id, string text, IEnumerator code, float limit, string name)
        {
            var ready = new Outcome();
            yield return RwOpen(id, ready);
            if (!ready.Ok) yield break;
            using (var log = new LogCapture(true))
            using (var own = new LogCapture())   // the other one leaves out the test's own lines
            {
                yield return RundSection(RundKeysNumber, code, limit, name);
                yield return RundAfter(RundKeysNumber);
                var failed = own.Lines.Where(l => l.Contains("[selftest] FAIL ")).ToList();
                Check($"{id}a: {text}", failed.Count == 0,
                    $"{failed.Count} failed: {string.Join(" | ", failed.Take(3).Select(l => l.Substring(l.IndexOf("FAIL ", StringComparison.Ordinal) + 5)).ToArray())}");
                RundErrors(id + "x", log);
            }
        }

        // ------------------------------------------------------------------ M24, M25: the first load's arena

        private IEnumerator Row_M24(Outcome o)
        {
            _flNoCars = true;   // M25 drives them
            try { yield return RwSection("M24", "Foam Arena loads on the island and goes at mode end, pack stop and quit; the file stays", RundFirstLoadSection(), 500f, "the first map loaded"); }
            finally { _flNoCars = false; }
        }

        private IEnumerator Row_M25(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M25", ready);
            if (!ready.Ok) yield break;
            string text = FlResource("map");
            if (text == null) { Check("M25a: the arena's map is built into the test (-p:FirstLoadPack)", false); yield break; }
            var map = MapFile.ReadMap(text, out var problem);
            if (map == null) { Check("M25a: the arena's map is read", false, problem); yield break; }
            _flFile = map.Items.ToList();
            var field = _flFile.First(r => r.Label == "Field");
            _flCentre = RundPoint(field.Pos);
            _flTurn = RundRot(field.Rot);
            _flHalfX = field.Size[0] / 2f;
            _flHalfZ = field.Size[2] / 2f;
            var there = new Outcome();
            yield return Travel(_flCentre.x, _flCentre.z, () => Ground(_flCentre.x, _flCentre.z), there);
            if (!there.Ok) { Check("M25a: the arena's place is reached", false, there.Detail); yield break; }
            yield return Wait(6f);
            _flGround = Ground(_flCentre.x, _flCentre.z)?.y ?? 39.5f;
            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M25", map, "Foam Arena", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            try { yield return FlCars(i => "M25" + (char)('a' + i), "M25e"); }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(3f);
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ P04: Game Pass

        private const string SuperYacht = "5377d26d8744207468fb0d6d31b82697";

        private IEnumerator Row_P04(Outcome o)
        {
            _flNoCars = _flShort = true;
            try { yield return RwSection("P04", "Foam Arena from a pack loads, waits and goes at the mode's end; the file stays", RundFirstLoadSection(), 400f, "Foam Arena from a pack"); }
            finally { _flNoCars = _flShort = false; }
            yield return RwPlaceSaveLoad("P04");
            yield return RwYachtLook("P04");
        }

        private IEnumerator RwPlaceSaveLoad(string id)
        {
            var ready = new Outcome();
            yield return RwOpen(id, ready);
            if (!ready.Ok) yield break;
            var at = new Outcome();
            yield return RundOpenGround(id, at);
            if (!at.Ok) yield break;
            var p = Player(0);
            using (var log = new LogCapture(true))
            {
                var before = NewOnes();
                bool again = BuildMode.NoAgain;
                BuildMode.NoAgain = true;
                var taken = new Outcome();
                yield return TakeNew(p, "Couch 1", taken);
                if (taken.Ok)
                {
                    var target = OnGround(_field + new Vector3(0f, 0f, 12f));
                    yield return FlyTo(p, target + new Vector3(0f, 10f, -14f), 20f);
                    yield return PutNew(p, target);
                    yield return Wait(2f);
                }
                BuildMode.NoAgain = again;
                var put = NewOnes().Except(before).FirstOrDefault(x => x.IsValid && !x.IsHeld && Overlay.IdFor(x) != null);
                Check(id + "b: a couch is put down by Build Mode", put != null, NotifyText(LocalPc(), "Upper center"));
                if (put != null)
                {
                    var made = Overlay.IdFor(put);
                    var stood = put.GameObject.transform.position;
                    _store.Flush();
                    foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
                    var reload = new Outcome();
                    yield return ReloadWorld(reload);
                    var open = new Outcome();
                    if (reload.Ok) yield return RwOpen(id, open);
                    var back = new Outcome();
                    if (open.Ok) yield return RunaField(back);
                    var there = new Outcome();
                    if (back.Ok) yield return Until(() => Overlay.ObjectFor(made) != null, 45f, there);
                    yield return Wait(2f);
                    var now = back.Ok ? Overlay.ObjectFor(made) : null;
                    float off = now == null ? -1f : Vector3.Distance(now.GameObject.transform.position, stood);
                    Check(id + "c: after a save and a load the couch stands where it was (0.5 m)", now != null && off <= 0.5f,
                        $"reached {back.Ok}, there {now != null}, {off:F2} m off");
                }
                RundErrors(id + "x", log);
            }
            yield return RundAfter(RundKeysNumber);
        }

        /// <summary>
        /// The one look that measures a vehicle's outline for rings, on the largest of them, and how long it takes: Map
        /// Overlay's own function, as its first look at somebody in the yacht calls it. No limit is set; the time is reported.
        /// </summary>
        private IEnumerator RwYachtLook(string id)
        {
            if (!ModWorldObjects.IsKnown(SuperYacht)) { Skip(id + "d", "no superyacht in this game"); yield break; }
            ModWorldObject yacht = null;
            bool answered = false;
            string said = "no answer";
            var at = Player(0).Position.Value + new Vector3(0f, 30f, 80f);
            // A vehicle is a standing thing: ModWorldObjects.Spawn makes none. In the hand it's a copy, put down the game's own.
            ModWorldObjects.SpawnStanding(SuperYacht, at, Quaternion.identity, new ModStandingOptions { Works = true, Drives = true, Prepare = Harmless.Make },
                (result, made) => { answered = true; said = result.ToString(); yacht = made; });
            yield return Until(() => answered, 30f, new Outcome());
            if (yacht == null) { Check(id + "d: a superyacht is made", false, said); yield break; }
            try
            {
                answered = false;
                yacht.PutDown(at, Quaternion.identity, r => { said = r.ToString(); answered = true; }, x => true);
                yield return Until(() => answered, 30f, new Outcome());
                var vehicle = yacht.IsValid ? yacht.GameObject.GetComponent<PlayerVehicle>() : null;
                if (vehicle == null) { Check(id + "d: a superyacht is put down", false, said); yield break; }
                var game = typeof(Overlay).Assembly.GetType("MapOverlay.MarkerWatch", true);
                const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                var look = game.GetMethod("OutlineOf", any);
                var measure = game.GetMethod("Measure", any);
                var rigid = vehicle.GetComponent<Rigidbody>();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var outline = look.Invoke(null, new object[] { vehicle, rigid, false });
                watch.Stop();
                double first = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                measure.Invoke(null, new object[] { vehicle, rigid });
                watch.Stop();
                float half = (float)ScriptMember(outline, "Half"), below = (float)ScriptMember(outline, "Below"), above = (float)ScriptMember(outline, "Above");
                Check(id + "d: the superyacht is measured, 8.8 m to each side (0.5 m)", Mathf.Abs(half - 8.8f) <= 0.5f,
                    $"{half:F2} m to each side, {below:F2} down, {above:F2} up; the look took {first:F1} ms, measuring again {watch.Elapsed.TotalMilliseconds:F1} ms");
            }
            finally
            {
                if (yacht.IsValid) yacht.Delete();
            }
        }

        // ------------------------------------------------------------------ the round's maps

        private static MapFile RwMap(string id, string name)
        {
            string resource = "BuildModeSelfTest.round." + name + ".wobblymap";
            using (var stream = typeof(SelfTest).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) { Check($"{id}a: the map {name} is built into the test (-p:RoundData)", false); return null; }
                using (var reader = new StreamReader(stream))
                {
                    var map = MapFile.ReadMap(reader.ReadToEnd(), out var problem);
                    if (map == null) Check($"{id}a: the map {name} is read", false, problem);
                    return map;
                }
            }
        }

        private IEnumerator RwLoad(string id, MapFile map, string name, Action<Layer> done, Outcome result, float settle = 5f)
        {
            result.Ok = false;
            foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            var why = Overlay.LoadLayer(map, name, out var layer);
            if (why != null) { Check($"{id}a: the map {name} loads", false, why); yield break; }
            done(layer);
            result.Ok = true;
            // Nothing to wait for where the row asks from the load on whether the map stands.
            if (settle > 0f) yield return Wait(settle);
        }

        private IEnumerator RwUnload(Layer layer, Outcome result)
        {
            Overlay.UnloadLayer(layer, "the row");
            yield return Until(() => Overlay.Loaded == null, 10f, result);
            yield return Wait(4f);
        }

        // ------------------------------------------------------------------ M26: Build Mode while a map is loaded

        private IEnumerator Row_M26(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M26", ready);
            if (!ready.Ok) yield break;
            var map = RwMap("M26", "n30_island");
            if (map == null) yield break;
            var at = new Outcome();
            yield return RundOpenGround("M26", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            const string id = "rw-block";
            var records = new StringBuilder(RunaLine(id, Overlay.FoamBlock, "Foam Block", _field + new Vector3(6f, 0.1f, 0f)));
            UseFile(WithRecords(RundEmpty(), records));
            var come = new Outcome();
            yield return Until(() => RundLive(id) != null, 20f, come);
            string deleted = come.Ok ? Overlay.DeleteMany(new[] { id }, "self-test", p) : "the block never came";
            yield return Wait(1.5f);
            Check("M26a: a thing is deleted before the load, as a step that can be undone", deleted == null && RundLive(id) == null,
                $"delete says '{deleted}', there {RundLive(id) != null}");

            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M26", map, "N30 island", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            BuildMode.Start(p);
            yield return Wait(0.8f);
            string told = NotifyText(LocalPc(), "Upper center") ?? "";
            Check("M26b: Build Mode doesn't start with a map loaded, and gives the real reason",
                !Flying(p) && !Overlay.CanEdit && (Overlay.WhyNot ?? "").Contains("N30 island")
                && told.StartsWith("A game has loaded the map \"N30 island\"", StringComparison.Ordinal),
                $"flying {Flying(p)}, WhyNot '{Overlay.WhyNot}', shows '{told}'");
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            BuildMode.Start(p);
            var flies = new Outcome();
            yield return Until(() => Flying(p), 5f, flies);
            Check("M26c: after the unload Build Mode starts again", gone.Ok && flies.Ok && Overlay.CanEdit, RundWhy(p));
            string said = Overlay.Undo(p);   // what it tells the player; null: nothing to undo
            var back = new Outcome();
            yield return Until(() => RundLive(id) != null, 15f, back);
            Check("M26d: the undo step from before the load works", said != null && back.Ok && RunaRecords().Any(r => r.Id == id),
                $"undo says '{said}', there {back.Ok}");
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M27: every kind, and what's beside it

        private static List<string> RwSolid(Vector3 centre, Vector3 half) => Physics.OverlapBox(centre, half, Quaternion.identity, _mask, QueryTriggerInteraction.Ignore)
            .Where(c => !Ignored(c) && !c.transform.root.name.StartsWith("Vehicle_", StringComparison.Ordinal))
            .Select(c => c.transform.root.name + "/" + c.name).OrderBy(s => s, StringComparer.Ordinal).ToList();

        private IEnumerator Row_M27(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M27", ready);
            if (!ready.Ok) yield break;
            var map = RwMap("M27", "every_kind");
            if (map == null) yield break;
            var spots = map.Items.Where(r => r.Pos != null).Select(r => RundPoint(r.Pos)).ToList();
            var box = new Bounds(spots[0], Vector3.zero);
            foreach (var spot in spots) box.Encapsulate(spot);
            var centre = box.center + Vector3.up * 3f;
            var half = new Vector3(box.extents.x + 4f, 8f, box.extents.z + 4f);
            // Beside the map, on the side of the smaller x.
            var beside = new Vector3(box.min.x - 12f, 0f, box.center.z);
            var there = new Outcome();
            yield return Travel(beside.x, beside.z, () => Ground(beside.x, beside.z), there);
            if (!there.Ok) { Check("M27a: the map's place is reached", false, there.Detail); yield break; }
            yield return Wait(6f);
            var ground = Ground(beside.x, beside.z) ?? new Vector3(beside.x, spots[0].y, beside.z);
            var records = new StringBuilder();
            RundFloorLine(records, "rw-floor", ground + Vector3.up * 0.25f);
            RundLine(records, "rw-roof", Shapes.Roof, ground + new Vector3(0f, 3f, 5f), 0f, BuildSizes.Cell, BuildSizes.RoofTile, BuildSizes.Cell, "red");
            records.Length--;
            records.Append(",\"tile\":true}");
            UseFile(WithRecords(RundEmpty(), records));
            yield return Wait(8f);
            var grass = GrassRound(ground, 12f);
            var standing = new[] { "rw-floor", "rw-roof" }.Select(i => RundLive(i)?.GameObject.transform.position).ToList();
            var before = RwSolid(centre, half);

            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M27", map, "Every kind", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            yield return Wait(8f);
            var ids = layer.Items.Select(r => r.Id).ToList();
            var missing = layer.Items.Where(r => RundLive(r.Id) == null).Select(r => r.Name).ToList();
            Check($"M27b: every door, lamp, button, loose object and car of the map is there", missing.Count == 0 && ids.Count == map.Items.Count,
                $"{ids.Count - missing.Count} of {map.Items.Count}, missing {string.Join(", ", missing.Take(10).ToArray())}");
            yield return RwLook("M27", centre, half, "editor", "every-kind");
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            yield return Wait(4f);
            int live = ids.Count(i => RundLive(i) != null);
            var extra = FlExtra(RwSolid(centre, half), before);
            foreach (var line in extra.Take(20)) Info("[round] M27 left: " + line);
            Check("M27c: after the unload nothing of it is left", gone.Ok && live == 0 && extra.Count == 0,
                $"{live} by id, {extra.Count} colliders that weren't there before");
            var now = new[] { "rw-floor", "rw-roof" }.Select(i => RundLive(i)?.GameObject.transform.position).ToList();
            Check("M27d: the floor and the roof tile beside it stand as before",
                Enumerable.Range(0, 2).All(i => standing[i] is Vector3 a && now[i] is Vector3 b && Vector3.Distance(a, b) < 0.05f),
                $"before {string.Join(" ", standing.Select(v => v?.ToString("F1") ?? "none").ToArray())}, now {string.Join(" ", now.Select(v => v?.ToString("F1") ?? "none").ToArray())}");
            var grassNow = GrassRound(ground, 12f);
            int plants = grass.Sum(g => g.Value.Plants.Length);
            if (plants == 0) Skip("M27e: the grass beside it is as before", "no grass beside this map");
            else
                Check("M27e: the grass beside it is as before", grass.All(g => grassNow.TryGetValue(g.Key, out var list)
                    && list.Plants.Length == g.Value.Plants.Length && list.Plants.Zip(g.Value.Plants, GrassSame).All(same => same)),
                    $"{grass.Count} lists, {plants} plants, {grassNow.Count} lists now");
            yield return RundAfter(RundKeysNumber);
        }

        /// <summary>A picture of a place from above, outside Build Mode.</summary>
        private IEnumerator RwLook(string id, Vector3 centre, Vector3 half, string topic, string name)
        {
            float back = Mathf.Max(half.x, half.z) * 1.4f;
            yield return Look(id, centre + new Vector3(0f, back, -back), centre, 2f);
            yield return Shot("round-" + topic + "-" + name);
            yield return EndCamera();
        }

        // ------------------------------------------------------------------ M28: the island's own things

        // The active objects of the island's own with this key whose origin is that place, and where they are now.
        private static List<Vector3> RwIsland(MapItem r) => ModWorldObjects.All
            .Where(w => w.IsValid && w.GameObject.activeInHierarchy && w.Origin.PrefabId == r.Key
                && Vector3.Distance(w.Origin.Position, RundPoint(r.At)) < 1f)
            .Select(w => w.GameObject.transform.position).ToList();

        private IEnumerator RwVisit(IReadOnlyList<MapItem> things, Dictionary<string, List<Vector3>> seen)
        {
            seen.Clear();
            foreach (var r in things)
            {
                var at = RundPoint(r.At);
                var there = new Outcome();
                yield return Travel(at.x, at.z, () => Ground(at.x, at.z), there);
                if (!there.Ok) { Info($"[round] M28: {r.Name}'s place not reached: {there.Detail}"); continue; }
                yield return Wait(6f);
                seen[r.Name] = RwIsland(r);
            }
        }

        private static string RwSeen(Dictionary<string, List<Vector3>> seen) =>
            string.Join("; ", seen.Select(s => s.Key + " " + (s.Value.Count == 0 ? "none" : string.Join(" ", s.Value.Select(v => v.ToString("F1")).ToArray()))).ToArray());

        private IEnumerator Row_M28(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M28", ready);
            if (!ready.Ok) yield break;
            var map = RwMap("M28", "own_island");
            if (map == null) yield break;
            var things = map.Items.ToList();
            var sofa = things.First(r => !r.Deleted);
            var others = things.Where(r => r.Deleted).ToList();
            UseFile(RundEmpty());
            var seen = new Dictionary<string, List<Vector3>>();
            yield return RwVisit(things, seen);
            var before = things.ToDictionary(r => r.Name, r => seen.TryGetValue(r.Name, out var v) && v.Count == 1 ? v[0] : (Vector3?)null);
            Check("M28a: the sofa, the bench and the two mission things are there to begin with", before.Values.All(v => v != null), RwSeen(seen));

            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M28", map, "Own island", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            yield return RwVisit(things, seen);
            // Mission things and rewards stay, whatever a map says (Overlay.OwnThingMay).
            var seat = others.First();
            Check("M28b: loaded: the sofa is where the map has it, once; the bench is gone, the two mission things stay",
                seen.TryGetValue(sofa.Name, out var moved) && moved.Count == 1 && Vector3.Distance(moved[0], RundPoint(sofa.Pos)) < 0.4f
                && others.All(r => seen.TryGetValue(r.Name, out var v) && v.Count == (r == seat ? 0 : 1)), RwSeen(seen));
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            yield return RwVisit(things, seen);
            Check("M28c: unloaded: each is back where it was, once", gone.Ok && things.All(r => seen.TryGetValue(r.Name, out var v)
                && v.Count == 1 && before[r.Name] is Vector3 was && Vector3.Distance(v[0], was) < 0.4f), RwSeen(seen));

            // The world's own record of the sofa (2 m aside) and of the bench (deleted) beat the map's.
            var bench = others.First();
            var mine = RundPoint(sofa.At) + new Vector3(2f, 0f, 0f);
            // New ids: with the map's own ids in the world, the map would be refused as there already.
            var own = RwMap("M28", "own_island").Items.Where(r => r.Name == sofa.Name || r.Name == bench.Name).ToList();
            foreach (var r in own) r.Id = "rw-" + r.Id;
            own.First(r => r.Name == sofa.Name).Pos = new[] { mine.x, mine.y, mine.z };
            var world = MapFile.Parse(RundEmpty());
            world.Items.AddRange(own);
            UseFile(world.Write());
            yield return RwVisit(own, seen);
            var mineSeen = RwSeen(seen);
            yield return RwLoad("M28", map, "Own island", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            yield return RwVisit(own, seen);
            bool Wins() => seen.TryGetValue(sofa.Name, out var s) && s.Count == 1 && Vector3.Distance(s[0], mine) < 0.4f
                && seen.TryGetValue(bench.Name, out var b) && b.Count == 0;
            bool whileLoaded = Wins();
            var loadedSeen = RwSeen(seen);
            yield return RwUnload(layer, gone);
            yield return RwVisit(own, seen);
            Check("M28d: the world's own record wins, loaded and after the unload", whileLoaded && Wins(),
                $"before: {mineSeen}; loaded: {loadedSeen}; after: {RwSeen(seen)}");
            yield return RundAfter(RundKeysNumber);

            // The same two in the editor: its island map stands in for the world's records.
            var editor = PluginInstance("cwan.mapeditorselftest");
            var method = editor?.GetType().GetMethod("RoundOwnLook", BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) { Skip("M28e: the editor shows the map's changes", "the Map Editor's test isn't there"); yield break; }
            var look = new Outcome();
            yield return (IEnumerator)method.Invoke(editor, new object[] { look });
            Check("M28e: opened in the editor, the map's changes show and not the world's", look.Ok, look.Detail);
        }

        // ------------------------------------------------------------------ M55 to M57, M60: ways back that are hindered

        /// <summary>The island's own object with this key whose place that is, or null.</summary>
        private static ModWorldObject RwAt(string key, Vector3 at) => ModWorldObjects.All
            .FirstOrDefault(w => w.IsValid && !w.IsSpawned && !w.IsPlain && w.Origin.PrefabId == key && Vector3.Distance(w.Origin.Position, at) < 0.5f);

        /// <summary>The own_island map with its sofa and bench only; null (and a failed check) when it isn't built in.</summary>
        private static MapFile RwPair(string id, out MapItem sofa, out MapItem bench)
        {
            sofa = bench = null;
            var map = RwMap(id, "own_island");
            if (map == null) return null;
            sofa = map.Items.First(r => !r.Deleted);
            bench = map.Items.First(r => r.Deleted);
            var pair = new[] { sofa, bench };
            map.Items.RemoveAll(r => !pair.Contains(r));
            return map;
        }

        // Waits until the map says it stands, as maps.wait does.
        private IEnumerator RwStands(Layer layer, float limit, Outcome result, Action<LayerReady> said)
        {
            LayerReady last = default;
            yield return Until(() => (last = Overlay.Ready(layer, null)).Ready, limit, result);
            result.Detail = $"ready {last.Ready}, waits for '{last.Why}', {last.Missing} missing: "
                + string.Join(", ", (last.List ?? new List<LayerMissing>()).Take(5).Select(m => m.Name + " (" + m.Why + ")").ToArray());
            said(last);
        }

        private IEnumerator Row_M55(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M55", ready);
            if (!ready.Ok) yield break;
            var map = RwPair("M55", out var sofa, out var bench);
            if (map == null) yield break;
            UseFile(RundEmpty());
            var seen = new Dictionary<string, List<Vector3>>();
            yield return RwVisit(new[] { sofa, bench }, seen);
            var spot = RundPoint(bench.At);
            Check("M55a: the bench is there to begin with", RwIsland(bench).Count == 1, RwSeen(seen));
            yield return StandUp(LocalPc(), spot + new Vector3(0f, 0.5f, -6f), spot);
            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M55", map, "Own island", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            var got = new List<GameObject>();
            yield return RaceCar("M55", spot + Vector3.up * 0.8f, Quaternion.identity, got);
            if (got[0] == null) { Overlay.UnloadLayer(layer, "the row ends"); yield break; }
            yield return Wait(3f);
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            yield return Wait(5f);
            Check("M55b: the bench doesn't come back while a car is on its spot", gone.Ok && RwIsland(bench).Count == 0, $"{RwIsland(bench).Count} there");
            var again = RwPair("M55", out _, out _);
            yield return RwLoad("M55", again, "Own island", l => layer = l, loaded, 0f);
            if (!loaded.Ok) { RundDestroyQuiet("race"); yield break; }
            var stands = new Outcome();
            LayerReady last = default;
            yield return RwStands(layer, 15f, stands, r => last = r);
            Check("M55c: the same map again stands within 15 s and names what's missing", stands.Ok && last.List != null
                && last.List.Any(m => m.Why == "something is in the way" && Vector3.Distance(RundPoint(m.At), spot) < 2f), stands.Detail);
            yield return RwUnload(layer, gone);
            RundDestroyQuiet("race");
            var back = new Outcome();
            yield return Until(() => RwIsland(bench).Count == 1, 30f, back);
            Check("M55d: once the car is gone the bench is back", back.Ok, $"{RwIsland(bench).Count} there");
            yield return RundAfter(RundKeysNumber);
        }

        private IEnumerator Row_M56(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M56", ready);
            if (!ready.Ok) yield break;
            var map = RwPair("M56", out var sofa, out var bench);
            if (map == null) yield break;
            UseFile(RundEmpty());
            var seen = new Dictionary<string, List<Vector3>>();
            yield return RwVisit(new[] { bench, sofa }, seen);
            var things = new[] { sofa, bench }.Select(r => RwAt(r.Key, RundPoint(r.At))).ToList();
            if (things.Any(t => t == null)) { Check("M56a: the sofa and the bench are there to take", false, RwSeen(seen)); yield break; }
            var origins = things.Select(t => t.Origin).ToList();
            bool taken = things.Count(t => t.Delete()) == 2;
            yield return Wait(2f);
            Check("M56a: the sofa and the bench are taken away", taken && RwIsland(sofa).Count == 0 && RwIsland(bench).Count == 0);
            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M56", map, "Own island", l => layer = l, loaded, 0f);
            if (loaded.Ok)
            {
                var stands = new Outcome();
                LayerReady last = default;
                yield return RwStands(layer, 15f, stands, r => last = r);
                Check("M56b: a map that changes both stands within 15 s; the moved one is missing, the deleted one isn't",
                    stands.Ok && last.Missing == 1, stands.Detail);
                var gone = new Outcome();
                yield return RwUnload(layer, gone);
            }
            int answered = 0;
            foreach (var origin in origins) ModWorldObjects.Respawn(origin, (result, made) => answered++);
            var back = new Outcome();
            yield return Until(() => answered == origins.Count, 20f, back);
            yield return Wait(2f);
            Info($"[round] M56: put back, sofa {RwIsland(sofa).Count}, bench {RwIsland(bench).Count}");
            yield return RundAfter(RundKeysNumber);
        }

        private IEnumerator Row_M57(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M57", ready);
            if (!ready.Ok) yield break;
            var first = RwPair("M57", out var sofa, out var bench);
            var second = RwPair("M57", out var other, out var spare);
            if (first == null || second == null) yield break;
            first.Items.Remove(bench);
            second.Items.Remove(spare);
            var home = RundPoint(sofa.At);
            var at = home + new Vector3(0f, 0f, 3f);
            other.Pos = new[] { at.x, at.y, at.z };
            UseFile(RundEmpty());
            var seen = new Dictionary<string, List<Vector3>>();
            yield return RwVisit(new[] { sofa }, seen);
            var chairs = ModWorldObjects.All
                .Where(w => w.IsValid && !w.IsSpawned && !w.IsPlain && w.GameObject.activeInHierarchy && w.Origin.PrefabId != sofa.Key
                    && Overlay.ColourParts(w) > 0 && Vector3.Distance(w.Origin.Position, home) < 150f)
                .OrderBy(w => Overlay.NameOf(w).IndexOf("Chair", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : 1)
                .ThenBy(w => Vector3.Distance(w.Origin.Position, home)).ToList();
            if (chairs.Count == 0) { Check("M57a: a chair that can be painted is near the sofa", false); yield break; }
            var origin = chairs[0].Origin;
            var was = Overlay.LookOf(chairs[0]).Colour;
            var colour = Overlay.ColourIds.First(c => c != was);
            Info($"[round] M57: {Overlay.NameOf(chairs[0])} at {origin.Position}, painted {colour}");
            var p = origin.Position;
            first.Items.Add(new MapItem
            {
                Id = Guid.NewGuid().ToString("N"), Kind = MapItem.WorldProp, Key = origin.PrefabId, Name = Overlay.NameOf(chairs[0]),
                Scene = origin.Scene, Code = origin.Code, At = new[] { p.x, p.y, p.z }, Colour = colour,
            });
            Func<ModWorldObject> chair = () => RwAt(origin.PrefabId, p);

            Layer layer = null;
            var loaded = new Outcome();
            yield return RwLoad("M57", first, "First", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            var stands = new Outcome();
            yield return RwStands(layer, 20f, stands, r => { });
            Check("M57a: the first map moves the sofa and paints the chair", stands.Ok && chair() != null && Overlay.LookOf(chair()).Colour == colour
                && RwIsland(sofa).Count == 1 && Vector3.Distance(RwIsland(sofa)[0], RundPoint(sofa.Pos)) < 0.4f, stands.Detail);
            var carried = chair();
            if (carried != null)
            {
                var to = carried.GameObject.transform.position + new Vector3(0f, 0.5f, -5f);
                var body = carried.GameObject.GetComponent<Rigidbody>();
                if (body != null) { body.velocity = Vector3.zero; body.position = to; }
                carried.GameObject.transform.position = to;
                yield return Wait(2f);
            }
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            yield return RwLoad("M57", second, "Second", l => layer = l, loaded);
            if (!loaded.Ok) yield break;
            yield return RwStands(layer, 20f, stands, r => { });
            Check("M57b: the second map has the sofa at its own place for it", stands.Ok && RwIsland(sofa).Count == 1
                && Vector3.Distance(RwIsland(sofa)[0], at) < 0.4f, $"{RwSeen(new Dictionary<string, List<Vector3>> { { "sofa", RwIsland(sofa) } })}; {stands.Detail}");
            yield return RwUnload(layer, gone);
            yield return Wait(6f);
            Check("M57c: after both the sofa is where it was and the carried chair has its own colour",
                RwIsland(sofa).Count == 1 && Vector3.Distance(RwIsland(sofa)[0], home) < 0.4f && chair() != null && Overlay.LookOf(chair()).Colour == was,
                $"sofa {RwSeen(new Dictionary<string, List<Vector3>> { { "sofa", RwIsland(sofa) } })}, chair {(chair() == null ? "gone" : Overlay.LookOf(chair()).Colour ?? "its own")}");
            yield return RundAfter(RundKeysNumber);
        }

        private IEnumerator Row_M60(Outcome o)
        {
            var ready = new Outcome();
            yield return RwOpen("M60", ready);
            if (!ready.Ok) yield break;
            var map = RwPair("M60", out var sofa, out _);
            if (map == null) yield break;
            UseFile(RundEmpty());
            var seen = new Dictionary<string, List<Vector3>>();
            yield return RwVisit(new[] { sofa }, seen);
            var home = RundPoint(sofa.At);
            var origins = ModWorldObjects.All
                .Where(w => w.IsValid && !w.IsSpawned && !w.IsPlain && !w.IsScenery && !w.IsVehicle && w.GameObject.activeInHierarchy)
                .Select(w => w.Origin)
                .Where(g => Rules.Check(g.Scene, g.PrefabId, g.Position.x, g.Position.y, g.Position.z, false, true) == OverlayVerdict.Ok)
                .OrderBy(g => Vector3.Distance(g.Position, home)).Take(100).ToList();
            map.Items.Clear();
            foreach (var g in origins)
                map.Items.Add(new MapItem
                {
                    Id = Guid.NewGuid().ToString("N"), Kind = MapItem.WorldProp, Key = g.PrefabId, Name = "thing", Scene = g.Scene,
                    Code = g.Code, At = new[] { g.Position.x, g.Position.y, g.Position.z },
                    AtRot = new[] { g.Rotation.x, g.Rotation.y, g.Rotation.z, g.Rotation.w }, Deleted = true,
                });
            Func<int> there = () =>
            {
                var now = new HashSet<(string, Vector3)>(ModWorldObjects.All.Where(w => w.IsValid && !w.IsSpawned)
                    .Select(w => (w.Origin.PrefabId, w.Origin.Position)));
                return origins.Count(g => now.Contains((g.PrefabId, g.Position)));
            };
            foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            float began = Time.realtimeSinceStartup;
            var why = Overlay.LoadLayer(map, "A hundred", out var layer);
            if (why != null) { Check("M60a: a map that deletes a hundred of the island's things loads", false, why); yield break; }
            float longest = 0f;
            while (!Overlay.Ready(layer, null).Ready && Time.realtimeSinceStartup - began < 60f)
            {
                yield return null;
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
            }
            float stood = Time.realtimeSinceStartup - began;
            var last = Overlay.Ready(layer, null);
            int left = there();
            Check("M60a: a map that deletes a hundred of the island's things stands within 30 s, and they are gone",
                origins.Count == 100 && layer.Own.Count == 100 && left == 0 && last.Ready && stood < 30f,
                $"{origins.Count} things, {layer.Own.Count} taken, {left} still there, {stood:F1} s, longest frame {longest * 1000f:F0} ms, {last.Missing} missing");
            Overlay.UnloadLayer(layer, "the row");
            began = Time.realtimeSinceStartup;
            longest = 0f;
            int back = 0;
            float next = 0f;
            while (back < origins.Count && Time.realtimeSinceStartup - began < 60f)
            {
                yield return null;
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                if (Time.realtimeSinceStartup < next) continue;
                next = Time.realtimeSinceStartup + 1f;
                back = there();
            }
            Check("M60b: all of them are back within 60 s of the unload", back == origins.Count,
                $"{back} of {origins.Count} after {Time.realtimeSinceStartup - began:F0} s, longest frame {longest * 1000f:F0} ms");
            yield return RundAfter(RundKeysNumber);
        }

        // ------------------------------------------------------------------ M31, M32: older sections

        private IEnumerator RwOld(string id, params (string Word, string Name, Func<IEnumerator> Code, float Limit)[] sections)
        {
            var ready = new Outcome();
            yield return RwOpen(id, ready);
            if (!ready.Ok) yield break;
            using (var log = new LogCapture(true))
            {
                foreach (var section in sections)
                {
                    RundWhere(false, RundKeysNumber);
                    yield return RundSection(RundKeysNumber, section.Code(), section.Limit, section.Name);
                    // The word first: the round's report counts these for the row.
                    Check($"{section.Word}: the section ran to its end", _rundDone, _catStop ?? "");
                    yield return RundAfter(RundKeysNumber);
                }
                RundErrors(id + "x", log);
            }
        }

        private IEnumerator Row_M31(Outcome o) => RwOld("M31",
            ("marker", "markers and start places", RundMarkerSection, 1600f),
            ("kill", "kill zones and checkpoints", RundKillSection, 1200f),
            ("tags", "tags and values", RundTagsSection, 700f),
            ("script", "a script pack", RundScriptSection, 500f));

        private IEnumerator Row_M32(Outcome o) => RwOld("M32", ("scriptfail", "failing scripts", RundScriptFailSection, 900f));
    }
}
