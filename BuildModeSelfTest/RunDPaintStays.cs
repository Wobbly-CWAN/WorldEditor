// s:paint, part 2: a wall's two sides stay where they are through a copy, a move, a window in its place, delete, undo, and
// a save and reload.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>Red on every front and blue on every back, as a setup.</summary>
        private void PtTwoSided(params string[] ids)
        {
            var targets = new List<Overlay.PaintTarget>();
            foreach (var id in ids)
                foreach (int side in new[] { 1, -1 })
                    targets.Add(new Overlay.PaintTarget { Id = id, Side = side });
            Overlay.PaintAll(targets, i => MapOverlay.Paint.Plain(targets[i].Side > 0 ? PtRed : PtBlue), Player(0));
        }

        private bool PtIsTwoSided(string id) => PtFront(id) == PtRed && PtBack(id) == PtBlue;

        // The record of this key within half a metre of a place in the house.
        private MapItem PtNear(string key, Vector3 at)
        {
            _store.Flush();
            return RunaRecords().FirstOrDefault(r => r.Kind == MapItem.Shape && !r.Deleted && r.Key == key && r.Pos != null
                && Vector3.Distance(RundPoint(r.Pos), _ptAt + at) < 0.5f);
        }

        // Read from outside and inside the record's place, in Build Mode: which face is drawn in which colour.
        private IEnumerator PtFaces(ModPlayer p, Vector3 wall, Vector3 outward, string what)
        {
            var seen = new List<Color32?>();
            yield return PtBuildMode(p);
            foreach (float far in new[] { 3f, -3f })
            {
                yield return PtLook(p, wall + outward * far + Vector3.up * 2.8f, wall + Vector3.up * 2.8f, what);
                yield return PtReadBeside(p, seen);
            }
            Check($"paint 2: {what}: drawn red outside and blue inside", PtReddish(seen[0]) && PtBlueish(seen[1]),
                $"outside {PtRgb(seen[0])}, inside {PtRgb(seen[1])}");
        }

        private IEnumerator PaintStays(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 2", ready, false);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: the walls of part 2 get their two sides by Overlay.PaintAll");
            PtTwoSided(PtOutside);
            yield return Wait(1f);
            Check("paint 2: the outer walls start red outside, blue inside", PtOutside.All(PtIsTwoSided), PtSides(PtOutside));

            yield return Guard("paint 2: delete and undo", PtDeleted(p), 90f);
            yield return Guard("paint 2: a copy", PtCopied(p), 120f);
            yield return Guard("paint 2: picked up and moved", PtMoved(p), 120f);
            yield return Guard("paint 2: a window in its place", PtWindowed(p), 120f);
            yield return Guard("paint 2: undone after a repaint", PtRepainted(p), 90f);
            yield return Guard("paint 2: save and reload", PtReloaded(p), 200f);
        }

        private IEnumerator PtDeleted(ModPlayer p)
        {
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-n3", 1);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(1.5f);
            var rec = PtRec("pt-n3");
            Check("paint 2: Delete removes the pointed wall", rec == null || rec.Deleted, rec == null ? "no record" : $"deleted {rec.Deleted}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("paint 2: undo brings it back with both sides", RundLive("pt-n3") != null && PtIsTwoSided("pt-n3"), PtSides("pt-n3"));
        }

        // The copy goes into the gap a deleted wall leaves, so it snaps as a player's would.
        private IEnumerator PtCopied(ModPlayer p)
        {
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-s2", 1);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(1.5f);
            yield return PtWall(p, "pt-s1", 1);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 20f, "the copy of the wall");
            yield return Wait(1f);
            if (BuildMode.HeldBy(p) == null) { Check("paint 2: Copy takes the wall", false, RundWhy(p)); yield break; }
            var gap = new Vector3(-2f, 0f, -4f);
            yield return PtLook(p, gap + new Vector3(0f, 3f, -5f), gap + Vector3.up * 2f, "the gap for the copy");
            yield return Wait(1f);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var copy = PtNear("wall", gap);
            Check("paint 2: the copy on the next edge keeps red outside and blue inside",
                copy != null && copy.Id != "pt-s1" && PtIsTwoSided(copy.Id), copy == null ? $"nothing in the gap, held {Named(BuildMode.HeldBy(p))}" : PtSides(copy.Id));
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            if (copy != null) yield return PtFaces(p, gap, Vector3.back, "the copy");
        }

        private IEnumerator PtMoved(ModPlayer p)
        {
            yield return PtBuildMode(p);
            yield return PtWall(p, "pt-n1", 1);
            var before = PtRec("pt-n1");
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            var s = PtSession(p);
            if (s?.Held == null) { Check("paint 2: the wall is picked up", false, RundWhy(p)); yield break; }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            var after = PtRec("pt-n1");
            Check("paint 2: picked up and put back, place and sides unchanged",
                after != null && before != null && Vector3.Distance(RundPoint(after.Pos), RundPoint(before.Pos)) < 0.01f && PtIsTwoSided("pt-n1"),
                PtSides("pt-n1"));

            Info("[paint] bypass: the moved wall is picked up and put by BuildMode.PickUp and Put");
            var o = RundLive("pt-n1");
            if (o == null) yield break;
            s = PtSession(p);
            BuildMode.PickUp(s, o);
            yield return RunaWait(() => s.Held != null, 10f, "it in the hand");
            var to = new Vector3(-14f, 0f, 4f);
            if (s.Held != null) { BuildMode.Put(s, s.Held, _ptAt + to, Quaternion.Euler(0f, 90f, 0f)); yield return Wait(3f); }
            var moved = PtNear("wall", to);
            Check("paint 2: moved away and turned a quarter, its front is still red and its back blue",
                moved != null && PtIsTwoSided(moved.Id), moved == null ? "nothing there" : PtSides(moved.Id));
            // Its front faces +x now.
            if (moved != null) yield return PtFaces(p, to, Vector3.right, "the moved wall");
        }

        private IEnumerator PtWindowed(ModPlayer p)
        {
            yield return PtBuildMode(p);
            var item = RunaItems().FirstOrDefault(i => i.Key == "wall.window");
            if (item == null) { Check("paint 2: the Build menu has a window wall", false); yield break; }
            var place = new Vector3(8f, 0f, -2f);
            yield return PtWall(p, "pt-e1", 1);
            yield return RunaPick(p, item);
            if (BuildMode.HeldBy(p) == null) { Check("paint 2: a window wall is in the hand", false, RundWhy(p)); yield break; }
            yield return PtLook(p, place + new Vector3(5f, 3f, 0f), place + Vector3.up * 2f, "the wall the window replaces");
            yield return Wait(1f);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var window = PtNear("wall.window", place);
            var old = PtRec("pt-e1");
            Check("paint 2: a window in the wall's place takes its sides: red outside, blue inside",
                window != null && (old == null || old.Deleted || old.Key == "wall.window") && PtIsTwoSided(window.Id),
                window == null ? $"no window there, held {Named(BuildMode.HeldBy(p))}" : $"{PtSides(window.Id)}, the old wall {(old == null || old.Deleted || old.Key == "wall.window" ? "gone" : "still there")}");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        private IEnumerator PtRepainted(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtStep(p, 0);
            yield return PtColour(p, PtGreen);
            yield return PtWall(p, "pt-w1", 1);
            yield return Wait(0.5f);
            yield return PtClick(p);
            bool painted = PtFront("pt-w1") == PtGreen && PtBack("pt-w1") == PtBlue;
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(1f);
            Check("paint 2: undone after a repaint, the old two paints", painted && PtIsTwoSided("pt-w1"), $"painted {painted}, {PtSides("pt-w1")}");
        }

        private IEnumerator PtReloaded(ModPlayer p)
        {
            string Snapshot()
            {
                _store.Flush();
                return string.Join("; ", RunaRecords().Where(r => r.Kind == MapItem.Shape && !r.Deleted).OrderBy(r => r.Id, System.StringComparer.Ordinal)
                    .Select(r => $"{r.Id} {r.Paint.Text}/{(r.Back ?? r.Paint).Text}").ToArray());
            }
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            string before = Snapshot();
            var again = new Outcome();
            yield return RundWorldAgain(again);
            if (!again.Ok) { Check("paint 2: the world loads again", false, again.Detail); yield break; }
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => RundLive("pt-w1") != null, 30f, "the house after the reload");
            yield return Wait(2f);
            string after = Snapshot();
            Check("paint 2: after a save and reload every side keeps its paint", before == after && before.Length > 0, $"before {before}; after {after}");
            yield return PtFaces(Player(0), new Vector3(-8f, 0f, -2f), Vector3.left, "a wall after the reload");
        }
    }
}
