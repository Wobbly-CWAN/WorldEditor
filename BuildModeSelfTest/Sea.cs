// The sea platform and the jetty. They're put down through build mode or written
// into the file from the kits' own tables; every test starts from a file of its own. Walking, drowning, dropping vehicles
// and deleting are the game's own.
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
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string JetSkiId = "39108366795faf54dbd88f73d2025db6";
        private const string SmallFishingId = "5c249a081a2d1214bb397963825193ad";
        private const string LaneLine = "The boat race goes through here.";
        private const string NoWaterLine = "This needs open water.";
        private const string SolidLine = "Something is in the way.";
        private const string BorderLine = "Too close to the border.";
        private const string FarEndLine = "The far end has to reach the water.";
        private const string RampLine = "The ramp has to start on the beach.";

        private static readonly Vector3 Platform = new Vector3(1140f, DeckTop, -700f);   // all sea, 300 m from the race
        private static readonly Vector3 LaneSpot = new Vector3(870f, DeckTop, 34f);     // halfway between the first two rings

        // The water's edge and the compass direction inland.
        private static readonly Vector3[] Shores = { new Vector3(516f, 871f, 90f), new Vector3(553f, 1041f, 117f), new Vector3(-438f, 1248f, 24f), new Vector3(213f, 1309f, -88f) };

        private string _seaClean;   // the file without any shape
        private readonly List<GameObject> _perches = new List<GameObject>();
        private int _seaIds;

        // ------------------------------------------------------------------ the section

        private IEnumerator PlatformChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            var sky = SaveSky();
            try
            {
                _seaClean = null;
                yield return Guard("sea: the world", SeaStart(), 300f);
                if (_seaClean == null) yield break;
                yield return Guard("sea 1: the platform put down through New", SeaPlace(), 300f);
                yield return Guard("sea 2: the pool", SeaPoolTest(), 300f);
                yield return Guard("sea 2: jumping in the pool", SeaPoolJumps(), 400f);
                yield return Guard("sea 3: the deck's fences", SeaFences(), 200f);
                yield return Guard("sea 4: a car, a helicopter and the house on the deck", SeaLoads(), 400f);
                yield return Guard("sea 5: boats beside the open side", SeaBoats(), 200f);
                yield return Guard("sea 6: refused places", SeaRefusals(), 600f);
                yield return Guard("sea 7: the jetty", SeaJetty(), 600f);
                yield return Guard("sea 7: from the jetty into the pool and out", SeaWalkIn(), 500f);
                yield return Guard("sea 8: loading near players", SeaStreaming(), 600f);
                yield return Guard("sea 9: the platform deleted", SeaDelete(), 300f);
                yield return Guard("sea 10: pictures", SeaPictures(), 500f);
                if (ModPlayerRespawns.Available)
                {
                    yield return Guard("sea 11: drowning beside the platform", SeaDrown(), 300f);
                    yield return Guard("sea 12: two drown together", SeaDrownTwo(), 300f);
                    yield return DropJoinedPlayers();
                    yield return Guard("sea 13: without the spawn point", SeaNoPad(), 300f);
                }
                else Check("sea 11-13: the game's respawn place can be changed", false);
                // Off the sea before the platform and the boxes go from under them.
                yield return Guard("sea: home again", SeaHome(), 200f);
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
                DestroyRaw("sea");
                if (_seaClean != null) UseFile(_seaClean);
                foreach (var perch in _perches)
                    if (perch != null) UnityEngine.Object.Destroy(perch);
                _perches.Clear();
                RestoreSky(sky);
            }
        }

        private IEnumerator SeaStart()
        {
            ComputeMask();
            yield return Home();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            _file = StorePath();
            yield return DeleteNewPieces();
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            _store.Flush();
            bool ok = character.Ok && Overlay.ShapeCount == 0;
            Check("sea: starts with a character and no building part", ok, $"character {character.Ok}, {ShapeState()}");
            if (ok) _seaClean = CleanText();
        }

        private IEnumerator SeaHome()
        {
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            yield return Home();
        }

        // ------------------------------------------------------------------ records and places

        private static object ShapesMember(string name, params object[] args)
        {
            var type = typeof(Overlay).Assembly.GetType("MapOverlay.Shapes");
            var field = type.GetField(name, Hidden);
            return field != null ? field.GetValue(null) : type.GetMethod(name, Hidden).Invoke(null, args);
        }

        private static object Inside(object of, string field) =>
            of.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(of);

        /// <summary>The records of a ready-made set at this pivot, from MapOverlay's own table of its parts.</summary>
        private List<string> KitRecords(string table, string kit, Vector3 pivot, float yaw)
        {
            var records = new List<string>();
            string group = "st-sea-group-" + ++_seaIds;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (var part in (IEnumerable)ShapesMember(table))
            {
                var key = (string)Inside(part, "Key");
                var size = (float[])Inside(part, "Size");
                var at = pivot + turn * new Vector3((float)Inside(part, "X"), (float)Inside(part, "Y"), (float)Inside(part, "Z"));
                var q = turn * Quaternion.Euler(0f, (float)Inside(part, "Yaw"), 0f);
                var colour = (string)Inside(ShapesMember("Find", key), "Colour");
                records.Add("{\"id\":\"st-sea-" + ++_seaIds + "\",\"kind\":\"shape\",\"key\":\"" + key + "\",\"name\":\"" + Overlay.ShapeName(key)
                    + "\",\"pos\":[" + Numbers(at.x, at.y, at.z) + "],\"rot\":[" + Numbers(q.x, q.y, q.z, q.w) + "],\"size\":[" + Numbers(size[0], size[1], size[2])
                    + "],\"colour\":\"" + colour + "\",\"group\":\"" + group + "\",\"kit\":\"" + kit + "\"}");
            }
            return records;
        }

        private List<string> PlatformRecords() => KitRecords("SeaParts", BuildMode.SeaKey, Platform, 0f);

        private List<string> HouseOnDeck() => KitRecords("HouseParts", BuildMode.HouseKey, Platform + Vector3.up * 0.25f, 0f);

        private static Vector3 Deck(float x, float z, float y = DeckTop) => new Vector3(Platform.x + x, y, Platform.z + z);

        private static Vector3 Forward(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>A box of our own with its top there, to stand on where there's nothing.</summary>
        private void Perch(Vector3 top)
        {
            if (_perches.Any(g => g != null && Vector3.Distance(g.transform.position, top + Vector3.down * 0.25f) < 0.1f)) return;
            var perch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            perch.name = "ST sea perch";
            perch.transform.position = top + Vector3.down * 0.25f;
            perch.transform.localScale = new Vector3(4f, 0.5f, 4f);
            _perches.Add(perch);
        }

        /// <summary>Player 1 on their feet there; over the sea, on a box of our own.</summary>
        private IEnumerator SeaGo(Vector3 stand, bool perch, Outcome result)
        {
            yield return EndCamera();
            BuildMode.CameraOf(Player(0))?.Stop();
            KitProbe.Window(Player(0))?.Close();
            ModMenu.Close(Player(0));
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            if (perch) Perch(stand);
            yield return Travel(stand.x, stand.z, () => stand, result);
            if (!result.Ok) { Check("sea: the place is reached", false, $"{stand:F0}: {result.Detail}"); yield break; }
            yield return StandUp(LocalPc(), stand, stand + Vector3.forward);
        }

        /// <summary>
        /// The file with exactly these shapes, the first <paramref name="built"/> of them near enough to be built, and the
        /// player then on their feet at <paramref name="stand"/>. They wait on a box beside the platform meanwhile.
        /// </summary>
        private IEnumerator SeaArrive(List<string> records, Vector3 stand, Outcome result, int built = -1)
        {
            yield return SeaGo(Deck(-20f, 0f), true, result);
            if (!result.Ok) yield break;
            DestroyRaw("sea");
            UseFile(records.Count == 0 ? _seaClean : WithRecords(_seaClean, new StringBuilder(string.Join(",", records.ToArray()))));
            int want = built < 0 ? records.Count : built;
            yield return Until(() => Overlay.ShapeCount == records.Count && Parts().Count == want, 40f, result);
            if (!result.Ok) { Check("sea: the shapes written into the file are built", false, $"{records.Count} written, {want} expected near, {ShapeState()}"); yield break; }
            yield return Wait(1f);
            yield return StandUp(LocalPc(), stand, stand + Vector3.forward);
        }

        /// <summary>Whether nothing solid and only open water is there: a rectangle in a frame at x, z turned by yaw.</summary>
        private static bool SeaFree(Vector3 pivot, float yaw, float x0, float x1, float z0, float z1)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (float x in new[] { x0, (x0 + x1) / 2f, x1 })
                foreach (float z in new[] { z0, (z0 + z1) / 2f, z1 })
                {
                    var at = pivot + turn * new Vector3(x, 0f, z);
                    var floor = SeaFloor(at.x, at.z);
                    if (floor == null || floor.Value >= 5f) return false;
                }
            var middle = pivot + turn * new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            middle.y = 8.1f;
            return !Physics.OverlapBox(middle, new Vector3((x1 - x0) / 2f - 0.3f, 2.9f, (z1 - z0) / 2f - 0.3f), turn, _mask, QueryTriggerInteraction.Ignore)
                .Any(c => !Ignored(c));
        }

        private static string Where(Vector3 origin) => $"hips {Hips() - origin:F2} from the pivot";

        // ------------------------------------------------------------------ 1

        private IEnumerator SeaPlace()
        {
            var reached = new Outcome();
            yield return SeaGo(Deck(-20f, 0f), true, reached);
            if (!reached.Ok) yield break;
            UseFile(_seaClean);
            yield return Wait(1f);
            bool free = SeaFree(Platform, 0f, -8f, 8f, -8f, 16f);
            Check("sea 1: the site is open water with nothing on it", free, $"{Platform:F0}");
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, Platform + new Vector3(0f, 8f, 20f), 12f);
            yield return LookAt(p, Platform);
            var got = new Outcome();
            yield return TakeNew(p, Overlay.ShapeName(BuildMode.SeaKey), got);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("sea 1: 'Sea platform' is taken from New", false, ShapeState()); yield break; }
            yield return LookAt(p, Platform);
            yield return Wait(1f);
            Check("sea 1: carried, it hangs at deck height where the view meets it",
                Mathf.Abs(held.GameObject.transform.position.y - DeckTop) < 0.02f && Vector3.Distance(held.GameObject.transform.position, Platform) < 2f,
                $"at {held.GameObject.transform.position:F2}");
            yield return Shot("sea-carried");
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(2f);
            _store.Flush();
            var records = ShapeRecs();
            int kit = Count(FileText(), "\"kit\"\\s*:\\s*\"kit\\.sea\"");
            int parts = ((IEnumerable)ShapesMember("SeaParts")).Cast<object>().Count();
            Check("sea 1: put down through New it's 30 records, one group, all of 'kit.sea'",
                BuildMode.HeldBy(p) == null && parts == 30 && records.Count == parts && records.Select(r => r.Group).Distinct().Count() == 1 && kit == parts && Parts().Count == parts,
                $"held {Named(BuildMode.HeldBy(p))}, shows '{NotifyText(LocalPc(), "Upper center")}', {records.Count} record(s), {kit} of the kit, {ShapeState()}");
            var deck = PartOf(Overlay.ShapeName("deck"));
            var over = deck != null ? deck.GameObject.transform.position + new Vector3(1f, 0f, 1f) : Platform;
            bool hit = Physics.Raycast(new Vector3(over.x, 20f, over.z), Vector3.down, out var at, 30f, 1 << BuildingLayer, QueryTriggerInteraction.Ignore);
            Check("sea 1: a ray hits the deck's top at 8.0", deck != null && hit && Mathf.Abs(at.point.y - DeckTop) <= 0.01f, hit ? $"hit at {at.point:F3}" : "no hit");
            yield return Look("sea", Platform + new Vector3(26f, 10f, 22f), Platform + new Vector3(0f, -1f, 3f), 2f);
            yield return Picture("sea-placed");
            yield return EndCamera();
        }

        // ------------------------------------------------------------------ 2, 3

        private IEnumerator SeaPoolTest()
        {
            var arrived = new Outcome();
            var start = Deck(2f, 12f, PoolTop);
            yield return SeaArrive(PlatformRecords(), start, arrived);
            if (!arrived.Ok) yield break;
            yield return PlaceUp(start, Deck(2f, 0f, PoolTop));
            var chr = LocalPc().GetPlayerCharacter();
            var movement = chr.GetPlayerCharacterMovement();
            Func<string> state = () => $"in water {movement.IsInWater()}, dead {chr.IsDead()}, {Where(Platform)}";
            Func<bool> inPool = () => Mathf.Abs(Hips().x - Platform.x) < 7.9f && Hips().z > Platform.z + 8.1f && Hips().z < Platform.z + 15.9f && Hips().y < 7.5f;
            yield return Wait(10f);
            Check("sea 2: standing in the pool 10 s: in water and alive", movement.IsInWater() && !chr.IsDead() && inPool(), state());
            yield return Shot("sea-pool-standing");
            chr.GetRagdollController().Knockout();
            yield return Wait(10f);
            Check("sea 2: knocked out in the pool 10 s: in water and alive", chr.GetRagdollController().IsKnockedout() && movement.IsInWater() && !chr.IsDead() && inPool(), state());
            chr.GetRagdollController().Wakeup(true);
            yield return Wait(3f);
            if (chr.IsDead()) yield break;

            // Each way has to get to its fence, or walking there proves nothing.
            var ways = new[]
            {
                (name: "right side", from: new Vector2(2f, 12f), to: new Vector2(20f, 12f), there: (Func<Vector3, bool>)(h => h.x > 6.5f)),
                (name: "left side", from: new Vector2(-2f, 14f), to: new Vector2(-20f, 14f), there: (Func<Vector3, bool>)(h => h.x < -6.5f)),
                (name: "back", from: new Vector2(2f, 12f), to: new Vector2(2f, 28f), there: (Func<Vector3, bool>)(h => h.z > 14.7f)),
                (name: "side under the deck", from: new Vector2(3f, 12f), to: new Vector2(3f, -8f), there: (Func<Vector3, bool>)(h => h.z < 9.3f)),
            };
            foreach (var way in ways)
            {
                yield return PlaceUp(Deck(way.from.x, way.from.y, PoolTop), Deck(way.to.x, way.to.y, PoolTop));
                yield return WalkTowards(Deck(way.to.x, way.to.y, PoolTop), 4f);
                Check($"sea 2: walking 4 s against the pool's {way.name} gets to the fence and no further",
                    !chr.IsDead() && way.there(Hips() - Platform) && inPool(), state());
            }

            yield return PlaceUp(Deck(-5f, 14f, PoolTop), Deck(-5f, 0f, PoolTop));
            yield return WalkTowards(Deck(-5f, 4f), 8f);
            Check("sea 2: up the steps onto the deck", !chr.IsDead() && Hips().y > DeckTop + 0.2f && Hips().z < Platform.z + 8f, state());
        }

        private bool _watching, _pressing;
        private float _highest, _fastest;
        private Vector3? _left, _edge;   // from the pivot: where they were first outside, and last on the ground before that

        /// <summary>
        /// While watched: presses jump every physics step, if asked to, until <see cref="_pressing"/> goes false or
        /// <paramref name="release"/> says so; keeps the highest hips, the top speed, and where they left the platform.
        /// </summary>
        private IEnumerator Jumping(bool press, Func<bool> release)
        {
            var chr = LocalPc().GetPlayerCharacter();
            var movement = chr.GetPlayerCharacterMovement();
            var jump = AccessTools.Method(movement.GetType(), "SimulateJump", new[] { typeof(bool) });
            var last = Hips();
            while (_watching && !chr.IsDead())
            {
                if (_pressing && release != null && release()) _pressing = false;
                if (press && _pressing) jump.Invoke(movement, new object[] { true });
                yield return new WaitForFixedUpdate();
                if (!_watching) yield break;
                var now = Hips();
                _highest = Mathf.Max(_highest, now.y);
                _fastest = Mathf.Max(_fastest, new Vector2(now.x - last.x, now.z - last.z).magnitude / Time.fixedDeltaTime);
                last = now;
                if (_left != null) continue;
                var from = now - Platform;
                if (Mathf.Abs(from.x) > 7.9f || from.z > 15.9f || from.z < -8f) _left = from;
                else if (movement.IsGrounded()) _edge = from;
            }
        }

        // Running and jumping at the pool's fences: nothing may end in deep water. The deck's own 1.1 m fence can be jumped,
        // so the jumps from its corners are aimed to pass z 8, where it ends, before x 7.875.
        private sealed class PoolRun
        {
            internal string Name;
            internal Vector3 From, To;
            internal bool Jump = true;
            internal float Seconds = 2.5f;
            internal float StepZ = float.NaN;   // climb the steps from the pool and jump from this far from the pivot
            internal Func<bool> Release;        // lets go of jump
            internal bool OpenSideOk;           // ending in the sea over the open side is fine too
        }

        private List<PoolRun> PoolRuns()
        {
            var floor = Deck(0f, 12f, PoolTop);
            var runs = new List<PoolRun>
            {
                new PoolRun { Name = "from the pool floor to the left", From = floor, To = Deck(-20f, 12f) },
                new PoolRun { Name = "from the pool floor to the right", From = floor, To = Deck(20f, 12f) },
                new PoolRun { Name = "from the pool floor to the front", From = floor, To = Deck(0f, 28f) },
                new PoolRun { Name = "from the pool floor up onto the deck", From = floor, To = Deck(0f, 4f), Release = () => Hips().z - Platform.z < 7.5f },
                new PoolRun { Name = "from the deck over the steps to the front", From = Deck(-5f, 6f), To = Deck(-5f, 28f) },
                new PoolRun { Name = "from the upper steps to the left", StepZ = 8.8f, To = Deck(-20f, 8.8f) },
                new PoolRun { Name = "from the upper steps to the front", StepZ = 8.8f, To = Deck(-5f, 28f) },
                new PoolRun { Name = "from the middle steps to the left", StepZ = 10.3f, To = Deck(-20f, 10.3f) },
                new PoolRun { Name = "from the middle steps to the front", StepZ = 10.3f, To = Deck(-5f, 28f) },
                LeftCorner(),
                RightCorner(),
            };
            foreach (float side in new[] { -1f, 1f })
            {
                string which = side < 0f ? "left" : "right";
                runs.Add(new PoolRun { Name = $"from the deck's {which} corner, walking", From = Deck(7.3f * side, 6.5f), To = Deck(12f * side, 12f), Jump = false });
                runs.Add(new PoolRun { Name = $"from the deck's {which} corner, jumping", From = Deck(6.5f * side, 6.5f), To = Deck(10f * side, 12f) });
            }
            return runs;
        }

        // The two short ways out at the corners beside the pool; also run against the low fences.
        private static PoolRun LeftCorner() =>
            new PoolRun { Name = "from the upper steps to the deck's left corner", StepZ = 9.2f, To = Deck(-12f, 3f), Seconds = 1f };

        private static PoolRun RightCorner() =>
            new PoolRun { Name = "from the pool floor to the deck's right corner", From = Deck(2f, 11f, PoolTop), To = Deck(12f, 2f), Seconds = 1f, OpenSideOk = true };

        private sealed class PoolResult
        {
            internal int Old;
            internal bool Started;
            internal float Rose;
            internal string Start = "";
        }

        private IEnumerator RunAtPool(PoolRun run, PoolResult result)
        {
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            bool climb = !float.IsNaN(run.StepZ);
            if (climb) yield return PlaceUp(Deck(-5f, 13.6f, PoolTop), Deck(-5f, 0f, PoolTop));
            else yield return PlaceUp(run.From, run.To);
            yield return Wait(1.2f);   // no jump right after waking up
            if (climb) yield return WalkTowards(Deck(-5f, 4f), 4f, () => Hips().z - Platform.z <= run.StepZ, 0f);

            var at = Hips();
            if (climb)
            {
                float expected = DeckTop - (at.z - Platform.z - 8f) / 2f + 0.43f;
                result.Started = Mathf.Abs(at.y - expected) <= 0.35f;
                result.Start = result.Started ? "started on the steps" : $"didn't start on the steps (hips {at - Platform:F2}, expected y {expected:F2})";
            }
            else
            {
                result.Started = new Vector2(at.x - run.From.x, at.z - run.From.z).magnitude <= 0.4f && at.y - run.From.y >= 0.2f && at.y - run.From.y <= 0.7f;
                result.Start = result.Started ? "started in place" : $"didn't start in place (hips {at - Platform:F2})";
            }
            result.Old = CharacterId(LocalPc());
            _highest = at.y;
            _fastest = 0f;
            _left = _edge = null;
            _watching = _pressing = true;
            StartCoroutine(Jumping(run.Jump, run.Release));
            yield return WalkTowards(run.To, run.Seconds);
            _pressing = false;
            // Shorter than drowning and coming back take, so a death shows.
            yield return Wait(2f);
            _watching = false;
            result.Rose = _highest - at.y;
        }

        private static string FromPivot(Vector3? at) => at == null ? "never" : at.Value.ToString("F2");

        private IEnumerator SeaPoolJumps()
        {
            var arrived = new Outcome();
            yield return SeaArrive(PlatformRecords(), Deck(0f, 0f), arrived);
            if (!arrived.Ok) yield break;
            foreach (var run in PoolRuns())
            {
                var result = new PoolResult();
                yield return RunAtPool(run, result);
                var chr = LocalPc().GetPlayerCharacter();
                var at = Hips() - Platform;
                bool there = Mathf.Abs(at.x) < 7.9f && at.z > -8f && at.z < 15.9f && Hips().y > (at.z > 8.1f ? PoolTop : DeckTop + 0.2f);
                bool rose = !run.Jump || result.Rose >= 1.5f;   // without a jump it proves nothing
                bool kept = !chr.IsDead() && CharacterId(LocalPc()).Equals(result.Old) && there && _left == null;
                bool openSide = run.OpenSideOk && _left != null && _left.Value.x > 7.9f && Mathf.Abs(_left.Value.z) < 4f;
                Check($"sea 2: {(run.Jump ? "running and jumping" : "running")} {run.Name} {(run.OpenSideOk ? "stays in or leaves over the open side" : "ends in the pool or on the deck")}",
                    result.Started && rose && (kept || openSide),
                    $"{result.Start}, {Where(Platform)}, hips rose {result.Rose:F2} m, top speed {_fastest:F1} m/s, dead {chr.IsDead()}, left {FromPivot(_left)}, last on the ground {FromPivot(_edge)}");
            }
            yield return Shot("sea-after-the-jumps");
            yield return SeaLowCorners();
        }

        // Logged only: the two corner runs against the low fences the platform had, to see that the taller ones are needed.
        private IEnumerator SeaLowCorners()
        {
            const string tall = "\"size\":[4,1.1,0.3]", low = "\"size\":[4,1.1,0.25]";
            var records = PlatformRecords();
            int replaced = records.Count(r => r.Contains(tall));
            if (replaced != 2) { Info($"[sea 2] low corners: {replaced} record(s) with a tall fence instead of 2, not run"); yield break; }
            var arrived = new Outcome();
            yield return SeaArrive(records.Select(r => r.Replace(tall, low)).ToList(), Deck(0f, 0f), arrived);
            if (!arrived.Ok) yield break;
            foreach (var run in new[] { LeftCorner(), RightCorner() })
            {
                var result = new PoolResult();
                yield return RunAtPool(run, result);
                Info($"[sea 2] low corners, {run.Name}: {result.Start}, hips rose {result.Rose:F2} m, left {FromPivot(_left)}, last on the ground {FromPivot(_edge)}");
            }
            // The last run is expected to end in the sea: out of it now, or they drown while the next section travels.
            var character = new Outcome();
            yield return WaitCharacter(LocalPc(), character, 60f);
            if (character.Ok) yield return PlaceUp(Deck(0f, 0f), Deck(0f, 4f));
        }

        private IEnumerator SeaFences()
        {
            var arrived = new Outcome();
            yield return SeaArrive(PlatformRecords(), Deck(0f, 0f), arrived);
            if (!arrived.Ok) yield break;
            var ways = new[]
            {
                (name: "left", to: new Vector2(-20f, 0f), there: (Func<Vector3, bool>)(h => h.x < -6.8f && h.x > -8f)),
                (name: "back", to: new Vector2(0f, -20f), there: (Func<Vector3, bool>)(h => h.z < -6.8f && h.z > -8f)),
            };
            foreach (var way in ways)
            {
                yield return PlaceUp(Deck(0f, 0f), Deck(way.to.x, way.to.y));
                yield return WalkTowards(Deck(way.to.x, way.to.y), 4f);
                var chr = LocalPc().GetPlayerCharacter();
                Check($"sea 3: walking 4 s against the {way.name} fence gets to it and stays on the deck",
                    !chr.IsDead() && way.there(Hips() - Platform) && Hips().y > DeckTop + 0.2f, Where(Platform));
            }
        }

        // ------------------------------------------------------------------ 4, 5

        /// <summary>
        /// Spawns a vehicle and lets it fall with its lowest point there. A pinned one hangs where it's put, and every check of
        /// where it ends up would pass: <paramref name="done"/> gets it with the height it was let go at.
        /// </summary>
        private IEnumerator DropVehicle(string name, string id, Vector3 lowest, Action<GameObject, Vector3> done)
        {
            GameObject made = null;
            yield return SpawnRaw("sea", id, lowest + Vector3.up * 3f, Quaternion.identity, go => made = go);
            if (made == null) yield break;
            yield return Frames(3);
            Unpin(name, made);
            var to = made.transform.position + Vector3.up * (lowest.y - Box(made).min.y);
            var body = made.GetComponent<Rigidbody>();
            made.transform.position = to;
            if (body != null) { body.position = to; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            yield return Frames(2);
            var from = made.transform.position;
            Release(name, made);
            done(made, from);
        }

        private IEnumerator SeaLoads()
        {
            var arrived = new Outcome();
            var records = PlatformRecords();
            yield return SeaArrive(records, Deck(-6f, 6f), arrived);
            if (!arrived.Ok) yield break;
            foreach (var vehicle in new[] { (name: "car", id: OldCarId), (name: "small helicopter", id: SmallHeliId) })
            {
                var over = Physics.OverlapBox(Deck(0f, 0f, DeckTop + 1.6f), new Vector3(4f, 1.4f, 4f), Quaternion.identity, _mask, QueryTriggerInteraction.Ignore)
                    .Where(c => !Ignored(c)).Select(c => c.name).ToList();
                Check($"sea 4: the middle of the deck is free for the {vehicle.name}", over.Count == 0, string.Join(", ", over.ToArray()));
                GameObject go = null;
                var from = Vector3.zero;
                yield return DropVehicle(vehicle.name, vehicle.id, Deck(0f, 0f, DeckTop + 1f), (made, at) => { go = made; from = at; });
                if (go == null) { Check($"sea 4: the {vehicle.name} is spawned", false); continue; }
                yield return Wait(10f);
                if (go == null) { Check($"sea 4: the {vehicle.name} is still there after 10 s", false); continue; }
                var box = Box(go);
                float fell = from.y - go.transform.position.y;
                Check($"sea 4: the {vehicle.name} fell onto the deck and stays on it",
                    fell >= 0.3f && Mathf.Abs(box.min.y - DeckTop) <= 0.4f && Mathf.Abs(box.center.x - Platform.x) < 8f && Mathf.Abs(box.center.z - Platform.z) < 8f,
                    $"fell {fell:F2} m, lowest point at {box.min.y:F2}, {box.center - Platform:F1} from the pivot");
                yield return Shot("sea-" + vehicle.name.Replace(' ', '-'));
                DestroyRaw("sea");
                yield return WaitFor(() => go == null, 10f);
            }

            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, Deck(0f, 12f, DeckTop + 8f), 12f);
            yield return LookAt(p, Deck(0f, 0f));
            var house = new Outcome();
            yield return PlaceHouse(p, Deck(0f, 0f), house);
            var floor = PartOf("Floor");
            Check("sea 4: the small house is put in the middle of the deck: 10 records more",
                house.Ok && ShapeRecs().Count == records.Count + 10 && floor != null && Mathf.Abs(floor.GameObject.transform.position.y - (DeckTop + 0.25f)) < 0.05f,
                $"{house.Detail}, floor {Named(floor)}");
            yield return Look("sea", Platform + new Vector3(18f, 9f, 18f), Platform + Vector3.up, 2f);
            yield return Picture("sea-house-on-deck");
            yield return EndCamera();
        }

        private IEnumerator SeaBoats()
        {
            var arrived = new Outcome();
            yield return SeaArrive(PlatformRecords(), Deck(5f, 0f), arrived);
            if (!arrived.Ok) yield break;
            var boats = new List<(string name, GameObject go, Vector3 from)>();
            foreach (var boat in new[] { (name: "jet ski", id: JetSkiId, z: -5f), (name: "small fishing boat", id: SmallFishingId, z: 5f) })
            {
                bool free = SeaFree(Deck(12f, boat.z), 0f, -2.5f, 2.5f, -3.5f, 3.5f);
                Check($"sea 5: the water is free for the {boat.name}", free);
                GameObject go = null;
                var from = Vector3.zero;
                yield return DropVehicle(boat.name, boat.id, Deck(12f, boat.z, SeaLevel + 1f), (made, at) => { go = made; from = at; });
                if (go == null) Check($"sea 5: the {boat.name} is spawned", false);
                else boats.Add((boat.name, go, from));
            }
            yield return Wait(15f);
            foreach (var boat in boats)
            {
                if (boat.go == null) { Check($"sea 5: the {boat.name} is still there after 15 s", false); continue; }
                var now = boat.go.transform.position;
                float fell = boat.from.y - now.y, away = new Vector2(now.x - boat.from.x, now.z - boat.from.z).magnitude;
                Check($"sea 5: the {boat.name} fell to the water and floats beside the open side",
                    fell >= 0.3f && now.y >= 5f && now.y <= 8f && away < 6f, $"fell {fell:F2} m, at y {now.y:F2}, {away:F1} m from where it fell");
            }
            yield return Look("sea", Platform + new Vector3(24f, 8f, 14f), Platform + new Vector3(8f, -1f, 0f), 1f);
            yield return Picture("sea-boats");
            yield return EndCamera();
            DestroyRaw("sea");
        }

        // ------------------------------------------------------------------ 6

        /// <summary>Takes the set from New, aims at the place, presses Use: refused with exactly this line, nothing recorded.</summary>
        private IEnumerator SeaRefused(string what, string key, Vector3 target, string line, Vector3? from = null)
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return WaitFor(() => NotifyText(LocalPc(), "Upper center") != line, 10f);
            _store.Flush();
            int records = ShapeRecs().Count;
            // A carried jetty's ramp points at where the view comes from.
            yield return FlyTo(p, from ?? target + new Vector3(0f, 8f, 18f), 15f);
            yield return LookAt(p, target);
            var got = new Outcome();
            yield return TakeNew(p, Overlay.ShapeName(key), got);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check($"sea 6: it's carried ({what})", false, ShapeState()); yield break; }
            yield return LookAt(p, target);
            yield return Wait(1f);
            var seen = new Outcome();
            yield return TapSeeing(p, ModFlyButton.Use, line, seen);
            string shows = NotifyText(LocalPc(), "Upper center");
            var at = held.IsValid ? held.GameObject.transform.position : Vector3.zero;
            Check($"sea 6: {what} it isn't put down, and it says '{line}'",
                seen.Ok && BuildMode.HeldBy(p) == held && held.IsHeld && Vector3.Distance(at, target) < 2f && ShapeRecs().Count == records,
                $"line seen {seen.Ok}, then '{shows}', at {at:F1}, held {Named(BuildMode.HeldBy(p))}, {records} record(s) before, {ShapeState()}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator SeaRefusals()
        {
            var arrived = new Outcome();
            yield return SeaArrive(PlatformRecords(), Deck(-6f, 6f), arrived);
            if (!arrived.Ok) yield break;
            // From a box beside it, so the build camera isn't over the player.
            yield return SeaGo(Deck(-20f, 0f), true, arrived);
            if (!arrived.Ok) yield break;
            yield return SeaRefused("on the platform itself", BuildMode.SeaKey, Platform, SolidLine);

            var shore = Shores[0];
            var beach = new Vector3(shore.x, DeckTop, shore.y);
            var inland = beach + Forward(shore.z) * 20f;
            var stand = new Vector3(beach.x, 0f, beach.z) + Forward(shore.z) * 3f;
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), arrived);
            if (!arrived.Ok) Check("sea 6: the beach is reached", false, arrived.Detail);
            else
            {
                yield return SeaRefused("on the beach", BuildMode.SeaKey, beach, NoWaterLine);
                yield return SeaRefused("all on land", BuildMode.JettyKey, inland, FarEndLine);
            }

            var places = new[]
            {
                (what: "by the border", target: new Vector3(1480f, DeckTop, -700f), perch: new Vector3(1462f, DeckTop, -700f), line: BorderLine),
                (what: "over the pier", target: new Vector3(880f, DeckTop, -117f), perch: new Vector3(855f, 12f, -117f), line: SolidLine),
                (what: "in the race's lane", target: LaneSpot, perch: LaneSpot + new Vector3(-20f, 0f, 0f), line: LaneLine),
            };
            foreach (var place in places)
            {
                yield return SeaGo(place.perch, true, arrived);
                if (arrived.Ok) yield return SeaRefused(place.what, BuildMode.SeaKey, place.target, place.line);
            }

            // Still by the lane: the check for other pieces.
            var p = Player(0);
            var house = Overlay.TakeShape(BuildMode.HouseKey, LaneSpot + Vector3.up * 3f, Quaternion.identity);
            if (house == null) { Check("sea 6: a house is taken by the lane", false); yield break; }
            bool inLane = Overlay.CanPutAt(house, LaneSpot, Quaternion.identity);
            bool beside = Overlay.CanPutAt(house, LaneSpot + new Vector3(150f, 0f, 0f), Quaternion.identity);
            Check("sea 6: a house can't go over the water in the race's lane either, and can well beside it", !inLane && beside && Overlay.Protected,
                $"in the lane {inLane}, beside {beside}, protected {Overlay.Protected}, player {p != null}");
            Overlay.Discard(house);
            yield return SeaRampAtSea();
        }

        // A jetty 10 m too far out: its far end is fine, its ramp ends in deep water. Under another jetty's deck it's accepted.
        private IEnumerator SeaRampAtSea()
        {
            var shore = Shores[0];
            var way = Forward(shore.z);
            var first = JettyPivot(shore);
            var second = first - way * 10f;
            var view = second + way * 22f + Vector3.up * 8f;
            var stand = new Vector3(shore.x, 0f, shore.y) + way * 3f;
            yield return EndCamera();
            BuildMode.CameraOf(Player(0))?.Stop();
            UseFile(_seaClean);
            var reached = new Outcome();
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), reached);
            if (!reached.Ok) { Check("sea 6: the beach is reached for the jetties", false, reached.Detail); yield break; }
            yield return SeaRefused("with its ramp out at sea", BuildMode.JettyKey, second, RampLine, view);

            var records = KitRecords("JettyParts", BuildMode.JettyKey, first, shore.z);
            UseFile(WithRecords(_seaClean, new StringBuilder(string.Join(",", records.ToArray()))));
            var built = new Outcome();
            yield return Until(() => Parts().Count == records.Count, 40f, built);
            if (!built.Ok) { Check("sea 6: the first jetty is built", false, ShapeState()); yield break; }
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, view, 15f);
            yield return LookAt(p, second);
            var got = new Outcome();
            yield return TakeNew(p, Overlay.ShapeName(BuildMode.JettyKey), got);
            if (BuildMode.HeldBy(p) == null) { Check("sea 6: a second jetty is taken", false, ShapeState()); yield break; }
            yield return PutNew(p, second);
            yield return Wait(2f);
            _store.Flush();
            Check("sea 6: a second jetty with its ramp under the first one's deck is put down",
                BuildMode.HeldBy(p) == null && ShapeRecs().Count == 2 * records.Count,
                $"shows '{NotifyText(LocalPc(), "Upper center")}', held {Named(BuildMode.HeldBy(p))}, {ShapeState()}");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            BuildMode.CameraOf(p)?.Stop();
        }

        // ------------------------------------------------------------------ 7

        private static Vector3 JettyPivot(Vector3 shore) => new Vector3(shore.x, 7.98f, shore.y) - Forward(shore.z) * 14f;

        private IEnumerator SeaJetty()
        {
            UseFile(_seaClean);
            var p = Player(0);
            var tried = new List<string>();
            foreach (var shore in Shores)
            {
                var way = Forward(shore.z);
                var edge = new Vector3(shore.x, 0f, shore.y);
                var pivot = JettyPivot(shore);
                var inland = edge + way * 3f;
                yield return EndCamera();
                BuildMode.CameraOf(p)?.Stop();
                var reached = new Outcome();
                yield return Travel(inland.x, inland.z, () => Ground(inland.x, inland.z), reached);
                var ground = Ground(inland.x, inland.z);
                if (!reached.Ok || ground == null) { tried.Add($"{edge:F0}: not reached"); continue; }
                yield return StandUp(LocalPc(), ground.Value, pivot);
                var begun = new Outcome();
                yield return Begin(p, begun);
                if (!begun.Ok) yield break;
                yield return FlyTo(p, pivot + way * 22f + Vector3.up * 8f, 15f);
                yield return LookAt(p, pivot);
                var got = new Outcome();
                yield return TakeNew(p, Overlay.ShapeName(BuildMode.JettyKey), got);
                if (BuildMode.HeldBy(p) == null) { tried.Add($"{edge:F0}: not taken"); continue; }
                yield return PutNew(p, pivot);
                yield return Wait(2f);
                if (BuildMode.HeldBy(p) != null)
                {
                    tried.Add($"{edge:F0}: '{NotifyText(LocalPc(), "Upper center")}'");
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(1f);
                    continue;
                }
                BuildMode.CameraOf(p)?.Stop();
                Check("sea 7: the jetty is put down at a shore: 3 records of 'kit.jetty'",
                    ShapeRecs().Count == 3 && Count(FileText(), "\"kit\"\\s*:\\s*\"kit\\.jetty\"") == 3 && Parts().Count == 3, $"{edge:F0}; {ShapeState()}");
                yield return PlaceUp(ground.Value, pivot);
                // Not the far end itself: they slide on about 3 m after the walking stops.
                yield return WalkTowards(pivot - way * 3f, 20f);
                var off = Hips() - pivot;
                float along = Vector3.Dot(off, -way), sideways = Mathf.Abs(Vector3.Dot(off, Quaternion.Euler(0f, 90f, 0f) * way));
                Check("sea 7: from 3 m inland up the ramp and along the jetty without a jump",
                    !LocalPc().GetPlayerCharacter().IsDead() && along >= 2f && along <= 8f && sideways <= 1.5f && Hips().y > 8.2f,
                    $"hips {Hips():F2}, {along:F2} m along from the middle, {sideways:F2} sideways");
                yield return Look("sea", pivot + way * 24f + Quaternion.Euler(0f, 90f, 0f) * way * 8f + Vector3.up * 3f, pivot, 2f);
                yield return Picture("sea-jetty-from-beach");
                yield return EndCamera();
                yield break;
            }
            Check("sea 7: the jetty fits at one of the four shores", false, string.Join("; ", tried.ToArray()));
        }

        // A jetty with the platform's open side against its far end: in at one, into the pool, and back.
        private IEnumerator SeaWalkIn()
        {
            UseFile(_seaClean);
            yield return Wait(1f);
            var tried = new List<string>();
            foreach (var shore in Shores)
            {
                var way = Forward(shore.z);
                var pivot = JettyPivot(shore);
                var middle = new Vector3(pivot.x, DeckTop, pivot.z) - way * 16f;
                float yaw = shore.z - 90f;   // the platform's +x, its open side, towards the shore
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Func<float, float, float, Vector3> at = (x, y, z) => { var v = middle + turn * new Vector3(x, 0f, z); v.y = y; return v; };
                var inland = new Vector3(shore.x, 0f, shore.y) + way * 3f;
                yield return EndCamera();
                BuildMode.CameraOf(Player(0))?.Stop();
                var reached = new Outcome();
                yield return Travel(inland.x, inland.z, () => Ground(inland.x, inland.z), reached);
                var ground = Ground(inland.x, inland.z);
                if (!reached.Ok || ground == null || !SeaFree(middle, yaw, -8f, 8f, -8f, 16f)) { tried.Add($"{inland:F0}: reached {reached.Ok}, or no free water for the platform"); continue; }
                var records = KitRecords("JettyParts", BuildMode.JettyKey, pivot, shore.z);
                records.AddRange(KitRecords("SeaParts", BuildMode.SeaKey, middle, yaw));
                UseFile(WithRecords(_seaClean, new StringBuilder(string.Join(",", records.ToArray()))));
                var built = new Outcome();
                yield return Until(() => Parts().Count == records.Count, 40f, built);
                if (!built.Ok) { Check("sea 7: the jetty and the platform at it are built", false, ShapeState()); yield break; }
                yield return Wait(1f);
                yield return Look("sea", ground.Value + Vector3.up * 1.7f, middle, 2f);
                yield return Picture("sea-fence-from-shore");
                yield return EndCamera();
                yield return PlaceUp(ground.Value, pivot);
                var chr = LocalPc().GetPlayerCharacter();
                var movement = chr.GetPlayerCharacterMovement();
                Func<Vector3> local = () => Quaternion.Inverse(turn) * (Hips() - middle);
                Func<string> state = () => $"in water {movement.IsInWater()}, dead {chr.IsDead()}, {local():F2} in the platform, y {Hips().y:F2}";
                yield return WalkTowards(pivot - way * 6f, 20f);
                yield return WalkTowards(at(4f, DeckTop, 0f), 6f);
                Check("sea 7: from the beach over the jetty onto the deck", !chr.IsDead() && local().x < 6f && Mathf.Abs(local().z) < 4f && Hips().y > 8.2f, state());
                yield return WalkTowards(at(-5f, DeckTop, 4f), 6f);
                yield return WalkTowards(at(-5f, DeckTop, 7.5f), 4f);
                yield return WalkTowards(at(-5f, PoolTop, 14f), 6f);
                yield return WalkTowards(at(2f, PoolTop, 12f), 4f);
                yield return Wait(3f);
                Check("sea 7: down the steps into the pool", !chr.IsDead() && movement.IsInWater() && local().z > 8.1f && local().z < 15.9f && Hips().y < 7.5f, state());
                yield return Shot("sea-in-the-pool");
                yield return WalkTowards(at(-5f, PoolTop, 14f), 5f);
                yield return WalkTowards(at(-5f, DeckTop, 4f), 8f);
                Check("sea 7: and out again, up onto the deck", !chr.IsDead() && local().z < 8f && Hips().y > 8.2f, state());
                yield return Shot("sea-from-the-deck");
                yield break;
            }
            Check("sea 7: a platform fits at the end of a jetty at one of the four shores", false, string.Join("; ", tried.ToArray()));
        }

        // ------------------------------------------------------------------ 8, 9, 10

        private IEnumerator SeaStreaming()
        {
            var arrived = new Outcome();
            var records = PlatformRecords();
            yield return SeaArrive(records, Deck(0f, 0f), arrived);
            if (!arrived.Ok) yield break;
            foreach (var round in new[] { "600 m away and back", "after a world reload" })
            {
                // Off the platform first: it stays while someone stands on it.
                yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), arrived);
                if (!arrived.Ok) { Check("sea 8: the field is reached", false, arrived.Detail); yield break; }
                var gone = new Outcome();
                yield return Until(() => Parts().Count == 0, 60f, gone);
                Check($"sea 8: {round}: far from it none of its parts is there", gone.Ok && Overlay.ShapeCount == records.Count, ShapeState());
                if (round.StartsWith("after", StringComparison.Ordinal))
                {
                    yield return ReloadWorld(arrived);
                    if (!arrived.Ok) { Check("sea 8: the world reloads", false); yield break; }
                    _store = (ModWorldStore)OverlayStore.GetValue(null);
                    ComputeMask();
                }
                yield return SeaGo(Deck(-20f, 0f), true, arrived);
                if (!arrived.Ok) yield break;
                var back = new Outcome();
                yield return Until(() => Parts().Count == records.Count, 60f, back);
                yield return StandUp(LocalPc(), Deck(0f, 0f), Deck(0f, 4f));
                yield return Wait(3f);
                Check($"sea 8: {round}: all of it is back and the character stands on it",
                    back.Ok && !LocalPc().GetPlayerCharacter().IsDead() && Hips().y > DeckTop + 0.2f && Hips().y < DeckTop + 1.5f, $"{Where(Platform)}; {ShapeState()}");
            }
        }

        private IEnumerator SeaDelete()
        {
            var arrived = new Outcome();
            var records = PlatformRecords();
            int platform = records.Count;
            records.AddRange(KitRecords("JettyParts", BuildMode.JettyKey, JettyPivot(Shores[0]), Shores[0].z));
            // The jetty is far off: in the file, not built.
            yield return SeaArrive(records, Deck(0f, 0f), arrived, platform);
            if (!arrived.Ok) yield break;
            yield return SeaGo(Deck(-20f, 0f), true, arrived);
            if (!arrived.Ok) yield break;
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, Deck(-4f, 0f, DeckTop + 5f), 12f);
            yield return LookAt(p, Deck(-4f, -4f));
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            yield return Shot("sea-delete-window");
            bool pressed = KitProbe.Press(p, $"Delete platform ({platform} parts)");
            var asked = new Outcome();
            yield return AnswerDelete(true, asked, "sea-delete-question");
            yield return Wait(1f);
            var feed = NotifyFeed(LocalPc());
            Check("sea 9: 'Delete platform' asks and takes all of it; the jetty stays",
                pressed && asked.Ok && ShapeRecs().Count == 3 && Count(FileText(), "\"kit\"\\s*:\\s*\"kit\\.jetty\"") == 3 && Parts().Count == 0
                    && feed.Contains("Sea platform deleted."),
                $"pressed {pressed}, asked {asked.Ok} {asked.Detail}, feed [{string.Join(" | ", feed.ToArray())}], {ShapeState()}");
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator SeaPictures()
        {
            var arrived = new Outcome();
            var records = PlatformRecords();
            yield return SeaArrive(records, Deck(0f, -2f), arrived);
            if (!arrived.Ok) yield break;
            var weathers = FindWeathers("sea");
            SetWeather(weathers.Clear);
            yield return SetHour(90f);
            yield return PlaceUp(Deck(0f, -2f), Deck(0f, 12f));
            yield return Wait(2f);
            yield return Shot("sea-deck-view");
            // The pool's fence from the deck and from the water.
            yield return Look("sea", Platform + new Vector3(-2f, 1.6f, 2f), Platform + new Vector3(4f, 0f, 14f), 2f);
            yield return Picture("sea-fence-from-deck");
            yield return Look("sea", Platform + new Vector3(-2f, -1.1f, 10f), Platform + new Vector3(6f, -0.6f, 15.5f), 2f);
            yield return Picture("sea-fence-from-pool");
            // Each: name, from, to (relative to the pivot, at sea level).
            var views = new[]
            {
                ("sea-pool", new Vector3(5f, 4.5f, 22f), new Vector3(0f, -0.5f, 12f)),
                ("sea-under-deck", new Vector3(12f, 0.5f, -3f), new Vector3(0f, 0.3f, 3f)),
                ("sea-under-water", new Vector3(12f, -1.5f, 2f), new Vector3(0f, -1.5f, 4f)),
                ("sea-from-far", new Vector3(50f, 12f, 45f), new Vector3(0f, 0f, 3f)),
            };
            foreach (var (name, from, to) in views)
            {
                yield return Look("sea", new Vector3(Platform.x + from.x, SeaLevel + from.y, Platform.z + from.z), new Vector3(Platform.x + to.x, SeaLevel + to.y, Platform.z + to.z), 2f);
                yield return Picture(name);
            }
            yield return SetHour(270f);
            yield return Look("sea", Platform + new Vector3(22f, 8f, 26f), Platform + new Vector3(0f, -1f, 3f), 2f);
            yield return Picture("sea-night");
            yield return SetHour(90f);
            SetWeather(weathers.Heavy);
            yield return Look("sea", Platform + new Vector3(16f, 7f, 20f), Platform, 10f);
            yield return Picture("sea-rain");
            SetWeather(weathers.Clear);
            yield return EndCamera();
            Check("sea 10: the platform was there for its pictures", Parts().Count == records.Count, ShapeState());
        }

        // ------------------------------------------------------------------ 11, 12, 13

        private static Vector3 SeaPad => Deck(-6f, -6f);

        private static bool SeaOnPad(Vector3 hips)
        {
            float up = hips.y - 8.1f;
            return new Vector2(hips.x - SeaPad.x, hips.z - SeaPad.z).magnitude <= 2f && up >= 0.2f && up <= 1.3f;
        }

        private static bool BackOnPad(Death d) => d.Stayed && d.Seconds <= SpawnTime && SeaOnPad(d.First) && SeaOnPad(d.Hips);

        /// <summary>Walks off the deck's open side and drowns there. Waits first: two quick deaths on a pad leave it out.</summary>
        private IEnumerator WalkOff(Death d, float fromX)
        {
            yield return Wait(9f);
            var there = new Outcome();
            yield return WaitCharacter(LocalPc(), there, 60f);
            yield return PlaceUp(Deck(fromX, 0f), Deck(20f, 0f));
            d.Old = CharacterId(LocalPc());
            yield return WalkTowards(Deck(14f, 0f), 4f);
            yield return Await(SpawnTime, d);
        }

        private IEnumerator SeaDrown()
        {
            foreach (bool house in new[] { false, true })
            {
                var records = PlatformRecords();
                if (house) records.AddRange(HouseOnDeck());
                var arrived = new Outcome();
                yield return SeaArrive(records, Deck(6f, 0f), arrived);
                if (!arrived.Ok) yield break;
                var d = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return WalkOff(d, house ? 6f : 4f);
                    Check($"sea 11: off the open side{(house ? ", with the house on the deck," : "")} they drown and come back on the deck's pad",
                        BackOnPad(d), Came(d, SeaPad, log));
                }
                yield return Shot(house ? "sea-back-on-deck-house" : "sea-back-on-deck");
            }
        }

        private IEnumerator SeaDrownTwo()
        {
            var arrived = new Outcome();
            yield return SeaArrive(PlatformRecords(), Deck(4f, 0f), arrived);
            if (!arrived.Ok) yield break;
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("sea 12: a second local player joins and has a character", false, ViewportRects()); yield break; }
            var pc2 = LastJoined;
            yield return Wait(9f);
            yield return StandUp(LocalPc(), Deck(4f, -2f), Deck(20f, -2f));
            yield return StandUp(pc2, Deck(4f, 2f), Deck(20f, 2f));
            var one = Expect(LocalPc());
            var two = Expect(pc2);
            using (var log = new LogCapture(true))
            {
                LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(Deck(11f, -2f, 4.5f), Quaternion.identity, true);
                pc2.GetPlayerCharacter().SetPlayerPositionAndRotation(Deck(11f, 2f, 4.5f), Quaternion.identity, true);
                yield return Await(SpawnTime, one, two);
                float apart = Vector2.Distance(new Vector2(one.Hips.x, one.Hips.z), new Vector2(two.Hips.x, two.Hips.z));
                Check("sea 12: two who drown together both come back on the deck, 1 m apart or more",
                    BackOnPad(one) && BackOnPad(two) && apart >= 1f, $"{apart:F2} m apart; 1: {Came(one, SeaPad)}; 2: {Came(two, SeaPad, log)}");
            }
        }

        private IEnumerator SeaNoPad()
        {
            var records = PlatformRecords();
            var arrived = new Outcome();
            yield return SeaArrive(records, Deck(0f, 0f), arrived);
            if (!arrived.Ok) yield break;
            yield return Wait(9f);
            var menu = UnitySingleton<UIPauseMenuCanvas>.Instance;
            if (menu == null) Check("sea 13: the game has a pause menu", false);
            else
            {
                var paused = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    menu.ShowPauseMenu(LocalPc());
                    yield return Wait(1f);
                    menu.OnRespawnButtonClicked();
                    yield return Await(SpawnTime, paused);
                    Check("sea 13: the pause menu's Respawn on the deck goes to a bus stop", AtStop(paused) && !SeaOnPad(paused.Hips), Came(paused, SeaPad, log));
                }
            }
            yield return SeaArrive(records, Deck(4f, 0f), arrived);
            if (!arrived.Ok) yield break;
            var pad = PadNear(SeaPad);
            bool deleted = pad != null && Overlay.Delete(pad);
            yield return Wait(1f);
            var d = Expect(LocalPc());
            using (var log = new LogCapture(true))
            {
                yield return WalkOff(d, 4f);
                Check("sea 13: with only the spawn point deleted, drowning ends at a bus stop",
                    deleted && Overlay.ShapeCount == records.Count - 1 && AtStop(d) && !SeaOnPad(d.Hips), $"deleted {deleted}, {Came(d, SeaPad, log)}");
            }
        }
    }
}
