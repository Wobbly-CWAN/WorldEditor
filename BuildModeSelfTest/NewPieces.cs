// New furniture and local only. Pieces are taken, put down, changed and
// deleted through Build Mode's build mode, windows and page; reflection only fakes a guest and, for the interior
// text, a floor in a scene named like an interior.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;
using BuildModeMod;
using HawkNetworking;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string OfflineLine = BuildMode.OfflineLine;
        private const string UnknownPrefab = "00000000000000000000000000000001";

        private readonly List<Saved> _new = new List<Saved>();
        private Vector3 _field;   // where the builder stands, on the open ground

        // ------------------------------------------------------------------ helpers

        // Standing things aren't in ModWorldObjects.All: MapOverlay's own list has them, and the toolkit's has also one that
        // MapOverlay has lost track of.
        private static List<ModWorldObject> NewOnes() =>
            ModWorldObjects.All.Where(o => o.IsSpawned).Concat(Overlay.Pieces).Concat(ToolkitStands()).Distinct().ToList();

        private static readonly System.Reflection.FieldInfo StandsField = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature")
            .GetField("Stands", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        private static System.Reflection.FieldInfo _standObject;

        private static IEnumerable<ModWorldObject> ToolkitStands()
        {
            foreach (var handle in ((System.Collections.IDictionary)StandsField.GetValue(null)).Values)
            {
                if (_standObject == null)
                    _standObject = handle.GetType().GetField("Object", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (_standObject.GetValue(handle) is ModWorldObject o && o.IsValid) yield return o;
            }
        }

        private static ModWorldObject NewOf(string prefab) => NewOnes().FirstOrDefault(o => o.Origin.PrefabId == prefab);

        // Map Overlay writes its own asset id on what it makes, so ObjectsNear can't count those.
        private static bool Marked(ModWorldObject o)
        {
            var mark = RundPlacedValue("Mark") as string;
            var all = o.GameObject.GetComponentsInChildren<HawkNetworkBehaviour>(true);
            return !string.IsNullOrEmpty(mark) && all.Length > 0 && all.All(b => b.GetAssetIdRaw() == mark);
        }

        /// <summary>Things with our mark that neither Map Overlay nor the toolkit knows: a double that was lost track of.</summary>
        private static List<GameObject> Strays()
        {
            var mark = RundPlacedValue("Mark") as string;
            var known = NewOnes().Where(o => o.IsValid).Select(o => o.GameObject.transform).ToList();
            return UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>()
                .Where(b => b.GetAssetIdRaw() == mark && !known.Any(k => b.transform.IsChildOf(k)))
                .Select(b => b.gameObject).Distinct().ToList();
        }

        private static List<OverlayChange> NewRecords() => Overlay.Changes.Where(c => c.Placed).ToList();

        private static string PrefabOf(string name) => Item(name).Key;

        private string NewState() => $"{NewRecords().Count} record(s) [{string.Join(", ", NewRecords().Select(c => $"{c.Name} {c.Status}").ToArray())}], "
            + $"{NewOnes().Count} spawned [{string.Join(", ", NewOnes().Select(Named).ToArray())}]";

        private void Remember(ModWorldObject o)
        {
            string prefab = o.Origin.PrefabId;
            _new.RemoveAll(s => s.Prefab == prefab);
            _new.Add(new Saved
            {
                Name = Overlay.NameOf(o), Prefab = prefab, Position = o.GameObject.transform.position, Rotation = o.GameObject.transform.rotation,
            });
        }

        private static Vector3 OnGround(Vector3 at) => Ground(at.x, at.z) ?? at;

        /// <summary>Stands on the open ground and flies up over the character, so everything it puts things on is within reach.</summary>
        private IEnumerator OverField(Vector3 stand, Outcome result)
        {
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            ModMenu.Close(p);
            yield return Wait(0.3f);
            yield return StandUp(LocalPc(), stand, stand + Vector3.forward);
            yield return Begin(p, result);
            if (!result.Ok) yield break;
            yield return FlyTo(p, stand + Vector3.up * 2.5f);
        }

        /// <summary>Y, then the piece in the window, then until it's carried.</summary>
        private IEnumerator TakeNew(ModPlayer p, string name, Outcome result)
        {
            result.Ok = false;
            name = NameNow(name);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            var window = KitProbe.Window(p);
            if (window == null || window.Title != BuildMenu.Title) { Check($"new: Y opens the list for {name}", false, $"window '{window?.Title}', flying {Flying(p)}"); yield break; }
            yield return ToTab(p, name);
            bool pressed = KitProbe.Press(p, name);
            yield return Until(() => BuildMode.HeldBy(p) != null, 22f, result);
            Info($"[new] take {name}: pressed {pressed}, held {Named(BuildMode.HeldBy(p))} after {result.Seconds:F1} s");
            yield return Wait(0.5f);
        }

        // By the menu's name, or the one it had before: the sections were written with those.
        private static CatalogueItem Item(string name)
        {
            var offered = Catalogue.All.SelectMany(pack => pack.Items).Where(i => Catalogue.Offered(i.Key)).ToList();
            return offered.FirstOrDefault(i => i.Name == name) ?? offered.First(i => i.OldName == name);
        }

        private static string NameNow(string old) => Item(old).Name;

        /// <summary>The open Build menu, on the tab that has this thing.</summary>
        private IEnumerator ToTab(ModPlayer p, string name)
        {
            KitProbe.Window(p).TabId = Item(name).Tab;
            yield return Wait(0.5f);
        }

        private IEnumerator PutNew(ModPlayer p, Vector3 target)
        {
            yield return LookAt(p, target);
            yield return Wait(0.8f);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
        }

        /// <summary><see cref="PutNew"/> where it's refused: watches for the reason from the press on.</summary>
        private IEnumerator PutRefused(ModPlayer p, Vector3 target, string line, Outcome seen)
        {
            yield return LookAt(p, target);
            yield return Wait(0.8f);
            yield return TapSeeing(p, ModFlyButton.Use, line, seen);
            yield return Wait(0.3f);
        }

        /// <summary>Home, so the open ground unloads and takes the new pieces with it.</summary>
        private IEnumerator LeaveNew(Outcome result)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return GoHome(result);
            if (!result.Ok) { Check("new: the couch house is reached", false, result.Detail); yield break; }
            var gone = new Outcome();
            yield return Until(() => NewOnes().Count == 0, 40f, gone);
            Check("new: with the open ground unloaded no new piece is left", gone.Ok, NewState());
        }

        private IEnumerator ReturnNew(Outcome result)
        {
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), result);
            if (!result.Ok) Check("new: the open ground is reached again", false, result.Detail);
        }

        /// <summary>Exactly the remembered pieces, each once, at its place, fixed and in its colour.</summary>
        private IEnumerator NewThere(string when)
        {
            yield return WaitFor(() => _new.All(s => NewOf(s.Prefab) is ModWorldObject o && !o.IsHeld && o.IsFixed), 45f);
            yield return Wait(2f);
            var wrong = new List<string>();
            foreach (var s in _new)
            {
                var o = NewOf(s.Prefab);
                if (o == null) { wrong.Add($"{s.Name} missing"); continue; }
                float off = Vector3.Distance(o.GameObject.transform.position, s.Position);
                float turned = Quaternion.Angle(o.GameObject.transform.rotation, s.Rotation);
                // A tracked double anywhere that's loaded, then a copy without our mark at this place.
                int count = NewOnes().Count(x => x.IsValid && x.Origin.PrefabId == s.Prefab);
                int plain = ObjectsNear(s.Prefab, s.Position, 2f);
                bool marked = Marked(o), active = o.GameObject.activeInHierarchy;
                bool colour = Overlay.ColourParts(o) == 0 || Is(o, "red");
                if (off > 0.02f || turned > 0.5f || !o.IsFixed || o.IsHeld || count != 1 || plain != 0 || !marked || !active || !colour)
                    wrong.Add($"{s.Name} off {off:F3} m, {turned:F1} deg, fixed {o.IsFixed}, held {o.IsHeld}, {count} of it, {plain} without the mark, marked {marked}, active {active}, painted '{Painted(o) ?? "-"}'");
            }
            var strays = Strays();
            Check($"new: {when}, exactly {_new.Count} are there, at their places and in their colours",
                wrong.Count == 0 && strays.Count == 0 && NewOnes().Count == _new.Count && NewRecords().Count == _new.Count,
                $"{string.Join("; ", wrong.ToArray())} {strays.Count} stray(s) [{string.Join(", ", strays.Select(g => $"{g.name} at {g.transform.position:F2}").ToArray())}], {NewState()}");
        }

        // ------------------------------------------------------------------ the rows

        /// <summary>
        /// The word 'new': these checks alone, after what the full run has done before them that they need: the store, the
        /// count of objects that appear while travelling, and a world with no changes.
        /// </summary>
        private IEnumerator NewOnlyChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            try
            {
                ComputeMask();
                _store = (ModWorldStore)OverlayStore.GetValue(null);
                _file = StorePath();
                yield return WaitFor(() => Overlay.CanEdit, 10f);
                yield return Guard("build: a clean world", CleanWorld(), 400f);
                yield return Guard("build: new furniture", NewPieceChecks(), 2400f);
            }
            finally
            {
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
                ModWorldObjects.Appeared -= count;
            }
        }

        private IEnumerator NewPieceChecks()
        {
            yield return Home();
            var reached = new Outcome();
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            _new.Clear();
            var p = Player(0);
            _field = OnGround(LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp);
            try
            {
                yield return Guard("new: take each of the five", NewTake(), 400f);
                yield return Guard("new: Back on a new one", NewBack(), 200f);
                yield return Guard("new: reloads", NewReloads(), 500f);
                yield return Guard("new: over a square's border", NewBorder(), 300f);
                yield return Guard("new: loose, and destroyed", NewLoose(), 500f);
                yield return Guard("new: delete from the air", NewDelete(), 300f);
                yield return Guard("new: offline only", NewGuest(), 300f);
                yield return Guard("new: an interior", NewRefused(), 300f);
                yield return Guard("new: a mission spot", NewOnSpot(), 300f);
                yield return Guard("new: the list, and an unknown piece", NewList(), 400f);
            }
            finally
            {
                Hook("PretendGuest").SetValue(null, false);
                BuildMode.CameraOf(p)?.Stop();
                KitProbe.Window(p)?.Close();
                ModMenu.Close(p);
            }
            foreach (var c in NewRecords()) Overlay.Delete(c);
            yield return Wait(2f);
            Check("new: no new piece is left at the end", NewRecords().Count == 0, NewState());
        }

        private IEnumerator NewTake()
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            // The five old pieces only: NewPieceIds is the whole catalogue, far too many to take one by one.
            var names = Catalogue.OldPieces.Select(Overlay.NewPieceName).ToList();
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            var wanted = new List<string>(names)
            {
                HouseName, Overlay.ShapeName(BuildMode.SeaKey), Overlay.ShapeName(BuildMode.JettyKey), Overlay.ShapeName(BuildMode.SpawnKey),
            };
            var missing = new List<string>();
            bool opened = KitProbe.Window(p)?.Title == BuildMenu.Title;
            foreach (var wantedName in wanted)
            {
                if (!opened) break;
                yield return ToTab(p, wantedName);
                if (!KitProbe.Focus(p, wantedName)) missing.Add(wantedName);
            }
            Check("new: Y opens 'Build' with the small house, the platform, the jetty, the spawn point and the five pieces in their tabs",
                opened && missing.Count == 0, $"window '{KitProbe.Window(p)?.Title}', not found: {string.Join(", ", missing.ToArray())}");
            yield return Shot("new-window");
            KitProbe.Window(p)?.Close();
            yield return Wait(0.8f);
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                int records = NewRecords().Count;
                var got = new Outcome();
                yield return TakeNew(p, name, got);
                var o = BuildMode.HeldBy(p);
                Check($"new: {name} arrives carried, without colliders and not yet in the file",
                    got.Ok && o != null && o.IsSpawned && o.IsHeld && !Solid(o) && Overlay.NameOf(o) == name && NewRecords().Count == records,
                    $"held {Named(o)}, {NewState()}");
                if (o == null) continue;
                yield return PutNew(p, OnGround(_field + new Vector3((i - 2) * 2.5f, 0f, 4f)));
                bool down = BuildMode.HeldBy(p) == null && o.IsValid && !o.IsHeld && o.IsFixed;
                Check($"new: {name} is put down, fixed and recorded", down && Solid(o) && Body(o).isKinematic && NewRecords().Count == records + 1,
                    $"down {down}, shows '{NotifyText(LocalPc(), "Upper center")}', {NewState()}");
                if (!down) { yield return Tap(p, ModFlyButton.Back); continue; }
                if (Overlay.ColourParts(o) > 0)
                {
                    bool set = Overlay.SetColour(o, 1, "red");
                    yield return Wait(0.5f);
                    Check($"new: {name} takes a colour", set && Is(o, "red"), $"set {set}, painted '{Painted(o) ?? "-"}'");
                }
                Remember(o);
            }
            yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 4f)));
            yield return Wait(0.5f);
            yield return Shot("new-five");
        }

        private IEnumerator NewBack()
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            int records = NewRecords().Count, spawned = NewOnes().Count;
            var got = new Outcome();
            yield return TakeNew(p, "Couch 1", got);
            if (!got.Ok) { Check("new: a sixth piece is carried", false, NewState()); yield break; }
            var o = BuildMode.HeldBy(p);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("new: Back on one never put down takes it away, with no record, and building goes on",
                !o.IsValid && BuildMode.HeldBy(p) == null && Flying(p) && NewRecords().Count == records && NewOnes().Count == spawned,
                $"valid {o.IsValid}, flying {Flying(p)}, {NewState()}");
        }

        private IEnumerator NewReloads()
        {
            var reached = new Outcome();
            for (int i = 1; i <= 2; i++)
            {
                yield return LeaveNew(reached);
                if (!reached.Ok) yield break;
                yield return ReturnNew(reached);
                if (!reached.Ok) yield break;
                yield return NewThere($"after area reload {i}");
            }
            yield return ReloadWorld(reached);
            if (!reached.Ok) { Check("new: the world reloads", false); yield break; }
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return NewThere("after a world reload");
            var over = new Outcome();
            yield return OverField(_field, over);
            if (!over.Ok) yield break;
            yield return LookAt(Player(0), OnGround(_field + new Vector3(0f, 0f, 4f)));
            yield return Wait(0.5f);
            yield return Shot("new-reload");
            BuildMode.CameraOf(Player(0))?.Stop();
        }

        private IEnumerator NewBorder()
        {
            var chair = NewOf(PrefabOf("Chair 1"));
            if (chair == null) { Check("new: the chair is there for the border", false, NewState()); yield break; }
            var from = chair.GameObject.transform.position;
            var turn = chair.GameObject.transform.rotation;
            var home = WorldManager.WorldToChunkSpace(from);
            if (!chair.Hold()) { Check("new: the chair is picked up for the border", false); yield break; }
            // How far its pivot is above its lowest point.
            float lift = from.y - Bottom(chair, out _);
            bool done = false;
            var target = from;
            var ways = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
            foreach (var way in ways)
            {
                if (done) break;
                int i = 1;
                while (i <= 200 && WorldManager.WorldToChunkSpace(from + way * i).Equals(home)) i++;
                var there = from + way * (i + 4);
                var ground = Ground(there.x, there.z);
                if (i > 200 || ground == null || ModWorld.AreaAt(ground.Value) == null) continue;
                target = ground.Value + Vector3.up * (lift + 0.02f);
                var answer = ModRespawnResult.Failed;
                Overlay.Move(chair, target, turn, r => answer = r);
                yield return Wait(1f);
                done = answer == ModRespawnResult.Done;
                Info($"[new] over the border {way}: {answer}, {Vector3.Distance(from, target):F0} m away");
            }
            if (!done)
            {
                chair.CancelHold();
                Check("new: a new piece is put down in the next square", false, NewState());
                yield break;
            }
            Remember(chair);
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return NewThere("with the chair carried over its square's border");
        }

        private IEnumerator NewLoose()
        {
            string prefab = PrefabOf("Table 1");
            var table = NewOf(prefab);
            var saved = _new.FirstOrDefault(s => s.Prefab == prefab);
            if (table == null || saved == null) { Check("new: the table is there to let loose", false, NewState()); yield break; }
            bool loosened = Overlay.Loosen(table);
            var at = table.GameObject.transform.position;
            yield return Wait(1f);
            var rb = Body(table);
            var to = at + new Vector3(1.5f, 0.1f, 0f);
            table.GameObject.transform.position = to;
            rb.position = to;
            rb.WakeUp();
            yield return Wait(2f);
            float pushed = Level(table.GameObject.transform.position, at);
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => NewOf(prefab) is ModWorldObject o && !o.IsHeld && !Body(o).isKinematic, 30f);
            yield return Wait(2f);
            table = NewOf(prefab);
            var record = NewRecords().FirstOrDefault(c => c.Name == NameNow("Table 1"));
            float off = table != null ? Level(table.GameObject.transform.position, at) : -1f;
            Check("new: a loose one that was pushed is back where it was let loose, and still loose",
                loosened && pushed > 0.8f && table != null && off <= 0.3f && !Body(table).isKinematic && record != null && !record.Fixed
                    && Vector3.Distance(record.Where, at) <= 0.02f,
                $"loosened {loosened}, pushed {pushed:F2} m, back {off:F2} m off, {NewState()}");
            if (table == null) yield break;

            table.GameObject.GetComponent<DynamicObject>().networkObject.Destroy();
            yield return Wait(5f);
            Check("new: destroyed, it doesn't come back while its square stays loaded", NewOf(prefab) == null && NewRecords().Any(c => c.Name == NameNow("Table 1")), NewState());
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => NewOf(prefab) != null, 30f);
            yield return Wait(3f);
            int count = NewOnes().Count(o => o.Origin.PrefabId == prefab);
            int stray = Strays().Count;
            Check("new: after a reload there is exactly one of it again", count == 1 && stray == 0, $"{count} of it, {stray} stray(s), {NewState()}");
        }

        private IEnumerator NewDelete()
        {
            var p = Player(0);
            var pc = LocalPc();
            string prefab = PrefabOf("TV 1");
            var tv = NewOf(prefab);
            if (tv == null) { Check("new: the TV is there to delete", false, NewState()); yield break; }
            var begun = new Outcome();
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            yield return LookAt(p, Box(tv.GameObject).center);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            var rows = KitProbe.Rows(p);
            Check("new: X in build mode opens the piece's window",
                KitProbe.Window(p)?.Title == NameNow("TV 1") && rows.Any(r => r.Label == "Physics") && rows.Any(r => r.Label == "Delete") && Infos(p).Contains(FurnitureWindow.FixedNote) && Fit(rows),
                $"window '{KitProbe.Window(p)?.Title}', '{Infos(p)}'; {Rows(p)}");
            yield return Shot("new-change");
            int records = NewRecords().Count;
            // One thing goes at once: undo brings it back.
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            bool asked = PromptButton(DeleteQuestion.Keep) != null;
            var feed = NotifyFeed(pc);
            Check("new: 'Delete' deletes it without asking, record and all, and says so",
                pressed && !asked && !tv.IsValid && NewRecords().Count == records - 1 && KitProbe.Window(p) == null && feed.Contains($"Deleted {NameNow("TV 1")}."),
                $"pressed {pressed}, asked {asked}, valid {tv.IsValid}, feed [{string.Join("; ", feed.ToArray())}], {NewState()}");
            _new.RemoveAll(s => s.Prefab == prefab);
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => NewOnes().Count >= _new.Count, 30f);
            yield return Wait(3f);
            int stray = Strays().Count;
            Check("new: the deleted one is still gone after a reload", NewOf(prefab) == null && stray == 0 && NewOnes().Count == _new.Count && NewRecords().Count == _new.Count,
                $"{stray} stray(s), {NewState()}");
        }

        /// <summary>
        /// A guest joins (the toolkit's test hook). True once the builder is out of build mode. With <paramref name="told"/>,
        /// that one also says whether the builder was told why.
        /// </summary>
        private IEnumerator Guest(ModPlayer p, Outcome result, Outcome told = null)
        {
            Hook("PretendGuest").SetValue(null, true);
            if (told != null) yield return Seeing(OfflineLine, told, 3f);   // a guest is noticed within a second or so
            yield return Until(() => !Flying(p), 3f, result);
            yield return Wait(1f);
        }

        private IEnumerator NewGuest()
        {
            var p = Player(0);
            var couch = NewOf(PrefabOf("Couch 1"));
            var lamp = NewOf(PrefabOf("Jelly Lamp"));
            if (couch == null || lamp == null) { Check("new: the pieces are there for the guest", false, NewState()); yield break; }
            int records = NewRecords().Count, spawned = NewOnes().Count;

            // ---- carrying a saved piece ----
            var begun = new Outcome();
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            var at = couch.GameObject.transform.position;
            var held = new Outcome();
            yield return PickUp(LocalPc(), p, couch, held);
            if (!held.Ok) { Check("offline only: a saved piece is picked up", false); yield break; }
            yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 8f)));
            yield return Wait(0.6f);
            var gone = new Outcome();
            yield return Guest(p, gone);
            yield return Shot("offline-guest");
            Check("offline only: with a guest the builder is out of build mode and the carried piece is put back",
                gone.Ok && Overlay.WhyNot == OfflineLine && couch.IsValid && !couch.IsHeld && couch.IsFixed && Vector3.Distance(couch.GameObject.transform.position, at) <= 0.02f
                    && NewRecords().Count == records && NewOnes().Count == spawned,
                $"left {gone.Ok}, WhyNot '{Overlay.WhyNot}', held {couch.IsHeld}, off {Vector3.Distance(couch.GameObject.transform.position, at):F3} m, {NewState()}");
            BuildMode.Start(p);
            var seen = new Outcome();
            yield return Seeing(OfflineLine, seen);
            string said = NotifyText(LocalPc(), "Upper center");
            yield return Shot("offline-start");
            Check("offline only: building doesn't start and says why, and the saved pieces stay as they were",
                !Flying(p) && seen.Ok && _new.Where(s => s.Name != NameNow("Table 1")).All(s => NewOf(s.Prefab) is ModWorldObject o && o.IsFixed && Vector3.Distance(o.GameObject.transform.position, s.Position) <= 0.02f),
                $"flying {Flying(p)}, line seen {seen.Ok}, then '{said}', {NewState()}");
            // The reason is written on the Furniture page too.
            yield return OpenFurniture(p);
            Check("offline only: the Furniture page says why", Infos(p).Contains(OfflineLine), $"'{Infos(p)}'; {Rows(p)}");
            yield return Shot("offline-page");
            ModMenu.Close(p);
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);

            // ---- carrying a new one ----
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            var got = new Outcome();
            yield return TakeNew(p, "TV 1", got);
            var fresh = BuildMode.HeldBy(p);
            if (fresh == null) { Check("offline only: a new piece is carried", false); yield break; }
            yield return Guest(p, gone);
            Check("offline only: a piece never put down is taken away", gone.Ok && !fresh.IsValid && NewRecords().Count == records && NewOnes().Count == spawned,
                $"left {gone.Ok}, valid {fresh.IsValid}, {NewState()}");
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);

            // ---- a piece's window, and the list of new pieces ----
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            yield return LookAt(p, Box(lamp.GameObject).center);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            bool window = KitProbe.Window(p) != null;
            yield return Guest(p, gone);
            Check("offline only: the piece's window closes",
                window && gone.Ok && KitProbe.Window(p) == null && lamp.IsValid && NewRecords().Count == records,
                $"window {window} -> {KitProbe.Window(p) != null}, {NewState()}");
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            window = KitProbe.Window(p) != null;
            yield return Guest(p, gone);
            Check("offline only: the list of new pieces closes", window && gone.Ok && KitProbe.Window(p) == null, $"window {window} -> {KitProbe.Window(p) != null}, left {gone.Ok}");
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);
        }

        private IEnumerator NewRefused()
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return OverField(_field, begun);
            if (!begun.Ok) yield break;
            int records = NewRecords().Count;
            // A floor in a scene named like an interior's: what a new piece is over there.
            var spot = OnGround(_field + new Vector3(0f, 0f, -5f));
            Scene scene = default;
            GameObject floor = null;
            try
            {
                scene = SceneManager.CreateScene("WobblyIsland_Special_SelfTest");
                floor = new GameObject("ST interior floor");
                floor.AddComponent<BoxCollider>().size = new Vector3(3f, 0.2f, 3f);
                floor.transform.position = spot + Vector3.up * 0.15f;
                var under = Physics.RaycastAll(spot + Vector3.up * 2f, Vector3.down, 5f, _mask, QueryTriggerInteraction.Ignore)
                    .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                if (under.Count > 0) floor.layer = under[0].collider.gameObject.layer;
                SceneManager.MoveGameObjectToScene(floor, scene);
            }
            catch (Exception e)
            {
                Skip("new: an interior refuses a new piece", "no test scene could be made: " + e.Message);
                if (floor != null) UnityEngine.Object.Destroy(floor);
                floor = null;
            }
            if (floor == null) yield break;
            try
            {
                var got = new Outcome();
                yield return TakeNew(p, "TV 1", got);
                var o = BuildMode.HeldBy(p);
                if (o == null) { Check("new: a piece is carried to the interior", false); yield break; }
                var seen = new Outcome();
                yield return PutRefused(p, spot + Vector3.up * 0.25f, BuildMode.InteriorLine, seen);
                Check("new: over an interior a new piece isn't put down, and it says why",
                    seen.Ok && BuildMode.HeldBy(p) == o && o.IsHeld && NewRecords().Count == records,
                    $"line seen {seen.Ok}, then '{NotifyText(LocalPc(), "Upper center")}', below '{ModWorld.SceneBelow(o.GameObject.transform.position)}', held {Named(BuildMode.HeldBy(p))}, {NewState()}");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            finally
            {
                UnityEngine.Object.Destroy(floor);
                SceneManager.UnloadSceneAsync(scene);
            }
        }

        private IEnumerator NewOnSpot()
        {
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            var reached = new Outcome();
            yield return Travel(SpotAt.x, SpotAt.z, () => Ground(SpotAt.x, SpotAt.z - 5f), reached);
            if (!reached.Ok) { Check("new: the mission spot is reached", false, reached.Detail); yield break; }
            var begun = new Outcome();
            yield return OverField(OnGround(SpotAt - Vector3.forward * 5f), begun);
            if (!begun.Ok) yield break;
            int records = NewRecords().Count;
            var got = new Outcome();
            yield return TakeNew(p, "TV 1", got);
            var o = BuildMode.HeldBy(p);
            if (o == null) { Check("new: a piece is carried to the mission spot", false); yield break; }
            var seen = new Outcome();
            yield return PutRefused(p, SpotAt, BuildMode.SpotLine, seen);
            Check("new: a mission spot refuses a new piece, and says why",
                Overlay.Protected && seen.Ok && BuildMode.HeldBy(p) == o && o.IsHeld && NewRecords().Count == records,
                $"protected {Overlay.Protected}, line seen {seen.Ok}, then '{NotifyText(LocalPc(), "Upper center")}', at {o.GameObject.transform.position:F2}, held {Named(BuildMode.HeldBy(p))}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            BuildMode.CameraOf(p)?.Stop();
        }

        private IEnumerator NewList()
        {
            var p = Player(0);
            var reached = new Outcome();
            // Away first: the store is reloaded only while none of the new pieces is in the world.
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            _store.Flush();
            var text = FileText();
            var at = _field + new Vector3(0f, 0f, 12f);
            var record = "{\"id\":\"st-unknown\",\"kind\":\"prop\",\"key\":\"" + UnknownPrefab + "\",\"name\":\"Mystery\",\"pos\":["
                + string.Join(",", new[] { at.x, at.y, at.z }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)).ToArray())
                + "],\"rot\":[0,0,0,1],\"physics\":false}";
            int end = text.LastIndexOf(']');
            bool saved = end > 0 && _store.Save(text.Substring(0, end) + "," + record + text.Substring(end));
            _store.Flush();
            StoreDo("UnloadNow");
            StoreDo("LoadNow");
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return WaitFor(() => NewOnes().Count >= _new.Count, 30f);
            yield return Wait(3f);
            _store.Flush();
            var unknown = NewRecords().FirstOrDefault(c => c.Id == "st-unknown");
            Check("new: a piece this version doesn't know is listed as not found, kept in the file, and nothing is made for it",
                saved && unknown != null && unknown.Status == OverlayStatus.NotFound && NewOnes().Count == _new.Count && FileText().Contains("st-unknown"),
                $"saved {saved}, {NewState()}");

            yield return OpenFurniture(p);
            KitProbe.Press(p, $"Your changes ({Overlay.ChangeCount})");
            yield return Wait(0.6f);
            bool opened = KitProbe.Press(p, NameNow("Couch 1"));
            yield return Wait(0.6f);
            var rows = KitProbe.Rows(p);
            Check("new: a new piece's page says it was placed and only offers Delete",
                opened && Infos(p).StartsWith("Placed") && rows.Count(r => r.Kind == "button") == 1 && rows.Any(r => r.Label == "Delete" && r.Enabled) && Fit(rows),
                $"opened {opened}, '{Infos(p)}'; {Rows(p)}");
            yield return Shot("new-list-item");
            KitProbe.Back(p);
            yield return Wait(0.6f);
            opened = KitProbe.Press(p, "Mystery");
            yield return Wait(0.6f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            bool asked = PromptButton(DeleteQuestion.Keep) != null;
            _store.Flush();
            Check("new: Delete on the list takes the record away without asking, and the page says so",
                opened && pressed && !asked && !NewRecords().Any(c => c.Id == "st-unknown") && !FileText().Contains("st-unknown") && Infos(p).Contains("Deleted Mystery."),
                $"opened {opened}, pressed {pressed}, asked {asked}, '{Infos(p)}', {NewState()}");
            ModMenu.Close(p);
            yield return Wait(0.5f);
        }
    }
}
