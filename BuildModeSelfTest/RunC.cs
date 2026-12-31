// Run C, its own launch (Only = runc), in a world the run makes new and behind the spawn gate
// (RunWords: every word that starts with "run"). Section 1 is the loop: every vehicle of the menu made once through
// Overlay, let settle, painted, sat in and removed. Sections 2 to 8 are in RunCLife.cs. Its lines are in runc-loop.txt beside the shots, as Run B's, so
// the launch script can start again after a crash; every start is a launch of its own, with a new world and mark.
// A shorter run names its parts after "runc": s:N (sections; 1 is the loop, 12 is B2's colours, which only runs when
// named), loop:Name and drive:Name (only these vehicles in sections 1 and 2; dashes for the spaces).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RuncBatch = 4;
        private const float RuncAlone = 15f, RuncMinutes = 25f, RuncRest = 8f, RuncOff = 1.5f, RuncAtSpot = 11f;
        private const string RuncPaint = "#2db767";
        private readonly List<string> _runcNotes = new List<string>();

        private string[] RuncNamed(string prefix) =>
            Words.Where(w => w.StartsWith(prefix, StringComparison.Ordinal)).Select(w => w.Substring(prefix.Length)).ToArray();

        private static string RuncWord(string name) => name.Replace(' ', '-');

        private bool RuncSectionAsked(int n)
        {
            var named = RuncNamed("s:");
            return named.Length == 0 ? n != 12 : named.Contains(n.ToString());
        }

        private bool RuncVehicleAsked(string prefix, string name)
        {
            var named = RuncNamed(prefix);
            return named.Length == 0 || named.Contains(RuncWord(name));
        }

        /// <summary>The words that name nothing: a typing mistake would else leave its part out without a sound.</summary>
        private string[] RuncUnknownWords()
        {
            var vehicles = Catalogue.All.Where(p => p.Id == Catalogue.Game).SelectMany(p => p.Items)
                .Where(i => i.Kind == 'V').Select(i => RuncWord(i.Name)).ToList();
            return Words.Where(w => w.Length > 0 && w != "runc"
                && !(w.StartsWith("s:", StringComparison.Ordinal) && int.TryParse(w.Substring(2), out int n) && n >= 1 && n <= 12)
                && !(w.StartsWith("loop:", StringComparison.Ordinal) && vehicles.Contains(w.Substring(5)))
                && !(w.StartsWith("drive:", StringComparison.Ordinal) && RuncDriven10.Any(d => RuncWord(d.name) == w.Substring(6)))).ToArray();
        }

        private IEnumerator RunC()
        {
            if (!Auto.Value) { Info("[runc] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("runc")) yield break;
            var unknown = RuncUnknownWords();
            if (unknown.Length > 0) { Check("runc: every word names a section or a vehicle", false, string.Join(" ", unknown)); yield break; }
            _loopName = "runc";
            BuildMode.NoMenuAtStart = true;
            _runaPlaced.Clear();
            yield return RunaTimed(0, "start", RunaStart(false), 240f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("runc: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            using (var log = new LogCapture(true))
            {
                if (RuncSectionAsked(1))
                {
                    var run = new LoopRun { Log = log };
                    var harmony = new Harmony("cwan.buildmodeselftest.runccost");
                    try
                    {
                        var feature = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true);
                        RunbTime(harmony, feature, "MakeCopy", nameof(LoopCopied));
                        RunbTime(harmony, feature, "MakeReal", nameof(LoopMadeReal));
                        yield return RunaTimed(1, "loop", RuncLoop(run), 1800f);
                    }
                    finally { harmony.UnpatchSelf(); }
                    // Cut off by its section's limit or an exception, it has no end line of its own: starting again wouldn't help.
                    if (run.Stop == null && run.Results.Count != run.Expected)
                    {
                        run.Stop = $"cut off after {run.Results.Count} of {run.Expected}";
                        LoopSay("end " + run.Stop);
                    }
                    LoopSummary(run);
                    var bad = run.Results.Where(r => r.Status != "ok").Select(r => $"{r.Item.Name} ({r.Status})").ToArray();
                    Check("runc loop: every vehicle tried in this launch is ok", bad.Length == 0, $"{bad.Length} of {run.Results.Count}: {string.Join(", ", bad)}");
                    foreach (var note in _runcNotes) Info("[runc] note: " + note);
                    // Stopped by its own clock: vehicles stay untried, so that isn't a pass either.
                    Check("runc loop: ran to its end", run.Stop == null, run.Stop ?? "");
                }
                var errors = log.Lines.Where(l => l.Contains("Exception") && (l.Contains("BuildModeMod.") || l.Contains("MapOverlay.") || l.Contains("ModdingToolkit."))
                    && !l.Contains(SbOnPurpose)).ToList();
                foreach (var line in errors.Take(10)) Info("[runc] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                Check("runc: no exception from our code", errors.Count == 0, $"{errors.Count} lines");
            }
            int noted = RuncSectionAsked(1) ? _runcNotes.Count : 0;
            yield return RuncSections();
            foreach (var note in _runcNotes.Skip(noted)) Info("[runc] note: " + note);
            var tried = RuncOtherAchievements();
            Check("runc: no achievement was tried but the known one at a world unload", tried.Length == 0, tried);
            Check("runc: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
        }

        private static string RuncOtherAchievements() => string.Join(", ", _runaTried.Where(a => a != B2FishAtUnload).ToArray());

        /// <summary>After every vehicle and after getting in and out. False: the run stops, and nothing more is spawned.</summary>
        private bool RuncSafe(string after)
        {
            var tried = RuncOtherAchievements();
            if (_catStop == null && tried.Length > 0)
            {
                _catStop = $"after {after}: an achievement was tried: {tried}";
                CatSay("STOP " + _catStop);
            }
            return CatUnchanged(after);
        }

        private IEnumerator RuncLoop(LoopRun run)
        {
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) { run.Stop = "the open ground wasn't reached"; yield break; }
            BuildMode.CameraOf(Player(0))?.Stop();

            // Every vehicle: the ones that drive, then the looks-only ones.
            var all = Catalogue.All.Where(p => p.Id == Catalogue.Game).SelectMany(p => p.Items)
                .Where(i => i.Kind == 'V' && Catalogue.MayBeMade(i.Key))
                .OrderBy(i => i.Looks ? 1 : 0).ThenBy(i => i.Size).ThenBy(i => i.Key, StringComparer.Ordinal).ToList();
            Check("runc loop: the game has 106 vehicles", all.Count == 106, $"{all.Count}");
            var done = new HashSet<string>(LoopList(_loopDone.Value), StringComparer.Ordinal);
            var suspects = new HashSet<string>(LoopList(_loopSuspects.Value), StringComparer.Ordinal);
            var todo = all.Where(i => !done.Contains(LoopShort(i.Key)) && RuncVehicleAsked("loop:", i.Name)).ToList();

            // What throws with nothing of ours spawned isn't any object's fault.
            int mark = run.Log.Count;
            yield return Wait(15f);
            foreach (var line in run.Log.Since(mark).Where(l => l.Contains("Exception"))) run.Baseline.Add(LoopSignature(line));

            var batches = new List<List<CatalogueItem>>();
            foreach (var item in todo)
            {
                bool solo = item.Size > RuncAlone || suspects.Contains(LoopShort(item.Key));
                var last = batches.LastOrDefault();
                if (solo || last == null || last.Count >= RuncRoom(Mathf.Max(last.Max(i => i.Size), item.Size)) || last[0].Kind != item.Kind || last[0].Looks != item.Looks
                    || last[0].Size > RuncAlone || suspects.Contains(LoopShort(last[0].Key)))
                    batches.Add(last = new List<CatalogueItem>());
                last.Add(item);
            }
            run.Expected = todo.Count;
            LoopSay($"launch {_loopStart.Value} total {all.Count} left {todo.Count} suspects {suspects.Count} baseline {run.Baseline.Count}");

            var clock = Stopwatch.StartNew();
            int finished = 0;
            foreach (var batch in batches)
            {
                if (clock.Elapsed.TotalMinutes > RuncMinutes) { run.Stop = "clock"; LoopSay($"end clock left {todo.Count - finished}"); yield break; }
                yield return RuncOne(run, batch);
                finished += batch.Count;
                Info($"[runc] {all.Count - todo.Count + finished} of {all.Count}: ok {run.Results.Count(r => r.Status == "ok")}, not ok "
                    + $"{run.Results.Count(r => r.Status != "ok")}, {clock.Elapsed.TotalMinutes:F1} min");
                if (_catStop != null) { run.Stop = _catStop; LoopSay("end stopped " + _catStop); yield break; }
            }
            LoopSay("end done");
        }

        private static float RuncSpacing(float largest) => Mathf.Clamp(largest * 1.25f + 1.5f, 4f, 40f);

        /// <summary>So many of this length fit side by side on the flat part of the field, about 28 m.</summary>
        private static int RuncRoom(float largest) => Mathf.Clamp(Mathf.FloorToInt(28f / RuncSpacing(largest)) + 1, 1, RuncBatch);

        private IEnumerator RuncOne(LoopRun run, List<CatalogueItem> batch)
        {
            var entries = new List<LoopEntry>();
            float largest = batch.Max(i => i.Size), spacing = RuncSpacing(largest);
            int start = run.Log.Count;
            for (int i = 0; i < batch.Count && _catStop == null; i++)
            {
                var item = batch[i];
                var e = new LoopEntry { Item = item };
                entries.Add(e);
                LoopSay($"start {item.Key} {(batch.Count == 1 ? "solo" : "batch")} {item.Name}");
                var spot = batch.Count == 1 ? _field + new Vector3(0f, 0f, Mathf.Min(90f, 10f + item.Size / 2f))
                    : _field + new Vector3((i - (batch.Count - 1) / 2f) * spacing, 0f, 8f + largest / 2f);
                int mark = run.Log.Count;
                yield return LoopSpawn(e, OnGround(spot));
                if (LoopException(run, mark) is string line) e.Fail("exception", line);
                if (!RuncSafe("spawning " + item.Name)) e.Fail("bad", _catStop);
            }

            // A vehicle that drives was made hanging and is let settle; the others stand where they're put.
            var rested = new HashSet<LoopEntry>();
            var still = new Dictionary<LoopEntry, float>();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < RuncRest)
            {
                foreach (var e in entries.Where(e => RuncDrives(e) && !rested.Contains(e)))
                {
                    var body = e.Object.GameObject.GetComponent<Rigidbody>();
                    if (body == null || body.velocity.magnitude >= 0.3f || body.angularVelocity.magnitude >= 0.3f) still.Remove(e);
                    else if (!still.ContainsKey(e)) still[e] = Time.realtimeSinceStartup;
                    else if (Time.realtimeSinceStartup - still[e] >= 1f) rested.Add(e);
                }
                if (Time.realtimeSinceStartup - t0 > 2f && entries.Where(RuncDrives).All(rested.Contains)) break;
                yield return null;
            }
            // At its spot is measured from where it came to rest, which takes up to 10 s.
            while (entries.Any(RuncDrives) && Time.realtimeSinceStartup - t0 < RuncAtSpot) yield return null;
            foreach (var e in entries)
            {
                yield return LoopCheck(e);
                if (!RuncDrives(e)) continue;
                var t = e.Object.GameObject.transform;
                float off = Vector3.Distance(t.position, e.At);
                Info($"[runc] {e.Item.Name}: settled {off:F2} m from its place, up {t.up.y:F2}, away {RuncAway(e.Object)}");
                if (!rested.Contains(e)) e.Fail("bad", $"not at rest after {RuncRest:F0} s");
                else if (off > RuncOff) e.Fail("bad", $"settled {off:F2} m away");
                else if (t.up.y < 0.7f) e.Fail("bad", $"not upright: {t.up.y:F2}");
                else if (RuncAway(e.Object)) e.Fail("bad", $"reads as away {RuncAtSpot:F0} s after it was put, {off:F2} m from its place");
            }
            var slow = entries.Where(e => RuncDrives(e) && (e.Item.Name == "Bus" || e.Item.Name == "Limo")).ToList();
            if (slow.Count > 0)
            {
                while (Time.realtimeSinceStartup - t0 < 30f) yield return null;
                foreach (var e in slow.Where(RuncDrives))
                {
                    var t = e.Object.GameObject.transform;
                    Info($"[runc] {e.Item.Name} after 30 s: {Vector3.Distance(t.position, e.At):F2} m from its place, "
                        + $"{t.GetComponent<Rigidbody>()?.velocity.magnitude ?? 0f:F2} m/s, up {t.up.y:F2}, away {RuncAway(e.Object)}");
                }
            }

            // Every other one painted, so the picture shows both.
            for (int i = 0; i < entries.Count && _catStop == null; i += 2) yield return RuncColour(entries[i]);
            var shown = entries.Where(e => e.Object != null && e.Object.IsValid).ToList();
            if (shown.Count > 0) yield return LoopPicture(run, shown);

            foreach (var e in shown)
            {
                if (_catStop != null) break;
                yield return RuncInAndOut(e);
                if (LoopException(run, start) is string line) e.Fail("exception", line);
            }

            foreach (var e in shown)
            {
                if (!e.Object.IsValid) continue;
                if (!Overlay.Delete(e.Object))
                {
                    yield return Wait(1f);
                    if (e.Object.IsValid && !Overlay.Delete(e.Object)) e.Fail("bad", "it can't be deleted");
                }
                yield return Wait(0.3f);
                if (!RuncSafe("removing " + e.Item.Name)) e.Fail("bad", _catStop);
            }
            yield return Wait(1f);
            foreach (var e in entries.Where(e => e.Object != null))
                if (e.Object.IsValid || e.Go != null && e.Go.activeInHierarchy) e.Fail("bad", "still there 1 s after it was deleted");
            if (LoopException(run, start) is string late && entries.All(e => e.Status != "exception")) entries[0].Fail("exception", "in its batch: " + late);
            foreach (var e in entries)
            {
                run.Results.Add(e);
                LoopSay($"{e.Status} {e.Item.Key} {e.Ms:F0} {e.CopyMs:F1} {e.RealMs:F1} {e.Item.Name}|{e.Detail}");
            }
            if (_catStop != null) run.Changes.Add(_catStop);
        }

        private static bool RuncDrives(LoopEntry e) => e.Item.Kind == 'V' && !e.Item.Looks && e.Object != null && e.Object.IsValid && e.Object.GameObject != null;

        /// <summary>As the window will say it: not at its parking spot.</summary>
        private static bool RuncAway(ModWorldObject o) => RuncId(o) is string id && Overlay.AwayFromSpot(id);

        /// <summary>The id of its record, or null.</summary>
        private static string RuncId(ModWorldObject o) =>
            (typeof(Overlay).GetMethod("RecordFor", RunaStatic).Invoke(null, new object[] { o }) as MapItem)?.Id;

        private IEnumerator RuncColour(LoopEntry e)
        {
            if (!RuncDrives(e) || e.Object.OwnTint == null) yield break;
            bool set = Overlay.SetColour(e.Object, 1, RuncPaint);
            yield return Frames(5);
            var paint = e.Object.GameObject.GetComponentInChildren<PlayerVehicleCustomizeColour>(true);
            if (!set || paint == null || !RunbNear(paint.GetPrimaryColour(), RunbRgb(RuncPaint), 6))
                e.Fail("bad", $"not painted: set {set}, the game's paint {(paint == null ? "none" : RunbHex(paint.GetPrimaryColour()))}");
            if (!RuncSafe("painting " + e.Item.Name)) e.Fail("bad", _catStop);
        }

        /// <summary>A player sits in it for a second and gets out. A balloon has a lever instead: only made and removed.</summary>
        private IEnumerator RuncInAndOut(LoopEntry e)
        {
            if (!RuncDrives(e)) yield break;
            var go = e.Object.GameObject;
            var vehicle = go.GetComponent<PlayerVehicle>();
            if (vehicle == null) { _runcNotes.Add($"{e.Item.Name}: no PlayerVehicle on it"); yield break; }
            if (go.GetComponentInChildren<PlayerHotAirBalloon>(true) != null) { yield return RuncAtLever(e); yield break; }
            var seat = vehicle.GetActionEnterExitInteract();
            if (seat == null) { _runcNotes.Add($"{e.Item.Name}: no seat"); yield break; }
            var pc = LocalPc();
            seat.RequestEnter(pc);
            var got = new Outcome();
            yield return RunaWait(() => e.Object.IsInUse, 3f, "a player in the " + e.Item.Name, got);
            if (!got.Ok) _runcNotes.Add($"{e.Item.Name}: nobody got in");
            yield return Wait(1f);
            if (!RuncSafe("getting into " + e.Item.Name)) e.Fail("bad", _catStop);
            pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return RunaWait(() => !e.Object.IsValid || !e.Object.IsInUse, 5f, "the player to get out of the " + e.Item.Name);
            if (e.Object.IsValid && e.Object.IsInUse)
            {
                _runcNotes.Add($"{e.Item.Name}: the player had to be put out");
                seat.EvacuateAll(false);
                yield return Wait(1f);
            }
            if (!RuncSafe("getting out of " + e.Item.Name)) e.Fail("bad", _catStop);
            if (e.Object.IsValid) RuncTakenOff(e);
            yield return StandUp(pc, _field, _field + Vector3.forward * 6f);
        }

        /// <summary>A balloon has no seat: a player holds its lever for a second, and it counts as in use.</summary>
        private IEnumerator RuncAtLever(LoopEntry e)
        {
            var balloon = e.Object.GameObject.GetComponentInChildren<PlayerHotAirBalloon>(true);
            balloon.SetBalloonDriver(LocalPc());
            var got = new Outcome();
            yield return RunaWait(() => e.Object.IsValid && e.Object.IsInUse, 3f, "the lever of the " + e.Item.Name, got);
            if (!got.Ok) e.Fail("bad", "not in use with its lever held");
            yield return Wait(1f);
            if (!RuncSafe("holding the lever of " + e.Item.Name)) e.Fail("bad", _catStop);
            if (balloon != null) balloon.SetBalloonDriver(null);
            yield return Wait(0.5f);
            if (e.Object.IsValid && e.Object.IsInUse) e.Fail("bad", "still in use with its lever let go");
            if (!RuncSafe("letting go of " + e.Item.Name)) e.Fail("bad", _catStop);
        }

        /// <summary>What Harmless took off the two that need it still is: checked after somebody drove.</summary>
        private void RuncTakenOff(LoopEntry e)
        {
            var go = e.Object.GameObject;
            var game = typeof(DynamicObject).Assembly;
            var rocket = game.GetType("RocketCar");
            if (rocket != null)
                foreach (var car in ModInterop.Components(go, rocket, true))
                {
                    // Through the type, as Harmless reads it: what Components answers may be typed as a plain component.
                    var member = CatInfo(rocket, "rewardVehicle");
                    var reward = member is System.Reflection.PropertyInfo p ? p.GetValue(car) : ((System.Reflection.FieldInfo)member).GetValue(car);
                    Check($"runc loop: the {e.Item.Name} unlocks nothing", reward == null || reward.Equals(null), reward?.ToString() ?? "");
                }
            if (e.Item.Name.IndexOf("Ice Cream Truck", StringComparison.OrdinalIgnoreCase) < 0) return;
            var shop = game.GetType("PropShop");
            var seats = shop == null ? new List<ActionEnterExitInteract>() : ModInterop.Components(go, shop, true)
                .Select(s => s.gameObject.GetComponent<ActionEnterExitInteract>()).Where(s => s != null).ToList();
            Check($"runc loop: the {e.Item.Name}'s shop seat stays shut", seats.Count > 0 && seats.All(s => !(bool)CatGet(s, "bInteractable")),
                $"{seats.Count} shop seats, open {seats.Count(s => (bool)CatGet(s, "bInteractable"))}");
        }
    }
}
