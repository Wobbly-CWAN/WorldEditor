// s:testmaps, the three test maps (football, hide and seek, roleplaying) in one launch. The maps come from the folder
// named by [SelfTest] TestMaps, not from the repo. First the ground of the two places, with nothing loaded; then each map:
// all of it stands where its file says, its markers read as the file has them, the two doors, and one picture,
// "rund-testmaps-<map>" at 1280 x 720. No performance is measured.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private static readonly Vector2 TmYard = new Vector2(240f, 238f);
        private const float TmYardGround = 21.2415f;

        private string _tmFolder;

        private IEnumerator RundTestMapsSection()
        {
            _tmFolder = BindConfig("SelfTest", "TestMaps", "", "s:testmaps: the folder with football.wobblymap, hide-and-seek.wobblymap and roleplaying.wobblymap.").Value.Trim();
            var missing = new[] { "football", "hide-and-seek", "roleplaying" }.Where(m => !File.Exists(TmPath(m))).ToArray();
            Check("testmaps: the three maps are in the folder named by TestMaps", missing.Length == 0, $"'{_tmFolder}', missing {string.Join(", ", missing)}");
            if (missing.Length > 0) yield break;
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            try { yield return TmRun(); }
            finally
            {
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private string TmPath(string map) => Path.Combine(_tmFolder, map + ".wobblymap");

        private IEnumerator TmRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("testmaps", at);
            if (!at.Ok) yield break;
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("testmaps").Clear);
            yield return Wait(8f);

            bool all = RunDWords.RunsTestMaps(Words);
            // Before any map is loaded.
            if (all) TmNothingIn("testmaps probe: the airstrip", 603f, 642f, -1208f, -1132f, _field.y);
            var yard = new Outcome();
            yield return TmProbeYard(yard);

            if (all) yield return Guard("testmaps: football", TmMap("football", 43, new Vector3(623f, 46f, -1216f), new Vector3(623f, 13.6f, -1172f), false), 150f);
            if (all) yield return Guard("testmaps: hide and seek", TmMap("hide-and-seek", 62, new Vector3(623f, 62f, -1228f), new Vector3(623f, 13.6f, -1172f), false), 180f);
            if (yard.Ok)
                yield return Guard("testmaps: roleplaying", TmMap("roleplaying", 35, new Vector3(240f, 46f, 207f), new Vector3(240f, 21.2f, 238f), true), 180f);
            else Info("[testmaps] roleplaying skipped: the yard isn't as the map expects");
            yield return EndCamera();
            _rundDone = true;
        }

        private bool _tmOnlyVehicles;

        private bool TmNothingIn(string what, float x0, float x1, float z0, float z1, float ground)
        {
            var centre = new Vector3((x0 + x1) / 2f, ground + (0.3f + 9f) / 2f, (z0 + z1) / 2f);
            var half = new Vector3((x1 - x0) / 2f, (9f - 0.3f) / 2f, (z1 - z0) / 2f);
            var found = Physics.OverlapBox(centre, half, Quaternion.identity, _mask, QueryTriggerInteraction.Ignore).Where(c => !Ignored(c)).ToList();
            foreach (var c in found.Take(20)) Info($"[testmaps] in the way: '{c.transform.root.name}/{c.name}' at {c.bounds.center:F2}, size {c.bounds.size:F2}");
            // The game's own vehicles move about: one at the box's edge is reported, but the map is still looked at.
            _tmOnlyVehicles = found.All(c => c.transform.root.name.StartsWith("Vehicle_", StringComparison.Ordinal));
            Check($"{what}: nothing but the player from 0.3 to 9 m up", found.Count == 0, $"{found.Count} colliders");
            return found.Count == 0;
        }

        private IEnumerator TmToYard(Outcome result)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Travel(TmYard.x, TmYard.y, () => Ground(TmYard.x, TmYard.y), result);
        }

        private IEnumerator TmProbeYard(Outcome result)
        {
            var reached = new Outcome();
            yield return TmToYard(reached);
            result.Ok = false;
            if (!reached.Ok) { Check("testmaps probe: the yard is reached", false, reached.Detail); yield break; }
            yield return Wait(3f);
            var points = new List<Vector2> { TmYard };
            foreach (var x in new[] { 218f, 229f, 251f, 262f })
                foreach (var z in new[] { 224f, 238f, 252f }) points.Add(new Vector2(x, z));
            var off = new List<string>();
            var overhead = new List<string>();
            var heights = new List<string>();
            foreach (var point in points)
            {
                var ground = Ground(point.x, point.y);
                heights.Add($"({point.x:F0}, {point.y:F0}) {(ground == null ? "none" : ground.Value.y.ToString("F3"))}");
                if (ground == null || Mathf.Abs(ground.Value.y - TmYardGround) > 0.05f) off.Add(heights.Last());
                float low = (ground?.y ?? TmYardGround) + 0.5f;
                var hit = Physics.RaycastAll(new Vector3(point.x, low, point.y), Vector3.up, 39.5f, _mask, QueryTriggerInteraction.Ignore)
                    .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                if (hit.collider != null) overhead.Add($"({point.x:F0}, {point.y:F0}) '{hit.collider.name}' at {hit.point.y:F2}");
            }
            Info($"[testmaps] the yard's ground: {string.Join("; ", heights.ToArray())}");
            Check("testmaps probe: the yard's ground is 21.24 within 0.05 at 13 points", off.Count == 0, string.Join("; ", off.ToArray()));
            Check("testmaps probe: nothing overhead at the 13 points", overhead.Count == 0, string.Join("; ", overhead.ToArray()));
            bool free = TmNothingIn("testmaps probe: the yard", 217f, 263f, 223f, 253f, TmYardGround);
            result.Ok = off.Count == 0 && overhead.Count == 0 && (free || _tmOnlyVehicles);
        }

        private IEnumerator TmMap(string map, int count, Vector3 from, Vector3 look, bool inYard)
        {
            var p = Player(0);
            var at = new Outcome();
            if (inYard)
            {
                yield return TmToYard(at);
                if (!at.Ok) { Check($"testmaps {map}: the yard is reached", false, at.Detail); yield break; }
                var flying = new Outcome();
                yield return RundFly(p, "testmaps " + map, flying);
                if (!flying.Ok) yield break;
            }
            else
            {
                yield return RundOpenGround("testmaps " + map, at);
                if (!at.Ok) yield break;
            }
            var text = File.ReadAllText(TmPath(map));
            var file = MapFile.Parse(text).Items.ToList();
            var ids = file.Select(r => r.Id).ToList();
            using (var log = new LogCapture(true))
            {
                bool used = UseFile(text);
                yield return RunaWait(() => ids.All(i => RundLive(i) != null), 60f, "the objects of " + map);
                var gone = file.Where(r => RundLive(r.Id) == null).Select(r => r.Label ?? r.Name).ToList();
                int records = RunaRecords().Count;
                Check($"testmaps {map}: every record has a live object, {count} of them", used && gone.Count == 0 && records == count && ids.Count == count,
                    $"saved {used}, {records} records, {gone.Count} not there: {string.Join(", ", gone.Take(8).ToArray())}");
                TmPlaces($"testmaps {map}, at once", file);
                yield return Wait(5f);
                TmPlaces($"testmaps {map}, after 5 s", file);
                var said = log.Lines.Where(l => (l.StartsWith("[Warning:Map Overlay", StringComparison.Ordinal) || l.StartsWith("[Error:Map Overlay", StringComparison.Ordinal))).ToList();
                foreach (var line in said.Take(10)) Info("[testmaps] " + (line.Length > 300 ? line.Substring(0, 300) : line));
                Check($"testmaps {map}: the mod warns of nothing while it loads", said.Count == 0, $"{said.Count} lines");
            }
            TmMarkers(map, file);
            if (map == "roleplaying") yield return TmCellDoor(p, file);
            if (map == "hide-and-seek") yield return TmGarage(file);

            var back = new Outcome();
            yield return RundFly(p, "testmaps " + map + ", the picture", back);
            if (back.Ok)
            {
                KitProbe.Window(p)?.Close();
                yield return Wait(0.5f);
                yield return RundCamera(p, from, look, "testmaps " + map);
                yield return Wait(1f);
                yield return Shot("rund-testmaps-" + map);
                // And as somebody on the ground sees it.
                var (eye, ahead) = map == "football" ? (new Vector3(615f, 15.4f, -1181f), new Vector3(628f, 14.8f, -1158f))
                    : map == "hide-and-seek" ? (new Vector3(623f, 15.4f, -1186f), new Vector3(621f, 15f, -1150f))
                    : (new Vector3(248f, 23f, 226f), new Vector3(232f, 22.4f, 246f));
                yield return RundCamera(p, eye, ahead, "testmaps " + map + " from the ground");
                yield return Wait(1f);
                yield return Shot("rund-testmaps-" + map + "-ground");
            }

            var old = ids.Select(RundLive).Where(o => o != null).Select(o => o.GameObject).ToList();
            bool emptied = UseFile(RundEmpty());
            yield return RunaWait(() => old.All(g => g == null || !g.activeInHierarchy), 30f, map + " to go");
            int left = old.Count(g => g != null && g.activeInHierarchy);
            Check($"testmaps {map}: nothing of it stands once the file is empty", emptied && left == 0 && RunaRecords().Count == 0,
                $"saved {emptied}, {left} standing, {RunaRecords().Count} records");
        }

        private void TmPlaces(string what, List<MapItem> file)
        {
            var off = new List<string>();
            foreach (var r in file)
            {
                var live = RundLive(r.Id);
                if (live == null) { off.Add($"{r.Label ?? r.Name} not there"); continue; }
                var t = live.GameObject.transform;
                float far = Vector3.Distance(t.position, RundPoint(r.Pos)), turned = Quaternion.Angle(t.rotation, RundRot(r.Rot));
                if (far > 0.02f || turned > 1f) off.Add($"{r.Label ?? r.Name} {far:F3} m, {turned:F1} degrees");
            }
            foreach (var line in off) Info($"[testmaps] {what}: {line}");
            Check($"{what}: each within 0.02 m and 1 degree of its record", off.Count == 0, $"{off.Count} of {file.Count}: {string.Join("; ", off.Take(5).ToArray())}");
        }

        private void TmMarkers(string map, List<MapItem> file)
        {
            var wrong = new List<string>();
            var markers = file.Where(r => Shapes.IsMarker(r.Key)).ToList();
            foreach (var r in markers)
            {
                var live = RundLive(r.Id);
                var now = RunaItem(r.Id);
                if (live == null || now == null) { wrong.Add(r.Label + " not there"); continue; }
                var named = Overlay.MarkerNamed(live);
                var who = MarkerSpec.Who(now);
                bool same = named.Name == r.Label && named.Number == MarkerSpec.Number(r)
                    && who != null && who.SequenceEqual(new[] { MarkerSpec.Foot }) && MarkerSpec.Does(now) == MarkerSpec.None
                    && now.Key == r.Key && now.Size != null && Vector3.Distance(RundPoint(now.Size), RundPoint(r.Size)) <= 0.001f;
                string row = $"{named.Name} {named.Number}, who {(who == null ? "?" : string.Join("+", who.ToArray()))}, does {MarkerSpec.Does(now)}, "
                    + $"{now.Key} {(now.Size == null ? "-" : RundPoint(now.Size).ToString("F2"))}";
                Info($"[testmaps] {map} marker: {row}");
                if (!same) wrong.Add($"{r.Label}: {row}");
            }
            Check($"testmaps {map}: name, number, who, does and size of each marker as in the file", wrong.Count == 0,
                $"{wrong.Count} of {markers.Count}: {string.Join("; ", wrong.Take(5).ToArray())}");
        }

        // The door's own sensor opens it until a script first sets it: the known gap, so opening is only logged.
        private IEnumerator TmCellDoor(ModPlayer p, List<MapItem> file)
        {
            var rec = file.FirstOrDefault(r => r.Label == "Cell door");
            var thing = rec == null ? null : SwThing(rec.Id);
            if (thing == null) { Check("testmaps roleplaying: the Cell door is there as a door", false); yield break; }
            var door = RundPoint(rec.Pos);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.5f);
            yield return StandUp(LocalPc(), OnGround(door + new Vector3(0f, 0f, 12f)), door);
            var got = new Outcome();
            yield return SwUntil(thing, false, 10f, got);
            float far = Vector3.Distance(Flat2D(Hips()), Flat2D(door));
            Check("testmaps roleplaying: the Cell door is shut with nobody within 8 m", got.Ok && far > 8f, $"{got.Detail}, the character {far:F1} m away");
            yield return WalkTowards(door, 10f, () => thing.State() == 1, 1f, true);
            Info($"[testmaps] the Cell door, walked up to: state {thing.State()}, {Vector3.Distance(Flat2D(Hips()), Flat2D(door)):F1} m from it (its own sensor, the known gap)");
            yield return StandUp(LocalPc(), OnGround(new Vector3(TmYard.x, door.y, TmYard.y)), door);
        }

        private IEnumerator TmGarage(List<MapItem> file)
        {
            var rec = file.FirstOrDefault(r => r.Name == "White Garage");
            var live = rec == null ? null : RundLive(rec.Id);
            var shutter = live == null ? null : Scripts(live.GameObject, "ShutterDoor").FirstOrDefault();
            var button = live == null ? null : Scripts(live.GameObject, "TouchInteractButton").FirstOrDefault();
            if (shutter == null || button == null) { Check("testmaps hide-and-seek: the White Garage has its door and button", false, $"door {shutter != null}, button {button != null}"); yield break; }
            bool Open() => Member(shutter, "IsOpen,bIsOpen") is bool b && b;
            bool wasShut = !Open();
            bool pressed = Call(button, "ButtonPressed");
            var got = new Outcome();
            yield return Until(Open, 20f, got);
            Check("testmaps hide-and-seek: the button of the White Garage opens its door", wasShut && pressed && got.Ok,
                $"shut before {wasShut}, pressed {pressed}, open {Open()} after {got.Seconds:F1} s");
        }
    }
}
