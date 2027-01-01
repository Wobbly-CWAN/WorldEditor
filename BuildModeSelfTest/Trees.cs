// The Christmas trees. Edits go through Build Mode's build mode, window and page and
// MapOverlay's Overlay; reflection only reaches the toolkit's test hooks and drops a cached cut.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.Profiling;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string TreeScene = "WobblyIsland_4,2", ManyScene = "WobblyIsland_-2,-2";
        private const string CantTreeLine = "This tree can't be moved.";
        private const int PropsTriangles = 16488, TreeTriangles = 1445, RestTriangles = PropsTriangles - TreeTriangles, StarTriangles = 20;
        private static readonly Vector3 TreeAt = new Vector3(417.01f, 23.84f, 247.69f);
        // The middle of the tree as the game draws it (build run 4's two [tree] "drawn at" lines, less their shift).
        private static readonly Vector3 TreeMiddle = new Vector3(417.02f, 25.54f, 247.64f);
        private static readonly Vector3[] ManyAt =
        {
            new Vector3(-126.05f, 38.94f, -168.47f), new Vector3(-165.62f, 38.94f, -149.89f), new Vector3(-109.63f, 38.88f, -188.66f),
        };

        private Vector3? _viewStand;

        // ------------------------------------------------------------------ helpers

        private static FieldInfo Hook(string name) =>
            typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true)
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Static) ?? throw new MissingFieldException("WorldObjectsFeature." + name);

        private static void ForgetCut(string scene) => ((IDictionary)Hook("Cuts").GetValue(null)).Remove(scene);

        private static ModWorldObject TreeNear(Vector3 at) =>
            ModWorldObjects.All.FirstOrDefault(o => o.IsScenery && Vector3.Distance(o.Origin.Position, at) <= 0.1f);

        private static ModWorldObject Tree() => TreeNear(TreeAt);

        private static GameObject Part(GameObject root, string name)
        {
            var t = root != null ? root.transform.Find("ModdingToolkit " + name) : null;
            return t != null ? t.gameObject : null;
        }

        private static int Triangles(Mesh mesh) => mesh == null ? 0 : (int)(mesh.GetIndexCount(0) / 3);

        /// <summary>The triangles the part draws; 0 when it's off or has no mesh.</summary>
        private static int Shown(GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return 0;
            var r = go.GetComponent<MeshRenderer>();
            return r != null && r.enabled ? Triangles(go.GetComponent<MeshFilter>().sharedMesh) : 0;
        }

        private static List<MeshFilter> Filters(string scene, string meshName) =>
            UnityEngine.Object.FindObjectsOfType<MeshFilter>()
                .Where(f => f.gameObject.scene.name == scene && f.sharedMesh != null && f.sharedMesh.name == meshName).ToList();

        private static bool Draws(MeshFilter f)
        {
            var r = f.GetComponent<MeshRenderer>();
            return r != null && r.enabled;
        }

        /// <summary>What draws the couch house's square: the game's own mesh, or the one without the tree.</summary>
        private static bool Square(bool cut, out string detail)
        {
            var whole = Filters(TreeScene, "Props").Where(f => Triangles(f.sharedMesh) == PropsTriangles && Draws(f)).ToList();
            var rest = Filters(TreeScene, "Props without trees").Where(Draws).ToList();
            detail = $"whole 'Props' drawn {whole.Count}, without trees drawn {rest.Count}: "
                + string.Join(", ", rest.Select(f => $"'{f.name}' {Triangles(f.sharedMesh)} triangles").ToArray());
            return cut ? whole.Count == 0 && rest.Count == 1 && Triangles(rest[0].sharedMesh) == RestTriangles : whole.Count == 1 && rest.Count == 0;
        }

        private static MeshFilter OldStar() =>
            Filters(TreeScene, "YellowLight").FirstOrDefault(f =>
            {
                var r = f.GetComponent<MeshRenderer>();
                if (r == null || Triangles(f.sharedMesh) != StarTriangles) return false;
                var box = r.bounds;
                box.Expand(0.8f);
                return box.Contains(TreeAt + Vector3.up * 3.53f);
            });

        /// <summary>The tree's object in the couch house's square, deleted or not.</summary>
        private static CapsuleCollider TreeCapsule() =>
            UnityEngine.Object.FindObjectsOfType<CapsuleCollider>().FirstOrDefault(c => c.gameObject.scene.name == TreeScene
                && (c.name.StartsWith("ChristmasTree") || c.name.StartsWith("Christmas_Tree")));

        private static OverlayChange TreeChange() => Overlay.Changes.FirstOrDefault(c => c.Scenery);

        private static void Memory(string when)
        {
            try
            {
                using (var process = Process.GetCurrentProcess())
                    Info($"[tree] memory {when}: private {process.PrivateMemorySize64 >> 20} MB, working set {process.WorkingSet64 >> 20} MB, managed {GC.GetTotalMemory(false) >> 20} MB");
                Info($"[tree] memory {when}: Unity allocated {Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, graphics driver {Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20} MB");
            }
            catch (Exception e) { Info($"[tree] memory {when}: reading it failed: {e.Message}"); }
        }

        /// <summary>Waits for the cut, noting the slowest frame on the way.</summary>
        private IEnumerator WaitCut(string what, Func<bool> done, Outcome result)
        {
            float t0 = Time.realtimeSinceStartup, slowest = 0f;
            int frames = 0;
            bool ok = false;
            while (!ok && Time.realtimeSinceStartup - t0 < 15f)
            {
                yield return null;
                frames++;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                ok = done();
            }
            float took = Time.realtimeSinceStartup - t0;
            yield return null;
            slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            result.Ok = ok;
            result.Seconds = took;
            Info($"[tree] {what}: ready {ok} after {took:F2} s, {frames} frames, slowest frame {slowest * 1000f:F1} ms");
        }

        /// <summary>A free place a few metres from the tree with nothing between, for the game's own camera.</summary>
        private Vector3? ViewStand(Transform tree)
        {
            var front = Flat(CouchAt - TreeAt);
            foreach (float r in new[] { 3.5f, 3f, 4f, 2.5f, 2f })
                foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f, 65f, -65f, 90f, -90f, 130f, -130f, 180f })
                {
                    var p = TreeAt + Quaternion.Euler(0f, turn, 0f) * front * r;
                    var floors = Physics.RaycastAll(new Vector3(p.x, TreeAt.y + 1.5f, p.z), Vector3.down, 5f, _mask, QueryTriggerInteraction.Ignore)
                        .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                    if (floors.Count == 0 || Mathf.Abs(floors[0].point.y - TreeAt.y) > 0.25f) continue;
                    float floor = floors[0].point.y;
                    if (Physics.OverlapCapsule(new Vector3(p.x, floor + 0.47f, p.z), new Vector3(p.x, floor + 1.45f, p.z), 0.35f, _mask, QueryTriggerInteraction.Ignore)
                            .Any(c => !Ignored(c))) continue;
                    if (Between(new Vector3(p.x, floor + 1.3f, p.z), TreeAt + Vector3.up * 1.2f, tree).Count > 0) continue;
                    return new Vector3(p.x, floor, p.z);
                }
            return null;
        }

        /// <summary>The same view every time: the game's own camera behind the player, who stands facing the tree.</summary>
        private IEnumerator Still(string name)
        {
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            ModMenu.Close(p);
            yield return Wait(0.5f);
            if (_viewStand != null) yield return StandUp(LocalPc(), _viewStand.Value, TreeAt);
            Face(0, TreeAt, 5f);
            yield return Wait(2f);
            yield return Shot(name);
        }

        /// <summary>Starts building and flies to look at the tree from the couch's side.</summary>
        private IEnumerator OverTree(Outcome result)
        {
            var p = Player(0);
            yield return Begin(p, result);
            if (!result.Ok) yield break;
            yield return FlyTo(p, TreeAt + Flat(CouchAt - TreeAt) * 4f + Vector3.up * 2f);
        }

        /// <summary>Unloads the couch house's square and comes back.</summary>
        private IEnumerator TreeReload(Outcome result)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), result);
            if (!result.Ok) { Check("tree: open ground is reached", false, result.Detail); yield break; }
            var gone = new Outcome();
            yield return Until(() => ModWorldObjects.SceneLoad(TreeScene) == 0, 30f, gone);
            Check("tree: the couch house's square unloads", gone.Ok, $"load {ModWorldObjects.SceneLoad(TreeScene)}");
            yield return GoHome(result);
            if (!result.Ok) { Check("tree: the couch house is reached again", false, result.Detail); yield break; }
            yield return WaitFor(() => TreeCapsule() != null, 10f);
        }

        // ------------------------------------------------------------------ the rows

        private IEnumerator Trees()
        {
            var holiday = WobblyHolidayScriptableObject.GetCurrentHoliday();
            if (holiday != WobblyHoliday.Christmas) { Info($"[tree] skipped: the holiday is {holiday}"); yield break; }
            yield return Home();
            yield return Wait(1f);
            var p = Player(0);
            var tree = Tree();
            Check("tree: the couch house's tree is tracked, not yet cut loose",
                tree != null && !tree.IsReady && !tree.CantPrepare && ModWorldObjects.CanChangeScenery,
                $"tracked {tree != null}, ready {tree?.IsReady}, can't {tree?.CantPrepare}, scenery {ModWorldObjects.CanChangeScenery}");
            if (tree == null) yield break;
            using (var log = new LogCapture(true))
            {
                try
                {
                    yield return Guard("tree: leaving during the cut", TreeAbort(log), 300f);
                    yield return Guard("tree: point, move, cancel", TreeMove(), 300f);
                    yield return Guard("tree: a second visit and a world reload", TreeVisits(log), 600f);
                    yield return Guard("tree: delete and put back", TreeDelete(), 500f);
                    yield return Guard("tree: three in one square", TreeThree(log), 400f);
                    yield return Guard("tree: forced failures", TreeFaults(), 600f);
                    yield return Guard("tree: a guest", TreeGuest(), 300f);
                }
                finally
                {
                    Hook("PretendGuest").SetValue(null, false);
                    Hook("PrepareFault").SetValue(null, 0);
                    BuildMode.CameraOf(p)?.Stop();
                    KitProbe.Window(p)?.Close();
                    ModMenu.Close(p);
                }
            }
            var left = TreeChange();
            if (left != null) Overlay.Restore(left);
            yield return Wait(2f);
            Check("tree: no tree record is left", TreeChange() == null, Statuses());
            Memory("after the tree section");
        }

        private IEnumerator TreeAbort(LogCapture log)
        {
            var tree = Tree();
            if (tree == null) { Check("tree: there for the leaving test", false); yield break; }
            Memory("before the first cut");
            int from = log.Count;
            tree.Prepare();
            var reached = new Outcome();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
            Info($"[tree] on leaving, the cut had {(!tree.IsValid ? "an unloaded tree" : tree.IsReady ? "finished" : "not finished")}");
            var gone = new Outcome();
            yield return Until(() => ModWorldObjects.SceneLoad(TreeScene) == 0, 30f, gone);
            yield return GoHome(reached);
            yield return WaitFor(() => Tree() != null, 10f);
            var errors = log.Since(from).Where(l => l.StartsWith("[Error") || l.Contains("can't be cut loose")).ToList();
            foreach (var l in errors) Info($"[tree] error line: {l}");
            var ours = errors.Where(l => new[] { "[tree]", "world objects", "ModdingToolkit", "MapOverlay", "BuildMode" }.Any(l.Contains)).ToList();
            bool original = Square(false, out var drawn);
            Check("tree: leaving at once after Prepare logs no error, and on return the game's own mesh is drawn",
                gone.Ok && reached.Ok && Tree() != null && !Tree().CantPrepare && !Tree().IsReady && original && ours.Count == 0,
                $"unloaded {gone.Ok}, back {reached.Ok}, tree {Tree() != null}, ready {Tree()?.IsReady}, {drawn}, {ours.Count} error line(s) of ours");
            // So that the next cut is a fresh one, read from the graphics card.
            ForgetCut(TreeScene);
        }

        private IEnumerator TreeMove()
        {
            var tree = Tree();
            var p = Player(0);
            var pc = LocalPc();
            if (tree == null) { Check("tree: there for the move", false); yield break; }
            _viewStand = ViewStand(tree.GameObject.transform);
            Check("tree: there is a free place to look at it from", _viewStand != null);
            yield return Still("tree-before");
            Check("tree: it isn't cut by looking at it on foot", !tree.IsReady && !tree.CantPrepare, $"ready {tree.IsReady}, can't {tree.CantPrepare}");

            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            if (stand != null) yield return StandUp(pc, stand.Value, TreeAt);
            var begun = new Outcome();
            yield return OverTree(begun);
            if (!begun.Ok) yield break;
            var home = tree.GameObject.transform.position;
            var homeTurn = tree.GameObject.transform.rotation;
            var centre = Box(tree.GameObject).center;
            yield return Wait(0.5f);

            // ---- point at it ----
            var aim = BuildMode.CameraOf(p).Aim;
            var d = centre - aim.origin;
            KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(aim.direction), Yaw(d)) / 5f, -(Pitch(d) - Pitch(aim.direction)) / 5f));
            var cut = new Outcome();
            yield return WaitCut("cut by pointing", () => tree.IsReady || tree.CantPrepare, cut);
            yield return Wait(0.5f);
            bool found = Flying(p) && ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) == tree;
            int outlined = Outlined();
            Check("tree: pointed at, it's ready within 2 s and outlined", cut.Ok && tree.IsReady && cut.Seconds <= 2f && found && outlined == 1,
                $"ready {tree.IsReady} after {cut.Seconds:F2} s, can't {tree.CantPrepare}, pointed at {found}, outlined {outlined}");
            if (!tree.IsReady) yield break;
            Memory("after the first cut");
            bool square = Square(true, out var drawn);
            var visual = Part(tree.GameObject, "tree");
            var star = Part(tree.GameObject, "star");
            var old = OldStar();
            Check("tree: the square draws the mesh without the tree, and the tree and star their own", square && Shown(visual) == TreeTriangles
                && Shown(star) == StarTriangles && (old == null || !Draws(old)),
                $"{drawn}; tree {Shown(visual)}, star {Shown(star)} triangles, old star drawn {(old != null && Draws(old))}");
            if (visual == null || star == null) yield break;
            var middle = visual.GetComponent<MeshRenderer>().bounds.center;
            Check("tree: nothing has moved yet", Vector3.Distance(middle, TreeMiddle) <= 0.05f, $"middle {middle:F3}, {Vector3.Distance(middle, TreeMiddle):F3} m off");
            yield return Still("tree-cut");

            // ---- pick up, turn, put down ----
            if (stand != null) yield return StandUp(pc, stand.Value, TreeAt);
            yield return OverTree(begun);
            if (!begun.Ok) yield break;
            var shift = stand != null ? RoomBeside(tree.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(tree.GameObject, 1.5f, stand.Value, false) : null;
            if (shift == null) { Check("tree: there is 1.5 m of room beside it", false, $"stand {stand != null}"); yield break; }
            var root = tree.GameObject.transform;
            var capsule = TreeCapsule();
            var visualLocal = root.InverseTransformPoint(visual.GetComponent<MeshRenderer>().bounds.center);
            var starLocal = root.InverseTransformPoint(star.GetComponent<MeshRenderer>().bounds.center);
            var capsuleLocal = root.InverseTransformPoint(capsule.bounds.center);
            var held = new Outcome();
            yield return PickUp(pc, p, tree, held);
            Check("tree: Use picks it up", held.Ok, $"held {Named(BuildMode.HeldBy(p))}");
            if (!held.Ok) yield break;
            yield return Wait(0.3f);
            float shown = BuildMode.TurnOf(p);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return Wait(0.3f);
            float tapped = Mathf.DeltaAngle(shown, BuildMode.TurnOf(p));
            yield return LookAt(p, home + shift.Value);
            yield return Wait(0.8f);
            yield return Shot("tree-held");
            float turn = BuildMode.TurnOf(p);
            // Where Use is about to put it: what the view is on, straightened against a wall as the carried tree is.
            var expected = BuildModeMod.Aim.Place(BuildMode.CameraOf(p).Aim, tree.LocalBox, root.rotation, 0f, true,
                    new BuildModeMod.AimSurface(ModWorldObjects.Surface), out _);   // a cached one would need Build Mode wherever any of this class's are
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            bool down = BuildMode.HeldBy(p) == null && !tree.IsHeld && tree.IsFixed;
            var put = root.position;
            var putTurn = root.rotation;
            float angle = Quaternion.Angle(Quaternion.AngleAxis(turn, Vector3.up) * homeTurn, putTurn);
            float moved = Vector3.Distance(put, home);
            var change = TreeChange();
            Check("tree: it's put down about 1.5 m away, turned an eighth, fixed and recorded",
                down && Vector3.Distance(put, expected) <= 0.1f && moved > 0.3f && moved < 2.3f && Mathf.Abs(tapped - 45f) <= 20.5f && angle < 1f && change != null && change.Status == OverlayStatus.Applied,
                $"down {down}, {moved:F2} m, {Vector3.Distance(put, expected):F3} m from where aimed, tap {tapped:F1} deg, turn {turn:F1} and {angle:F1} off it, {Statuses()}");
            Physics.SyncTransforms();
            float offVisual = Vector3.Distance(visual.GetComponent<MeshRenderer>().bounds.center, root.TransformPoint(visualLocal));
            float offStar = Vector3.Distance(star.GetComponent<MeshRenderer>().bounds.center, root.TransformPoint(starLocal));
            float offCapsule = Vector3.Distance(capsule.bounds.center, root.TransformPoint(capsuleLocal));
            Check("tree: its picture, star and collider moved with it", offVisual <= 0.05f && offStar <= 0.05f && offCapsule <= 0.05f && capsule.enabled
                    && Shown(visual) == TreeTriangles && Shown(star) == StarTriangles,
                $"tree {offVisual:F3} m off, star {offStar:F3}, collider {offCapsule:F3}, enabled {capsule.enabled}, drawn {Shown(visual)}/{Shown(star)}");

            // ---- aim at the new place, then the old ----
            var side = Flat(Vector3.Cross(Vector3.up, Flat(put - home)));
            if (Vector3.Dot(side, CameraAt(p) - home) < 0f) side = -side;
            yield return FlyTo(p, home + side * 3.5f + Vector3.up * 1.8f);
            yield return LookAt(p, Box(tree.GameObject).center);
            yield return Wait(0.3f);
            bool there = ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) == tree;
            yield return LookAt(p, new Vector3(home.x, centre.y, home.z));
            yield return Wait(0.3f);
            bool atOld = ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, Overlay.CanChange) == tree;
            Check("tree: aimed at in its new place it's found, at its old spot it isn't", there && !atOld,
                $"new place {there}, old spot {atOld}, camera {CameraAt(p):F2}");

            // ---- pick up and cancel ----
            yield return PickUp(pc, p, tree, held);
            if (!held.Ok) { Check("tree: it's picked up again", false); yield break; }
            yield return LookAt(p, home);
            yield return Wait(0.6f);
            float carried = Vector3.Distance(root.position, put);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("tree: Back puts it back where it was, solid",
                !tree.IsHeld && tree.IsFixed && capsule.enabled && Vector3.Distance(root.position, put) <= 0.02f,
                $"carried {carried:F2} m, off {Vector3.Distance(root.position, put):F3} m, fixed {tree.IsFixed}, collider {capsule.enabled}");
            yield return Still("tree-moved");
        }

        /// <summary>The recorded tree once MapOverlay has applied it again; null when it hasn't.</summary>
        private IEnumerator Applied(Vector3 at, Outcome result)
        {
            yield return WaitCut("the recorded tree applied", () =>
            {
                var t = Tree();
                return t != null && t.IsReady && t.IsFixed && Vector3.Distance(t.GameObject.transform.position, at) <= 0.02f;
            }, result);
        }

        private IEnumerator TreeVisits(LogCapture log)
        {
            var tree = Tree();
            if (tree == null || !tree.IsFixed) { Check("tree: moved, for the second visit", false, Statuses()); yield break; }
            var put = tree.GameObject.transform.position;
            var reached = new Outcome();
            int from = log.Count;
            yield return TreeReload(reached);
            if (!reached.Ok) yield break;
            var applied = new Outcome();
            yield return Applied(put, applied);
            tree = Tree();
            float off = tree != null ? Vector3.Distance(tree.GameObject.transform.position, put) : -1f;
            bool cached = log.Since(from).Any(l => l.Contains($"[tree] {TreeScene}: from the cache"));
            var visual = tree != null ? Part(tree.GameObject, "tree") : null;
            var star = tree != null ? Part(tree.GameObject, "star") : null;
            Check("tree: on a second visit it's where it was put, from the cache, with tree and star drawn",
                applied.Ok && off <= 0.02f && cached && Shown(visual) == TreeTriangles && Shown(star) == StarTriangles,
                $"off {off:F4} m, cache {cached}, tree {Shown(visual)}, star {Shown(star)} triangles");
            yield return Still("tree-visit");

            yield return ReloadWorld(reached);
            if (!reached.Ok) { Check("tree: the world reloads", false); yield break; }
            yield return GoHome(reached);
            if (!reached.Ok) { Check("tree: the couch house is reached after the world reload", false, reached.Detail); yield break; }
            yield return Applied(put, applied);
            tree = Tree();
            off = tree != null ? Vector3.Distance(tree.GameObject.transform.position, put) : -1f;
            visual = tree != null ? Part(tree.GameObject, "tree") : null;
            star = tree != null ? Part(tree.GameObject, "star") : null;
            Check("tree: after a world reload it's where it was put, star drawn too",
                applied.Ok && off <= 0.02f && Shown(visual) == TreeTriangles && Shown(star) == StarTriangles,
                $"off {off:F4} m, tree {Shown(visual)}, star {Shown(star)} triangles, {Statuses()}");
            Memory("after the world reload");
        }

        private IEnumerator TreeDelete()
        {
            var p = Player(0);
            var tree = Tree();
            if (tree == null || !tree.IsReady) { Check("tree: ready, for Delete", false, Statuses()); yield break; }
            var root = tree.GameObject;
            var capsule = TreeCapsule();
            var visual = Part(root, "tree");
            var star = Part(root, "star");
            yield return StandUp(LocalPc(), _viewStand ?? _lastStand, TreeAt);
            FurnitureWindow.Open(p, tree);
            yield return Wait(1f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            pressed &= PromptButton(DeleteQuestion.Keep) == null;   // one thing is deleted without asking
            Check("tree: Delete in its window takes the tree, star and collider away",
                pressed && !tree.IsValid && capsule != null && !capsule.enabled && Shown(visual) == 0 && Shown(star) == 0 && TreeChange()?.Deleted == true,
                $"pressed {pressed}, valid {tree.IsValid}, collider {capsule?.enabled}, tree {Shown(visual)}, star {Shown(star)}, {Statuses()}");
            yield return Still("tree-deleted");

            var reached = new Outcome();
            yield return TreeReload(reached);
            if (!reached.Ok) yield break;
            var gone = new Outcome();
            yield return WaitCut("the deletion applied", () => TreeCapsule() != null && !TreeCapsule().enabled, gone);
            yield return Wait(1f);
            capsule = TreeCapsule();
            visual = capsule != null ? Part(capsule.gameObject, "tree") : null;
            star = capsule != null ? Part(capsule.gameObject, "star") : null;
            var old = OldStar();
            bool square = Square(true, out var drawn);
            Check("tree: still gone after an area reload",
                gone.Ok && Tree() == null && Shown(visual) == 0 && Shown(star) == 0 && square && (old == null || !Draws(old)),
                $"collider off {gone.Ok}, tree listed {Tree() != null}, tree {Shown(visual)}, star {Shown(star)}, {drawn}, {Statuses()}");

            yield return OpenFurniture(p);
            KitProbe.Press(p, $"Your changes ({Overlay.ChangeCount})");
            yield return Wait(0.6f);
            bool opened = KitProbe.Press(p, "Christmas Tree");
            yield return Wait(0.6f);
            pressed = KitProbe.Press(p, "Put back");
            yield return WaitFor(() => Tree() != null && TreeChange() == null, 20f);
            yield return Wait(1f);
            ModMenu.Close(p);
            tree = Tree();
            float off = tree != null ? Vector3.Distance(tree.GameObject.transform.position, TreeAt) : -1f;
            visual = tree != null ? Part(tree.GameObject, "tree") : null;
            star = tree != null ? Part(tree.GameObject, "star") : null;
            Check("tree: put back from the list, it's in its own place and its record is gone",
                opened && pressed && tree != null && off <= 0.02f && TreeChange() == null && TreeCapsule().enabled
                    && Shown(visual) == TreeTriangles && Shown(star) == StarTriangles,
                $"opened {opened}, pressed {pressed}, off {off:F3} m, tree {Shown(visual)}, star {Shown(star)}, {Statuses()}");
            yield return Still("tree-back");
        }

        private IEnumerator TreeThree(LogCapture log)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            var reached = new Outcome();
            yield return Travel(ManyAt[0].x, ManyAt[0].z, () =>
            {
                var first = TreeNear(ManyAt[0]);
                return (first != null ? Stand(first.GameObject, 1f) : null) ?? Ground(ManyAt[0].x, ManyAt[0].z + 4f);
            }, reached);
            if (!reached.Ok) { Check("tree: the square with three is reached", false, reached.Detail); yield break; }
            yield return WaitFor(() => ManyAt.All(a => TreeNear(a) != null), 10f);
            var trees = ManyAt.Select(TreeNear).ToArray();
            if (trees.Any(t => t == null)) { Check("tree: the three trees are tracked", false, string.Join(", ", trees.Select(t => (t != null).ToString()).ToArray())); yield break; }
            int from = log.Count;
            trees[0].Prepare();
            var cut = new Outcome();
            yield return WaitCut("cut of three trees", () => trees.All(t => t.IsReady) || trees.Any(t => t.CantPrepare), cut);
            yield return Wait(0.5f);
            int reads = log.Since(from).Count(l => l.Contains($"[tree] {ManyScene}: vertices "));
            var visuals = trees.Select(t => Part(t.GameObject, "tree")).ToArray();
            var stars = trees.Select(t => Part(t.GameObject, "star")).ToArray();
            Check("tree: three in one square are all ready after one read",
                cut.Ok && trees.All(t => t.IsReady) && reads == 1 && visuals.All(v => Shown(v) == TreeTriangles) && stars.All(s => Shown(s) == StarTriangles),
                $"ready {string.Join("/", trees.Select(t => t.IsReady.ToString()).ToArray())}, {reads} read(s), trees {string.Join("/", visuals.Select(v => Shown(v).ToString()).ToArray())}, "
                + $"stars {string.Join("/", stars.Select(s => Shown(s).ToString()).ToArray())}");
            Memory("after the second square's cut");
            if (!trees.All(t => t.IsReady) || visuals.Any(v => v == null) || stars.Any(s => s == null)) yield break;

            Vector3 Middle(GameObject go) => go.GetComponent<MeshRenderer>().bounds.center;
            var before = visuals.Select(Middle).ToArray();
            var starBefore = stars.Select(Middle).ToArray();
            var at = trees[0].GameObject.transform.position;
            bool moved = trees[0].Fix(at + Vector3.right, trees[0].GameObject.transform.rotation);
            yield return Wait(1f);
            bool stayed = true, starred = true;
            for (int i = 1; i < 3; i++)
            {
                stayed &= Vector3.Distance(Middle(visuals[i]), before[i]) <= 0.02f && Vector3.Distance(Middle(stars[i]), starBefore[i]) <= 0.02f;
                starred &= Shown(stars[i]) == StarTriangles;
            }
            starred &= Shown(stars[0]) == StarTriangles;
            float shifted = Vector3.Distance(Middle(visuals[0]), before[0]), starShifted = Vector3.Distance(Middle(stars[0]), starBefore[0]);
            Check("tree: one of the three moves with its star, the other two stay",
                moved && Mathf.Abs(shifted - 1f) <= 0.05f && Mathf.Abs(starShifted - 1f) <= 0.05f && stayed && starred,
                $"moved {moved}, tree {shifted:F3} m, star {starShifted:F3} m, others stayed {stayed}, stars drawn {starred}");
            trees[0].PutBack();
            yield return Wait(0.5f);
        }

        private IEnumerator TreeFaults()
        {
            var p = Player(0);
            var why = CantTreeLine;
            foreach (int fault in new[] { 1, 2 })
            {
                string what = fault == 1 ? "the read throws" : "the drawing throws";
                var reached = new Outcome();
                yield return TreeReload(reached);
                if (!reached.Ok) yield break;
                var tree = Tree();
                if (tree == null || tree.IsReady || tree.CantPrepare || TreeChange() != null)
                {
                    Check($"tree: a fresh tree for the forced failure ({what})", false, $"tree {tree != null}, ready {tree?.IsReady}, can't {tree?.CantPrepare}, {Statuses()}");
                    yield break;
                }
                var at = tree.GameObject.transform.position;
                ForgetCut(TreeScene);
                Hook("PrepareFault").SetValue(null, fault);
                tree.Prepare();
                var cut = new Outcome();
                yield return WaitCut($"forced failure, {what}", () => tree.IsReady || tree.CantPrepare, cut);
                yield return Wait(1f);
                int left = (int)Hook("PrepareFault").GetValue(null);
                Hook("PrepareFault").SetValue(null, 0);
                bool original = Square(false, out var drawn);
                var star = OldStar();
                var ours = Resources.FindObjectsOfTypeAll<MeshFilter>()
                    .Where(f => f.gameObject.scene.name == TreeScene && f.name.StartsWith("ModdingToolkit ")).Select(f => f.name).ToArray();
                Check($"tree: when {what}, everything stays as the game made it",
                    left == 0 && tree.CantPrepare && !tree.IsReady && original && star != null && Draws(star) && ours.Length == 0
                        && Vector3.Distance(tree.GameObject.transform.position, at) <= 0.001f && TreeCapsule().enabled,
                    $"fault taken {left == 0}, can't {tree.CantPrepare}, {drawn}, star drawn {(star != null && Draws(star))}, of ours left [{string.Join(", ", ours)}]");

                yield return WaitFor(() => NotifyText(LocalPc(), "Upper center") != why, 10f);
                var begun = new Outcome();
                yield return OverTree(begun);
                if (!begun.Ok) yield break;
                yield return LookAt(p, Box(tree.GameObject).center);
                yield return Wait(0.5f);
                var seen = new Outcome();
                yield return TapSeeing(p, ModFlyButton.Use, why, seen);
                Check($"tree: when {what}, Use says it can't be moved",
                    seen.Ok && BuildMode.HeldBy(p) == null,
                    $"line seen {seen.Ok}, then '{NotifyText(LocalPc(), "Upper center")}', held {Named(BuildMode.HeldBy(p))}");
                BuildMode.CameraOf(p)?.Stop();
            }
        }

        private IEnumerator TreeGuest()
        {
            var reached = new Outcome();
            yield return TreeReload(reached);
            if (!reached.Ok) yield break;
            var tree = Tree();
            if (tree == null) { Check("tree: there for the guest test", false); yield break; }
            tree.Prepare();
            var cut = new Outcome();
            yield return WaitCut("cut before the guest test", () => tree.IsReady || tree.CantPrepare, cut);
            if (!tree.IsReady) { Check("tree: ready for the guest test", false, $"can't {tree.CantPrepare}"); yield break; }
            var root = tree.GameObject.transform;
            var home = root.position;
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var shift = stand != null ? RoomBeside(tree.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(tree.GameObject, 1.5f, stand.Value, false) : null;
            var target = home + (shift ?? Vector3.right * 1.5f);
            bool fixedIt = tree.Fix(target, root.rotation) && Overlay.Fix(tree);
            yield return Wait(1.5f);
            if (!fixedIt) { Check("tree: moved for the guest test", false, Statuses()); yield break; }
            Hook("PretendGuest").SetValue(null, true);
            var back = new Outcome();
            yield return Until(() => Vector3.Distance(root.position, home) <= 0.02f, 2f, back);
            Check("tree: with a guest there the moved tree is home within 2 s", back.Ok, $"after {back.Seconds:F2} s, {Vector3.Distance(root.position, home):F3} m off, {Statuses()}");
            yield return Wait(1.5f);
            Hook("PretendGuest").SetValue(null, false);
            var again = new Outcome();
            yield return Until(() => Vector3.Distance(root.position, target) <= 0.02f && tree.IsFixed, 3f, again);
            Check("tree: once the guest is gone it's in its new place again within 3 s", again.Ok,
                $"after {again.Seconds:F2} s, {Vector3.Distance(root.position, target):F3} m off, fixed {tree.IsFixed}, {Statuses()}");
            var change = TreeChange();
            if (change != null) Overlay.Restore(change);
            yield return Wait(2f);
        }
    }
}
