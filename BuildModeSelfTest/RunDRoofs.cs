// Roof tiles that join into one roof, s:roofs. Houses are planted as records
// (floors, walls and tiles), and everything a player does goes through the hand: take, aim, press. A roof's shape is
// compared as the meshes drawn, place by place. s:roofsa: points 1 to 5 and the pictures; s:roofsb: points 1, 2 and 4
// again, then the rest. s:roofpress: point 10's presses on 16 and 100 tiles alone. s:roofsc (RunDRoofsHigh.cs): against a higher wall, four hands and four colours.
// Pictures are rund-roofs-*, judged by eye.
using System;
using System.Collections;
using System.Collections.Generic;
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
        private const int RundTilesNumber = 16;
        private const string TileKey = "roof.tile", TileGhost = "MapOverlay ghost";
        private const float TileWalls = 4f;   // the walls' height: a tile stands that far over its floor's top

        private bool _tileDone;
        private string _tileWhy;   // why a point left early

        // The cells of a house, right and front of its first one.
        private static readonly Vector2Int[] TileL = TileCells("0,0 1,0 2,0 3,0 0,1 1,1 2,1 3,1 2,-1 3,-1 2,-2 3,-2");
        private static readonly Vector2Int[] TileT = TileCells("0,0 1,0 2,0 3,0 0,1 1,1 2,1 3,1 1,-1 1,-2");
        private static readonly Vector2Int[] TileRing = TileCells("0,0 1,0 2,0 3,0 0,1 3,1 0,2 3,2 0,3 1,3 2,3 3,3");
        private static readonly Vector2Int[] TileSix = TileCells("0,0 1,0 2,0 0,1 1,1 2,1");
        private static readonly Vector2Int[] TileFour = TileCells("0,0 1,0 0,1 1,1");

        private static Vector2Int[] TileCells(string s) =>
            s.Split(' ').Select(c => c.Split(',')).Select(c => new Vector2Int(int.Parse(c[0]), int.Parse(c[1]))).ToArray();

        /// <summary>The camera of the L-shaped house picture, from the first cell's floor top: where it is and a point it looks at.</summary>
        private static (Vector3 From, Vector3 At) TileMockCamera(Vector3 p)
        {
            var from = p + new Vector3(-11.9f, 9.06f, -7.95f);
            return (from, from + new Vector3(15f, -7.67f, 10.76f));
        }

        private static Vector3 TileAt(Vector3 p, float right, float front, float up = 0f) => p + new Vector3(4f * right, up, 4f * front);

        private IEnumerator RundTilesSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund roofs", at);
            if (!at.Ok) yield break;
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            var site = TileSite();
            if (site == null) yield break;
            var p = site.Value;
            bool noAgain = BuildMode.NoAgain;
            BuildMode.NoAgain = false;   // as a player has it: the next tile comes by itself
            bool first = RunDWords.RunsRoofsFirst(Words), rest = RunDWords.RunsRoofsRest(Words), high = RunDWords.RunsRoofsHigh(Words);
            try
            {
                if (RunDWords.RunsRoofPress(Words)) yield return TilePoint("10 a press on 16 and 100 tiles", TilePressOnly(p), 600f);
                if (high) yield return TileHighPoints(p);
                if (first)
                {
                    yield return TilePoint("1 colliders and walking", TileWalking(p), 480f);
                    yield return TilePoint("2 and 5 the finished roof before the press, undone", TilePreview(p), 240f);
                    yield return TilePoint("3 the hand", TileHandPoint(p), 300f);
                    yield return TilePoint("4 a picked up tile", TilePicked(p), 240f);
                    yield return TilePoint("5 a row undone", TileRowUndone(p), 240f);
                    yield return TilePoint("11 night with a lamp", TileNight(p), 120f);
                    yield return SetHour(LampDay);   // also when the point was cut off
                }
                if (rest)
                {
                    if (!first)
                    {
                        yield return TilePoint("1 colliders and walking", TileWalking(p), 480f);
                        yield return TilePoint("2 and 5 the finished roof before the press, undone", TilePreview(p), 240f);
                        yield return TilePoint("4 a picked up tile", TilePicked(p), 240f);
                    }
                    yield return TilePoint("6 player 2 on the slope", TileSlope(p), 240f);
                    yield return TilePoint("7 two hands at one roof", TileTwoHands(p), 240f);
                    yield return TilePoint("8 a fine tuned tile", TileTuned(p), 180f);
                    yield return TilePoint("11 the menu's picture and the joints", TileJoints(p), 120f);
                    yield return TilePoint("10 the cost of 100 tiles", TileCost(p), 900f);
                    // Last: it leaves the world and enters it again.
                    yield return TilePoint("9 away, reload and a moved house", TileAway(p), 420f);
                }
            }
            finally { BuildMode.NoAgain = noAgain; }
            _rundDone = true;
        }

        /// <summary>One point on its own: left early or cut off, it is a FAIL with what stopped it.</summary>
        private IEnumerator TilePoint(string name, IEnumerator code, float limit)
        {
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            yield return EndCamera();
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.5f); }
            yield return SetHour(LampDay);   // every point's pictures by day; the night's point sets its own
            _tileDone = false;
            _tileWhy = null;
            float t0 = Time.realtimeSinceStartup;
            yield return Guard($"rund roofs {name}", code, limit);
            yield return DropJoinedPlayers();   // also when the point was cut off
            Info($"[rund] roofs {name} took {Time.realtimeSinceStartup - t0:F0} s");
            Check($"rund roofs {name}: ran to its end", _tileDone, _tileWhy ?? "cut off");
        }

        // Flat ground with nothing on it or over it, parked vehicles included, for the largest of the houses.
        private Vector3? TileSite()
        {
            var tried = new List<string>();
            foreach (var (x, z) in new[] { (4f, 16f), (28f, 12f), (-28f, 12f), (4f, 44f), (32f, -36f), (-32f, -36f), (-32f, 40f), (36f, 44f), (0f, -44f) })
            {
                var at = OnGround(_field + new Vector3(x, 0f, z));
                if (!RundFlat(at, -4f, 16f, -12f, 16f, out _, out float top)) { tried.Add($"({x}, {z}) not level"); continue; }
                var taken = Physics.OverlapBox(new Vector3(at.x + 6f, top + 6f, at.z + 2f), new Vector3(10f, 5.5f, 14f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .FirstOrDefault(c => c.GetComponentInParent<PlayerCharacter>() == null);
                if (taken != null) { tried.Add($"({x}, {z}) by {taken.transform.root.name}"); continue; }
                Info($"[rund] roofs: the site is at ({x}, {z}) from the field{(tried.Count == 0 ? "" : ", after " + string.Join(", ", tried.ToArray()))}");
                return new Vector3(at.x, top + 0.5f, at.z);
            }
            Check("rund roofs: there is free level ground for the houses", false, string.Join(", ", tried.ToArray()));
            return null;
        }

        // ------------------------------------------------------------------ records, objects, shapes

        private static void TileLineRecord(StringBuilder to, string id, Vector3 pos, string colour = "red")
        {
            if (to.Length > 0) to.Append(',');
            to.Append("{\"id\":\"").Append(id).Append("\",\"kind\":\"shape\",\"key\":\"roof\",\"tile\":true,\"name\":\"").Append(Overlay.ShapeName(TileKey))
                .Append("\",\"pos\":[").Append(Numbers(pos.x, pos.y, pos.z)).Append("],\"rot\":[0,0,0,1],\"size\":[").Append(Numbers(4f, 1.75f, 4f))
                .Append("],\"colour\":\"").Append(colour).Append("\"}");
        }

        private static string TileId(Vector2Int c) => $"st-tile{c.x}_{c.y}";

        /// <summary>Floors and walls round <paramref name="floors"/>, and a tile over each of <paramref name="tiles"/>.</summary>
        private static StringBuilder TileHouse(Vector3 p, IList<Vector2Int> floors, IEnumerable<Vector2Int> tiles)
        {
            var lines = floors.Count > 0 ? RundRoomLines(p, floors) : new StringBuilder();
            foreach (var c in tiles) TileLineRecord(lines, TileId(c), TileAt(p, c.x, c.y, TileWalls));
            return lines;
        }

        private List<MapItem> TileRecords() => RunaRecords().Where(r => r.Key == TileKey).ToList();

        private static string TilePlace(Vector3 v) => $"{Mathf.RoundToInt(v.x * 10f)}/{Mathf.RoundToInt(v.y * 10f)}/{Mathf.RoundToInt(v.z * 10f)}";

        /// <summary>The mesh as drawn, to the millimetre, with its colours.</summary>
        private static string TilePrint(GameObject go)
        {
            var filter = go == null ? null : go.GetComponent<MeshFilter>();
            var mesh = filter == null ? null : filter.sharedMesh;
            if (mesh == null) return "no mesh";
            var s = new StringBuilder();
            foreach (var v in mesh.vertices)
                s.Append(Mathf.RoundToInt(v.x * 1000f)).Append(' ').Append(Mathf.RoundToInt(v.y * 1000f)).Append(' ').Append(Mathf.RoundToInt(v.z * 1000f)).Append(';');
            foreach (var u in mesh.uv) s.Append(Mathf.RoundToInt(u.x * 1000f)).Append(' ').Append(Mathf.RoundToInt(u.y * 1000f)).Append(';');
            return mesh.vertexCount + ":" + s.ToString().GetHashCode();
        }

        /// <summary>Every tile of the file as it's drawn, by place. A held one isn't at its record's place and isn't in it.</summary>
        private Dictionary<string, string> TileLooks()
        {
            var looks = new Dictionary<string, string>();
            foreach (var r in TileRecords())
            {
                var o = RundLive(r.Id);
                if (o == null || o.IsHeld) continue;
                looks[TilePlace(o.GameObject.transform.position)] = TilePrint(o.GameObject);
            }
            return looks;
        }

        private static string TileDiff(Dictionary<string, string> wanted, Dictionary<string, string> got)
        {
            var wrong = wanted.Keys.Union(got.Keys).Where(k => !wanted.TryGetValue(k, out var a) || !got.TryGetValue(k, out var b) || a != b).ToList();
            return $"{wanted.Count} wanted, {got.Count} there, {wrong.Count} other: {string.Join(" ", wrong.Take(6).ToArray())}";
        }

        private static bool TileSame(Dictionary<string, string> a, Dictionary<string, string> b) =>
            a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var y) && y == x.Value);

        private static List<MeshFilter> TileGhosts() =>
            UnityEngine.Object.FindObjectsOfType<MeshFilter>().Where(m => m.gameObject.name == TileGhost).ToList();

        private IEnumerator TilePlant(string tag, StringBuilder lines, Outcome ready)
        {
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.5f); }
            yield return RundPlant(tag, lines, ready);
            if (!ready.Ok) _tileWhy = tag + ": the planted house didn't stand";
        }

        private IEnumerator TilePicture(string name, Vector3 from, Vector3 at)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Look("rund roofs", from, at, 1.5f);
            Check($"rund roofs: the camera is there for {name}", _probeCamera != null && _probeCamera.Active, "no camera: no picture");
            if (_probeCamera != null && _probeCamera.Active) yield return Shot(name);
            yield return EndCamera();
        }

        /// <summary>Back in Build Mode with a tile in the hand and the camera exactly there.</summary>
        private IEnumerator TileInHand(Vector3 from, Vector3 aim, string what, Outcome result)
        {
            var p = Player(0);
            yield return EndCamera();
            yield return RundHold(p, TileKey, result);
            if (!result.Ok) { _tileWhy = what + ": no tile in the hand"; yield break; }
            yield return RundCamera(p, from, aim, what);
            yield return Wait(0.5f);
            result.Ok = BuildMode.HeldBy(p) != null;
        }

        // The aim point of a tile's place: the middle of it, half its height up.
        private static Vector3 TileAim(Vector3 place) => place + Vector3.up * 0.875f;

        private static Vector3 TileHeldAt() => BuildMode.HeldBy(Player(0)) is ModWorldObject h ? h.GameObject.transform.position : Vector3.zero;

        private IEnumerator TileSnaps(Vector3 place, string what, Outcome result)
        {
            yield return Until(() => Vector3.Distance(TileHeldAt(), place) < 0.02f, 5f, result);
            Check($"{what}: the tile in the hand stands in that place", result.Ok,
                $"{Vector3.Distance(TileHeldAt(), place):F3} m off, '{RundTitle(Player(0))}'");
        }

        /// <summary>A tap on A, and the new records' ids.</summary>
        private IEnumerator TilePress(List<string> added)
        {
            var before = RunaIds();
            yield return PressHold(Player(0), ModFlyButton.Use, 0.1f);
            yield return RunaWait(() => RunaIds().Count > before.Count, 8f, "a record of the tile");
            yield return Wait(1.5f);
            added.Clear();
            added.AddRange(RunaIds().Where(i => !before.Contains(i)));
        }

        private IEnumerator TilePutAway()
        {
            var p = Player(0);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ 1

        private static List<ModWorldObject> TileObjects(IEnumerable<MapItem> tiles) => tiles.Select(r => RundLive(r.Id)).Where(o => o != null).ToList();

        /// <summary>The roof's top at this spot, by a ray from above on the tiles' colliders; null: no tile there.</summary>
        private static float? TileTop(List<ModWorldObject> tiles, Vector3 at)
        {
            var hits = Physics.RaycastAll(new Vector3(at.x, at.y + 12f, at.z), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => tiles.Any(t => h.collider.transform.IsChildOf(t.GameObject.transform))).ToList();
            return hits.Count == 0 ? (float?)null : hits.Max(h => h.point.y);
        }

        private static bool TileInside(List<ModWorldObject> tiles, Vector3 hips) =>
            Physics.OverlapSphere(hips, 0.1f, ~0, QueryTriggerInteraction.Ignore).Any(c => tiles.Any(t => c.transform.IsChildOf(t.GameObject.transform)));

        /// <summary>As StandUp without its wait: a character on a slope slides from the first moment.</summary>
        private static IEnumerator TilePutOn(PlayerController pc, Vector3 at, Vector3 lookAt)
        {
            var there = new Outcome();
            yield return WaitCharacter(pc, there);
            if (!there.Ok) { Check("a player to stand up has a character", false); yield break; }
            var chr = pc.GetPlayerCharacter();
            chr.GetRagdollController().Wakeup(true);
            var f = Flat(lookAt - at);
            chr.SetPlayerPositionAndRotation(at + Vector3.up * 0.15f, f == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(f), true);
        }

        private static string TileCellsOf(Vector3 at, Vector3 p) => $"({(at.x - p.x) / 4f:F2}, {(at.z - p.z) / 4f:F2})";

        /// <summary>
        /// The character dropped on the roof at this spot, watched for 3 s: over it at first, never inside it or under it.
        /// Sliding off is no fault. <paramref name="lefts"/> gets when it left (-1: it stayed; NaN: no roof at the spot).
        /// </summary>
        private IEnumerator TileDrop(List<ModWorldObject> tiles, Vector3 spot, Vector3 p, string what, List<string> bad, List<float> lefts)
        {
            float walls = p.y + TileWalls;
            var top = TileTop(tiles, spot);
            if (top == null) { bad.Add($"{what}: no roof there"); lefts.Add(float.NaN); yield break; }
            var on = new Vector3(spot.x, top.Value + 0.2f, spot.z);
            yield return TilePutOn(LocalPc(), on, on + Vector3.forward);
            float t0 = Time.realtimeSinceStartup, t, left = -1f, lowest = float.MaxValue;
            bool over = false, inside = false, under = false;
            var gone = Vector3.zero;
            do
            {
                yield return null;
                t = Time.realtimeSinceStartup - t0;
                var hips = LocalPc().GetPlayerTransform().position;
                var here = TileTop(tiles, hips);
                if (TileInside(tiles, hips)) inside = true;
                if (here != null)
                {
                    float h = hips.y - here.Value;
                    lowest = Mathf.Min(lowest, h);
                    if (h < 0f) under = true;
                    if (t <= 0.6f && h >= 0.1f && h <= 1.6f) over = true;
                    left = -1f;
                }
                else
                {
                    if (left < 0f) { left = t; gone = hips; }
                    if (hips.y < walls) break;
                }
            }
            while (t < 3f);
            lefts.Add(left);
            string says = (left < 0f ? "stayed on it" : $"left the roof after {left:F1} s at {TileCellsOf(gone, p)}")
                + (lowest < float.MaxValue ? $", lowest {lowest:F2} over it" : ", never over it") + (inside ? ", inside" : "");
            Info($"[rund] roofs 1, {what}: {says}");
            if (!over || inside || under)
                bad.Add($"{what}: {(!over ? "not over the roof in the first 0.6 s, " : "")}{(under ? "through the roof, " : "")}{says}");
        }

        private IEnumerator TileWalk(List<ModWorldObject> tiles, Vector3 from, Vector3 to, Vector3 p, string what)
        {
            float walls = p.y + TileWalls;
            var a = TileTop(tiles, from);
            var b = TileTop(tiles, to);
            if (a == null || b == null) { Check($"{what}: there is roof at both ends", false, $"{a != null}, {b != null}"); yield break; }
            var start = new Vector3(from.x, a.Value + 0.2f, from.z);
            var goal = new Vector3(to.x, b.Value, to.z);
            string detail = "";
            bool ok = false;
            for (int attempt = 1; attempt <= 3 && !ok; attempt++)
            {
                yield return TilePutOn(LocalPc(), start, goal);
                yield return Wait(0.2f);
                float nearest = float.MaxValue, t0 = Time.realtimeSinceStartup;
                string left = null;
                yield return WalkTowards(goal, 12f, () =>
                {
                    var hips = LocalPc().GetPlayerTransform().position;
                    bool up = hips.y > walls;
                    if (left == null && (!up || TileTop(tiles, hips) == null))
                        left = $"left the roof after {Time.realtimeSinceStartup - t0:F1} s at {TileCellsOf(hips, p)}";
                    if (up && !TileInside(tiles, hips)) nearest = Mathf.Min(nearest, new Vector2(hips.x - goal.x, hips.z - goal.z).magnitude);
                    return nearest < 1.2f || !up;
                }, settle: 0f);
                ok = nearest < 1.2f;
                detail += $"try {attempt}: {(nearest < float.MaxValue ? $"{nearest:F2} m short at the nearest" : "never over the walls")}, "
                    + $"{Time.realtimeSinceStartup - t0:F1} s, {left ?? "stayed on the roof"}; ";
            }
            Check($"{what}: walked over without catching", ok, detail);
        }

        private void TileMaterials()
        {
            var said = LocalPc().GetPlayerCharacter().GetComponentsInChildren<Collider>(true).Select(c => c.sharedMaterial)
                .Select(m => m == null ? "Default (none set)" : $"{m.name}, friction {m.dynamicFriction:F2}/{m.staticFriction:F2}, {m.frictionCombine}")
                .Distinct().ToArray();
            Info($"[rund] roofs 1: the character's physics materials: {string.Join("; ", said)}");
        }

        // Today's fitted roof against a tile roof of the same size: the same drops on both, and one walk on the fitted one.
        private IEnumerator TileControl(Vector3 p, Outcome ran)
        {
            ran.Ok = false;
            var spots = new[] { V2(0f, -0.2f), V2(0.5f, 0f), V2(1f, 1.2f) };
            var times = new List<float>[2];
            for (int i = 0; i < 2; i++)
            {
                bool fitted = i == 0;
                string what = "rund roofs 1, control, " + (fitted ? "the fitted roof" : "tiles of its size");
                var ready = new Outcome();
                yield return TilePlant(what, fitted ? TileFitted(p) : TileHouse(p, TileFour, TileFour), ready);
                if (!ready.Ok) yield break;
                var roof = fitted ? new List<ModWorldObject> { RundLive("st-fitted") } : TileObjects(TileRecords());
                Check($"{what}: it stands", roof.Count == (fitted ? 1 : 4) && roof.All(o => o != null), $"{roof.Count(o => o != null)}");
                if (roof.Count == 0 || roof.Any(o => o == null)) { _tileWhy = what + ": no roof"; yield break; }
                var bad = new List<string>();
                times[i] = new List<float>();
                for (int k = 0; k < spots.Length; k++)
                    yield return TileDrop(roof, TileAt(p, spots[k].x, spots[k].y, TileWalls), p, $"{(fitted ? "fitted" : "tiles")}, spot {k + 1}", bad, times[i]);
                Check($"{what}: dropped on {spots.Length} points the character comes onto the roof, never inside or through it", bad.Count == 0,
                    $"{bad.Count} wrong: {string.Join("; ", bad.ToArray())}");
                if (fitted)
                {
                    TileMaterials();
                    yield return TileWalk(roof, TileAt(p, 0.5f, 0f, TileWalls), TileAt(p, 0.5f, 1f, TileWalls), p, what + ", over the ridge");
                }
                yield return StandUp(LocalPc(), OnGround(_field), _field + Vector3.forward);
            }
            bool same = times[0].Count == times[1].Count;
            for (int k = 0; same && k < times[0].Count; k++)
            {
                float a = times[0][k], b = times[1][k];
                same = !float.IsNaN(a) && !float.IsNaN(b) && a < 0f == b < 0f && (a < 0f || Mathf.Abs(a - b) <= 0.5f);
            }
            Check("rund roofs 1, control: a tile roof slides as today's fitted roof", same,
                $"left after (s, -1 stayed): fitted {Numbers(times[0].ToArray())}; tiles {Numbers(times[1].ToArray())}");
            ran.Ok = true;
        }

        private IEnumerator TileWalking(Vector3 p)
        {
            var roofs = new (string Name, Vector2Int[] Cells, Vector2[] Spots, (string, Vector2, Vector2)[] Walks)[]
            {
                // Spots and walks in cells, right and front of the first one.
                ("L", TileL, new[] { V2(0.2f, -0.2f), V2(1f, 0.2f), V2(1.5f, 0.8f), V2(2.3f, 0f), V2(3f, 1.1f), V2(2.2f, -1f), V2(2.8f, -1.5f), V2(0.8f, 1.2f), V2(2.5f, 0.5f) },
                    new[] { ("the valley", V2(1.25f, 0f), V2(2.15f, -0.8f)), ("the ridge", V2(0.5f, 0f), V2(0.5f, 1f)) }),
                ("T", TileT, new[] { V2(0f, 0f), V2(1f, 0.2f), V2(2f, 0f), V2(3f, 1f), V2(1.3f, -1f), V2(0.8f, -1.6f), V2(1f, -0.3f), V2(0.2f, 1.2f), V2(2.5f, 0.8f) },
                    new[] { ("the valley", V2(0.4f, 0f), V2(0.85f, -0.6f)), ("the ridge", V2(2.5f, 0f), V2(2.5f, 1f)) }),
                ("ring", TileRing, new[] { V2(0f, 0f), V2(1.5f, 0.2f), V2(3f, 0f), V2(3f, 1.5f), V2(3f, 3f), V2(1.5f, 2.8f), V2(0f, 3f), V2(0.2f, 1.5f), V2(2f, -0.2f) },
                    new[] { ("the valley", V2(1f, 0.2f), V2(0.2f, 1f)), ("the ridge", V2(1.5f, -0.3f), V2(1.5f, 0.3f)) }),
            };
            var control = new Outcome();
            yield return TileControl(p, control);
            if (!control.Ok) yield break;
            var mock = TileMockCamera(p);
            foreach (var roof in roofs)
            {
                var ready = new Outcome();
                yield return TilePlant($"rund roofs 1, {roof.Name}", TileHouse(p, roof.Cells, roof.Cells), ready);
                if (!ready.Ok) yield break;
                var tiles = TileObjects(TileRecords());
                Check($"rund roofs 1, {roof.Name}: every tile stands", tiles.Count == roof.Cells.Length, $"{tiles.Count} of {roof.Cells.Length}");
                var wrong = new List<string>();
                foreach (var t in tiles)
                {
                    var hulls = t.GameObject.GetComponents<MeshCollider>();
                    int boxes = t.GameObject.GetComponents<BoxCollider>().Length;
                    if (hulls.Length < 1 || hulls.Length > 8 || boxes > 0 || hulls.Any(c => !c.convex || c.sharedMesh == null || !c.enabled))
                        wrong.Add($"{hulls.Length} mesh ({hulls.Count(c => c.convex)} convex), {boxes} box");
                }
                Check($"rund roofs 1, {roof.Name}: every tile's colliders are 1 to 8 convex hulls", wrong.Count == 0,
                    $"{wrong.Count} wrong: {string.Join("; ", wrong.Take(4).ToArray())}");

                // The pictures before anybody walks on it.
                if (roof.Name == "ring")
                    yield return TilePicture("rund-roofs-ring-above", TileAt(p, 1.5f, 1.5f, 30f) + Vector3.back * 12f, TileAt(p, 1.5f, 1.5f, 4f));
                else yield return TilePicture($"rund-roofs-{roof.Name}-house", mock.From, mock.At);
                if (roof.Name == "L")
                {
                    var corner = TileAt(p, 1.5f, -0.5f, 4.3f);
                    yield return TilePicture("rund-roofs-corner-outside", corner + new Vector3(-7f, 6f, -7f), corner);
                    yield return TilePicture("rund-roofs-corner-below", corner + new Vector3(-3f, -2.8f, -3f), corner);
                    yield return TilePicture("rund-roofs-corner-inside", TileAt(p, 2.2f, 0.4f, 1.5f), TileAt(p, 1.5f, -0.5f, 3.9f));
                }

                var bad = new List<string>();
                var lefts = new List<float>();
                for (int i = 0; i < roof.Spots.Length; i++)
                    yield return TileDrop(tiles, TileAt(p, roof.Spots[i].x, roof.Spots[i].y, TileWalls), p, $"{roof.Name}, spot {i + 1}", bad, lefts);
                Check($"rund roofs 1, {roof.Name}: dropped on {roof.Spots.Length} points the character comes onto the roof, never inside or through it", bad.Count == 0,
                    $"{bad.Count} wrong: {string.Join("; ", bad.ToArray())}");
                foreach (var (name, from, to) in roof.Walks)
                    yield return TileWalk(tiles, TileAt(p, from.x, from.y, TileWalls), TileAt(p, to.x, to.y, TileWalls), p,
                        $"rund roofs 1, {roof.Name}, over {name}");
                yield return StandUp(LocalPc(), OnGround(_field), _field + Vector3.forward);
            }
            _tileDone = true;
        }

        private static Vector2 V2(float x, float y) => new Vector2(x, y);

        // ------------------------------------------------------------------ 2 and 5

        private static StringBuilder TileFitted(Vector3 p)
        {
            var lines = RundRoomLines(p, TileFour);
            RundLine(lines, "st-fitted", "roof", TileAt(p, 0.5f, 0.5f, TileWalls), 0f, 8f, 3f, 8f);
            return lines;
        }

        private bool TileRoofShown(out string detail)
        {
            var o = RundLive("st-fitted");
            var renderers = o == null ? new Renderer[0] : o.GameObject.GetComponentsInChildren<Renderer>(true);
            detail = o == null ? "it isn't there" : $"{renderers.Count(r => r.enabled)} of {renderers.Length} renderers on";
            return renderers.Length > 0 && renderers.All(r => r.enabled);
        }

        private IEnumerator TilePreview(Vector3 p)
        {
            var mock = TileMockCamera(p);
            var ready = new Outcome();
            foreach (var (where, cell, further) in new[] { ("on the fitted roof", new Vector2Int(0, 0), 3), ("beside the fitted roof", new Vector2Int(2, 0), 4) })
            {
                string what = "rund roofs 2, " + where;
                yield return TilePlant(what, TileFitted(p), ready);
                if (!ready.Ok) yield break;
                var fitted = RundBytes();
                var place = TileAt(p, cell.x, cell.y, TileWalls);
                yield return TileInHand(mock.From, TileAim(place), what, ready);
                if (!ready.Ok) yield break;
                yield return TileSnaps(place, what, ready);
                if (!ready.Ok) continue;
                yield return Wait(0.5f);
                var ghosts = TileGhosts();
                bool shown = TileRoofShown(out string roof);
                Check($"{what}: the fitted roof is hidden and {further} further tiles stand", !shown && ghosts.Count == further, $"{roof}, {ghosts.Count} ghosts");
                Check($"{what}: yellow outline, and the line says the roof becomes tiles",
                    RundOutline(Player(0)) == "yellow" && RundTitle(Player(0)) == HouseMap.BecomesTiles, $"{RundOutline(Player(0))}, '{RundTitle(Player(0))}'");
                Check($"{what}: the further tiles have no collider", ghosts.All(g => g.GetComponent<Collider>() == null));
                var before = ghosts.ToDictionary(g => TilePlace(g.transform.position), g => TilePrint(g.gameObject));
                before[TilePlace(place)] = TilePrint(BuildMode.HeldBy(Player(0)).GameObject);
                yield return Shot($"rund-roofs-convert-{(further == 3 ? "on" : "beside")}-before");

                // Aim away: the old roof again, nothing left over.
                yield return LookAt(Player(0), p + new Vector3(-20f, 4f, -4f));
                yield return Wait(1f);
                shown = TileRoofShown(out roof);
                Check($"{what}: aimed away, the fitted roof is back and no ghost is left", shown && TileGhosts().Count == 0,
                    $"{roof}, {TileGhosts().Count} ghosts, '{RundTitle(Player(0))}'");
                yield return RundCamera(Player(0), mock.From, TileAim(place), what + ", aimed again");
                yield return TileSnaps(place, what + ", aimed again", ready);
                if (!ready.Ok) continue;

                int steps = Overlay.UndoCount(Player(0));
                var added = new List<string>();
                yield return TilePress(added);
                yield return TilePutAway();
                var after = TileLooks();
                Check($"{what}: {further + 1} tiles instead of the fitted roof, one undo step",
                    added.Count == further + 1 && after.Count == further + 1 && RunaItem("st-fitted") == null && Overlay.UndoCount(Player(0)) == steps + 1,
                    $"{added.Count} new, {after.Count} tiles, fitted {(RunaItem("st-fitted") == null ? "gone" : "still there")}, {Overlay.UndoCount(Player(0))} steps after {steps}");
                Check($"{what}: after the press the roof is as it showed before", TileSame(before, after), TileDiff(before, after));
                Check($"{what}: no ghost is left after the press", TileGhosts().Count == 0, $"{TileGhosts().Count}");
                yield return Shot($"rund-roofs-convert-{(further == 3 ? "on" : "beside")}-after");

                // 5: the conversion undone and redone.
                yield return Tap(Player(0), ModFlyButton.Undo);
                yield return Wait(2f);
                shown = TileRoofShown(out roof);
                if (!RundBytes().SequenceEqual(fitted)) TileFirstOther(fitted, RundBytes(), $"rund roofs 5, {where}");
                Check($"rund roofs 5, {where}: undo brings the fitted roof back and takes the tiles", shown && TileRecords().Count == 0 && RunaItem("st-fitted") != null,
                    $"{roof}, {TileRecords().Count} tiles, the file {(RundBytes().SequenceEqual(fitted) ? "as before" : "differs")}");
                yield return Tap(Player(0), ModFlyButton.Redo);
                yield return Wait(2f);
                Check($"rund roofs 5, {where}: redo makes the same tiles again", TileSame(after, TileLooks()) && RunaItem("st-fitted") == null, TileDiff(after, TileLooks()));
            }
            _tileDone = true;
        }

        private void TileFirstOther(byte[] wanted, byte[] got, string what)
        {
            var a = Encoding.UTF8.GetString(wanted).Split('\n');
            var b = Encoding.UTF8.GetString(got).Split('\n');
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            string Line(string[] lines) => i >= lines.Length ? "(no more)" : lines[i].Length > 200 ? lines[i].Substring(0, 200) : lines[i];
            Info($"[rund] {what}: the file first differs in line {i + 1} of {a.Length}/{b.Length}: '{Line(a)}' was, '{Line(b)}' is");
        }

        // ------------------------------------------------------------------ 3

        private IEnumerator TileHandPoint(Vector3 p)
        {
            var mock = TileMockCamera(p);
            var pl = Player(0);
            var ready = new Outcome();
            var porch = TileAt(p, 1f, -1f, TileWalls);
            // What the roof is with the porch: planted and printed, to hold the hand's against.
            yield return TilePlant("rund roofs 3, with the porch", TileHouse(p, TileSix, TileSix.Concat(new[] { new Vector2Int(1, -1) })), ready);
            if (!ready.Ok) yield break;
            var joined = TileLooks();
            yield return TilePlant("rund roofs 3, the house", TileHouse(p, TileSix, TileSix), ready);
            if (!ready.Ok) yield break;
            var alone = TileLooks();
            var solids = TileObjects(TileRecords()).ToDictionary(o => TilePlace(o.GameObject.transform.position), o => ShapeBuilder.SolidOf(o.GameObject)?.Text);

            yield return TileInHand(mock.From, TileAim(porch), "rund roofs 3, a porch", ready);
            if (!ready.Ok) yield break;
            yield return TileSnaps(porch, "rund roofs 3, a porch", ready);
            if (!ready.Ok) yield break;
            var seen = TileLooks();
            seen[TilePlace(porch)] = TilePrint(BuildMode.HeldBy(pl).GameObject);
            Check("rund roofs 3: before the press the tile in the hand and its neighbours show the joined roof", TileSame(joined, seen), TileDiff(joined, seen));
            Check("rund roofs 3: outlined green, the line says nothing against it", RundOutline(pl) == "green", $"{RundOutline(pl)}, '{RundTitle(pl)}'");
            var now = TileObjects(TileRecords()).ToDictionary(o => TilePlace(o.GameObject.transform.position), o => ShapeBuilder.SolidOf(o.GameObject)?.Text);
            Check("rund roofs 3: the neighbours' colliders don't change while it's in the hand",
                solids.All(x => now.TryGetValue(x.Key, out var v) && v == x.Value), $"{solids.Count(x => !now.TryGetValue(x.Key, out var v) || v != x.Value)} changed");
            yield return Shot("rund-roofs-porch-hand");
            var added = new List<string>();
            yield return TilePress(added);
            Check("rund roofs 3: the press puts the tile", added.Count == 1, $"{added.Count} new");
            var next = BuildMode.HeldBy(pl);
            Check("rund roofs 3: the next tile comes into the hand by itself", next != null && Overlay.CopyKey(next) == TileKey, Named(next));
            yield return TilePutAway();
            Check("rund roofs 3: after the press the roof is as it showed", TileSame(joined, TileLooks()), TileDiff(joined, TileLooks()));
            yield return Shot("rund-roofs-porch-down");
            var with = TileLooks();
            Check("rund roofs 3: the porch changed the roof beside it", alone.Any(x => with.TryGetValue(x.Key, out var v) && v != x.Value), "every tile looks as before");

            // From below: under the eaves' height, looking up.
            var side = TileAt(p, 2f, -1f, TileWalls);
            yield return TileInHand(porch + new Vector3(6f, -2.6f, -6f), TileAim(side), "rund roofs 3, from below", ready);
            if (ready.Ok)
            {
                yield return TileSnaps(side, "rund roofs 3, from below", ready);
                if (ready.Ok)
                {
                    yield return TilePress(added);
                    Check("rund roofs 3, from below: the press puts the tile", added.Count == 1, $"{added.Count} new");
                }
                yield return TilePutAway();
            }

            // The red lone tile: at the sky.
            yield return TileInHand(mock.From, mock.From + new Vector3(10f, 8f, -10f), "rund roofs 3, at the sky", ready);
            if (ready.Ok)
            {
                yield return Wait(1f);
                var held = BuildMode.HeldBy(pl);
                Check("rund roofs 3, at the sky: red, and the hint bar says where a roof goes", RundOutline(pl) == "red" && RundTitle(pl) == HandRules.TileLine,
                    $"{RundOutline(pl)}, '{RundTitle(pl)}'");
                var lone = held == null ? "" : TilePrint(held.GameObject);
                yield return TilePlant("rund roofs 3, one tile", TileHouse(p, new Vector2Int[0], new[] { new Vector2Int(0, 0) }), ready);
                if (ready.Ok) Check("rund roofs 3, at the sky: the tile in the hand was the lone one", TileLooks().Values.FirstOrDefault() == lone,
                    $"{lone} held, {TileLooks().Values.FirstOrDefault()} planted");
            }

            // A wall on the ground with no floor: a place on each side of its top.
            var lines = new StringBuilder();
            RundLine(lines, "st-lone", "wall", TileAt(p, 0f, 0f), 0f, 4f, 4f, 0.25f);
            yield return TilePlant("rund roofs 3, a lone wall", lines, ready);
            if (!ready.Ok) yield break;
            foreach (var front in new[] { -0.5f, 0.5f })
            {
                var place = TileAt(p, 0f, front, TileWalls);
                string what = $"rund roofs 3, a lone wall, {(front < 0 ? "near" : "far")} side";
                yield return TileInHand(mock.From, TileAim(place), what, ready);
                if (!ready.Ok) yield break;
                yield return TileSnaps(place, what, ready);
                if (!ready.Ok) continue;
                yield return TilePress(added);
                Check($"{what}: the press puts the tile", added.Count == 1, $"{added.Count} new, '{RundTitle(pl)}'");
                yield return TilePutAway();
            }
            _tileDone = true;
        }

        // A held, the view moved to the last place of the row, A let go.
        private IEnumerator TileHeldRow(Vector3 towards, List<string> added, Outcome result, string picture = "rund-roofs-row-held")
        {
            var p = Player(0);
            var before = RunaIds();
            yield return Frames(3);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.8f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            var way = towards - CameraAt(p);
            var now = BuildMode.CameraOf(p).Aim.direction;
            KitProbe.FlyPress(p, ModFlyButton.Use);
            KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(now), Yaw(way)) / 5f, -(Pitch(way) - Pitch(now)) / 5f));
            yield return null;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f) { KitProbe.FlyPress(p, ModFlyButton.Use); yield return null; }
            yield return Shot(picture);
            result.Detail = $"'{RundTitle(p)}', {TileGhosts().Count} ghosts";
            KitProbe.FlyPress(p, ModFlyButton.Use);
            yield return Wait(3f);
            added.Clear();
            added.AddRange(RunaIds().Where(i => !before.Contains(i)));
        }

        private IEnumerator TileRowUndone(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var four = TileCells("0,0 1,0 2,0 3,0");
            yield return TilePlant("rund roofs 5, the row as it should be", TileHouse(p, four, four), ready);
            if (!ready.Ok) yield break;
            var joined = TileLooks();
            yield return TilePlant("rund roofs 5, the row's walls", TileHouse(p, four, new Vector2Int[0]), ready);
            if (!ready.Ok) yield break;
            var first = TileAt(p, 0f, 0f, TileWalls);
            var mock = TileMockCamera(p);
            yield return TileInHand(mock.From, TileAim(first), "rund roofs 3, a row", ready);
            if (!ready.Ok) yield break;
            yield return TileSnaps(first, "rund roofs 3, a row", ready);
            if (!ready.Ok) yield break;
            int steps = Overlay.UndoCount(pl);
            var added = new List<string>();
            yield return TileHeldRow(TileAt(p, 3f, 0f, TileWalls), added, ready);
            Check("rund roofs 3: holding A and looking along lays a row of four in one undo step", added.Count == 4 && Overlay.UndoCount(pl) == steps + 1,
                $"{added.Count} new, {Overlay.UndoCount(pl)} steps after {steps}; while held {ready.Detail}");
            yield return TilePutAway();
            var row = TileLooks();
            Check("rund roofs 3: the row is one roof", TileSame(joined, row), TileDiff(joined, row));
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("rund roofs 5: undo takes the whole row", TileRecords().Count == 0, $"{TileRecords().Count} tiles left");
            yield return Tap(pl, ModFlyButton.Redo);
            yield return Wait(2f);
            Check("rund roofs 5: redo brings the same row", TileSame(row, TileLooks()), TileDiff(row, TileLooks()));

            // One tile.
            var one = TileAt(p, 0f, -1f, TileWalls);
            yield return TileInHand(mock.From, TileAim(one), "rund roofs 5, one tile", ready);
            if (!ready.Ok) yield break;
            yield return TileSnaps(one, "rund roofs 5, one tile", ready);
            if (!ready.Ok) yield break;
            yield return TilePress(added);
            yield return TilePutAway();
            var with = TileLooks();
            yield return Tap(pl, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("rund roofs 5: undo of one tile takes it and the neighbours close up", added.Count == 1 && TileSame(row, TileLooks()), TileDiff(row, TileLooks()));
            yield return Tap(pl, ModFlyButton.Redo);
            yield return Wait(2f);
            Check("rund roofs 5: redo of one tile brings it and they open again", TileSame(with, TileLooks()), TileDiff(with, TileLooks()));

            // A row looking up from under the eaves' height, and one that starts at a lone wall.
            foreach (var lone in new[] { false, true })
            {
                string what = lone ? "rund roofs 3, a row from a lone wall" : "rund roofs 3, a row from below";
                var walls = new StringBuilder();
                if (lone) RundLine(walls, "st-lone", "wall", TileAt(p, 0f, 0f), 0f, 4f, 4f, 0.25f);
                else walls = TileHouse(p, four, new Vector2Int[0]);
                yield return TilePlant(what, walls, ready);
                if (!ready.Ok) yield break;
                float front = lone ? -0.5f : 0f;
                var start = TileAt(p, 0f, front, TileWalls);
                var from = lone ? mock.From : TileAt(p, 1.5f, -2.5f, 1.5f);
                yield return TileInHand(from, TileAim(start), what, ready);
                if (!ready.Ok) yield break;
                yield return TileSnaps(start, what, ready);
                if (!ready.Ok) continue;
                steps = Overlay.UndoCount(pl);
                yield return TileHeldRow(TileAt(p, lone ? 2f : 3f, front, TileWalls), added, ready, lone ? "rund-roofs-row-lone" : "rund-roofs-row-below");
                Check($"{what}: holding A lays it in one undo step", added.Count == (lone ? 3 : 4) && Overlay.UndoCount(pl) == steps + 1,
                    $"{added.Count} new, {Overlay.UndoCount(pl)} steps after {steps}; while held {ready.Detail}");
                yield return TilePutAway();
            }
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 4

        /// <summary>Empty handed, A on the middle tile of the porch side.</summary>
        private IEnumerator TilePickUp(string id, Vector3 from, string what, Outcome result)
        {
            var p = Player(0);
            yield return EndCamera();
            result.Ok = false;
            yield return RundFly(p, what, result);
            if (!result.Ok) yield break;
            var o = RundLive(id);
            if (o == null) { result.Ok = false; Check($"{what}: the tile is there", false); yield break; }
            float far = Vector3.Distance(from, Box(o.GameObject).center);
            yield return RundCamera(p, from, Box(o.GameObject).center, what);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1.5f);
            var held = BuildMode.HeldBy(p);
            result.Ok = held != null && held == RundLive(id);
            if (!result.Ok) _tileWhy = what + ": the tile isn't in the hand";
            Check($"{what}: the tile is picked up", result.Ok, $"{Named(held)}, {far:F1} m from the camera");
        }

        private IEnumerator TilePicked(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var cell = new Vector2Int(1, 1);
            var id = TileId(cell);
            var without = TileSix.Where(c => c != cell).ToArray();
            yield return TilePlant("rund roofs 4, one missing", TileHouse(p, TileSix, without), ready);
            if (!ready.Ok) yield break;
            var closed = TileLooks();
            yield return TilePlant("rund roofs 4, the house", TileHouse(p, TileSix, TileSix), ready);
            if (!ready.Ok) yield break;
            var full = TileLooks();
            var bytes = RundBytes();
            var from = TileAt(p, 1f, 2.6f, 9f);   // picking up reaches 12 m
            var away = p + new Vector3(-20f, 4f, 4f);

            yield return TilePickUp(id, from, "rund roofs 4, cancelled", ready);
            if (!ready.Ok) yield break;
            yield return LookAt(pl, away);
            yield return Wait(1f);
            Check("rund roofs 4: picked up and aimed away, the others close up", TileSame(closed, TileLooks()), TileDiff(closed, TileLooks()));
            yield return Tap(pl, ModFlyButton.Back);
            yield return Wait(2f);
            Check("rund roofs 4: cancelled, the roof is as it was and so is the file", TileSame(full, TileLooks()) && RundBytes().SequenceEqual(bytes),
                TileDiff(full, TileLooks()));

            yield return TilePickUp(id, from, "rund roofs 4, leaving", ready);
            if (!ready.Ok) yield break;
            yield return LookAt(pl, away);
            yield return Wait(1f);
            BuildMode.CameraOf(pl)?.Stop();
            yield return Wait(2f);
            Check("rund roofs 4: its player leaves Build Mode with it in the hand: the roof is as it was and so is the file",
                TileSame(full, TileLooks()) && RundBytes().SequenceEqual(bytes) && TileGhosts().Count == 0, TileDiff(full, TileLooks()));

            // Deleted: by the Change window on the tile. A tile in the hand has no delete of its own.
            var open = new Outcome();
            yield return RundFly(pl, "rund roofs 4, deleted", ready);
            if (!ready.Ok) yield break;
            var o = RundLive(id);
            if (o == null) { _tileWhy = "the tile to delete isn't there"; yield break; }
            yield return RundCamera(pl, from, Box(o.GameObject).center, "rund roofs 4, deleted");
            yield return Tap(pl, ModFlyButton.Extra1);
            yield return RunaWait(() => KitProbe.Window(pl) != null, 5f, "the tile's window", open);
            yield return Wait(0.5f);
            if (!RundPressRow(pl, "Delete", "rund roofs 4")) { _tileWhy = "no Delete row"; yield break; }
            yield return Wait(2f);
            KitProbe.Window(pl)?.Close();
            Check("rund roofs 4: deleted, that tile goes and the others close up", RunaItem(id) == null && TileSame(closed, TileLooks()), TileDiff(closed, TileLooks()));
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 6

        /// <summary>Player 2 in the game, standing at this spot and really there.</summary>
        private IEnumerator TileSecond(Vector3 spot, string what, Outcome result)
        {
            result.Ok = false;
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { _tileWhy = "no second player"; Check($"{what}: a second player joins", false, ViewportRects()); yield break; }
            yield return Wait(4f);
            yield return TileStand(spot, what, result);
        }

        private IEnumerator TileStand(Vector3 spot, string what, Outcome result)
        {
            result.Ok = false;
            yield return StandUp(LastJoined, spot, spot + Vector3.forward);
            yield return Wait(1.5f);
            var hips = LastJoined.GetPlayerTransform().position;
            result.Ok = new Vector2(hips.x - spot.x, hips.z - spot.z).magnitude <= 1.5f && Mathf.Abs(hips.y - spot.y) <= 2f;
            result.Detail = $"hips {hips:F2}, the spot {spot:F2}";
            Check($"{what}: player 2 stands where the check says", result.Ok, result.Detail);
            if (!result.Ok) _tileWhy = "player 2 isn't where it was stood";
        }

        /// <summary>Player 2's hips over the roof under them.</summary>
        private string TileOn(List<ModWorldObject> roofs, out float over, out bool inside)
        {
            var hips = LastJoined.GetPlayerTransform().position;
            var top = TileTop(roofs, hips);
            over = top == null ? -99f : hips.y - top.Value;
            inside = TileInside(roofs, hips);
            return $"hips {hips.y:F2}, {(top == null ? "no roof under them" : over.ToString("F2") + " over the roof")}{(inside ? ", inside" : "")}";
        }

        /// <summary>Every roof that stands: the tiles, and the fitted one while it's there.</summary>
        private List<ModWorldObject> TileRoofs()
        {
            var roofs = TileObjects(TileRecords());
            var fitted = RundLive("st-fitted");
            if (fitted != null) roofs.Add(fitted);
            return roofs.Where(o => o.IsValid).ToList();
        }

        private sealed class TileStep
        {
            public bool Ok;
            public string Old, AtRecord, Says;
            public readonly List<string> Added = new List<string>(), Sunk = new List<string>();
        }

        /// <summary>
        /// The hand first, the character last: player 1 has the tile snapped, player 2 is put on the slope and the press
        /// follows at once; then 1 s of watching. <paramref name="watched"/>: the tile they have to be over when its record
        /// comes (null: any roof). Slid off before that: taken back and tried again, three times.
        /// </summary>
        private IEnumerator TileUnder(Vector3 p, Vector3 spot, Vector3 place, string watched, string what, TileStep step)
        {
            var mock = TileMockCamera(p);
            var pl = Player(0);
            var ready = new Outcome();
            var tried = new List<string>();
            for (int attempt = 1; attempt <= 3 && !step.Ok; attempt++)
            {
                yield return TileInHand(mock.From, TileAim(place), what, ready);
                if (!ready.Ok) yield break;
                yield return TileSnaps(place, what, ready);
                if (!ready.Ok) yield break;
                var first = watched == null ? null : RundLive(watched);
                if (watched != null && first == null) { _tileWhy = what + ": the tile to watch isn't there"; yield break; }
                step.Old = first == null ? null : ShapeBuilder.SolidOf(first.GameObject)?.Text;
                var before = RunaIds();
                yield return TilePutOn(LastJoined, spot, spot + Vector3.forward);
                yield return Wait(0.4f);
                var says = TileOn(TileRoofs(), out float over, out bool inside);
                if (!(over > 0.1f && over < 1.6f && !inside))
                {
                    tried.Add($"try {attempt}, before the press: {says}");
                    yield return TileStand(OnGround(p + new Vector3(-9f, 0f, -3f)), what + ", off again", ready);
                    continue;
                }
                // Pressed for 0.1 s and looked at every frame: the first one with the new record and its objects.
                yield return Frames(3);
                float t0 = Time.realtimeSinceStartup;
                bool there = false;
                while (!there && Time.realtimeSinceStartup - t0 < 8f)
                {
                    if (Time.realtimeSinceStartup - t0 < 0.1f) KitProbe.FlyPress(pl, ModFlyButton.Use);
                    yield return null;
                    there = RunaIds().Count > before.Count && TileRecords().All(r => RundLive(r.Id) != null);
                }
                if (!there) { _tileWhy = what + ": the press put no tile"; yield break; }
                step.Added.Clear();
                step.Added.AddRange(RunaIds().Where(i => !before.Contains(i)));
                var under = watched == null ? TileRoofs() : new List<ModWorldObject> { RundLive(watched) };
                step.AtRecord = first == null ? null : ShapeBuilder.SolidOf(RundLive(watched).GameObject)?.Text;
                says = TileOn(under, out over, out inside);
                if (over <= -99f)
                {
                    tried.Add($"try {attempt}, when the tile came: {says}");
                    yield return TilePutAway();
                    yield return Tap(pl, ModFlyButton.Undo);
                    yield return Wait(2f);
                    yield return TileStand(OnGround(p + new Vector3(-9f, 0f, -3f)), what + ", off again", ready);
                    continue;
                }
                step.Ok = true;
                step.Says = says;
                step.Sunk.Clear();
                t0 = Time.realtimeSinceStartup;
                do
                {
                    says = TileOn(TileRoofs(), out over, out inside);
                    if (inside || over > -99f && over < 0f) step.Sunk.Add(says);
                    yield return null;
                }
                while (Time.realtimeSinceStartup - t0 < 1f);
                yield return TilePutAway();
            }
            Check($"{what}: player 2 was on it at the press", step.Ok, step.Ok ? step.Says : string.Join("; ", tried.ToArray()));
            if (!step.Ok) _tileWhy = what + ": player 2 was never on it at the press";
        }

        private IEnumerator TileSlope(Vector3 p)
        {
            var ready = new Outcome();
            var ground = OnGround(p + new Vector3(-9f, 0f, -3f));

            // A conversion under player 2: the roof is as high afterwards, they don't sink into it.
            yield return TilePlant("rund roofs 6, a fitted roof", TileFitted(p), ready);
            if (!ready.Ok) yield break;
            var fitted = RundLive("st-fitted");
            var spot = TileAt(p, 0.75f, 0f, TileWalls);
            var top = TileTop(new List<ModWorldObject> { fitted }, spot);
            Check("rund roofs 6: the fitted roof has a slope to stand on", top != null, "no roof at the spot");
            if (top == null) { _tileWhy = "no slope"; yield break; }
            yield return TileSecond(ground, "rund roofs 6, on the fitted roof", ready);
            if (!ready.Ok) yield break;
            var step = new TileStep();
            yield return TileUnder(p, new Vector3(spot.x, top.Value + 0.2f, spot.z), TileAt(p, 2f, 0f, TileWalls), null, "rund roofs 6, a conversion", step);
            if (!step.Ok) yield break;
            Check("rund roofs 6: converted under player 2, they don't sink", step.Added.Count == 5 && step.Sunk.Count == 0,
                $"{step.Added.Count} new, {step.Sunk.Count} frames inside or under it: {step.Sunk.FirstOrDefault()}");

            // A roof that grows under them: the colliders wait, and rise once they're off.
            yield return DropJoinedPlayers();
            var three = TileCells("0,0 1,0 0,1");
            var fourth = new Vector2Int(1, 1);
            yield return TilePlant("rund roofs 6, the roof grown", TileHouse(p, TileFour, TileFour), ready);
            if (!ready.Ok) yield break;
            var grown = TileLooks();
            yield return TilePlant("rund roofs 6, three tiles", TileHouse(p, TileFour, three), ready);
            if (!ready.Ok) yield break;
            var id = TileId(new Vector2Int(0, 0));
            spot = TileAt(p, -0.2f, -0.2f, TileWalls);
            top = TileTop(TileObjects(TileRecords()), spot);
            if (top == null) { _tileWhy = "no roof to stand on"; yield break; }
            yield return TileSecond(ground, "rund roofs 6, on the growing roof", ready);
            if (!ready.Ok) yield break;
            step = new TileStep();
            yield return TileUnder(p, new Vector3(spot.x, top.Value + 0.2f, spot.z), TileAt(p, fourth.x, fourth.y, TileWalls), id,
                "rund roofs 6, the fourth tile", step);
            if (!step.Ok) yield break;
            Check("rund roofs 6: grown under player 2, drawn joined at once", step.Added.Count == 1 && TileSame(grown, TileLooks()), TileDiff(grown, TileLooks()));
            Check("rund roofs 6: the colliders under them wait, they aren't inside", step.Old != null && step.AtRecord == step.Old && step.Sunk.Count == 0,
                $"solid {(step.AtRecord == step.Old ? "as it was" : "changed")} when the tile came, {step.Sunk.Count} frames inside or under: {step.Sunk.FirstOrDefault()}");
            yield return TileStand(ground, "rund roofs 6, off the roof", ready);
            yield return Wait(1f);
            var first = RundLive(id);
            Check("rund roofs 6: once they're off, the colliders are the joined roof's",
                first != null && ShapeBuilder.SolidOf(first.GameObject)?.Text != step.Old, "still the old ones");
            yield return DropJoinedPlayers();
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 7

        /// <summary>RundCamera for any player: their Build Mode camera exactly there.</summary>
        private IEnumerator TileCamera(ModPlayer p, PlayerController pc, Vector3 from, Vector3 aim, string what, Outcome result)
        {
            result.Ok = false;
            var camera = BuildMode.CameraOf(p);
            if (camera == null) { Check($"{what}: the camera is in its place", false, "not flying"); yield break; }
            float far = Vector3.Distance(from, pc.GetPlayerTransform().position);
            if (far > 80f) { Check($"{what}: the camera is in its place", false, $"{far:F0} m from the character"); yield break; }
            var motion = typeof(ModFlyCamera).GetField("Motion", Inner).GetValue(camera);
            motion.GetType().GetField("Position", Inner).SetValue(motion, from);
            motion.GetType().GetField("Velocity", Inner).SetValue(motion, Vector3.zero);
            yield return Frames(2);
            yield return LookAt(p, aim);
            yield return Wait(1f);
            camera = BuildMode.CameraOf(p);
            result.Ok = camera != null && Vector3.Distance(camera.Aim.origin, from) < 0.3f && Vector3.Angle(camera.Aim.direction, aim - camera.Aim.origin) < 3f;
            Check($"{what}: the camera is in its place", result.Ok);
        }

        // Where every tile that shows stands: the held ones and the ghosts.
        private List<string> TileShown()
        {
            var held = Net.LocalPlayers.Select(BuildMode.HeldBy).OfType<ModWorldObject>().Select(o => TilePlace(o.GameObject.transform.position));
            return held.Concat(TileGhosts().Select(g => TilePlace(g.transform.position))).ToList();
        }

        private void TileOnce(string what, int places, bool fittedShown)
        {
            var shown = TileShown();
            bool fitted = TileRoofShown(out string detail);
            Check(what, shown.Count == shown.Distinct().Count() && shown.Count == places && fitted == fittedShown,
                $"{shown.Count} drawn at {shown.Distinct().Count()} places, {places} wanted; the fitted roof: {detail}");
        }

        private IEnumerator TileTwoHands(Vector3 p)
        {
            var mock = TileMockCamera(p);
            var pl = Player(0);
            var ready = new Outcome();
            yield return TilePlant("rund roofs 7, a fitted roof", TileFitted(p), ready);
            if (!ready.Ok) yield break;
            yield return TileSecond(OnGround(p + new Vector3(-9f, 0f, -3f)), "rund roofs 7", ready);
            if (!ready.Ok) yield break;
            var two = Player(1);
            var beside = TileAt(p, 2f, 0f, TileWalls);
            var on = TileAt(p, 0f, 0f, TileWalls);
            var away = p + new Vector3(-20f, 4f, -4f);
            var from2 = mock.From + new Vector3(0f, 1f, 0f);

            yield return TileInHand(mock.From, TileAim(beside), "rund roofs 7, player 1", ready);
            if (!ready.Ok) yield break;
            yield return RundHold(two, TileKey, ready);
            if (!ready.Ok) { _tileWhy = "player 2 has no tile"; yield break; }
            yield return TileCamera(two, LastJoined, from2, TileAim(on), "rund roofs 7, player 2", ready);
            yield return Wait(1f);
            yield return Shot("rund-roofs-two-hands");
            // Four cells of the roof and one beside it.
            TileOnce("rund roofs 7: two hands at one roof, every place is drawn once and the fitted roof is hidden", 5, false);

            yield return LookAt(two, away);
            yield return Wait(1f);
            // Player 2's tile hangs at their aim: one more place.
            TileOnce("rund roofs 7: one looks away while the other still aims, the old roof stays hidden", 6, false);
            yield return LookAt(pl, away);
            yield return Wait(1f);
            Check("rund roofs 7: both look away, the fitted roof is back and no ghost is left", TileRoofShown(out string detail) && TileGhosts().Count == 0,
                $"{detail}, {TileGhosts().Count} ghosts");
            yield return LookAt(pl, TileAim(beside));
            yield return LookAt(two, TileAim(on));
            yield return Wait(1f);
            TileOnce("rund roofs 7: both aim again, every place once", 5, false);
            BuildMode.CameraOf(two)?.Stop();
            yield return Wait(2f);
            TileOnce("rund roofs 7: player 2 leaves Build Mode, player 1's stands alone", 5, false);
            yield return TilePutAway();
            Check("rund roofs 7: player 1 puts theirs away, the fitted roof is back and no ghost is left", TileRoofShown(out detail) && TileGhosts().Count == 0
                && TileRecords().Count == 0, $"{detail}, {TileGhosts().Count} ghosts");
            yield return DropJoinedPlayers();
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 8

        private IEnumerator TileTuned(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var cell = new Vector2Int(2, 1);
            var id = TileId(cell);
            yield return TilePlant("rund roofs 8, one tile", TileHouse(p, new Vector2Int[0], new[] { cell }), ready);
            if (!ready.Ok) yield break;
            var lone = TileLooks().Values.FirstOrDefault();
            yield return TilePlant("rund roofs 8, one missing", TileHouse(p, TileSix, TileSix.Where(c => c != cell)), ready);
            if (!ready.Ok) yield break;
            var closed = TileLooks();
            yield return TilePlant("rund roofs 8, the house", TileHouse(p, TileSix, TileSix), ready);
            if (!ready.Ok) yield break;
            var full = TileLooks();
            var place = TileAt(p, cell.x, cell.y, TileWalls);
            var from = place + new Vector3(2f, 5f, 6f);

            yield return RundFly(pl, "rund roofs 8", ready);
            if (!ready.Ok) yield break;
            var o = RundLive(id);
            if (o == null) { _tileWhy = "the tile isn't there"; yield break; }
            yield return RundCamera(pl, from, Box(o.GameObject).center, "rund roofs 8");
            yield return Tap(pl, ModFlyButton.Extra1);
            yield return RunaWait(() => KitProbe.Window(pl) != null, 5f, "the tile's window");
            yield return Wait(0.5f);
            var tuning = new Outcome();
            yield return RundTune(pl, FineTune.PositionLabel, "rund roofs 8", tuning);
            if (!tuning.Ok) { _tileWhy = "no fine tuning"; yield break; }
            yield return RundArrows(pl, new Vector2Int(1, 0), 30);
            yield return RundKeepTune(pl, "rund roofs 8");
            KitProbe.Window(pl)?.Close();
            yield return Wait(1f);
            o = RundLive(id);
            float moved = o == null ? 0f : Vector3.Distance(o.GameObject.transform.position, place);
            Check("rund roofs 8: fine tuning moved the tile off its place", moved > 0.15f, $"{moved:F2} m");
            var others = TileLooks();
            var itself = o == null ? "" : TilePrint(o.GameObject);
            if (o != null) others.Remove(TilePlace(o.GameObject.transform.position));
            Check("rund roofs 8: moved off, it is a lone tile and the others close up", itself == lone && TileSame(closed, others),
                $"itself {(itself == lone ? "lone" : "not lone")}; {TileDiff(closed, others)}");

            yield return TilePickUp(id, from, "rund roofs 8, snapped back", ready);
            if (!ready.Ok) yield break;
            yield return RundCamera(pl, TileMockCamera(p).From, TileAim(place), "rund roofs 8, aimed at its place");
            yield return TileSnaps(place, "rund roofs 8, aimed at its place", ready);
            if (!ready.Ok) yield break;
            yield return PressHold(pl, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            yield return TilePutAway();
            Check("rund roofs 8: snapped back, it joins again", TileSame(full, TileLooks()), TileDiff(full, TileLooks()));
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 9

        // By where each stands from the first cell's tile: the same after a move.
        private Dictionary<string, string> TileLooksFrom(string anchor)
        {
            var a = RundLive(anchor);
            var looks = new Dictionary<string, string>();
            if (a == null) return looks;
            var turn = Quaternion.Inverse(a.GameObject.transform.rotation);
            foreach (var o in TileObjects(TileRecords()))
                looks[TilePlace(turn * (o.GameObject.transform.position - a.GameObject.transform.position))] = TilePrint(o.GameObject);
            return looks;
        }

        private IEnumerator TileAway(Vector3 p)
        {
            var ready = new Outcome();
            var anchor = TileId(new Vector2Int(0, 0));
            var house = TileT;
            yield return TilePlant("rund roofs 9, a T house", TileHouse(p, house, house), ready);
            if (!ready.Ok) yield break;
            var looks = TileLooks();
            var ids = RunaRecords().Select(r => r.Id).ToList();
            var built = RunaBuilt();

            var gone = new Outcome();
            yield return SeaGo(RundSite0 + new Vector3(-32f, 0f, 0f), true, gone);
            float far = gone.Ok ? Vector3.Distance(LocalPc().GetPlayerTransform().position, p) : 0f;
            Check("rund roofs 9: the character goes over 400 m away", gone.Ok && far > 400f, $"{far:F0} m, {gone.Detail}");
            yield return Wait(8f);
            Info($"[rund] roofs 9: from {far:F0} m {ids.Count(built.Has)} of {ids.Count} parts are still built");
            var back = new Outcome();
            yield return Travel(_field.x, _field.z, () => Ground(_field.x, _field.z), back);
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 60f, "the house again");
            yield return Wait(3f);
            Check("rund roofs 9: back again, the same looks", back.Ok && TileSame(looks, TileLooks()), $"{back.Detail}; {TileDiff(looks, TileLooks())}");

            var again = new Outcome();
            yield return RundWorldAgain(again);
            Check("rund roofs 9: the world is left and entered again", again.Ok, again.Detail);
            if (!again.Ok) { _tileWhy = "no world after the reload"; yield break; }
            yield return Travel(_field.x, _field.z, () => Ground(_field.x, _field.z), back);
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 90f, "the house after the reload");
            yield return Wait(5f);
            Check("rund roofs 9: after the reload, the same looks", TileSame(looks, TileLooks()), TileDiff(looks, TileLooks()));

            // The house moved and taken back.
            var pl = Player(0);
            yield return RundFly(pl, "rund roofs 9, a move", ready);
            if (!ready.Ok) yield break;
            yield return TilePlant("rund roofs 9, a house to move", TileHouse(p, TileSix, TileSix), ready);
            if (!ready.Ok) yield break;
            ids = RunaRecords().Select(r => r.Id).ToList();
            looks = TileLooksFrom(anchor);
            var start = RundLive(anchor).GameObject.transform.position;
            var middle = TileAt(p, 1f, 0.5f);
            var wall = RunaRecords().First(r => r.Key == "wall" || r.Key == "wall.door").Id;
            int n = 0;
            foreach (var to in new[] { middle + new Vector3(0f, 0f, 8f), middle })
            {
                string what = n++ == 0 ? "rund roofs 9, moved" : "rund roofs 9, moved back";
                var held = new Outcome();
                yield return RundTakeBuilding(pl, wall, middle, p.y + 16f, ids.Count, what, held);
                if (!held.Ok) { _tileWhy = what + ": the house isn't in the hand"; yield break; }
                yield return RundAimBuilding(pl, to);
                yield return Tap(pl, ModFlyButton.Use);
                yield return Wait(3f);
                var a = RundLive(anchor);
                float way = a == null ? 0f : Vector3.Distance(a.GameObject.transform.position, start);
                Check($"{what}: the house is put down {(n == 1 ? "elsewhere" : "near where it was")}", BuildMode.SessionOf(pl)?.Building.Move == null
                    && (n == 1 ? way > 4f : way < 4f), $"{way:F1} m from where it was, '{RundTitle(pl)}'");
                var now = TileLooksFrom(anchor);
                Check($"{what}: the same looks", TileSame(looks, now), TileDiff(looks, now));
            }
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 10

        private static float TileMiddle(List<float> ms) => ms.Count == 0 ? -1f : ms.OrderBy(x => x).ElementAt(ms.Count / 2);

        /// <summary>Where the longest of some frames went, from what MapOverlay measures itself (FrameCost, from one of its
        /// ticks to the next).</summary>
        private sealed class TileFrame
        {
            public float Ms;
            public int At, Collections;
            public readonly double[] Parts = new double[FrameCost.Names.Length];
            public readonly List<(float Ms, ModCost.Sums Mod)> Frames = new List<(float, ModCost.Sums)>();

            public string EachFrame() => string.Join("; ", Frames.Select((f, i) =>
                $"{i + 1}: {f.Ms:F1} ms, press {f.Mod.PressMs:F1}, map {f.Mod.MapMs:F1}, roof {f.Mod.RoofMs:F1}, {f.Mod.Reshapes} Reshape, {f.Mod.MapNears} MapNear").ToArray());

            public override string ToString() => $"{Ms:F1} ms (frame {At} after the press): "
                + string.Join(", ", FrameCost.Names.Select((n, i) => $"{n} {Parts[i]:F1}").ToArray()) + $", {Collections} collections";
        }

        // The longest of the frames right after.
        private static IEnumerator TileFrames(int frames, float[] worst, TileFrame split = null)
        {
            worst[0] = 0f;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                var mod = ModCost.Take();
                split?.Frames.Add((ms, mod));
                if (split != null && ms > worst[0])
                {
                    split.Ms = ms;
                    split.At = i + 1;
                    split.Collections = FrameCost.LastCollections;
                    Array.Copy(FrameCost.Last, split.Parts, split.Parts.Length);
                }
                worst[0] = Mathf.Max(worst[0], ms);
            }
        }

        /// <summary>So many presses of what's in the hand at this place, each taken back: the longest frame of each.</summary>
        private IEnumerator TilePresses(string key, Vector3 from, Vector3 aim, Vector3 place, string what, int rounds, List<float> times, List<string> split)
        {
            var p = Player(0);
            yield return EndCamera();
            var ready = new Outcome();
            yield return RundFly(p, what, ready);
            if (!ready.Ok) yield break;
            var longest = new List<TileFrame>();
            var worst = new float[1];
            yield return RundCamera(p, from, aim, what);
            var own = new List<double>();
            string stopped = null;
            int again = 0;
            for (int round = 0; round < rounds; round++)
            {
                string at = $"round {round + 1}: ";
                BuildMode.TakeShape(p, key);
                yield return Until(() => BuildMode.HeldBy(p) != null, 10f, ready);
                if (!ready.Ok) { stopped = at + "nothing in the hand after 10 s"; break; }
                yield return Until(() => Vector3.Distance(TileHeldAt(), place) < 0.02f, 3f, ready);
                if (!ready.Ok)
                {
                    again++;
                    yield return RundCamera(p, from, aim, what + ", aimed again");
                    yield return Until(() => Vector3.Distance(TileHeldAt(), place) < 0.02f, 3f, ready);
                }
                if (!ready.Ok)
                {
                    var camera = BuildMode.CameraOf(p);
                    stopped = at + $"the hand {Vector3.Distance(TileHeldAt(), place):F2} m from its place after two goes, "
                        + (camera == null ? "no camera" : $"camera {Vector3.Distance(camera.Aim.origin, from):F2} m and {Vector3.Angle(camera.Aim.direction, aim - camera.Aim.origin):F1} degrees off")
                        + $", focus {Application.isFocused}";
                    break;
                }
                // The records are read before the press and after its frames, never between, so nothing of it is measured.
                var before = RunaIds();
                yield return Frames(3);
                // A row-laying part is put at the release, the frame after.
                KitProbe.FlyPress(p, ModFlyButton.Use);
                var frame = new TileFrame();
                yield return TileFrames(12, worst, frame);
                var added = RunaIds().Where(i => !before.Contains(i)).ToList();
                if (added.Count != 1) { stopped = at + (added.Count == 0 ? "no new record" : $"{added.Count} new records"); break; }
                var record = RunaItem(added[0]);
                bool stands = RundLive(added[0]) is ModWorldObject made && !made.IsHeld;
                if (record.Key != key || record.Pos == null || Vector3.Distance(RundPoint(record.Pos), place) > 0.02f || !stands)
                {
                    stopped = at + $"the new record is {record.Key} at {(record.Pos == null ? "no place" : RundPoint(record.Pos).ToString("F2"))}, standing {stands}";
                    break;
                }
                if (!(frame.Frames.Sum(x => x.Mod.PressMs) > 0) || key == TileKey && frame.Frames.Sum(x => x.Mod.Reshapes) == 0)
                {
                    stopped = at + "the press isn't in the measured frames";
                    break;
                }
                times.Add(worst[0]);
                longest.Add(frame);
                own.Add(frame.Frames.Sum(x => x.Mod.PressMs + x.Mod.RoofMs));
                yield return TilePutAway();
                Overlay.Undo(p, BuildMode.Idle);
                yield return Wait(0.7f);
                int left = RunaIds().Count;
                if (left != before.Count) { stopped = at + $"{left} records after the undo, {before.Count} before the press"; break; }
            }
            Check($"{what}: {rounds} presses measured", times.Count == rounds && stopped == null,
                $"{times.Count} placed and taken back, {again} aimed again{(stopped == null ? "" : ", stopped: " + stopped)}");
            if (own.Count > 0)
                Info($"[rund] roofs 10, {what}: the mod's own press and roof over the 12 frames, the middle press {own.OrderBy(x => x).ElementAt(own.Count / 2):F1} ms (load stretches it too)");
            // The press whose longest frame is the middle one.
            if (longest.Count > 0)
            {
                var middle = longest.OrderBy(f => f.Ms).ElementAt(longest.Count / 2);
                split.Add($"{what}: {middle}");
                Info($"[rund] roofs 10, {what}, the 12 frames of the middle press (the mod's ms overlap): {middle.EachFrame()}");
            }
            yield return TilePutAway();
        }

        private bool _tilePressed;

        /// <summary>How far over a floor's press a roof's may be, ms.</summary>
        private const float RoofPressOver = 10f;

        // Where the floor to compare with stands: 60 m from the roofs, which reach to +x and +z of p, so that neither is in the
        // other's map. Of the places that are level and empty, the one nearest the character (the camera is held within 80 m).
        private Vector3? TileFloorSite(Vector3 p)
        {
            var me = LocalPc().GetPlayerTransform().position;
            var tried = new List<string>();
            foreach (var by in new[] { new Vector3(-60f, 0f, 0f), new Vector3(0f, 0f, -60f), new Vector3(-43f, 0f, -43f) }.OrderBy(v => Vector3.Distance(p + v, me)))
            {
                var at = OnGround(p + by);
                if (!RundFlat(at, -4f, 8f, -6f, 4f, out _, out float top)) { tried.Add($"{by} not level"); continue; }
                var taken = Physics.OverlapBox(new Vector3(at.x + 2f, top + 6f, at.z), new Vector3(5f, 5.5f, 4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .FirstOrDefault(c => c.GetComponentInParent<PlayerCharacter>() == null);
                if (taken != null) { tried.Add($"{by} by {taken.transform.root.name}"); continue; }
                Info($"[rund] roofs 10: the floor to compare with stands {by} from the roofs{(tried.Count == 0 ? "" : ", after " + string.Join(", ", tried.ToArray()))}");
                return new Vector3(at.x, top + 0.5f, at.z);
            }
            Check("rund roofs 10: there is free level ground for the floor to compare with", false, string.Join(", ", tried.ToArray()));
            return null;
        }

        /// <summary>30 presses on roofs of these many tiles, so many wide, each roof's held against 15 presses beside a floor
        /// before them and 15 after.</summary>
        private IEnumerator TilePressCosts(Vector3 p, params (int Count, int Wide)[] roofs)
        {
            ModCost.On();
            yield return TilePressRoofs(p, roofs);
            ModCost.Off();
        }

        private IEnumerator TilePressRoofs(Vector3 p, (int Count, int Wide)[] roofs)
        {
            var ready = new Outcome();
            var near = new Vector3(6f, 9f, -10f);          // from the place aimed at
            var split = new List<string>();
            _tilePressed = false;
            var floorSite = TileFloorSite(p);
            if (floorSite == null) yield break;
            var floorP = floorSite.Value;
            var floorAt = TileAt(floorP, 1f, 0f);

            foreach (var (count, wide) in roofs)
            {
                var cells = Enumerable.Range(0, count).Select(i => new Vector2Int(i % wide, i / wide)).ToList();
                var lines = TileHouse(p, new Vector2Int[0], cells);
                RundFloorLine(lines, "st-tile-floor", floorP);
                string what = $"rund roofs 10, {count} tiles";
                yield return TilePlant(what, lines, ready);
                if (!ready.Ok) yield break;
                var place = TileAt(p, wide, 0f, TileWalls);
                List<float> before = new List<float>(), times = new List<float>(), after = new List<float>();
                yield return TilePresses("floor", floorAt + near, floorAt, floorAt, what + ", the floor before", 15, before, split);
                yield return TilePresses(TileKey, place + near, TileAim(place), place, what, 30, times, split);
                yield return TilePresses("floor", floorAt + near, floorAt, floorAt, what + ", the floor after", 15, after, split);
                float time = TileMiddle(times), floor = TileMiddle(before.Concat(after).ToList()), first = TileMiddle(before), last = TileMiddle(after);
                string got = $"{time:F1} ms, a floor {floor:F1} ms ({first:F1} before, {last:F1} after; middle of the longest frame of each press)";
                if (first >= 0f && last >= 0f && Mathf.Abs(first - last) > 3f) Info($"[rund] roofs 10, {count} tiles: PC not quiet: not judged: {got}");
                else Check($"rund roofs 10: a press on a roof of {count} is at most {RoofPressOver:F0} ms over a floor's",
                    time >= 0f && first >= 0f && last >= 0f && time <= floor + RoofPressOver, got);
            }
            Info("[rund] roofs 10: the longest frame of the middle press, in parts: " + string.Join(" | ", split.ToArray()));
            _tilePressed = true;
        }

        private IEnumerator TilePressOnly(Vector3 p)
        {
            yield return TilePressCosts(p, (16, 4), (100, 10));
            _tileDone = _tilePressed;
        }

        private IEnumerator TileCost(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            var high = p + new Vector3(0f, TileWalls, 0f);
            var from = p + new Vector3(-10f, 20f, -18f);   // the pictures of 100; the hand reaches 25 m
            var near = new Vector3(6f, 9f, -10f);          // from the place aimed at

            yield return TilePressCosts(p, (1, 1), (16, 4), (100, 10));
            if (!_tilePressed) yield break;

            // The hand going to and fro beside 100 tiles.
            yield return RundHold(pl, TileKey, ready);
            if (ready.Ok)
            {
                var a = TileAim(TileAt(p, 10f, 0f, TileWalls));
                var b = TileAim(TileAt(p, 10f, 2f, TileWalls));
                yield return RundCamera(pl, TileAt(p, 10f, 0f, TileWalls) + near, a, "rund roofs 10, the hand");
                var still = new List<float>();
                var worst = new float[1];
                for (int i = 0; i < 30; i++)
                {
                    yield return TileFrames(10, worst);
                    still.Add(worst[0]);
                }
                // Turned at once: LookAt waits three frames, and the hand's own frame would be among them.
                var turned = new List<float>();
                for (int i = 0; i < 30; i++)
                {
                    var camera = BuildMode.CameraOf(pl);
                    if (camera == null) break;
                    var d = (i % 2 == 0 ? b : a) - camera.Aim.origin;
                    var now = camera.Aim.direction;
                    KitProbe.FlyMove(pl, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(now), Yaw(d)) / 5f, -(Pitch(d) - Pitch(now)) / 5f));
                    yield return TileFrames(10, worst);
                    turned.Add(worst[0]);
                }
                Check("rund roofs 10: the frame in which the hand changes place is at most 10 ms over the others", turned.Count == 30
                    && TileMiddle(turned) <= TileMiddle(still) + 10f, $"{TileMiddle(turned):F1} ms, standing still {TileMiddle(still):F1} ms, {turned.Count} turns");
            }
            yield return TilePutAway();

            // The first look at a 16 x 16 roof: the roof that stands there as it is, and then what it becomes.
            var floors = Enumerable.Range(0, 16).Select(i => new Vector2Int(i % 4, i / 4)).ToList();
            var lines = RundRoomLines(p, floors);
            RundLine(lines, "st-fitted", "roof", TileAt(p, 1.5f, 1.5f, TileWalls), 0f, 16f, 6f, 16f);
            yield return TilePlant("rund roofs 10, a 16 x 16 roof", lines, ready);
            if (!ready.Ok) yield break;
            yield return RundHold(pl, TileKey, ready);
            if (ready.Ok)
            {
                var eye = p + new Vector3(-12f, 18f, -12f);
                yield return RundCamera(pl, eye, p + new Vector3(-20f, 4f, -4f), "rund roofs 10, looking away");
                var worst = new float[1];
                yield return TileFrames(20, worst);
                float still = worst[0];
                var camera = BuildMode.CameraOf(pl);
                var d = TileAim(TileAt(p, 0f, 0f, TileWalls)) - camera.Aim.origin;
                KitProbe.FlyMove(pl, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(camera.Aim.direction), Yaw(d)) / 5f, -(Pitch(d) - Pitch(camera.Aim.direction)) / 5f));
                yield return TileFrames(20, worst);
                Check("rund roofs 10: the first look at a 16 x 16 roof is at most 10 ms over the others", TileGhosts().Count == 15 && worst[0] <= still + 10f,
                    $"{worst[0]:F1} ms, standing still {still:F1} ms, {TileGhosts().Count} ghosts");
            }
            yield return TilePutAway();

            // 100 tiles standing against 100 floors, for the log.
            var hundred = Enumerable.Range(0, 100).Select(i => new Vector2Int(i % 10, i / 10)).ToList();
            foreach (var tiles in new[] { true, false })
            {
                var text = new StringBuilder();
                if (tiles) text = TileHouse(p, new Vector2Int[0], hundred);
                else foreach (var c in hundred) RundFloorLine(text, $"st-tile-floor{c.x}_{c.y}", TileAt(p, c.x, c.y));
                yield return TilePlant("rund roofs 10, 100 " + (tiles ? "tiles" : "floors"), text, ready);
                if (!ready.Ok) yield break;
                yield return EndCamera();
                BuildMode.CameraOf(pl)?.Stop();
                yield return Look("rund roofs", from, TileAt(p, 4.5f, 4.5f), 3f);
                var frames = new List<float>();
                yield return RunaFrames(5f, frames);
                Info($"[rund] roofs 10: looking at 100 {(tiles ? "tiles" : "floors")}: {TileMiddle(frames):F2} ms a frame");
                yield return EndCamera();
            }
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 11, the rest

        private IEnumerator TileJoints(Vector3 p)
        {
            var pl = Player(0);
            var ready = new Outcome();
            yield return TilePlant("rund roofs 11, six tiles", TileHouse(p, TileSix, TileSix), ready);
            if (!ready.Ok) yield break;
            yield return TilePicture("rund-roofs-joints-day", TileAt(p, 1f, -1.2f, 9f), TileAt(p, 1f, 0.5f, 5f));
            yield return RundFly(pl, "rund roofs 11, the menu", ready);
            if (!ready.Ok) yield break;
            var item = RunaItems().FirstOrDefault(i => i.Key == TileKey);
            Check("rund roofs 11: the Build menu has the roof tile", item != null);
            if (item == null) yield break;
            yield return Tap(pl, MenuKeys.Open);
            yield return RunaWait(() => KitProbe.Window(pl)?.Title == BuildMenu.Title, 5f, "the Build menu");
            if (KitProbe.Window(pl) is var menu && menu != null) menu.TabId = item.Tab;
            var made = new Outcome();
            yield return RunaWait(() => MapOverlay.Icons.LastPixels(TileKey) != null, 30f, "the tile's picture", made);
            yield return Wait(1f);
            Check("rund roofs 11: the tile has its picture in the menu", made.Ok, "none after 30 s");
            yield return Shot("rund-roofs-menu");
            KitProbe.Window(pl)?.Close();
            _tileDone = true;
        }

        // ------------------------------------------------------------------ 11

        private IEnumerator TileNight(Vector3 p)
        {
            var ready = new Outcome();
            var porch = TileSix.Concat(TileCells("0,-1 1,-1 2,-1")).ToArray();
            var lines = TileHouse(p, TileSix, porch);
            LampLine(lines, "st-tile-lamp", Shapes.LampDome, TileAt(p, 1f, -1f, TileWalls));
            yield return TilePlant("rund roofs 11, a porch with a lamp", lines, ready);
            if (!ready.Ok) yield break;
            Check("rund roofs 11: the porch has tiles, no walls", TileRecords().Count == porch.Length, $"{TileRecords().Count} of {porch.Length}");
            var mock = TileMockCamera(p);
            yield return TilePicture("rund-roofs-porch-no-walls", mock.From, mock.At);
            yield return SetHour(LampNight);
            yield return Wait(2f);
            var light = LampLight("st-tile-lamp");
            Check("rund roofs 11: the lamp under the porch tile is on at night", light != null && light.enabled, light == null ? "no light" : $"{light.intensity:F2}");
            yield return TilePicture("rund-roofs-night-lamp", mock.From, mock.At);
            yield return TilePicture("rund-roofs-night-under", TileAt(p, 2.5f, -2.5f, 1.8f), TileAt(p, 1f, -0.8f, 3.8f));
            yield return TilePicture("rund-roofs-night-above", TileAt(p, 1f, -3.5f, 14f), TileAt(p, 1f, 0f, 4.5f));
            yield return SetHour(LampDay);
            _tileDone = true;
        }
    }
}
