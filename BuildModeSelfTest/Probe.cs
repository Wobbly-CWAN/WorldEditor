// Shared by the game probes (ShapeProbe.cs, and later ones). A probe answers questions about the game: it logs and takes
// pictures, never adds a PASS or FAIL, and takes away everything it made. [SelfTest] Only = probes runs just them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HawkNetworking;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int BuildingLayer = 14;
        private const string WallShader = "WobblyLife/Default/WobblyDiffuseTexture";

        // Rows of the probe's one texture.
        private const int Yellow = 0, Brown = 1, Red = 2, Blue = 3, OffWhite = 4, White = 5, Sand = 6, WetSand = 7, Black = 8;
        private static readonly string[] Palette = { "E8C547", "8A5A32", "B5423A", "3D7EC2", "EDE8DC", "FFFFFF", "E3C98B", "C2A566", "202020" };

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<HawkNetworkBehaviour> _spawnedRaw = new List<HawkNetworkBehaviour>();
        private int _rawRound;

        // ------------------------------------------------------------------ running without failing

        /// <summary>Runs one question. An exception or the time limit ends it with a log line, never a FAIL.</summary>
        private IEnumerator Probe(string tag, string what, IEnumerator e, float limit)
        {
            Info($"[{tag}] --- {what} ---");
            float t0 = Time.realtimeSinceStartup;
            var stack = new Stack<IEnumerator>();
            stack.Push(e);
            try
            {
                while (stack.Count > 0)
                {
                    bool more;
                    try { more = stack.Peek().MoveNext(); }
                    catch (Exception ex) { Info($"[{tag}] {what}: not answered, it threw: {ex}"); yield break; }
                    if (!more) { stack.Pop(); continue; }
                    if (Time.realtimeSinceStartup - t0 > limit) { Info($"[{tag}] {what}: not finished within {limit:F0} s, stopped"); yield break; }
                    var next = stack.Peek().Current;
                    if (next is IEnumerator nested) { stack.Push(nested); continue; }
                    yield return next;
                }
            }
            finally
            {
                while (stack.Count > 0) Safely(tag, () => (stack.Pop() as IDisposable)?.Dispose());
                Info($"[{tag}] {what}: done in {Time.realtimeSinceStartup - t0:F0} s");
            }
        }

        private static void Safely(string tag, Action a)
        {
            try { a(); }
            catch (Exception e) { Info($"[{tag}] cleanup: {e}"); }
        }

        // ------------------------------------------------------------------ paint and meshes

        private T Keep<T>(T o) where T : UnityEngine.Object
        {
            o.hideFlags = HideFlags.HideAndDontSave;
            _made.Add(o);
            return o;
        }

        /// <summary>One material for every colour, from the game's own shader, with fallbacks.</summary>
        private Material ProbeMaterial(string tag)
        {
            Material source = null;
            int candidates = 0;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null || m.shader.name != WallShader || !m.HasProperty("_MainTexture")) continue;
                candidates++;
                if (source == null || m.name == "Props") source = m;
            }
            var texture = Keep(new Texture2D(4, Palette.Length, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point });
            for (int row = 0; row < Palette.Length; row++)
            {
                ColorUtility.TryParseHtmlString("#" + Palette[row], out var c);
                for (int x = 0; x < 4; x++) texture.SetPixel(x, row, c);
            }
            texture.Apply();

            Material material;
            if (source != null)
            {
                material = new Material(source);
                material.SetTexture("_MainTexture", texture);
                Info($"[{tag}] material: shader '{WallShader}' found, copied from '{source.name}' ({candidates} candidates)");
            }
            else
            {
                var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                material = new Material(shader);
                material.mainTexture = texture;
                Info($"[{tag}] material: no loaded material with '{WallShader}'; fallback '{(shader != null ? shader.name : "none")}'");
            }
            return Keep(material);
        }

        private sealed class MeshData
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A box around the origin, its faces cut into cells of at most 1 m.</summary>
            public static MeshData Box(Vector3 size, int row)
            {
                var d = new MeshData();
                var h = size * 0.5f;
                var uv = new Vector2(0.125f, (row + 0.5f) / Palette.Length);
                d.Face(new Vector3(0, 0, -h.z), Vector3.right * size.x, Vector3.up * size.y, Vector3.back, uv);
                d.Face(new Vector3(0, 0, h.z), Vector3.left * size.x, Vector3.up * size.y, Vector3.forward, uv);
                d.Face(new Vector3(-h.x, 0, 0), Vector3.back * size.z, Vector3.up * size.y, Vector3.left, uv);
                d.Face(new Vector3(h.x, 0, 0), Vector3.forward * size.z, Vector3.up * size.y, Vector3.right, uv);
                d.Face(new Vector3(0, h.y, 0), Vector3.right * size.x, Vector3.forward * size.z, Vector3.up, uv);
                d.Face(new Vector3(0, -h.y, 0), Vector3.right * size.x, Vector3.back * size.z, Vector3.down, uv);
                return d;
            }

            // u x v points against the normal, which is Unity's clockwise front.
            private void Face(Vector3 centre, Vector3 u, Vector3 v, Vector3 normal, Vector2 uv)
            {
                int nu = Mathf.Max(1, Mathf.CeilToInt(u.magnitude)), nv = Mathf.Max(1, Mathf.CeilToInt(v.magnitude));
                int first = Points.Count;
                var corner = centre - u * 0.5f - v * 0.5f;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++) { Points.Add(corner + u * ((float)i / nu) + v * ((float)j / nv)); Normals.Add(normal); Uvs.Add(uv); }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a = first + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, e = c + 1;
                        Triangle(a, c, b);
                        Triangle(b, c, e);
                    }
            }

            public void Triangle(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

            public void Append(MeshData other, Vector3 at, Quaternion rotation)
            {
                int first = Points.Count;
                foreach (var p in other.Points) Points.Add(at + rotation * p);
                foreach (var n in other.Normals) Normals.Add(rotation * n);
                Uvs.AddRange(other.Uvs);
                foreach (var t in other.Triangles) Triangles.Add(first + t);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh();
                mesh.vertices = Points.ToArray();
                mesh.normals = Normals.ToArray();
                mesh.uv = Uvs.ToArray();
                mesh.triangles = Triangles.ToArray();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>A root object with a mesh, the probe material and, when a size is given, one box collider. No body.</summary>
        private GameObject Solid(string name, Mesh mesh, Material material, Vector3 at, Quaternion rotation, Vector3? collider)
        {
            var go = new GameObject("ST probe " + name) { layer = BuildingLayer };
            go.transform.SetPositionAndRotation(at, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider.HasValue) go.AddComponent<BoxCollider>().size = collider.Value;
            _made.Add(go);
            return go;
        }

        private GameObject Block(string name, Material material, int row, Vector3 centre, Vector3 size, Quaternion? rotation = null) =>
            Solid(name, Keep(MeshData.Box(size, row).ToMesh()), material, centre, rotation ?? Quaternion.identity, size);

        private void DestroyMade(string tag)
        {
            foreach (var o in _made) Safely(tag, () => { if (o != null) UnityEngine.Object.Destroy(o); });
            _made.Clear();
        }

        // ------------------------------------------------------------------ the game's own things, by id

        /// <summary>Spawns a network prefab by its asset id, loose, as the game would. <see cref="DestroyRaw"/> takes it away.</summary>
        private IEnumerator SpawnRaw(string tag, string id, Vector3 at, Quaternion rotation, Action<GameObject> done)
        {
            var spawn = ModInterop.Method(typeof(NetworkPrefab), "SpawnNetworkPrefab",
                typeof(string), typeof(Action<HawkNetworkBehaviour>), typeof(Vector3?), typeof(Quaternion?));
            if (spawn == null) { Info($"[{tag}] spawn: this game version has no SpawnNetworkPrefab by id"); yield break; }
            HawkNetworkBehaviour made = null;
            bool back = false, late = false;
            int round = _rawRound;
            ModInterop.Call(spawn, null, id, (Action<HawkNetworkBehaviour>)(nb =>
            {
                back = true;
                made = nb;
                if (nb == null) return;
                if (late || round != _rawRound) { if (nb.networkObject != null) nb.networkObject.Destroy(); return; }
                _spawnedRaw.Add(nb);
            }), at, rotation);
            try
            {
                float t0 = Time.realtimeSinceStartup;
                while (!back && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            }
            finally { late = !back; }
            if (made == null) Info($"[{tag}] spawn {id}: nothing came within 20 s");
            else done(made.gameObject);
        }

        private void DestroyRaw(string tag)
        {
            _rawRound++;
            foreach (var nb in _spawnedRaw)
                Safely(tag, () =>
                {
                    if (nb == null) return;
                    var vehicle = nb.GetComponent<PlayerVehicle>();
                    if (vehicle != null) vehicle.DestroyGameObject();
                    else if (nb.networkObject != null) nb.networkObject.Destroy();
                });
            _spawnedRaw.Clear();
        }

        // ------------------------------------------------------------------ the camera

        private ModFlyCamera _probeCamera;

        private static readonly BindingFlags Inner = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>The toolkit's fly camera, put exactly here looking there (the player's character stays where it is).</summary>
        private IEnumerator Look(string tag, Vector3 from, Vector3 at, float settle = 0.6f)
        {
            if (_probeCamera == null || !_probeCamera.Active)
            {
                _probeCamera = ModFlyCamera.Start(this, Player(0), new ModFlyOptions { Range = 5000f });
                yield return Wait(0.5f);
                if (_probeCamera == null || !_probeCamera.Active) { Info($"[{tag}] camera: it didn't start ({_probeCamera?.Error ?? "-"})"); yield break; }
            }
            var motion = typeof(ModFlyCamera).GetField("Motion", Inner).GetValue(_probeCamera);
            var d = at - from;
            var type = motion.GetType();
            type.GetField("Position", Inner).SetValue(motion, from);
            type.GetField("Velocity", Inner).SetValue(motion, Vector3.zero);
            type.GetField("Yaw", Inner).SetValue(motion, Yaw(d));
            type.GetField("Pitch", Inner).SetValue(motion, Mathf.Clamp(Pitch(d), -85f, 85f));
            yield return Wait(settle);
        }

        /// <summary>Back to the game's own camera; the character moves again.</summary>
        private IEnumerator EndCamera()
        {
            _probeCamera?.Stop();
            _probeCamera = null;
            yield return Wait(0.5f);
        }

        private static IEnumerator Picture(string name) => Shot(name);

        // ------------------------------------------------------------------ walking

        private static object _probeWalker;
        private static int _probeForward, _probeSide;
        private static Vector3 _probeWay;

        private static void ProbeAxis(object __instance, int __0, ref float __result)
        {
            if (_probeWalker == null || (__0 != _probeForward && __0 != _probeSide) || IdOf(__instance) != IdOf(_probeWalker)) return;
            var camera = LocalPc().GetGameplayCamera().GetCamera().transform;
            var local = Quaternion.Euler(0f, -camera.eulerAngles.y, 0f) * _probeWay;
            __result = __0 == _probeForward ? local.z : local.x;
        }

        /// <summary>
        /// Pushes the stick towards a point, whatever the camera faces, for at most this long, until within 0.4 m, or until
        /// <paramref name="until"/> says so; then waits <paramref name="settle"/> seconds.
        /// </summary>
        private static IEnumerator WalkTowards(Vector3 target, float seconds, Func<bool> until = null, float settle = 0.5f, bool gameClock = false)
        {
            var mapping = AccessTools.Property(AccessTools.TypeByName("Rewired.ReInput"), "mapping").GetValue(null, null);
            var actionId = AccessTools.Method(mapping.GetType(), "GetActionId", new[] { typeof(string) });
            _probeForward = (int)actionId.Invoke(mapping, new object[] { "Vertical" });
            _probeSide = (int)actionId.Invoke(mapping, new object[] { "Horizontal" });
            var pc = LocalPc();
            var input = pc.GetPlayerControllerInputManager();
            var harmony = new Harmony("cwan.buildmodeselftest.probewalk");
            harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Rewired.Player"), "GetAxis", new[] { typeof(int) }),
                postfix: new HarmonyMethod(typeof(SelfTest), nameof(ProbeAxis)));
            try
            {
                _probeWalker = AccessTools.Method(input.GetType(), "GetRewiredPlayer").Invoke(input, null);
                // gameClock: the seconds are the game's, which the character walks by; five times that in real ones at most.
                float t0 = Time.realtimeSinceStartup, g0 = Time.time;
                while (gameClock ? Time.time - g0 < seconds && Time.realtimeSinceStartup - t0 < seconds * 5f : Time.realtimeSinceStartup - t0 < seconds)
                {
                    var way = target - pc.GetPlayerTransform().position;
                    way.y = 0f;
                    if (way.magnitude < 0.4f || (until != null && until())) break;
                    _probeWay = way.normalized;
                    yield return null;
                }
            }
            finally
            {
                _probeWalker = null;
                harmony.UnpatchSelf();
            }
            if (settle > 0f) yield return Wait(settle);
        }

        private static Vector3 Hips() => LocalPc().GetPlayerTransform().position;

        /// <summary>Stands the character on a spot of ours (no ground search).</summary>
        private IEnumerator Put(Vector3 feet, Vector3 lookAt)
        {
            yield return EndCamera();
            yield return PlaceUp(feet, lookAt);
        }

        // ------------------------------------------------------------------ sky

        private sealed class Sky
        {
            public float Time = -1f, Speed;
            public int Weather = -1;
        }

        private static Sky SaveSky()
        {
            var sky = new Sky();
            if (DayNightCycle.InstanceExists) { sky.Time = ModTime.TimeOfDay; sky.Speed = DayNightCycle.Instance.GetSpeed(); }
            if (UnitySingleton<WeatherSystem>.InstanceExists)
            {
                var ws = UnitySingleton<WeatherSystem>.Instance;
                var now = ws.GetCurrentWeatherData();
                var all = ws.GetAllWeatherData();
                for (int i = 0; now != null && i < all.Length; i++)
                    if (all[i] != null && all[i].data != null && all[i].data.name == now.data.name) sky.Weather = i;
            }
            return sky;
        }

        private static void RestoreSky(Sky sky)
        {
            if (sky.Time >= 0f && DayNightCycle.InstanceExists)
            {
                DayNightCycle.Instance.SetTimeOfDay(sky.Time);
                DayNightCycle.Instance.SetSpeed(sky.Speed);
            }
            if (sky.Weather >= 0) SetWeather(sky.Weather);
        }

        /// <summary>90 is noon, 270 midnight. The clock stands still until the sky is restored.</summary>
        private static IEnumerator SetHour(float time)
        {
            if (!DayNightCycle.InstanceExists) yield break;
            DayNightCycle.Instance.SetSpeed(0f);
            DayNightCycle.Instance.SetTimeOfDay(time);
            yield return Wait(1.5f);
        }

        private static void SetWeather(int index)
        {
            if (index < 0 || !UnitySingleton<WeatherSystem>.InstanceExists) return;
            var set = ModInterop.Method(typeof(WeatherSystem), "ServerSetWeatherByIndex", typeof(int), typeof(bool));
            if (set != null) ModInterop.Call(set, UnitySingleton<WeatherSystem>.Instance, index, true);
        }

        private sealed class Weathers { public int Clear = -1, Light = -1, Heavy = -1; }

        /// <summary>Clear (no rain), light rain (the least, no storm) and heavy (a storm, else the most), with a line for each weather.</summary>
        private static Weathers FindWeathers(string tag)
        {
            var found = new Weathers();
            if (!UnitySingleton<WeatherSystem>.InstanceExists) { Info($"[{tag}] weather: no weather system"); return found; }
            var all = UnitySingleton<WeatherSystem>.Instance.GetAllWeatherData();
            int least = int.MaxValue, most = 0, storm = -1;
            for (int i = 0; i < all.Length; i++)
            {
                var d = all[i]?.data;
                if (d == null) continue;
                int rain = Convert.ToInt32(d.rainState);
                Info($"[{tag}] weather {i}: '{d.name}', rain {d.rainState}, storm {d.bIsStorm}");
                if (rain == 0 && !d.bIsStorm && found.Clear < 0) found.Clear = i;
                if (rain > 0 && !d.bIsStorm && rain < least) { least = rain; found.Light = i; }
                if (rain > most) { most = rain; found.Heavy = i; }
                if (d.bIsStorm && storm < 0) storm = i;
            }
            if (storm >= 0) found.Heavy = storm;
            Info($"[{tag}] weather: clear {found.Clear}, light {found.Light}, heavy {found.Heavy}; default rain type {UnitySingleton<WeatherSystem>.Instance.GetDefaultRainingType()}");
            return found;
        }

        private static string Layers(int mask)
        {
            var names = new List<string>();
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) names.Add(LayerMask.LayerToName(i));
            return string.Join(" ", names.ToArray());
        }

        /// <summary>The rain and snow effects that exist now.</summary>
        private static List<ParticleSystem> Precipitation()
        {
            var found = new List<ParticleSystem>();
            foreach (var p in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            {
                var name = (p.name + " " + p.transform.root.name).ToLowerInvariant();
                if (name.Contains("rain") || name.Contains("snow")) found.Add(p);
            }
            return found;
        }

        // By name: Game Pass strips some of these properties, and net472 and interop disagree on which.
        private static object Collision(ParticleSystem p, string property)
        {
            var found = typeof(ParticleSystem.CollisionModule).GetProperty(property);
            return found?.GetValue(p.collision, null);
        }

        private static bool SetCollisionShapes(ParticleSystem p, int shapes)
        {
            var found = typeof(ParticleSystem.CollisionModule).GetProperty("maxCollisionShapes");
            if (found == null || !found.CanWrite) return false;
            found.SetValue((object)p.collision, shapes, null);
            return true;
        }

        private static void LogPrecipitation(string tag, string when)
        {
            var all = Precipitation();
            Info($"[{tag}] {when}: {all.Count} rain or snow effect(s)");
            foreach (var p in all)
            {
                object enabled = Collision(p, "enabled"), shapes = Collision(p, "maxCollisionShapes");
                if (!p.isPlaying && !Equals(enabled, true)) continue;
                int mask = Collision(p, "collidesWith") is LayerMask m ? m.value : 0;
                Info($"[{tag}] {when}: '{p.name}' playing {p.isPlaying}, {p.particleCount} drops, collision {enabled ?? "?"} (type {Collision(p, "type") ?? "?"}), "
                    + $"Building in mask {(Collision(p, "collidesWith") == null ? "?" : (mask & (1 << BuildingLayer)) != 0 ? "yes" : "NO")}, collidesWithDynamic {Collision(p, "enableDynamicColliders") ?? Collision(p, "collidesWithDynamic") ?? "?"}, "
                    + $"maxCollisionShapes {shapes ?? "?"}, mask: {Layers(mask)}");
            }
        }

        // ------------------------------------------------------------------ frame time

        private static IEnumerator Frame(string tag, string what, float seconds = 5f)
        {
            yield return Wait(1f);
            int frames = 0;
            float total = 0f, longest = 0f;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                frames++;
                total += dt;
                longest = Mathf.Max(longest, dt);
            }
            Info($"[{tag}] frame {what}: average {total / Mathf.Max(1, frames) * 1000f:F2} ms, longest {longest * 1000f:F1} ms, {frames} frames");
        }
    }
}
