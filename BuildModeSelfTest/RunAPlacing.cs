// Run A sections 5 to 9: placing from the menu, the calls placing relies on, World 5's map file, away and back, and the
// toolkit's icon grid with the menu in split screen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // The file's line of each record placed in section 5, by its id.
        private readonly Dictionary<string, string> _runaLines = new Dictionary<string, string>();

        /// <summary>The store's records as MapOverlay reads them; none while it has no text.</summary>
        private List<MapItem> RunaRecords()
        {
            var text = _store.Text ?? "";
            return text.Length == 0 ? new List<MapItem>() : MapFile.Parse(text).Items.ToList();
        }

        private MapItem RunaItem(string id) => RunaRecords().FirstOrDefault(r => r.Id == id);

        // The record's own line: in the file the last one carries the footer, so a line of the text won't do.
        private string RunaRecord(string id) => RunaItem(id)?.Line.Trim().TrimEnd(',') ?? "";

        // Picked in the open menu, then until it's carried.
        private IEnumerator RunaPick(ModPlayer p, CatalogueItem item, float wait = 22f)
        {
            yield return Tap(p, MenuKeys.Open);
            yield return RunaWait(() => KitProbe.Window(p)?.Title == BuildMenu.Title, 5f, "the Build menu for " + item.Name);
            if (KitProbe.Window(p)?.Title != BuildMenu.Title) { Info($"[runa] no Build menu for {item.Name}: {RundWhy(p)}"); yield break; }
            KitProbe.Window(p).TabId = item.Tab;
            yield return Wait(0.5f);
            if (!KitProbe.Press(p, item.Name)) { Info($"[runa] {item.Name}: no cell to press"); KitProbe.Window(p)?.Close(); yield break; }
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, wait, item.Name + " to arrive");
            var o = BuildMode.HeldBy(p);
            if (o != null) Info($"[runa] {item.Name} arrived {Vector3.Distance(CameraAt(p), o.GameObject.transform.position):F1} m from the camera, size {item.Size:F1}");
        }

        private IEnumerator RunaPlacing()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            _runaLines.Clear();
            BuildMode.NoAgain = true;
            // One of each group in turn, until 40.
            var groups = RunaItems().Where(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 3f && ModWorldObjects.IsKnown(i.Key)).GroupBy(i => i.Group).Select(g => g.ToList()).ToList();
            var chosen = new List<CatalogueItem>();
            for (int round = 0; chosen.Count < 40 && round < 40; round++)
                foreach (var g in groups)
                    if (round < g.Count && chosen.Count < 40) chosen.Add(g[round]);
            var bad = new List<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (var log = new LogCapture(true))
            {
                for (int i = 0; i < chosen.Count && watch.Elapsed.TotalSeconds < 300 && _catStop == null; i++)
                {
                    var before = new HashSet<string>(NewRecords().Select(c => c.Id));
                    yield return RunaPick(p, chosen[i]);
                    var o = BuildMode.HeldBy(p);
                    if (o == null) { bad.Add(chosen[i].Name + " didn't arrive"); continue; }
                    yield return PutNew(p, OnGround(_field + new Vector3((i % 8 - 3.5f) * 3f, 0f, 4f + i / 8 * 3f)));
                    var added = NewRecords().FirstOrDefault(c => !before.Contains(c.Id));
                    if (added == null) { bad.Add($"{chosen[i].Name} not put down ('{NotifyText(LocalPc(), "Upper center")}')"); yield return Tap(p, ModFlyButton.Back); }
                    else { _runaPlaced[added.Id] = chosen[i].Key; }
                    if (i % 10 == 9) CatUnchanged($"placing {i + 1}");
                }
                var errors = log.Lines.Where(l => l.Contains("Exception")).ToList();
                RunaValue("placed", _runaPlaced.Count, "40");
                RunaValue("exception lines while placing", errors.Count, "0 from our code");
                foreach (var line in errors.Take(10)) Info("[runa] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                Check("runa placing: no exception from our code", !errors.Any(l => l.Contains("BuildModeMod.") || l.Contains("MapOverlay.")), $"{errors.Count} lines");
            }
            RunaClean("taken from the menu");
            _store.Flush();
            foreach (var id in _runaPlaced.Keys) _runaLines[id] = RunaRecord(id);
            Check("runa placing: 40 loose objects are picked and put down", _runaPlaced.Count == 40, $"{_runaPlaced.Count}: {string.Join("; ", bad.ToArray())}");
            yield return Look("runa", _field + new Vector3(0f, 18f, -6f), _field + new Vector3(0f, 0f, 11f), 1f);
            yield return Shot("runa-placed");
            _probeCamera?.Stop();
            _probeCamera = null;
            yield return OverField(_field, at);
            if (!at.Ok) yield break;

            // ---- the same again after a put-down, and B stops ----
            BuildMode.NoAgain = false;
            var side = _field + new Vector3(-10f, 0f, 2f);
            var couch = RunaItems().First(i => i.Key == RundBenchSofa && Colours.Parts(i.Key) == 2 && ModWorldObjects.IsKnown(i.Key));
            yield return RunaPick(p, couch);
            var first = BuildMode.HeldBy(p);
            if (first == null) Check("runa again: a couch is carried", false);
            else
            {
                bool set = Overlay.SetColour(first, 1, "red") & Overlay.SetColour(first, 2, "blue");
                yield return PutNew(p, OnGround(side));
                yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject n && n != first, 22f, "the same again");
                var again = BuildMode.HeldBy(p);
                var look = again != null ? Overlay.LookOf(again) : null;
                Check("runa again: after a put-down the same comes again in the same colours",
                    set && again != null && again.Origin.PrefabId == couch.Key && look?.Colour == "red" && look?.Colour2 == "blue",
                    $"set {set}, held {Named(again)}, colours {look?.Colour}/{look?.Colour2}");
                yield return Wait(1f);
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
                Check("runa again: B stops it", BuildMode.HeldBy(p) == null && Flying(p), Named(BuildMode.HeldBy(p)));

                // ---- "Another one" on the couch in two colours ----
                yield return RunaAnother(p, first, couch.Key, "red", "blue", "a couch in two colours");
            }

            // ---- Back while one is on its way ----
            var never = RunaItems().Last(i => i.Kind == 'L' && !i.Unsafe && ModWorldObjects.IsKnown(i.Key) && chosen.All(c => c.Key != i.Key));
            yield return Wait(1f);
            BuildMode.Take(p, never.Key);
            KitProbe.FlyPress(p, ModFlyButton.Back);
            yield return Wait(8f);
            Check("runa back: Back stops one on its way and stays flying", BuildMode.HeldBy(p) == null && Flying(p) && NewOf(never.Key) == null,
                $"held {Named(BuildMode.HeldBy(p))}, flying {Flying(p)}");

            // ---- "Another one" on a red wall ----
            BuildMode.NoAgain = true;
            var under = new List<ModWorldObject>();
            var by = _field + new Vector3(12f, 0f, 4f);
            yield return RunFloor(p, by, under);
            BuildMode.TakeShape(p, "wall");
            yield return Wait(0.5f);
            var wall = BuildMode.HeldBy(p);
            if (wall == null)
            {
                Check("runa another: a wall is carried", false);
                yield return RunFloorAway(under);
            }
            else
            {
                bool red = Overlay.SetColour(wall, 1, "red");
                yield return PutNew(p, RunEdge(under, by));
                yield return RunFloorAway(under);
                if (!red || BuildMode.HeldBy(p) != null) Check("runa another: a red wall is put down", false, $"red {red}, held {Named(BuildMode.HeldBy(p))}");
                else yield return RunaAnother(p, wall, Overlay.CopyKey(wall), "red", null, "a red wall");
            }
            CatUnchanged("placing");

            yield return Guard("runa: a mission spot", NewOnSpot(), 150f);
        }

        // A wall or a roof can't be put down away from a slot: the older parts put a floor down first, aim the wall at one
        // of its edges, and delete the floor again, so their records and pieces are what they were.

        /// <summary>A floor put down by hand at the spot; nothing in <paramref name="floor"/> when that failed.</summary>
        private IEnumerator RunFloor(ModPlayer p, Vector3 spot, List<ModWorldObject> floor)
        {
            var before = RunaIds();
            bool again = BuildMode.NoAgain;
            BuildMode.NoAgain = true;
            BuildMode.TakeShape(p, "floor");
            yield return Wait(0.5f);
            if (BuildMode.HeldBy(p) != null) yield return PutNew(p, OnGround(spot));
            yield return Wait(0.5f);
            BuildMode.NoAgain = again;
            floor.AddRange(RunaIds().Where(id => !before.Contains(id)).Select(id => RunaBuilt().Get(id)).Where(o => o != null && o.IsValid));
            if (floor.Count == 0) Check("a floor is put down for a wall to stand on", false, $"held {Named(BuildMode.HeldBy(p))}");
        }

        /// <summary>Where to look so that a wall goes into the floor's edge towards its front; the spot itself without one.</summary>
        private static Vector3 RunEdge(List<ModWorldObject> floor, Vector3 spot)
        {
            if (floor.Count == 0) return OnGround(spot);
            var t = floor[0].GameObject.transform;
            return t.position + t.rotation * Vector3.forward * 2f + Vector3.up;
        }

        private IEnumerator RunFloorAway(List<ModWorldObject> floor)
        {
            foreach (var o in floor) Check("the floor under the wall is deleted again", o.IsValid && Overlay.Delete(o));
            yield return Wait(0.5f);
        }

        private IEnumerator RunaAnother(ModPlayer p, ModWorldObject piece, string key, string colour, string colour2, string what, string shot = null)
        {
            yield return Wait(1f);
            if (piece == null || !piece.IsValid) { Check($"runa another: {what} is still there to copy", false, "it's gone"); yield break; }
            var size = piece.IsPlain ? Overlay.ShapeSize(piece) : null;
            yield return LookAt(p, Box(piece.GameObject).center);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 22f, "another one of " + what);
            var copy = BuildMode.HeldBy(p);
            var look = copy != null ? Overlay.LookOf(copy) : null;
            Check($"runa another: 'Another one' takes {what} in its colours",
                copy != null && copy != piece && Overlay.CopyKey(copy) == key && look?.Colour == colour && (colour2 == null || look?.Colour2 == colour2),
                $"held {Named(copy)}, colours {look?.Colour}/{look?.Colour2}");
            if (size != null && copy != null)
                Check($"runa another: the copy of {what} has its size", (Overlay.ShapeSize(copy) ?? new float[0]).SequenceEqual(size),
                    $"{string.Join("x", (Overlay.ShapeSize(copy) ?? new float[0]).Select(v => v.ToString()).ToArray())} for {string.Join("x", size.Select(v => v.ToString()).ToArray())}");
            yield return Wait(1f);
            if (copy != null)
            {
                Check($"runa another: one press takes one copy of {what} and doesn't turn it",
                    BuildMode.HeldBy(p) == copy && Mathf.Abs(BuildMode.HandTurnOf(p)) < 0.1f, $"held {Named(BuildMode.HeldBy(p))}, turned by hand {BuildMode.HandTurnOf(p):F1}");
                RunaClean("copied: " + what);
                if (shot != null) yield return Shot(shot);
            }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // ------------------------------------------------------------------ 6. the calls placing relies on

        private IEnumerator RunaForSlice4()
        {
            var at = new Outcome();
            yield return GoHome(at);
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
            var couch = Couch();
            if (couch == null) { Check("runa slice 4: the couch is there", false, at.Detail); yield break; }
            var shift = FreeShift(couch.GameObject, 1f);
            if (shift == null) { Check("runa slice 4: room to move the couch 1 m", false); yield break; }
            var pos = couch.GameObject.transform.position + shift.Value;
            var rot = couch.GameObject.transform.rotation;
            var answers = new List<ModRespawnResult>();
            bool held = couch.Hold();
            Overlay.Move(couch, pos, rot, answers.Add);
            yield return RunaWait(() => answers.Count == 1, 10f, "the move's answer");
            bool red = Overlay.SetColour(couch, 1, "red");
            yield return Wait(1f);
            pos = couch.GameObject.transform.position;
            bool deleted = Overlay.Delete(couch);
            yield return Wait(2f);
            var change = Overlay.Changes.FirstOrDefault(c => c.Deleted && !c.Placed);
            Check("runa slice 4: moved, coloured and deleted", held && red && deleted && change != null && Couch() == null,
                $"held {held}, red {red}, deleted {deleted}, {Statuses()}");
            if (change == null) yield break;
            Overlay.Restore(change);
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the restored couch");
            var back = Couch();
            if (back == null) { Check("runa slice 4: the couch is respawned at its origin", false, Statuses()); yield break; }
            yield return Wait(1f);
            held = back.Hold();
            answers.Clear();
            Overlay.Move(back, pos, rot, answers.Add);
            yield return RunaWait(() => answers.Count == 1, 10f, "the second move's answer");
            red = Overlay.SetColour(back, 1, "red");
            yield return Wait(1f);
            float off = Vector3.Distance(back.GameObject.transform.position, pos);
            RunaValue("respawned couch off m", off.ToString("F3"), "0.05");
            Check("runa slice 4: respawn, hold, put down and colour give the same pose within 5 cm",
                held && red && off <= 0.05f && Quaternion.Angle(back.GameObject.transform.rotation, rot) <= 1f, $"held {held}, red {red}, {off:F3} m off");
            CatUnchanged("the couch");

            // ---- one of ours deleted, and its old line written back ----
            var chair = RunaSafe("chair");
            yield return RunaWait(() => NewOnes().Count == 0, 40f, "no piece of ours left in the world");
            var spot = LocalPc().GetPlayerTransform().position + new Vector3(1.5f, 0.3f, 1.5f);
            var line = new StringBuilder(RunaLine("st-written-back", chair.Key, chair.Name, spot));
            UseFile(WithRecords(CleanText(), line));
            yield return RunaWait(() => NewOf(chair.Key) != null, 10f, "the chair's record");
            var record = NewRecords().FirstOrDefault(c => c.Id == "st-written-back");
            if (record == null || NewOf(chair.Key) == null) { Check("runa written back: a chair of ours is there", false, NewState()); yield break; }
            Overlay.Delete(record);
            yield return RunaWait(() => NewOf(chair.Key) == null, 10f, "the chair to go");
            _store.Flush();
            float t0 = Time.realtimeSinceStartup;
            UseFile(WithRecords(CleanText(), line));
            var again = new Outcome();
            yield return RunaWait(() => NewOf(chair.Key) != null, 5f, "the chair to come back", again);
            RunaValue("written back after s", (Time.realtimeSinceStartup - t0).ToString("F2"), "5");
            Check("runa written back: the deleted one is there again within 5 s", again.Ok, NewState());
            foreach (var c in NewRecords().Where(c => c.Id == "st-written-back")) Overlay.Delete(c);
            yield return Wait(2f);
        }

        // ------------------------------------------------------------------ 7. World 5's map file, in this world

        private IEnumerator RunaWorld5()
        {
            string text;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuildModeSelfTest.world5.wobblymap"))
            {
                if (stream == null) { Check("runa world 5: the file is in this build", false); yield break; }
                text = new StreamReader(stream).ReadToEnd();
            }
            var items = text.Substring(text.IndexOf('[') + 1, text.LastIndexOf(']') - text.IndexOf('[') - 1).Trim();
            var ids = Regex.Matches(items, "\"id\"\\s*:\\s*\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            var at = new Outcome();
            yield return GoHome(at);
            yield return RunaWait(() => NewOnes().Count == 0, 40f, "no piece of ours left in the world");
            int before = Overlay.Changes.Count;
            Check("runa world 5: its records are written", UseFile(WithRecords(CleanText(), new StringBuilder(items))));
            yield return Wait(20f);
            var theirs = Overlay.Changes.Where(c => ids.Contains(c.Id)).ToList();
            RunaValue("world 5 records listed", theirs.Count, ids.Count.ToString());
            Info($"[runa] world 5: {string.Join(", ", theirs.Select(c => $"{c.Name} {c.Status}").ToArray())}; {before} changes before");
            Check("runa world 5: all are listed, none unknown, those near come",
                theirs.Count == ids.Count && theirs.All(c => c.Status != OverlayStatus.NotFound && c.Status != OverlayStatus.Failed && c.Status != OverlayStatus.Waiting)
                    && theirs.Any(c => c.Status == OverlayStatus.Applied), $"{theirs.Count} of {ids.Count}");
            RunaClean("brought in from World 5's file");
            yield return Shot("runa-world5");
        }

        // ------------------------------------------------------------------ 8. away and back, save and reload

        private IEnumerator RunaNear(string when)
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => _runaPlaced.Values.GroupBy(k => k).All(g => NewOnes().Count(o => o.Origin.PrefabId == g.Key) >= g.Count()), 45f, "the placed ones " + when);
            _store.Flush();
            var records = new HashSet<string>(NewRecords().Select(c => c.Id));
            var lost = _runaPlaced.Keys.Where(id => !records.Contains(id)).ToList();
            var other = _runaLines.Where(l => RunaRecord(l.Key) != l.Value).Select(l => l.Key).ToList();
            int missing = _runaPlaced.Values.GroupBy(k => k).Sum(g => Math.Max(0, g.Count() - NewOnes().Count(o => o.Origin.PrefabId == g.Key)));
            Check($"runa away: all {_runaPlaced.Count} placed are there {when}, with the same record lines", lost.Count == 0 && other.Count == 0 && missing == 0,
                $"{lost.Count} records lost, {other.Count} changed, {missing} objects missing");
        }

        private IEnumerator RunaAway()
        {
            var at = new Outcome();
            yield return GoHome(at);   // more than 1,000 m from the field
            if (!at.Ok) { Check("runa away: the couch house is reached", false, at.Detail); yield break; }
            yield return RunaWait(() => _runaPlaced.Values.All(k => NewOf(k) == null), 40f, "the field to unload");
            yield return RunaNear("after going away and back");
            CatUnchanged("away and back");
            yield return CatReload();
            yield return RunaNear("after a save and reload");
        }

        // ------------------------------------------------------------------ 9. last, because it adds players

        private IEnumerator RunaSplit()
        {
            yield return RunaToolkit("IconGridChecks");
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            KitProbe.Window(Player(0))?.Close();
            BuildMode.NoMenuAtStart = false;
            foreach (int players in new[] { 2, 4 })
            {
                while (LocalPcs().Count < players)
                {
                    var joined = new Outcome();
                    yield return JoinLocalPlayer(joined);
                    if (!joined.Ok) { Check($"runa split: {players} players", false, "no player joined"); yield break; }
                }
                yield return Wait(3f);
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.Start(p);
                yield return RunaWait(() => Net.LocalPlayers.All(p => KitProbe.Window(p)?.Title == BuildMenu.Title), 15f, $"{players} Build menus");
                yield return Wait(5f);
                Check($"runa split: the Build menu opens for {players} players", Net.LocalPlayers.Count(p => KitProbe.Window(p)?.Title == BuildMenu.Title) == players);
                yield return Shot($"runa-split{players}-menu");
                foreach (var p in Net.LocalPlayers.ToList()) KitProbe.Window(p)?.Close();
                yield return Wait(2f);
                if (players == 4)
                    foreach (var p in Net.LocalPlayers.ToList())
                    {
                        string hints = KitProbe.FlyHints(p) ?? "";
                        var m = Regex.Match(hints, @"left (-?[\d.]+), minimap (-?[\d.]+)");
                        bool fit = m.Success && float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
                            >= float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                        Check($"runa split: player {p.LocalIndex + 1}'s hints fit beside the minimap", fit, hints);
                    }
                yield return Shot($"runa-split{players}-hints");
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
            }
        }
    }
}
