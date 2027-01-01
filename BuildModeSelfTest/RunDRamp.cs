// s:ramp, version 0.1.1: a character walks up a ramp and steps into the small house, on flat and on sloping ground; Q and E
// and the wheel in fine tuning; spawn points hidden outside Build Mode.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private sealed class RampHouse
        {
            internal Vector3 Top;      // the floor's top, in its middle
            internal float Yaw, Deep = 2.25f;
            internal Vector3 At(float x, float y, float z) => Top + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(x, y, z);
            internal Vector3 Local(Vector3 world) => Quaternion.Euler(0f, -Yaw, 0f) * (world - Top);
        }

        private IEnumerator RundRampSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("ramp", at);
            if (!at.Ok) yield break;

            var flat = new RampHouse();
            var middle = RundBare(_field + new Vector3(0f, 0f, 14f));
            flat.Top = middle + Vector3.up * 0.25f;
            yield return Guard("ramp 1: flat ground", RampCase("flat", flat), 260f);

            var slope = RampSlope();
            Check("ramp: there is a slope for a house with its door downhill", slope != null);
            if (slope != null) yield return Guard("ramp 2: a slope", RampCase("slope", slope), 260f);

            yield return Guard("ramp 3: fine tuning's keys", RampTuning(), 220f);
            yield return Guard("ramp 4: spawn points", RampSpawns(), 420f);
            yield return Guard("ramp 5: a ramp on open water", RampOnWater(), 120f);
            yield return EndCamera();
            _rundDone = true;
        }

        /// <summary>s:ramp2: more slopes, fine tuning's keys, spawn points, open water, and how one stands still on a long flight.</summary>
        private IEnumerator RundRampRest()
        {
            var at = new Outcome();
            yield return RundOpenGround("ramp", at);
            if (!at.Ok) yield break;
            var flat = new RampHouse();
            flat.Top = RundBare(_field + new Vector3(0f, 0f, 14f)) + Vector3.up * 0.25f;
            yield return Guard("ramp 1: the house moved", RampMoved(flat), 150f);
            var slope = RampSlope();
            if (slope != null) yield return Guard("ramp 2: standing on a slope's flight", RampStands(slope), 660f);
            yield return Guard("ramp 3: fine tuning's keys", RampTuning(), 220f);
            yield return Guard("ramp 4: spawn points after a load", RampSpawns(false), 300f);
            yield return Guard("ramp 5: a ramp on open water", RampOnWater(), 120f);
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator RampHouseWith(RampHouse h, string key, List<string> made)
        {
            var p = Player(0);
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            var beside = RampGround(h.At(-9f, 0f, 9f));
            var there = new Outcome();
            if (Vector3.Distance(beside, LocalPc().GetPlayerTransform().position) > 60f) yield return Travel(beside.x, beside.z, () => beside, there);
            yield return StandUp(LocalPc(), beside, h.At(0f, 0f, 0f));
            Check("ramp: the file is empty", UseFile(RundEmpty()) && RunaRecords().Count == 0);
            var ready = new Outcome();
            yield return RundPlant("ramp, the house", RampRecords(h), ready);
            if (!ready.Ok) yield break;
            var flying = new Outcome();
            yield return RundFly(p, "ramp, the house", flying);
            var slot = RundMap().For(key).FirstOrDefault(s => s.Kind == SlotKind.Garden && s.Why == null);
            if (slot != null) yield return RundPut(p, key, slot, h.At(0f, 0f, 0f), made, "ramp, " + key);
        }

        private IEnumerator RampMoved(RampHouse h)
        {
            var made = new List<string>();
            yield return RampHouseWith(h, "ramp", made);
            if (made.Count > 0) yield return RampMoveHouse(Player(0), made[0]);
            if (made.Count == 0) yield break;
            var p = Player(0);
            var flying = new Outcome();
            yield return RundFly(p, "ramp, the swap", flying);
            var slot = RundMap().For("steps").FirstOrDefault(s => s.Kind == SlotKind.Garden && s.Taken == made[0] && s.Why == null);
            Check("ramp: steps may take the ramp's place", slot != null);
            if (slot == null) yield break;
            BuildMode.TakeShape(p, "steps");
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 10f, "steps in the hand");
            var aimed = new Outcome();
            yield return AimAt(p, slot, h.At(0f, 0f, 0f), aimed);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var flights = RunaRecords().Where(r => r.Key == "steps" || r.Key == "ramp").ToList();
            Check("ramp: the steps took the ramp's place and fit the ground", aimed.Ok && flights.Count == 1 && flights[0].Key == "steps"
                && Mathf.Abs(flights[0].Size[2] - 2f * flights[0].Size[1]) < 0.01f, $"{aimed.Detail}; {string.Join(", ", flights.Select(r => r.Key + " " + Numbers(r.Size)).ToArray())}");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
        }

        // The slope it finds is often on a road: no cars while someone stands there.
        private IEnumerator RampStands(RampHouse h)
        {
            var traffic = UnityEngine.Object.FindObjectOfType<TrafficManager>();
            if (traffic != null) traffic.SetTrafficEnabled(false);
            Info($"[ramp] traffic off: {traffic != null}");
            try { yield return RampStandsNow(h); }
            finally { if (traffic != null) traffic.SetTrafficEnabled(true); }
        }

        private IEnumerator RampStandsNow(RampHouse h)
        {
            var p = Player(0);
            Info($"[ramp] physics step {Time.fixedDeltaTime:F4} s");
            foreach (var key in new[] { "ramp", "steps" })
            {
                var made = new List<string>();
                yield return RampHouseWith(h, key, made);
                if (made.Count == 0) continue;
                float length = RunaItem(made[0]).Size[2];
                yield return EndCamera();
                BuildMode.CameraOf(p)?.Stop();
                yield return RampWays(key, RundLive(made[0]).GameObject, h.At(-2f, 0f, 4f + length), h.At(-2f, 0f, 0f) - h.At(-2f, 0f, 1f), length, 3f);
            }

            BuildMode.CameraOf(p)?.Stop();
            var there = new Outcome();
            if (Vector3.Distance(_field, LocalPc().GetPlayerTransform().position) > 60f) yield return Travel(_field.x, _field.z, () => _field, there);
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            var low = RundBare(_field + new Vector3(0f, 0f, 6f));
            var lines = new StringBuilder();
            RundLine(lines, "ramp-stairs", "stairs", low, 0f, 4f, 4.25f, 8f);
            var stand = new Outcome();
            yield return RundPlant("ramp, stairs", lines, stand);
            if (stand.Ok) yield return RampWays("stairs", RundLive("ramp-stairs").GameObject, low, Vector3.forward, 6.5f, 1f);
        }

        // Ours, then for steps and stairs the two others: 0.1.0's (nothing holds) and a grip that's only there while nothing slides.
        private IEnumerator RampWays(string key, GameObject flight, Vector3 foot, Vector3 up, float run, float past)
        {
            var slabs = flight.GetComponentsInChildren<Collider>().Where(c => c.transform.name == ShapeBuilder.FlightName).ToList();
            Check($"ramp, {key}: one slab to walk on", slabs.Count == 1, $"{slabs.Count}");
            yield return RampClimb(key, "hold", foot, up, run, past);
            if (key == "ramp") yield break;
            var split = new PhysicMaterial("split") { staticFriction = 1f, dynamicFriction = 0.2f, frictionCombine = PhysicMaterialCombine.Average };
            try
            {
                Standing.Off = true;
                if (key == "steps") yield return RampClimb(key, "0.1.0", foot, up, run, past);
                foreach (var c in slabs) c.sharedMaterial = split;
                yield return RampClimb(key, "split", foot, up, run, past);
            }
            finally
            {
                Standing.Off = false;
                foreach (var c in slabs) if (c != null) c.sharedMaterial = null;
            }
        }

        // foot: the middle of the flight's lower edge; up: the way up, level; run: its length; past: how far beyond the top to walk.
        private IEnumerator RampClimb(string key, string way, Vector3 foot, Vector3 up, float run, float past)
        {
            float Along() => Vector3.Dot(Hips() - foot, up);
            bool Awake() => !LocalPc().GetPlayerCharacter().IsDead() && LocalPc().GetPlayerCharacter().GetRagdollController().IsActiveRagdoll();
            var top = foot + up * (run + past);
            string what = $"ramp, {key}, {way}";
            bool ours = way == "hold";
            float least = key == "ramp" ? 2.5f : 2f;

            // Up from the ground in one go.
            yield return StandUp(LocalPc(), RampGround(foot - up * 4f), top);
            float low = Hips().y, on = -1f, off = -1f;
            yield return WalkTowards(top, 12f, () =>
            {
                float at = Along();
                if (on < 0f && at >= 0.25f) on = Time.time;
                if (off < 0f && at >= run - 0.25f) off = Time.time;
                return at >= run + past - 0.4f;
            });
            float speed = off > on && on > 0f ? (run - 0.5f) / (off - on) : 0f;
            string walked = $"{speed:F2} m/s along the ground, ends {Along():F2} of {run:F2} m and {Hips().y - low:F2} m higher";
            if (ours) Check($"{what}: up from the ground at a normal pace (at least {least} m/s)", speed >= least && Along() > run && Awake(), walked);
            else Info($"[ramp] {what}: up {walked}");

            // Let go on the way up.
            yield return StandUp(LocalPc(), RampGround(foot - up * 4f), top);
            yield return WalkTowards(top, 12f, () => Along() >= run * 0.35f, 0f);
            yield return Wait(2f);
            var first = Hips();
            float from = Along();
            var side = Vector3.Cross(Vector3.up, up);
            float aside = Vector3.Dot(first - foot, side);
            yield return Wait(5f);
            float went = Flat2(first, Hips()), to = Along();
            bool inside = from > 0.2f && from < run - 0.1f && to > 0.2f && Mathf.Abs(aside) < 1.9f;   // the ramp is 4 m wide
            string stood = $"{went:F2} m in 5 s, from {from:F2} to {to:F2} of {run:F2} m, {aside:F2} m beside the middle, hips {first.y - foot.y:F2} m over the foot";
            if (ours) Check($"{what}: one stands still halfway", inside && went < 0.2f && Awake(), stood);
            else if (way == "0.1.0") Check($"{what}: without the hold one slides (the measure sees it)", from < 0.2f || went >= 0.5f, stood);
            else Info($"[ramp] {what}: standing {stood}");

            // On from there, then down, letting go halfway.
            yield return WalkTowards(top, 8f, () => Along() >= run + past - 0.4f);
            if (ours) Check($"{what}: on up from standing", Along() > run && Awake(), $"{Along():F2} of {run:F2} m");
            else Info($"[ramp] {what}: on from standing to {Along():F2} of {run:F2} m");
            yield return WalkTowards(foot - up * 3f, 8f, () => Along() <= run * 0.7f, 0f);
            yield return Wait(2f);
            float held = Along();
            yield return Wait(3f);
            Info($"[ramp] {what}: let go on the way down at {run * 0.7f:F2}, after 2 s at {held:F2}, 3 s later at {Along():F2}");
            yield return WalkTowards(foot - up * 3f, 10f);
            Check($"{what}: down on one's feet", Along() < 0f && Awake(), $"{Along():F2}");
        }

        private Vector3 RampGround(Vector3 at) => Ground(at.x, at.z, c => c.transform.root.name.StartsWith("MapOverlay", StringComparison.Ordinal)) ?? at + Vector3.down * 100f;

        /// <summary>A place where the ground falls away from the door by about 2 m, smoothly, and nothing stands.</summary>
        private RampHouse RampSlope()
        {
            RampHouse best = null;
            float least = float.MaxValue, drop = 0f;
            for (int i = -14; i <= 14; i++)
                for (int j = -14; j <= 14; j++)
                    foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                    {
                        var h = new RampHouse { Top = _field + new Vector3(i * 8f, 0f, j * 8f), Yaw = yaw };
                        float Height(float x, float z) => RampGround(h.At(x, 0f, z)).y;
                        float high = float.MinValue, low = float.MaxValue;
                        for (int a = -2; a <= 2; a++)
                            for (int b = -2; b <= 2; b++)
                            {
                                float y = Height(a * 2f, b * 2f);
                                high = Mathf.Max(high, y);
                                low = Mathf.Min(low, y);
                            }
                        if (high - low > 3f) continue;
                        float top = high + 0.25f, d = top - Height(-2f, 8f);
                        if (d < 1.2f || d > 2.4f || Mathf.Abs(d - 1.8f) >= least) continue;
                        bool smooth = true;
                        foreach (float x in new[] { -4f, -2f, 0f })
                        {
                            float last = Height(x, 4.25f);
                            for (float z = 4.75f; smooth && z <= 17f; z += 0.5f)
                            {
                                float y = Height(x, z);
                                smooth = last - y >= -0.1f && last - y <= 0.3f && y > 7f && y < top - 0.2f;
                                last = y;
                            }
                        }
                        if (!smooth || low < 7f) continue;
                        h.Top = new Vector3(h.Top.x, top, h.Top.z);
                        h.Deep = Mathf.Max(2.25f, top - low + 0.5f);
                        (best, least, drop) = (h, Mathf.Abs(d - 1.8f), d);
                    }
            if (best != null) Info($"[ramp] slope: floor top {best.Top:F2} yaw {best.Yaw:F0}, {drop:F2} m over the ground 4 m out, depth {best.Deep:F2}, {Vector3.Distance(best.Top, _field):F0} m from the field");
            return best;
        }

        /// <summary>The nearest bare terrain that falls 10 to 16 degrees evenly.</summary>
        private Vector3? RampSteep()
        {
            Vector3? best = null;
            float Height(Vector3 at) => Physics.Raycast(new Vector3(at.x, 300f, at.z), Vector3.down, out var hit, 600f, LayerMask.GetMask("Terrain"), QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - RampGround(at).y) < 0.15f ? hit.point.y : float.NaN;   // nothing stands on it
            for (int i = -18; i <= 18; i++)
                for (int j = -18; j <= 18; j++)
                {
                    var at = _field + new Vector3(i * 6f, 0f, j * 6f);
                    if (best != null && Flat2(at, _field) >= Flat2(best.Value, _field)) continue;
                    float y = Height(at), e = Height(at + Vector3.right * 2f), w = Height(at + Vector3.left * 2f), n = Height(at + Vector3.forward * 2f), s = Height(at + Vector3.back * 2f);
                    float angle = Mathf.Atan(new Vector2(e - w, n - s).magnitude / 4f) * Mathf.Rad2Deg;
                    if (!(y > 7f && angle >= 10f && angle <= 16f && Mathf.Abs(e + w - 2f * y) < 0.2f && Mathf.Abs(n + s - 2f * y) < 0.2f)) continue;   // false for NaN
                    best = new Vector3(at.x, y, at.z);
                }
            if (best != null) Info($"[ramp] sloping ground at {best.Value:F1}, {Flat2(best.Value, _field):F0} m from the field");
            return best;
        }

        private StringBuilder RampRecords(RampHouse h)
        {
            var lines = new StringBuilder();
            int n = 0;
            foreach (var part in (IEnumerable)ShapesMember("HouseParts"))
            {
                var key = (string)Inside(part, "Key");
                var size = (float[])Inside(part, "Size");
                var at = h.At((float)Inside(part, "X"), (float)Inside(part, "Y"), (float)Inside(part, "Z"));
                RundLine(lines, "ramp-house-" + n++, key, at, h.Yaw + (float)Inside(part, "Yaw"), size[0], key == "floor" ? h.Deep : size[1], size[2]);
            }
            return lines;
        }

        private IEnumerator RampCase(string ground, RampHouse h)
        {
            var p = Player(0);
            // The character waits beside, where the builder's camera can reach the door from.
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            var beside = RampGround(h.At(-9f, 0f, 9f));
            var there = new Outcome();
            if (Vector3.Distance(beside, LocalPc().GetPlayerTransform().position) > 60f) yield return Travel(beside.x, beside.z, () => beside, there);
            yield return StandUp(LocalPc(), beside, h.At(0f, 0f, 0f));
            Check($"ramp, {ground}: the file is empty", UseFile(RundEmpty()) && RunaRecords().Count == 0);
            var ready = new Outcome();
            yield return RundPlant($"ramp, {ground}, the house", RampRecords(h), ready);
            if (!ready.Ok) yield break;
            foreach (var key in new[] { "ramp", "steps" })
            {
                string what = $"ramp, {ground}, {key}";
                var flying = new Outcome();
                yield return RundFly(p, what, flying);
                if (!flying.Ok) yield break;
                var slots = RundMap().For(key).Where(s => s.Kind == SlotKind.Garden && s.Why == null).ToList();
                Check($"{what}: the house has one place for it", slots.Count == 1, $"{slots.Count}");
                if (slots.Count == 0) continue;
                var made = new List<string>();
                yield return RundPut(p, key, slots[0], h.At(0f, 0f, 0f), made, what);
                if (made.Count == 0) continue;
                var record = RunaItem(made[0]);
                float high = record.Size[1], length = record.Size[2];
                float foot = RampGround(h.At(-2f, 0f, 4f + length)).y;
                Info($"[ramp] {what}: size {record.Size[0]:F2} x {high:F3} x {length:F3}, angle {Mathf.Atan2(high, length) * Mathf.Rad2Deg:F1} degrees, "
                    + $"floor top {h.Top.y:F3}, ground at the foot {foot:F3}, step at the foot {h.Top.y - high - foot:F3} m");
                var info = Overlay.BuildingOf(RundLive("ramp-house-0"));
                Check($"{what}: it is of the house", info != null && info.Parts.Contains(made[0]), $"{info?.Parts.Count} parts");
                yield return RampWalk(p, h, what, length, $"ramp-{ground}-{key}");
                if (key == "ramp" && ground == "flat") yield return RampMoveHouse(p, made[0]);
                yield return RundFly(p, what, flying);
                var undone = new Outcome();
                yield return RunaStep(p, true, undone);
                yield return Wait(1f);
                Check($"{what}: undo takes it away", undone.Ok && RunaItem(made[0]) == null, undone.Detail);
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            }
        }

        private IEnumerator RampMoveHouse(ModPlayer p, string ramp)
        {
            // Nobody may stand in a house that is picked up.
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            var floorAt = RundLive("ramp-house-0").GameObject.transform.position;
            var away = RampGround(floorAt + new Vector3(-12f, 0f, 0f));
            yield return StandUp(LocalPc(), away, floorAt);
            var flying = new Outcome();
            yield return RundFly(p, "ramp, the move", flying);
            var floor = RundLive("ramp-house-0");
            var before = RundPoint(RunaItem(ramp).Pos);
            var move = BuildingMove.Begin(Overlay.BuildingOf(floor), p, out string why);
            Check("ramp: the house can be picked up", move != null, why);
            if (move == null) yield break;
            move.MoveTo(move.From + new Vector3(10f, 0f, 0f), 0f);
            yield return Wait(1f);
            string no = move.PutDown(null);
            yield return Wait(3f);
            var record = RunaItem(ramp);
            float went = record == null ? -1f : Vector3.Distance(RundPoint(record.Pos), before);
            Check("ramp: the house moved 10 m takes the ramp along", no == null && Mathf.Abs(went - 10f) < 0.5f, $"{no ?? "put down"}, the ramp went {went:F2} m");
            if (no != null) { move.Cancel(); yield break; }
            var undone = new Outcome();
            yield return RunaStep(p, true, undone);
            yield return Wait(2f);
            record = RunaItem(ramp);
            Check("ramp: undo brings the house and its ramp back", undone.Ok && record != null && Vector3.Distance(RundPoint(record.Pos), before) < 0.01f, undone.Detail);
        }

        /// <summary>From 4 m outside the foot, through the door, on the stick alone: nothing presses jump.</summary>
        private IEnumerator RampWalk(ModPlayer p, RampHouse h, string what, float length, string picture)
        {
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            var start = RampGround(h.At(-2f, 0f, 4f + length + 4f));
            yield return StandUp(LocalPc(), start, h.At(-2f, 0f, 0f));
            var from = h.Local(Hips());
            yield return WalkTowards(h.At(-2f, 0f, 1f), 10f, () => h.Local(Hips()).z <= 4f + length * 0.45f, 0.3f);
            var half = h.Local(Hips());
            var on = new Outcome();
            yield return Begin(p, on);
            if (on.Ok)
            {
                var look = h.At(-2f, -0.3f, 4f + length / 2f);
                yield return WallView(p, look, h.At(-2f - 6f - length, 1.8f, 4f + length + 3f));
                yield return Shot(picture);
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
            }
            var again = h.Local(Hips());
            yield return WalkTowards(h.At(-2f, 0f, 1f), 10f, () => h.Local(Hips()).z <= 2f, 0.5f);
            var end = h.Local(Hips());
            Check($"{what}: the character walks up and through the door without a jump", end.z < 3.3f && end.y > 0.3f && Mathf.Abs(end.x) < 4f && !LocalPc().GetPlayerCharacter().IsDead()
                && LocalPc().GetPlayerCharacter().GetRagdollController().IsActiveRagdoll(),
                $"hips in the house's frame (y over the floor's top) {from:F2}, halfway {half:F2}, {again:F2}, end {end:F2}");
        }

        private IEnumerator RampTune(ModPlayer p, ModWorldObject o, Outcome result)
        {
            result.Ok = false;
            var flying = new Outcome();
            yield return RundFly(p, "ramp, fine tuning", flying);
            if (!flying.Ok) yield break;
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return WallView(p, o.GameObject.transform.position, o.GameObject.transform.position + new Vector3(0f, 3f, -5f));
            FineTune.Ask(p, o, false);
            yield return Until(() => BuildMode.SessionOf(p)?.Fine.Tune != null, 5f, result);
            yield return Frames(5);
        }

        // Frames a second while the last key was held.
        private static float _rampRate;

        private static IEnumerator RampKey(ModPlayer p, float way, float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            int f0 = Time.frameCount;
            do
            {
                // What Q and E are on a keyboard: movement up and down, not a button.
                KitProbe.FlyMove(p, new Vector3(0f, way, 0f), Vector2.zero);
                yield return null;
            }
            while (Time.realtimeSinceStartup - t0 < seconds);
            _rampRate = (Time.frameCount - f0) / Mathf.Max(0.001f, Time.realtimeSinceStartup - t0);
            yield return Frames(5);
        }

        private IEnumerator RampTuning()
        {
            var p = Player(0);
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            var there = new Outcome();
            if (Vector3.Distance(_field, LocalPc().GetPlayerTransform().position) > 40f) yield return Travel(_field.x, _field.z, () => _field, there);
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            try { RampKeys(); }
            catch (Exception e) { Info("[ramp] the game's keys couldn't be read: " + e.Message); }
            Check("ramp, tuning: the file is empty", UseFile(RundEmpty()) && RunaRecords().Count == 0);
            var records = new StringBuilder();
            var wallAt = RundBare(_field + new Vector3(-6f, 0f, 8f)) + Vector3.up * 0.25f;
            RundFloorLine(records, "tune-house-floor", wallAt);
            RundLine(records, "tune-wall", "wall", wallAt + new Vector3(0f, 0f, 2f), 0f, 4f, 4f, 0.25f);
            RundFloorLine(records, "tune-floor", RundBare(_field + new Vector3(0f, 0f, 8f)) + Vector3.up * 0.25f);
            var chairs = RunaItems().Where(i => i.Name.Contains("Chair") && i.Kind != 'P').ToList();
            var chairAt = RundBare(_field + new Vector3(5f, 0f, 6f));
            if (chairs.Count > 0) records.Append(',').Append(RunaLine("tune-chair", chairs[0].Key, chairs[0].Name, chairAt));
            records.Append(',').Append(RunaLine("tune-gong", GongKey, "Gong", RundBare(_field + new Vector3(8f, 0f, 9f))));
            RundLine(records, "tune-deck", "deck", RundBare(_field + new Vector3(-14f, 0f, 8f)) + Vector3.up * 0.5f, 0f, 4f, 0.5f, 8f);
            var ready = new Outcome();
            yield return RundPlant("ramp, tuning", records, ready);
            if (!ready.Ok) yield break;
            foreach (var id in new[] { "tune-chair", "tune-wall", "tune-floor", "tune-gong" })
            {
                var o = RundLive(id);
                var tuning = new Outcome();
                yield return RampTune(p, o, tuning);
                Check($"ramp, {id}: fine tuning starts", tuning.Ok, RundTitle(p));
                if (!tuning.Ok) continue;
                var tune = BuildMode.SessionOf(p).Fine.Tune;
                float y = tune.Position.y;
                yield return RampKey(p, 1f, 0f);
                float tapUp = tune.Position.y - y;
                y = tune.Position.y;
                yield return RampKey(p, 1f, 1f);
                float holdUp = tune.Position.y - y, upRate = _rampRate;
                y = tune.Position.y;
                yield return RampKey(p, -1f, 0f);
                float tapDown = tune.Position.y - y;
                y = tune.Position.y;
                yield return RampKey(p, -1f, 0.6f);
                float holdDown = tune.Position.y - y, downRate = _rampRate;
                // The movement goes by the game's clock: under 30 frames a second only that a hold went on is judged.
                Check($"ramp, {id}: E and Q lift and lower it, tap and hold",
                    Mathf.Abs(tapUp - 0.02f) < 0.002f && holdUp > (upRate >= 30f ? 0.4f : 0.1f)
                        && Mathf.Abs(tapDown + 0.02f) < 0.002f && holdDown < (downRate >= 30f ? -0.15f : -0.03f),
                    $"E tap {tapUp:F3}, held 1 s {holdUp:F3} at {upRate:F0} frames/s; Q tap {tapDown:F3}, held 0.6 s {holdDown:F3} m at {downRate:F0}; '{RundTitle(p)}'");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }

            var stays = new Outcome();
            yield return RampTune(p, RundLive("tune-deck"), stays);
            if (stays.Ok)
            {
                var deck = BuildMode.SessionOf(p).Fine.Tune;
                float was = deck.Position.y;
                yield return RampKey(p, 1f, 0f);
                string said = NotifyText(LocalPc(), "Upper center");
                Check("ramp, a deck: E says that it stays at this height", Mathf.Abs(deck.Position.y - was) < 0.001f && said.Contains("It stays at this height"), $"'{said}'");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }

            var chair = RundLive("tune-chair");
            var turning = new Outcome();
            yield return RampTune(p, chair, turning);
            if (!turning.Ok) yield break;
            var state = BuildMode.SessionOf(p).Fine;
            Info($"[ramp] hints, position: {KitProbe.FlyHints(p)}");
            yield return Shot("ramp-hints-position");
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Frames(5);
            var t = state.Tune;
            float Yawed(Quaternion was) => Mathf.DeltaAngle(was.eulerAngles.y, t.Rotation.eulerAngles.y);
            var q = t.Rotation;
            yield return RampKey(p, -1f, 0f);
            float left = Yawed(q);
            q = t.Rotation;
            yield return RampKey(p, 1f, 0f);
            float right = Yawed(q);
            q = t.Rotation;
            yield return RampKey(p, 1f, 1f);
            float held = Yawed(q);
            Check("ramp, turning: Q and E turn it left and right, tap and hold", Mathf.Abs(left + 1f) < 0.02f && Mathf.Abs(right - 1f) < 0.02f && held > (_rampRate >= 30f ? 20f : 5f),
                $"Q tap {left:F2}, E tap {right:F2}, E held 1 s {held:F1} degrees at {_rampRate:F0} frames/s");
            q = t.Rotation;
            yield return Frames(3);
            KitProbe.FlyWheel(p, 1f, false, false);
            yield return Frames(5);
            float notch = Yawed(q);
            q = t.Rotation;
            yield return Wait(0.4f);
            KitProbe.FlyWheel(p, 1f, true, false);
            yield return Frames(5);
            float fine = Yawed(q);
            Check("ramp, turning: the wheel turns 1 degree, with Shift 0.1", Mathf.Abs(notch - 1f) < 0.02f && Mathf.Abs(fine - 0.1f) < 0.02f, $"{notch:F3} and {fine:F3}");
            Info($"[ramp] hints, rotation: {KitProbe.FlyHints(p)}; title '{RundTitle(p)}'");
            yield return Shot("ramp-hints-rotation");
            KitProbe.ForcePad(true);
            yield return Wait(0.8f);
            Info($"[ramp] hints, rotation, pad: {KitProbe.FlyHints(p)}; title '{RundTitle(p)}'");
            yield return Shot("ramp-hints-rotation-pad");
            KitProbe.ForcePad(null);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            // A tenth of a degree alone, kept.
            yield return RampTune(p, chair, turning);
            if (!turning.Ok) yield break;
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(0.5f);
            KitProbe.FlyWheel(p, 1f, true, false);
            yield return Frames(5);
            string title = RundTitle(p);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(2f);
            _store.Flush();
            var kept = RundRot(RunaItem("tune-chair").Rot).eulerAngles.y;
            Check("ramp, turning: a turn of a tenth of a degree is kept in the file", Mathf.Abs(Mathf.DeltaAngle(0f, kept) - 0.1f) < 0.02f, $"{kept:F3} degrees, the title was '{title}'");

            var loose = new Outcome();
            yield return RundHold(p, "ramp", loose);
            if (!loose.Ok) yield break;
            var spot = RundBare(_field + new Vector3(0f, 0f, -14f));
            yield return RundCamera(p, spot + new Vector3(0f, 4f, -7f), spot, "ramp by hand");
            yield return Wait(1f);
            float high = BuildMode.HeldBy(p).GameObject.transform.position.y;
            for (int i = 0; i < 14; i++) { KitProbe.FlyWheel(p, -1f, false, true); yield return Wait(0.2f); }
            yield return Wait(1f);
            float down = high - BuildMode.HeldBy(p).GameObject.transform.position.y;
            Check("ramp: Ctrl and the wheel lower a loose one by more than a metre", down > 1.3f && down < 1.5f, $"{down:F2} m after 14 notches");
            yield return Tap(p, ModFlyButton.Back);
        }

        // What the game has Q and E on: the fly camera's up and down read these actions.
        private void RampKeys()
        {
            var input = LocalPc().GetPlayerControllerInputManager();
            var rewired = AccessTools.Method(input.GetType(), "GetRewiredPlayer").Invoke(input, null);
            // Fields in the game's Rewired; properties in an interop one.
            object Member(object of, string name) => AccessTools.Field(of.GetType(), name)?.GetValue(of)
                ?? AccessTools.Property(of.GetType(), name)?.GetValue(of, null);
            var controllers = Member(rewired, "controllers");
            var maps = Member(controllers, "maps");
            var method = maps.GetType().GetMethods().First(m => m.Name == "GetFirstButtonMapWithAction" && m.GetParameters().Length == 3
                && m.GetParameters()[0].ParameterType.IsEnum && m.GetParameters()[1].ParameterType == typeof(string));
            var keyboard = Enum.ToObject(method.GetParameters()[0].ParameterType, 0);
            foreach (var action in new[] { "FreeCameraUp", "FreeCameraDown" })
            {
                var map = method.Invoke(maps, new[] { keyboard, action, (object)true });
                string key = map == null ? "nothing" : (string)AccessTools.Property(map.GetType(), "elementIdentifierName").GetValue(map, null);
                Info($"[ramp] the game has {action} on the keyboard key {key}");
            }
        }

        private static bool RampDrawn(ModWorldObject o) => o.GameObject.GetComponentsInChildren<MeshRenderer>(true).All(r => r.enabled);

        private static bool RampSolid(ModWorldObject o) => o.GameObject.GetComponentsInChildren<Collider>(true).All(c => c.enabled);

        private static bool RampGone(ModWorldObject o) => o != null && o.GameObject.GetComponentsInChildren<MeshRenderer>(true).All(r => !r.enabled)
            && o.GameObject.GetComponentsInChildren<Collider>(true).All(c => !c.enabled);

        private static string RampSeen(ModWorldObject o) => o == null ? "not there" : $"drawn {RampDrawn(o)}, solid {RampSolid(o)}";

        private IEnumerator RampSpawns(bool points = true)
        {
            var p = Player(0);
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            var there = new Outcome();
            if (Vector3.Distance(_field, LocalPc().GetPlayerTransform().position) > 40f) yield return Travel(_field.x, _field.z, () => _field, there);
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            Check("ramp, spawn: the file is empty", UseFile(RundEmpty()) && RunaRecords().Count == 0);
            var records = new StringBuilder();
            var floorTop = RundBare(_field + new Vector3(0f, 0f, 10f)) + Vector3.up * 0.25f;
            RundFloorLine(records, "spawn-floor", floorTop);
            RundLine(records, "spawn-on-floor", "spawn", floorTop, 0f, 3f, 2.4f, 3f);
            var steep = RampSteep();
            Check("ramp: there is sloping ground for a spawn point", steep != null);
            var onSlope = steep ?? RampGround(_field + new Vector3(12f, 0f, 0f));
            RundLine(records, "spawn-on-slope", "spawn", onSlope, 0f, 3f, 2.4f, 3f);
            // What 0.1.0 has: a sea platform, a jetty and a one-piece roof.
            var old = new List<string>();
            old.AddRange(KitRecords("SeaParts", BuildMode.SeaKey, Platform, 0f));
            old.AddRange(KitRecords("JettyParts", "kit.jetty", Platform + new Vector3(40f, 0f, 0f), 0f));
            RundLine(records, "old-roof", "roof", floorTop + new Vector3(12f, 4f, 0f), 0f, 4f, 3f, 4f);
            records.Append(',').Append(string.Join(",", old.ToArray()));
            UseFile(WithRecords(RundEmpty(), records));
            yield return Wait(4f);
            var before = RampOldLines();
            var on = new Outcome();
            var both = new[] { ("spawn-on-floor", floorTop), ("spawn-on-slope", onSlope) };
            foreach (var (id, pos) in both.Take(points ? 2 : 0))
            {
                string what = "ramp, " + id;
                BuildMode.CameraOf(p)?.Stop();
                var near = new Outcome();
                if (Vector3.Distance(pos, LocalPc().GetPlayerTransform().position) > 60f) yield return Travel(pos.x, pos.z, () => pos, near);
                yield return StandUp(LocalPc(), RampGround(pos + new Vector3(0f, 0f, -6f)), pos);
                yield return RunaWait(() => RundLive(id) != null, 30f, "the spawn point");
                yield return Wait(1f);
                var pad = RundLive(id);
                Check($"{what}: hidden and not solid outside Build Mode", RampGone(pad), RampSeen(pad));
                yield return Begin(p, on);
                if (!on.Ok) yield break;
                yield return Wait(0.5f);
                Check($"{what}: seen and solid in Build Mode", pad != null && RampDrawn(pad) && RampSolid(pad), RampSeen(pad));
                yield return WallView(p, pos + Vector3.up, pos + new Vector3(4f, 3f, -5f));
                yield return Shot(id + "-build");
                var from = CameraAt(p);
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
                Check($"{what}: hidden again after leaving", RampGone(pad), RampSeen(pad));
                yield return Shot(id + "-hidden");
                // Through where the pole was: find it by the mesh's own box, the middle of the pad's back.
                var past = pos + new Vector3(0f, 0f, 3f);
                yield return StandUp(LocalPc(), RampGround(pos + new Vector3(0f, 0f, -3f)), past);
                yield return WalkTowards(past, 6f, gameClock: true);
                var hips = Hips();
                Check($"{what}: one walks straight through where it stands", hips.z > pos.z + 1.5f && Mathf.Abs(hips.x - pos.x) < 0.8f, $"hips {hips - pos:F2} from it");
                var death = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(death);
                    Check($"{what}: who dies near it comes back on it, hidden", AtPad(death, pos), Came(death, pos, log));
                }
                yield return Wait(2f);
                Check($"{what}: still hidden", RampGone(RundLive(id)), RampSeen(RundLive(id)));
                yield return Begin(p, on);
                if (!on.Ok) yield break;
                pad = RundLive(id);
                yield return WallView(p, pos + Vector3.up * 0.1f, pos + new Vector3(0f, 4f, -3f));
                var picked = new Outcome();
                yield return PickUp(LocalPc(), p, pad, picked);
                Check($"{what}: in Build Mode it can be pointed at and picked up", picked.Ok);
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            if (!points)
            {
                BuildMode.CameraOf(p)?.Stop();
                var near = new Outcome();
                if (Vector3.Distance(onSlope, LocalPc().GetPlayerTransform().position) > 60f) yield return Travel(onSlope.x, onSlope.z, () => onSlope, near);
                yield return StandUp(LocalPc(), RampGround(onSlope + new Vector3(0f, 0f, -4f)), onSlope);
                yield return RunaWait(() => RundLive("spawn-on-slope") != null, 30f, "the spawn point");
                yield return Wait(1f);
                Check("ramp, spawn on a slope: hidden", RampGone(RundLive("spawn-on-slope")), RampSeen(RundLive("spawn-on-slope")));
                var death = Expect(LocalPc());
                using (var log = new LogCapture(true))
                {
                    yield return Die(death);
                    Check("ramp, spawn on a slope: who dies near it comes back on it", AtPad(death, onSlope), Came(death, onSlope, log));
                }
                yield return Shot("spawn-on-slope-back");
            }

            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            _store.Flush();
            var again = new Outcome();
            yield return RundWorldAgain(again);
            Check("ramp: the world loads again", again.Ok, again.Detail);
            if (!again.Ok) yield break;
            p = Player(0);   // the world is new, and so is the player
            var back = new Outcome();
            yield return Travel(_field.x, _field.z, () => _field, back);
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            yield return RunaWait(() => RundLive("spawn-on-floor") != null, 30f, "the spawn point");
            yield return Wait(2f);
            Check("ramp: after a load outside Build Mode it is hidden", RampGone(RundLive("spawn-on-floor")) && !BuildMode.IsBuilding(p),
                RampSeen(RundLive("spawn-on-floor")) + $", somebody builds: {BuildMode.IsBuilding(p)}");
            _store.Flush();
            var after = RampOldLines();
            Check("ramp: the platform's, the jetty's and the one-piece roof's records are as before after a load and a save", before.Count > 0 && before.SequenceEqual(after),
                $"{before.Count} before, {after.Count} after");
            yield return RunaWait(() => RundLive("old-roof") != null, 30f, "the roof");
            Check("ramp: the one-piece roof still stands", RundLive("old-roof") != null);
        }

        private List<string> RampOldLines() => RunaRecords()
            .Where(r => r.Id == "old-roof" || r.Id.StartsWith("st-sea-", StringComparison.Ordinal))
            .Select(r => r.Id + " " + r.Key + " " + r.Name + " " + Numbers(r.Pos) + " " + Numbers(r.Rot) + " " + Numbers(r.Size))
            .OrderBy(l => l, StringComparer.Ordinal).ToList();

        private IEnumerator RampOnWater()
        {
            var p = Player(0);
            var loader = new GameObject("ST buildmode chunk loader");
            try
            {
                var at = new Vector3(Platform.x, 8f, Platform.z);
                loader.transform.position = new Vector3(at.x, 0f, at.z);
                loader.AddComponent<WorldKeepChunkLoadedLock>();
                yield return Wait(8f);
                var flying = new Outcome();
                yield return RundFly(p, "ramp, water", flying);
                var ramp = Overlay.TakeShape("ramp", at + Vector3.up * 3f, Quaternion.identity);
                if (ramp == null) { Check("ramp: a ramp to put on water", false); yield break; }
                string no = Overlay.SeaProblem(ramp, at, Quaternion.identity);
                var answers = new List<ModRespawnResult>();
                Overlay.Move(ramp, at, Quaternion.identity, answers.Add, _ => true, p);
                yield return Wait(2f);
                Check("ramp: a ramp goes down on open water", no == null && answers.Count == 1 && answers[0] == ModRespawnResult.Done, $"{no ?? "no problem"}, {string.Join(", ", answers)}");
            }
            finally { UnityEngine.Object.Destroy(loader); }
        }
    }
}
