// s:grass, version 0.2.0: the island's grass under floors. What is checked is read back from the graphics card, never the
// mod's own copy. The pictures "rund-grass-before-*" and "rund-grass-after-*" are the same four cameras, without and with a
// small house.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using VisualDesignCafe.Rendering.Instancing;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // Open grass in the game's own files: 12.6 plants per 8 x 8 m here and 6 and 10 m east, no tree or thing in the way.
        private static readonly Vector2[] GrassPlaces = { new Vector2(-96f, -448f), new Vector2(-32f, -420f), new Vector2(172f, -128f),
            new Vector2(284f, -376f), new Vector2(316f, -324f) };
        private const float GrassAround = 30f, GrassNear = 8f;

        // Set on the way: where the character stands, the place it looks at, and the game's log of the section.
        private Vector3 _grassStand, _grassSpot;
        private LogCapture _grassLog;

        private sealed class GrassList { internal Vector3 Corner; internal InstanceMatrix[] Plants; }

        private static Dictionary<string, GrassList> GrassRead()
        {
            var read = new Dictionary<string, GrassList>(StringComparer.Ordinal);
            foreach (var (name, corner, buffer) in Grass.Lists())
                read[name] = new GrassList { Corner = corner, Plants = GrassBuffer.Read(buffer) };
            return read;
        }

        private static float GrassFlat(GrassList list, InstanceMatrix m, Vector3 spot) =>
            new Vector2(list.Corner.x + m.Packed1.x - spot.x, list.Corner.z + m.Packed1.z - spot.z).magnitude;

        // The lists that have a plant within `radius` of the spot.
        private static Dictionary<string, GrassList> GrassRound(Vector3 spot, float radius) =>
            GrassRead().Where(p => p.Value.Plants.Any(m => GrassFlat(p.Value, m, spot) <= radius)).ToDictionary(p => p.Key, p => p.Value);

        private List<GrassFloor> GrassFloorsNow() => RunaRecords().Where(r => r.Kind == MapItem.Shape && r.Key == "floor").Select(r =>
        {
            float[] p = r.Pos, q = r.Rot, s = r.Size;
            return new GrassFloor { X = p[0], Y = p[1], Z = p[2], Qx = q[0], Qy = q[1], Qz = q[2], Qw = q[3], W = s[0], H = s[1], D = s[2] };
        }).ToList();

        private static bool GrassSame(InstanceMatrix a, InstanceMatrix b) =>
            a.Packed1.x == b.Packed1.x && a.Packed1.y == b.Packed1.y && a.Packed1.z == b.Packed1.z && a.Packed1.w == b.Packed1.w
            && a.Packed2.x == b.Packed2.x && a.Packed2.y == b.Packed2.y && a.Packed2.z == b.Packed2.z && a.Packed2.w == b.Packed2.w;

        /// <summary>
        /// The lists as they are against the first ones and the floors: none may reach over an edge by more than 0.05 m, every
        /// plant more than 3 m from all floors is bit for bit the first one, the numbers are the same. "Expected" is how many
        /// of the first plants the floors there have to change: none changed with some expected is the mod's fault, none
        /// expected the test's. With <paramref name="say"/> false it is only logged.
        /// </summary>
        private bool GrassJudge(string what, Dictionary<string, GrassList> first, bool someUnder, bool say = true)
        {
            var now = GrassRead();
            var floors = GrassFloorsNow();
            string name = $"{what}: nothing reaches over a floor's edge, the rest is as before";
            if (someUnder && floors.Count == 0) { GrassSaid(say, name, false, "no floor"); return false; }
            int expected = first.Values.Sum(l => l.Plants.Count(m => floors.Any(f => GrassRules.Factor(f, l.Corner.x + m.Packed1.x,
                l.Corner.y + m.Packed1.y, l.Corner.z + m.Packed1.z, m.Packed2.x, m.Packed2.y) < 1f)));
            int plants = 0, over = 0, far = 0, counts = 0, gone = 0, touched = 0;
            float worst = 0f;
            foreach (var pair in first)
            {
                if (!now.TryGetValue(pair.Key, out var list)) { gone++; continue; }
                var was = pair.Value.Plants;
                if (list.Plants.Length != was.Length) { counts++; continue; }
                for (int i = 0; i < was.Length; i++)
                {
                    var m = list.Plants[i];
                    var at = list.Corner + new Vector3(m.Packed1.x, m.Packed1.y, m.Packed1.z);
                    var home = pair.Value.Corner + new Vector3(was[i].Packed1.x, was[i].Packed1.y, was[i].Packed1.z);
                    bool away = true;
                    plants++;
                    if (!GrassSame(m, was[i])) touched++;
                    foreach (var f in floors)
                    {
                        var turn = Quaternion.Inverse(new Quaternion(f.Qx, f.Qy, f.Qz, f.Qw));
                        var pivot = new Vector3(f.X, f.Y, f.Z);
                        var h = turn * (home - pivot);
                        if (new Vector2(Mathf.Max(Mathf.Abs(h.x) - f.W / 2f, 0f), Mathf.Max(Mathf.Abs(h.z) - f.D / 2f, 0f)).magnitude <= 3f) away = false;
                        var q = turn * (at - pivot);
                        if (q.y > 0f || q.y + m.Packed2.y <= -f.H) continue;
                        float s = new Vector2(Mathf.Max(Mathf.Abs(q.x) - f.W / 2f, 0f), Mathf.Max(Mathf.Abs(q.z) - f.D / 2f, 0f)).magnitude;
                        float reach = 0.5f * m.Packed2.x - s;
                        if (reach > 0.051f) { over++; worst = Mathf.Max(worst, reach); }
                    }
                    if (away && !GrassSame(m, was[i])) far++;
                }
            }
            bool right = first.Count > 0 && over == 0 && far == 0 && counts == 0 && gone == 0 && (!someUnder || touched > 0);
            GrassSaid(say, name, right,
                $"{floors.Count} floors, {first.Count} lists ({gone} not there, {counts} another number), {plants} plants, {touched} changed "
                + $"({expected} expected), {over} over the edge (worst {worst:F3} m), {far} changed further than 3 m off");
            return right;
        }

        private void GrassSaid(bool check, string what, bool right, string detail)
        {
            if (check) Check(what, right, detail);
            else Info($"[grass] {what}: {(right ? "right" : "wrong")}: {detail}");
        }

        private void GrassSay(string when) => Info($"[grass] {when}: {Grass.Reads} reads, {Grass.Writes} writes, {Grass.Pending} waiting, "
            + $"slowest read {Grass.SlowestRead:F3} ms, slowest write {Grass.SlowestWrite:F3} ms");

        private void GrassAsFirst(string what, Dictionary<string, GrassList> first)
        {
            var now = GrassRead();
            int gone = 0, other = 0;
            foreach (var pair in first)
            {
                if (!now.TryGetValue(pair.Key, out var list)) { gone++; continue; }
                var was = pair.Value.Plants;
                if (list.Plants.Length != was.Length) { other += was.Length; continue; }
                for (int i = 0; i < was.Length; i++)
                    if (!GrassSame(list.Plants[i], was[i])) other++;
            }
            Check($"{what}: the lists are the first ones exactly", first.Count > 0 && gone == 0 && other == 0,
                $"{first.Count} lists, {gone} not there, {other} plants differ");
        }

        // The terrain itself: what a cast from above meets first may be a tree's crown.
        private static float? GrassEarth(float x, float z)
        {
            foreach (var terrain in Terrain.activeTerrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;
                Vector3 corner = terrain.GetPosition(), size = terrain.terrainData.size;
                if (x < corner.x || z < corner.z || x > corner.x + size.x || z > corner.z + size.z) continue;
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + corner.y;
            }
            return null;
        }

        private static float? GrassTop(Vector3 middle, float half)
        {
            float high = float.MinValue;
            for (float x = -half; x <= half; x += 1f)
                for (float z = -half; z <= half; z += 1f)
                {
                    if (!(GrassEarth(middle.x + x, middle.z + z) is float y)) return null;
                    high = Mathf.Max(high, y);
                }
            return high;
        }

        // Level ground to stand on beside the place, nothing over it or in it; null when no side will do.
        private Vector3? GrassStand(Vector2 place)
        {
            var offsets = new[] { new Vector2(-18f, 0f), new Vector2(0f, 18f), new Vector2(28f, 0f), new Vector2(0f, -18f) };
            foreach (var offset in offsets)
            {
                var at = place + offset;
                string why = GrassNoStand(at, out float y);
                if (why == null) return new Vector3(at.x, y, at.y);
                Info($"[grass] stand ({at.x}, {at.y}) refused: {why}");
            }
            return null;
        }

        private string GrassNoStand(Vector2 at, out float y)
        {
            y = 0f;
            if (!(GrassEarth(at.x, at.y) is float here)) return "no terrain";
            y = here;
            foreach (float ring in new[] { 4f, 8f, 12f })
                for (int i = 0; i < 16; i++)
                {
                    float turn = i * Mathf.PI / 8f, x = at.x + Mathf.Cos(turn) * ring, z = at.y + Mathf.Sin(turn) * ring;
                    if (!(GrassEarth(x, z) is float there)) return $"no terrain {ring} m off";
                    if (Mathf.Abs(there - here) > 1f) return $"{there - here:F1} m up {ring} m off";
                }
            if (!(Ground(at.x, at.y) is Vector3 first)) return "nothing solid";
            if (Mathf.Abs(first.y - here) > 0.3f) return $"the first solid thing is {first.y - here:F1} m over the terrain";
            foreach (var c in Physics.OverlapCapsule(new Vector3(at.x, here + 0.47f, at.y), new Vector3(at.x, here + 1.45f, at.y), 0.35f,
                         _mask, QueryTriggerInteraction.Ignore))
                if (!Ignored(c) && ModInterop.As<TerrainCollider>(c) == null) return "in the way: " + c.name;
            return null;
        }

        // To the stand and seen to be there. With settle the character is stood up and the squares waited for; without,
        // the caller has about the second Travel ends with.
        private IEnumerator GrassGo(Func<Vector3?> landing, Vector2 load, Vector3 spot, string when, Outcome result, bool settle = true)
        {
            result.Ok = false;
            _grassSpot = spot;
            for (int i = 0; i < 2 && !result.Ok; i++)
            {
                BuildMode.CameraOf(Player(0))?.Stop();
                var reached = new Outcome();
                yield return Travel(load.x, load.y, () =>
                {
                    var at = landing();
                    if (at != null) _grassStand = at.Value;
                    return at;
                }, reached);
                if (!reached.Ok) { result.Detail = reached.Detail; yield break; }
                if (settle)
                {
                    yield return StandUp(LocalPc(), _grassStand, _grassStand + Vector3.forward);
                    yield return Wait(5f);
                    yield return RunaWait(() => ModWorld.AreaAt(spot) != null && ModWorld.AreaAt(spot + Vector3.right * 10f) != null, 20f,
                        "the squares of the place");
                }
                result.Ok = GrassThere(when);
            }
            if (!result.Ok) result.Detail = "not at the stand, see the [grass] lines";
        }

        private bool GrassThere(string when)
        {
            var pc = LocalPc();
            var chr = pc != null ? pc.GetPlayerCharacter() : null;
            string area = ModWorld.AreaAt(_grassSpot) ?? "not loaded";
            if (!chr) { Info($"[grass] {when}: no character, the place's square {area}"); return false; }
            bool alive = !chr.IsDead() && Player(0)?.IsDead != true;
            var at = pc.GetPlayerTransform().position;
            float along = new Vector2(at.x - _grassStand.x, at.z - _grassStand.z).magnitude, up = at.y - HipsUp - _grassStand.y;
            Info($"[grass] {when}: alive {alive}, at {at:F1}, {along:F1} m from the stand, {up:F1} m up, the place's square {area}");
            return alive && along <= 3f && Mathf.Abs(up) <= 2.5f;
        }

        // Before each step: the character at the place and in Build Mode, or the step is left out.
        private IEnumerator GrassReady(ModPlayer p, Vector3 spot, string step, Outcome result)
        {
            bool there = GrassThere(step);
            if (!there)
            {
                Info($"[grass] {step}: going to the stand again");
                var went = new Outcome();
                var stand = _grassStand;
                yield return GrassGo(() => stand, new Vector2(stand.x, stand.z), spot, step, went);
                there = went.Ok;
            }
            var flying = new Outcome();
            yield return RundFly(p, "grass", flying);
            if (!there) Check($"{step}: the character is at the place", false, RundWhy(p));
            result.Ok = there && flying.Ok;
        }

        // Null when the place will do: level enough for the floor at its three spots, nothing standing there, grass under each.
        private string GrassWhyNot(Vector3 spot, out float top, out string plants)
        {
            var moves = new[] { 0f, 6f, 10f };
            var read = GrassRead();
            var under = moves.Select(dx => read.Values.Sum(l => l.Plants.Count(m =>
                Mathf.Abs(l.Corner.x + m.Packed1.x - spot.x - dx) <= 4f && Mathf.Abs(l.Corner.z + m.Packed1.z - spot.z) <= 4f))).ToArray();
            plants = string.Join(", ", under.Select(n => n.ToString()).ToArray());
            top = 0f;
            if (!(GrassTop(spot, 4f) is float high)) return "no terrain";
            top = high + 0.25f;
            foreach (float dx in moves.Skip(1))
            {
                if (!(GrassTop(spot + Vector3.right * dx, 4f) is float there)) return "no terrain";
                if (there > top - 0.05f) return "rises";
            }
            foreach (var c in Physics.OverlapBox(new Vector3(spot.x + 4f, high + 5.3f, spot.z - 1.5f), new Vector3(10f, 5f, 6.5f),
                         Quaternion.identity, _mask, QueryTriggerInteraction.Ignore))
                if (!Ignored(c) && ModInterop.As<TerrainCollider>(c) == null) return "in the way: " + c.name;
            // The toolkit looks on every layer for what it can't lift.
            foreach (var c in Physics.OverlapBox(new Vector3(spot.x + 4f, high + 5.3f, spot.z - 1.5f), new Vector3(10f, 5f, 6.5f),
                         Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (!Ignored(c) && c.attachedRigidbody != null) return "loose or moving: " + c.name;
            return under.Any(n => n < 6) ? "few plants: " + plants : null;
        }

        // Taken and put down through Map Overlay's own calls, as a step the player can undo.
        private IEnumerator GrassPut(ModPlayer p, ModWorldObject o, Vector3 pos, string what, Outcome result)
        {
            result.Ok = false;
            if (o == null || !o.IsValid) { Check($"{what}: there is something to put down", false); yield break; }
            if (!o.IsHeld)
            {
                Overlay.Grabbing(o);
                if (!o.Hold()) { Check($"{what}: it is picked up", false); yield break; }
            }
            ModRespawnResult? done = null;
            int from = _grassLog.Lines.Count;
            Overlay.Move(o, pos, Quaternion.identity, r => done = r, null, p);
            yield return RunaWait(() => done != null, 10f, what);
            result.Ok = done == ModRespawnResult.Done;
            if (result.Ok) yield break;
            Check($"{what}: it is put down", false, GrassRefused(o, pos, done, from));
            if (!o.IsValid) yield break;
            // A new piece goes; one that stood goes back.
            if (RunaItem(Overlay.IdFor(o)) == null) Overlay.Discard(o);
            else o.CancelHold();
        }

        private string GrassRefused(ModWorldObject o, Vector3 pos, ModRespawnResult? done, int from)
        {
            var pc = LocalPc();
            var blocked = o.IsValid ? o.BlockedBy : null;
            var said = _grassLog.Lines.Skip(from).Where(l => l.Contains("in the way") || l.Contains("not put down at")).Take(3)
                .Select(l => "; " + (l.Length > 300 ? l.Substring(0, 300) : l)).ToArray();
            return $"{done?.ToString() ?? "no answer"}; {ModWorld.AreaAt(pos) ?? "its square isn't loaded"}; "
                + (blocked != null ? $"{blocked.Name} is in the way; " : "")
                + (pc != null && pc.GetPlayerCharacter() ? $"the character {Vector3.Distance(pc.GetPlayerTransform().position, pos):F1} m off" : "no character")
                + string.Join("", said);
        }

        private IEnumerator GrassShots(ModPlayer p, Vector3 top, string when, params string[] only)
        {
            var views = new[]
            {
                (Name: "above", From: top + new Vector3(0f, 8f, -3f), Aim: top),
                (Name: "low", From: top + new Vector3(-3f, 1.1f, -3f), Aim: top + new Vector3(3f, 0f, 3f)),
                (Name: "inside", From: top + new Vector3(0f, 1.7f, 3f), Aim: top + new Vector3(-3f, 0.7f, -3f)),
                (Name: "outside", From: top + new Vector3(-5f, 1.2f, -7f), Aim: top + new Vector3(-4.2f, 0f, 3f)),
            };
            foreach (var view in views)
            {
                if (only.Length > 0 && !only.Contains(view.Name)) continue;
                yield return RundCamera(p, view.From, view.Aim, $"grass, {when}, {view.Name}");
                yield return Shot($"rund-grass-{when}-{view.Name}");
            }
        }

        private IEnumerator RundGrassSection()
        {
            var sky = SaveSky();
            try
            {
                using (var log = new LogCapture(true))
                {
                    _grassLog = log;
                    yield return GrassRun();
                    var bad = log.Lines.Where(l => l.Contains("Grass stays as it is")
                        || l.Contains("Exception") && (l.Contains("VisualDesignCafe") || l.Contains("MapOverlay.Grass"))).ToList();
                    foreach (var line in bad.Take(5)) Info("[grass] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                    Check("grass 9: no exception from Nature Renderer, and the feature is on", bad.Count == 0 && !Grass.Off,
                        $"{bad.Count} lines, off {Grass.Off}");
                }
            }
            finally { RestoreSky(sky); }
        }

        private IEnumerator GrassRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("grass", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            float topY = 0f;
            var spot = Vector3.zero;
            var reached = new Outcome();
            var refused = new List<string>();
            bool found = false;
            foreach (var place in GrassPlaces)
            {
                var here = new Vector3(place.x, 0f, place.y);
                yield return GrassGo(() => GrassStand(place), place, here, $"place ({place.x}, {place.y})", reached);
                if (!reached.Ok)
                {
                    Info($"[grass] place ({place.x}, {place.y}): not reached, {reached.Detail}");
                    refused.Add($"({place.x}, {place.y}) not reached, {reached.Detail}");
                    continue;
                }
                yield return Wait(8f);
                string why = GrassWhyNot(here, out float top1, out string plants);
                Info($"[grass] place ({place.x}, {place.y}): {why ?? "good"}, plants {plants}, top {top1:F2}");
                if (why != null || !(GrassEarth(place.x, place.y) is float y))
                {
                    refused.Add($"({place.x}, {place.y}) {why ?? "no terrain"}");
                    continue;
                }
                spot = new Vector3(place.x, y, place.y);
                topY = top1;
                found = true;
                break;
            }
            Check("grass: a place with grass and room is found", found, found ? $"{spot:F1}" : string.Join("; ", refused.ToArray()));
            if (!found) yield break;
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("grass").Clear);
            yield return Wait(8f);
            var ready = new Outcome();
            yield return GrassReady(p, spot, "grass", ready);
            if (!ready.Ok) yield break;

            // 1: without lists the feature can't work on this edition, and nothing below says anything.
            var first = GrassRound(spot, GrassAround);
            int close = first.Values.Sum(l => l.Plants.Count(m => GrassFlat(l, m, spot) <= GrassNear));
            Check("grass 1: a list with plants within 8 m is read", close > 0, $"{first.Count} lists within {GrassAround} m, {close} plants within 8 m");
            if (close == 0) { _rundDone = true; yield break; }

            var top = new Vector3(spot.x, topY, spot.z);
            yield return GrassReady(p, spot, "grass, the pictures before", ready);
            if (ready.Ok) yield return GrassShots(p, top, "before");
            yield return GrassEmpty();
            yield return GrassReady(p, spot, "grass 2 to 4", ready);
            if (ready.Ok) yield return GrassFloorSteps(p, top, first);
            yield return GrassEmpty();
            yield return GrassReady(p, spot, "grass 5", ready);
            if (ready.Ok) yield return GrassThin(p, top, first);
            yield return GrassEmpty();
            var house = new Outcome();
            yield return GrassReady(p, spot, "grass 6", ready);
            if (ready.Ok) yield return GrassHouse(p, top, first, house);
            // 7 and 8 need floors in the file: the house stays, or a floor stands in for it.
            yield return GrassAway(p, spot, top, first, house.Ok);
            yield return GrassAtRest(spot);
            _rundDone = true;
        }

        private IEnumerator GrassEmpty()
        {
            if (!UseFile(RundEmpty())) Check("grass: the file is emptied", false);
            yield return Wait(1f);
        }

        // 2 to 4: a floor carried, put down, moved, the move undone, deleted.
        private IEnumerator GrassFloorSteps(ModPlayer p, Vector3 top, Dictionary<string, GrassList> first)
        {
            var held = Overlay.TakeShape("floor", top + Vector3.up, Quaternion.identity, new[] { 8f, 2.25f, 8f });
            int writes = Grass.Writes;
            yield return Wait(3f);
            Check("grass 2: a floor carried for 3 s writes nothing", held != null && held.IsValid && Grass.Writes == writes, $"{writes} writes before, {Grass.Writes} after");
            GrassAsFirst("grass 2: while it is carried", first);

            var done = new Outcome();
            yield return GrassPut(p, held, top, "grass 3, the floor", done);
            if (!done.Ok) { Check("grass 4: not tried", false, "the floor wasn't put down"); yield break; }
            yield return Wait(0.5f);
            GrassSay("the floor put down");
            GrassJudge("grass 3: 0.5 s after the floor is put down", first, true);
            var id = RunaRecords().Where(r => r.Key == "floor").Select(r => r.Id).FirstOrDefault();
            yield return GrassShots(p, top, "floor", "above", "low");

            yield return GrassPut(p, RundLive(id), top + Vector3.right * 6f, "grass 4, the floor moved 6 m", done);
            if (done.Ok)
            {
                yield return Wait(0.5f);
                GrassSay("the floor moved");
                GrassJudge("grass 4: moved 6 m", first, true);
                Info($"[grass] the undo answered: {Overlay.Undo(p) ?? "nothing to undo"}");
                yield return RunaWait(() => RunaItem(id) is MapItem r && Vector3.Distance(RundPoint(r.Pos), top) < 0.01f, 10f, "the undone move");
                yield return Wait(0.5f);
                GrassSay("the move undone");
                GrassJudge("grass 4: the move undone", first, true);
            }
            Check("grass 4: the floor is deleted", RundLive(id) is ModWorldObject there && Overlay.Delete(there));
            yield return Wait(0.5f);
            GrassSay("the floor deleted");
            GrassAsFirst("grass 4: the floor gone", first);
        }

        // 5: a thin floor with 3 m under it.
        private IEnumerator GrassThin(ModPlayer p, Vector3 top, Dictionary<string, GrassList> first)
        {
            var high = top + Vector3.up * 3f;
            var done = new Outcome();
            yield return GrassPut(p, Overlay.TakeShape("floor", high + Vector3.up, Quaternion.identity, new[] { 8f, 0.25f, 8f }), high,
                "grass 5, a thin floor", done);
            if (!done.Ok) yield break;
            yield return Wait(1f);
            GrassSay("the thin floor put down");
            GrassAsFirst("grass 5: a thin floor 3 m up", first);
        }

        // 6: the small house, and the whole building moved.
        private IEnumerator GrassHouse(ModPlayer p, Vector3 top, Dictionary<string, GrassList> first, Outcome result)
        {
            yield return GrassPut(p, Overlay.TakeShape("kit.house", top + Vector3.up, Quaternion.identity), top, "grass 6, the small house", result);
            if (!result.Ok) yield break;
            yield return Wait(0.5f);
            GrassSay("the house put down");
            GrassJudge("grass 6: 0.5 s after the small house is put down", first, true);
            yield return Wait(2f);
            yield return GrassShots(p, top, "after");
            var floor = RunaRecords().Where(r => r.Key == "floor").Select(r => r.Id).FirstOrDefault();
            var building = RundLive(floor) is ModWorldObject live ? Overlay.BuildingOf(live) : null;
            string why = "no building";
            var move = building == null ? null : BuildingMove.Begin(building, p, out why);
            if (move != null)
            {
                move.MoveTo(move.From + Vector3.right * 10f, 0f);
                yield return Wait(1f);
                why = move.PutDown(null);
                if (why != null) move.Cancel();
            }
            Check("grass 6: the whole building is moved 10 m", move != null && why == null, why ?? "");
            yield return Wait(0.5f);
            GrassSay("the house moved");
            GrassJudge("grass 6: the house moved 10 m", first, true);
        }

        // 7: far away and back, and the world again.
        private IEnumerator GrassAway(ModPlayer p, Vector3 spot, Vector3 top, Dictionary<string, GrassList> first, bool house)
        {
            if (!house)
            {
                yield return GrassEmpty();
                var ready = new Outcome();
                yield return GrassReady(p, spot, "grass 7, a floor instead of the house", ready);
                var done = new Outcome();
                if (ready.Ok)
                    yield return GrassPut(p, Overlay.TakeShape("floor", top + Vector3.up, Quaternion.identity, new[] { 8f, 2.25f, 8f }), top,
                        "grass 7, a floor instead of the house", done);
                if (done.Ok)
                {
                    yield return Wait(0.5f);
                    GrassSay("the floor instead of the house put down");
                }
            }
            var places = new[] { new Vector3(Far.x, 0f, Far.y), spot + Vector3.left * 900f, spot + Vector3.forward * 900f,
                new Vector3(CouchAt.x, 0f, CouchAt.z), _field };
            var reached = new Outcome();
            bool left = false;
            foreach (var place in places)
            {
                if (new Vector2(place.x - spot.x, place.z - spot.z).magnitude < 850f) continue;
                BuildMode.CameraOf(p)?.Stop();
                yield return Travel(place.x, place.z, () => Ground(place.x, place.z), reached);
                if (reached.Ok) { left = true; break; }
            }
            Check("grass 7: the player goes 900 m away", left, reached.Detail);
            if (left)
            {
                yield return Wait(10f);
                // Travel waits its last second with the character already standing there.
                var back = new Outcome();
                yield return GrassGo(() => _grassStand, new Vector2(_grassStand.x, _grassStand.z), spot, "grass 7, back", back, false);
                if (back.Ok) yield return GrassBack("grass 7: within 1 s of being back", first);
                else Check("grass 7, back: the character is at the place", false, back.Detail);
            }
            var again = new Outcome();
            yield return RundWorldAgain(again);
            Check("grass 7: the world loads again", again.Ok, again.Detail);
            if (!again.Ok) yield break;
            var loaded = new Outcome();
            yield return GrassGo(() => _grassStand, new Vector2(_grassStand.x, _grassStand.z), spot, "grass 7, after the reload", loaded, false);
            if (loaded.Ok) yield return GrassBack("grass 7: after the world is loaded again", first);
            else Check("grass 7, after the reload: the character is at the place", false, loaded.Detail);
        }

        // A second look tells too late from never.
        private IEnumerator GrassBack(string what, Dictionary<string, GrassList> first)
        {
            GrassSay(what);
            if (GrassJudge(what, first, true)) yield break;
            yield return Wait(5f);
            GrassSay(what + ", 5 s later");
            GrassJudge(what + ", 5 s later", first, true, false);
        }

        // 8: what it costs while nothing changes.
        private IEnumerator GrassAtRest(Vector3 spot)
        {
            _grassSpot = spot;
            if (!GrassThere("grass 8"))
            {
                var stand = _grassStand;
                yield return GrassGo(() => stand, new Vector2(stand.x, stand.z), spot, "grass 8", new Outcome());
            }
            var pc = LocalPc();
            bool there = pc != null && pc.GetPlayerCharacter()
                && new Vector2(pc.GetPlayerTransform().position.x - spot.x, pc.GetPlayerTransform().position.z - spot.z).magnitude <= 30f;
            int floors = GrassFloorsNow().Count;
            if (!there || floors == 0) { Check("grass 8: not tried", false, $"at the place {there}, {floors} floors"); yield break; }
            yield return Wait(10f);
            var ms = new List<double>();
            int before = Grass.Writes;
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 600; i++)
            {
                yield return null;
                ms.Add(FrameCost.Last[FrameCost.Grass]);
            }
            float seconds = Time.realtimeSinceStartup - t0;
            ms.Sort();
            double p95 = ms[(int)(ms.Count * 0.95)];
            var looks = ms.Where(v => v > 0.005).ToList();
            Check("grass 8: at rest the 95th percentile is at most 0.02 ms", p95 <= 0.02 && Grass.Writes == before && Grass.Pending == 0,
                $"95th {p95:F4} ms, median {ms[ms.Count / 2]:F4}, most {ms[ms.Count - 1]:F3}; {Grass.Writes - before} writes meanwhile, {Grass.Pending} waiting; "
                + $"{ms.Count / seconds:F0} frames a second, {ms.Count(v => v > 0.02)} of {ms.Count} frames over 0.02 ms, "
                + $"{looks.Count} over 0.005 ms with median {(looks.Count > 0 ? looks[looks.Count / 2] : 0.0):F4}");
            Check("grass 8: the slowest write is at most 2 ms", Grass.Writes > 0 && Grass.SlowestWrite <= 2.0, $"{Grass.SlowestWrite:F3} ms of {Grass.Writes}");
            Check("grass 8: the slowest read is at most 8 ms", Grass.Reads > 0 && Grass.SlowestRead <= 8.0, $"{Grass.SlowestRead:F3} ms of {Grass.Reads}");
        }
    }
}
