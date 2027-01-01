using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // A couch in a house, a second couch 72 m west, and drawers with a lamp on them (the scene files' places).
        private const string CouchId = "0dcc13b89c8c3394796cbfb0ad15b796";    // Couch 2
        private const string DrawersId = "8548ad585431ecc428b595bf711ccef2";  // Drawers 3, the "table"
        private const string LampId = "134b035c0e93af843aec7a3c077450dc";     // Lamp 1
        private static readonly Vector3 CouchAt = new Vector3(415.33f, 23.83f, 255.04f);
        private static readonly Vector3 Couch2At = new Vector3(342.96f, 23.83f, 262.23f);
        private static readonly Vector3 DrawersAt = new Vector3(427.281f, 23.830f, 263.310f);
        private static readonly Vector3 LampAt = new Vector3(427.269f, 25.476f, 263.270f);
        private static readonly Vector2 Far = new Vector2(625f, -1171.9f);    // flat open ground
        private const string FileName = "cwan.mapoverlay.island.wobblymap";

        private sealed class Saved { public string Name, Prefab; public Vector3 Origin, Position; public Quaternion Rotation; }

        private readonly List<Saved> _saved = new List<Saved>();
        private ModWorldStore _store;
        private string _file;
        private int _appeared;

        private static readonly System.Reflection.FieldInfo OverlayStore =
            typeof(Overlay).GetField("store", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        private static readonly System.Reflection.FieldInfo OverlayIsland =
            typeof(Overlay).GetField("onIsland", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        private IEnumerator EditorChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            try
            {
                ComputeMask();
                _store = (ModWorldStore)OverlayStore.GetValue(null);
                _file = StorePath();
                bool edited = false;
                yield return Guard("edits", Edits(ok => edited = ok), 400f);
                if (edited)
                {
                    yield return Guard("after an area reload", AreaReload(), 400f);
                    yield return Guard("after a world reload", WorldReload(), 500f);
                    yield return Guard("restore the drawers", RestoreDrawers(), 400f);
                    yield return Guard("a record that matches nothing", Unmatched(), 120f);
                    yield return Guard("a newer file", Newer(), 120f);
                    yield return Guard("looks", Looks(), 600f);
                }
                else Check("the edits were made (without them the reloads and Restore don't run; the screens do)", false);
                yield return Guard("not on the island", NotOnIsland(), 60f);
                yield return UiChecks();
            }
            finally
            {
                ModWorldObjects.Appeared -= count;
            }
        }

        // ------------------------------------------------------------------ helpers

        private string StorePath() =>
            (string)typeof(ModWorldStore).GetProperty("FilePath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(_store, null);

        private void StoreDo(string method) =>
            typeof(ModWorldStore).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(_store, null);

        private string FileText() => File.Exists(_file) ? File.ReadAllText(_file) : "";

        /// <summary>
        /// The file's text, to add records to or to put back. While the store hasn't written one yet, an empty list as MapOverlay
        /// writes it, so <see cref="UseFile"/> never gets an empty string.
        /// </summary>
        private string CleanText()
        {
            var text = FileText();
            if (text.Length > 0) return text;
            var type = typeof(Overlay).Assembly.GetType("MapOverlay.MapFile");
            return (string)type.GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Activator.CreateInstance(type, true), null);
        }

        private static int Count(string text, string pattern) => Regex.Matches(text, pattern).Count;

        private string Records()
        {
            var t = FileText();
            return $"{Count(t, "\"kind\"")} records ({Count(t, "\"physics\"\\s*:\\s*false")} fixed, {Count(t, "\"deleted\"\\s*:\\s*true")} deleted)";
        }

        private bool FileHas(int records, int fixedOnes, int deleted)
        {
            var t = FileText();
            return Count(t, "\"kind\"") == records && Count(t, "\"physics\"\\s*:\\s*false") == fixedOnes && Count(t, "\"deleted\"\\s*:\\s*true") == deleted;
        }

        private static string Statuses() => string.Join(", ", Overlay.Changes.Select(c => $"{c.Name} {(c.Deleted ? "deleted" : "changed")} {c.Status}").ToArray());

        private static ModWorldObject Find(string prefab, Vector3 origin) =>
            ModWorldObjects.All.FirstOrDefault(o => o.Origin.PrefabId == prefab && Vector3.Distance(o.Origin.Position, origin) <= 0.05f);

        private static ModWorldObject Couch() => Find(CouchId, CouchAt);
        private static ModWorldObject Couch2() => Find(CouchId, Couch2At);
        private static ModWorldObject Drawers() => Find(DrawersId, DrawersAt);
        private static ModWorldObject Lamp() => Find(LampId, LampAt);

        // Counts the game's own objects of the prefab there, tracked or not: a restore must leave one. It never counts what
        // Map Overlay made: those carry its own asset id.
        private static int ObjectsNear(string prefab, Vector3 at, float radius) =>
            UnityEngine.Object.FindObjectsOfType<DynamicObject>()
                .Count(d => (d.GetAssetIdRaw() ?? "").Replace("-", "").ToLowerInvariant() == prefab && Vector3.Distance(d.gameObject.transform.position, at) <= radius);

        private static Rigidbody Body(ModWorldObject o) => o.GameObject.GetComponent<DynamicObject>().GetRigidbody();

        /// <summary>Hashes of every save file that isn't in a Mods folder.</summary>
        private Dictionary<string, string> GameSaveHashes()
        {
            var saves = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(_file)));
            var hashes = new Dictionary<string, string>();
            using (var sha = SHA1.Create())
                foreach (var f in Directory.GetFiles(saves, "*", SearchOption.AllDirectories))
                {
                    if (f.Replace('\\', '/').Contains("/Mods/")) continue;
                    try { hashes[f] = Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(f))); }
                    catch (IOException) { hashes[f] = "unreadable"; }
                }
            return hashes;
        }

        // ------------------------------------------------------------------ the edits

        private IEnumerator Edits(Action<bool> done)
        {
            var reached = new Outcome();
            yield return GoHome(reached);
            if (!reached.Ok) { Check("the couch's area is reached", false, reached.Detail); yield break; }
            yield return WaitFor(() => Overlay.CanEdit, 10f);
            Check("the host can edit: CanEdit, no WhyNot, no changes yet", Overlay.CanEdit && Overlay.WhyNot == null && Overlay.Changes.Count == 0,
                $"CanEdit {Overlay.CanEdit}, WhyNot {Overlay.WhyNot ?? "-"}, {Overlay.Changes.Count} change(s), store {_store.State}");
            // ---- the couch before it's coloured; the same spot and camera again once it's red ----
            var first = Couch();
            var view = first != null ? PointingStand(first.GameObject) ?? Stand(first.GameObject, 0.5f) : null;
            if (view != null)
            {
                yield return Place(view.Value, Box(first.GameObject).center);
                Face(0, Box(first.GameObject).center);
                yield return Wait(1f);
                yield return Shot("couch-before");
            }
            else Info("no free place to look at the couch from: no before and after shots");
            if (Couch2() == null)
            {
                yield return Travel(Couch2At.x, Couch2At.z, () => LandingAt(Couch2()), reached);
                Info($"went to the second couch: {Couch2() != null}; the first is still there: {Couch() != null}");
            }
            var a = Couch();
            var b = Couch2();
            var drawers = Drawers();
            var lamp = Lamp();
            bool all = a != null && b != null && drawers != null && lamp != null;
            Check("both couches, the drawers and the lamp are tracked", all, $"couch {a != null}, second couch {b != null}, drawers {drawers != null}, lamp {lamp != null}");
            if (!all) yield break;
            Info($"lamp {lamp.GameObject.transform.position:F3}, drawers {drawers.GameObject.transform.position:F3}");

            // ---- push the second couch: a grab (the game replaces the object), then 1.5 m from its place ----
            var stand = Stand(b.GameObject, 0f);
            if (stand != null)
            {
                var old = b;
                yield return Place(stand.Value, Box(b.GameObject).center);
                var body = LocalPc().GetPlayerCharacter().GetPlayerBody();
                ForceGrab(body.GetLeftHand(), b.GameObject);
                ForceGrab(body.GetRightHand(), b.GameObject);
                yield return Wait(1f);
                body.GetLeftHand().ForceUngrab();
                body.GetRightHand().ForceUngrab();
                yield return Wait(1f);
                b = Couch2();
                Info($"second couch grabbed: replaced {b != old}");
                if (b == null) { Check("the grabbed couch keeps its origin", false); yield break; }
            }
            else Info("no free place beside the second couch: it's moved without a grab first");
            var push = FreeShift(b.GameObject, 1.5f);
            if (push == null) { Check("there is room to push the second couch 1.5 m", false); yield break; }
            var rb = Body(b);
            var to = new Vector3(Couch2At.x, b.GameObject.transform.position.y + 0.05f, Couch2At.z) + push.Value;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            b.GameObject.transform.position = to;
            rb.position = to;
            rb.WakeUp();
            yield return Wait(3f);
            var moved = b.GameObject.transform.position - Couch2At;
            moved.y = 0f;
            Check("the second couch was pushed about 1.5 m and is still in its home area", moved.magnitude > 1.2f && moved.magnitude < 1.9f && b.InHomeArea,
                $"{moved.magnitude:F2} m, home {b.InHomeArea}");

            // ---- all four changes in one frame ----
            a = Couch(); drawers = Drawers(); lamp = Lamp();
            if (a == null || drawers == null || lamp == null) { Check("the objects are still there", false); yield break; }
            var lampBefore = lamp.GameObject.transform.position;
            bool fa = Overlay.Fix(a), fb = Overlay.Fix(b), fl = Overlay.Fix(lamp), del = Overlay.Delete(drawers);
            Check("Overlay fixes both couches and the lamp and deletes the drawers", fa && fb && fl && del, $"couch {fa}, second {fb}, lamp {fl}, delete {del}");
            bool red = Overlay.SetColour(a, 1, "red"), blue = Overlay.SetColour(lamp, 1, "blue"), yellow = Overlay.SetColour(lamp, 2, "yellow");
            Check("the couch is coloured red, and the lamp blue with a yellow second colour", red && blue && yellow, $"red {red}, blue {blue}, yellow {yellow}");
            var before = GameSaveHashes();
            _store.Flush();
            var after = GameSaveHashes();
            var differ = before.Keys.Union(after.Keys).Where(k => !before.ContainsKey(k) || !after.ContainsKey(k) || before[k] != after[k]).Select(Path.GetFileName).ToList();
            Check("writing the changes leaves the game's save files as they were", before.Count > 0 && differ.Count == 0,
                $"{before.Count} files, {differ.Count} differ {string.Join(", ", differ.ToArray())}");
            Check("the file has 4 records: 3 fixed, 1 deleted", FileHas(4, 3, 1), $"{Records()} at {_file}");
            _saved.Clear();
            foreach (var pair in new[] { ("couch", CouchId, CouchAt, a), ("second couch", CouchId, Couch2At, b), ("lamp", LampId, LampAt, lamp) })
                _saved.Add(new Saved { Name = pair.Item1, Prefab = pair.Item2, Origin = pair.Item3, Position = pair.Item4.GameObject.transform.position, Rotation = pair.Item4.GameObject.transform.rotation });
            Info($"saved places: {string.Join("; ", _saved.Select(s => $"{s.Name} {s.Position:F3}").ToArray())}; lamp before fixing {lampBefore:F3}");
            yield return Wait(2f);
            if (view != null && a.IsValid)
            {
                yield return Place(view.Value, Box(a.GameObject).center);
                Face(0, Box(a.GameObject).center);
                yield return Wait(1f);
                yield return Shot("couch-red");
            }
            yield return Verify("after the edits");
            done(fa && fb && fl && del);
        }

        /// <summary>Couches and lamp at their saved places and kinematic, the drawers gone, the changes applied.</summary>
        private IEnumerator Verify(string when)
        {
            yield return WaitFor(() => Overlay.Changes.All(c => c.Status == OverlayStatus.Applied || c.Status == OverlayStatus.Away), 30f);
            yield return Wait(3f);
            foreach (var s in _saved.ToList())
            {
                var o = Find(s.Prefab, s.Origin);
                if (o == null && s.Origin == Couch2At)
                {
                    var reached = new Outcome();
                    yield return Travel(Couch2At.x, Couch2At.z, () => LandingAt(Couch2()), reached);
                    yield return Wait(3f);
                    o = Find(s.Prefab, s.Origin);
                }
                float off = o != null ? Vector3.Distance(o.GameObject.transform.position, s.Position) : -1f;
                float turned = o != null ? Quaternion.Angle(o.GameObject.transform.rotation, s.Rotation) : -1f;
                bool kinematic = o != null && Body(o).isKinematic;
                Check($"{when}: the {s.Name} is at its saved place and held", o != null && off <= 0.02f && turned <= 0.5f && kinematic && o.IsFixed,
                    o == null ? "not found" : $"off {off:F4} m, {turned:F2} deg, kinematic {kinematic}, fixed {o.IsFixed}");
                bool painted = s.Name == "couch" ? Is(o, "red") : s.Name == "lamp" ? Is(o, "blue", "yellow") : o != null && Painted(o) == null;
                Check($"{when}: the {s.Name} has its colours", painted && BlockTexture(o, "_MainTex") == null,
                    $"painted '{Painted(o) ?? "-"}', _MainTex '{BlockTexture(o, "_MainTex") ?? "-"}'");
            }
            if (Drawers() != null || Couch() == null) yield return GoHome(new Outcome());
            int drawers = ObjectsNear(DrawersId, DrawersAt, 2f);
            Check($"{when}: the drawers are gone", Couch() != null && Drawers() == null && drawers == 0, $"tracked {Drawers() != null}, {drawers} within 2 m, area loaded {Couch() != null}");
            Check($"{when}: the changes read applied", Overlay.Changes.Count == 4 && Overlay.Changes.All(c => c.Status == OverlayStatus.Applied || c.Status == OverlayStatus.Away),
                Statuses());
            Check($"{when}: the file has its 4 records", FileHas(4, 3, 1), Records());
            var text = FileText();
            Check($"{when}: the file has the three colour fields", Count(text, "\"colour\"\\s*:\\s*\"red\"") == 1
                && Count(text, "\"colour\"\\s*:\\s*\"blue\"") == 1 && Count(text, "\"colour2\"\\s*:\\s*\"yellow\"") == 1, text);
        }

        private IEnumerator LeaveAndReturn(Outcome result)
        {
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), result);
            if (!result.Ok) yield break;
            var scenes = new[] { "WobblyIsland_4,2", "WobblyIsland_3,2" };
            var gone = new Outcome();
            yield return Until(() => scenes.All(s => ModWorldObjects.SceneLoad(s) == 0), 30f, gone);
            Check("the couches' areas unloaded", gone.Ok, string.Join(", ", scenes.Select(s => $"{s} load {ModWorldObjects.SceneLoad(s)}").ToArray()));
            var freed = new Outcome();
            yield return Until(() => Textures() == 0, 15f, freed);
            Check("the colour textures are freed while the areas are unloaded", freed.Ok, $"{Textures()} left after {freed.Seconds:F0} s");
            yield return GoHome(result);
        }

        private IEnumerator AreaReload()
        {
            var reached = new Outcome();
            yield return LeaveAndReturn(reached);
            if (!reached.Ok) { Check("the area is reached again", false, reached.Detail); yield break; }
            yield return Verify("after an area reload");
        }

        private IEnumerator WorldReload()
        {
            var reached = new Outcome();
            yield return ReloadWorld(reached);
            if (!reached.Ok) { Check("the world reloads", false); yield break; }
            yield return GoHome(reached);
            if (!reached.Ok) { Check("the area is reached after the world reload", false, reached.Detail); yield break; }
            yield return Verify("after a world reload");
        }

        private IEnumerator RestoreDrawers()
        {
            var reached = new Outcome();
            yield return GoHome(reached);
            var change = Overlay.Changes.FirstOrDefault(c => c.Deleted);
            if (change == null) { Check("the deleted drawers are in the list", false, Statuses()); yield break; }
            Info($"restoring {change.Name} ({change.Status})");
            float t0 = Time.realtimeSinceStartup;
            Overlay.Restore(change);
            yield return WaitFor(() => !Overlay.Changes.Any(c => c.Deleted), 25f);
            yield return Wait(3f);
            int n = ObjectsNear(DrawersId, DrawersAt, 2f);
            var o = Drawers();
            Check("Restore puts the drawers back: one, not two, and the record goes", o != null && n == 1 && !Overlay.Changes.Any(c => c.Deleted) && FileHas(3, 3, 0),
                $"{n} within 2 m, off {(o != null ? Vector3.Distance(o.GameObject.transform.position, DrawersAt) : -1f):F3} m, {Records()}, after {Time.realtimeSinceStartup - t0:F0} s, UI {NotifyText(LocalPc(), "Upper center") ?? "-"}");
            yield return LeaveAndReturn(reached);
            if (!reached.Ok) { Check("the area is reached after the restore", false, reached.Detail); yield break; }
            yield return Wait(3f);
            n = ObjectsNear(DrawersId, DrawersAt, 2f);
            Check("after an area reload there is still one set of drawers", Drawers() != null && n == 1 && FileHas(3, 3, 0), $"{n} within 2 m, {Records()}");
        }

        private IEnumerator Unmatched()
        {
            var text = FileText();
            var scene = Drawers()?.Origin.Scene ?? "WobblyIsland_4,2";
            var at = DrawersAt + Vector3.right;
            var record = "{\"id\":\"st-unmatched\",\"kind\":\"worldprop\",\"key\":\"" + DrawersId + "\",\"name\":\"Drawers 3\",\"scene\":\"" + scene
                + "\",\"at\":[" + string.Join(",", new[] { at.x, at.y, at.z }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).ToArray())
                + "],\"atRot\":[0,0,0,1],\"deleted\":true}";
            bool saved = _store.Save(WithRecords(text, new System.Text.StringBuilder(record)));
            _store.Flush();
            StoreDo("UnloadNow");
            StoreDo("LoadNow");
            yield return Wait(2f);
            var change = Overlay.Changes.FirstOrDefault(c => c.Id == "st-unmatched");
            int before = ObjectsNear(DrawersId, DrawersAt, 3f);
            Check("a deletion that matches nothing reads not found", saved && change != null && change.Status == OverlayStatus.NotFound, $"saved {saved}; {Statuses()}");
            if (change == null) yield break;
            Overlay.Restore(change);
            yield return Wait(3f);
            _store.Flush();
            int after = ObjectsNear(DrawersId, DrawersAt, 3f);
            Check("restoring it removes the record and spawns nothing", !Overlay.Changes.Any(c => c.Id == "st-unmatched") && !FileText().Contains("st-unmatched") && after == before && before == 1,
                $"drawers within 3 m {before} -> {after}, {Records()}");
        }

        private IEnumerator Newer()
        {
            var original = FileText();
            const string newer = "{\"format\":2,\"items\":[]}";
            var couch = Couch();
            var lamp = Lamp();
            var any = Drawers();
            if (couch == null || lamp == null || any == null) { Check("the objects are there for the newer-file case", false); yield break; }
            var listed = Overlay.Changes.FirstOrDefault();
            StoreDo("UnloadNow");
            try
            {
                File.WriteAllText(_file, newer);
                StoreDo("LoadNow");
                yield return Wait(2f);
                const string message = Overlay.NewerText;
                Check("a newer file: nothing can be changed, and it says why", _store.State == ModWorldStoreState.Newer && !Overlay.CanEdit && Overlay.WhyNot == message && Overlay.Problem == message,
                    $"{_store.State}, CanEdit {Overlay.CanEdit}, WhyNot {Overlay.WhyNot}, Problem {Overlay.Problem}");
                bool wasFixed = couch.IsFixed;
                bool fixedIt = Overlay.Fix(couch), loosened = Overlay.Loosen(lamp), deleted = Overlay.Delete(any);
                Overlay.Restore(listed);
                yield return Wait(3f);
                Check("with a newer file Fix, Loosen and Delete return false and change nothing",
                    !fixedIt && !loosened && !deleted && any.IsValid && couch.IsFixed == wasFixed && lamp.IsFixed && FileText() == newer,
                    $"fix {fixedIt}, loosen {loosened}, delete {deleted}, drawers still there {any.IsValid}, lamp fixed {lamp.IsFixed}, file unchanged {FileText() == newer}");
            }
            finally
            {
                StoreDo("UnloadNow");
                File.WriteAllText(_file, original);
                StoreDo("LoadNow");
            }
            yield return Wait(2f);
            Check("the file put back loads again", Overlay.CanEdit && Overlay.Changes.Count == 3, $"CanEdit {Overlay.CanEdit}, {Statuses()}");
        }

        /// <summary>As in Space: the store loads the same slot's file there, and Overlay must leave the world and the file alone.</summary>
        private IEnumerator NotOnIsland()
        {
            var text = FileText();
            int count = Overlay.Changes.Count;
            var couch = Couch();
            var real = OverlayIsland.GetValue(null);
            const string why = "Furniture can only be changed on the island.";
            StoreDo("UnloadNow");
            try
            {
                OverlayIsland.SetValue(null, (Func<bool>)(() => false));
                StoreDo("LoadNow");
                yield return Wait(2.5f);
                bool fixedIt = Overlay.Fix(couch), deleted = Overlay.Delete(couch);
                yield return Wait(2.5f);
                Check("away from the island: nothing listed, nothing can be changed, the file is as it was",
                    _store.IsLoaded && !Overlay.CanEdit && Overlay.WhyNot == why && Overlay.Changes.Count == 0 && !fixedIt && !deleted && FileText() == text,
                    $"loaded {_store.IsLoaded}, CanEdit {Overlay.CanEdit}, WhyNot {Overlay.WhyNot}, {Overlay.Changes.Count} change(s), fix {fixedIt}, delete {deleted}, file unchanged {FileText() == text}");
            }
            finally
            {
                StoreDo("UnloadNow");
                OverlayIsland.SetValue(null, real);
                StoreDo("LoadNow");
            }
            yield return Wait(1.5f);
            Check("back on the island the changes are there again", Overlay.CanEdit && Overlay.Changes.Count == count, $"CanEdit {Overlay.CanEdit}, {Statuses()}");
        }
    }
}
