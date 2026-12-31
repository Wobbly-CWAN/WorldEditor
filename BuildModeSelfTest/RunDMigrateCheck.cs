// Migration test, launch 2 (the new version): the world launch 1 saved, opened; compared, tried and edited.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>Before the slot loads: what this launch starts from, and no achievement may go to the account.</summary>
        private void MigBefore()
        {
            CatBlockAchievements();
            var slot = CatSlotDir(SaveSlot.Value, out _);
            MigHashes("L2-before", slot);
            var map = Path.Combine(Path.Combine(slot, "Mods"), "cwan.mapoverlay.island.wobblymap");
            if (File.Exists(map)) File.Copy(map, Path.Combine(MigDir, "mig-L2-before.wobblymap"), true);
        }

        private void MigStore()
        {
            ComputeMask();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            if (_store != null) _file = StorePath();
            Achievements.SwitchOffInThisWorld(this, "migration test");
        }

        private IEnumerator MigReload(Outcome result)
        {
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return EndCamera();
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            yield return ReloadWorld(result);
            if (!result.Ok) yield break;
            yield return Wait(5f);
            MigStore();
            result.Ok = _store != null && saved;
            result.Detail = $"saved {saved}, store {_store != null}";
        }

        private IEnumerator MigEdits()
        {
            var p = Player(0);
            var at = new Outcome();
            yield return MigGo(0, at);
            if (!at.Ok) yield break;
            _field = OnGround(new Vector3(Far.x, 40f, Far.y));
            var anchors = MigAnchors();
            var records = RunaRecords().Where(r => !r.Deleted && r.Pos != null && MigCluster(r.Pos, anchors) == 0).ToList();
            var props = records.Where(r => r.Kind == MapItem.Prop && Pieces.Find(r.Key) == null && r.Physics != true && r.Links == null).ToList();
            var walls = records.Where(r => r.Kind == MapItem.Shape && r.Key == "wall").OrderBy(r => r.Pos[1]).ToList();
            if (props.Count < 3 || walls.Count < 2) { Check("mig edit: enough old parts to edit", false, $"{props.Count} objects, {walls.Count} walls"); yield break; }
            var s = BuildMode.SessionOf(p);

            // Move an old object.
            var moved = props[0];
            var o = RundLive(moved.Id);
            var to = o.GameObject.transform.position + new Vector3(0f, 0f, -1.2f);
            var turn = Quaternion.Euler(0f, 30f, 0f) * o.GameObject.transform.rotation;
            BuildMode.PickUp(s, o);
            yield return RunaWait(() => s.Held != null, 10f, "it in the hand");
            if (s.Held != null) { BuildMode.Put(s, s.Held, to, turn); yield return Wait(3f); }
            var r = RunaItem(moved.Id);
            Check($"mig edit: the old {moved.Name} is moved", r != null && Vector3.Distance(RundPoint(r.Pos), to) < 0.01f, $"{(r == null ? "gone" : RundPoint(r.Pos).ToString("F2"))}, wanted {to:F2}");

            // Recolour an old wall.
            var painted = walls[0];
            bool done;
            using (Overlay.Step(p, "Wall coloured")) done = Overlay.SetColour(RundLive(painted.Id), 1, "#11aa33");
            yield return Wait(1f);
            Check("mig edit: an old wall takes a new colour", done && RunaItem(painted.Id)?.Colour == "#11aa33", $"{done}, {RunaItem(painted.Id)?.Colour}");

            // Delete and undo.
            var gone = props[1];
            var line = RunaItem(gone.Id).Line;
            var was = RundLive(gone.Id).GameObject.transform.position;
            FurnitureWindow.Delete(p, RundLive(gone.Id), null);
            yield return Wait(3f);
            Check($"mig edit: the old {gone.Name} is deleted", RunaItem(gone.Id) == null && RundLive(gone.Id) == null, $"record {RunaItem(gone.Id) != null}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaItem(gone.Id) != null && RundLive(gone.Id) != null, 25f, "the undo");
            yield return Wait(2f);
            var back = RundLive(gone.Id);
            Check($"mig edit: undo brings {gone.Name} back as it was", back != null && RunaItem(gone.Id)?.Line == line && Vector3.Distance(back.GameObject.transform.position, was) < 0.01f,
                $"back {back != null}, line the same {RunaItem(gone.Id)?.Line == line}");

            // A new wall next to old ones: between two ground floor tiles of the old house, the way the old walls went in.
            var tiles = records.Where(x => x.Kind == MapItem.Shape && x.Key == "floor" && x.Size[0] < 5f).OrderBy(x => x.Pos[1]).ThenBy(x => x.Pos[0]).ThenBy(x => x.Pos[2]).ToList();
            if (tiles.Count == 0) Check("mig edit: there is an old floor for a new wall", false);
            else
            {
                var corner = RundPoint(tiles[0].Pos);
                var added = new List<string>();
                yield return MigSlot("wall", corner + new Vector3(0f, 0f, 2f), corner + new Vector3(2f, 0f, 2f), added, "a new wall in the old house", 3f);
                Check("mig edit: a new wall goes up beside an old one", added.Count == 1, $"{added.Count} new, by the tile at {corner:F2}");
            }

            _store.Flush();
            var expect = RunaRecords().ToDictionary(x => x.Id, x => x.Line);
            var again = new Outcome();
            yield return MigReload(again);
            Check("mig edit: saved and loaded after the edits", again.Ok, again.Detail);
            if (!again.Ok) yield break;
            var now = RunaRecords().ToDictionary(x => x.Id, x => x.Line);
            var differ = expect.Keys.Union(now.Keys).Where(k => !expect.ContainsKey(k) || !now.ContainsKey(k) || expect[k] != now[k]).ToList();
            Check("mig edit: every record is the same after the load", expect.Count > 0 && differ.Count == 0, $"{expect.Count} then {now.Count}, {differ.Count} differ");
            yield return Guard("mig edit: dump after the edits", MigDump("L2-edited"), 600f);
        }

        private IEnumerator MigCheck()
        {
            if (!Auto.Value) yield break;
            BuildMode.NoMenuAtStart = true;
            BuildMode.NoAgain = true;
            var back = new Outcome();
            yield return WaitCharacter(LocalPc(), back, 60f);
            MigStore();
            yield return RunaWait(() => Overlay.CanEdit, 30f, "Overlay.CanEdit");
            Check("mig2: the store is there and the host can edit", _store != null && Overlay.CanEdit, Overlay.WhyNot ?? "");
            if (_store == null) yield break;
            using (var log = new LogCapture(true))
            {
                // Loaded once, nothing touched.
                yield return Guard("mig2: first load", MigDump("L2-load1"), 600f);
                MigFiles("L2-after-load1");
                var again = new Outcome();
                yield return MigReload(again);
                Check("mig2: saved untouched and loaded again", again.Ok, again.Detail);
                if (!again.Ok) yield break;
                yield return Guard("mig2: second load", MigDump("L2-load2"), 600f);
                MigFiles("L2-after-load2");
                yield return Guard("mig2: pictures", MigViews("new"), 300f);
                yield return Guard("mig2: what works", MigWorks("new"), 600f);
                yield return Guard("mig2: editing", MigEdits(), 900f);
                MigFiles("L2-end");
                RundErrors("mig2", log);
            }
            Info("[mig] launch 2 reached its end");
        }
    }
}
