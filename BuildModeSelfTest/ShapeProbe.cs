// P0: seven plain boxes on open ground, then what many cost.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string CouchOne = "bfdb6623e4d583a4db78a56058d28f58";
        private const string JellyLamp = "7ea033d27a3b1464f9d03198fb3fadd9";
        private const string GameDoor = "bac373890350aee428b295c3c06ebdd9";
        private const float Lift = 0.25f;

        private sealed class House
        {
            public Vector3 Floor;   // centre of the floor's top
            public readonly List<GameObject> Parts = new List<GameObject>();
            public GameObject Back, Roof;
            public readonly List<GameObject> Front = new List<GameObject>();
        }

        /// <summary>Floor, back, left, right, two front pieces round a 1.5 m gap, flat roof: 8 x 8 m, walls 4 m, open towards +z.</summary>
        private House BuildHouse(Material m, Vector3 floor)
        {
            var h = new House { Floor = floor };
            Func<string, int, Vector3, Vector3, GameObject> add = (name, row, at, size) =>
            {
                var go = Block(name, m, row, floor + at, size);
                h.Parts.Add(go);
                return go;
            };
            add("floor", Brown, new Vector3(0f, -1.125f, 0f), new Vector3(8f, 2.25f, 8f));
            h.Back = add("wall back", Yellow, new Vector3(0f, 2f, -4f), new Vector3(8.25f, 4f, 0.25f));
            add("wall left", Yellow, new Vector3(-4f, 2f, 0f), new Vector3(0.25f, 4f, 8f));
            add("wall right", Yellow, new Vector3(4f, 2f, 0f), new Vector3(0.25f, 4f, 8f));
            h.Front.Add(add("wall front left", Yellow, new Vector3(-2.375f, 2f, 4f), new Vector3(3.25f, 4f, 0.25f)));
            h.Front.Add(add("wall front right", Yellow, new Vector3(2.375f, 2f, 4f), new Vector3(3.25f, 4f, 0.25f)));
            h.Roof = add("roof", Red, new Vector3(0f, 4.125f, 0f), new Vector3(8.4f, 0.25f, 8.4f));
            return h;
        }

        private IEnumerator ShapeProbe()
        {
            var sky = SaveSky();
            int vsync = QualitySettings.vSyncCount, frameRate = Application.targetFrameRate;
            try
            {
                ComputeMask();
                var reached = new Outcome();
                yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
                var ground = Ground(Far.x, Far.y);
                if (!reached.Ok || ground == null) { Info($"[shapes] not answered: open ground not reached ({reached.Detail})"); yield break; }
                var weathers = FindWeathers("shapes");
                SetWeather(weathers.Clear);
                yield return SetHour(90f);
                var material = ProbeMaterial("shapes");

                // The house stands 14 m north of the player, its door away from them.
                var spot = ground.Value + new Vector3(0f, 0f, 14f);
                var under = new List<float>();
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        var g = Ground(spot.x + 4f * x, spot.z + 4f * z);
                        if (g != null) under.Add(g.Value.y);
                    }
                float middle = Ground(spot.x, spot.z)?.y ?? ground.Value.y;
                var house = BuildHouse(material, new Vector3(spot.x, middle + Lift, spot.z));
                Info($"[shapes] house: floor top {house.Floor:F2}, {Lift} above the ground at its middle; ground under it {under.DefaultIfEmpty(middle).Min() - middle:F2} to {under.DefaultIfEmpty(middle).Max() - middle:F2} m from that; layer {LayerMask.LayerToName(BuildingLayer)}");

                yield return Probe("shapes", "look, grass and a trip away", ShapeLook(house, material), 150f);
                yield return Probe("shapes", "step up and walk in", ShapeStep(house), 60f);
                yield return Probe("shapes", "indoors", ShapeIndoors(house), 60f);
                yield return Probe("shapes", "rain", ShapeRain(house, weathers), 90f);
                SetWeather(weathers.Clear);
                yield return Probe("shapes", "light and a Jelly Lamp", ShapeLight(house), 90f);
                DestroyRaw("shapes");
                yield return SetHour(90f);
                yield return Probe("shapes", "a couch and a hand against the walls", ShapeSolid(house), 90f);
                DestroyRaw("shapes");
                yield return Probe("shapes", "the game's door", ShapeDoor(house), 60f);
                DestroyRaw("shapes");

                // What many cost, on the same spot, with the house gone.
                yield return EndCamera();
                DestroyMade("shapes");
                material = ProbeMaterial("stream");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                SetWeather(weathers.Clear);
                Info($"[stream] vsync off for the counts, shadows {QualitySettings.shadows}, sun up");
                // Between the walls' places, not inside one.
                yield return Put(ground.Value + new Vector3(2.5f, 0f, 2.5f), spot);
                yield return Probe("stream", "walls", ManyWalls(material, ground.Value), 150f);
                DestroyMade("stream");
                material = ProbeMaterial("stream");
                yield return Probe("stream", "making one wall", OneWall(material, ground.Value), 30f);
                DestroyMade("stream");
                material = ProbeMaterial("stream");
                yield return Probe("stream", "rain round a roofed box", ManyRain(material, ground.Value, weathers), 90f);
                DestroyMade("stream");
                SetWeather(weathers.Clear);
                yield return Probe("stream", "couches", ManyCouches(ground.Value), 240f);
            }
            finally
            {
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = frameRate;
                Safely("shapes", () => _probeCamera?.Stop());
                _probeCamera = null;
                DestroyRaw("shapes");
                DestroyMade("shapes");
                Safely("shapes", () => RestoreSky(sky));
                Info("[shapes] cleaned up: boxes, spawned things and couches gone, sky and frame settings as before");
            }
        }

        private sealed class Grassy
        {
            public Vector3 Middle;   // on the ground
            public float Covered, Low, High;   // share of its cells with detail; the ground under it, from the middle
            public string Name = "";
        }

        // The game's grass is terrain detail, drawn by Nature Renderer. An 8 x 8 m square of the loaded terrains with the most
        // of it that is level, above the sea and empty. Null when there's none, or the detail maps can't be read.
        private static Grassy FindGrass(out string told, out int unread, out int read)
        {
            var layerOf = typeof(TerrainData).GetMethod("GetDetailLayer", new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(int) });
            var names = new SortedSet<string>();
            var found = new List<Grassy>();
            int terrains = 0;
            unread = 0;
            read = 0;
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain != null ? terrain.terrainData : null;
                if (data == null) continue;
                terrains++;
                var size = data.size;
                var corner = terrain.transform.position;
                int width = data.detailWidth, height = data.detailHeight;
                int across = Mathf.Max(1, Mathf.RoundToInt(8f / size.x * width)), along = Mathf.Max(1, Mathf.RoundToInt(8f / size.z * height));
                var prototypes = data.detailPrototypes;
                for (int layer = 0; layer < prototypes.Length; layer++)
                {
                    var prototype = prototypes[layer];
                    string name = prototype.prototype != null ? prototype.prototype.name
                        : prototype.prototypeTexture != null ? prototype.prototypeTexture.name : "?";
                    names.Add(name);
                    var map = layerOf?.Invoke(data, new object[] { 0, 0, width, height, layer }) as int[,];
                    if (map == null) { unread++; continue; }
                    read++;
                    for (int z = 0; z + along <= height; z += along)
                        for (int x = 0; x + across <= width; x += across)
                        {
                            int covered = 0;
                            for (int i = 0; i < along; i++)
                                for (int j = 0; j < across; j++)
                                    if (map[z + i, x + j] > 0) covered++;
                            float share = covered / (float)(along * across);
                            if (share < 0.5f) continue;
                            var at = corner + new Vector3((x + across * 0.5f) / width * size.x, 0f, (z + along * 0.5f) / height * size.z);
                            at.y = corner.y + terrain.SampleHeight(at);
                            var g = new Grassy { Middle = at, Covered = share, Name = name };
                            for (int dx = -1; dx <= 1; dx++)
                                for (int dz = -1; dz <= 1; dz++)
                                {
                                    float over = corner.y + terrain.SampleHeight(at + new Vector3(4f * dx, 0f, 4f * dz)) - at.y;
                                    g.Low = Mathf.Min(g.Low, over);
                                    g.High = Mathf.Max(g.High, over);
                                }
                            if (at.y > SeaLevel + 0.5f && g.High - g.Low <= 0.3f) found.Add(g);
                        }
                }
            }
            told = $"{terrains} terrain(s), detail: {string.Join(", ", names.ToArray())}; {unread} map(s) not readable, {found.Count} level square(s) half covered or more";
            int mask = (_mask | LayerMask.GetMask("Default", "DynamicObject", "Building")) & ~LayerMask.GetMask("Terrain");
            return found.OrderByDescending(g => g.Name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0).ThenByDescending(g => g.Covered)
                .Take(200).FirstOrDefault(g => !Physics.OverlapBox(g.Middle + Vector3.up * 2f, new Vector3(4.5f, 1.5f, 4.5f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore)
                    .Any(c => !Ignored(c)));
        }

        private const string SteamGrassNote = "the place Steam found, maps not readable here";

        /// <summary>Game Pass gives no detail maps to read. The island is the same: where Steam found 'Grass' at 100 %.</summary>
        private IEnumerator SteamGrass(Action<Grassy> found)
        {
            var at = new Vector3(605.5f, 40f, -996.1f);
            var there = new Outcome();
            yield return Travel(at.x, at.z, () => Ground(at.x, at.z), there);
            if (there.Ok) found(new Grassy { Middle = OnGround(at), Covered = 1f, Name = SteamGrassNote });
        }

        private IEnumerator GrassProbe()
        {
            var sky = SaveSky();
            try
            {
                ComputeMask();
                SetWeather(FindWeathers("grass").Clear);
                yield return SetHour(90f);
                Grassy spot = null;
                var places = new[] { Far, Far + new Vector2(-400f, 0f), Far + new Vector2(0f, 400f), new Vector2(CouchAt.x, CouchAt.z), new Vector2(200f, 0f), new Vector2(-300f, -300f) };
                foreach (var place in places)
                {
                    var there = new Outcome();
                    yield return Travel(place.x, place.y, () => Ground(place.x, place.y), there);
                    if (!there.Ok) { Info($"[grass] {place:F0}: not reached ({there.Detail})"); continue; }
                    var best = FindGrass(out var told, out var unread, out var read);
                    Info($"[grass] from {place:F0}: {told}" + (best != null ? $"; best '{best.Name}' {best.Covered:P0} at {best.Middle:F1}" : ""));
                    if (spot == null && read == 0 && unread > 0)
                    {
                        yield return SteamGrass(g => spot = g);
                        break;
                    }
                    if (best != null && (spot == null || best.Covered > spot.Covered)) spot = best;
                    if (spot != null && spot.Covered >= 0.9f) break;
                }
                if (spot == null) { Info("[grass] not answered: no grass square found"); yield break; }

                var middle = spot.Middle;
                var stand = new Vector2(middle.x, middle.z - 12f);
                var at = new Outcome();
                yield return Travel(stand.x, stand.y, () => Ground(stand.x, stand.y) ?? middle + Vector3.up * 0.5f, at);
                yield return Wait(3f);
                Info($"[grass] the floor goes at {middle:F1}: '{spot.Name}' in {spot.Covered:P0} of its cells, ground {spot.Low:F2} to {spot.High:F2} m from the middle");
                yield return GrassPictures("bare", middle);
                Block("grass floor", ProbeMaterial("grass"), Brown, middle + Vector3.up * (Lift - 1.125f), new Vector3(8f, 2.25f, 8f));
                yield return Wait(2f);
                yield return GrassPictures("floor", middle);
                yield return EndCamera();
            }
            finally
            {
                Safely("grass", () => _probeCamera?.Stop());
                _probeCamera = null;
                DestroyMade("grass");
                Safely("grass", () => RestoreSky(sky));
            }
        }

        private IEnumerator GrassPictures(string what, Vector3 middle)
        {
            yield return Look("grass", middle + new Vector3(0f, 8f, -0.5f), middle, 2f);
            yield return Picture($"grass-{what}-from-above");
            yield return Look("grass", middle + new Vector3(3f, 1.1f, 3f), middle + new Vector3(-2f, Lift, -2f), 1f);
            yield return Picture($"grass-{what}-low");
        }

        private IEnumerator ShapeLook(House h, Material material)
        {
            var front = h.Floor + new Vector3(9f, 5f, 14f);
            yield return Look("shapes", front, h.Floor + Vector3.up * 2f);
            yield return Picture("shapes-house");

            // Straight down onto the floor, roof off.
            h.Roof.SetActive(false);
            yield return Look("shapes", h.Floor + new Vector3(0f, 8f, -0.5f), h.Floor);
            yield return Picture("shapes-floor-from-above");
            yield return Look("shapes", h.Floor + new Vector3(3f, 0.8f, 3f), h.Floor + new Vector3(-2f, 0f, -2f));
            yield return Picture("shapes-floor-low");
            h.Roof.SetActive(true);

            yield return EndCamera();
            var away = new Outcome();
            yield return Travel(Far.x + 400f, Far.y, () => Ground(Far.x + 400f, Far.y), away);
            yield return Wait(5f);
            var back = new Outcome();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), back);
            int alive = h.Parts.Count(p => p != null);
            Info($"[shapes] after 400 m away and back (there {away.Ok}, back {back.Ok}): {alive} of {h.Parts.Count} boxes, material {(material != null ? "alive" : "GONE")}, shader {(material != null && material.shader != null ? material.shader.name : "GONE")}");
            yield return Look("shapes", front, h.Floor + Vector3.up * 2f);
            yield return Picture("shapes-house-after-trip");
            yield return EndCamera();
        }

        private IEnumerator ShapeStep(House h)
        {
            var outside = h.Floor + new Vector3(0f, -Lift, 7f);
            yield return Put(Ground(outside.x, outside.z) ?? outside, h.Floor);
            var from = Hips();
            yield return WalkTowards(h.Floor, 6f);
            var at = Hips();
            bool inside = Mathf.Abs(at.x - h.Floor.x) < 3.9f && Mathf.Abs(at.z - h.Floor.z) < 3.9f;
            Info($"[shapes] step: walked from {from:F2} to {at:F2}; inside the walls {inside}, hips {at.y - h.Floor.y:F2} m above the floor's top");
        }

        private IEnumerator ShapeIndoors(House h)
        {
            var indoor = LocalPc().GetGameplayCamera().GetGameplayCameraIndoorOutdoor();
            yield return Put(h.Floor, h.Floor + Vector3.forward);
            yield return Wait(1.5f);
            var camera = LocalPc().GetGameplayCamera().GetCamera().transform.position;
            Info($"[shapes] indoors, character inside, the game's camera at {camera - h.Floor:F2} from the floor's middle: IsIndoors {indoor.IsIndoors()}");
            yield return Look("shapes", h.Floor + new Vector3(0f, 2f, 0f), h.Floor + new Vector3(0f, 1.5f, -4f), 1.5f);
            Info($"[shapes] indoors, camera in the middle 2 m up: IsIndoors {indoor.IsIndoors()}");
            yield return Look("shapes", h.Floor + new Vector3(0f, 2f, 20f), h.Floor, 1.5f);
            Info($"[shapes] indoors, camera 20 m outside (control): IsIndoors {indoor.IsIndoors()}");
            yield return EndCamera();
        }

        private IEnumerator ShapeRain(House h, Weathers weathers)
        {
            foreach (var pair in new[] { new KeyValuePair<string, int>("light", weathers.Light), new KeyValuePair<string, int>("heavy", weathers.Heavy) })
            {
                if (pair.Value < 0) { Info($"[shapes] rain {pair.Key}: no such weather"); continue; }
                SetWeather(pair.Value);
                yield return Look("shapes", h.Floor + new Vector3(2.5f, 2.5f, -3f), h.Floor + new Vector3(-1f, 0.5f, 3f), 10f);
                LogPrecipitation("shapes", $"{pair.Key} rain");
                yield return Picture($"shapes-rain-{pair.Key}-inside");
                yield return Look("shapes", h.Floor + new Vector3(9f, 5f, 14f), h.Floor + Vector3.up * 2f, 3f);
                yield return Picture($"shapes-rain-{pair.Key}-outside");
            }
            yield return EndCamera();
        }

        private IEnumerator ShapeLight(House h)
        {
            var eye = h.Floor + new Vector3(2.5f, 2.2f, 2.5f);
            var corner = h.Floor + new Vector3(-2.5f, 0.8f, -3f);
            yield return Put(h.Floor + new Vector3(2.5f, 0f, 2.5f), corner);
            foreach (var hour in new[] { new KeyValuePair<string, float>("noon", 90f), new KeyValuePair<string, float>("night", 270f) })
            {
                yield return SetHour(hour.Value);
                yield return Look("shapes", eye, corner, 3f);
                yield return Picture($"shapes-{hour.Key}-no-lamp");
            }
            GameObject lamp = null;
            yield return SpawnRaw("shapes", JellyLamp, h.Floor + new Vector3(-2.5f, 1f, -2.5f), Quaternion.identity, go => lamp = go);
            if (lamp == null) yield break;
            foreach (var hour in new[] { new KeyValuePair<string, float>("night", 270f), new KeyValuePair<string, float>("noon", 90f) })
            {
                yield return SetHour(hour.Value);
                yield return Look("shapes", eye, corner, 3f);
                Info($"[shapes] lamp at {hour.Key}: {lamp.GetComponentsInChildren<Light>().Count(l => l.enabled)} light(s) on, at {lamp.transform.position - h.Floor:F2} from the floor's middle");
                yield return Picture($"shapes-{hour.Key}-lamp");
            }
            yield return EndCamera();
        }

        private IEnumerator ShapeSolid(House h)
        {
            yield return Put(h.Floor + new Vector3(2.5f, 0f, 2.5f), h.Floor);
            GameObject couch = null;
            yield return SpawnRaw("shapes", CouchOne, h.Floor + new Vector3(0f, 1.5f, -1f), Quaternion.identity, go => couch = go);
            if (couch != null)
            {
                yield return Wait(3f);
                var at = couch.transform.position - h.Floor;
                Info($"[shapes] couch dropped inside: rests at {at:F2} from the floor's middle, its lowest point {Box(couch).min.y - h.Floor.y:F2} m above the floor's top");
                var body = couch.GetComponent<DynamicObject>()?.GetRigidbody();
                if (body != null)
                {
                    body.velocity = new Vector3(0f, 2f, -10f);
                    yield return Wait(2f);
                    at = couch.transform.position - h.Floor;
                    Info($"[shapes] couch thrown at the back wall at 10 m/s: at {at:F2}; through it {at.z < -4f}");
                }
            }

            var chr = LocalPc().GetPlayerCharacter();
            var start = h.Floor + new Vector3(-2f, 0f, -3.2f);
            yield return Put(start, start + Vector3.back);
            var hand = chr.GetPlayerBody();
            try
            {
                ForceGrab(hand.GetLeftHand(), h.Back);
                ForceGrab(hand.GetRightHand(), h.Back);
                yield return Wait(1f);
                Info($"[shapes] hands on the back wall: left {hand.GetLeftHand().IsGrabbing()}, right {hand.GetRightHand().IsGrabbing()}, hips {Hips() - h.Floor:F2}");
                yield return WalkTowards(h.Floor + new Vector3(-2f, 0f, 2f), 3f);
                Info($"[shapes] pulling away for 3 s: left {hand.GetLeftHand().IsGrabbing()}, right {hand.GetRightHand().IsGrabbing()}, hips {Hips() - h.Floor:F2}; "
                    + $"hands {hand.GetLeftHand().transform.position.z - (h.Floor.z - 3.875f):F2} and {hand.GetRightHand().transform.position.z - (h.Floor.z - 3.875f):F2} m in front of the wall's face");
            }
            finally
            {
                hand.GetLeftHand().ForceUngrab();
                hand.GetRightHand().ForceUngrab();
            }
            yield return WalkTowards(h.Floor + new Vector3(-2f, 0f, -8f), 4f);
            Info($"[shapes] walking into the back wall for 4 s: hips {Hips() - h.Floor:F2}; through it {Hips().z < h.Floor.z - 4f}");
        }

        private IEnumerator ShapeDoor(House h)
        {
            // Pivot 0.97 m beside the gap's middle, turned 90 degrees to the wall.
            var at = h.Floor + new Vector3(0.97f, -0.13f, 4f);
            yield return Put(h.Floor + new Vector3(0f, 0f, 1.5f), h.Floor + Vector3.forward * 8f);
            GameObject door = null;
            yield return SpawnRaw("shapes", GameDoor, at, Quaternion.Euler(0f, 90f, 0f), go => door = go);
            if (door == null) yield break;
            foreach (var mine in door.GetComponentsInChildren<Collider>())
                foreach (var wall in h.Front)
                    Physics.IgnoreCollision(mine, wall.GetComponent<Collider>());
            yield return Wait(2f);
            var closed = door.transform.rotation;
            var hinge = door.GetComponent<HingeJoint>();
            var box = Box(door);
            Info($"[shapes] door: spawned {door.name}, hinge {hinge != null}, at {door.transform.position - h.Floor:F2}, box {box.min - h.Floor:F2} to {box.max - h.Floor:F2}, moved {Vector3.Distance(door.transform.position, at):F2} m");
            yield return Look("shapes", h.Floor + new Vector3(3f, 3f, 10f), h.Floor + new Vector3(0f, 1.5f, 4f));
            yield return Picture("shapes-door");
            yield return Put(h.Floor + new Vector3(0f, 0f, 2.5f), h.Floor + Vector3.forward * 8f);
            yield return WalkTowards(h.Floor + new Vector3(0f, 0f, 6.5f), 4f);
            float angle = Quaternion.Angle(closed, door.transform.rotation);
            Info($"[shapes] door walked into: turned {angle:F0} degrees, hips {Hips() - h.Floor:F2}, got through {Hips().z > h.Floor.z + 4.3f}");
            var body = door.GetComponent<Rigidbody>();
            if (angle < 5f && body != null)
            {
                body.AddForceAtPosition(Vector3.forward * 8f, door.transform.position - Vector3.right * 1.4f + Vector3.up, ForceMode.VelocityChange);
                yield return Wait(0.3f);
                Info($"[shapes] door pushed by force: turned {Quaternion.Angle(closed, door.transform.rotation):F0} degrees");
            }
        }

        // ------------------------------------------------------------------ what many cost

        private static readonly int[] WallColours = { Yellow, Brown, Red, OffWhite };

        private static Vector3 WallPlace(Vector3 middle, int i)
        {
            // 45 across, 5 m apart, filled from the middle of each row.
            int column = i % 45, row = i / 45;
            return middle + new Vector3((column - 22) * 5f, 2f, (row - 22) * 5f);
        }

        private IEnumerator ManyWalls(Material material, Vector3 middle)
        {
            var size = new Vector3(4f, 4f, 0.25f);
            var data = WallColours.Select(row => MeshData.Box(size, row)).ToArray();
            var meshes = data.Select(d => Keep(d.ToMesh())).ToArray();
            yield return Look("stream", middle + new Vector3(0f, 95f, -185f), middle, 2f);
            yield return Frame("stream", "empty spot");
            var walls = new List<GameObject>();
            foreach (int count in new[] { 400, 1000, 2000 })
            {
                // Rows in the middle of the field first, so every count is in view.
                while (walls.Count < count)
                {
                    int i = walls.Count, n = i / 45, row = 22 + (n % 2 == 0 ? n / 2 : -(n + 1) / 2);
                    var go = Solid("wall", meshes[i % 4], material, WallPlace(middle, row * 45 + i % 45), Quaternion.identity, size);
                    walls.Add(go);
                    if (walls.Count % 100 == 0) yield return null;
                }
                yield return Frame("stream", $"{count} separate walls, 4 colours");
                yield return Picture($"stream-{count}-walls");
            }

            var tiles = new Dictionary<Vector2Int, List<MeshData>>();
            var joined = new List<GameObject>();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < walls.Count; i++)
            {
                var p = walls[i].transform.position;
                var key = new Vector2Int(Mathf.FloorToInt((p.x - middle.x) / 25f), Mathf.FloorToInt((p.z - middle.z) / 25f));
                if (!tiles.TryGetValue(key, out var parts)) tiles[key] = parts = new List<MeshData> { new MeshData() };
                if (parts[parts.Count - 1].Points.Count + data[i % 4].Points.Count > 60000) parts.Add(new MeshData());
                parts[parts.Count - 1].Append(data[i % 4], p - middle, Quaternion.identity);
            }
            foreach (var part in tiles.Values.SelectMany(x => x))
                joined.Add(Solid("joined", Keep(part.ToMesh()), material, middle, Quaternion.identity, null));
            Info($"[stream] joining 2000 walls into {joined.Count} meshes of 25 m tiles: {watch.Elapsed.TotalMilliseconds:F0} ms in one frame");
            foreach (var w in walls) w.GetComponent<MeshRenderer>().enabled = false;
            yield return Frame("stream", $"2000 walls joined into {joined.Count} meshes (colliders separate)");
            yield return Picture("stream-2000-joined");
            foreach (var j in joined) j.GetComponent<MeshRenderer>().enabled = false;
            yield return Frame("stream", "2000 walls, renderers off (colliders alone)");
            yield return EndCamera();
        }

        private IEnumerator OneWall(Material material, Vector3 middle)
        {
            yield return null;
            var size = new Vector3(4f, 4f, 0.25f);
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 400; i++)
            {
                var copy = Keep(new Material(material));
                Solid("wall", Keep(MeshData.Box(size, WallColours[i % 4]).ToMesh()), copy, WallPlace(middle, i + 800), Quaternion.identity, size);
            }
            double each = watch.Elapsed.TotalMilliseconds / 400.0;
            var shared = Stopwatch.StartNew();
            for (int i = 0; i < 400; i++)
                Solid("wall", Keep(MeshData.Box(size, WallColours[i % 4]).ToMesh()), material, WallPlace(middle, i + 800), Quaternion.identity, size);
            Info($"[stream] one wall, average of 400: {each:F3} ms with its own mesh, collider and material; {shared.Elapsed.TotalMilliseconds / 400.0:F3} ms with the material shared");
        }

        private IEnumerator ManyRain(Material material, Vector3 middle, Weathers weathers)
        {
            var size = new Vector3(4f, 4f, 0.25f);
            var mesh = Keep(MeshData.Box(size, Yellow).ToMesh());
            var house = BuildHouse(material, middle + new Vector3(0f, Lift, 14f));
            int made = 0;
            for (int i = 0; made < 2000; i++)
            {
                var p = WallPlace(middle, i);
                if (Mathf.Abs(p.x - house.Floor.x) < 8f && Mathf.Abs(p.z - house.Floor.z) < 8f) continue;
                Solid("wall", mesh, material, p, Quaternion.identity, size);
                if (++made % 100 == 0) yield return null;
            }
            SetWeather(weathers.Heavy);
            yield return Put(house.Floor + new Vector3(2.5f, 0f, -2.5f), house.Floor);
            yield return Look("stream", house.Floor + new Vector3(2.5f, 2.5f, -3f), house.Floor + new Vector3(-1f, 0.5f, 3f), 10f);
            var changed = new Dictionary<ParticleSystem, int>();
            try
            {
                // Those that collide, or can't say (Game Pass); only the ones that tell their number, to put it back.
                foreach (var p in Precipitation())
                    if (!Equals(Collision(p, "enabled"), false) && Collision(p, "maxCollisionShapes") is int before) changed[p] = before;
                LogPrecipitation("stream", "heavy rain among 2000 walls");
                foreach (int shapes in new[] { 512, 2048 })
                {
                    int set = 0;
                    foreach (var p in changed.Keys) if (SetCollisionShapes(p, shapes)) set++;
                    yield return Frame("stream", $"heavy rain, 2000 walls, maxCollisionShapes {shapes} set on {set} effect(s){(set == 0 ? " (NOT changed: not on this build, or no effect)" : "")}");
                    yield return Picture($"stream-rain-{shapes}-inside");
                }
            }
            finally
            {
                foreach (var pair in changed)
                {
                    if (pair.Key != null) SetCollisionShapes(pair.Key, pair.Value);
                }
            }
            yield return EndCamera();
        }

        private IEnumerator ManyCouches(Vector3 middle)
        {
            var couches = new List<ModWorldObject>();
            int waiting = 0, round = 0;
            bool open = true;
            yield return Put(middle, middle + Vector3.forward);
            try
            {
                yield return Look("stream", middle + new Vector3(0f, 35f, -35f), middle + new Vector3(0f, 0f, 30f), 2f);
                yield return Frame("stream", "empty spot, couch view");
                int started = 0, failed = 0;
                foreach (int count in new[] { 50, 100, 200, 300 })
                {
                    var watch = Stopwatch.StartNew();
                    float t0 = Time.realtimeSinceStartup;
                    while ((started < count || waiting > 0) && Time.realtimeSinceStartup - t0 < 60f)
                    {
                        // At most 8 under way, as MapOverlay does it.
                        while (started < count && waiting < 8)
                        {
                            int i = started++;
                            var p = middle + new Vector3((i % 20 - 9.5f) * 3f, 0f, 8f + (i / 20) * 3f);
                            p.y = (Ground(p.x, p.z)?.y ?? middle.y) + 0.6f;
                            waiting++;
                            int mine = round;
                            ModWorldObjects.Spawn(CouchOne, p, Quaternion.identity, (result, o) =>
                            {
                                if (!open || mine != round) { o?.Delete(); return; }
                                if (result != ModRespawnResult.Done || o == null) { waiting--; failed++; return; }
                                couches.Add(o);
                                o.PutDown(p, Quaternion.identity, put =>
                                {
                                    waiting--;
                                    if (put != ModRespawnResult.Done) failed++;
                                });
                            });
                        }
                        yield return null;
                    }
                    Info($"[stream] {count} couches: {watch.Elapsed.TotalSeconds:F1} s for this step from its first Spawn to the last put down; {couches.Count} there, {failed} failed, {waiting} still waiting");
                    yield return Frame("stream", $"{couches.Count} fixed couches");
                    yield return Picture($"stream-{count}-couches");
                }
            }
            finally
            {
                open = false;
                round++;
                int gone = 0;
                foreach (var o in couches) Safely("stream", () => { if (o.IsValid && o.Delete()) gone++; });
                Info($"[stream] couches deleted: {gone} of {couches.Count}");
            }
            yield return EndCamera();
        }
    }
}
