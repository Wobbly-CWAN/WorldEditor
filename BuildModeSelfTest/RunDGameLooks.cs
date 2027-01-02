// s:gamelooks, version 0.5.0: the game's light column and race ring as marker looks (G1 to G15), and
// driving through them at speed (G16). G9 to G14 need WobblyScript in the plugins. Pictures "rund-gl-*".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string GlManifest = @"{
  ""id"": ""cwan-shr"", ""name"": ""Build Mode self-test columns"", ""version"": ""1.0.0"", ""wobblyscript"": ""1.2"",
  ""uses"": { ""mapoverlay.things"": 1 }, ""permissions"": [""mapoverlay.things""],
  ""modes"": [{ ""id"": ""hear"", ""name"": ""Hear"" }, { ""id"": ""bad"", ""name"": ""Bad"" }]
}";

        // cmd gl show|mine <look|nil> <names...>   cmd gl cycle|burst <n>. "mine" is for whoever types it.
        private const string GlMain = @"local things = use('mapoverlay.things')

local function show(name, look, who)
  local thing = things.find(name, 'area')
  if not thing then print('shr show|' .. name .. '|' .. tostring(look) .. '|missing|nil') return end
  local ok, why = thing.area:show(look, who)
  print('shr show|' .. name .. '|' .. tostring(look) .. '|' .. tostring(ok) .. '|' .. tostring(why))
end

commands.register{ id = 'gl', mode = 'hear', run = function(player, args)
  local what = args[1]
  if what == 'show' or what == 'mine' then
    local look = args[2] ~= 'nil' and args[2] or nil
    for i = 3, #args do show(args[i], look, what == 'mine' and player or nil) end
  elseif what == 'cycle' then
    for i = 1, tonumber(args[2]) do
      show('M' .. i, 'green')
      task.wait(0.1)
      show('M' .. i, 'hidden')
      task.wait(0.1)
    end
    print('shr done|cycle')
  elseif what == 'burst' then
    for i = 1, tonumber(args[2]) do show('M' .. i, 'green') end
    print('shr done|burst')
  end
end }

modes.register{ id = 'hear', on_start = function() print('shr ready|1') end }
modes.register{ id = 'bad', on_start = function()
  show('gC', 'red')
  show('gD', 'yellow')
  print('shr bad|shown')
  error('boom at the start')
end }
";

        // A light column or a race ring as the record's look; "white" is what the chequered column writes beside it.
        private static string GlLook(string game, int? number = null) =>
            (game == MarkerSpec.Ring ? LkLookAs("ring", "green") : LkLookAs("beam", game == MarkerSpec.Finish ? "white" : game))
            + ",\"gameLook\":\"" + game + "\"" + (number is int n ? ",\"number\":" + n : "");

        private static object GlShared(string id)
        {
            var all = (IDictionary)ScriptMember(typeof(SharedLook), "ById");
            return all.Contains(id) ? all[id] : null;
        }

        private static ModRaceMarker GlMarker(string id) => GlShared(id) is object one ? (ModRaceMarker)ScriptMember(one, "Marker") : null;

        private static HawkNetworkBehaviour GlObject(string id) => GlMarker(id)?.Object is HawkNetworkBehaviour nb && nb != null ? nb : null;

        private static uint GlNetId(string id) => GlObject(id)?.networkObject?.GetNetworkID() ?? 0u;

        // Our own ring or beam is in the list of what's drawn.
        private static bool GlOurs(string id) =>
            ScriptMember(typeof(MarkerLook), "list") is List<MarkerShown> list && list.Any(x => x.Id == id);

        // A private field of the game on Steam is a property on Game Pass.
        private static object GlRead(Type type, object on, string name)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var property = type.GetProperty(name, all);
            return property != null ? property.GetValue(on) : type.GetField(name, all).GetValue(on);
        }

        // What this local player sees of the marker's column: "green", "yellow", "red", "finish", or null for nothing.
        private static string GlSeen(string id, ModPlayer player) => GlSeenOn(GlObject(id), player);

        private static string GlSeenOn(HawkNetworkBehaviour nb, ModPlayer player)
        {
            var node = nb != null ? nb.GetComponentInChildren<RaceJobMarkerNode>(true) : null;
            var track = nb != null ? nb.GetComponentInChildren<RaceJobTrack>(true) : null;
            var pc = player?.GameController as PlayerController;
            if (node == null || track == null || pc == null || !node.IsVisible(pc)) return null;
            var materials = (IList<Material>)GlRead(typeof(PlayerVisibilityMaterialRenderer), node, "playerMaterials");
            var shown = materials[pc.GetLocalPlayerid()];
            foreach (var (name, field) in new[] { ("green", "nextNodeMaterial"), ("yellow", "secondNodeMaterial"), ("red", "thirdNodeMaterial"), ("finish", "finishNodeMaterial") })
                if (shown == (Material)GlRead(typeof(RaceJobTrack), track, field)) return name;
            return "another material";
        }

        private static int GlNew<T>(HashSet<int> had) where T : Object => Object.FindObjectsOfType<T>().Count(o => !had.Contains(o.GetInstanceID()));

        private static string GlCounts() => $"{ModRaceMarkers.Count} markers kept";

        // Null when the marker has its column or ring where it belongs, ready, with no collider on.
        private string GlStanding(string id, string game)
        {
            var item = RunaItem(id);
            var nb = GlObject(id);
            if (item == null) return id + ": no record";
            if (!SharedLook.Stands(id) || nb == null) return $"{id}: none stands ({SharedLook.Why(id)})";
            if (SharedLook.Why(id) != null) return $"{id}: why {SharedLook.Why(id)}";
            bool ring = game == MarkerSpec.Ring;
            var node = nb.GetComponentInChildren<RaceJobMarkerNode>(true);
            if (ring != (GlMarker(id).Kind == ModRaceMarkerKind.Ring)) return $"{id}: a {GlMarker(id).Kind}";
            var renderers = (ring ? nb.gameObject : node.gameObject).GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return id + ": nothing to draw";
            var box = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) box.Encapsulate(r.bounds);
            var wanted = ring ? RundPoint(SharedLookRules.Place(ModRaceMarkerKind.Ring, item.Key, item.Pos, item.Rot, item.Size).Pos) : RundPoint(item.Pos);
            float off = Vector3.Distance(Flat2D(box.center), Flat2D(wanted));
            if (off > 1f) return $"{id}: {off:F2} m aside";
            int solid = nb.GetComponentsInChildren<Collider>(true).Count(c => c.enabled);
            return solid == 0 ? null : $"{id}: {solid} colliders on";
        }

        private IEnumerator GlStand(string what, IList<(string Id, string Game)> wanted, float seconds = 15f)
        {
            yield return RunaWait(() => wanted.All(w => GlStanding(w.Id, w.Game) == null), seconds, what + ": they stand", new Outcome());
            SkSays(what, GameLooksRules.Every(wanted.Count, wanted.Select(w => GlStanding(w.Id, w.Game)).ToList()), GlCounts());
        }

        private IEnumerator GlPlay(ModPlayer p, string what)
        {
            KitProbe.Window(p)?.Close();
            yield return EndCamera();
            // A section before may have left the other player building too.
            foreach (var one in Net.LocalPlayers.ToList()) BuildMode.CameraOf(one)?.Stop();
            var left = new Outcome();
            yield return Until(() => !BuildMode.AnyBuilding, 10f, left);
            var still = Net.LocalPlayers.Where(one => BuildMode.CameraOf(one) != null).Select(one => "player " + one.LocalIndex).ToArray();
            Check($"{what}: out of Build Mode", left.Ok, $"{RundWhy(p)}; still building: {string.Join(", ", still)}");
        }

        private IEnumerator GlPicture(string name, Vector3 from, Vector3 aim)
        {
            yield return Look("gamelooks", from, aim, 2f);
            yield return Shot("rund-gl-" + name);
            yield return EndCamera();
        }

        private static string[] GlNotes(ModPlayer p) => KitProbe.Rows(p).Where(r => r.Kind == "note").Select(r => r.Label).ToArray();

        private static KitProbeRow GlRow(ModPlayer p, string label) => KitProbe.Rows(p).FirstOrDefault(r => r.Label == label);

        private Vector3 _glMid;

        private Vector3 GlAt(float x, float z) => OnGround(_glMid + new Vector3(x, 0f, z));

        private void GlRecord(StringBuilder to, string id, string key, Vector3 at, string game, Vector3? size = null, int? number = null, string label = null) =>
            LkLine(to, id, key, at + Vector3.up * 0.02f, size ?? new Vector3(3f, 2f, 3f),
                game == null ? LkLookAs(MarkerSpec.Hidden, "yellow") : GlLook(game, number), label);

        // Seven markers: four columns, one of each colour, and a race ring in front; two more rings behind.
        private static readonly (string Id, string Game)[] GlSet =
        {
            ("gl-c-box", "green"), ("gl-c-round", "yellow"), ("gl-c-ring", "red"), ("gl-c-box2", "finish"),
            ("gl-r-box", "ring"), ("gl-r-round", "ring"), ("gl-r-ring", "ring"),
        };

        private StringBuilder GlSetRecords()
        {
            var records = new StringBuilder();
            var spots = new[]
            {
                ("gl-c-box", Shapes.MarkerBox, -68f, 0f), ("gl-c-round", Shapes.MarkerRound, -34f, 0f), ("gl-c-ring", Shapes.MarkerRing, 0f, 0f),
                ("gl-c-box2", Shapes.MarkerBox, 34f, 0f), ("gl-r-box", Shapes.MarkerBox, 68f, 0f),
                ("gl-r-round", Shapes.MarkerRound, -34f, 45f), ("gl-r-ring", Shapes.MarkerRing, 34f, 45f),
            };
            foreach (var (id, key, x, z) in spots)
                GlRecord(records, id, key, GlAt(x, z), GlSet.First(s => s.Id == id).Game,
                    key == Shapes.MarkerRing ? new Vector3(4f, 4f, 0.5f) : (Vector3?)null);
            return records;
        }

        private IEnumerator RundGameLooksSection()
        {
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            bool noAgain = BuildMode.NoAgain;
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            var log = new LogCapture(true);
            try { yield return GlRun(log); }
            finally
            {
                log.Dispose();
                _raceDriven = null;
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                BuildMode.NoAgain = noAgain;
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private IEnumerator GlRun(LogCapture log)
        {
            var at = new Outcome();
            yield return RundOpenGround("gamelooks", at);
            if (!at.Ok) yield break;
            _glMid = OnGround(_field + new Vector3(0f, 0f, -8f));
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("gamelooks").Clear);
            yield return Wait(5f);
            var p = Player(0);
            BuildMode.NoAgain = true;
            var missions = new HashSet<int>(Object.FindObjectsOfType<RaceJobMission>().Select(o => o.GetInstanceID()));
            var before = SvValuesNow();

            yield return Guard("gamelooks G17: hidden as soon as it stands", GlHiddenAtOnce(p), 60f);
            yield return Guard("gamelooks G1 and G3: they stand, and a walk through them", GlStandAndWalk(p, missions), 240f);
            yield return Guard("gamelooks G2: the four colours by the window", GlColours(p), 120f);
            yield return Guard("gamelooks G4: the window's rows", GlWindow(p), 150f);
            yield return Guard("gamelooks G5 and G6: carried, undone, raised and copied", GlCarry(p, missions), 240f);
            yield return Guard("gamelooks G7: the 33rd", GlThirtyThree(p), 180f);
            yield return Guard("gamelooks G8: saved and loaded", GlSaved(), 150f);
            yield return Guard("gamelooks G9 to G14: a Lua pack", GlPack(missions), 420f);
            yield return Guard("gamelooks G12: forty markers by a script", GlForty(), 240f);
            yield return Guard("gamelooks G16: driving through", GlDrives(), 420f);
            yield return Guard("gamelooks G15: the map emptied", GlEmptied(missions, before), 150f);
            var ours = log.Lines.Where(l => l.StartsWith("[Error:Map Overlay]", StringComparison.Ordinal) || l.StartsWith("[Error:Build Mode]", StringComparison.Ordinal)).ToList();
            // The bad mode's own error is WobblyScript's to log.
            Check("gamelooks G15: Map Overlay and Build Mode logged no error", ours.Count == 0, string.Join(" | ", ours.Take(5).ToArray()));
            yield return EndCamera();
            _rundDone = true;
        }

        // ------------------------------------------------------------------ G17

        // A column hidden in the frame it's first seen to stand stays hidden, past both repeats to a joined player.
        private IEnumerator GlHiddenAtOnce(ModPlayer p)
        {
            var column = ModRaceMarkers.Add(Overlay.Owner, ModRaceMarkerKind.Column, GlAt(0f, 20f), out var why);
            if (column == null) { Check("gamelooks G17: a column is asked for", false, $"{why}"); yield break; }
            try
            {
                float until = Time.realtimeSinceStartup + 15f;
                while (!column.IsReady && Time.realtimeSinceStartup < until) yield return null;
                bool hid = column.IsReady && column.SetLook(ModRaceMarkerLook.Hidden);
                Check("gamelooks G17: it stands and takes the hidden look", hid, $"ready {column.IsReady}, {column.Why}");
                if (!hid) yield break;
                yield return Wait(6f);
                var nb = column.Object as HawkNetworkBehaviour;
                Check("gamelooks G17: still hidden after 6 s", column.IsReady && nb != null && GlSeenOn(nb, p) == null,
                    $"ready {column.IsReady}, sees {(nb == null ? "no object" : GlSeenOn(nb, p) ?? "nothing")}");
            }
            finally { column.Remove(); }
        }

        // ------------------------------------------------------------------ G1 and G3

        private IEnumerator GlStandAndWalk(ModPlayer p, HashSet<int> missions)
        {
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G1", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("gamelooks G1", GlSetRecords(), ready);
            if (!ready.Ok) yield break;
            yield return GlPlay(p, "gamelooks G1");
            yield return GlStand("gamelooks G1: a column or ring stands on all seven, within 1 m, with no collider", GlSet);
            yield return Wait(3f);

            var aim = GlAt(0f, 0f) + Vector3.up * 10f;
            foreach (var (hour, when) in new[] { (LampDay, "day"), (LampNight, "night") })
            {
                yield return SetHour(hour);
                yield return Wait(2f);
                yield return GlPicture($"1-row-{when}", GlAt(0f, -95f) + Vector3.up * 8f, aim);
                yield return GlPicture($"1-60m-{when}", GlAt(-17f, -60f) + Vector3.up * 3f, GlAt(-17f, 0f) + Vector3.up * 10f);
            }
            yield return SetHour(LampDay);

            var pc = LocalPc();
            int? money = SvValuesNow().Money;
            foreach (var (id, what) in new[] { ("gl-c-round", "column"), ("gl-r-round", "race ring") })
            {
                var middle = RundPoint(RunaItem(id).Pos);
                yield return StandUp(pc, OnGround(middle + new Vector3(0f, 0f, -20f)), middle + Vector3.up);
                yield return Wait(1f);
                float from = middle.z - pc.GetPlayerTransform().position.z;
                if (id == "gl-c-round") yield return Shot("rund-gl-3-minimap");
                yield return WalkTowards(OnGround(middle + new Vector3(0f, 0f, 14f)), 20f, () => pc.GetPlayerTransform().position.z > middle.z + 8f);
                float to = middle.z - pc.GetPlayerTransform().position.z;
                SkSays($"gamelooks G3: walks through the {what}", GameLooksRules.Walked(from, to), $"from {from:F1} to {to:F1} m");
            }
            var started = Object.FindObjectsOfType<RaceJobMission>().Where(m => !missions.Contains(m.GetInstanceID())).ToList();
            Check("gamelooks G3: no job started, the money is the same", started.Count > 0 && started.All(m => !m.IsJobStarted()) && SvValuesNow().Money == money,
                $"{started.Count} of ours, {started.Count(m => m.IsJobStarted())} started, money {money} then {SvValuesNow().Money}");
        }

        // ------------------------------------------------------------------ G2

        private IEnumerator GlColours(ModPlayer p)
        {
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G2", ready);
            if (!ready.Ok) yield break;
            if (RunaItem("gl-c-box") == null) { Check("gamelooks G2: the green column's marker is there", false); yield break; }
            var aim = RundPoint(RunaItem("gl-c-box").Pos) + Vector3.up;
            yield return MkWindow(p, "gl-c-box", aim + new Vector3(0f, 2f, -8f), aim, "gamelooks G2");
            uint same = GlNetId("gl-c-box");
            var wrong = new List<string>();
            var colours = new[] { ("green", ModRaceMarkerLook.Green), ("yellow", ModRaceMarkerLook.Yellow), ("red", ModRaceMarkerLook.Red), ("finish", ModRaceMarkerLook.Finish) };
            for (int i = 0; i < colours.Length; i++)
            {
                if (i > 0) KitProbe.Move(p, MarkerRows.LookColourLabel, 1);
                yield return Wait(2f);
                var (name, look) = colours[i];
                string seen = GlSeen("gl-c-box", p);
                wrong.Add(SharedLook.WantedOf("gl-c-box") == look && seen == name && same != 0 && GlNetId("gl-c-box") == same ? null
                    : $"{name}: wanted {SharedLook.WantedOf("gl-c-box")}, sees {seen}, object {GlNetId("gl-c-box")} was {same}");
            }
            SkSays("gamelooks G2: each colour on the same column", GameLooksRules.Every(4, wrong));
            yield return MkClose(p);
        }

        // ------------------------------------------------------------------ G4

        private IEnumerator GlWindow(ModPlayer p)
        {
            var records = new StringBuilder();
            GlRecord(records, "gl-w8", Shapes.MarkerBox, GlAt(0f, 0f), null, new Vector3(8f, 2f, 8f));
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G4", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("gamelooks G4", records, ready);
            if (!ready.Ok) yield break;
            var aim = GlAt(0f, 0f) + Vector3.up;
            yield return MkWindow(p, "gl-w8", aim + new Vector3(0f, 4f, -10f), aim, "gamelooks G4");
            var texts = new[] { "Nothing", "Frame", "Beam", "Column", "Race ring" };
            var wrong = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                if (i > 0) KitProbe.Move(p, MarkerRows.LookLabel, 1);
                yield return Wait(1.5f);
                var look = GlRow(p, MarkerRows.LookLabel);
                var colour = GlRow(p, MarkerRows.LookColourLabel);
                var notes = GlNotes(p);
                bool grey = colour != null && (colour.Greyed || !colour.Enabled);
                string size = i == 3 ? "The marker is 8 m wide, the column 24 m. Only the marker counts."
                    : i == 4 ? "The marker is 8 m wide, the ring 29 m. Only the marker counts." : null;
                bool noted = size == null ? notes.All(n => !n.EndsWith("Only the marker counts.", StringComparison.Ordinal))
                    : notes.Contains(size) && notes.Contains("Everybody sees it, vanilla players too.");
                wrong.Add(look?.Value == texts[i] && colour != null && grey == (i == 0 || i == 4) && noted ? null
                    : $"{texts[i]}: shows '{look?.Value}', colour greyed {grey}, notes [{string.Join(" / ", notes)}]");
                if (i == 3) yield return Shot("rund-gl-2-window-column");
                if (i == 4) yield return Shot("rund-gl-2-window-ring");
            }
            SkSays("gamelooks G4: five choices, each with its colour row and notes", GameLooksRules.Every(5, wrong));
            yield return MkClose(p);
            var back = new List<string>();
            var step = new Outcome();
            for (int i = 3; i >= 0; i--)
            {
                yield return RunaStep(p, true, step);
                yield return Wait(1f);
                var item = RunaItem("gl-w8");
                int chosen = item == null ? -2 : MarkerHand.LookChosen(item);
                back.Add(step.Ok && chosen == i ? null : $"wanted {texts[i]}, has {chosen}; {step.Detail}");
            }
            SkSays("gamelooks G4: undo takes one choice back at a time", GameLooksRules.Every(4, back));
        }

        // ------------------------------------------------------------------ G5 and G6

        private string GlOnlyOne(string id, HashSet<int> missions)
        {
            var standing = GlStanding(id, "green");
            if (standing != null) return standing;
            int count = GlNew<RaceJobMission>(missions);
            return ModRaceMarkers.Count == 1 && count == 1 ? null : $"{ModRaceMarkers.Count} kept, {count} objects";
        }

        private IEnumerator GlOne(string what, string id, HashSet<int> missions)
        {
            yield return RunaWait(() => GlOnlyOne(id, missions) == null, 5f, what, new Outcome());
            SkSays(what, GlOnlyOne(id, missions), GlCounts());
        }

        private IEnumerator GlCarry(ModPlayer p, HashSet<int> missions)
        {
            var records = new StringBuilder();
            GlRecord(records, "gl-w", Shapes.MarkerBox, GlAt(0f, 0f), "green");
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G5", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("gamelooks G5", records, ready);
            if (!ready.Ok) yield break;
            yield return GlOne("gamelooks G5: one column to start with", "gl-w", missions);

            var aim = GlAt(0f, 0f) + Vector3.up;
            yield return RundCamera(p, aim + new Vector3(0f, 2f, -8f), aim, "gamelooks G5, pick up");
            yield return Wait(1f);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            Check("gamelooks G5: in the hand it has none", BuildMode.HeldBy(p) != null && !SharedLook.Stands("gl-w") && ModRaceMarkers.Count == 0
                && GlNew<RaceJobMission>(missions) == 0, $"held {Named(BuildMode.HeldBy(p))}, {GlCounts()}, {GlNew<RaceJobMission>(missions)} objects");
            var spot = GlAt(0f, 30f);
            yield return RundCamera(p, spot + new Vector3(0f, 6f, -9f), spot, "gamelooks G5, put down");
            yield return Wait(1f);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(1f);
            _store.Flush();
            var moved = RunaItem("gl-w");
            Check("gamelooks G5: put down 30 m on", BuildMode.HeldBy(p) == null && moved != null && Vector3.Distance(Flat2D(RundPoint(moved.Pos)), Flat2D(spot)) < 5f,
                moved == null ? "no record" : $"at {RundPoint(moved.Pos):F1}, wanted {spot:F1}");
            yield return GlOne("gamelooks G5: one column at the new place", "gl-w", missions);
            var step = new Outcome();
            foreach (var (undo, what, want) in new[] { (true, "undo", GlAt(0f, 0f)), (false, "redo", spot) })
            {
                yield return RunaStep(p, undo, step);
                yield return Wait(1f);
                var item = RunaItem("gl-w");
                Check($"gamelooks G5: {what} moves the marker", step.Ok && item != null && Vector3.Distance(Flat2D(RundPoint(item.Pos)), Flat2D(want)) < 5f,
                    step.Detail);
                yield return GlOne($"gamelooks G5: one column after {what}", "gl-w", missions);
            }

            var high = RundPoint(RunaItem("gl-w").Pos) + Vector3.up;
            yield return MkWindow(p, "gl-w", high + new Vector3(0f, 2f, -8f), high, "gamelooks G5, height");
            Check("gamelooks G5: the slider takes 20", KitProbe.Slide(p, MarkerRows.HeightLabel, 20f), Rows(p));
            yield return Wait(2f);
            yield return MkClose(p);
            _store.Flush();
            float? up = RundLive("gl-w") is ModWorldObject o ? Overlay.HeightOf(o) : null;
            Check("gamelooks G5: the marker is 20 m up", up is float h && Mathf.Abs(h - 20f) < 0.5f, $"{up} m");
            yield return GlOne("gamelooks G5: one column at that height", "gl-w", missions);

            // G6: the copy, from the marker on the ground again.
            yield return RunaStep(p, true, step);
            yield return Wait(3f);
            var of = RundPoint(RunaItem("gl-w").Pos) + Vector3.up;
            yield return RundCamera(p, of + new Vector3(0f, 2f, -8f), of, "gamelooks G6");
            yield return Wait(1f);
            yield return AgainClick();
            yield return AgainArrives(p, "gamelooks G6");
            var there = GlAt(35f, 30f);
            yield return RundCamera(p, there + new Vector3(0f, 6f, -9f), there, "gamelooks G6, put down");
            yield return Wait(1f);
            var had = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            _store.Flush();
            var copy = RunaIds().Where(i => !had.Contains(i)).ToList();
            Check("gamelooks G6: one copy", copy.Count == 1, $"{copy.Count} new; {RundWhy(p)}");
            yield return MkHandEmpty(p);
            if (copy.Count != 1) yield break;
            yield return GlStand("gamelooks G6: the copy has a column of its own", new[] { ("gl-w", "green"), (copy[0], "green") });
            Check("gamelooks G6: two objects, both green", GlNetId("gl-w") != GlNetId(copy[0]) && ModRaceMarkers.Count == 2
                && GlSeen("gl-w", p) == "green" && GlSeen(copy[0], p) == "green", $"{GlNetId("gl-w")} and {GlNetId(copy[0])}, {GlCounts()}");
        }

        // ------------------------------------------------------------------ G7

        private IEnumerator GlThirtyThree(ModPlayer p)
        {
            var records = new StringBuilder();
            for (int i = 0; i < 33; i++)
                GlRecord(records, "gl-n" + (i + 1), Shapes.MarkerBox, GlAt((i % 7 - 3) * 6f, i / 7 * 6f), "green", null, i + 1);
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G7", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("gamelooks G7", records, ready);
            if (!ready.Ok) yield break;
            yield return GlPlay(p, "gamelooks G7");
            yield return RunaWait(() => Enumerable.Range(1, 32).All(i => SharedLook.Stands("gl-n" + i)), 60f, "gamelooks G7: 32 stand", new Outcome());
            yield return Wait(3f);
            SkSays("gamelooks G7: numbers 1 to 32 stand", GameLooksRules.Every(32, Enumerable.Range(1, 32)
                .Select(i => SharedLook.Stands("gl-n" + i) && !GlOurs("gl-n" + i) ? null : $"{i}: {SharedLook.Why("gl-n" + i)}, ours {GlOurs("gl-n" + i)}").ToList()), GlCounts());
            Check("gamelooks G7: number 33 has none, and our beam is drawn there", !SharedLook.Stands("gl-n33") && SharedLook.Why("gl-n33") == ModRaceMarkerResult.TooMany
                && GlOurs("gl-n33"), $"stands {SharedLook.Stands("gl-n33")}, why {SharedLook.Why("gl-n33")}, ours {GlOurs("gl-n33")}");
            var ready2 = new Outcome();
            yield return LkBuild(p, "gamelooks G7, the window", ready2);
            if (!ready2.Ok) yield break;
            // At the front top bar: through the empty middle the press goes to ground within 12 m.
            var aim = RundPoint(RunaItem("gl-n33").Pos) + new Vector3(0f, 1.96f, -1.46f);
            yield return MkWindow(p, "gl-n33", aim + new Vector3(0f, 1.5f, -5f), aim, "gamelooks G7");
            yield return Wait(1f);
            Check("gamelooks G7: its window says so", GlNotes(p).Contains("This map has more than 32 of these. This one shows a beam on this PC only."),
                string.Join(" / ", GlNotes(p)));
            yield return Shot("rund-gl-2-window-33");
            yield return MkClose(p);
        }

        // ------------------------------------------------------------------ G8

        private IEnumerator GlSaved()
        {
            var p = Player(0);
            var ready = new Outcome();
            yield return LkBuild(p, "gamelooks G8", ready);
            if (!ready.Ok) yield break;
            yield return RundPlant("gamelooks G8", GlSetRecords(), ready);
            if (!ready.Ok) yield break;
            yield return GlPlay(p, "gamelooks G8");
            yield return GlStand("gamelooks G8: they stand before the reload", GlSet);
            _store.Flush();
            var lines = SkLines();
            var again = new Outcome();
            yield return RundWorldAgain(again);
            if (!again.Ok) { Check("gamelooks G8: the world loads again", false, again.Detail); yield break; }
            var field = new Outcome();
            yield return RunaField(field);
            if (!field.Ok) yield break;
            yield return GlPlay(Player(0), "gamelooks G8, after");
            yield return GlStand("gamelooks G8: all are back", GlSet, 30f);
            string changed = StackRules.Same(lines, SkLines());
            Check("gamelooks G8: the file's lines are the same", lines.Count == GlSet.Length && changed == null, changed ?? $"{lines.Count} lines");
        }

        // ------------------------------------------------------------------ G9 to G14

        // Types cmd gl as that player. True when a pack took it.
        private static bool GlSay(ModPlayer as_, params string[] words)
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "WobblyScript");
            var ws = ScriptMember(assembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance");
            var commands = ScriptMember(ScriptMember(ws, "Scheduler"), "Commands");
            var args = new object[] { new List<string> { "gl" }.Concat(words).ToList(), (uint?)as_.NetworkId, false, true, null };
            var said = (string)commands.GetType().GetMethod("Run").Invoke(commands, args);
            Info($"[rund] gamelooks: cmd gl {string.Join(" ", words)}: {said}");
            return !(bool)args[4];
        }

        private static List<string> GlAnswers(Hearing h, int from) =>
            h.Said.Skip(from).Where(l => l.StartsWith("show|", StringComparison.Ordinal)).Select(l => l.Split('|')).Select(l => l[3] + "|" + l[4]).ToList();

        // One cmd gl, its answers, and a moment for the columns. All are to be true.
        private IEnumerator GlShow(Hearing h, ModPlayer as_, string what, string how, string look, params string[] names)
        {
            int from = h.Said.Count;
            bool took = GlSay(as_, new[] { how, look }.Concat(names).ToArray());
            yield return RunaWait(() => GlAnswers(h, from).Count >= names.Length, 10f, what, new Outcome());
            SkSays($"{what}: area:show answers true", took ? GameLooksRules.Answers(GlAnswers(h, from), names.Length, names.Length) : "the command wasn't taken");
            yield return Wait(4f);
        }

        // The full path of every speed boost there is. The island's own are the boat race's, under BoatRace/.
        private static List<string> GlBoostPaths() => Object.FindObjectsOfType<RaceJobSpeedBoost>().Select(b => GlPath(b.transform)).ToList();

        private static string GlPath(Transform t) => t.parent == null ? t.name : GlPath(t.parent) + "/" + t.name;

        // The map's own looks, as with no script.
        private string GlMapOnly(ModPlayer p, HashSet<int> missions)
        {
            var wrong = new List<string>();
            if (!SharedLook.Stands("gp-a") || GlSeen("gp-a", p) != "green") wrong.Add($"gA shows {GlSeen("gp-a", p)}");
            if (!SharedLook.Stands("gp-b") || GlMarker("gp-b")?.Kind != ModRaceMarkerKind.Ring) wrong.Add("gB has no ring");
            if (SharedLook.Stands("gp-c") || GlOurs("gp-c")) wrong.Add("the plain box shows something");
            if (SharedLook.Stands("gp-d") || !GlOurs("gp-d")) wrong.Add("gD doesn't show our beam alone");
            int objects = GlNew<RaceJobMission>(missions);
            // A column has a job; a race ring has a boost and none.
            int boosts = GlBoostPaths().Count(path => !path.Contains(GameLooksRules.GamesBoosts));
            if (ModRaceMarkers.Count != 2 || objects != 1 || boosts != 1) wrong.Add($"{ModRaceMarkers.Count} kept, {objects} objects, {boosts} boosts of ours");
            return wrong.Count == 0 ? null : string.Join(", ", wrong.ToArray());
        }

        private IEnumerator GlPack(HashSet<int> missions)
        {
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "WobblyScript"))
            {
                Check("gamelooks G9: WobblyScript is in the plugins", false, "this run is meant to have it");
                yield break;
            }
            var records = new StringBuilder();
            GlRecord(records, "gp-a", Shapes.MarkerBox, GlAt(-51f, 0f), "green", label: "gA");
            GlRecord(records, "gp-b", Shapes.MarkerBox, GlAt(-17f, 0f), "ring", label: "gB");
            GlRecord(records, "gp-c", Shapes.MarkerBox, GlAt(17f, 0f), null, label: "gC");
            LkLine(records, "gp-d", Shapes.MarkerRound, GlAt(51f, 0f) + Vector3.up * 0.02f, new Vector3(3f, 2f, 3f), LkLookAs("beam", "orange"), "gD");
            var h = new Hearing { Manifest = GlManifest, Main = GlMain };
            var h2 = (WorldSetting<string>)null;
            try
            {
                yield return HearStart("gamelooks G9", records, who => true, h);
                if (!h.Ok || !h.Pack) yield break;
                var p = Player(0);
                var wsAssembly = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "WobblyScript");
                h2 = (WorldSetting<string>)ScriptMember(ScriptMember(wsAssembly.GetType("WobblyScript.WobblyScriptPlugin", true), "Instance"), "ModeSetting");
                var all = new[] { "gA", "gB", "gC", "gD" };
                var ids = new[] { "gp-a", "gp-b", "gp-c", "gp-d" };
                yield return RunaWait(() => GlMapOnly(p, missions) == null, 15f, "gamelooks G9: the map's looks", new Outcome());
                SkSays("gamelooks G9: before the script, the map's looks", GlMapOnly(p, missions));

                yield return GlShow(h, p, "gamelooks G9, red", "show", "red", all);
                SkSays("gamelooks G9: red on all four, no ring and none of ours", GameLooksRules.Every(4, ids.Select(id =>
                    GlSeen(id, p) == "red" && GlMarker(id)?.Kind == ModRaceMarkerKind.Column && !GlOurs(id) ? null
                        : $"{id}: sees {GlSeen(id, p)}, {GlMarker(id)?.Kind}, ours {GlOurs(id)}").ToList()), GlCounts());
                yield return GlShow(h, p, "gamelooks G9, hidden", "show", "hidden", all);
                Check("gamelooks G9: hidden, the race ring is back", SharedLook.Stands("gp-b") && GlMarker("gp-b")?.Kind == ModRaceMarkerKind.Ring,
                    $"{GlMarker("gp-b")?.Kind}");
                SkSays("gamelooks G9: hidden, nothing on the other three, ours neither", GameLooksRules.Every(3, new[] { "gp-a", "gp-c", "gp-d" }.Select(id =>
                    GlSeen(id, p) == null && !GlOurs(id) ? null : $"{id}: sees {GlSeen(id, p)}, ours {GlOurs(id)}").ToList()));

                // G10: a second player on this PC.
                var players = new List<ModPlayer>();
                yield return RunbPlayers(2, GlAt(-51f, -30f), players);
                if (players.Count < 2) { Check("gamelooks G10: a second player joins", false); yield break; }
                var p1 = players[0];
                var p2 = players[1];
                yield return GlPlay(p1, "gamelooks G10");
                yield return GlPlay(p2, "gamelooks G10, player 2");
                yield return GlShow(h, p1, "gamelooks G10, everybody", "show", "red", "gA");
                yield return GlShow(h, p1, "gamelooks G10, player 1", "mine", "green", "gA");
                yield return GlShow(h, p2, "gamelooks G10, player 2", "mine", "finish", "gA");
                Check("gamelooks G10: each player sees their own", GlSeen("gp-a", p1) == "green" && GlSeen("gp-a", p2) == "finish",
                    $"player 1 {GlSeen("gp-a", p1)}, player 2 {GlSeen("gp-a", p2)}");
                var column = GlAt(-51f, 0f);
                yield return StandUp((PlayerController)p1.GameController, GlAt(-53f, -35f), column + Vector3.up * 8f);
                yield return StandUp((PlayerController)p2.GameController, GlAt(-49f, -35f), column + Vector3.up * 8f);
                yield return Wait(3f);
                yield return Shot("rund-gl-4-split");
                yield return GlShow(h, p2, "gamelooks G10, player 2 back", "mine", "nil", "gA");
                Check("gamelooks G10: then theirs is everybody's", GlSeen("gp-a", p2) == "red" && GlSeen("gp-a", p1) == "green",
                    $"player 1 {GlSeen("gp-a", p1)}, player 2 {GlSeen("gp-a", p2)}");

                // G11: Build Mode shows the map's.
                yield return GlShow(h, p2, "gamelooks G11", "mine", "finish", "gA");
                BuildMode.Start(p1);
                yield return Wait(4f);
                Check("gamelooks G11: in Build Mode, the map's looks", BuildMode.AnyBuilding && GlSeen("gp-a", p1) == "green" && GlSeen("gp-a", p2) == "green"
                    && GlMarker("gp-b")?.Kind == ModRaceMarkerKind.Ring, $"building {BuildMode.AnyBuilding}, player 1 {GlSeen("gp-a", p1)}, player 2 {GlSeen("gp-a", p2)}");
                yield return Shot("rund-gl-4-build");
                yield return GlPlay(p1, "gamelooks G11, leaving");
                yield return Wait(4f);
                Check("gamelooks G11: out again, the script's", GlSeen("gp-a", p1) == "green" && GlSeen("gp-a", p2) == "finish",
                    $"player 1 {GlSeen("gp-a", p1)}, player 2 {GlSeen("gp-a", p2)}");
                yield return Shot("rund-gl-4-play");

                // G14: player 2 leaves with a look of their own.
                yield return DropJoinedPlayers();
                yield return Wait(4f);
                Check("gamelooks G14: player 2 left, player 1's look stays", Net.LocalPlayers.Count() == 1 && GlSeen("gp-a", Player(0)) == "green", $"{Net.LocalPlayers.Count()} players, sees {GlSeen("gp-a", Player(0))}");

                // G13: the mode stops, and one that fails as it starts.
                p = Player(0);
                yield return GlShow(h, p, "gamelooks G13", "show", "red", all);
                int shown = ModRaceMarkers.Count;
                h2.Value = "none";
                yield return RunaWait(() => GlMapOnly(p, missions) == null, 5f, "gamelooks G13: stopped", new Outcome());
                SkSays("gamelooks G13: the mode stopped, only the map's looks", GlMapOnly(p, missions));
                SkSays("gamelooks G13: what only the script wanted is gone", GameLooksRules.Left(shown, ModRaceMarkers.Count, 2), $"{shown} then {ModRaceMarkers.Count}");

                int mark = h.Said.Count;
                h2.Value = HearId + ":bad";
                var said = new Outcome();
                yield return RunaWait(() => h.Said.Skip(mark).Contains("bad|shown"), 10f, "gamelooks G13: the failing mode", said);
                SkSays("gamelooks G13: the failing mode showed two looks first", said.Ok ? GameLooksRules.Answers(GlAnswers(h, mark), 2, 2) : "it didn't start");
                yield return Wait(5f);
                SkSays("gamelooks G13: failed at its start, only the map's looks", GlMapOnly(p, missions));
            }
            finally
            {
                h.Stop();
            }
        }

        // ------------------------------------------------------------------ G12

        private IEnumerator GlForty()
        {
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "WobblyScript")) yield break;
            var records = new StringBuilder();
            for (int i = 0; i < 40; i++)
                GlRecord(records, "gl-m" + (i + 1), Shapes.MarkerBox, GlAt((i % 8 - 3.5f) * 6f, i / 8 * 6f), null, label: "M" + (i + 1));
            var h = new Hearing { Manifest = GlManifest, Main = GlMain };
            try
            {
                yield return HearStart("gamelooks G12", records, who => true, h);
                if (!h.Ok || !h.Pack) yield break;
                var p = Player(0);
                int from = h.Said.Count;
                bool took = GlSay(p, "cycle", "40");
                yield return RunaWait(() => h.Said.Skip(from).Contains("done|cycle"), 60f, "gamelooks G12: the forty", new Outcome());
                SkSays("gamelooks G12: 40 markers, green then hidden, always true", took ? GameLooksRules.Answers(GlAnswers(h, from), 80, 80) : "the command wasn't taken", GlCounts());
                yield return Wait(3f);
                from = h.Said.Count;
                took = GlSay(p, "burst", "33");
                yield return RunaWait(() => h.Said.Skip(from).Contains("done|burst"), 30f, "gamelooks G12: the 33", new Outcome());
                SkSays("gamelooks G12: 33 green at once, the 33rd says too many", took ? GameLooksRules.Answers(GlAnswers(h, from), 33, 32) : "the command wasn't taken", GlCounts());
                yield return Wait(8f);
                SkSays("gamelooks G12: the 32 are seen", GameLooksRules.Every(32, Enumerable.Range(1, 32)
                    .Select(i => GlSeen("gl-m" + i, p) == "green" ? null : $"M{i} {GlSeen("gl-m" + i, p)}").ToList()), GlCounts());
            }
            finally
            {
                h.Stop();
            }
        }

        // ------------------------------------------------------------------ G16: driving through

        // Road A: 210 m straight, level.
        private static readonly Vector3 GlRoad = new Vector3(-1115.3f, 56.4f, 473.0f), GlRoadFar = new Vector3(-1114.7f, 56.4f, 683.0f);

        private IEnumerator GlDrives()
        {
            var u = Flat2D(GlRoadFar - GlRoad).normalized;
            var side = Vector3.Cross(Vector3.up, u);
            var marker = GlRoad + u * 30f;
            var loaders = new List<GameObject>();
            var harmony = new Harmony("cwan.buildmodeselftest.gamelooks");
            var traffic = Object.FindObjectOfType<TrafficManager>();
            try
            {
                foreach (float d in new[] { 0f, 70f, 140f, 180f })
                {
                    var l = new GameObject("ST gamelooks loader");
                    l.transform.position = new Vector3((GlRoad + u * d).x, 0f, (GlRoad + u * d).z);
                    l.AddComponent<WorldKeepChunkLoadedLock>();
                    loaders.Add(l);
                }
                var beside = marker + u * 60f + side * 14f;
                var there = new Outcome();
                yield return Travel(beside.x, beside.z, () => Ground(beside.x, beside.z), there);
                if (!there.Ok) { Check("gamelooks G16: the road is reached", false, there.Detail); yield break; }
                yield return Wait(5f);
                // Takes the cars of the game's traffic that drive now away, too.
                Check("gamelooks G16: the traffic is off", traffic != null);
                if (traffic != null) traffic.SetTrafficEnabled(false);
                harmony.Patch(AccessTools.Method(typeof(PlayerVehicleRoadMovement), "SimulateVehicleInput"),
                    prefix: new HarmonyMethod(typeof(SelfTest), nameof(RaceInput)));
                marker = OnGround(marker);

                var passes = new Dictionary<string, List<GameLooksRules.Pass>>();
                foreach (var kind in new[] { "empty", "column", "ring" })
                {
                    var records = new StringBuilder();
                    if (kind == "empty") GlRecord(records, "gl-road-none", Shapes.MarkerBox, OnGround(marker + side * 30f), null);
                    else GlRecord(records, "gl-road", Shapes.MarkerBox, marker, kind == "column" ? "green" : "ring", new Vector3(4f, 3f, 4f));
                    var ready = new Outcome();
                    yield return RundPlant("gamelooks G16, " + kind, records, ready);
                    if (!ready.Ok) yield break;
                    yield return GlPlay(Player(0), "gamelooks G16, " + kind);
                    if (kind != "empty") yield return GlStand($"gamelooks G16: the {kind} stands on the road", new[] { ("gl-road", kind == "column" ? "green" : "ring") }, 20f);
                    var got = passes[kind] = new List<GameLooksRules.Pass>();
                    for (int i = 1; i <= 5 && got.Count(x => x.Reached) < GameLooksRules.Passes; i++)
                        yield return GlDrive(kind + i, marker, u, got);
                }
                SkSays("gamelooks G16: through the column, no slowing and no push", GameLooksRules.Drive(passes["empty"], passes["column"]));
                SkSays("gamelooks G16: through the race ring, no slowing and no push", GameLooksRules.Drive(passes["empty"], passes["ring"]));
            }
            finally
            {
                _raceDriven = null;
                harmony.UnpatchSelf();
                if (traffic != null) traffic.SetTrafficEnabled(true);
                foreach (var l in loaders) Object.Destroy(l);
            }
        }

        private IEnumerator GlDrive(string label, Vector3 marker, Vector3 u, List<GameLooksRules.Pass> into)
        {
            var got = new List<GameObject>();
            var start = OnGround(marker + u * 120f);
            yield return StandUp(LocalPc(), OnGround(start + Vector3.Cross(Vector3.up, u) * 5f), start);
            yield return RaceCar("gamelooks G16 " + label, start + Vector3.up * 0.4f, Quaternion.LookRotation(-u), got);
            if (got[0] == null) yield break;
            yield return Wait(1.5f);
            var sat = new Outcome();
            yield return RaceSit("gamelooks G16 " + label, got[0], sat);
            if (!sat.Ok) { RundDestroyQuiet("race"); yield break; }
            var car = got[0];
            var body = car.GetComponent<Rigidbody>();
            MarkerWatch.Teleported(LocalPc().GetPlayerCharacter().GetInstanceID());
            yield return Wait(2f);
            var steps = new List<GameLooksRules.Step>();
            body.velocity = -u * 20f;
            _raceAccel = 1f;
            _raceSteer = 0f;
            _raceDriven = car;
            float t0 = Time.time;
            while (car != null && Time.time - t0 < 12f)
            {
                float along = Vector3.Dot(car.transform.position - marker, u), speed = Flat2D(body.velocity).magnitude;
                var aim = marker + u * (along - 20f);
                _raceSteer = Mathf.Clamp(Vector3.SignedAngle(Flat2D(car.transform.forward), Flat2D(aim - car.transform.position), Vector3.up) / 25f, -1f, 1f);
                steps.Add(new GameLooksRules.Step { Along = along, Speed = speed, Yaw = car.transform.eulerAngles.y });
                if (along <= -15f || Time.time - t0 > 3f && speed < 3f) break;
                yield return new WaitForFixedUpdate();
            }
            _raceDriven = null;
            var pass = GameLooksRules.Judge(steps);
            into.Add(pass);
            Info($"[rund] gamelooks G16 {label}: {pass}; {steps.Count} steps, ended {(steps.Count == 0 ? 0f : steps[steps.Count - 1].Along):F1} m before the marker");
            if (!pass.Reached && car != null)
            {
                RaceAround(car);
                yield return Shot("rund-gl-16-stopped-" + label);
            }
            if (car != null) body.velocity = Vector3.zero;
            LocalPc().GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            RundDestroyQuiet("race");
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ G15

        private IEnumerator GlEmptied(HashSet<int> missions, SvValues before)
        {
            var p = Player(0);
            // The drives were far from the field.
            var there = new Outcome();
            yield return Travel(_field.x, _field.z, () => _field, there);
            Check("gamelooks G15: back at the field", there.Ok, there.Detail);
            yield return Wait(5f);
            var ready = new Outcome();
            yield return RundPlant("gamelooks G15", GlSetRecords(), ready);
            if (!ready.Ok) yield break;
            yield return GlPlay(p, "gamelooks G15");
            yield return GlStand("gamelooks G15: they stand before it is emptied", GlSet, 30f);
            int kept = ModRaceMarkers.Count, jobs = GlNew<RaceJobMission>(missions);
            var rings = new[] { "gl-r-box", "gl-r-round", "gl-r-ring" }
                .Select(id => GlObject(id) is HawkNetworkBehaviour nb ? nb.GetComponentInChildren<RaceJobSpeedBoost>(true) : null)
                .Where(b => b != null).ToList();
            Check("gamelooks G15: the map is emptied", UseFile(RundBaseText()));
            yield return Wait(8f);
            SkSays("gamelooks G15: no marker is kept", GameLooksRules.Left(kept, ModRaceMarkers.Count, 0), $"{kept} before");
            SkSays("gamelooks G15: no race object of ours is left", GameLooksRules.Left(jobs, GlNew<RaceJobMission>(missions), 0), $"{jobs} before");
            var paths = GlBoostPaths();
            SkSays("gamelooks G15: no speed boost of ours is left", GameLooksRules.Boosts(rings.Count, rings.Count(b => b == null), paths),
                $"{paths.Count(path => path.Contains(GameLooksRules.GamesBoosts))} of the game's own");
            var after = SvValuesNow();
            Check("gamelooks G15: money and missions as before", before.Money != null && after.Money == before.Money && after.Missions == before.Missions
                && after.Job == before.Job, $"money {before.Money} then {after.Money}, missions {before.Missions} then {after.Missions}, job {before.Job} then {after.Job}");
        }
    }
}
