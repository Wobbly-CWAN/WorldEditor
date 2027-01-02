// s:firstload, the first map loaded in a real game (maps.load). A test pack (embedded from -p:FirstLoadPack, not in the
// repo) loads maps/foam_arena.wobblymap in a mode, puts the player on a start and waits. Everything is read from the game,
// not from the pack's word: where the things stand, where the player stands, the walls against a car, the world's file,
// Build Mode, the mode's end, the pack's stop and a quit to the menu. Without WobblyScript in the plugins it is a FAIL.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string FlId = "firstload", FlMode = "firstload:walk";

        private object _flWs;
        private List<string> _flSaid;
        private WorldSetting<string> _flModeSetting;
        private List<MapItem> _flFile;
        private Vector3 _flCentre;
        private Quaternion _flTurn;
        private float _flHalfX, _flHalfZ, _flGround, _flWorst;

        private static string FlResource(string name)
        {
            using (var stream = typeof(SelfTest).Assembly.GetManifestResourceStream("BuildModeSelfTest.firstload." + name))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }

        private string FlState() => ScriptCallOn(ScriptMember(_flWs, "Registry"), "Get", FlId) is object i
            ? $"{ScriptMember(i, "State")} {ScriptMember(i, "Reason")}" : "not found";

        private string FlSaid(string key)
        {
            var mark = "fl " + key + "=";
            var line = _flSaid.LastOrDefault(l => l.Contains(mark));
            return line == null ? null : line.Substring(line.IndexOf(mark, StringComparison.Ordinal) + mark.Length);
        }

        private byte[] FlBytes()
        {
            _store.Flush();
            return File.Exists(_file) ? File.ReadAllBytes(_file) : new byte[0];
        }

        private IEnumerator FlSave()
        {
            bool answered = false;
            ModSaves.SaveNow(this, ok => answered = true);
            yield return WaitFor(() => answered, 60f);
        }

        private void FlSameFile(string when, byte[] was)
        {
            var now = FlBytes();
            Check($"firstload {when}: the world's own file is the same, byte for byte", now.SequenceEqual(was),
                $"{now.Length} bytes, were {was.Length}");
        }

        // Every frame until then; the longest one is kept.
        private IEnumerator FlUntil(Func<bool> done, float seconds, Outcome result)
        {
            float t0 = Time.realtimeSinceStartup;
            _flWorst = 0f;
            yield return null;
            while (!done() && Time.realtimeSinceStartup - t0 < seconds)
            {
                _flWorst = Mathf.Max(_flWorst, Time.unscaledDeltaTime);
                yield return null;
            }
            _flWorst = Mathf.Max(_flWorst, Time.unscaledDeltaTime);
            result.Seconds = Time.realtimeSinceStartup - t0;
            result.Ok = done();
        }

        // What is solid over and round the field, but for the players and the game's own vehicles.
        private List<string> FlSolid() => Physics.OverlapBox(new Vector3(_flCentre.x, _flGround + 5f, _flCentre.z), new Vector3(18f, 7f, 18f),
                Quaternion.identity, _mask, QueryTriggerInteraction.Ignore)
            .Where(c => !Ignored(c) && !c.transform.root.name.StartsWith("Vehicle_", StringComparison.Ordinal))
            .Select(c => c.transform.root.name + "/" + c.name).OrderBy(s => s, StringComparer.Ordinal).ToList();

        private static List<string> FlExtra(List<string> now, List<string> before)
        {
            var left = before.GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
            var extra = new List<string>();
            foreach (var s in now)
                if (left.TryGetValue(s, out int n) && n > 0) left[s] = n - 1;
                else extra.Add(s);
            return extra;
        }

        private List<GameObject> FlObjects()
        {
            var layer = Overlay.Loaded;
            if (layer == null) return new List<GameObject>();
            return _flFile.Select(r => RundLive(layer.Prefix + r.Id)).Where(o => o != null).Select(o => o.GameObject).ToList();
        }

        private void FlPlaces(string what)
        {
            var layer = Overlay.Loaded;
            if (layer == null) { Check($"{what}: a map is loaded", false); return; }
            var off = new List<string>();
            var towers = new List<string>();
            float most = 0f, mostTurn = 0f;
            foreach (var r in _flFile)
            {
                var live = RundLive(layer.Prefix + r.Id);
                bool tower = r.Name != null && r.Name.StartsWith("Tower", StringComparison.Ordinal);
                if (live == null || !live.GameObject.activeInHierarchy) { off.Add($"{r.Label ?? r.Name} not there"); continue; }
                var t = live.GameObject.transform;
                float far = Vector3.Distance(t.position, RundPoint(r.Pos)), turned = Quaternion.Angle(t.rotation, RundRot(r.Rot));
                most = Mathf.Max(most, far);
                mostTurn = Mathf.Max(mostTurn, turned);
                if (tower) towers.Add($"{far:F3} m {turned:F1} deg");
                if (far > 0.05f || turned > 2f) off.Add($"{r.Label ?? r.Name} {far:F3} m, {turned:F1} degrees");
            }
            foreach (var line in off) Info($"[firstload] {what}: {line}");
            Check($"{what}: all 30 things stand where the file says (5 cm, 2 degrees)", _flFile.Count == 30 && off.Count == 0,
                $"{off.Count} of {_flFile.Count} off, most {most:F3} m and {mostTurn:F1} degrees: {string.Join("; ", off.Take(6).ToArray())}");
            Check($"{what}: the four towers at the corners are there", towers.Count == 4, string.Join("; ", towers.ToArray()));
        }

        private bool FlInside(Vector3 at, float margin)
        {
            var local = Quaternion.Inverse(_flTurn) * (at - _flCentre);
            return Mathf.Abs(local.x) < _flHalfX - margin && Mathf.Abs(local.z) < _flHalfZ - margin;
        }

        // The mode started, and the map ready as the pack says within the time; then the game's own checks.
        private IEnumerator FlLoad(string what, Outcome result)
        {
            result.Ok = false;
            _flSaid.Clear();
            var loaded = new Outcome();
            float t0 = Time.realtimeSinceStartup;
            _flModeSetting.Value = FlMode;
            yield return FlUntil(() => FlSaid("ready") != null || FlSaid("refused") != null, 45f, loaded);
            Info($"[firstload] {what}: the longest frame while loading {_flWorst * 1000f:F0} ms");
            bool ready = loaded.Ok && (FlSaid("ready") ?? "").StartsWith("true", StringComparison.Ordinal) && Overlay.Loaded != null;
            Check($"{what}: ready within 20 s", ready && Time.realtimeSinceStartup - t0 <= 20f,
                $"{loaded.Seconds:F1} s, loaded '{FlSaid("loaded")}', starts {FlSaid("starts")}, ready {FlSaid("ready")}, refused {FlSaid("refused")}, pack {FlState()}");
            result.Ok = Overlay.Loaded != null;
        }

        // Ends the map by <paramref name="end"/> and waits until nothing of it is left.
        private IEnumerator FlGone(string what, Action end, List<string> before)
        {
            var objects = FlObjects();
            var prefix = Overlay.Loaded?.Prefix;
            Check($"{what}: before it ends, its things are in the scene", prefix != null && objects.Count == 30, $"{objects.Count} objects");
            var gone = new Outcome();
            end();
            yield return FlUntil(() => Overlay.Loaded == null && objects.All(g => g == null || !g.activeInHierarchy), 10f, gone);
            Info($"[firstload] {what}: the longest frame while unloading {_flWorst * 1000f:F0} ms");
            int left = objects.Count(g => g != null && g.activeInHierarchy);
            Check($"{what}: everything is gone within 10 s", gone.Ok, $"{gone.Seconds:F1} s, {left} standing, loaded {Overlay.Loaded != null}");
            yield return Wait(3f);
            int live = prefix == null ? 0 : _flFile.Count(r => RundLive(prefix + r.Id) != null);
            var extra = FlExtra(FlSolid(), before);
            foreach (var line in extra.Take(20)) Info($"[firstload] {what}, left: {line}");
            Check($"{what}: nothing of it is left in the scene", live == 0 && extra.Count == 0,
                $"{live} things by id, {extra.Count} colliders that weren't there before");
        }

        // M24 leaves the walls to M25.
        private bool _flNoCars;

        // P04: one load and one unload, by the mode's end. The quit and the pack's stop stay M24's.
        private bool _flShort;

        // name: what each wall's checks start with; last: the check that the walls haven't moved. The round's ids, or the
        // section's own words.
        private IEnumerator FlCars(Func<int, string> name = null, string last = "firstload cars")
        {
            var ids = _flFile.Where(r => r.Name != null && r.Name.StartsWith("Tower", StringComparison.Ordinal)).Select(r => r.Id).ToList();
            var normals = new[] { _flTurn * Vector3.right, _flTurn * Vector3.left, _flTurn * Vector3.forward, _flTurn * Vector3.back };
            for (int i = 0; i < normals.Length; i++)
            {
                var n = Flat(normals[i]).normalized;
                float half = i < 2 ? _flHalfX : _flHalfZ;
                string what = name == null ? $"firstload car at wall {i + 1}" : name(i);
                // Along the middle of the field, clear of the pillars. From behind the middle, so there's room to get up to speed.
                var start = new Vector3(_flCentre.x, _flGround, _flCentre.z) - n * 4f;
                var pc = LocalPc();
                // Behind the car: beside it a pillar could be in the way.
                yield return StandUp(pc, start - n * 3.5f, start);
                var got = new List<GameObject>();
                yield return RaceCar(what, start + Vector3.up * 0.6f, Quaternion.LookRotation(n), got);
                if (got[0] == null) { Check($"{what}: not tested, the car never reached the wall", false, "no car"); continue; }
                yield return Wait(1.5f);
                var sat = new Outcome();
                yield return RaceSit(what, got[0], sat);
                if (!sat.Ok)
                {
                    Check($"{what}: not tested, the car never reached the wall", false, "the player isn't at the wheel");
                    RundDestroyQuiet("race");
                    yield return Wait(1.5f);
                    continue;
                }
                var body = got[0].GetComponent<Rigidbody>();
                float Along() => Vector3.Dot(body.position - _flCentre, n);
                // Held at 20 m/s until just short of the wall, then left to itself: a car that keeps being pushed would prove nothing.
                // The towers' inner side is about 1.6 m inside the field's edge and the car's nose 4.25 m ahead of its middle, so
                // against the wall its middle is about 5 m out (seen: 4.9 to 5.0).
                // speed is what the car really did in the last step before that, not what it was told to do.
                float from = Along(), most = from, speed = 0f, until = Time.realtimeSinceStartup + 2f;
                while (body != null && Along() < half - 7.5f && Time.realtimeSinceStartup < until)
                {
                    body.velocity = n * 20f + Vector3.up * Mathf.Min(body.velocity.y, 0f);
                    yield return new WaitForFixedUpdate();
                    if (body == null) break;
                    speed = Vector3.Dot(body.velocity, n);
                    most = Mathf.Max(most, Along());
                }
                if (body == null) { Check($"{what}: the car is still there", false); continue; }
                float released = Along();
                until = Time.realtimeSinceStartup + 3f;
                while (body != null && Time.realtimeSinceStartup < until)
                {
                    yield return new WaitForFixedUpdate();
                    if (body != null) most = Mathf.Max(most, Along());
                }
                if (body == null) { Check($"{what}: the car is still there", false); continue; }
                float now = Along(), end = Vector3.Dot(body.velocity, n);
                bool came = speed >= 15f && released - from >= 7f && most >= half - 6.5f;
                Check(came ? $"{what}: it came at speed and reached the wall" : $"{what}: not tested, the car never reached the wall", came,
                    $"{speed:F1} m/s before the wall, from {from:F1} released {released:F1} m from the middle, furthest {most:F1} of {half:F0} m");
                if (came)
                    Check($"{what}: the wall stops it, the car ends on the near side",
                        most < half && now < half && end < 5f && FlInside(body.position, -0.5f),
                        $"furthest {most:F1}, now {now:F1} of {half:F0} m, {end:F1} m/s on, at {body.position:F1}");
                // Gets the driver out first.
                RundDestroyQuiet("race");
                yield return Wait(1.5f);
            }
            var layer = Overlay.Loaded;
            var moved = new List<string>();
            foreach (var r in _flFile.Where(r => ids.Contains(r.Id)))
            {
                var live = layer == null ? null : RundLive(layer.Prefix + r.Id);
                float far = live == null ? -1f : Vector3.Distance(live.GameObject.transform.position, RundPoint(r.Pos));
                if (far < 0f || far > 0.05f) moved.Add($"{far:F3} m");
            }
            Check($"{last}: the four walls haven't moved", ids.Count == 4 && moved.Count == 0, string.Join("; ", moved.ToArray()));
        }

        private IEnumerator FlPlayer()
        {
            var pc = LocalPc();
            yield return Wait(3f);
            var p = Player(0);
            if (!pc.GetPlayerCharacter()) { Check("firstload: the player stands inside the field on solid ground", false, "no character"); yield break; }
            var hips = Hips();
            yield return Wait(2f);
            var later = Hips();
            var under = Physics.RaycastAll(later, Vector3.down, 2f, _mask, QueryTriggerInteraction.Ignore)
                .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
            var starts = _flFile.Where(r => r.Tags != null && r.Tags.Contains("start")).ToList();
            var near = starts.OrderBy(r => Vector3.Distance(Flat2D(RundPoint(r.Pos)), Flat2D(later))).FirstOrDefault();
            float far = near == null ? -1f : Vector3.Distance(Flat2D(RundPoint(near.Pos)), Flat2D(later));
            Check("firstload: the player stands inside the field on solid ground",
                p.IsDead != true && FlInside(later, 0f) && under.collider != null && Mathf.Abs(later.y - hips.y) < 0.15f,
                $"hips {later:F2}, fell {hips.y - later.y:F2} m in 2 s, ground "
                + (under.collider == null ? "none within 2 m" : $"'{under.collider.name}' {under.distance:F2} m below") + $", field {_flCentre:F1}, dead {p.IsDead}");
            Check("firstload: on a start place, number 1", near != null && far <= 1.5f && MarkerSpec.Number(near) == 1,
                $"{far:F2} m from start {(near == null ? "-" : MarkerSpec.Number(near).ToString())}");
        }

        private IEnumerator FlBuildMode(byte[] bytes)
        {
            var p = Player(0);
            var layer = Overlay.Loaded;
            if (layer == null) { Check("firstload Build Mode: a map is loaded", false); yield break; }
            BuildMode.Start(p);
            yield return Wait(0.8f);
            string told = NotifyText(LocalPc(), "Upper center");
            bool refused = !Flying(p) && !BuildMode.AnyBuilding;
            // The map is loaded by a mode: Build Mode asks about that first. A WobblyScript without the switch leaves the map's line.
            string why = ModGameMode.Allows("building") ? "A game has loaded the map \"Foam Arena\""
                : "Build Mode is closed while " + ModGameMode.Current.Name + " is running.";
            Check("firstload Build Mode: it doesn't start with a map loaded, and says why", refused && !Overlay.CanEdit
                && (told ?? "").StartsWith(why, StringComparison.Ordinal),
                $"flying {Flying(p)}, WhyNot '{Overlay.WhyNot}', shows '{told}'");
            var tower = _flFile.First(r => r.Name.StartsWith("Tower", StringComparison.Ordinal));
            var live = RundLive(layer.Prefix + tower.Id);
            bool painted = live != null && Overlay.SetColour(live, 0, "#00ff00");
            string deleted = Overlay.DeleteMany(new[] { layer.Prefix + tower.Id }, "self-test", p);
            yield return Wait(1f);
            live = RundLive(layer.Prefix + tower.Id);
            Check("firstload Build Mode: a thing of the map can't be painted or deleted", !painted && deleted != null && live != null
                && Vector3.Distance(live.GameObject.transform.position, RundPoint(tower.Pos)) < 0.05f,
                $"painted {painted}, delete says '{deleted}', there {live != null}");
            int listed = Overlay.Changes.Count(c => c.Id != null && c.Id.StartsWith(layer.Prefix, StringComparison.Ordinal));
            Check("firstload Build Mode: none of the map's things is in the list of changes", listed == 0, $"{listed} listed of {Overlay.Changes.Count}");
            Info("[firstload] 'can build beside it' can't be tried: by design (docs/script-calls.md) nobody builds while a map is loaded");
            FlSameFile("after Build Mode's tries", bytes);
        }

        private IEnumerator FlPictures(string prefix)
        {
            var middle = new Vector3(_flCentre.x, _flGround, _flCentre.z);
            yield return Look("firstload", middle + new Vector3(0f, 27f, -27f), middle, 2f);
            yield return Shot("rund-firstload-" + prefix + "above");
            var start = _flFile.First(r => r.Tags != null && r.Tags.Contains("start") && MarkerSpec.Number(r) == 9);
            var eye = RundPoint(start.Pos);
            eye.y = _flGround + 2.2f;
            yield return Look("firstload", eye, middle + new Vector3(0f, 1f, 0f), 2f);
            yield return Shot("rund-firstload-" + prefix + "start");
            yield return EndCamera();
        }

        private IEnumerator RundFirstLoadSection()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "WobblyScript");
            string manifest = FlResource("wobblyscript.json"), main = FlResource("main.lua"), mapText = FlResource("map");
            Check("firstload: WobblyScript is in the plugins and the test pack is in the DLL",
                assembly != null && manifest != null && main != null && mapText != null,
                $"WobblyScript {assembly?.GetName().Version}, pack {manifest != null && main != null && mapText != null}");
            if (assembly == null || mapText == null) yield break;
            _flWs = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
            _flFile = MapFile.Parse(mapText).Items.ToList();
            var field = _flFile.First(r => r.Label == "Field");
            _flCentre = RundPoint(field.Pos);
            _flTurn = RundRot(field.Rot);
            _flHalfX = field.Size[0] / 2f;
            _flHalfZ = field.Size[2] / 2f;

            var at = new Outcome();
            yield return RundOpenGround("firstload", at);
            if (!at.Ok) yield break;

            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            string dir = Path.Combine(BepInEx.Paths.GameRootPath, "CWAN", "scripts", FlId);
            _flSaid = new List<string>();
            var log = (ManualLogSource)ScriptMember(_flWs, "LogSource");
            EventHandler<LogEventArgs> hear = (sender, line) =>
            {
                var text = line.Data?.ToString() ?? "";
                if (text.Contains(FlId)) _flSaid.Add(text);
            };
            WorldSetting<bool> on = null;
            var allowed = new List<ConfigEntry<bool>>();
            _flModeSetting = (WorldSetting<string>)ScriptMember(_flWs, "ModeSetting");
            log.LogEvent += hear;
            var seen = new LogCapture(true);
            try
            {
#if !IL2CPP   // a changed window size ends the Game Pass build later on (il2cpp-gotchas.md)
                Screen.SetResolution(1280, 720, screen.mode);
#endif
                yield return SetHour(LampDay);
                SetWeather(FindWeathers("firstload").Clear);

                Directory.CreateDirectory(Path.Combine(dir, "server"));
                Directory.CreateDirectory(Path.Combine(dir, "maps"));
                File.WriteAllText(Path.Combine(dir, "wobblyscript.json"), manifest);
                File.WriteAllText(Path.Combine(dir, "server", "main.lua"), main);
                File.WriteAllText(Path.Combine(dir, "maps", "foam_arena.wobblymap"), mapText);
                ScriptCallOn(_flWs, "Rescan", false);
                on = (WorldSetting<bool>)((IDictionary)ScriptMember(_flWs, "PackSettings"))[FlId];
                if (on == null) { Check("firstload: WobblyScript finds the pack", false, dir); yield break; }
                on.Value = true;
                foreach (var permission in new[] { "mapoverlay.maps", "mapoverlay.things" })
                {
                    var one = (ConfigEntry<bool>)ScriptCallOn(_flWs, "Approval", FlId, permission);
                    one.Value = true;
                    allowed.Add(one);
                }

                // The ground at the arena before any map is loaded, then back to where the world starts.
                BuildMode.CameraOf(Player(0))?.Stop();
                var there = new Outcome();
                yield return Travel(_flCentre.x, _flCentre.z, () => Ground(_flCentre.x, _flCentre.z), there);
                if (!there.Ok) { Check("firstload: the arena's place is reached", false, there.Detail); yield break; }
                yield return Wait(6f);
                var ground = Ground(_flCentre.x, _flCentre.z);
                _flGround = ground?.y ?? 39.5f;
                var before = FlSolid();
                Info($"[firstload] before: ground {_flGround:F2}, {before.Count} colliders over the field: {string.Join(", ", before.Distinct().Take(12).ToArray())}");
                yield return FlPictures("before-");

                // Packs start as a world loads.
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check("firstload: the world loads again", false, again.Detail); yield break; }
                yield return Wait(5f);
                Check("firstload: the pack runs", FlState().StartsWith("Running", StringComparison.Ordinal), FlState());
                BuildMode.CameraOf(Player(0))?.Stop();
                yield return FlSave();
                var bytes = FlBytes();
                Info($"[firstload] the world's file: {bytes.Length} bytes at {_file}");

                // First load.
                var got = new Outcome();
                yield return FlLoad("firstload load 1", got);
                if (!got.Ok) yield break;
                FlPlaces("firstload load 1");
                yield return FlPlayer();
                yield return FlSave();
                FlSameFile("with the map loaded", bytes);
                yield return FlPictures("");
                yield return FlBuildMode(bytes);
                if (!_flNoCars) yield return FlCars();
                yield return Guard("firstload: the mode ends", FlGone("firstload, the mode ends", () => _flModeSetting.Value = "none", before), 60f);
                yield return FlSave();
                FlSameFile("after the mode ended", bytes);
                yield return FlPictures("after-");
                if (_flShort) { _rundDone = true; yield break; }

                // A second time.
                yield return FlLoad("firstload load 2", got);
                if (!got.Ok) yield break;
                FlPlaces("firstload load 2");
                yield return Guard("firstload: the mode ends again", FlGone("firstload, the second unload", () => _flModeSetting.Value = "none", before), 60f);
                FlSameFile("after the second time", bytes);

                // Quit to the menu with the map loaded.
                yield return FlLoad("firstload load 3", got);
                if (!got.Ok) yield break;
                yield return Wait(3f);
                var objects = FlObjects();
                var prefix = Overlay.Loaded.Prefix;
                var back = new Outcome();
                yield return RundWorldAgain(back);
                if (!back.Ok) { Check("firstload quit: the world loads again", false, back.Detail); yield break; }
                BuildMode.CameraOf(Player(0))?.Stop();
                var second = new Outcome();
                yield return Travel(_flCentre.x, _flCentre.z, () => Ground(_flCentre.x, _flCentre.z), second);
                if (!second.Ok) { Check("firstload quit: the arena's place is reached", false, second.Detail); yield break; }
                yield return Wait(8f);
                var extra = FlExtra(FlSolid(), before);
                foreach (var line in extra.Take(20)) Info($"[firstload] after the quit, left: {line}");
                Check("firstload quit: after quitting to the menu with the map loaded, nothing of it is there",
                    Overlay.Loaded == null && objects.All(g => g == null) && _flFile.All(r => RundLive(prefix + r.Id) == null) && extra.Count == 0,
                    $"loaded {Overlay.Loaded != null}, {objects.Count(g => g != null)} old objects alive, {extra.Count} colliders that weren't there before, mode '{_flModeSetting.Value}'");
                FlSameFile("after the quit", bytes);
                Check("firstload quit: Build Mode can be used again", Overlay.CanEdit, Overlay.WhyNot ?? "yes");
                yield return FlPictures("quit-");

                // Stop the pack with the map loaded.
                Check("firstload: the pack runs after the quit", FlState().StartsWith("Running", StringComparison.Ordinal), FlState());
                yield return FlLoad("firstload load 4", got);
                if (!got.Ok) yield break;
                FlPlaces("firstload load 4");
                var scheduler = ScriptMember(_flWs, "Scheduler");
                var pack = ((IEnumerable)ScriptMember(scheduler, "Packs")).Cast<object>()
                    .FirstOrDefault(x => (string)ScriptMember(ScriptMember(x, "Info"), "Id") == FlId);
                if (pack == null) { Check("firstload stop: the running pack is found", false); yield break; }
                yield return Guard("firstload: the pack is stopped", FlGone("firstload, the pack is stopped",
                    () => ScriptCallOn(pack, "Stop", "the self-test", true), before), 60f);
                Check("firstload stop: the pack is stopped", FlState().StartsWith("Stopped", StringComparison.Ordinal), FlState());
                FlSameFile("after the pack's stop", bytes);
                Check("firstload stop: Build Mode can be used again", Overlay.CanEdit, Overlay.WhyNot ?? "yes");
                BuildMode.Start(Player(0));
                yield return Wait(0.8f);
                Check("firstload stop: Build Mode starts after the map went", Flying(Player(0)), RundWhy(Player(0)));

                var ours = seen.Lines.Where(l => l.StartsWith("[Error:", StringComparison.Ordinal)
                    && (l.Contains("Map Overlay") || l.Contains("Build Mode") || l.Contains("WobblyScript"))).ToList();
                foreach (var line in ours.Take(10)) Info("[firstload] " + (line.Length > 300 ? line.Substring(0, 300) : line));
                Check("firstload: Map Overlay, Build Mode and WobblyScript log no error", ours.Count == 0, $"{ours.Count} lines");
                foreach (var line in seen.Lines.Where(l => l.StartsWith("[Warning:Map Overlay", StringComparison.Ordinal) || l.StartsWith("[Warning:WobblyScript", StringComparison.Ordinal)).Take(15))
                    Info("[firstload] warned: " + (line.Length > 300 ? line.Substring(0, 300) : line));
                _rundDone = true;
            }
            finally
            {
                seen.Dispose();
                log.LogEvent -= hear;
                _flModeSetting.Value = "none";
                if (on != null) on.Value = false;
                foreach (var one in allowed) one.Value = false;
                DestroyRaw("race");
#if !IL2CPP
                Screen.SetResolution(screen.w, screen.h, screen.mode);
#endif
                RestoreSky(sky);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
