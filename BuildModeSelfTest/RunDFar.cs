// s:far, version 0.4.0: a guest without mods, far from the host, finds the placed things.
// Two PCs: the host is this self-test ([SelfTest] NetRole = host), the other PC runs a test helper that obeys banners
// ("WS2 <seq> <word> <delay>") and logs what it has. Words, with "rund mods:build": s:farold (part A, on a MapOverlay
// without the change), s:far (B C D E F G K), s:farbig (I H J, many things). Sites: [SelfTest] FarSites = "hx,hz;px,pz;qx,qz".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string FarOldWord = "s:farold", FarWord = "s:far", FarBigWord = "s:farbig";
        private const string FarFlag = "24120db022d720948a0feb1e501c09b1", FarBall = "699aa1bdd52eb604c8d90e10550c36ec",
            FarLamp = "b61a5ed89b48be84b8f9615f9ef243ed", FarDoor = "2176289d27472fa49b0d29f99ccf31b2",
            FarButton = "cfc1d20332626084caaa5a79a80b1ef8", FarCart = "851983948f303334abbb2e15d3fd6673",
            FarBag = "46352a69b4f986940bf8a1677107f68a", FarChair = "dcf0a5cddaeb7de48b3e9ea37dde583e",
            FarDriven = "839ef1a56acd82e4f90dd744a484d5da";

        // 20 kinds: the game's chairs.
        private static readonly string[] FarKinds =
        {
            "71fc4615e991ac14eb7c196823b22817", "dcf0a5cddaeb7de48b3e9ea37dde583e", "7b868398c48f9704fa3981327fd65094",
            "c157b3cbfae5dd44e83d9c7d7b8acfeb", "b4308e58e5f42e641808c44accf9ca81", "d7f5409e4fd8a7243aab4cf8d1a20a47",
            "8b07fe22c88a2114092f0296ecf7b3cd", "3a5e2e0b3c651aa4b89560e0139aa263", "cdd7dee5e9a7a8f4e94e511f30ce5058",
            "5503a82a781bf4a418e9412b2ed7b202", "fdf46fe0f329ae84db0dbb73ae7130c0", "27bfb35903d157d44a997df93834bac6",
            "8a503ea6e991b6f459ea19a4ec0d1e0e", "fd8167bc3b1235c4ca1d6eb6f018474d", "fc580d7f32f785f4b91e5ab87f63ab59",
            "81fa3ecafc447594e9bf95bba0f662dd", "27b6fd6879866b541b50533a039e8c15", "2e4d03e69812aa34281f0d1a92fa4625",
            "110f9672af92b1742a85a890baacf52d", "f0c4b52a24437554295389edc1d4afe6",
        };

        private sealed class FarThing
        {
            public string Id, Key, Group;
            public Vector3 At;
            public bool Loose, Shape, There;
            public int Made, Removed, Remade;
            public float RemovedAt = -100f;
        }

        private readonly List<FarThing> _far = new List<FarThing>();
        private Vector3 _farH, _farP, _farQ, _farFloor;
        private readonly List<float> _farRoad = new List<float>();   // ground height at each road flag
        private int _farOrder, _farSlow;
        private float _farWorst, _farPieceWorst, _farPieceSum;
        private bool _farReady, _farTracking;
        private LogCapture _farLog;
        private Dictionary<string, ModWorldObject> _farPlaced;
        private HashSet<string> _farComing;

        // One build serves s:far, s:farbig and s:looks (RunDLooks.cs): the word picks whose host hooks run.
        protected override float NetCaseLimit => MapLoadsAsked ? 4200f : JointAsked ? 900f : LooksAsked ? 1200f : 1500f;

        protected override IEnumerator HostBeforeJoin() => MapLoadsAsked ? MlBeforeJoin() : JointAsked ? JointBeforeJoin() : LooksAsked ? LooksBeforeJoin() : FarBeforeJoin();

        protected override IEnumerator HostCases() => MapLoadsAsked ? MlCases() : JointAsked ? JointCases() : LooksAsked ? LooksCases() : FarCases();

        private bool FarAsked => Words.Contains(FarOldWord) || Words.Contains(FarWord) || Words.Contains(FarBigWord);

        private static string FarUtc => DateTime.UtcNow.ToString("HHmmss.fff", CultureInfo.InvariantCulture);
        private static string FarN(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
        private static string FarV(Vector3 v) => FarN(v.x) + "," + FarN(v.y) + "," + FarN(v.z);
        private static void FarSay(string text) => Info("FAR " + text + " utc=" + FarUtc);

        private static PlayerController FarPc() => RemotePlayer?.GameController as PlayerController;
        private static PlayerCharacter FarGuest() { var pc = FarPc(); return pc ? pc.GetPlayerCharacter() : null; }
        private static Vector3 FarGuestAt() { var g = FarGuest(); return g ? FarPc().GetPlayerTransform().position : Vector3.zero; }

        // ------------------------------------------------------------------ before the guest: the world

        private IEnumerator FarBeforeJoin()
        {
            if (!FarAsked) yield break;
            _farLog = new LogCapture(true);
            _catStop = null;
            if (!Words.Contains("rund") || !RunLocked("rund")) { Check("far: the words have rund and the run's world is locked", false, _only.Value); yield break; }
            BuildMode.NoMenuAtStart = true;
            yield return Guard("far: the start", RunaStart(false), 420f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("far: a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            _farPlaced = (Dictionary<string, ModWorldObject>)AccessTools.Field(typeof(Overlay), "Placed").GetValue(null);
            _farComing = (HashSet<string>)AccessTools.Field(typeof(Overlay), "Coming").GetValue(null);
            yield return Guard("far: the world", FarWorld(), 600f);
        }

        private IEnumerator FarWorld()
        {
            var text = BindConfig("SelfTest", "FarSites", "625,-1172;-296,-552;-442,333", "s:far: host, P and Q as x,z;x,z;x,z.").Value;
            var sites = text.Split(';').Select(s => s.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            _farH = new Vector3(sites[0][0], 30f, sites[0][1]);
            _farP = new Vector3(sites[1][0], 30f, sites[1][1]);
            _farQ = new Vector3(sites[2][0], 30f, sites[2][1]);

            var spot = new Outcome();
            yield return FarFreeSite("Q", _farQ, new[] { -22f, 22f, -22f, 22f }, new[] { new Vector2(660f, -1160f), new Vector2(625f, -1120f), new Vector2(700f, -1200f) }, v => _farQ = v, spot);
            Check("far: Q is dry, level, open ground", spot.Ok, FarV(_farQ));
            if (!spot.Ok) yield break;
            yield return FarFreeSite("P", _farP, new[] { -12f, 12f, -22f, 14f }, FarAwayFromQ(new[] { new Vector2(-530f, -661f), new Vector2(-625f, -544f), new Vector2(-509f, -778f), new Vector2(-714f, -310f), new Vector2(-831f, -310f) }), v => _farP = v, spot);
            Check("far: P is dry, level, open ground", spot.Ok, FarV(_farP));
            if (!spot.Ok) yield break;
            _farFloor = OnGround(_farP + new Vector3(0f, 0f, -20f));
            _farRoad.Clear();
            if (Words.Contains(FarWord))
                for (int i = 1; i <= 10; i++)
                {
                    float y = _farP.y;
                    yield return FarSite("road " + i, _farP + new Vector3(150f * i, 0f, 0f), v => y = v.y, spot);
                    _farRoad.Add(y);
                }
            yield return FarFreeSite("H", _farH, new[] { -2f, 14f, -2f, 14f }, FarAwayFromQ(new[] { new Vector2(-625f, -544f), new Vector2(-714f, -310f), new Vector2(-831f, -310f), new Vector2(-458f, -19f), new Vector2(-509f, -778f), new Vector2(625f, -1172f) }), v => _farH = v, spot);
            Check("far: H is dry, level, open ground", spot.Ok, FarV(_farH));
            if (!spot.Ok) yield break;

            _far.Clear();
            FarGrid("H", _farH + new Vector3(8f, 0f, 8f), 20, 5, 2f, 0f);
            FarAtP();
            if (Words.Contains(FarWord))
            {
                for (int i = 0; i < 10; i++) FarAdd("road", "road-" + (i + 1), FarFlag, new Vector3(_farP.x + 150f * (i + 1), _farRoad[i], _farP.z));
                FarGrid("Q", _farQ, 300, 18, 1.8f, 3f);
            }
            if (Words.Contains(FarBigWord)) FarGrid("Q", _farQ, 1000, 33, 1.3f, 2f);
            FarWrite();
            _farReady = spot.Ok;
            if (!_farTracking) { _farTracking = true; StartCoroutine(FarTrack()); }
            yield return Wait(5f);
            Check("far: the host has its own 20 things", FarHave("H") == 20, $"{FarHave("H")} of 20");
        }

        // The asked place, else the first of the others, where the area the things go on (x0, x1, z0, z1 beside the site) is
        // above the sea, level within 1 m and has at most 3 colliders from 0.3 to 4 m up. Measured a few seconds after the
        // landing: a town's streets and houses appear after its terrain.
        private IEnumerator FarFreeSite(string name, Vector3 asked, float[] area, Vector2[] others, Action<Vector3> found, Outcome o)
        {
            foreach (var c in new[] { new Vector2(asked.x, asked.z) }.Concat(others))
            {
                var travel = new Outcome();
                yield return Travel(c.x, c.y, () => Ground(c.x, c.y), travel);
                if (!travel.Ok) { FarSay($"site {name} NOGROUND at={FarN(c.x)},{FarN(c.y)}"); continue; }
                yield return Wait(4f);
                var ground = Ground(c.x, c.y);
                if (ground == null) { FarSay($"site {name} NOGROUND at={FarN(c.x)},{FarN(c.y)}"); continue; }
                var site = ground.Value;
                var player = LocalPc().GetPlayerTransform().root;
                var inWay = new HashSet<Collider>();
                int none = 0;
                float low = site.y, high = site.y;
                for (float x = area[0] + 2f; x < area[1]; x += 4f)
                    for (float z = area[2] + 2f; z < area[3]; z += 4f)
                    {
                        var g = Ground(site.x + x, site.z + z);
                        if (g == null) { none++; continue; }
                        low = Mathf.Min(low, g.Value.y);
                        high = Mathf.Max(high, g.Value.y);
                        foreach (var col in Physics.OverlapBox(g.Value + Vector3.up * 2.15f, new Vector3(2f, 1.85f, 2f), Quaternion.identity, _mask, QueryTriggerInteraction.Ignore))
                            if (!Ignored(col) && col.transform.root != player) inWay.Add(col);
                    }
                bool ok = none == 0 && low > 8f && high - low <= 1f && inWay.Count <= 3;
                FarSay($"site {name} {(ok ? "ground" : "REFUSED")} at={FarV(site)} low={FarN(low)} high={FarN(high)} noGround={none} inTheWay={inWay.Count} "
                    + string.Join(";", inWay.Take(5).Select(col => col.transform.root.name + "/" + col.name).ToArray()));
                if (!ok) continue;
                found(site);
                o.Ok = true;
                yield break;
            }
            o.Ok = false;
        }

        private Vector2[] FarAwayFromQ(Vector2[] places) => places.Where(c => Vector2.Distance(c, new Vector2(_farQ.x, _farQ.z)) > 700f).ToArray();

        private IEnumerator FarSite(string name, Vector3 at, Action<Vector3> found, Outcome o)
        {
            yield return Travel(at.x, at.z, () => Ground(at.x, at.z), o);
            var on = o.Ok ? OnGround(at) : at;
            if (o.Ok) found(on);
            FarSay($"site {name} {(o.Ok ? "ground" : "NOGROUND")} at={FarV(on)}");
        }

        private void FarAdd(string group, string id, string key, Vector3 at, bool loose = false, bool shape = false) =>
            _far.Add(new FarThing { Id = "far-" + id, Key = key, Group = group, At = at, Loose = loose, Shape = shape });

        // `count` things of 20 kinds in rows of `wide`, round `centre`, none within `hole` of it.
        private void FarGrid(string group, Vector3 centre, int count, int wide, float apart, float hole)
        {
            float half = (wide - 1) * apart / 2f;
            for (int i = 0, n = 0; n < count; i++)
            {
                var off = new Vector3(i % wide * apart - half, 0f, i / wide * apart - half);
                if (off.magnitude < hole) continue;
                FarAdd(group, group.ToLowerInvariant() + "-" + n, FarKinds[n % FarKinds.Length], centre + off);
                n++;
            }
        }

        private void FarAtP()
        {
            var p = _farP;
            FarAdd("P", "flag", FarFlag, OnY(p, -4f, 4f));
            FarAdd("P", "ball", FarBall, OnY(p, 0f, 4f) + Vector3.up * 1.5f, true);
            FarAdd("P", "lamp", FarLamp, OnY(p, 4f, 4f));
            FarAdd("P", "door", FarDoor, OnY(p, 8f, 12f));
            FarAdd("P", "button", FarButton, OnY(p, 0f, 12f));
            FarAdd("P", "cart", FarCart, OnY(p, -10f, -4f));
            FarAdd("unsafe", "bag", FarBag, OnY(p, 8f, -4f) + Vector3.up * 0.3f);
            var top = _farFloor + Vector3.up * 3f;
            foreach (var (x, z) in new[] { (-2f, -2f), (2f, -2f), (-2f, 2f), (2f, 2f) })
                FarAdd("floor", $"floor{x}{z}", "floor", top + new Vector3(x, 0f, z), false, true);
            FarAdd("floor", "ramp", "ramp", top + new Vector3(-2f, 0f, 4f), false, true);
            FarAdd("P", "chair", FarChair, top + new Vector3(2f, 0.05f, -2f));
        }

        private static Vector3 OnY(Vector3 p, float x, float z) => new Vector3(p.x + x, p.y, p.z + z);

        private void FarWrite()
        {
            var to = new StringBuilder();
            foreach (var t in _far)
            {
                if (t.Shape)
                {
                    bool ramp = t.Key == "ramp";
                    RundLine(to, t.Id, t.Key, t.At, 0f, 4f, ramp ? 3f : 0.25f, ramp ? 6f : 4f);
                    continue;
                }
                if (to.Length > 0) to.Append(',');
                var line = RunaLine(t.Id, t.Key, Catalogue.Find(t.Key)?.Name ?? t.Key, t.At);
                if (t.Loose) line = line.Replace("\"physics\":false", "\"physics\":true");
                if (t.Id == "far-button") line = line.Substring(0, line.Length - 1) + ",\"links\":[\"far-door\"]}";
                to.Append(line);
            }
            foreach (var t in _far) { t.There = false; t.Made = t.Removed = t.Remade = 0; t.RemovedAt = -100f; }
            Check("far: the records are written", UseFile(WithRecords(RundEmpty(), to)), _far.Count + " records");
            foreach (var g in _far.GroupBy(t => t.Group))
                FarSay($"records group={g.Key} count={g.Count()} known={g.Count(t => t.Shape || ModWorldObjects.IsKnown(t.Key))}");
            foreach (var t in _far)
                Info($"FAR expect g={t.Group} id={t.Id} key={t.Key} pos={FarV(t.At)} loose={(t.Loose ? 1 : 0)} shape={(t.Shape ? 1 : 0)}");
        }

        // Every frame: which things stand, how often each was made and taken away, the slowest frame, the mod's own time.
        private IEnumerator FarTrack()
        {
            while (true)
            {
                float ms = Time.unscaledDeltaTime * 1000f, pieces = (float)FrameCost.Last[FrameCost.Pieces], now = Time.realtimeSinceStartup;
                if (ms > _farWorst) _farWorst = ms;
                if (ms > 100f) _farSlow++;
                if (pieces > _farPieceWorst) _farPieceWorst = pieces;
                _farPieceSum += pieces;
                foreach (var t in _far)
                {
                    if (t.Shape) continue;
                    bool there = _farPlaced.TryGetValue(t.Id, out var o) && o.IsValid;
                    if (there && !t.There) { t.Made++; if (now - t.RemovedAt < 10f) t.Remade++; }
                    if (!there && t.There) { t.Removed++; t.RemovedAt = now; }
                    t.There = there;
                }
                yield return null;
            }
        }

        private void FarMark() { _farWorst = _farPieceWorst = _farPieceSum = 0f; _farSlow = 0; }

        private string FarCost() => $"hostWorstFrameMs={_farWorst:F0} framesOver100ms={_farSlow} piecesWorstMs={_farPieceWorst:F1} piecesSumMs={_farPieceSum:F0}";

        private int FarHave(string group) => _far.Count(t => t.Group == group && _farPlaced.TryGetValue(t.Id, out var o) && o.IsValid);
        private int FarCount(string group) => _far.Count(t => t.Group == group);
        private GameObject FarObject(string id) => _farPlaced.TryGetValue("far-" + id, out var o) && o.IsValid ? o.GameObject : null;

        // ------------------------------------------------------------------ the guest

        private IEnumerator FarTell(string word, float wait = 1f)
        {
            if (RemotePlayer == null) { FarSay("ORDER not sent (no guest) " + word); yield break; }
            var sent = ModNotify.Banner(this, RemotePlayer, "WS2 " + ++_farOrder + " " + word + " 0");
            FarSay($"order {_farOrder} {word} sent {sent}");
            yield return Wait(wait);
        }

        private IEnumerator FarPut(Vector3 at)
        {
            var player = RemotePlayer;
            if (player == null) yield break;
            bool done = false;
            string said = "no answer";
            player.Teleport(this, at, null, r => { done = true; said = r.ToString(); });
            yield return Until(() => done, 20f, new Outcome());
            FarSay($"teleport to={FarV(at)} answer={said} guest={FarV(FarGuestAt())}");
        }

        private IEnumerator FarGuestIn(float limit, Outcome o)
        {
            yield return Until(() => FarGuest(), limit, o);
            if (o.Ok) yield return Wait(5f);
            FarSay($"guest in={o.Ok} after={o.Seconds:F0}s at={FarV(FarGuestAt())}");
        }

        private IEnumerator FarCases()
        {
            if (!FarAsked || !_farReady) { if (FarAsked) Check("far: the world was made", false); yield break; }
            var o = new Outcome();
            yield return FarGuestIn(120f, o);
            Check("far: the guest is in with a character", o.Ok);
            if (!o.Ok) yield break;
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            world.SetViewDistance(4f);
            FarSay("view=4");
            if (Words.Contains(FarOldWord)) yield return Guard("far A: the fault", FarA(), 120f);
            if (Words.Contains(FarWord))
            {
                yield return Guard("far B C: what stands at P", FarBC(), 200f);
                yield return Guard("far D: the floor and the ramp", FarD(), 120f);
                yield return Guard("far E: the road, view 4", FarE(4, FarUtc), 200f);
                world.SetViewDistance(5f);
                FarSay("view=5");
                yield return Guard("far E: the road, view 5", FarE(5, FarUtc), 200f);
                world.SetViewDistance(4f);
                yield return Guard("far F: 300 things", FarF(), 120f);
                yield return Guard("far G: the button", FarG(), 120f);
                FarK("s:far");
            }
            if (Words.Contains(FarBigWord)) yield return Guard("far I H J: many things", FarBig(world), 1200f);
            yield return FarTell("bye", 6f);   // the host quits after this: the order has to get there first
            RundErrors("far", _farLog);
            if (_runaArmed) CatUnchanged("s:far");
        }

        private IEnumerator FarA()
        {
            yield return FarPut(_farP + new Vector3(0f, 1f, -6f));
            yield return Wait(10f);
            yield return FarTell("list:A", 3f);
            yield return FarTell("picture", 2f);
            Check("A: the fault is shown, the host has none of the things at P", FarHave("P") == 0, $"{FarHave("P")} of {FarCount("P")}");
        }

        private IEnumerator FarBC()
        {
            yield return FarPut(_farP + new Vector3(0f, 1f, -6f));
            yield return Wait(10f);
            yield return FarTell("list:B", 3f);
            yield return FarTell("picture", 2f);
            yield return FarTell($"look:{FarV(_farP + new Vector3(0f, 14f, -26f))}>{FarV(_farP)}", 3f);
            foreach (var t in _far.Where(t => t.Group == "P" && !t.Loose))
            {
                var go = FarObject(t.Id.Substring(4));
                float off = go ? Vector3.Distance(go.transform.position, t.At) : -1f;
                bool origin = go && go.transform.position.magnitude < 1f;
                Check($"B: {t.Id} stands on the host where its record says", go && off < 0.3f && !origin,
                    go ? $"{off:F2} m off, at {FarV(go.transform.position)}{(origin ? " ORIGIN" : "")}" : "not there");
            }
            Check("B: the money bag is not made with a guest", FarHave("unsafe") == 0);
            yield return Wait(20f);
            var ball = FarObject("ball");
            float ground = ball ? RundBare(ball.transform.position).y : 0f;
            FarSay(ball ? $"C host ball={FarV(ball.transform.position)} ground={FarN(ground)}" : "C host ball gone");
            yield return FarTell("list:C", 3f);
            Check("C: after 30 s the ball lies on the ground on the host", ball && ball.transform.position.y > ground - 0.2f && ball.transform.position.y < ground + 3f,
                ball ? $"y {ball.transform.position.y:F2}, ground {ground:F2}" : "gone");
        }

        private IEnumerator FarD()
        {
            var top = _farFloor + Vector3.up * 3f;
            yield return FarPut(top + new Vector3(-2f, 1f, -2f));
            yield return Wait(4f);
            yield return FarTell("picture", 2f);
            float y0 = FarGuestAt().y;
            yield return FarTell("rec:D:10", 0f);
            yield return FarTell("walkyaw:0", 0f);
            float t0 = Time.realtimeSinceStartup, next = t0, onFloorLow = float.MaxValue, onRampLow = float.MaxValue;
            var text = new StringBuilder();
            while (Time.realtimeSinceStartup - t0 < 4f)
            {
                var at = FarGuestAt();
                if (at.z < _farFloor.z + 4f) onFloorLow = Mathf.Min(onFloorLow, at.y);
                else if (at.z < _farFloor.z + 10f) onRampLow = Mathf.Min(onRampLow, at.y);
                if (Time.realtimeSinceStartup >= next) { next += 0.1f; text.Append(FarV(at)).Append(';'); }
                yield return null;
            }
            yield return FarTell("calm", 3f);
            FarSay($"D hostHT start={FarN(y0)} floorTop={FarN(top.y)} {text}");
            Check("D: the guest stays on the floor", y0 > top.y && onFloorLow > top.y, $"start {y0:F2}, lowest on the floor {onFloorLow:F2}, floor {top.y:F2}");
            Check("D: the guest goes down with the ramp", onRampLow < y0 - 1f && onRampLow > _farFloor.y, $"lowest on the ramp {onRampLow:F2}");
        }

        // The guest sits in a car of the game's; this PC sets its speed, so that no road is needed. In the air over P's line.
        private IEnumerator FarE(int view, string tag)
        {
            float alt = _farRoad.Max() + 20f, endX = _farP.x + 1550f;
            var from = new Vector3(_farP.x, alt, _farP.z);
            yield return FarPut(_farP + new Vector3(-3f, 1f, 0f));
            yield return Wait(8f);
            GameObject car = null;
            ModWorldObject spawned = null;
            ModWorldObjects.Spawn(FarDriven, from, Quaternion.Euler(0f, 90f, 0f), (r, made) =>
            {
                FarSay($"E{view} car spawn {r}");
                if (made != null) { spawned = made; car = made.GameObject; }
            });
            yield return Until(() => car, 20f, new Outcome());
            var rb = car ? car.GetComponentInChildren<Rigidbody>() : null;
            var seat = car ? car.GetComponentInChildren<ActionEnterExitInteract>() : null;
            if (!rb || !seat) { Check($"E view {view}: a car to drive", false); yield break; }
            rb.isKinematic = true;
            yield return FarPut(from + new Vector3(0f, 1f, 3f));
            seat.RequestEnter(FarPc());
            var sat = new Outcome();
            yield return Until(() => seat.GetDriverController() == FarPc(), 15f, sat);
            Check($"E view {view}: the guest is at the wheel", sat.Ok);
            var flags = _far.Where(t => t.Group == "road").ToList();
            var world = UnityEngine.Object.FindObjectOfType<WorldManager>();
            var squares = new HashSet<Vector2Int>();
            var loaded = new float[flags.Count];
            var asked = new float[flags.Count];
            var made = new float[flags.Count];
            var ahead = new float[flags.Count];
            yield return FarTell($"seen:90:E{view}", 2f);
            yield return FarTell("gas", 0f);
            rb.isKinematic = false;
            float t0 = Time.realtimeSinceStartup, next = 0f, look = 0f;
            var gx = FarGuestAt().x;
            bool pictured = false;
            FarMark();
            while (car && rb.position.x < endX && Time.realtimeSinceStartup - t0 < 80f)
            {
                var p = rb.position;
                rb.velocity = new Vector3(30f, (alt - p.y) * 3f, (_farP.z - p.z) * 3f);
                rb.angularVelocity = Vector3.zero;
                rb.rotation = Quaternion.Euler(0f, 90f, 0f);
                float now = Time.realtimeSinceStartup;
                if (now >= look)
                {
                    look = now + 0.1f;
                    squares.Clear();
                    ModWorld.LoadedSquares(squares);
                    for (int i = 0; i < flags.Count; i++)
                    {
                        var f = flags[i];
                        if (loaded[i] == 0f && squares.Contains(WorldManager.WorldToChunkSpace(f.At))) { loaded[i] = now; FarSay($"E{view} {f.Id} square-loaded ahead={f.At.x - FarGuestAt().x:F0}"); }
                        if (asked[i] == 0f && _farComing.Contains(f.Id)) { asked[i] = now; FarSay($"E{view} {f.Id} asked ahead={f.At.x - FarGuestAt().x:F0}"); }
                        if (made[i] == 0f && _farPlaced.TryGetValue(f.Id, out var o) && o.IsValid)
                        {
                            made[i] = now; ahead[i] = f.At.x - FarGuestAt().x;
                            FarSay($"E{view} {f.Id} made ahead={ahead[i]:F0}");
                        }
                    }
                }
                if (now >= next) { next = now + 1f; FarSay($"E{view} car={FarV(rb.position)} guest={FarV(FarGuestAt())} mps={rb.velocity.x:F1}"); }
                if (!pictured && FarGuestAt().x > _farP.x + 250f) { pictured = true; yield return FarTell("picture", 0f); }
                yield return new WaitForFixedUpdate();
            }
            yield return FarTell("calm", 1f);
            float moved = FarGuestAt().x - gx;
            var got = Enumerable.Range(0, flags.Count).Where(i => made[i] > 0f).Select(i => ahead[i]).OrderBy(v => v).ToList();
            float median = got.Count > 0 ? got[got.Count / 2] : -1f;
            Check($"E view {view}: the guest was driven past all flags", moved > 1450f, $"{moved:F0} m");
            Check($"E view {view}: every flag is made ahead of the guest, median 40 m or more", got.Count == flags.Count && got.All(v => v > 0f) && median >= 40f,
                $"{got.Count} of {flags.Count}, least {(got.Count > 0 ? got[0] : -1f):F0} m, median {median:F0} m; {FarCost()}");
            seat.EvacuatePlayer(FarPc(), false);
            yield return Wait(2f);
            if (spawned != null && spawned.IsValid) spawned.Delete();
            yield return FarPut(_farP + new Vector3(0f, 1f, -6f));
            yield return Wait(5f);
        }

        // Until the host has all of a group; the guest's own count is in its log.
        private IEnumerator FarAll(string tag, string group, float limit)
        {
            float t0 = Time.realtimeSinceStartup;
            var o = new Outcome();
            yield return Until(() => FarHave(group) == FarCount(group), limit, o);
            float took = Time.realtimeSinceStartup - t0;
            yield return Wait(8f);
            FarSay($"{tag} host have={FarHave(group)}/{FarCount(group)} seconds={(o.Ok ? took.ToString("F1", CultureInfo.InvariantCulture) : "never")} {FarCost()}");
        }

        private IEnumerator FarF()
        {
            yield return FarTell("watch:300", 2f);
            FarMark();
            yield return FarPut(_farQ + new Vector3(0f, 1f, 0f));
            float t0 = Time.realtimeSinceStartup;
            yield return FarAll("F", "Q", 30f);
            Check("F: all 300 are on the host within 30 s", FarHave("Q") == FarCount("Q"), $"{FarHave("Q")}, {Time.realtimeSinceStartup - t0 - 8f:F1} s");
            yield return FarTell("picture", 2f);
            yield return FarTell($"look:{FarV(_farQ + new Vector3(0f, 25f, -35f))}>{FarV(_farQ)}", 3f);
            yield return FarTell("list:F", 4f);
        }

        private IEnumerator FarG()
        {
            var button = _far.First(t => t.Id == "far-button").At;
            yield return FarPut(_farP + new Vector3(0f, 1f, -6f));
            yield return Wait(8f);
            var door = FarObject("door");
            var scripts = door ? Scripts(door, "AutomaticDoor") : null;
            Func<string> state = () => scripts == null || scripts.Count == 0 ? "none" : string.Join(",", scripts.Select(c => (Member(c, "IsOpen,bIsOpen") ?? "?").ToString()).ToArray());
            var shut = state();
            yield return FarPut(button + Vector3.up * 1f);
            yield return Wait(4f);
            var open = state();
            FarSay($"G door shut={shut} standing={open} guest={FarV(FarGuestAt())}");
            yield return FarTell("list:G", 3f);
            var d = _far.First(t => t.Id == "far-door").At;
            yield return FarTell($"look:{FarV(d + new Vector3(-5f, 4f, -9f))}>{FarV(d + Vector3.up * 1.5f)}", 2f);
            yield return FarTell("picture", 2f);
            Check("G: the door was shut and opens while the guest stands on the button", shut.IndexOf("True", StringComparison.Ordinal) < 0 && open.Contains("True"), $"{shut} -> {open}");
        }

        private void FarK(string tag)
        {
            foreach (var g in _far.Where(t => !t.Shape).GroupBy(t => t.Group))
                FarSay($"K {tag} group={g.Key} things={g.Count()} made={g.Sum(t => t.Made)} removed={g.Sum(t => t.Removed)} madeAgainWithin10s={g.Sum(t => t.Remade)} mostForOne={g.Max(t => t.Made)}");
            var again = _far.Where(t => t.Remade > 0).Select(t => t.Id).ToList();
            Check($"K {tag}: nothing was taken away and made again within 10 s", again.Count == 0, $"{again.Count}: {string.Join(", ", again.Take(8).ToArray())}");
        }

        private IEnumerator FarBig(WorldManager world)
        {
            var o = new Outcome();
            var atQ = _farQ + new Vector3(0f, 1f, 0f);

            // H, arriving: the guest is in already and comes to where the things are.
            yield return FarTell($"census:{FarN(_farQ.x)}:{FarN(_farQ.z)}:45", 2f);
            FarMark();
            yield return FarPut(atQ);
            yield return FarAll("H arrive", "Q", 90f);
            Check("H arrive: all 1000 are on the host", FarHave("Q") == FarCount("Q"), $"{FarHave("Q")}");
            yield return Wait(10f);
            yield return FarTell("picture", 2f);

            // I: the guest leaves from among them.
            yield return FarTell("leave:60", 0f);
            yield return Until(() => RemotePlayer == null, 40f, o);
            float gone = Time.realtimeSinceStartup;
            var none = new Outcome();
            yield return Until(() => FarHave("Q") == 0 && FarHave("P") == 0, 40f, none);
            FarSay($"I guestGone={o.Ok} thingsGoneAfter={(none.Ok ? (Time.realtimeSinceStartup - gone).ToString("F1", CultureInfo.InvariantCulture) : "never")}s left Q={FarHave("Q")} P={FarHave("P")}");
            Check("I: with the guest gone the far things go within 15 s (2 a frame)", none.Ok && Time.realtimeSinceStartup - gone < 15f);
            Check("I: the host's 20 were never taken away", _far.Where(t => t.Group == "H").All(t => t.Removed == 0 && t.Made == 1) && FarHave("H") == 20,
                $"{FarHave("H")} there, {_far.Where(t => t.Group == "H").Sum(t => t.Removed)} removals");

            // H, late: everything stands before the guest joins again, so it is all sent at once.
            FarMark();
            yield return Travel(_farQ.x, _farQ.z, () => Ground(_farQ.x, _farQ.z), o);
            yield return FarAll("H late host alone", "Q", 90f);
            Check("H late: all 1000 stood before the guest was back", RemotePlayer == null && FarHave("Q") == FarCount("Q"), $"{FarHave("Q")}, guest {(RemotePlayer == null ? "away" : "in already")}");
            FarMark();
            yield return FarGuestIn(150f, o);
            Check("H late: the guest joins again", o.Ok);
            if (!o.Ok) yield break;
            yield return Wait(20f);
            FarSay($"H late joined {FarCost()}");
            yield return FarTell("list:late", 4f);
            yield return FarTell("picture", 2f);

            // I, the money bag: back where no guest is.
            yield return FarTell("leave:45", 0f);
            yield return Until(() => RemotePlayer == null, 40f, o);
            yield return Travel(_farP.x, _farP.z, () => Ground(_farP.x, _farP.z), o);
            yield return Until(() => FarHave("unsafe") == 1, 30f, o);
            Check("I: the money bag is back when the host goes there alone", o.Ok);

            // J: over 600 things round the host, the guest walks a circle round it.
            _far.RemoveAll(t => t.Group == "Q");
            for (int i = 0; i < 900; i++)
            {
                float r = 3f + 92f * Mathf.Sqrt((i + 0.5f) / 900f), a = i * 2.39996f;
                FarAdd("J", "j-" + i, FarKinds[i % FarKinds.Length], _farQ + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            FarWrite();
            yield return Travel(_farQ.x, _farQ.z, () => Ground(_farQ.x, _farQ.z), o);
            yield return FarGuestIn(200f, o);
            Check("J: the guest is back", o.Ok);
            if (!o.Ok) yield break;
            yield return FarPut(atQ + new Vector3(2f, 0f, 0f));
            yield return Wait(30f);
            int made = _far.Sum(t => t.Made), removed = _far.Sum(t => t.Removed);
            var before = _far.Where(t => t.Group == "J").ToDictionary(t => t.Id, t => (t.Made, t.Removed));
            FarSay($"J settled have={FarHave("J")}/900");
            FarMark();
            yield return FarTell($"circle:{FarN(_farQ.x)}:{FarN(_farQ.z)}:2:20", 5f);
            yield return FarTell("picture", 1f);
            yield return FarTell("picture", 15f);
            var changed = _far.Where(t => t.Group == "J" && (t.Made != before[t.Id].Made || t.Removed != before[t.Id].Removed)).ToList();
            var far = changed.Select(t => Vector3.Distance(t.At, _farQ)).OrderBy(v => v).ToList();
            var all = _far.Where(t => t.Group == "J" && t.There).Select(t => Vector3.Distance(t.At, _farQ)).OrderBy(v => v).ToList();
            FarSay($"J walk made={_far.Sum(t => t.Made) - made} removed={_far.Sum(t => t.Removed) - removed} thingsChanged={changed.Count} nearest={(far.Count > 0 ? far[0] : -1f):F0} median={(far.Count > 0 ? far[far.Count / 2] : -1f):F0} edge={(all.Count > 0 ? all[all.Count - 1] : -1f):F0} have={FarHave("J")} {FarCost()}");
            Check("J: while the guest circles the host, only things at the edge of the range change", far.Count == 0 || far[0] > 60f,
                $"{changed.Count} things, the nearest {(far.Count > 0 ? far[0] : -1f):F0} m from the host");
            FarK("s:farbig");
        }
    }
}
