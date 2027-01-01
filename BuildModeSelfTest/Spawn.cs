// The spawn point. Deaths are real (PlayerCharacter.Kill, and one drowning);
// the pads are put down through build mode or written into the file. Reflection takes the toolkit's offer away (test 13),
// reads what squares are kept loaded (8) and fakes a job (11).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.UI;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string BlockedSpawnLine = "Your spawn point is blocked.";
        private const string CantSpawnLine = "Your spawn point can't be used right now.";
        private const string FurnitureSkip = "furniture round it isn't there yet";
        private const float SpawnTime = 30f;   // a new character is there within this

        private string _spawnClean;            // the file without any shape
        private bool _siteOk;
        private Vector3 _site, _padAt, _near, _farPad;   // where players die; test 2's pad; 40 and 90 m from the site
        private float _padYaw;

        private sealed class Death
        {
            public PlayerController Pc;
            public int Old, New, Kept;
            public bool Came, Stayed;
            public float Seconds, Yaw;
            public Vector3 First, Hips;
            public readonly List<string> Feed = new List<string>();
            public int CantUse;               // the most "can't be used" lines on screen at once
            public Func<bool> Look;           // asked in the frame the new character is first seen
            public bool Saw;
        }

        // ------------------------------------------------------------------ the section

        private IEnumerator SpawnChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            var sky = SaveSky();
            try
            {
                _spawnClean = null;
                _siteOk = false;
                yield return Guard("spawn: the world, and a site by a bus stop", SpawnSite(), 400f);
                if (!_siteOk) yield break;
                yield return Guard("spawn 1: without a spawn point", SpawnControl(), 100f);
                yield return Guard("spawn 2: one put down through New", SpawnPlaced(), 200f);
                yield return Guard("spawn 3: the pause menu's Respawn", SpawnPause(), 100f);
                yield return Guard("spawn 13: without MapOverlay's offer", SpawnNoOffer(), 100f);
                yield return Guard("spawn 10: a world reload", SpawnReload(), 500f);
                yield return Guard("spawn 4: the nearer of two", SpawnTwoPads(), 200f);
                yield return Guard("spawn 5: two players die together", SpawnTwoPlayers(), 350f);
                yield return DropJoinedPlayers();
                yield return Guard("spawn L1: two quick deaths on a pad", SpawnQuickDeaths(), 200f);
                yield return Guard("spawn 6: a box on the pad", SpawnCovered(), 150f);
                yield return Guard("spawn 7: on a floor, and the floor gone", SpawnOnFloor(), 150f);
                yield return Guard("spawn 11: on a job", SpawnOnJob(), 100f);
                yield return Guard("spawn 8: a pad that isn't loaded", SpawnUnloaded(), 600f);
                yield return Guard("spawn B1: fixed furniture that isn't there yet", SpawnFurniture(), 450f);
                yield return Guard("spawn 12: drowning beside a deck", SpawnDrown(), 300f);
                yield return Guard("spawn 9: refused in deep water", SpawnRefusedWater(), 250f);
                yield return Guard("spawn 9: refused in the air and between walls", SpawnRefusedGround(), 200f);
                yield return Guard("spawn 9: refused on a mission spot", SpawnRefusedMission(), 250f);
                yield return Guard("spawn 14: the New list", SpawnList(), 250f);
                yield return DropJoinedPlayers();
                yield return Guard("spawn 14: pictures on grass", SpawnPictures(), 500f);
            }
            finally
            {
                ModWorldObjects.Appeared -= count;
                _probeCamera?.Stop();
                _probeCamera = null;
                var p = Player(0);
                if (p != null)
                {
                    BuildMode.CameraOf(p)?.Stop();
                    KitProbe.Window(p)?.Close();
                }
                if (_spawnClean != null) UseFile(_spawnClean);
                RestoreSky(sky);
            }
        }

        private IEnumerator SpawnSite()
        {
            ComputeMask();
            yield return Home();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            _file = StorePath();
            yield return DeleteNewPieces();
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            _store.Flush();
            Check("spawn: starts with a character and no building part", character.Ok && Overlay.ShapeCount == 0, $"character {character.Ok}, {ShapeState()}");
            if (!character.Ok || Overlay.ShapeCount != 0) yield break;
            _spawnClean = CleanText();
            Check("spawn: the game's respawn place can be changed", ModPlayerRespawns.Available);

            var stops = Stops();
            if (stops.Count == 0) { Check("spawn: a bus stop is loaded near the couch house", false); yield break; }
            var stop = stops.OrderBy(s => Vector3.Distance(s, CouchAt)).First();
            var there = new Outcome();
            yield return Travel(stop.x, stop.z, () => Ground(stop.x, stop.z), there);
            yield return Wait(3f);
            var site = FreeGround(stop, 8f, 25f, at => true);
            Vector3? pad = null, near = null, far = null;
            if (site != null)
            {
                float toStop = ToStop(site.Value);
                Func<Vector3, bool> clearOfStops = at => ToStop(at) > 10f;
                pad = FreeGround(site.Value, 56f, 66f, at => clearOfStops(at) && Vector3.Distance(at, site.Value) > toStop + 10f);
                near = FreeGround(site.Value, 36f, 44f, at => clearOfStops(at) && Vector3.Distance(at, site.Value) > toStop + 8f
                    && (pad == null || Vector3.Distance(at, pad.Value) > 8f));
                far = FreeGround(site.Value, 84f, 96f, clearOfStops);
            }
            _siteOk = site != null && pad != null && near != null && far != null;
            Check("spawn: there are free places for the deaths and three pads", _siteOk,
                $"bus stop {stop:F1}, site {Place(site)}, pad {Place(pad)}, near {Place(near)}, far {Place(far)}");
            if (!_siteOk) yield break;
            _site = site.Value;
            _padAt = pad.Value;
            _near = near.Value;
            _farPad = far.Value;
            Info($"[spawn] site {_site:F1} ({ToStop(_site):F0} m from a bus stop), pad {Vector3.Distance(_site, _padAt):F0} m, "
                + $"near {Vector3.Distance(_site, _near):F0} m, far {Vector3.Distance(_site, _farPad):F0} m");
        }

        // ------------------------------------------------------------------ helpers

        private static string Place(Vector3? at) => at == null ? "none" : at.Value.ToString("F1");

        /// <summary>The loaded bus stops' places.</summary>
        private static List<Vector3> Stops() =>
            UnityEngine.Object.FindObjectsOfType<BusStop>()
                .Select(s => s.GetSpawnPoint()).Where(s => s != null)
                .Select(s => s.GetSpawnTransform().position).ToList();

        private static float ToStop(Vector3 at)
        {
            var stops = Stops();
            return stops.Count == 0 ? float.MaxValue : stops.Min(s => Vector3.Distance(s, at));
        }

        /// <summary>Level open ground for a pad, between these distances of a place.</summary>
        private static Vector3? FreeGround(Vector3 round, float least, float most, Func<Vector3, bool> also)
        {
            for (float r = least; r <= most; r += 2f)
                for (int a = 0; a < 360; a += 15)
                {
                    var p = round + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    var ground = Ground(p.x, p.z);
                    if (ground == null || Mathf.Abs(ground.Value.y - round.y) > 5f) continue;
                    var g = ground.Value;
                    bool level = true;
                    foreach (var corner in new[] { new Vector3(1.6f, 0f, 1.6f), new Vector3(-1.6f, 0f, 1.6f), new Vector3(1.6f, 0f, -1.6f), new Vector3(-1.6f, 0f, -1.6f) })
                    {
                        var floor = Physics.RaycastAll(g + corner + Vector3.up * 2f, Vector3.down, 4f, _mask, QueryTriggerInteraction.Ignore)
                            .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                        if (floor.Count == 0 || Mathf.Abs(floor[0].point.y - g.y) > 0.2f) { level = false; break; }
                    }
                    if (!level || !(ModWorld.WaterDepth(g) <= 0f)) continue;
                    if (Physics.OverlapBox(g + Vector3.up * 1.8f, new Vector3(2.2f, 1.5f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                            .Any(c => !Ignored(c))) continue;
                    if (also(g)) return g;
                }
            return null;
        }

        private static string SpawnRecord(string id, Vector3 pos, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            return "{\"id\":\"" + id + "\",\"kind\":\"shape\",\"key\":\"spawn\",\"name\":\"Spawn point\",\"pos\":[" + Numbers(pos.x, pos.y, pos.z)
                + "],\"rot\":[" + Numbers(q.x, q.y, q.z, q.w) + "],\"size\":[3,2.4,3],\"colour\":\"green\",\"group\":\"" + id + "\"}";
        }

        private static string FloorRecord(string id, Vector3 pos) =>
            "{\"id\":\"" + id + "\",\"kind\":\"shape\",\"key\":\"floor\",\"name\":\"Floor\",\"pos\":[" + Numbers(pos.x, pos.y, pos.z)
            + "],\"rot\":[0,0,0,1],\"size\":[4,0.25,4],\"colour\":\"brown\",\"group\":\"" + id + "\"}";

        /// <summary>The file with exactly these shapes, built. They must be near a player.</summary>
        private IEnumerator OnlyShapes(params string[] records)
        {
            UseFile(records.Length == 0 ? _spawnClean : WithRecords(_spawnClean, new StringBuilder(string.Join(",", records))));
            var built = new Outcome();
            yield return Until(() => Overlay.ShapeCount == records.Length && Parts().Count == records.Length, 30f, built);
            if (!built.Ok) Check("spawn: the shapes written into the file are built", false, $"{records.Length} written, {ShapeState()}");
            yield return Wait(1f);
        }

        private static ModWorldObject PadNear(Vector3 at) =>
            Parts().Where(o => Overlay.NameOf(o) == Overlay.ShapeName(BuildMode.SpawnKey))
                .OrderBy(o => Vector3.Distance(o.GameObject.transform.position, at)).FirstOrDefault();

        private IEnumerator StandAt(Vector3 at)
        {
            yield return EndCamera();
            BuildMode.CameraOf(Player(0))?.Stop();
            KitProbe.Window(Player(0))?.Close();
            ModMenu.Close(Player(0));
            var there = new Outcome();
            yield return WaitCharacter(LocalPc(), there, 60f);
            if (Vector3.Distance(LocalPc().GetPlayerTransform().position, at) > 150f) yield return Travel(at.x, at.z, () => at, there);
            yield return StandUp(LocalPc(), at, at + Vector3.forward);
        }

        private static int CharacterId(PlayerController pc)
        {
            var c = pc ? pc.GetPlayerCharacter() : null;
            return c != null ? c.gameObject.GetInstanceID() : 0;
        }

        private static Death Expect(PlayerController pc) => new Death { Pc = pc, Old = CharacterId(pc) };

        private static IList ToolkitList(string name) =>
            (IList)typeof(ModPlayerRespawns).Assembly.GetType("ModdingToolkit.RespawnFeature").GetField(name, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

        /// <summary>Until each has a new character, or the time is up, and 3 s more.</summary>
        private static IEnumerator Await(float limit, params Death[] all)
        {
            float t0 = Time.realtimeSinceStartup, settled = -1f;
            while (true)
            {
                float now = Time.realtimeSinceStartup;
                foreach (var d in all)
                {
                    foreach (var line in NotifyFeed(d.Pc))
                        if (!d.Feed.Contains(line)) d.Feed.Add(line);
                    d.CantUse = Math.Max(d.CantUse, NotifyFeed(d.Pc).Count(l => l == CantSpawnLine));
                    d.Kept = Math.Max(d.Kept, ToolkitList("Squares").Count);
                    if (d.Came || !HasCharacter(d.Pc) || CharacterId(d.Pc) == d.Old) continue;
                    d.Came = true;
                    d.New = CharacterId(d.Pc);
                    d.Seconds = now - t0;
                    d.First = d.Pc.GetPlayerTransform().position;
                    d.Saw = d.Look != null && d.Look();
                }
                if (settled < 0f && (all.All(d => d.Came) || now - t0 > limit)) settled = now;
                if (settled >= 0f && now - settled >= 3f) break;
                yield return null;
            }
            foreach (var d in all)
            {
                d.Stayed = d.Came && HasCharacter(d.Pc) && CharacterId(d.Pc) == d.New;
                if (!d.Stayed) continue;
                d.Hips = d.Pc.GetPlayerTransform().position;
                d.Yaw = Yaw(Flat(d.Pc.GetPlayerCharacter().GetPlayerForward()));
            }
        }

        private static IEnumerator Die(Death d)
        {
            d.Pc.GetPlayerCharacter().Kill(2f);
            yield return Await(SpawnTime, d);
        }

        private static bool OnPad(Vector3 hips, Vector3 pad)
        {
            float up = hips.y - pad.y;
            return new Vector2(hips.x - pad.x, hips.z - pad.z).magnitude <= 2f && up >= 0.2f && up <= 1.3f;
        }

        private static bool AtPad(Death d, Vector3 pad) => d.Stayed && d.Seconds <= SpawnTime && OnPad(d.First, pad) && OnPad(d.Hips, pad);

        private static bool AtStop(Death d) => d.Stayed && d.Seconds <= SpawnTime && Stops().Any(s => Vector3.Distance(s, d.Hips) <= 5f);

        private static string Came(Death d, Vector3? pad, LogCapture log = null)
        {
            string said = log == null ? "" : string.Join(" // ", log.Lines.Where(l => l.Contains("[respawn]") || l.Contains("Spawn point at")).ToArray());
            return $"new character {d.Came} after {d.Seconds:F1} s, still there {d.Stayed}, hips {d.First:F1} then {d.Hips:F1}, facing {d.Yaw:F0}, "
                + (pad == null ? "" : $"pad {pad.Value:F1} ({Vector3.Distance(d.Hips, pad.Value):F1} m), ") + $"bus stop {ToStop(d.Hips):F1} m, "
                + $"feed [{string.Join(" | ", d.Feed.ToArray())}]{(said.Length == 0 ? "" : ", " + said)}";
        }

        // ------------------------------------------------------------------ 1, 2, 3, 13, 10

        private IEnumerator SpawnControl()
        {
            yield return OnlyShapes();
            yield return StandAt(_site);
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check("spawn 1: with no spawn point a death ends at a bus stop", AtStop(d), Came(d, null, log));
            }
        }

        private IEnumerator SpawnPlaced()
        {
            yield return OnlyShapes();
            var p = Player(0);
            var stand = FreeGround(_padAt, 3.5f, 5.5f, at => true) ?? OnGround(_padAt + Vector3.back * 5f);
            yield return StandAt(stand);
            var begun = new Outcome();
            yield return OverField(stand, begun);
            if (!begun.Ok) yield break;
            var got = new Outcome();
            yield return TakeNew(p, Overlay.ShapeName(BuildMode.SpawnKey), got);
            if (BuildMode.HeldBy(p) == null) { Check("spawn 2: a spawn point is taken from New", false, ShapeState()); yield break; }
            yield return PutNew(p, _padAt);
            yield return Wait(1f);
            var pad = PadNear(_padAt);
            var feed = NotifyFeed(LocalPc());
            bool down = BuildMode.HeldBy(p) == null && pad != null && ShapeRecs().Count(r => r.Key == BuildMode.SpawnKey) == 1;
            Check("spawn 2: it's put down through New, and the feed says what it's for", down && feed.Contains(BuildMode.SpawnPutLine),
                $"held {Named(BuildMode.HeldBy(p))}, shows '{NotifyText(LocalPc(), "Upper center")}', feed [{string.Join(" | ", feed.ToArray())}], {ShapeState()}");
            if (!down) { yield return Tap(p, ModFlyButton.Back); yield break; }
            _padAt = pad.GameObject.transform.position;
            _padYaw = pad.GameObject.transform.eulerAngles.y;
            yield return PlacedAgain("spawn 2", "spawn-came-back");
        }

        /// <summary>Dies at the site: at test 2's pad, facing its arrow.</summary>
        private IEnumerator PlacedAgain(string test, string shot)
        {
            yield return StandAt(_site);
            float toPad = Vector3.Distance(_site, _padAt), toStop = ToStop(_site);
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check($"{test}: a death comes back on the pad, though a bus stop is nearer",
                    toStop < toPad && AtPad(d, _padAt), $"pad {toPad:F0} m, bus stop {toStop:F0} m; {Came(d, _padAt, log)}");
                float off = Mathf.Abs(Mathf.DeltaAngle(d.Yaw, _padYaw));
                Check($"{test}: facing the way the arrow points", d.Stayed && off <= 20f, $"facing {d.Yaw:F0}, arrow {_padYaw:F0}, {off:F0} deg off");
            }
            if (shot != null) yield return Shot(shot);
        }

        private IEnumerator SpawnPause()
        {
            var pad = PadNear(_padAt);
            if (pad == null) { Check("spawn 3: test 2's pad is there", false, ShapeState()); yield break; }
            var beside = FreeGround(_padAt, 4f, 8f, at => true) ?? OnGround(_padAt + Vector3.right * 4f);
            yield return StandAt(beside);
            var menu = UnitySingleton<UIPauseMenuCanvas>.Instance;
            if (menu == null) { Check("spawn 3: the game has a pause menu", false); yield break; }
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                menu.ShowPauseMenu(LocalPc());
                yield return Wait(1f);
                menu.OnRespawnButtonClicked();
                yield return Await(SpawnTime, d);
                Check("spawn 3: the pause menu's Respawn next to the pad goes to a bus stop", AtStop(d) && !OnPad(d.Hips, _padAt), Came(d, _padAt, log));
            }
        }

        private IEnumerator SpawnNoOffer()
        {
            var pad = PadNear(_padAt);
            if (pad == null) { Check("spawn 13: test 2's pad is there", false, ShapeState()); yield break; }
            var offers = ToolkitList("Offers");
            var taken = offers.Cast<IDisposable>().ToList();
            Check("spawn 13: there is an offer to take away", taken.Count > 0, $"{taken.Count} offer(s)");
            if (taken.Count == 0) yield break;
            try
            {
                foreach (var o in taken) o.Dispose();
                yield return StandAt(_site);
                var d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(d);
                    Check("spawn 13: with the offer disposed the same death ends at a bus stop", offers.Count == 0 && AtStop(d) && !OnPad(d.Hips, _padAt), Came(d, _padAt, log));
                }
            }
            finally
            {
                foreach (var o in taken)
                    if (!offers.Contains(o)) offers.Add(o);
            }
        }

        private IEnumerator SpawnReload()
        {
            if (PadNear(_padAt) == null) { Check("spawn 10: test 2's pad is there", false, ShapeState()); yield break; }
            yield return EndCamera();
            var reached = new Outcome();
            yield return ReloadWorld(reached);
            if (!reached.Ok) { Check("spawn 10: the world reloads", false); yield break; }
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            ComputeMask();
            yield return Travel(_site.x, _site.z, () => _site, reached);
            var built = new Outcome();
            yield return Until(() => PadNear(_padAt) != null, 30f, built);
            var pad = PadNear(_padAt);
            Check("spawn 10: after a world reload the pad is there, where it was",
                built.Ok && Vector3.Distance(pad.GameObject.transform.position, _padAt) < 0.05f
                    && Mathf.Abs(Mathf.DeltaAngle(pad.GameObject.transform.eulerAngles.y, _padYaw)) < 1f, ShapeState());
            if (!built.Ok) yield break;
            yield return Wait(3f);
            yield return PlacedAgain("spawn 10", null);
        }

        // ------------------------------------------------------------------ 4, 5, 6, 7

        private IEnumerator SpawnTwoPads()
        {
            yield return StandAt(_site);
            yield return OnlyShapes(SpawnRecord("st-near", _near, 90f), SpawnRecord("st-far", _farPad, 180f));
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check("spawn 4: of two pads the nearer one is used", AtPad(d, _near), Came(d, _near, log));
            }
            var pad = PadNear(_near);
            bool deleted = pad != null && Overlay.Delete(pad);
            yield return Wait(1f);
            yield return StandAt(_site);
            d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check("spawn 4: with the nearer one deleted, the other", deleted && Overlay.ShapeCount == 1 && AtPad(d, _farPad), $"deleted {deleted}, {Came(d, _farPad, log)}");
            }
        }

        private IEnumerator SpawnTwoPlayers()
        {
            yield return StandAt(_site);
            yield return OnlyShapes(SpawnRecord("st-near", _near, 0f));
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("spawn 5: a second local player joins and has a character", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var pc2 = LastJoined;
            yield return StandUp(pc2, OnGround(_site + Vector3.right * 1.5f), _site);
            var one = Expect(LocalPc());
            var two = Expect(pc2);
            using (var log = new LogCapture(true))
            {
                one.Pc.GetPlayerCharacter().Kill(2f);
                two.Pc.GetPlayerCharacter().Kill(2f);
                yield return Await(SpawnTime, one, two);
                float apart = Vector2.Distance(new Vector2(one.Hips.x, one.Hips.z), new Vector2(two.Hips.x, two.Hips.z));
                Check("spawn 5: two who die in the same frame both come back on the pad, 1 m apart or more",
                    AtPad(one, _near) && AtPad(two, _near) && apart >= 1f, $"{apart:F2} m apart; 1: {Came(one, _near)}; 2: {Came(two, _near, log)}");
            }

            // B5: two pads lying on each other, each player nearest another one.
            yield return Wait(4f);
            yield return OnlyShapes(SpawnRecord("st-over-a", _near + Vector3.left * 0.1f, 0f), SpawnRecord("st-over-b", _near + Vector3.right * 0.1f, 0f));
            yield return StandUp(LocalPc(), OnGround(_near + Vector3.left * 3f), _near);
            yield return StandUp(pc2, OnGround(_near + Vector3.right * 3f), _near);
            one = Expect(LocalPc());
            two = Expect(pc2);
            using (var log = new LogCapture(true))
            {
                one.Pc.GetPlayerCharacter().Kill(2f);
                two.Pc.GetPlayerCharacter().Kill(2f);
                yield return Await(SpawnTime, one, two);
                float apart = Vector2.Distance(new Vector2(one.First.x, one.First.z), new Vector2(two.First.x, two.First.z));
                Check("spawn 5: on two pads lying on each other they don't come back in the same place",
                    AtPad(one, _near) && AtPad(two, _near) && apart >= 0.9f, $"{apart:F2} m apart; 1: {Came(one, _near)}; 2: {Came(two, _near, log)}");
            }
        }

        // Deaths one after another, each as soon as the last character has stood 3 s.
        private IEnumerator SpawnQuickDeaths()
        {
            yield return StandAt(_site);
            yield return OnlyShapes(SpawnRecord("st-quick", _near, 0f));
            var all = new List<Death>();
            var said = new List<string>();
            var times = new List<float>();
            using (var log = new LogCapture(true))
            {
                for (int i = 0; i < 4; i++)
                {
                    if (i == 3) yield return WaitFor(() => !NotifyFeed(LocalPc()).Contains(CantSpawnLine), 20f);
                    var there = new Outcome();
                    yield return WaitCharacter(LocalPc(), there, 30f);
                    var d = Expect(LocalPc());
                    times.Add(Time.realtimeSinceStartup);
                    yield return Die(d);
                    all.Add(d);
                    said.Add($"death {i + 1}: {Came(d, _near)}");
                }
                string told = $"deaths {times[1] - times[0]:F1} and {times[2] - times[1]:F1} s apart; " + string.Join("; ", said.ToArray());
                Check("spawn L1: a death, and one quick death after it, come back on the pad", AtPad(all[0], _near) && AtPad(all[1], _near), told);
                Check("spawn L1: after two quick deaths in a row the pad is left out, and the feed says so",
                    all[2].Stayed && !OnPad(all[2].First, _near) && all[2].CantUse == 1 && log.Lines.Any(l => l.Contains("died twice right after")), told);
                Check("spawn L1: only once: the next death comes back on it", AtPad(all[3], _near), told);
            }
        }

        private IEnumerator SpawnCovered()
        {
            yield return StandAt(_site);
            yield return OnlyShapes(SpawnRecord("st-near", _near, 0f));
            GameObject box = null;
            try
            {
                box = new GameObject("ST spawn box");
                box.transform.position = _near + Vector3.up * 1.2f;
                box.AddComponent<BoxCollider>().size = new Vector3(3.4f, 1.6f, 3.4f);
                box.AddComponent<Rigidbody>().isKinematic = true;
                var d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(d);
                    Check("spawn 6: with a box over the whole pad it's a bus stop, and the feed says why",
                        AtStop(d) && d.Feed.Contains(BlockedSpawnLine) && !d.Feed.Contains(CantSpawnLine), Came(d, _near, log));
                }
                UnityEngine.Object.Destroy(box);
                box = null;
                yield return StandAt(_site);
                d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(d);
                    Check("spawn 6: with the box gone it's the pad again", AtPad(d, _near), Came(d, _near, log));
                }
            }
            finally
            {
                if (box != null) UnityEngine.Object.Destroy(box);
            }
        }

        private IEnumerator SpawnOnFloor()
        {
            var up = _near + Vector3.up * 5f;
            yield return StandAt(_site);
            yield return OnlyShapes(FloorRecord("st-floor", up), SpawnRecord("st-up", up, 0f));
            yield return Look("spawn", up + new Vector3(4f, 3.5f, 6f), up, 2f);
            yield return Picture("spawn-pad-on-floor");
            yield return StandAt(_site);
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check("spawn 7: a pad on a floor 5 m up is used", AtPad(d, up), Came(d, up, log));
            }
            yield return StandAt(_site);
            var floor = PartOf("Floor");
            bool deleted = floor != null && Overlay.Delete(floor);
            yield return Wait(1f);
            d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                Check("spawn 7: with the floor deleted it's a bus stop", deleted && Overlay.ShapeCount == 1 && AtStop(d), $"deleted {deleted}, {Came(d, up, log)}");
                Check("spawn 7: and the feed says once that the spawn point can't be used", d.CantUse == 1, $"{d.CantUse} line(s), {Came(d, up)}");
            }
        }

        // ------------------------------------------------------------------ 11, 8, 12

        private IEnumerator SpawnOnJob()
        {
            yield return StandAt(_site);
            yield return OnlyShapes(SpawnRecord("st-near", _near, 0f));
            var employment = LocalPc().GetPlayerControllerEmployment();
            string why = null;
            bool set = false;
            try
            {
                var job = Resources.FindObjectsOfTypeAll<JobMission>().FirstOrDefault();
                if (employment == null) why = "the player has no employment";
                else if (job == null) why = "no job mission is loaded to fake one with";
                else if (employment.IsAlreadyOnAJob()) why = "the player is already on a job";
                else
                {
                    employment.activeJob = job;
                    set = employment.IsAlreadyOnAJob();
                    if (!set) why = "setting activeJob doesn't make the game say there's a job";
                }
            }
            catch (Exception e) { why = "activeJob can't be set: " + e.GetType().Name + ": " + e.Message; }
            if (!set) { Skip("spawn 11: on a job it's a bus stop", why); yield break; }
            try
            {
                var d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(d);
                    Check("spawn 11: on a job it's a bus stop", AtStop(d), Came(d, _near, log));
                }
            }
            finally
            {
                employment.activeJob = null;
            }
        }

        private static int _respawnAsked;
        private static Vector2Int _padSquare;
        private static bool _padLoaded;

        private static void SpawnAsked()
        {
            _respawnAsked++;
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            _padLoaded = world != null && world.IsSceneChunkLoaded(_padSquare);
        }

        private static Vector3 _padHere;
        private static float _padAway, _gameAway;   // from the body to the pad, and to the game's own choice

        // Before the toolkit's postfix changes the answer.
        private static void SpawnGameChoice(PlayerController __0, PlayerCharacterSpawnPoint __result)
        {
            var body = __0.GetPlayerCharacter().GetPlayerPosition();
            _padAway = Vector3.Distance(body, _padHere);
            _gameAway = __result != null ? Vector3.Distance(body, __result.GetSpawnTransform().position) : float.MaxValue;
        }

        private static int GameKept() => UnityEngine.Object.FindObjectOfType<WorldManager>().keepChunksLoaded.Count;

        private IEnumerator SpawnUnloaded()
        {
            yield return EndCamera();
            var reached = new Outcome();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
            yield return Wait(3f);
            var ground = reached.Ok ? FreeGround(Ground(Far.x, Far.y) ?? Vector3.zero, 6f, 40f, at => true) : null;
            if (ground == null) { Check("spawn 8: the open field has a free place", false, reached.Detail); yield break; }
            var pad = ground.Value;
            yield return OnlyShapes(SpawnRecord("st-field", pad, 0f));
            _padSquare = WorldManager.WorldToChunkSpace(pad);
            yield return GoHome(reached);
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            var gone = new Outcome();
            yield return Until(() => !world.IsSceneChunkLoaded(_padSquare), 90f, gone);
            Check("spawn 8: 700 m and more away, the pad's square is unloaded", gone.Ok && Vector3.Distance(LocalPc().GetPlayerTransform().position, pad) > 700f,
                $"square {_padSquare}, unloaded {gone.Ok}, {Vector3.Distance(LocalPc().GetPlayerTransform().position, pad):F0} m away");
            if (!gone.Ok) yield break;

            var from = pad + Flat(CouchAt - pad) * 240f;
            from.y = Mathf.Max(pad.y, SeaFloor(from.x, from.z) ?? pad.y) + 3f;
            var there = new Outcome();
            yield return WaitCharacter(LocalPc(), there, 60f);
            var harmony = new Harmony("cwan.buildmodeselftest.spawnasked");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(FreemodeGamemode), "GetPlayerRespawnPoint", new[] { typeof(PlayerController) }),
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(SpawnAsked)) { priority = Priority.Last });
                _respawnAsked = 0;
                LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(from, Quaternion.identity, true);
                yield return Frames(3);
                int kept = GameKept();
                bool loadedBefore = world.IsSceneChunkLoaded(_padSquare);
                var d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(d);
                    bool pads = AtPad(d, pad), stops = AtStop(d);
                    Info($"[spawn] unloaded pad: {(pads ? "at the pad" : stops ? "at a bus stop" : "at neither")}; square loaded before the death {loadedBefore}, "
                        + $"when the game asked {_padLoaded} (asked {_respawnAsked} time(s))");
                    Check("spawn 8: dying 240 m from an unloaded pad ends at the pad or at a bus stop", pads || stops, Came(d, pad, log));
                    float? terrain = d.Stayed ? SeaFloor(d.Hips.x, d.Hips.z) : null;
                    Check("spawn 8: and not under the ground, nor still falling",
                        d.Stayed && terrain != null && d.Hips.y > terrain.Value - 0.1f && d.First.y - d.Hips.y < 1f, $"hips {d.First:F1} then {d.Hips:F1}, ground {terrain}");
                    Check("spawn 8: the pad's square was asked for at the death", d.Kept > 0, $"{d.Kept} square(s) kept at most");
                }
                yield return Wait(22f);   // the longest the toolkit keeps one
                Check("spawn 8: afterwards the kept squares are as before", ToolkitList("Squares").Count == 0 && GameKept() == kept,
                    $"toolkit {ToolkitList("Squares").Count}, game {GameKept()}, before {kept}");

                // B2: a pad on land 400 m off counts when the game's own place is farther, and its ground is asked for.
                harmony.Patch(AccessTools.Method(typeof(FreemodeGamemode), "GetPlayerRespawnPoint", new[] { typeof(PlayerController) }),
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(SpawnGameChoice)) { priority = Priority.First });
                _padHere = pad;
                var side = Flat(CouchAt - pad);
                bool tried = false;
                for (int turn = 0; turn < 360 && !tried; turn += 45)
                {
                    yield return GoHome(reached);
                    yield return Until(() => !world.IsSceneChunkLoaded(_padSquare), 90f, gone);
                    if (!gone.Ok) break;
                    var off = pad + Quaternion.Euler(0f, turn, 0f) * side * 400f;
                    off.y = Mathf.Max(pad.y, SeaFloor(off.x, off.z) ?? pad.y) + 3f;
                    yield return WaitCharacter(LocalPc(), there, 60f);
                    LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(off, Quaternion.identity, true);
                    yield return Frames(3);
                    _gameAway = _padAway = 0f;
                    var d2 = Expect(LocalPc());
                    using (var log = new LogCapture(true))
                    {
                        d2.Pc.GetPlayerCharacter().Kill(8f);   // long enough for the square to load
                        yield return Await(SpawnTime, d2);
                        // Only a death where the game's own place was the farther one says anything.
                        if (_padAway > 300f && _gameAway > _padAway)
                        {
                            tried = true;
                            Check("spawn B2: a pad on land 400 m off, nearer than the game's place, is used",
                                AtPad(d2, pad) && d2.Kept > 0, $"pad {_padAway:F0} m, game's place {_gameAway:F0} m, {d2.Kept} square(s) kept; {Came(d2, pad, log)}");
                        }
                    }
                    yield return Wait(22f);
                }
                if (!tried) Skip("spawn B2: a pad on land 400 m off is used", "every way tried had a place of the game's nearer than the pad, or the square stayed loaded");
            }
            finally
            {
                harmony.UnpatchSelf();
            }
        }

        // B1: the couch fixed where it stands, a pad on a floor of ours 2 m from it. The floor is built in the game's call,
        // the couch is not there until its square is.
        private IEnumerator SpawnFurniture()
        {
            yield return EndCamera();
            yield return OnlyShapes();
            var reached = new Outcome();
            yield return GoHome(reached);
            var found = new Outcome();
            yield return Until(() => Couch() != null, 30f, found);
            var couch = Couch();
            if (!reached.Ok || couch == null || !Overlay.Fix(couch))
            {
                Check("spawn B1: the couch is fixed where it stands", false, $"reached {reached.Ok}, couch {couch != null}, {Statuses()}");
                yield break;
            }
            _store.Flush();
            var couchAt = couch.GameObject.transform.position;
            var pad = couchAt + new Vector3(0f, 0.1f, 2f);
            UseFile(WithRecords(CleanText(), new StringBuilder(FloorRecord("st-couch-floor", pad) + "," + SpawnRecord("st-couch", pad, 0f))));
            var built = new Outcome();
            yield return Until(() => Parts().Count == 2, 30f, built);
            yield return Wait(3f);
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            var square = WorldManager.WorldToChunkSpace(couchAt);
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
            var gone = new Outcome();
            yield return Until(() => !world.IsSceneChunkLoaded(square), 90f, gone);
            if (!built.Ok || !reached.Ok || !gone.Ok)
            {
                Check("spawn B1: the pad is built, and the couch's square is unloaded far off", false, $"built {built.Ok}, far {reached.Ok}, unloaded {gone.Ok}, {ShapeState()}");
                yield break;
            }

            var from = pad + Flat(new Vector3(Far.x, pad.y, Far.y) - pad) * 240f;
            from.y = Mathf.Max(pad.y, SeaFloor(from.x, from.z) ?? pad.y) + 3f;
            var there = new Outcome();
            yield return WaitCharacter(LocalPc(), there, 60f);
            yield return WaitFor(() => !NotifyFeed(LocalPc()).Contains(CantSpawnLine), 20f);
            LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(from, Quaternion.identity, true);
            yield return Frames(3);
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                d.Pc.GetPlayerCharacter().Kill(0f);   // at once, so the couch can't have come
                yield return Await(SpawnTime, d);
                Check("spawn B1: with the fixed couch not there yet, the pad beside it isn't used, and the feed says so",
                    d.Stayed && !OnPad(d.First, pad) && d.CantUse == 1 && log.Lines.Any(l => l.Contains(FurnitureSkip)), Came(d, pad, log));
            }

            yield return GoHome(reached);
            yield return Until(() => Couch() != null && Couch().IsFixed && Parts().Count == 2, 30f, there);
            if (!there.Ok) { Check("spawn B1: back by the couch, it and the pad are there", false, $"{Statuses()}, {ShapeState()}"); yield break; }
            yield return WaitCharacter(LocalPc(), there, 60f);
            yield return Wait(3f);
            d = Expect(LocalPc());
            d.Look = () => Couch() != null && Couch().IsFixed;
            using (var log = new LogCapture(true))
            {
                yield return Die(d);
                var inside = Physics.OverlapCapsule(d.First, d.First + Vector3.up * 0.6f, 0.2f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => Couch() != null && c.transform.IsChildOf(Couch().GameObject.transform)).ToList();
                Check("spawn B1: with the couch there, the character comes back clear of it", d.Stayed && d.Saw && inside.Count == 0,
                    $"couch there {d.Saw}, {inside.Count} of its colliders in the character, on the pad {OnPad(d.First, pad)}; {Came(d, pad, log)}");
            }
        }

        /// <summary>
        /// Four floors over deep sea (top at DeckTop, 8 x 8 m together), player 1 on them. Null middle in the result when
        /// there's no place for it. The player is taken to land first: rewriting the file takes away any deck they stand on,
        /// they drown and come back far off, and there only the floors near that place stay built.
        /// </summary>
        private IEnumerator SeaDeck(List<GameObject> legs, bool withPad, Action<Vector3?> done)
        {
            yield return StandAt(_site);
            foreach (var s in SeaCandidates())
            {
                var middle = new Vector3(s.x, DeckTop, s.y);
                var records = new List<string>();
                foreach (float x in new[] { -2f, 2f })
                    foreach (float z in new[] { -2f, 2f }) records.Add(FloorRecord($"st-deck{records.Count}", middle + new Vector3(x, 0f, z)));
                if (withPad) records.Add(SpawnRecord("st-sea", middle, 0f));
                UseFile(WithRecords(_spawnClean, new StringBuilder(string.Join(",", records.ToArray()))));
                var stand = middle + new Vector3(-3f, 0.05f, -3f);
                var there = new Outcome();
                yield return Travel(s.x, s.y, () => OverSea(s) ? stand : (Vector3?)null, there);
                if (!there.Ok) { Info($"[spawn] {s:F0} isn't all sea, trying another place"); continue; }
                var built = new Outcome();
                yield return Until(() => Parts().Count == records.Count, 30f, built);
                var character = new Outcome();
                yield return WaitCharacter(LocalPc(), character, 60f);
                if (!built.Ok || !character.Ok)
                {
                    Check("spawn: the deck over the sea is built", false, $"character {character.Ok}, {ShapeState()}; {MissingFloors(middle)}");
                    break;
                }
                foreach (float x in new[] { -3.5f, 3.5f })
                    foreach (float z in new[] { -3.5f, 3.5f })
                    {
                        var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        leg.name = "ST deck leg";
                        leg.transform.position = middle + new Vector3(x, -4f, z);
                        leg.transform.localScale = new Vector3(0.5f, 7.4f, 0.5f);
                        legs.Add(leg);
                    }
                yield return StandUp(LocalPc(), stand, middle);
                done(middle);
                yield break;
            }
            done(null);
        }

        // Which of SeaDeck's four floors aren't built, and how far the player is from each: shapes follow the players.
        private string MissingFloors(Vector3 middle)
        {
            var ids = new HashSet<string>(Parts().Select(RecordIdOf));
            var player = LocalPc().GetPlayerTransform();
            var missing = new List<string>();
            int i = 0;
            foreach (float x in new[] { -2f, 2f })
                foreach (float z in new[] { -2f, 2f })
                {
                    string id = $"st-deck{i++}";
                    var at = middle + new Vector3(x, 0f, z);
                    if (ids.Contains(id)) continue;
                    string far = player == null ? "there is no player"
                        : $"the player at {player.position:F0} is {Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(at.x, at.z)):F0} m away along the ground";
                    missing.Add($"{id} at {at:F0} isn't built: {far}");
                }
            return missing.Count == 0 ? "every floor is there now" : string.Join("; ", missing.ToArray());
        }

        private IEnumerator SpawnDrown()
        {
            var legs = new List<GameObject>();
            try
            {
                Vector3? deck = null;
                yield return SeaDeck(legs, true, at => deck = at);
                if (deck == null) { Check("spawn 12: there is a deck over deep sea", false, ShapeState()); yield break; }
                var middle = deck.Value;
                yield return Wait(2f);
                var d = Expect(LocalPc());
                var chr = LocalPc().GetPlayerCharacter();
                using (var log = new LogCapture(true))
                {
                    chr.GetRagdollController().Wakeup(true);
                    chr.SetPlayerPositionAndRotation(new Vector3(middle.x, 4.5f, middle.z - 9f), Quaternion.identity, true);
                    var dead = new Outcome();
                    yield return Until(() => chr == null || chr.IsDead() || CharacterId(LocalPc()) != d.Old, 30f, dead);
                    Check("spawn 12: in the sea beside the deck the character drowns", dead.Ok, $"{dead.Seconds:F1} s, hips {LocalPc().GetPlayerTransform().position:F1}");
                    if (!dead.Ok) chr.Kill(2f);
                    yield return Await(SpawnTime, d);
                    Check("spawn 12: and comes back on the deck's pad", AtPad(d, middle), Came(d, middle, log));
                }
                yield return Shot("spawn-on-deck");
            }
            finally
            {
                foreach (var leg in legs) UnityEngine.Object.Destroy(leg);
            }
        }

        // ------------------------------------------------------------------ 9

        /// <summary>Takes a spawn point from New, aims at the place, presses Use: refused with exactly this line, nothing recorded.</summary>
        private IEnumerator Refused(string what, Vector3 target, string line, int raise = 0)
        {
            var p = Player(0);
            yield return WaitFor(() => NotifyText(LocalPc(), "Upper center") != line, 10f);
            _store.Flush();
            int records = ShapeRecs().Count;
            yield return LookAt(p, target);   // the arrow takes the way the camera looks when it's taken
            var got = new Outcome();
            yield return TakeNew(p, Overlay.ShapeName(BuildMode.SpawnKey), got);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check($"spawn 9: a spawn point is carried ({what})", false, ShapeState()); yield break; }
            yield return LookAt(p, target);
            for (int i = 0; i < raise; i++) yield return Tap(p, ModFlyButton.Raise);
            yield return Wait(0.8f);
            var seen = new Outcome();
            yield return TapSeeing(p, ModFlyButton.Use, line, seen);
            string shows = NotifyText(LocalPc(), "Upper center");
            Check($"spawn 9: {what} it isn't put down, and it says why",
                seen.Ok && BuildMode.HeldBy(p) == held && held.IsHeld && ShapeRecs().Count == records,
                $"line seen {seen.Ok}, then '{shows}', at {held.GameObject.transform.position:F1}, held {Named(BuildMode.HeldBy(p))}, {records} record(s) before, {ShapeState()}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        private IEnumerator SpawnRefusedWater()
        {
            var legs = new List<GameObject>();
            try
            {
                Vector3? deck = null;
                yield return SeaDeck(legs, false, at => deck = at);
                if (deck == null) { Check("spawn 9: there is a deck over deep sea", false, ShapeState()); yield break; }
                var middle = deck.Value;
                var p = Player(0);
                var begun = new Outcome();
                yield return Begin(p, begun);
                if (!begun.Ok) yield break;
                yield return FlyTo(p, middle + new Vector3(0f, 2f, -7f));
                yield return Refused("in deep water", middle + new Vector3(0f, -1.5f, -10f), "The water is too deep here.");
                BuildMode.CameraOf(p)?.Stop();
            }
            finally
            {
                foreach (var leg in legs) UnityEngine.Object.Destroy(leg);
            }
        }

        private IEnumerator SpawnRefusedGround()
        {
            yield return StandAt(_site);
            yield return OnlyShapes();
            var p = Player(0);
            var stand = FreeGround(_near, 3.5f, 5.5f, at => true) ?? OnGround(_near + Vector3.back * 5f);
            yield return StandAt(stand);
            var begun = new Outcome();
            yield return OverField(stand, begun);
            if (!begun.Ok) yield break;
            yield return Refused("raised 2 m into the air", _near, "It has to stand on something.", 20);

            var beams = new List<GameObject>();
            try
            {
                // Two walls over the four places, their lower edge at 1.35 m: above the middle of the carried pad, which would
                // be pushed out of a wall that reaches down, and above where the floor under a place is looked for.
                foreach (float z in new[] { -0.7f, 0.7f })
                {
                    var beam = new GameObject("ST spawn wall");
                    beam.transform.position = _near + new Vector3(0f, 1.6f, z);
                    beam.AddComponent<BoxCollider>().size = new Vector3(3.5f, 0.5f, 0.25f);
                    beams.Add(beam);
                }
                yield return FlyTo(p, _near + new Vector3(0f, 5f, -0.8f));
                yield return Refused("walled in with no room", _near, "There's no room to stand here.");
            }
            finally
            {
                foreach (var beam in beams) UnityEngine.Object.Destroy(beam);
            }
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator SpawnRefusedMission()
        {
            yield return EndCamera();
            yield return OnlyShapes();
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            var reached = new Outcome();
            yield return Travel(SpotAt.x, SpotAt.z, () => Ground(SpotAt.x, SpotAt.z - 5f), reached);
            if (!reached.Ok) { Check("spawn 9: the mission spot is reached", false, reached.Detail); yield break; }
            var begun = new Outcome();
            yield return OverField(OnGround(SpotAt - Vector3.forward * 5f), begun);
            if (!begun.Ok) yield break;
            Check("spawn 9: the mission spots are protected", Overlay.Protected);
            yield return Refused("on a mission spot", SpotAt, BuildMode.SpotLine);
            BuildMode.CameraOf(p)?.Stop();
        }

        // ------------------------------------------------------------------ 14

        /// <summary>This player's open Build menu: it has rows and every label in it is whole.</summary>
        private void CheckNewList(ModPlayer p, string when)
        {
            var rows = KitProbe.Rows(p);
            Check($"spawn 14: {when}, Build is open and every label fits",
                KitProbe.Window(p)?.Title == BuildMenu.Title && rows.Count > 0 && Fit(rows.Where(r => r.Kind == "button" || r.Kind == "search")),
                $"window '{KitProbe.Window(p)?.Title}', {Rows(p)}; {Fits(rows)}");
        }

        /// <summary>This player's Build rows aren't scrolled at all.</summary>
        private void CheckNewTop(ModPlayer p, string when)
        {
            var first = KitProbe.Window(p) != null
                ? KitProbe.Rows(p).FirstOrDefault(r => r.Object != null && r.Object.GetComponentInParent<ScrollRect>() != null) : null;
            var scroll = first?.Object.GetComponentInParent<ScrollRect>();
            float at = scroll != null && scroll.content != null ? scroll.content.anchoredPosition.y : 0f;
            Check($"spawn 14: {when}, Build is at the very top", first != null && at < 1f, $"first row '{first?.Label}', scrolled {at:F1}");
        }

        /// <summary>
        /// Presses Y and logs how New is scrolled and how high its view and rows are, twice a frame: after the updates (the
        /// first draw) and at the frame's end (the second draw, in LateUpdate, and the canvas update). What moves the page.
        /// </summary>
        private IEnumerator WatchNewTop(ModPlayer p, string when)
        {
            Func<string> now = () =>
            {
                var header = KitProbe.Window(p) != null ? KitProbe.Rows(p).FirstOrDefault(r => r.Object != null) : null;
                var scroll = header?.Object != null ? header.Object.GetComponentInParent<ScrollRect>() : null;
                return scroll != null && scroll.content != null && scroll.viewport != null
                    ? $"{scroll.content.anchoredPosition.y:F1}/{scroll.viewport.rect.height:F0}/{scroll.content.rect.height:F0}" : "no rows";
            };
            var frames = new List<string>();
            yield return Frames(3);
            KitProbe.FlyPress(p, MenuKeys.Open);
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                string updated = now();
                yield return new WaitForEndOfFrame();
                frames.Add($"{updated} > {now()}");
            }
            Info($"[spawn] New {when}, scrolled/view/rows after the updates > at the frame's end: {string.Join(", ", frames.ToArray())}");
        }

        private IEnumerator SpawnList()
        {
            yield return StandAt(_site);
            yield return OnlyShapes();
            var p = Player(0);
            var begun = new Outcome();
            yield return OverField(_site, begun);
            if (!begun.Ok) yield break;
            yield return WatchNewTop(p, "just opened");
            yield return Wait(0.8f);
            CheckNewList(p, "alone");
            CheckNewTop(p, "just opened");
            yield return Shot("spawn-new-top");
            yield return ToTab(p, HouseName);
            bool focused = KitProbe.Focus(p, HouseName);
            yield return Wait(0.3f);
            Check("spawn 14: under Houses the cursor goes to 'Small house'", focused, Rows(p));
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            yield return WatchNewTop(p, "opened again");
            yield return Wait(0.8f);
            CheckNewTop(p, "opened again");
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            BuildMode.CameraOf(p)?.Stop();

            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("spawn 14: a second local player joins and has a character", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var p2 = Player(1);
            yield return StandUp(LastJoined, OnGround(_site + Vector3.right * 2f), _site);
            var one = new Outcome();
            var two = new Outcome();
            yield return Begin(p, one);
            yield return Begin(p2, two);
            if (!one.Ok || !two.Ok) yield break;
            yield return Tap(p, MenuKeys.Open);
            yield return Tap(p2, MenuKeys.Open);
            yield return Wait(1f);
            CheckNewList(p, "split-screen, player 1");
            CheckNewList(p2, "split-screen, player 2");
            CheckNewTop(p, "split-screen, player 1");
            CheckNewTop(p2, "split-screen, player 2");
            yield return Shot("spawn-new-split");
            KitProbe.Window(p)?.Close();
            KitProbe.Window(p2)?.Close();
            yield return Wait(0.5f);
            BuildMode.CameraOf(p)?.Stop();
            BuildMode.CameraOf(p2)?.Stop();
        }

        private IEnumerator SpawnPictures()
        {
            yield return EndCamera();
            yield return OnlyShapes();
            SetWeather(FindWeathers("spawn").Clear);
            yield return SetHour(90f);
            Grassy spot = null;
            foreach (var place in new[] { Far, Far + new Vector2(-400f, 0f), Far + new Vector2(0f, 400f), new Vector2(CouchAt.x, CouchAt.z), new Vector2(200f, 0f), new Vector2(-300f, -300f) })
            {
                var there = new Outcome();
                yield return Travel(place.x, place.y, () => Ground(place.x, place.y), there);
                if (!there.Ok) continue;
                var best = FindGrass(out var told, out var unread, out var read);
                Info($"[spawn] grass from {place:F0}: {told}");
                if (spot == null && read == 0 && unread > 0)
                {
                    yield return SteamGrass(g => spot = g);
                    break;
                }
                if (best != null && (spot == null || best.Covered > spot.Covered)) spot = best;
                if (spot != null && spot.Covered >= 0.9f) break;
            }
            // The pictures are wanted either way; without grass the check says so.
            Check("spawn 14: a grass place was found for the pictures", spot != null, spot == null ? "the field instead"
                : spot.Name == SteamGrassNote ? SteamGrassNote : $"'{spot.Name}' {spot.Covered:P0}");
            var middle = spot != null ? spot.Middle : OnGround(new Vector3(Far.x, 30f, Far.y));
            var stand = new Vector2(middle.x, middle.z - 12f);
            var reached = new Outcome();
            yield return Travel(stand.x, stand.y, () => Ground(stand.x, stand.y) ?? middle + Vector3.up * 0.5f, reached);
            yield return Wait(3f);
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            yield return OnlyShapes(SpawnRecord("st-grass", middle, 0f));
            yield return Look("spawn", middle + new Vector3(1.5f, 2.5f, 5f), middle + Vector3.up * 0.7f, 2f);
            yield return Picture("spawn-pad-grass-front");
            yield return Look("spawn", middle + new Vector3(12f, 8f, 37f), middle, 2f);
            yield return Picture("spawn-pad-grass-40m");
            yield return SetHour(270f);
            yield return Look("spawn", middle + new Vector3(1.5f, 2.5f, 5f), middle + Vector3.up * 0.7f, 2f);
            yield return Picture("spawn-pad-grass-night");
            yield return EndCamera();
        }
    }
}
