// Run A2 section 8: undo and redo (slice 4). The game's couch and tree at home, then new pieces, a house, hands, two
// players, a delete in a mission place and a blocked move, then a world reload. Everything is compared as a set of record lines,
// so no part needs the file to be empty; the section ends by looking for every game thing it found at the start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string RunaHouseButton = "Delete whole building";

        private IEnumerator RunaA2Undo()
        {
            var at = new Outcome();
            yield return GoHome(at);
            if (!at.Ok) { Check("runa undo: the couch house is reached", false, at.Detail); yield break; }
            // A fresh house: no records, and the area loaded again, so nothing of the earlier sections is left in it.
            yield return RunaWait(() => NewOnes().Count == 0, 40f, "no piece of ours left in the world");
            var type = typeof(Overlay).Assembly.GetType("MapOverlay.MapFile");
            var write = type.GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Check("runa undo: an empty list is written", UseFile((string)write.Invoke(Activator.CreateInstance(type, true), null)));
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), at);
            yield return GoHome(at);
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");

            var things = ModWorldObjects.All.Where(o => o.IsValid && !o.IsSpawned && Vector3.Distance(o.Origin.Position, CouchAt) <= 25f)
                .Select(o => (Prefab: o.Origin.PrefabId, At: o.Origin.Position, Name: Overlay.NameOf(o))).ToList();
            Info($"[runa] undo: {things.Count} game things within 25 m of the couch");

            yield return Guard("runa undo: the couch", RunaUndoCouch(), 120f);
            yield return Guard("runa undo: the couch's colour", RunaUndoColour(), 120f);
            yield return DropJoinedPlayers();
            yield return Guard("runa undo: the tree", RunaUndoTree(), 90f);
            yield return Guard("runa undo: a new piece and a house", RunaUndoNew(), 120f);
            yield return Guard("runa undo: with something in the hands", RunaUndoHands(), 100f);
            yield return Guard("runa undo: two players", RunaUndoTwo(), 150f);
            yield return DropJoinedPlayers();
            yield return Guard("runa undo: a delete in a mission place", RunaUndoMission(), 120f);
            yield return Guard("runa undo: blocked, and a world reload", RunaUndoReload(), 150f);
            CatUnchanged("undo");

            yield return GoHome(at);
            if (!at.Ok) { Check("runa undo: home again for the last look", false, at.Detail); yield break; }
            Func<string[]> gone = () => things.Where(t => Find(t.Prefab, t.At) == null).Select(t => $"{t.Name} at {t.At:F1}").ToArray();
            yield return RunaWait(() => gone().Length == 0, 30f, "every game thing");
            var missing = gone();
            Check($"runa undo: all {things.Count} game things are still there", things.Count > 0 && missing.Length == 0, string.Join("; ", missing));
        }

        // ------------------------------------------------------------------ helpers

        private static bool RunaSame(Dictionary<string, string> a, Dictionary<string, string> b) =>
            a.Count == b.Count && a.All(l => b.TryGetValue(l.Key, out var line) && line == l.Value);

        private string RunaDiff(Dictionary<string, string> wanted)
        {
            var now = RunaSnapshot();
            var lines = wanted.Where(l => !now.TryGetValue(l.Key, out var n) || n != l.Value).Select(l => "wanted " + l.Value)
                .Concat(now.Where(l => !wanted.TryGetValue(l.Key, out var w) || w != l.Value).Select(l => "has " + l.Value)).Take(4).ToArray();
            return $"{now.Count} records for {wanted.Count}: {string.Join(" | ", lines)}";
        }

        /// <summary>One undo or redo; an answer that comes later is waited for. Ok when a step was taken back or done.</summary>
        private IEnumerator RunaStep(ModPlayer p, bool undo, Outcome result)
        {
            int before = undo ? Overlay.UndoCount(p) : Overlay.RedoCount(p);
            string said = undo ? Overlay.Undo(p) : Overlay.Redo(p);
            Func<bool> counted = () => (undo ? Overlay.UndoCount(p) : Overlay.RedoCount(p)) == before - 1;
            if (said == "") yield return RunaWait(counted, 20f, (undo ? "the undo" : "the redo") + " that comes later");
            result.Detail = said == null ? "nothing" : said.Length == 0 ? "came later" : said;
            result.Ok = said != null && counted() && (said.Length == 0 || said.StartsWith(undo ? "Undone: " : "Redone: ", StringComparison.Ordinal));
        }

        /// <summary>An undo or redo that must be refused with this sentence and leave the records as they are.</summary>
        private void RunaRefused(ModPlayer p, string sentence, int stepsAfter, string what)
        {
            var lines = RunaSnapshot();
            string said = Overlay.Undo(p);
            Check($"runa undo: {what} says '{sentence}' and changes nothing",
                said == sentence && Overlay.UndoCount(p) == stepsAfter && RunaSame(lines, RunaSnapshot()),
                $"said '{said ?? "nothing"}', {Overlay.UndoCount(p)} steps for {stepsAfter}; {RunaDiff(lines)}");
        }

        /// <summary>
        /// A held thing put down by this player, anyone in the way stepping aside. Not Done: it's let go of, and the answer is
        /// in Detail.
        /// </summary>
        private IEnumerator RunaMove(ModWorldObject o, Vector3 to, Quaternion rot, ModPlayer by, Outcome result)
        {
            var answers = new List<ModRespawnResult>();
            Overlay.Move(o, to, rot, answers.Add, _ => true, by);
            yield return RunaWait(() => answers.Count == 1, 10f, "the move's answer");
            result.Ok = answers.Count == 1 && answers[0] == ModRespawnResult.Done;
            result.Detail = answers.Count == 1 ? answers[0].ToString() : "no answer";
            if (!result.Ok) o.CancelHold(_ => true);
        }

        /// <summary>A free spot on the thing's floor, 2.5 m or more (flat) from where it is and from where it goes; null if none.</summary>
        private static Vector3? RunaClearOf(GameObject go, Vector3 shift)
        {
            var box = Box(go);
            Func<Vector3, Vector3, float> flat = (a, b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
            foreach (float r in new[] { 2.8f, 3.3f, 4f, 4.8f, 5.6f })
                for (int i = 0; i < 18; i++)
                {
                    var p = box.center + Quaternion.Euler(0f, i * 20f, 0f) * Vector3.forward * r;
                    if (flat(p, box.center) < 2.5f || flat(p, box.center + shift) < 2.5f) continue;
                    var floors = Physics.RaycastAll(new Vector3(p.x, box.min.y + 2f, p.z), Vector3.down, 10f, _mask, QueryTriggerInteraction.Ignore)
                        .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                    if (floors.Count == 0 || Mathf.Abs(floors[0].point.y - box.min.y) > 0.25f) continue;
                    float floor = floors[0].point.y;
                    if (Physics.OverlapCapsule(new Vector3(p.x, floor + 0.47f, p.z), new Vector3(p.x, floor + 1.45f, p.z), 0.35f, _mask,
                            QueryTriggerInteraction.Ignore).Any(c => !Ignored(c))) continue;
                    return new Vector3(p.x, floor, p.z);
                }
            return null;
        }

        /// <summary>
        /// The toy helicopter by the couch goes 6 m aside: the game lifts it out of the way of a couch coming home, and it
        /// then falls on the loose couch.
        /// </summary>
        private IEnumerator RunaClearHelicopter(Vector3 couch)
        {
            var toys = UnityEngine.Object.FindObjectsOfType<Rigidbody>()
                .Where(b => b.name.StartsWith("Toy_Helicopter", StringComparison.Ordinal) && Vector3.Distance(b.position, couch) <= 4f).ToList();
            if (toys.Count == 0) Info("[runa] undo couch: no loose Toy_Helicopter within 4 m of the couch");
            foreach (var body in toys)
            {
                var side = Flat(body.position - couch);
                var from = body.position;
                body.position = from + (side == Vector3.zero ? Vector3.right : side) * 6f;
                body.velocity = Vector3.zero;
                body.WakeUp();
                Info($"[runa] undo couch: {body.name} moved from {from:F2} to {body.position:F2}");
            }
            yield return Wait(2f);
        }

        /// <summary>A new piece put down at a place as a step of this player's, without build mode.</summary>
        private IEnumerator RunaPut(ModPlayer by, string key, Vector3 at, List<ModWorldObject> got)
        {
            ModWorldObject o = null;
            Overlay.Take(key, at + Vector3.up * 0.3f, Quaternion.identity, (r, x) => o = x);
            yield return RunaWait(() => o != null && o.IsReady, 22f, "a piece to put down");
            if (o == null) { Check("runa undo: a piece to put down arrives", false, key); yield break; }
            o.Hold();
            var moved = new Outcome();
            yield return RunaMove(o, at + Vector3.up * 0.05f, Quaternion.identity, by, moved);
            yield return Wait(0.5f);
            if (moved.Ok) got.Add(o);
            else Check("runa undo: a piece is put down", false, moved.Detail);
        }

        private static ModWorldObject RunaNewNear(string key, Vector3 at, float radius = 1f) =>
            NewOnes().FirstOrDefault(o => o.Origin.PrefabId == key && Vector3.Distance(o.GameObject.transform.position, at) <= radius);

        private static CatalogueItem RunaPaintable() =>
            RunaItems().Where(i => i.Kind == 'L' && !i.Unsafe && Colours.Parts(i.Key) > 0 && ModWorldObjects.IsKnown(i.Key))
                .OrderBy(i => i.Name.IndexOf("chair", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : 1).First();

        // ------------------------------------------------------------------ 8.1 the game's couch

        private IEnumerator RunaUndoCouch()
        {
            var p = Player(0);
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            var shift = stand != null
                ? RoomBeside(couch.GameObject, 2f, stand.Value, true) ?? RoomBeside(couch.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(couch.GameObject, 2f, stand.Value, false)
                : null;
            if (shift == null) { Check("runa undo couch: there is a couch and room to move it", false, $"couch {couch != null}, stand {stand != null}"); yield break; }
            var clear = RunaClearOf(couch.GameObject, shift.Value);
            if (clear == null) Info("[runa] undo couch: no free spot 2.5 m from both places; standing close, stepping aside if asked");
            yield return StandUp(LocalPc(), clear ?? stand.Value, Box(couch.GameObject).center);
            yield return RunaClearHelicopter(couch.GameObject.transform.position);
            var home = couch.GameObject.transform.position;
            var put = home + shift.Value;
            var rot = couch.GameObject.transform.rotation;
            var records = new List<Dictionary<string, string>> { RunaSnapshot() };
            int steps = Overlay.UndoCount(p);

            Overlay.Grabbing(couch);
            bool held = couch.Hold();
            var moved = new Outcome();
            yield return RunaMove(couch, put, rot, p, moved);
            if (!moved.Ok) { Check("runa undo couch: the couch is moved", false, $"held {held}, {moved.Detail}"); yield break; }
            yield return Wait(1f);
            records.Add(RunaSnapshot());
            put = couch.GameObject.transform.position;
            rot = couch.GameObject.transform.rotation;
            bool red;
            using (Overlay.Step(p, "Couch coloured")) red = Overlay.SetColour(couch, 1, "red");
            yield return Wait(0.5f);
            records.Add(RunaSnapshot());
            bool deleted;
            using (Overlay.Step(p, "Couch deleted")) deleted = Overlay.Delete(couch);
            yield return Wait(2f);
            records.Add(RunaSnapshot());
            Check("runa undo couch: moved, coloured and deleted make three steps",
                held && red && deleted && Couch() == null && Overlay.UndoCount(p) == steps + 3 && Overlay.RedoCount(p) == 0,
                $"held {held}, red {red}, deleted {deleted}, steps {Overlay.UndoCount(p) - steps}, {Statuses()}");

            // state: 0 as it was, 1 moved, 2 moved and red, 3 deleted
            int state = 3;
            bool first = true;
            foreach (bool undo in new[] { true, true, true, false, false, false, true, true, true })
            {
                state += undo ? -1 : 1;
                var done = new Outcome();
                if (first)
                {
                    // The couch is respawned by the game, which takes a while: a second press meanwhile is told so.
                    int before = Overlay.UndoCount(p);
                    string said = Overlay.Undo(p), second = said == "" ? Overlay.Undo(p) : null;
                    if (said == "") Check("runa undo: a second press while the couch is coming says so", second == "Still working on the last one.", $"'{second}'");
                    else Info($"[runa] the couch's undo answered at once: '{said}'");
                    yield return RunaWait(() => Overlay.UndoCount(p) == before - 1, 20f, "the couch's undo");
                    done.Ok = Overlay.UndoCount(p) == before - 1;
                    done.Detail = said ?? "nothing";
                    first = false;
                }
                else yield return RunaStep(p, undo, done);
                bool there = state < 3;
                yield return RunaWait(() => (Couch() != null && Couch().IsReady) == there, 20f, there ? "the couch" : "the couch to go");
                yield return Wait(1f);
                var now = Couch();
                float off = now != null ? Vector3.Distance(now.GameObject.transform.position, state == 0 ? home : put) : -1f;
                float turned = now != null ? Quaternion.Angle(now.GameObject.transform.rotation, rot) : -1f;
                string colour = now != null ? Overlay.LookOf(now).Colour : null;
                bool right = there ? now != null && off <= 0.05f && turned <= 2f && (colour == "red") == (state == 2) : now == null;
                Check($"runa undo couch: {(undo ? "undo" : "redo")} to state {state} (records, place, colour)",
                    done.Ok && right && RunaSame(records[state], RunaSnapshot()),
                    $"'{done.Detail}', there {now != null}, {off:F3} m, {turned:F1} deg, colour {colour ?? "-"}; {RunaDiff(records[state])}");
            }
            var end = Couch();
            Check("runa undo couch: it ends in its own place", end != null && Vector3.Distance(end.GameObject.transform.position, home) <= 0.05f,
                end == null ? "Couch is gone" : $"{Vector3.Distance(end.GameObject.transform.position, home):F3} m off");
        }

        // ------------------------------------------------------------------ 8.3 the tree

        private IEnumerator RunaUndoTree()
        {
            if (WobblyHolidayScriptableObject.GetCurrentHoliday() != WobblyHoliday.Christmas) { Info("[runa] undo of a tree NOT TESTED: it isn't Christmas"); yield break; }
            var p = Player(0);
            var tree = Tree();
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            if (tree == null || stand == null) { Check("runa undo tree: the tree and a place to stand are there", false, $"tree {tree != null}"); yield break; }
            yield return StandUp(LocalPc(), stand.Value, TreeAt);
            tree.Prepare();
            yield return RunaWait(() => tree.IsReady || tree.CantPrepare, 15f, "the tree to be cut loose");
            var shift = tree.IsReady ? RoomBeside(tree.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(tree.GameObject, 1.5f, stand.Value, false) : null;
            if (shift == null) { Check("runa undo tree: ready, with room beside it", false, $"ready {tree.IsReady}"); yield break; }
            var clear = RunaClearOf(tree.GameObject, shift.Value);
            if (clear == null) Info("[runa] undo tree: no free spot 2.5 m from both places; standing close, stepping aside if asked");
            else yield return StandUp(LocalPc(), clear.Value, TreeAt);
            var home = tree.GameObject.transform.position;
            var records = new List<Dictionary<string, string>> { RunaSnapshot() };

            Overlay.Grabbing(tree);
            bool held = tree.Hold();
            var moved = new Outcome();
            yield return RunaMove(tree, home + shift.Value, tree.GameObject.transform.rotation, p, moved);
            if (!moved.Ok) { Check("runa undo tree: the tree is moved", false, $"held {held}, {moved.Detail}"); yield break; }
            yield return Wait(1f);
            var put = tree.GameObject.transform.position;
            records.Add(RunaSnapshot());
            bool deleted;
            using (Overlay.Step(p, "Tree deleted")) deleted = Overlay.Delete(tree);
            yield return RunaWait(() => TreeCapsule() != null && !TreeCapsule().enabled, 15f, "the tree to go");
            Check("runa undo tree: moved and deleted", held && deleted && TreeCapsule()?.enabled == false,
                $"held {held}, deleted {deleted}, {Statuses()}");

            for (int state = 1; state >= 0; state--)
            {
                var done = new Outcome();
                yield return RunaStep(p, true, done);
                yield return RunaWait(() => Tree() != null && Tree().IsReady && TreeCapsule()?.enabled == true, 20f, "the tree");
                yield return Wait(1f);
                var now = Tree();
                float off = now != null ? Vector3.Distance(now.GameObject.transform.position, state == 1 ? put : home) : -1f;
                Check($"runa undo tree: undo to {(state == 1 ? "where it was put" : "its own place")}",
                    done.Ok && now != null && TreeCapsule()?.enabled == true && off <= 0.05f && RunaSame(records[state], RunaSnapshot()),
                    $"'{done.Detail}', there {now != null}, {off:F3} m; {RunaDiff(records[state])}");
            }
            yield return Shot("runa-undo-home");
        }

        // ------------------------------------------------------------------ 8.2 a new piece and a house

        private IEnumerator RunaUndoNew()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.NoAgain = true;
            var chair = RunaSafe("chair");
            var before = RunaSnapshot();
            yield return RunaPick(p, chair);
            var spot = OnGround(_field + new Vector3(-4f, 0f, 5f));
            yield return PutNew(p, spot);
            var put = RunaSnapshot();
            var o = NewOf(chair.Key);
            if (o == null || put.Count != before.Count + 1) { Check("runa undo new: a chair is put down", false, RunaDiff(before)); yield break; }
            var place = o.GameObject.transform.position;
            FurnitureWindow.Open(p, o);
            yield return Wait(1f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1.5f);
            bool asked = PromptButton(DeleteQuestion.Keep) != null;
            Check("runa undo new: one thing is deleted without asking", pressed && !asked && RunaNewNear(chair.Key, place) == null && RunaSame(before, RunaSnapshot()),
                $"pressed {pressed}, asked {asked}; {RunaDiff(before)}");
            KitProbe.Window(p)?.Close();
            yield return LookAt(p, place);
            yield return Wait(0.5f);
            yield return Shot("runa-undo-before");

            // delete, put-down, put-down again, delete again
            foreach (var (undo, there) in new[] { (true, true), (true, false), (false, true), (false, false) })
            {
                var done = new Outcome();
                yield return RunaStep(p, undo, done);
                yield return RunaWait(() => (RunaNewNear(chair.Key, place) != null) == there, 25f, there ? "the chair" : "the chair to go");
                yield return Wait(1f);
                var now = RunaNewNear(chair.Key, place);
                if (undo && there) yield return Shot("runa-undo-after");   // the same camera as before it
                Check($"runa undo new: {(undo ? "undo" : "redo")}, the chair is {(there ? "back" : "gone")}",
                    done.Ok && (now != null) == there && (now == null || Vector3.Distance(now.GameObject.transform.position, place) <= 0.05f)
                        && RunaSame(there ? put : before, RunaSnapshot()),
                    $"'{done.Detail}', there {now != null}; {RunaDiff(there ? put : before)}");
            }

            // ---- a whole house ----
            var had = RunaSnapshot();
            BuildMode.TakeShape(p, "kit.house");
            yield return Wait(0.5f);
            yield return PutNew(p, OnGround(_field + new Vector3(12f, 0f, 14f)));
            var whole = RunaSnapshot();
            var parts = RunaRecords().Where(r => !had.ContainsKey(r.Id) && r.Kind == MapItem.Shape).ToList();
            var floorRecord = parts.FirstOrDefault(r => r.Key == "floor");
            var wall = parts.FirstOrDefault(r => r.Key == "wall");
            var floor = floorRecord == null ? null : RunaBuilt().Get(floorRecord.Id);
            if (floor == null || wall == null) { Check("runa undo house: a house is put down", false, $"{parts.Count} parts"); yield break; }
            Func<bool> built = () => parts.All(r => RunaBuilt().Has(r.Id));
            Func<bool> none = () => parts.All(r => !RunaBuilt().Has(r.Id));
            FurnitureWindow.Open(p, floor);
            yield return Wait(1f);
            var label = KitProbe.Rows(p).Select(r => r.Label).FirstOrDefault(l => l.StartsWith(RunaHouseButton, StringComparison.Ordinal));
            bool deleting = label != null && KitProbe.Press(p, label);
            var question = new Outcome();
            yield return AnswerDelete(true, question);
            yield return Wait(1f);
            Check("runa undo house: deleted whole, after its question", deleting && question.Ok && none() && RunaSame(had, RunaSnapshot()),
                $"'{label}', asked {question.Ok} {question.Detail}; {RunaDiff(had)}");

            foreach (bool undo in new[] { true, false })
            {
                var done = new Outcome();
                yield return RunaStep(p, undo, done);
                yield return RunaWait(undo ? built : none, 20f, undo ? "the house" : "the house to go");
                Check($"runa undo house: {(undo ? "undo brings all of it back" : "redo takes all of it again")}",
                    done.Ok && (undo ? built() : none()) && RunaSame(undo ? whole : had, RunaSnapshot()),
                    $"'{done.Detail}', {parts.Count(r => RunaBuilt().Has(r.Id))} of {parts.Count} there; {RunaDiff(undo ? whole : had)}");
            }

            // ---- a player where a wall would come back ----
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            yield return StandUp(LocalPc(), new Vector3(wall.Pos[0], wall.Pos[1], wall.Pos[2]), _field);
            RunaRefused(p, "Someone is standing there.", Overlay.UndoCount(p), "a player where a wall was");
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            var again = new Outcome();
            yield return RunaStep(p, true, again);
            yield return RunaWait(built, 20f, "the house");
            Check("runa undo house: with the player gone it comes back", again.Ok && built() && RunaSame(whole, RunaSnapshot()), $"'{again.Detail}'; {RunaDiff(whole)}");
            yield return Look("runa", _field + new Vector3(0f, 12f, -4f), _field + new Vector3(4f, 0f, 12f), 1f);
            yield return Shot("runa-undo-field");
            _probeCamera?.Stop();
            _probeCamera = null;
        }

        // ------------------------------------------------------------------ 8.4 and 8.7 hands, by the fly camera's buttons

        private IEnumerator RunaUndoHands()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var chair = RunaSafe("chair");
            BuildMode.NoAgain = true;
            var before = RunaSnapshot();
            yield return RunaPick(p, chair);
            yield return PutNew(p, OnGround(_field + new Vector3(3f, 0f, 8f)));
            var put = RunaSnapshot();
            int steps = Overlay.UndoCount(p);
            yield return RunaPick(p, chair);
            if (BuildMode.HeldBy(p) == null || put.Count != before.Count + 1) { Check("runa undo hands: one put down and one carried", false, RunaDiff(before)); yield break; }

            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(1f);
            Check("runa undo hands: the first undo only puts away what's carried",
                BuildMode.HeldBy(p) == null && Overlay.UndoCount(p) == steps && RunaSame(put, RunaSnapshot()),
                $"held {Named(BuildMode.HeldBy(p))}, steps {Overlay.UndoCount(p)} for {steps}; {RunaDiff(put)}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(before, RunaSnapshot()), 10f, "the put-down to be undone");
            Check("runa undo hands: the second undoes the put-down", Overlay.UndoCount(p) == steps - 1 && RunaSame(before, RunaSnapshot()), RunaDiff(before));
            yield return Tap(p, ModFlyButton.Redo);
            yield return RunaWait(() => RunaSame(put, RunaSnapshot()), 25f, "the redo button");
            Check("runa undo hands: the redo button puts it back", Overlay.UndoCount(p) == steps && RunaSame(put, RunaSnapshot()), RunaDiff(put));
            yield return Wait(3f);

            // ---- the next one came by itself: the same press undoes the put-down ----
            BuildMode.NoAgain = false;
            yield return RunaPick(p, chair);
            var first = BuildMode.HeldBy(p);
            yield return PutNew(p, OnGround(_field + new Vector3(-3f, 0f, 8f)));
            yield return RunaWait(() => BuildMode.HeldBy(p) != null && BuildMode.HeldBy(p) != first && BuildMode.CameByItself(p), 22f, "the next one by itself");
            var two = RunaSnapshot();
            steps = Overlay.UndoCount(p);
            if (BuildMode.HeldBy(p) == null || two.Count != put.Count + 1) { Check("runa undo hands: the next one is carried after a put-down", false, RunaDiff(put)); yield break; }
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(put, RunaSnapshot()), 10f, "the put-down to be undone");
            yield return Wait(3f);
            Check("runa undo hands: with the next one carried by itself, one undo puts it away and undoes the put-down",
                BuildMode.HeldBy(p) == null && Overlay.UndoCount(p) == steps - 1 && RunaSame(put, RunaSnapshot()),
                $"held {Named(BuildMode.HeldBy(p))}, steps {Overlay.UndoCount(p)} for {steps - 1}; {RunaDiff(put)}");
            Info("[runa] undo and redo NOT TESTED on the real keys (Ctrl+Z, Ctrl+Y) and D-pad left and right: the test kit feeds the fly camera's button, past them");
        }

        // ------------------------------------------------------------------ the couch's colour: two players, and a push

        private IEnumerator RunaUndoColour()
        {
            var p = Player(0);
            var couch = Couch();
            if (couch == null) { Check("runa undo colour: the couch is there", false); yield break; }
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check("runa undo colour: a second player joins", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var p2 = Player(1);
            if (p2 == null) { Check("runa undo colour: a second player", false); yield break; }
            var none = RunaSnapshot();
            var own = Painted(couch);

            // ---- player 1 colours and undoes, player 2 colours, player 1 redoes ----
            bool red;
            using (Overlay.Step(p, "Couch coloured")) red = Overlay.SetColour(couch, 1, "red");
            yield return Wait(0.5f);
            var undone = new Outcome();
            yield return RunaStep(p, true, undone);
            yield return Wait(0.5f);
            bool blue;
            using (Overlay.Step(p2, "Couch coloured")) blue = Overlay.SetColour(couch, 1, "blue");
            yield return Wait(0.5f);
            var theirs = RunaSnapshot();
            var painted = Painted(couch);
            int redo = Overlay.RedoCount(p);
            string said = Overlay.Redo(p);
            yield return Wait(1f);
            int added = RunaSnapshot().Keys.Count(id => !none.ContainsKey(id));
            Check("runa undo colour: player 1's redo is refused, the couch has one record and player 2's colour",
                red && blue && undone.Ok && said == "Player 2 changed this after you." && added == 1 && Overlay.RedoCount(p) == redo - 1
                    && Overlay.LookOf(couch).Colour == "blue" && Painted(couch) == painted && RunaSame(theirs, RunaSnapshot()),
                $"red {red}, blue {blue}, '{undone.Detail}', said '{said ?? "nothing"}', {added} new record(s), colour {Overlay.LookOf(couch).Colour ?? "-"}; {RunaDiff(theirs)}");
            var cleaned = new Outcome();
            yield return RunaStep(p2, true, cleaned);
            yield return Wait(0.5f);
            Check("runa undo colour: player 2 undoes their colour", cleaned.Ok && RunaSame(none, RunaSnapshot()), $"'{cleaned.Detail}'; {RunaDiff(none)}");

            // ---- a first colour, a push, then the colour undone ----
            var stand = PointingStand(couch.GameObject);
            var way = stand != null
                ? RoomBeside(couch.GameObject, 1.5f, stand.Value, true) ?? RoomBeside(couch.GameObject, 1.5f, stand.Value, false)
                : null;
            if (way == null) { Check("runa undo push: there is room to push the couch into", false); yield break; }
            using (Overlay.Step(p, "Couch coloured")) red = Overlay.SetColour(couch, 1, "red");
            yield return Wait(0.5f);
            var before = couch.GameObject.transform.position;
            var body = Body(couch);
            for (int i = 0; i < 3 && Vector3.Distance(couch.GameObject.transform.position, before) < 0.3f; i++)
            {
                body.WakeUp();
                body.AddForce(way.Value.normalized * 4f + Vector3.up * 2f, ForceMode.VelocityChange);
                yield return Wait(2f);
            }
            yield return RunaWait(() => body.velocity.magnitude < 0.02f, 10f, "the pushed couch to lie still");
            var pushed = couch.GameObject.transform.position;
            float far = Vector3.Distance(pushed, before);
            var back = new Outcome();
            yield return RunaStep(p, true, back);
            yield return Wait(1f);
            float off = Vector3.Distance(couch.GameObject.transform.position, pushed);
            Check("runa undo push: a first colour undone leaves a pushed couch where it is, in its own colours",
                red && far >= 0.3f && back.Ok && off <= 0.1f && Overlay.LookOf(couch).Colour == null && Painted(couch) == own && RunaSame(none, RunaSnapshot()),
                $"pushed {far:F2} m, then {off:F3} m off it, '{back.Detail}', colour {Overlay.LookOf(couch).Colour ?? "-"}, painted '{Painted(couch) ?? "-"}' own '{own ?? "-"}'; {RunaDiff(none)}");
        }

        // ------------------------------------------------------------------ one of ours in a mission place asks before it goes

        private IEnumerator RunaUndoMission()
        {
            var at = new Outcome();
            yield return GoHome(at);
            yield return RunaWait(() => NewOnes().Count == 0, 40f, "no piece of ours left in the world");
            // In the file as if it was built there while protection was off.
            var spot = MissionData.Spots.OrderBy(s => Vector2.Distance(new Vector2((s.MinX + s.MaxX) / 2f, (s.MinZ + s.MaxZ) / 2f), new Vector2(SpotAt.x, SpotAt.z))).First();
            var middle = new Vector3((spot.MinX + spot.MaxX) / 2f, 0f, (spot.MinZ + spot.MaxZ) / 2f);
            middle.y = Mathf.Clamp(SpotAt.y + 0.05f, spot.MinY, spot.MaxY);
            var chair = RunaSafe("chair");
            Check("runa undo mission: the record is written", UseFile(WithRecords(CleanText(), new StringBuilder(RunaLine("st-mission", chair.Key, chair.Name, middle)))));
            yield return Travel(middle.x, middle.z, () => Ground(middle.x, middle.z - 5f), at);
            if (!at.Ok) { Check("runa undo mission: the mission place is reached", false, at.Detail); yield break; }
            yield return RunaWait(() => RunaNewNear(chair.Key, middle, 3f) != null, 25f, "the chair in the mission place");
            var o = RunaNewNear(chair.Key, middle, 3f);
            if (o == null) { Check("runa undo mission: the chair is there", false, NewState()); yield break; }
            var p = Player(0);
            FurnitureWindow.Open(p, o);
            yield return Wait(1f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            bool said = UnityEngine.Object.FindObjectsOfType<TMPro.TMP_Text>().Any(t => t.text.Contains(DeleteQuestion.ForGood));
            var asked = new Outcome();
            yield return AnswerDelete(true, asked);
            yield return Wait(1.5f);
            Check("runa undo mission: a single Delete there asks first, says it can't be put back, and deletes",
                Overlay.Protected && pressed && asked.Ok && said && !o.IsValid && RunaItem("st-mission") == null,
                $"protected {Overlay.Protected}, pressed {pressed}, asked {asked.Ok} {asked.Detail}, the sentence shown {said}, {NewState()}");
        }

        // ------------------------------------------------------------------ 8.5 two players

        private IEnumerator RunaUndoTwo()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check("runa undo two: a second player joins", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var p = Player(0);
            var p2 = Player(1);
            var pc2 = LastJoined;
            if (p2 == null) { Check("runa undo two: a second player", false); yield break; }
            BuildMode.CameraOf(p)?.Stop();
            yield return StandUp(pc2, _field + new Vector3(0f, 0f, -2f), _field);
            var item = RunaPaintable();
            var spotA = OnGround(_field + new Vector3(5f, 0f, -5f));
            var spotB = OnGround(_field + new Vector3(-5f, 0f, -5f));
            var got = new List<ModWorldObject>();
            yield return RunaPut(p, item.Key, spotA, got);
            yield return RunaPut(p2, item.Key, spotB, got);
            var both = RunaSnapshot();
            if (got.Count != 2) yield break;

            int mine = Overlay.UndoCount(p);
            foreach (var (who, other, spot, mineSpot, name) in new[] { (p, p2, spotA, spotB, "player 1"), (p2, p, spotB, spotA, "player 2") })
            {
                int others = Overlay.UndoCount(other);
                var done = new Outcome();
                yield return RunaStep(who, true, done);
                yield return RunaWait(() => RunaNewNear(item.Key, spot) == null, 10f, "that one to go");
                Check($"runa undo two: {name}'s undo takes only their own", done.Ok && RunaNewNear(item.Key, spot) == null && RunaNewNear(item.Key, mineSpot) != null
                    && Overlay.UndoCount(other) == others && RunaSnapshot().Count == both.Count - 1, $"'{done.Detail}'; {RunaDiff(both)}");
                yield return RunaStep(who, false, done);
                yield return RunaWait(() => RunaNewNear(item.Key, spot) != null, 25f, "it to come back");
                yield return Wait(1f);
                Check($"runa undo two: {name}'s redo brings it back", done.Ok && RunaSame(both, RunaSnapshot()), $"'{done.Detail}'; {RunaDiff(both)}");
            }

            // ---- changed by the other one ----
            var a = RunaNewNear(item.Key, spotA);
            bool red = false;
            if (a != null)
                using (Overlay.Step(p2, item.Name + " coloured")) red = Overlay.SetColour(a, 1, "red");
            yield return Wait(0.5f);
            if (!red) Check("runa undo two: player 2 colours player 1's piece", false, Named(a));
            else RunaRefused(p, "Player 2 changed this after you.", mine - 1, "a piece the other one coloured");

            // ---- changed by nobody's step ----
            yield return RunaPut(p, item.Key, OnGround(_field + new Vector3(8f, 0f, -2f)), got);
            if (got.Count != 3) yield break;
            mine = Overlay.UndoCount(p);
            red = Overlay.SetColour(got[2], 1, "red");
            yield return Wait(0.5f);
            if (!red) Check("runa undo two: a piece is coloured outside a step", false, Named(got[2]));
            else RunaRefused(p, "This was changed since, so it's forgotten.", mine - 1, "a change outside any step");

            // ---- held ----
            var spotD = OnGround(_field + new Vector3(2f, 0f, -6f));
            yield return RunaPut(p, item.Key, spotD, got);
            if (got.Count != 4) yield break;
            var d = got[3];
            mine = Overlay.UndoCount(p);
            if (d.Hold())
            {
                RunaRefused(p, "Someone is holding this.", mine, "a piece that's held");
                d.CancelHold();
                yield return Wait(0.5f);
            }
            else Check("runa undo two: the piece can be held", false);
            yield return StandUp(pc2, OnGround(spotD + new Vector3(0f, 0f, -2f)), spotD);
            var flying = new Outcome();
            yield return Begin(p2, flying);
            if (!flying.Ok) yield break;
            var picked = new Outcome();
            yield return PickUp(pc2, p2, d, picked);
            Check("runa undo two: player 2 picks up player 1's piece", picked.Ok && BuildMode.CarrierOf(d) == p2, $"held {Named(BuildMode.HeldBy(p2))}");
            if (picked.Ok)
            {
                RunaRefused(p, "Player 2 is holding this.", mine, "a piece the other one carries");
                yield return Tap(p2, ModFlyButton.Back);
                yield return Wait(1f);
            }
            BuildMode.CameraOf(p2)?.Stop();
            var after = new Outcome();
            yield return RunaStep(p, true, after);
            Check("runa undo two: put back by the other one, it can be undone", after.Ok, $"'{after.Detail}'");
        }

        // ------------------------------------------------------------------ 8.6 a blocked move, and a world reload

        private IEnumerator RunaUndoReload()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            var chair = RunaSafe("chair");
            var from = OnGround(_field + new Vector3(-8f, 0f, 4f));
            var to = OnGround(_field + new Vector3(-8f, 0f, 9f));
            var got = new List<ModWorldObject>();
            yield return RunaPut(p, chair.Key, from, got);
            if (got.Count != 1) yield break;
            var o = got[0];
            var answers = new List<ModRespawnResult>();
            o.Hold();
            Overlay.Move(o, to, Quaternion.identity, answers.Add, null, p);
            yield return RunaWait(() => answers.Count == 1, 10f, "the second put-down");
            yield return Wait(1f);
            var moved = RunaSnapshot();
            var stands = o.GameObject.transform.position;
            yield return StandUp(LocalPc(), from, to);
            RunaRefused(p, "Something is in the way there.", Overlay.UndoCount(p), "a player in the place it would go back to");
            Check("runa undo blocked: the chair stays where it is, not held", o.IsValid && !o.IsHeld && Vector3.Distance(o.GameObject.transform.position, stands) <= 0.05f, Named(o));
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(1f);
            Check("runa undo blocked: with the player gone it goes back", done.Ok && o.IsValid && Vector3.Distance(o.GameObject.transform.position, from) <= 0.1f,
                $"'{done.Detail}', {Named(o)}");

            var lines = RunaSnapshot();
            Check("runa undo reload: there are steps to lose", Overlay.UndoCount(p) > 0 && Overlay.RedoCount(p) > 0, $"{Overlay.UndoCount(p)} and {Overlay.RedoCount(p)}");
            yield return CatReload();
            yield return Wait(2f);
            p = Player(0);
            string undone = Overlay.Undo(p), redone = Overlay.Redo(p);
            Check("runa undo reload: after a world reload there is nothing to undo or redo, and the records are the same",
                Overlay.UndoCount(p) == 0 && Overlay.RedoCount(p) == 0 && undone == null && redone == null && RunaSame(lines, RunaSnapshot()),
                $"{Overlay.UndoCount(p)} and {Overlay.RedoCount(p)}, '{undone}', '{redone}'; {RunaDiff(lines)}");
        }
    }
}
