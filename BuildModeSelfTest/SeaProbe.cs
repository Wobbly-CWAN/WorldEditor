// P-W: slopes on land, then plain boxes and an island cone on the sea.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const float SeaLevel = 6.5f, DeckTop = 8f, PoolTop = 5.7f;
        private const string BarrelId = "7a470d58bac632146ad99d46a9a2e84a";
        private const string SmallHeliId = "5e01106df3769934ba715415e8810470";
        private const string OldCarId = "4d7ec393f4f50364aa424536c758a8f9";
        private static readonly Vector2 SeaSite = new Vector2(1100f, -700f);

        private static int _respawns;

        private static void RespawnSeen(PlayerCharacterSpawnPoint __result)
        {
            _respawns++;
            // A throw here would break the game's respawn. The class hides Component.transform with a field that can be empty.
            try
            {
                var at = __result != null ? ((Component)__result).transform : null;
                Info($"[sea] respawn: FreemodeGamemode.GetPlayerRespawnPoint ran (postfix), answer {(at != null ? at.name + " at " + at.position.ToString("F1") : "none")}");
            }
            catch (Exception e) { Info($"[sea] respawn: the answer can't be read: {e.GetType().Name}: {e.Message}"); }
        }

        private static float? SeaFloor(float x, float z) =>
            Physics.Raycast(new Vector3(x, 600f, z), Vector3.down, out var hit, 640f, LayerMask.GetMask("Terrain"), QueryTriggerInteraction.Ignore)
                ? hit.point.y : (float?)null;

        // Water over the decks, the pool and where the island goes.
        private static bool OverSea(Vector2 s)
        {
            foreach (var at in new[] { new Vector2(0, 0), new Vector2(-8, -8), new Vector2(8, -8), new Vector2(-8, 8), new Vector2(8, 8), new Vector2(-8, 16), new Vector2(8, 16), new Vector2(50, 0), new Vector2(65, 0) })
            {
                var floor = SeaFloor(s.x + at.x, s.y + at.y);
                if (floor == null || floor.Value >= 5f) return false;
            }
            return true;
        }

        private static IEnumerable<Vector2> SeaCandidates()
        {
            yield return SeaSite;
            for (int i = 0; i < 8; i++) yield return SeaSite + 40f * new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f));
            for (int i = 0; i < 12; i++) yield return SeaSite + 90f * new Vector2(Mathf.Cos(i * Mathf.PI / 6f), Mathf.Sin(i * Mathf.PI / 6f));
        }

        // Four 8 x 8 decks, two pool floors on +z, steps from the pool up to the deck, a marked white pole east, a perch west.
        private void BuildPlatform(Material m, Vector3 s)
        {
            Func<float, float, float, Vector3> at = (x, y, z) => new Vector3(s.x + x, y, s.z + z);
            foreach (float x in new[] { -4f, 4f })
            {
                foreach (float z in new[] { -4f, 4f }) Block("deck", m, Brown, at(x, DeckTop - 0.25f, z), new Vector3(8f, 0.5f, 8f));
                Block("pool floor", m, Blue, at(x, PoolTop - 0.25f, 12f), new Vector3(8f, 0.5f, 8f));
                foreach (float z in new[] { -7.4f, 7.4f }) Block("leg", m, Brown, at(x * 1.85f, DeckTop - 15f, z), new Vector3(0.5f, 29f, 0.5f));
            }
            // 4.6 m along, 2.3 m down, going towards +z.
            var tilt = Quaternion.Euler(Mathf.Atan2(2.3f, 4.6f) * Mathf.Rad2Deg, 0f, 0f);
            Block("steps", m, Brown, at(-5f, DeckTop - 1.15f, 10.3f) - tilt * Vector3.up * 0.15f, new Vector3(4f, 0.3f, Mathf.Sqrt(2.3f * 2.3f + 4.6f * 4.6f)), tilt);
            Block("pole", m, White, at(12f, 6.75f, 0f), new Vector3(0.1f, 3.5f, 0.1f));
            for (int i = 0; i <= 5; i++) Block("mark", m, Black, at(12f, 6.0f + 0.2f * i, 0f), new Vector3(0.12f, 0.03f, 0.12f));
        }

        private IEnumerator SeaProbe()
        {
            var sky = SaveSky();
            var harmony = new Harmony("cwan.buildmodeselftest.respawn");
            WeatherRainingType? rainWas = null;
            try
            {
                ComputeMask();
                var reached = new Outcome();
                yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
                var ground = Ground(Far.x, Far.y);
                var weathers = FindWeathers("sea");
                SetWeather(weathers.Clear);
                yield return SetHour(90f);
                if (reached.Ok && ground != null) yield return Probe("sea", "slopes of 27 and 30 degrees", Slopes(ProbeMaterial("sea"), ground.Value), 60f);
                else Info($"[sea] slopes: not answered: open ground not reached ({reached.Detail})");
                yield return EndCamera();
                DestroyMade("sea");

                var material = ProbeMaterial("sea");
                var site = Vector3.zero;
                var there = new Outcome();
                foreach (var s in SeaCandidates())
                {
                    DestroyMade("sea");
                    material = ProbeMaterial("sea");
                    var candidate = new Vector3(s.x, SeaLevel, s.y);
                    BuildPlatform(material, candidate);
                    yield return Travel(s.x, s.y, () => OverSea(s) ? new Vector3(s.x - 2f, DeckTop + 0.05f, s.y - 2f) : (Vector3?)null, there);
                    if (there.Ok) { site = candidate; break; }
                    Info($"[sea] {s:F0} isn't all sea, trying another place");
                }
                if (!there.Ok) { Info("[sea] not answered: no open water near (1100, -700)"); yield break; }
                Info($"[sea] site {site:F1}, sea floor at {SeaFloor(site.x, site.z):F1}");

                yield return Probe("sea", "the look on the water", SeaLook(site), 90f);
                yield return Probe("sea", "the bob", SeaBob(site), 40f);
                yield return Probe("sea", "0.8 m of water", SeaPool(site), 90f);
                yield return Probe("sea", "a small helicopter on 16 x 16", SeaHeli(material, site), 60f);
                DestroyRaw("sea");
                yield return Probe("sea", "an island mesh", SeaIsland(material, site), 60f);
                DestroyRaw("sea");

                // Snow only falls where the world says so, unless the default is changed for a moment.
                yield return Probe("sea", "rain on it", SeaSky(site, weathers, "rain"), 40f);
                if (UnitySingleton<WeatherSystem>.InstanceExists)
                {
                    var ws = UnitySingleton<WeatherSystem>.Instance;
                    rainWas = ws.GetDefaultRainingType();
                    ws.defaultRainingType = WeatherRainingType.Snow;
                    Info($"[sea] snow: default rain type was {rainWas}, now {ws.GetDefaultRainingType()}");
                    yield return Probe("sea", "snow on it", SeaSky(site, weathers, "snow"), 40f);
                    ws.defaultRainingType = rainWas.Value;
                    rainWas = null;
                }
                SetWeather(weathers.Clear);

                harmony.Patch(AccessTools.Method(typeof(FreemodeGamemode), "GetPlayerRespawnPoint"), postfix: new HarmonyMethod(typeof(SelfTest), nameof(RespawnSeen)));
                yield return Probe("sea", "dying at sea", SeaDeath(site), 100f);

                yield return EndCamera();
                var home = new Outcome();
                yield return WaitCharacter(LocalPc(), home, 60f);
                yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), home);
                Info($"[sea] back on land: {home.Ok}");
            }
            finally
            {
                Safely("sea", harmony.UnpatchSelf);
                if (rainWas != null && UnitySingleton<WeatherSystem>.InstanceExists) Safely("sea", () => UnitySingleton<WeatherSystem>.Instance.defaultRainingType = rainWas.Value);
                Safely("sea", () => _probeCamera?.Stop());
                _probeCamera = null;
                DestroyRaw("sea");
                DestroyMade("sea");
                Safely("sea", () => RestoreSky(sky));
                Info("[sea] cleaned up: boxes, island and spawned things gone, sky as before, patch removed");
            }
        }

        private IEnumerator Slopes(Material material, Vector3 ground)
        {
            foreach (float degrees in new[] { 27f, 30f })
            {
                // Rises 3 m towards +z to a 4 x 4 top.
                const float rise = 3f;
                float along = rise / Mathf.Tan(degrees * Mathf.Deg2Rad), length = rise / Mathf.Sin(degrees * Mathf.Deg2Rad);
                var foot = ground + new Vector3(degrees < 28f ? -6f : 6f, 0f, 8f);
                var tilt = Quaternion.Euler(-degrees, 0f, 0f);
                Block("slope", material, Brown, foot + new Vector3(0f, rise / 2f, along / 2f) - tilt * Vector3.up * 0.15f, new Vector3(4f, 0.3f, length), tilt);
                Block("slope top", material, Yellow, foot + new Vector3(0f, rise - 0.25f, along + 2f), new Vector3(4f, 0.5f, 4f));
                yield return Put(foot + new Vector3(0f, 0f, -1.5f), foot + Vector3.forward * 10f);
                float highest = Hips().y;
                var goal = foot + new Vector3(0f, rise, along + 2f);
                for (int i = 0; i < 16; i++)
                {
                    yield return WalkTowards(goal, 0.25f);
                    highest = Mathf.Max(highest, Hips().y);
                }
                var at = Hips();
                Info($"[sea] slope {degrees} degrees: hips reached {highest - ground.y:F2} m above the ground, ends {at - foot:F2} from the foot; on the top {at.y - ground.y > rise + 0.2f && at.z > foot.z + along - 0.3f}");
                yield return Look("sea", foot + new Vector3(9f, 4f, -2f), foot + new Vector3(0f, 1.5f, along / 2f));
                yield return Picture($"sea-slope-{degrees}");
                yield return EndCamera();
            }
        }

        private IEnumerator SeaLook(Vector3 s)
        {
            foreach (var hour in new[] { new KeyValuePair<string, float>("day", 90f), new KeyValuePair<string, float>("night", 270f) })
            {
                yield return SetHour(hour.Value);
                foreach (float height in new[] { 2.5f, 10f, 40f })
                {
                    yield return Look("sea", new Vector3(s.x + 22f, SeaLevel + height, s.z + 32f), new Vector3(s.x, 7f, s.z + 6f), 2f);
                    yield return Picture($"sea-{hour.Key}-from-{height:F0}m");
                }
                yield return Look("sea", new Vector3(s.x + 3f, 8.5f, s.z + 19f), new Vector3(s.x + 1f, PoolTop, s.z + 12f), 2f);
                yield return Picture($"sea-{hour.Key}-pool-floor");
                yield return Picture($"sea-{hour.Key}-pool-floor-again");
            }
            yield return SetHour(90f);
            yield return EndCamera();
        }

        private IEnumerator SeaBob(Vector3 s)
        {
            yield return Look("sea", new Vector3(s.x + 12f, 6.85f, s.z + 1.4f), new Vector3(s.x + 12f, 6.5f, s.z), 2f);
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 10; i++)
            {
                while (Time.realtimeSinceStartup - t0 < 0.5f * i) yield return null;
                yield return Picture($"sea-bob-{i}");
            }
            Info("[sea] bob: 10 pictures of the pole in 5 s; black marks at y 6.0, 6.2, 6.4, 6.6, 6.8, 7.0 (flat sea 6.5)");
            yield return EndCamera();
        }

        private IEnumerator SeaPool(Vector3 s)
        {
            var chr = LocalPc().GetPlayerCharacter();
            var movement = chr.GetPlayerCharacterMovement();
            var inPool = new Vector3(s.x - 5f, PoolTop, s.z + 14f);
            yield return Put(inPool, new Vector3(s.x - 5f, PoolTop, s.z));

            Func<string> state = () => $"in water {movement.IsInWater()}, dead {chr.IsDead()}, hips y {Hips().y:F2}, head y {chr.GetPlayerBody().GetHead().transform.position.y:F2}";
            for (int i = 0; i < 5; i++)
            {
                yield return Wait(2f);
                Info($"[sea] standing in the pool, {2 * (i + 1)} s: {state()}");
            }
            yield return Look("sea", inPool + new Vector3(4f, 3f, 4f), inPool + Vector3.up * 0.5f, 1f);
            yield return Picture("sea-pool-standing");
            yield return EndCamera();

            chr.GetRagdollController().Knockout();
            for (int i = 0; i < 5; i++)
            {
                yield return Wait(2f);
                Info($"[sea] knocked out in the pool, {2 * (i + 1)} s: knocked {chr.GetRagdollController().IsKnockedout()}, {state()}");
                if (i == 1)
                {
                    yield return Look("sea", inPool + new Vector3(4f, 3f, 4f), inPool, 0.5f);
                    yield return Picture("sea-pool-lying");
                    yield return EndCamera();
                }
            }
            chr.GetRagdollController().Wakeup(true);
            yield return Wait(2f);
            if (chr.IsDead()) { Info("[sea] walking out: the character died in the pool"); yield break; }
            yield return WalkTowards(new Vector3(s.x - 5f, PoolTop, s.z + 13.2f), 3f);
            yield return WalkTowards(new Vector3(s.x - 5f, DeckTop, s.z + 4f), 8f);
            Info($"[sea] walking out up the steps: ends {Hips() - new Vector3(s.x, DeckTop, s.z):F2} from the deck's middle, on the deck {Hips().y > DeckTop + 0.2f && Hips().z < s.z + 8.2f}; {state()}");
        }

        // The game pins a vehicle with no player near it. The handle alone isn't enough: unpinning is refused until the
        // vehicle's near colliders are on. DestroyRaw deletes the vehicle afterwards, so the handle stays on it.
        private void Unpin(string name, GameObject go)
        {
            var vehicle = go.GetComponent<PlayerVehicle>();
            if (vehicle == null) { Info($"[sea] {name}: no PlayerVehicle on it, can't be unpinned"); return; }
            // VehicleSceneCollidersPerformance.WakeUp, by name: 0.9.6.5 has no such component.
            go.SendMessage("WakeUp", SendMessageOptions.DontRequireReceiver);
            // Its own handle: Game Pass wants a game object here.
            vehicle.AddNotAllowedOptimizationHandle(vehicle);
            Info($"[sea] {name}: near colliders woken and the pin handle added");
        }

        private static string Moved(GameObject go, Vector3 from)
        {
            var by = go.transform.position - from;
            return by.magnitude > 0.2f ? $"moved True ({by:F2})" : $"moved False ({by:F2}): STILL HANGING, not an answer";
        }

        // Something spawned and then moved hangs where it was put: woken and made to fall, and what it was is logged.
        private static void Release(string name, GameObject go)
        {
            foreach (var body in go.GetComponentsInChildren<Rigidbody>())
            {
                Info($"[sea] {name}: body '{body.name}' before: kinematic {body.isKinematic}, gravity {body.useGravity}, asleep {body.IsSleeping()}, constraints {body.constraints}");
                body.isKinematic = false;
                body.useGravity = true;
                body.constraints = RigidbodyConstraints.None;
                body.velocity = new Vector3(0f, -0.5f, 0f);
                body.WakeUp();
            }
        }

        private static string BodyState(GameObject go)
        {
            var body = go.GetComponentInChildren<Rigidbody>();
            return body == null ? "no body" : $"kinematic {body.isKinematic}, asleep {body.IsSleeping()}, speed {body.velocity.magnitude:F2}";
        }

        private IEnumerator SeaHeli(Material material, Vector3 s)
        {
            Block("perch", material, Brown, new Vector3(s.x - 16f, DeckTop - 0.25f, s.z), new Vector3(4f, 0.5f, 4f));
            yield return Put(new Vector3(s.x - 16f, DeckTop, s.z), new Vector3(s.x, DeckTop, s.z));
            GameObject heli = null;
            yield return SpawnRaw("sea", SmallHeliId, new Vector3(s.x, DeckTop + 3f, s.z), Quaternion.identity, go => heli = go);
            if (heli == null) yield break;
            yield return Frames(3);
            Unpin("helicopter", heli);
            // Its lowest point 1 m above the deck, whatever its pivot.
            var body = heli.GetComponent<Rigidbody>();
            var to = heli.transform.position + Vector3.up * (DeckTop + 1f - Box(heli).min.y);
            heli.transform.position = to;
            if (body != null) { body.position = to; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            yield return Frames(2);
            var from = heli.transform.position;
            Release("helicopter", heli);
            yield return Wait(10f);
            var box = Box(heli);
            Info($"[sea] helicopter after 10 s: lowest point {box.min.y - DeckTop:F2} m above the deck, centre {box.center.x - s.x:F1}, {box.center.z - s.z:F1} from the middle, size {box.size:F1}, tilted {Vector3.Angle(heli.transform.up, Vector3.up):F0} degrees, {BodyState(heli)}, {Moved(heli, from)}");
            yield return Look("sea", new Vector3(s.x + 16f, 16f, s.z + 16f), new Vector3(s.x, DeckTop, s.z), 1f);
            yield return Picture("sea-helicopter");
            yield return EndCamera();
        }

        // The water plan's island profile for width 44, sand, as a plain cone: (metres from the middle, height over the sea).
        private static readonly Vector2[] IslandProfile =
        {
            new Vector2(22f, -0.8f), new Vector2(21f, -0.8f), new Vector2(19f, -0.4f), new Vector2(17f, 0f), new Vector2(15f, 0.6f), new Vector2(13f, 1.2f),
            new Vector2(11f, 1.2f), new Vector2(9f, 1.2f), new Vector2(7f, 1.2f), new Vector2(5f, 1.2f), new Vector2(3f, 1.2f), new Vector2(1f, 1.2f), new Vector2(0f, 1.2f),
        };

        private static void Facet(MeshData d, Vector3 a, Vector3 b, Vector3 c, Vector3 front, int row)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 0.0001f) return;
            if (Vector3.Dot(normal, front) < 0f) { var t = b; b = c; c = t; normal = -normal; }
            int first = d.Points.Count;
            foreach (var p in new[] { a, b, c })
            {
                d.Points.Add(p);
                d.Normals.Add(normal.normalized);
                d.Uvs.Add(new Vector2(0.125f, (row + 0.5f) / Palette.Length));
            }
            d.Triangle(first, first + 1, first + 2);
        }

        private static MeshData IslandCone()
        {
            var d = new MeshData();
            const int around = 64;
            Func<Vector2, float, Vector3> at = (p, a) => new Vector3(p.x * Mathf.Cos(a), p.y, p.x * Mathf.Sin(a));
            for (int i = 0; i < around; i++)
            {
                float a = i * 2f * Mathf.PI / around, b = (i + 1) * 2f * Mathf.PI / around;
                for (int k = 0; k + 1 < IslandProfile.Length; k++)
                {
                    Vector2 outer = IslandProfile[k], inner = IslandProfile[k + 1];
                    int row = (outer.y + inner.y) / 2f < 0.3f ? WetSand : Sand;
                    Facet(d, at(outer, a), at(outer, b), at(inner, a), Vector3.up, row);
                    Facet(d, at(outer, b), at(inner, b), at(inner, a), Vector3.up, row);
                }
                var lip = IslandProfile[0];
                var deep = new Vector2(lip.x, -28f);
                var outwards = at(new Vector2(1f, 0f), (a + b) / 2f);
                Facet(d, at(lip, a), at(lip, b), at(deep, a), outwards, WetSand);
                Facet(d, at(lip, b), at(deep, b), at(deep, a), outwards, WetSand);
            }
            return d;
        }

        private IEnumerator SeaIsland(Material material, Vector3 s)
        {
            var middle = new Vector3(s.x + 50f, SeaLevel, s.z);
            var watch = Stopwatch.StartNew();
            var mesh = Keep(IslandCone().ToMesh());
            double meshMs = watch.Elapsed.TotalMilliseconds;
            var island = Solid("island", mesh, material, middle, Quaternion.identity, null);
            watch = Stopwatch.StartNew();
            island.AddComponent<MeshCollider>().sharedMesh = mesh;
            Physics.SyncTransforms();
            double colliderMs = watch.Elapsed.TotalMilliseconds;
            island.AddComponent<WobblySurfaceMaterial>().SetWobblySurface(WobblySurface.Sand);
            float top = SeaLevel + 1.2f;
            bool ray = Physics.Raycast(middle + Vector3.up * 30f, Vector3.down, out var hit, 40f, 1 << BuildingLayer, QueryTriggerInteraction.Ignore);
            Info($"[sea] island: {mesh.triangles.Length / 3} triangles, mesh {meshMs:F1} ms, MeshCollider {colliderMs:F1} ms; a ray from above hits {(ray ? "it at " + (hit.point.y - top).ToString("F2") + " m from the flat's height" : "NOTHING")}");

            GameObject barrel = null, car = null;
            yield return SpawnRaw("sea", BarrelId, new Vector3(middle.x - 4f, top + 3f, middle.z), Quaternion.identity, go => barrel = go);
            yield return SpawnRaw("sea", OldCarId, new Vector3(middle.x + 4f, top + 3f, middle.z), Quaternion.identity, go => car = go);
            yield return Frames(3);
            var carFrom = Vector3.zero;
            if (car != null)
            {
                Unpin("car", car);
                carFrom = car.transform.position;
                Release("car", car);
            }
            yield return Wait(5f);
            foreach (var thing in new[] { new KeyValuePair<string, GameObject>("barrel", barrel), new KeyValuePair<string, GameObject>("car", car) })
                if (thing.Value != null)
                {
                    float over = Box(thing.Value).min.y - top;
                    Info($"[sea] {thing.Key} dropped on the island: lowest point {over:F2} m from the flat's height after 5 s; held by the mesh {over > -0.4f && over < 1f}; {BodyState(thing.Value)}{(thing.Value == car ? ", " + Moved(car, carFrom) : "")}");
                }
                else Info($"[sea] {thing.Key}: didn't spawn");
            yield return Look("sea", middle + new Vector3(-22f, 14f, 30f), middle, 1f);
            yield return Picture("sea-island");
            // A standing player's eyes (1.6 m up) on the slope 3 to 5 m inside the water's edge, looking along the shore.
            yield return Look("sea", middle + new Vector3(-14f, 2.5f, -3f), middle + new Vector3(-13f, 0f, 12f), 2f);
            yield return Picture("sea-shoreline-standing");
            yield return EndCamera();
        }

        private IEnumerator SeaSky(Vector3 s, Weathers weathers, string name)
        {
            if (weathers.Heavy < 0) { Info($"[sea] {name}: no storm weather"); yield break; }
            SetWeather(weathers.Clear);
            yield return Wait(1f);
            SetWeather(weathers.Heavy);
            yield return Look("sea", new Vector3(s.x - 6f, 14f, s.z + 30f), new Vector3(s.x + 12f, 7f, s.z), 10f);
            LogPrecipitation("sea", name);
            yield return Picture($"sea-{name}");
            Info($"[sea] {name}: Graphics Overhaul {(PluginLoaded("cwan.graphicsoverhaul") ? "is" : "is NOT")} in this run");
            yield return EndCamera();
        }

        private IEnumerator SeaDeath(Vector3 s)
        {
            var spot = Vector2.zero;
            float? depth = null;
            foreach (var off in new[] { new Vector2(0, -16), new Vector2(0, -24), new Vector2(-24, 0), new Vector2(24, -20), new Vector2(0, 30) })
            {
                var floor = SeaFloor(s.x + off.x, s.z + off.y);
                if (floor != null && floor.Value < 3f) { spot = new Vector2(s.x + off.x, s.z + off.y); depth = floor; break; }
            }
            if (depth == null) { Info("[sea] dying: no water deep enough beside the platform"); yield break; }
            yield return EndCamera();
            var chr = LocalPc().GetPlayerCharacter();
            _respawns = 0;
            chr.GetRagdollController().Wakeup(true);
            chr.SetPlayerPositionAndRotation(new Vector3(spot.x, 4.5f, spot.y), Quaternion.identity, true);
            var dead = new Outcome();
            yield return Until(() => chr == null || chr.IsDead() || _respawns > 0, 30f, dead);
            if (!dead.Ok)
            {
                Info($"[sea] dying: still alive after 30 s under water (floor {depth:F1}), killing the character directly");
                chr.Kill();
            }
            else Info($"[sea] dying: drowned after {dead.Seconds:F1} s");
            var back = new Outcome();
            yield return Until(() => _respawns > 0, 30f, back);
            // The dead character goes first and the new one comes a while later.
            var again = new Outcome();
            yield return WaitCharacter(LocalPc(), again, 60f);
            if (!again.Ok) { Info($"[sea] dying: the respawn patch ran {_respawns} time(s); no new character within 60 s"); yield break; }
            yield return Wait(8f);
            yield return WaitCharacter(LocalPc(), again, 30f);
            if (!again.Ok) { Info("[sea] dying: the new character went again"); yield break; }
            Info($"[sea] dying: the respawn patch ran {_respawns} time(s); respawned at {Hips():F1}, {Vector3.Distance(Hips(), s):F0} m from the platform");
        }
    }
}
