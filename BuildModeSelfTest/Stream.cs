// Loading near the players: what goes and comes back with distance, a second
// player, the build camera, many pieces and very many records written into the test world's file, and a reload while
// loading. Runs after the shapes section and uses its helpers.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string AreaExpansion = "cwan.playableareaexpansion";

        private IEnumerator StreamChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            int vsync = QualitySettings.vSyncCount, frameRate = Application.targetFrameRate;
            try
            {
                ComputeMask();
                var reached = new Outcome();
                yield return ReturnNew(reached);
                if (!reached.Ok) yield break;
                _field = OnGround(LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;

                yield return Guard("stream: away and back", StreamRound(), 500f);
                yield return Guard("stream: a teleport onto the floor", StreamTeleport(), 150f);
                yield return Guard("stream: a second player", StreamSecond(), 250f);
                yield return DropJoinedPlayers();
                yield return Guard("stream: the build camera", StreamCamera(), 200f);
                yield return Guard("stream: a pushed chair", StreamPushed(), 250f);
                // The house and what's in it go: the next parts write their own records.
                yield return Guard("stream: the house is taken down", StreamClear(), 200f);
                yield return Guard("stream: 320 pieces", StreamPieces(), 450f);
                yield return Guard("stream: a reload while loading", StreamReload(), 400f);
                yield return Guard("stream: 50,000 records", StreamHuge(), 500f);
                yield return Guard("stream: past the island's squares", StreamFar(), 250f);
            }
            finally
            {
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = frameRate;
                Safely("stream", () => _probeCamera?.Stop());
                _probeCamera = null;
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
                ModWorldObjects.Appeared -= count;
            }
            yield return DropJoinedPlayers();
            yield return DeleteNewPieces();
            Check("stream: nothing built is left at the end", Overlay.ShapeCount == 0 && ShapeObjects() == 0 && NewRecords().Count == 0, $"{ShapeState()}, {NewState()}");
        }

        private Transform StreamHouse() => PartOf("Floor")?.GameObject.transform;

        /// <summary>The couch and the chair on the house's floor are both built and put down.</summary>
        private bool BothPieces() => NewOf(PrefabOf("Couch 1")) is ModWorldObject a && !a.IsHeld && NewOf(PrefabOf("Chair 1")) is ModWorldObject b && !b.IsHeld;

        private IEnumerator StreamRound()
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return BuildFrom(_field, begun);
            if (!begun.Ok) yield break;
            var placed = new Outcome();
            yield return PlaceHouse(p, HouseSpot, placed);
            var house = StreamHouse();
            if (!placed.Ok || house == null) { Check("stream: a house to begin with", false, placed.Detail); yield break; }
            yield return BuildFrom(Outside(house, -2f, 8f), begun);
            if (!begun.Ok) yield break;
            yield return FlyInside(p, house);
            ModWorldObject couch = null, chair = null;
            yield return PutPiece(p, "Couch 1", InHouse(house, 2.3f, 0.5f, -3.8f), o => couch = o);
            yield return PutPiece(p, "Chair 1", InHouse(house, 0f, 0f, 0f), o => chair = o);
            BuildMode.CameraOf(p)?.Stop();
            if (couch == null || chair == null || !Overlay.Loosen(chair)) { Check("stream: a couch and a loose chair are put inside", false, NewState()); yield break; }
            yield return Wait(3f);
            var rest = chair.GameObject.transform.position;
            float floorY = house.position.y;
            var was = Colouring();

            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            var gone = new Outcome();
            yield return Until(() => ShapeObjects() == 0 && NewOnes().Count == 0, 40f, gone);
            Check("stream: 600 m away there is no shape and no piece", gone.Ok, $"{ShapeState()}, {NewState()}");

            // The chair is never below the floor, from the first frame it exists.
            float lowest = float.MaxValue;
            Action watch = () =>
            {
                var c = NewOf(PrefabOf("Chair 1"));
                if (c != null && !c.IsHeld && c.LocalBox.size != Vector3.zero) lowest = Mathf.Min(lowest, Bottom(c, out _) - floorY);
            };
            yield return Watching(ReturnNew(reached), watch);
            if (!reached.Ok) yield break;
            yield return Watching(Until(() => ShapeObjects() == 10 && BothPieces(), 45f), watch);
            yield return Watching(Wait(6f), watch);
            var back = NewOf(PrefabOf("Chair 1"));
            float off = back != null ? Vector3.Distance(back.GameObject.transform.position, rest) : -1f;
            Check("stream: back, the house, the couch and the chair are there again, the chair in its place and never under the floor",
                ShapeObjects() == 10 && NewOnes().Count == 2 && back != null && off <= 0.1f && lowest >= -0.05f && lowest < 1f,
                $"chair {off:F2} m off, its lowest {(lowest == float.MaxValue ? "not measured" : lowest.ToString("F3"))} over the floor, {ShapeState()}, {NewState()}");
            var differ = was.Where(x => !Parts().Any(o => RecordIdOf(o) == x.Key && MeshName(o) == x.Value)).Count();
            Check("stream: the parts are the same ones", differ == 0, $"{differ} differ");
        }

        // The lowest point of the character's colliders over that height.
        private static float Feet(float floorY)
        {
            float low = float.MaxValue;
            foreach (var c in LocalPc().GetPlayerCharacter().GetComponentsInChildren<Collider>())
                if (!c.isTrigger && c.enabled && c.gameObject.activeInHierarchy) low = Mathf.Min(low, c.bounds.min.y - floorY);
            return low;
        }

        private IEnumerator StreamTeleport()
        {
            var house = StreamHouse();
            if (house == null) { Check("stream: there is a house to teleport to", false, ShapeState()); yield break; }
            var at = InHouse(house, -2f, 0f, 1f);
            float floorY = at.y;
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => ShapeObjects() == 0, 40f);
            bool none = ShapeObjects() == 0;
            // No loader and no waiting: straight there, as a teleport of a mod would.
            LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(at + Vector3.up * 0.15f, Quaternion.identity, true);
            float low = float.MaxValue, t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f)
            {
                yield return null;
                low = Mathf.Min(low, Feet(floorY));
            }
            Check("stream: teleported onto the floor from far away, the character doesn't fall through",
                none && low >= -0.1f && ShapeObjects() == 10, $"none built before {none}, lowest {low:F2} m from the floor's top, {ShapeState()}");
        }

        private IEnumerator StreamSecond()
        {
            var house = StreamHouse();
            if (house == null) { Check("stream: there is a house for the second player", false, ShapeState()); yield break; }
            var spot = Outside(house, 6f, 8f);
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("stream: a second local player joins and has a character", false, ViewportRects()); yield break; }
            yield return Wait(3f);
            var pc2 = LastJoined;
            yield return StandUp(pc2, spot, house.position);
            var reached = new Outcome();
            yield return GoHome(reached);
            if (!reached.Ok) { Check("stream: player 1 goes away", false, reached.Detail); yield break; }
            yield return Wait(10f);
            Check("stream: with player 2 at the house and player 1 far away everything stays", ShapeObjects() == 10 && NewOnes().Count == 2, $"{ShapeState()}, {NewState()}");
            pc2.GetPlayerCharacter().SetPlayerPositionAndRotation(LocalPc().GetPlayerTransform().position + new Vector3(1.5f, 0.3f, 0f), Quaternion.identity, true);
            var gone = new Outcome();
            yield return Until(() => ShapeObjects() == 0 && NewOnes().Count == 0, 45f, gone);
            Check("stream: once player 2 has come along, it goes", gone.Ok, $"{ShapeState()}, {NewState()}");
            yield return DropJoinedPlayers();
        }

        private IEnumerator StreamCamera()
        {
            var reached = new Outcome();
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => ShapeObjects() == 10, 45f);
            var house = StreamHouse();
            if (house == null) { Check("stream: there is a house for the build camera", false, ShapeState()); yield break; }
            var p = Player(0);
            var stand = OnGround(house.position + new Vector3(0f, 0f, -80f));
            var begun = new Outcome();
            yield return BuildFrom(stand, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, house.position + new Vector3(0f, 8f, -6f), 20f);
            yield return Wait(3f);
            float reach = Vector3.Distance(CameraAt(p), LocalPc().GetPlayerTransform().position);
            Check("stream: with the build camera 80 m from its character the shapes round it exist", ShapeObjects() == 10 && reach > 60f,
                $"camera {reach:F0} m from the character, {Vector3.Distance(CameraAt(p), house.position):F0} m from the house, {ShapeState()}, {NewState()}");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator StreamPushed()
        {
            var reached = new Outcome();
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => ShapeObjects() == 10 && BothPieces(), 45f);
            yield return Wait(3f);
            var chair = NewOf(PrefabOf("Chair 1"));
            var house = StreamHouse();
            var record = NewRecords().FirstOrDefault(c => c.Name == NameNow("Chair 1"));
            if (chair == null || house == null || record == null) { Check("stream: there is a chair to push", false, NewState()); yield break; }
            var at = record.Where;
            var rb = Body(chair);
            var to = OnGround(InHouse(house, 0f, 0f, 6f)) + Vector3.up * 0.5f;
            chair.GameObject.transform.position = to;
            rb.position = to;
            rb.WakeUp();
            yield return Wait(3f);
            float pushed = Vector3.Distance(chair.GameObject.transform.position, at);
            yield return Travel(Far.x + 200f, Far.y, () => Ground(Far.x + 200f, Far.y), reached);
            if (!reached.Ok) { Check("stream: 200 m away is reached", false, reached.Detail); yield break; }
            var gone = new Outcome();
            yield return Until(() => NewOf(PrefabOf("Chair 1")) == null, 40f, gone);
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => NewOf(PrefabOf("Chair 1")) is ModWorldObject c && !c.IsHeld, 45f);
            yield return Wait(3f);
            chair = NewOf(PrefabOf("Chair 1"));
            var now = NewRecords().FirstOrDefault(c => c.Name == NameNow("Chair 1"));
            float off = chair != null ? Vector3.Distance(chair.GameObject.transform.position, at) : -1f;
            Check("stream: a chair pushed away is back in its place after a visit elsewhere, and its record is as it was",
                pushed > 3f && gone.Ok && off >= 0f && off <= 0.15f && now != null && Vector3.Distance(now.Where, at) <= 0.001f,
                $"pushed {pushed:F1} m, went {gone.Ok}, back {off:F2} m off, {NewState()}");
        }

        private IEnumerator StreamClear()
        {
            yield return WaitFor(() => ShapeObjects() == 10, 30f);
            var part = Parts().FirstOrDefault();
            bool deleted = part != null && Overlay.DeleteGroup(part);
            yield return DeleteNewPieces();
            yield return Wait(2f);
            Check("stream: the house and its furniture are gone", deleted && ShapeObjects() == 0 && Overlay.ShapeCount == 0 && NewRecords().Count == 0 && NewOnes().Count == 0,
                $"deleted {deleted}, {ShapeState()}, {NewState()}");
        }

        private static object Cost(string field) => typeof(Overlay).Assembly.GetType("MapOverlay.FrameCost").GetField(field, Hidden).GetValue(null);

        /// <summary>MapOverlay's own steps, as "name ms", of these times.</summary>
        private static string Steps(double[] ms)
        {
            var names = (string[])Cost("Names");
            return string.Join(", ", names.Select((n, i) => $"{n} {ms[i]:F1}").ToArray());
        }

        /// <summary>What MapOverlay did in the frame just measured. Ask one frame later, as for its length.</summary>
        private static string FrameSpent() => $"MapOverlay {Steps((double[])Cost("Last"))} (ms); collections {Cost("LastCollections")}";

        /// <summary>The longest frame in which MapOverlay did its once-a-second work, over that long.</summary>
        private static IEnumerator SecondFrames(FrameTimes into, float seconds)
        {
            var field = OverlayField("nextSecond");
            var last = (float)field.GetValue(null);
            bool was = false;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                // A frame's length is told in the one after it.
                if (was)
                {
                    float ms = Time.unscaledDeltaTime * 1000f;
                    if (ms > into.Longest)
                    {
                        into.Longest = ms;
                        into.Spent = FrameSpent();
                    }
                    into.Count++;
                }
                var now = (float)field.GetValue(null);
                was = now != last;
                last = now;
            }
        }

        private IEnumerator StreamPieces()
        {
            var reached = new Outcome();
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            var before = new FrameTimes();
            yield return Measure(before);
            var places = new List<Vector3>();
            for (int i = 0; i < 320; i++)
            {
                var spot = _field + new Vector3((i % 18 - 8.5f) * 2.2f, 0f, (i / 18 - 8.5f) * 2.2f);
                places.Add(OnGround(spot) + Vector3.up * 0.02f);
            }
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            _store.Flush();
            var clean = CleanText();
            var records = new StringBuilder();
            string prefab = PrefabOf("Chair 1");
            for (int i = 0; i < places.Count; i++)
                records.Append(i == 0 ? "" : ",").Append("{\"id\":\"st-piece-").Append(i).Append("\",\"kind\":\"prop\",\"key\":\"").Append(prefab)
                    .Append("\",\"name\":\"").Append(NameNow("Chair 1")).Append("\",\"pos\":[").Append(Numbers(places[i].x, places[i].y, places[i].z)).Append("],\"rot\":[0,0,0,1],\"physics\":false}");
            bool saved = UseFile(WithRecords(clean, records));
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            var watch = Stopwatch.StartNew();
            yield return Until(() => NewOnes().Count(o => !o.IsHeld && o.IsFixed) >= 320, 120f);
            var stand = LocalPc().GetPlayerTransform().position;
            var near = places.Where(x => Vector3.Distance(x, stand) <= 30f).ToList();
            var there = NewOnes().Select(o => o.GameObject.transform.position).ToList();
            int missing = near.Count(x => !there.Any(t => Vector3.Distance(t, x) < 0.5f));
            Check("stream: 320 pieces written to the file: all within 30 m are there", saved && near.Count > 300 && missing == 0,
                $"{near.Count} within 30 m, {missing} missing, {there.Count} built after {watch.Elapsed.TotalSeconds:F1} s more");
            yield return Wait(3f);
            var after = new FrameTimes();
            yield return Measure(after);
            Info($"[stream] 320 chairs: frame before {before.Average:F2} ms, with them {after.Average:F2} ms, longest {after.Longest:F1} ms");
            var second = new FrameTimes();
            yield return SecondFrames(second, 8f);
            Info($"[stream] 320 chairs, the slowest once-a-second frame, {second.Longest:F1} ms: {second.Spent}");
            Check("stream: with them the once-a-second frame is under 20 ms", second.Count >= 5 && second.Longest < 20f, $"{second.Count} of them, longest {second.Longest:F1} ms");
            yield return Shot("stream-320-chairs");
            yield return DeleteNewPieces();
            yield return Wait(2f);
            Check("stream: all 320 can be deleted again", NewRecords().Count == 0 && NewOnes().Count == 0, $"{NewRecords().Count} record(s), {NewOnes().Count} spawned");
        }

        private static Dictionary<ModWorldObject, string> BuiltShapes() => (Dictionary<ModWorldObject, string>)OverlayField("ShapeRecords").GetValue(null);

        private IEnumerator StreamReload()
        {
            var reached = new Outcome();
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            _store.Flush();
            var clean = CleanText();
            var records = BuiltShapes();
            try
            {
                UseFile(WithRecords(clean, WallsRound(_field, 2000)));
                yield return WaitFor(() => records.Count > 100, 20f);
                int halfway = records.Count;
                yield return ReloadWorld(reached);
                if (!reached.Ok) { Check("stream: the world reloads while shapes are loading", false); yield break; }
                yield return ReturnNew(reached);
                if (!reached.Ok) yield break;
                yield return WaitFor(() => records.Count >= 2000, 60f);
                yield return Wait(3f);
                int distinct = records.Values.Distinct().Count();
                Check("stream: left for the menu while loading and entered again, every shape is there once",
                    halfway < 2000 && records.Count == 2000 && distinct == 2000 && ShapeObjects() == 2000,
                    $"left at {halfway}; then {records.Count} built, {distinct} different, {ShapeObjects()} objects");
            }
            finally
            {
                UseFile(clean);
            }
        }

        private IEnumerator StreamHuge()
        {
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            var empty = new FrameTimes();
            yield return Measure(empty);
            _store.Flush();
            var clean = CleanText();
            try
            {
                // 2,000 round the open ground, the rest 12.5 m apart over the island.
                var records = WallsRound(_field, 2000);
                for (int i = 0; i < 48000; i++)
                    AddWall(records, 2000 + i, new Vector3((i % 219 - 109) * 12.5f, _field.y, (i / 219 - 109) * 12.5f));
                var text = WithRecords(clean, records);
                _store.Save(text);
                _store.Flush();
                StoreDo("UnloadNow");
                var watch = Stopwatch.StartNew();
                StoreDo("LoadNow");
                Info($"[stream] 50,000 records ({text.Length / 1000000.0:F1} MB): opened in {watch.Elapsed.TotalMilliseconds:F0} ms");
                yield return null;
                var built = BuiltShapes();
                Check("stream: 50,000 records are read", Overlay.ShapeCount == 50000, $"{Overlay.ShapeCount}");
                yield return Settled(built, 90f);
                var off = new FrameTimes();
                yield return Measure(off);
                // Only logged: the other 48,000 are all over the island, so shapes are built wherever one stands.
                Info($"[stream] frame far off from the 2,000: empty {empty.Average:F2} ms, with 50,000 records {off.Average:F2} ms, {built.Count} built here");

                float longest = 0f;
                Action watched = () => longest = Mathf.Max(longest, Time.unscaledDeltaTime * 1000f);
                yield return Watching(ReturnNew(reached), watched);
                if (!reached.Ok) yield break;
                Info($"[stream] travelling there: longest frame {longest:F0} ms, the game's own loading included");
                longest = 0f;
                int onArrival = built.Count;
                var sums = new double[((double[])Cost("Last")).Length];
                string slowest = "";
                int frames = 0, slow = 0, collections = 0;
                yield return Watching(Settled(built, 90f), () =>
                {
                    float ms = Time.unscaledDeltaTime * 1000f;
                    var last = (double[])Cost("Last");
                    for (int i = 0; i < sums.Length; i++) sums[i] += last[i];
                    collections += (int)Cost("LastCollections");
                    frames++;
                    if (ms >= 50f) slow++;
                    if (ms > longest)
                    {
                        longest = ms;
                        slowest = FrameSpent();
                    }
                });
                Info($"[stream] 50,000 records, the slowest frame while loading there, {longest:F1} ms: {slowest}");
                Info($"[stream] 50,000 records, all {frames} frames of it ({slow} of 50 ms or more, {collections} collections): MapOverlay {Steps(sums)} (ms in all)");
                if (built.Count - onArrival < 100)
                    Skip("stream: no frame over 50 ms while the shapes there load",
                        $"only {built.Count - onArrival} built after arriving; see the travelling longest frame");
                else Check("stream: no frame over 50 ms while the shapes there load", longest < 50f, $"longest {longest:F1} ms, {built.Count} built");
                var there = new FrameTimes();
                yield return Measure(there);
                Info($"[stream] among them: average {there.Average:F2} ms, longest {there.Longest:F1} ms, {built.Count} built");
                yield return Shot("stream-50000");

                // Saving off the main thread isn't built yet (step F), so this is only logged.
                var part = Parts().FirstOrDefault();
                longest = 0f;
                if (part != null) Overlay.SetColour(part, 1, "red");
                yield return Watching(Wait(5f), watched);
                Info($"[stream] one edit with 50,000 records: longest frame {longest:F0} ms");
                yield return LeaveNew(reached);
            }
            finally
            {
                UseFile(clean);
            }
        }

        // Until nothing new has been built for a while.
        private static IEnumerator Settled(Dictionary<ModWorldObject, string> built, float limit)
        {
            int count = -1;
            float last = Time.realtimeSinceStartup, t0 = last;
            while (Time.realtimeSinceStartup - last < 4f && Time.realtimeSinceStartup - t0 < limit)
            {
                if (built.Count != count) { count = built.Count; last = Time.realtimeSinceStartup; }
                yield return null;
            }
        }

        // Past ±1500 m there are no squares: a floor out over the sea, and a couch on it. Only with Playable Area Expansion.
        private IEnumerator StreamFar()
        {
            if (!PluginLoaded(AreaExpansion))
            {
                Skip("stream: past ±1500 m", "Playable Area Expansion isn't installed");
                yield break;
            }
            Skip("stream: a vehicle left on a platform past ±1500 m", "not written");
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            _store.Flush();
            var clean = CleanText();
            var floor = new Vector3(1700f, 6f, -1171.9f);
            try
            {
                var records = new StringBuilder();
                records.Append("{\"id\":\"st-far\",\"kind\":\"shape\",\"key\":\"floor\",\"name\":\"Floor\",\"pos\":[").Append(Numbers(floor.x, floor.y, floor.z))
                    .Append("],\"rot\":[0,0,0,1],\"size\":[8,0.25,8],\"colour\":\"brown\",\"group\":\"st-far\"},")
                    .Append("{\"id\":\"st-far-couch\",\"kind\":\"prop\",\"key\":\"").Append(PrefabOf("Couch 1"))
                    .Append("\",\"name\":\"").Append(NameNow("Couch 1")).Append("\",\"pos\":[").Append(Numbers(floor.x, floor.y + 0.05f, floor.z + 2f)).Append("],\"rot\":[0,0,0,1],\"physics\":false}");
                UseFile(WithRecords(clean, records));
                for (int visit = 1; visit <= 2; visit++)
                {
                    yield return Travel(floor.x, floor.z, () => floor, reached);
                    yield return WaitFor(() => NewOnes().Count == 1 && !NewOnes()[0].IsHeld, 45f);
                    yield return Wait(3f);
                    var couch = NewOnes().FirstOrDefault();
                    Check($"stream: past ±1500 m, visit {visit}: the platform and the couch are there",
                        reached.Ok && ShapeObjects() == 1 && couch != null && couch.GameObject.transform.position.y > floor.y - 0.1f, $"{ShapeState()}, {NewState()}");
                    if (visit == 1) yield return LeaveNew(reached);
                }
                yield return DeleteNewPieces();
            }
            finally
            {
                UseFile(clean);
            }
        }
    }
}
