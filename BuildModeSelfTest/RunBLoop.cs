// Run B section 9, its own launch (Only = runb loop): every standing and loose object the menu
// offers, made once through Overlay as a player's is, checked, pictured in groups and deleted. runb-loop.txt beside the
// shots gets "start <id>" before each spawn and the result after its removal, so after a crash tools/run-runb.sh knows
// where it was. It starts the game again with LoopDone (left out) and LoopSuspects (done one by one).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int LoopBatch = 10;
        private const float LoopLarge = 30f, LoopMinutes = 35f;
        private static readonly Vector3[] LoopPlaces = new[] { 0f, -40f, -80f, 60f, 100f }
            .SelectMany(x => new[] { 0f, 40f, -60f, -100f }.Select(z => new Vector3(x, 0f, z))).ToArray();
        private static readonly List<float> _loopCopy = new List<float>(), _loopReal = new List<float>();

        private sealed class LoopEntry
        {
            internal CatalogueItem Item;
            internal ModWorldObject Object;
            internal GameObject Go;
            internal Vector3 At;
            internal float Ground, Ms, CopyMs, RealMs;
            internal string Status = "ok", Detail = "";

            internal void Fail(string status, string detail)
            {
                if (Status != "ok") return;
                Status = status;
                Detail = detail.Replace('\n', ' ').Replace('\t', ' ');
                if (Detail.Length > 200) Detail = Detail.Substring(0, 200);
            }
        }

        private sealed class LoopRun
        {
            internal LogCapture Log;
            internal readonly HashSet<string> Baseline = new HashSet<string>(StringComparer.Ordinal);
            internal readonly List<LoopEntry> Results = new List<LoopEntry>();
            internal readonly List<string> Changes = new List<string>();
            internal string Stop;
            internal int Pictures;
            internal int Expected = -1;   // Run C: how many this launch has to do; below 0 until the list is read
        }

        // Which run's loop: Run C (RunC.cs) has a file and pictures of its own.
        private static string _loopName = "runb";

        private static string LoopFile => Path.Combine(CatDir, _loopName + "-loop.txt");

        /// <summary>On disk when this returns, so it's there after a crash.</summary>
        private static void LoopSay(string line)
        {
            Directory.CreateDirectory(CatDir);
            File.AppendAllText(LoopFile, line + "\n");
            Info("[loop] " + line);
        }

        private static string LoopShort(string key) => key.Substring(0, 12);

        /// <summary>Standing working ones, looks-only up to 30 m, loose, looks-only over 30 m last; smallest first in each.</summary>
        private static List<CatalogueItem> LoopOrder() => Catalogue.All.Where(p => p.Id == Catalogue.Game).SelectMany(p => p.Items)
            .Where(i => (i.Kind == 'S' || i.Kind == 'L') && Catalogue.MayBeMade(i.Key))
            .OrderBy(i => i.Kind == 'L' ? 2 : !i.Looks ? 0 : i.Size <= LoopLarge ? 1 : 3)
            .ThenBy(i => i.Size).ThenBy(i => i.Key, StringComparer.Ordinal).ToList();

        private static IEnumerable<string> LoopList(string text) => (text ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);

        private IEnumerator RunbLoopLaunch()
        {
            if (!RunLocked("runb loop")) yield break;
            var run = new LoopRun();
            var harmony = new Harmony("cwan.buildmodeselftest.loopcost");
            using (var log = new LogCapture(true))
            {
                run.Log = log;
                try
                {
                    var feature = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true);
                    RunbTime(harmony, feature, "MakeCopy", nameof(LoopCopied));
                    RunbTime(harmony, feature, "MakeReal", nameof(LoopMadeReal));
                    yield return RunaTimed(9, "loop", RunbLoop(run), 2500f);
                }
                finally { harmony.UnpatchSelf(); }
            }
            LoopSummary(run);
            Check("runb loop: ran to its end, or stopped by its own clock", run.Stop == null || run.Stop == "clock", run.Stop ?? "");
            Check("runb: no achievement was tried", _runaTried.Count == 0, string.Join(", ", _runaTried.ToArray()));
            Check("runb: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null && run.Changes.Count == 0,
                _catStop ?? string.Join("; ", run.Changes.ToArray()));
        }

        private static void LoopCopied(long __state) => _loopCopy.Add((float)RunaTickMs(__state));

        private static void LoopMadeReal(long __state) => _loopReal.Add((float)RunaTickMs(__state));

        private static string LoopSignature(string line)
        {
            var s = Regex.Replace(line, "[0-9]+", "");
            return s.Length > 160 ? s.Substring(0, 160) : s;
        }

        /// <summary>The first exception line since <paramref name="mark"/> that the world didn't already write by itself, or null.</summary>
        private static string LoopException(LoopRun run, int mark) =>
            run.Log.Since(mark).FirstOrDefault(l => l.Contains("Exception") && !run.Baseline.Contains(LoopSignature(l)));

        private IEnumerator RunbLoop(LoopRun run)
        {
            if (!RunbReady("loop")) { run.Stop = "not armed"; yield break; }
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) { run.Stop = "the open ground wasn't reached"; yield break; }
            BuildMode.CameraOf(Player(0))?.Stop();

            var all = LoopOrder();
            var done = new HashSet<string>(LoopList(_loopDone.Value), StringComparer.Ordinal);
            var suspects = new HashSet<string>(LoopList(_loopSuspects.Value), StringComparer.Ordinal);
            var todo = all.Where(i => !done.Contains(LoopShort(i.Key))).ToList();

            // What throws with nothing of ours spawned isn't any object's fault.
            int mark = run.Log.Count;
            yield return Wait(15f);
            foreach (var line in run.Log.Since(mark).Where(l => l.Contains("Exception"))) run.Baseline.Add(LoopSignature(line));

            var batches = new LinkedList<List<CatalogueItem>>();
            var redone = new HashSet<List<CatalogueItem>>();
            foreach (var item in todo)
            {
                bool solo = item.Size > LoopLarge || suspects.Contains(LoopShort(item.Key));
                var last = batches.Last?.Value;
                if (solo || last == null || last.Count >= LoopBatch || last[0].Kind != item.Kind || last[0].Looks != item.Looks
                    || last[0].Size > LoopLarge || suspects.Contains(LoopShort(last[0].Key)))
                    batches.AddLast(new List<CatalogueItem>());
                batches.Last.Value.Add(item);
            }
            LoopSay($"launch {_loopStart.Value} total {all.Count} left {todo.Count} suspects {suspects.Count} baseline {run.Baseline.Count}");

            var clock = Stopwatch.StartNew();
            while (batches.Count > 0)
            {
                int left = batches.Sum(b => b.Count);
                if (clock.Elapsed.TotalMinutes > LoopMinutes) { run.Stop = "clock"; LoopSay($"end clock left {left}"); yield break; }
                if (_catStop != null) { run.Stop = _catStop; LoopSay("end stopped " + _catStop); yield break; }
                var batch = batches.First.Value;
                batches.RemoveFirst();
                var again = new Outcome();
                yield return LoopOne(run, batch, again);
                if (again.Ok)
                {
                    LoopSay("redo " + string.Join(",", batch.Select(i => i.Key).ToArray()));
                    foreach (var item in Enumerable.Reverse(batch)) batches.AddFirst(new List<CatalogueItem> { item });
                }
                int finished = todo.Count - batches.Sum(b => b.Count);
                float minutes = (float)clock.Elapsed.TotalMinutes;
                Info($"[loop] {finished + all.Count - todo.Count} of {all.Count}: ok {run.Results.Count(r => r.Status == "ok")}, "
                    + $"refused {run.Results.Count(r => r.Status == "refused")}, exception {run.Results.Count(r => r.Status == "exception")}, "
                    + $"bad {run.Results.Count(r => r.Status == "bad")}; {minutes:F1} min, about {minutes / Mathf.Max(1, finished) * (todo.Count - finished):F0} min left");
            }
            LoopSay(_catStop == null ? "end done" : "end stopped " + _catStop);
            run.Stop = _catStop;
        }

        /// <summary>One batch. <paramref name="again"/> set: something happened that no one object can be named for.</summary>
        private IEnumerator LoopOne(LoopRun run, List<CatalogueItem> batch, Outcome again)
        {
            again.Ok = false;
            var entries = new List<LoopEntry>();
            float largest = batch.Max(i => i.Size), spacing = Mathf.Clamp(largest * 1.25f + 1.5f, 4f, 40f);
            int start = run.Log.Count;
            string changed = null;
            for (int i = 0; i < batch.Count && changed == null && _catStop == null; i++)
            {
                var item = batch[i];
                var e = new LoopEntry { Item = item };
                entries.Add(e);
                LoopSay($"start {item.Key} {(batch.Count == 1 ? "solo" : "batch")} {item.Name}");
                var spot = batch.Count == 1 ? _field + new Vector3(0f, 0f, Mathf.Min(90f, 10f + item.Size / 2f))
                    : _field + new Vector3((i % 5 - 2) * spacing, 0f, 8f + largest / 2f + i / 5 * spacing);
                int mark = run.Log.Count;
                yield return LoopSpawn(e, OnGround(spot));
                if (LoopException(run, mark) is string line) e.Fail("exception", line);
                changed = LoopValues("spawning " + item.Name);
            }

            yield return Wait(2f);
            foreach (var e in entries) yield return LoopCheck(e);
            var shown = entries.Where(e => e.Object != null && e.Object.IsValid).ToList();
            if (shown.Count > 0) yield return LoopPicture(run, shown);

            foreach (var e in shown)
            {
                if (!e.Object.IsValid) continue;
                if (!Overlay.Delete(e.Object)) { yield return null; if (e.Object.IsValid && !Overlay.Delete(e.Object)) e.Object.Delete(); }
            }
            yield return Wait(1f);
            foreach (var e in entries.Where(e => e.Object != null))
                if (e.Object.IsValid || e.Go != null && e.Go.activeInHierarchy) e.Fail("bad", "still there 1 s after it was deleted");

            if (changed == null) changed = LoopValues("removing " + string.Join(", ", batch.Select(i => i.Name).ToArray()));
            string late = LoopException(run, start);
            // A standing thing that changes a saved value ends the loop: _catStop stays.
            if (changed != null && batch[0].Kind == 'L')
            {
                run.Changes.Add(changed);
                LoopSay("changed " + changed);
                _catStop = null;
                _catValues = CatRead();
                if (batch.Count > 1) { again.Ok = true; yield break; }
                entries[0].Fail("bad", "saved value: " + changed);
            }
            else if (changed != null)
            {
                run.Changes.Add(changed);
                entries[entries.Count - 1].Fail("bad", "saved value: " + changed);
            }
            if (late != null && entries.All(e => e.Status != "exception"))
            {
                if (batch.Count > 1) { again.Ok = true; yield break; }
                entries[0].Fail("exception", late);
            }
            foreach (var e in entries)
            {
                run.Results.Add(e);
                LoopSay($"{e.Status} {e.Item.Key} {e.Ms:F0} {e.CopyMs:F1} {e.RealMs:F1} {e.Item.Name}|{e.Detail}");
            }
        }

        /// <summary>What changed among the saved values, or null; also null when something else has stopped the spawning.</summary>
        private string LoopValues(string after) => _catStop != null || CatUnchanged(after) ? null : _catStop;

        private IEnumerator LoopSpawn(LoopEntry e, Vector3 spot)
        {
            var item = e.Item;
            e.Ground = spot.y;
            if (!ModWorldObjects.IsKnown(item.Key)) { e.Fail("refused", "the game doesn't know it"); yield break; }
            int copies = _loopCopy.Count, reals = _loopReal.Count;
            var watch = Stopwatch.StartNew();
            bool answered = false;
            var result = ModRespawnResult.Failed;
            ModWorldObject o = null;
            Overlay.Take(item.Key, spot + Vector3.up, Quaternion.identity, (r, x) => { answered = true; result = r; o = x; });
            float until = Time.realtimeSinceStartup + 25f;
            while (!answered && Time.realtimeSinceStartup < until) yield return null;
            if (o == null) { e.Fail("refused", answered ? $"the game gave nothing ({result})" : "nothing came within 25 s"); yield break; }
            e.Object = o;
            until = Time.realtimeSinceStartup + 10f;
            while (o.IsValid && !o.IsReady && !o.IsHeld && Time.realtimeSinceStartup < until) yield return null;
            if (o.IsValid && !o.IsHeld) o.Hold();
            if (!o.IsValid || !o.IsHeld) { e.Fail("refused", "it can't be held"); LoopDrop(e); yield break; }

            // Nothing can have touched it yet: its colliders have been off since the call that made it.
            if (item.Looks)
            {
                var left = SbScripts(o.GameObject, true);
                if (left != "") { e.Fail("bad", "left on the copy in the hand: " + left); LoopDrop(e); yield break; }
            }
            var box = o.LocalBox;
            // The middle of its box on the spot, as build mode carries it: a pivot can be far away. A big one alone needs a
            // place without a mission spot; the next ones are tried only for that.
            var pos = Vector3.zero;
            bool fits = false, put = false;
            foreach (var off in item.Size > LoopLarge || box.size.magnitude > LoopLarge ? LoopPlaces : new[] { Vector3.zero })
            {
                var middle = OnGround(spot + off);
                float ground = SbHighest(middle, Mathf.Min(10f, box.extents.x), Mathf.Min(10f, box.extents.z));
                pos = new Vector3(middle.x - box.center.x, ground - box.min.y + 0.05f, middle.z - box.center.z);
                if (!Overlay.CanPutAt(o, pos, Quaternion.identity) || ModWorld.AreaAt(pos) == null) continue;
                fits = true;
                e.Ground = ground;
                put = false;
                Overlay.Move(o, pos, Quaternion.identity, r => { put = true; result = r; }, _ => true);
                until = Time.realtimeSinceStartup + 10f;
                while (!put && Time.realtimeSinceStartup < until) yield return null;
                // Something in the way there, a parked car: a big one has other places to try.
                if (!put || result != ModRespawnResult.Blocked) break;
            }
            if (!fits)
            {
                e.Fail("refused", $"no place for it: box {box.size.x:F0} x {box.size.y:F0} x {box.size.z:F0} m, its middle {box.center.magnitude:F0} m off");
                LoopDrop(e);
                yield break;
            }
            e.Ms = (float)watch.Elapsed.TotalMilliseconds;
            e.CopyMs = _loopCopy.Skip(copies).DefaultIfEmpty(0f).Max();
            e.RealMs = _loopReal.Skip(reals).DefaultIfEmpty(0f).Max();
            if (!put || result != ModRespawnResult.Done) { e.Fail("refused", put ? "not put down: " + result : "the put-down gave no answer"); LoopDrop(e); yield break; }
            e.Go = o.GameObject;
            e.At = e.Go.transform.position;
        }

        private static void LoopDrop(LoopEntry e)
        {
            if (e.Object != null && e.Object.IsValid)
            {
                Overlay.Discard(e.Object);
                if (e.Object.IsValid) e.Object.Delete();
            }
            e.Object = null;
        }

        private IEnumerator LoopCheck(LoopEntry e)
        {
            if (e.Object == null) yield break;
            var item = e.Item;
            if (!e.Object.IsValid || e.Object.GameObject == null) { e.Fail("bad", "gone 2 s after it was put down"); yield break; }
            var go = e.Go = e.Object.GameObject;
            var box = Box(go);
            // Without a solid collider that's only its pivot: then what's seen of it.
            if (box.size == Vector3.zero)
                foreach (var r in go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)))
                    if (box.size == Vector3.zero) box = r.bounds; else box.Encapsulate(r.bounds);
            if (item.Kind == 'S' && Vector3.Distance(go.transform.position, e.At) > 0.1f) e.Fail("bad", $"moved {Vector3.Distance(go.transform.position, e.At):F2} m");
            else if (box.max.y < e.Ground - 0.5f || go.transform.position.y < e.Ground - 20f) e.Fail("bad", $"fell through the ground: top {box.max.y:F1}, ground {e.Ground:F1}");
            if (item.Looks)
            {
                var left = SbScripts(go);
                if (left != "") e.Fail("bad", "left on the copy: " + left);
                yield break;
            }
            var wrong = SbHarm(go);
            var guids = go.GetComponentsInChildren<GUIDComponent>(true).Select(c => c.GetGUID().ToGuid()).ToList();
            if (wrong == "" && guids.Count > 0)
            {
                var prefab = new List<(Guid guid, int known)>();
                var load = new CatLoad();
                yield return CatKnownGuids(item.Key, prefab, load);
                load.Release();
                if (prefab.Any(g => guids.Contains(g.guid))) wrong = "a GUID of the prefab";
            }
            if (wrong == "") yield break;
            // As Run A: something that isn't harmless ends all spawning.
            e.Fail("bad", "not harmless: " + wrong);
            _catStop = $"{item.Name} isn't harmless: {wrong}";
            CatSay("STOP " + _catStop);
        }

        /// <summary>A game object's listed scripts, asset ids and chances of dropping something; "" when there's nothing.</summary>
        private string SbHarm(GameObject go)
        {
            var wrong = _catRemoveTypes.Where(t => ModInterop.Components(go, t, true).Count > 0).Select(t => t.Name).ToList();
            if (go.GetComponentsInChildren<HawkNetworkBehaviour>(true).Any(b => !RundNoRealId(b))) wrong.Add("an asset id");
            foreach (var name in new[] { "DestructableDynamicObject", "Fence" })
                foreach (var c in ModInterop.Components(go, typeof(DynamicObject).Assembly.GetType(name), true))
                    if (Convert.ToSingle(CatGet(c, "spawnObjectPercentage")) != 0f) wrong.Add($"a {name} can still drop something");
            return string.Join(", ", wrong.ToArray());
        }

        private IEnumerator LoopPicture(LoopRun run, List<LoopEntry> shown)
        {
            var renderers = shown.SelectMany(e => e.Go.GetComponentsInChildren<Renderer>()).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToList();
            var box = renderers.Count > 0 ? renderers[0].bounds : new Bounds(shown[0].Go.transform.position, Vector3.one);
            foreach (var r in renderers.Skip(1)) box.Encapsulate(r.bounds);
            var view = LocalPc().GetGameplayCamera().GetCamera();
            float high = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2f), wide = high * 16f / 9f;
            var way = new Vector3(0f, 0.45f, -1f).normalized;
            float distance = Mathf.Max(3f, Mathf.Max((box.extents.x + 0.5f) / wide, (box.extents.y + box.extents.z * 0.45f + 0.5f) / high) * 1.1f + box.extents.z);
            yield return Look("loop", box.center + way * distance, box.center, 0.5f);
            var name = $"{_loopName}-loop-{_loopStart.Value}-{++run.Pictures:000}";
            yield return Shot(name);
            // Left to right, front row first, as on the picture.
            var order = shown.OrderBy(e => Mathf.RoundToInt((e.Go.transform.position.z - _field.z) / 4f)).ThenBy(e => e.Go.transform.position.x);
            LoopSay($"picture {name} {(shown[0].Item.Kind == 'L' ? "loose" : "standing")} " + string.Join("; ", order.Select(e => e.Item.Name).ToArray()));
        }

        private static void LoopSummary(LoopRun run)
        {
            foreach (var group in run.Results.GroupBy(r => r.Status)) RunaValue("loop " + group.Key, group.Count(), "reported");
            foreach (var r in run.Results.Where(r => r.Status != "ok")) Info($"[loop] {r.Status}: {r.Item.Name} {r.Item.Key}: {r.Detail}");
            foreach (var (name, values) in new[] { ("copy of looks, up to 30 m", run.Results.Where(r => r.Item.Size <= LoopLarge && r.CopyMs > 0f).Select(r => r.CopyMs)),
                ("the real one", run.Results.Where(r => r.RealMs > 0f).Select(r => r.RealMs)), ("taken and put down", run.Results.Where(r => r.Ms > 0f).Select(r => r.Ms)) })
            {
                var sorted = values.OrderBy(v => v).ToList();
                if (sorted.Count == 0) continue;
                RunaValue($"loop ms, {name}", $"95th percentile {sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)]:F1}, "
                    + $"max {sorted[sorted.Count - 1]:F1}, {sorted.Count} times", name.StartsWith("copy", StringComparison.Ordinal) ? "15" : "reported");
            }
        }
    }
}
