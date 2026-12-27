// s:buttons2: a moved house, leaving Build Mode, the game's own things beside ours, a crate, frame cost.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // Floors make one house; on it a button, a garage and the Fire Station Door, both open when it is moved and picked up.
        private IEnumerator SwHouse()
        {
            const string what = "rund buttons, house";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            var c = OnGround(_field + new Vector3(0f, 0f, 14f)) + Vector3.up * 0.25f;
            var records = new StringBuilder();
            for (int x = -2; x <= 2; x++)
                for (int z = -1; z <= 1; z++)
                    RundFloorLine(records, $"sw-floor{x}{z}", c + new Vector3(x * 4f, 0f, z * 4f), 0f, 4f);
            foreach (var (id, key, x, z) in new[] { ("sw-a", HotButton, 0f, -4f), ("sw-shutter", Garage2, -6f, 2f), ("sw-turn", FireDoor, 7f, 2f) })
                // The Fire Station Door's pivot is its top edge.
                records.Append(',').Append(RunaLine(id, key, id, c + new Vector3(x, key == FireDoor ? 6.54f : 0f, z)));
            yield return RundPlant(what, records, ok);
            if (!ok.Ok) yield break;
            var things = new[] { "sw-shutter", "sw-turn" };
            yield return SwPlaced(what, things.Concat(new[] { "sw-a" }), ok);
            if (!ok.Ok) yield break;
            var p = Player(0);
            Check($"{what}: the lines are made", Overlay.SetLinks("sw-a", things, p));
            yield return Wait(16f);
            foreach (var t in things) Switches.Set(t, true, true);
            yield return SwShows($"{what}: both stand open", things.ToDictionary(t => t, t => true));
            yield return Wait(8f);

            Quaternion InFloor(string id) => Quaternion.Inverse(DoorTurned(RunaItem("sw-floor00").Rot)) * DoorTurned(RunaItem(id).Rot);
            Vector3 OnFloor(string id) => Quaternion.Inverse(DoorTurned(RunaItem("sw-floor00").Rot))
                * (RundPoint(RunaItem(id).Pos) - RundPoint(RunaItem("sw-floor00").Pos));
            var turned = things.ToDictionary(t => t, t => InFloor(t));
            var placed = things.ToDictionary(t => t, t => OnFloor(t));
            yield return RundFly(p, what, ok);
            if (!ok.Ok) yield break;
            var anchor = RundLive("sw-floor00");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            var missing = info == null ? things : things.Concat(new[] { "sw-a" }).Where(t => !info.Parts.Contains(t) && !info.Things.Contains(t)).ToArray();
            Check($"{what}: it is taken whole, button, garage and door with it", move != null && missing.Length == 0,
                $"{why}; not with it: {string.Join(" ", missing)}");
            if (move != null)
            {
                var was = RundPoint(RunaItem("sw-turn").Pos);
                move.MoveTo(move.From + new Vector3(0f, 0f, 14f), 90f);
                yield return Wait(1f);
                string refused = move.PutDown(x => true);
                yield return Wait(8f);
                Check($"{what}: put down elsewhere, turned", refused == null && Vector3.Distance(was, RundPoint(RunaItem("sw-turn").Pos)) > 3f, refused ?? "");
                foreach (var t in things)
                    Check($"{what}, {t}: moved open, its record turned as before", Quaternion.Angle(turned[t], InFloor(t)) < 1f
                        && Vector3.Distance(placed[t], OnFloor(t)) < 0.05f,
                        $"{Quaternion.Angle(turned[t], InFloor(t)):F1} degrees, {Vector3.Distance(placed[t], OnFloor(t)):F2} m");
                Check($"{what}: the lines are kept", Overlay.LiveLinks("sw-a").SequenceEqual(things));
            }

            // Each picked up by itself while open, and put down where it was.
            foreach (var t in things)
            {
                yield return SwPlaced($"{what}, {t}", new[] { t }, ok);
                if (!ok.Ok) continue;
                Switches.Set(t, true, true);
                yield return SwShows($"{what}, {t}: open before it is picked up", new Dictionary<string, bool> { { t, true } });
                yield return Wait(8f);
                yield return RundFly(p, what, ok);
                if (!ok.Ok) yield break;
                var at = RundPoint(RunaItem(t).Pos);
                var rot = DoorTurned(RunaItem(t).Rot);
                var live = RundLive(t);
                var middle = Box(live.GameObject).center;
                yield return RundCamera(p, middle + new Vector3(0f, 7f, -8f), middle, $"{what}, {t}");
                yield return PickUp(LocalPc(), p, live, ok);
                if (BuildMode.HeldBy(p) == null) { Check($"{what}, {t}: it is picked up", false, ok.Detail ?? ""); continue; }
                yield return Wait(1f);
                Info($"[rund] {what}, {t}: in the hand turned {BuildMode.HeldBy(p).GameObject.transform.rotation.eulerAngles:F1}");
                // The ground under it: a door's pivot is its top edge.
                yield return PutNew(p, OnGround(at));
                yield return Wait(3f);
                if (BuildMode.HeldBy(p) != null)
                {
                    Check($"{what}, {t}: it is put down", false, NotifyText(LocalPc(), "Upper center") ?? "");
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(2f);
                    continue;
                }
                float off = Quaternion.Angle(rot, DoorTurned(RunaItem(t).Rot));
                Info($"[rund] {what}, {t}: record turned {DoorTurned(RunaItem(t).Rot).eulerAngles:F1} at {RundPoint(RunaItem(t).Pos):F2}, was {rot.eulerAngles:F1} at {at:F2}");
                Check($"{what}, {t}: picked up open and put down, its record turned as before", off < 1f,
                    $"{off:F1} degrees, {Vector3.Distance(at, RundPoint(RunaItem(t).Pos)):F2} m from where it was");
            }
            _swDone = true;
        }

        // Build Mode left with a button in the hand.
        private IEnumerator SwLeftBuildMode()
        {
            const string what = "rund buttons, leaving Build Mode";
            var ok = new Outcome();
            yield return SwKeptYard(what, ok);
            if (!ok.Ok) yield break;
            yield return RunaField(ok);
            if (!ok.Ok) yield break;
            var p = Player(0);
            var item = RunaItems().FirstOrDefault(i => i.Key == HotButton);
            var records = RunaIds();
            int ours = NewOnes().Count, entries = Linked.Count;
            var want = SwWant(KeptTargets);
            if (item != null) yield return RunaPick(p, item);
            Check($"{what}: a button is carried first", BuildMode.HeldBy(p) != null);
            yield return DoorOnFoot();
            yield return Wait(3f);
            Check($"{what}: nothing is left in the hand or flying", !Flying(p) && BuildMode.HeldBy(p) == null, RundWhy(p));
            Check($"{what}: no record, thing or entry is left over", RunaIds().SetEquals(records) && NewOnes().Count == ours && Linked.Count == entries,
                $"records {RunaIds().Count} of {records.Count}, things {NewOnes().Count} of {ours}, entries {Linked.Count} of {entries}");
            yield return SwShows($"{what}: the states are as they were", want, 1f);
            _swDone = true;
        }

        // Every script of that name in the world's scenes.
        private static List<Component> SwScene(string script)
        {
            var found = new List<Component>();
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects())
                    found.AddRange(Scripts(root, script));
            return found;
        }

        // Everything a script's object shows: what is on, and how it is turned.
        private static string SwLooks(Component c, string members) => c == null ? "gone" : $"{(members.Length == 0 ? "" : Member(c, members))} "
            + string.Join("", c.GetComponentsInChildren<Transform>(true).Select(t => (t.gameObject.activeSelf ? "1" : "0") + t.localRotation.eulerAngles.ToString("F0")).ToArray())
            + string.Join("", c.GetComponentsInChildren<Collider>(true).Select(x => x.enabled ? "+" : "-").ToArray());

        private IEnumerator SwForSale()
        {
            const string what = "rund buttons, house for sale";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            var detect = SwScene("BuyableHousePropDetect").FirstOrDefault(d => d.GetComponent<Collider>() != null);
            if (detect == null) { Check($"{what}: one is loaded", false, "none is loaded at the open ground: nothing tried"); yield break; }
            var beside = OnGround(detect.GetComponent<Collider>().bounds.center);
            // The game's own, before anything of ours is there.
            var theirs = SwScene("BuyableHouseLock").Where(l => Vector3.Distance(l.transform.position, beside) < 60f).ToList();
            yield return StandUp(LocalPc(), beside + Vector3.forward * 12f, beside);
            yield return Wait(5f);
            var looks = theirs.Select(l => SwLooks(l, "IsLocked,bLocked")).ToList();
            var locked = Member(detect, "bLocked");
            var records = new StringBuilder(RunaLine("sw-g", PoshGate2, "sw-g", beside));
            records.Append(',').Append(RunaLine("sw-a", HotButton, "sw-a", OnGround(beside + Vector3.forward * 8f)));
            yield return RundPlant(what, records, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, new[] { "sw-g", "sw-a" }, ok);
            if (!ok.Ok) yield break;
            Info($"[rund] {what} at {beside:F1}: {theirs.Count} of the game's locks, area locked {locked}, our gate locked "
                + Member(Scripts(SwLive("sw-g").GameObject, "BuyableHouseLock").FirstOrDefault() ?? detect, "IsLocked,bLocked"));
            Check($"{what}: the line is made", Overlay.SetLinks("sw-a", new[] { "sw-g" }, Player(0)));
            yield return Wait(16f);
            Check($"{what}: our gate is shut at first", SwThing("sw-g") is GameThing g && g.State() == 0);
            yield return SwOnePress(what, new[] { "sw-g" });
            var now = theirs.Select(l => SwLooks(l, "IsLocked,bLocked")).ToList();
            Check($"{what}: the game's own locks and gates are as before", theirs.Count > 0 && now.SequenceEqual(looks),
                $"{theirs.Count} looked at, {now.Where((n, i) => n != looks[i]).Count()} changed");
            Check($"{what}: the house is as before", Equals(Member(detect, "bLocked"), locked), $"{Member(detect, "bLocked")}, was {locked}");
            _swDone = true;
        }

        private IEnumerator SwBank()
        {
            const string what = "rund buttons, real bank";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            var lasers = SwScene("BankLazer");
            var looked = "the open ground";
            if (lasers.Count == 0)
            {
                var bank = SwScene("Bank").FirstOrDefault();
                var at = bank == null ? new Vector3(CouchAt.x, 0f, CouchAt.z) : bank.transform.position;
                looked += bank == null ? " and the couch house" : $" and the bank at {at:F0}";
                yield return Travel(at.x, at.z, () => Ground(at.x, at.z), ok);
                lasers = SwScene("BankLazer");
            }
            if (lasers.Count == 0) { Check($"{what}: its lasers are loaded", false, $"none at {looked}: nothing tried"); yield break; }
            var beside = OnGround(lasers[0].transform.position + Vector3.forward * 25f);
            yield return StandUp(LocalPc(), beside + Vector3.forward * 8f, beside);
            yield return Wait(8f);
            var looks = lasers.Select(l => SwLooks(l, "")).ToList();
            var records = new StringBuilder(RunaLine("sw-a", HotButton, "sw-a", beside));
            records.Append(',').Append(RunaLine("sw-laser", LaserWire, "sw-laser", OnGround(beside + Vector3.right * 6f)));
            yield return RundPlant(what, records, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, new[] { "sw-a", "sw-laser" }, ok);
            if (!ok.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-a", new[] { "sw-laser" }, Player(0)));
            yield return Wait(16f);
            if (!SwBox("sw-a", out var middle, out var through)) { Check($"{what}: the button's box is known", false); yield break; }
            yield return StandUp(LocalPc(), middle - through * 2.2f, middle);
            int before = Presses("sw-a");
            for (int i = 0; i < 20; i++) yield return SwWalkOver("sw-a", middle, through, i % 2 == 0 ? 1f : -1f);
            Check($"{what}: 20 walks press", Presses("sw-a") - before >= 18, $"{Presses("sw-a") - before}");
            int changed = lasers.Where((l, i) => SwLooks(l, "") != looks[i]).Count();
            Check($"{what}: its lasers are as before", changed == 0, $"{changed} of {lasers.Count} changed, found from {looked}");
            _swDone = true;
        }

        // A loose crate lying on a button, through two trips away and a load.
        private IEnumerator SwCrate()
        {
            const string what = "rund buttons, crate", Crate = "a6384f8447cbfc142a51e5f9000410e7";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            if (!ModWorldObjects.IsKnown(Crate)) { Check($"{what}: this version has it", false, Crate); yield break; }
            var spot = OnGround(_field + new Vector3(-10f, 0f, -12f));
            var records = new StringBuilder(RunaLine("sw-a", HotButton, "sw-a", spot));
            records.Append(',').Append(RunaLine("sw-g", PoshGate2, "sw-g", OnGround(_field + new Vector3(-10f, 0f, -28f))));
            records.Append(',').Append(RunaLine("sw-crate", Crate, "sw-crate", spot + Vector3.up * 0.6f).Replace("\"physics\":false", "\"physics\":true"));
            yield return RundPlant(what, records, ok);
            if (!ok.Ok) yield break;
            var ids = new[] { "sw-a", "sw-g", "sw-crate" };
            yield return SwPlaced(what, ids, ok);
            if (!ok.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-a", new[] { "sw-g" }, Player(0)));
            yield return Wait(16f);
            bool Lies()
            {
                var kind = Overlay.KindOf("sw-a");
                return kind != null && Overlay.RecordPose("sw-a", out var pos, out var rot) && GameFields.Who(GameFields.Trigger(kind.Key), pos, rot) == 1;
            }
            Check($"{what}: it lies loose on the button", RundLive("sw-crate") is ModWorldObject box && !box.IsFixed && Lies());
            Switches.Set("sw-g", true, true);
            var want = SwWant(new[] { "sw-g" });
            yield return SwShows($"{what}: the gate is set open", want);
            int before = Presses("sw-a");
            for (int i = 1; i <= 2; i++)
            {
                yield return SwAwayAndBack($"{what}, trip {i}", ids, null, ok);
                if (!ok.Ok) yield break;
                yield return Wait(20f);
                Check($"{what}, trip {i}: it still lies on the button", Lies());
                yield return SwShows($"{what}, trip {i}: the state doesn't flip", want, 1f);
            }
            _store.Flush();
            yield return RundWorldAgain(ok);
            if (!ok.Ok) { Check($"{what}: the world is loaded again", false, ok.Detail); yield break; }
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what + ", loaded", ids, ok);
            if (!ok.Ok) yield break;
            yield return Wait(20f);
            Check($"{what}, loaded: it still lies on the button", Lies());
            yield return SwShows($"{what}, loaded: the state doesn't flip", want, 1f);
            Check($"{what}: nothing was pressed", Presses("sw-a") == before, $"{Presses("sw-a") - before}");
            _swDone = true;
        }

        private IEnumerator SwLinksFrames(List<double> into)
        {
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                into.Add(FrameCost.Last[FrameCost.Links]);
            }
            into.Sort();
        }

        private IEnumerator SwCost()
        {
            const string what = "rund buttons, frame cost";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            if (!UseFile(RundEmpty())) { Check($"{what}: the file is emptied", false); yield break; }
            yield return Wait(5f);
            var none = new List<double>();
            yield return SwLinksFrames(none);
            var records = new StringBuilder();
            var ids = new List<string>();
            for (int i = 0; i < 200; i++)
            {
                var at = OnGround(_field + new Vector3((i % 20 - 9.5f) * 3f, 0f, 6f + i / 20 * 3f));
                if (records.Length > 0) records.Append(',');
                records.Append(RunaLine("sw-b" + i, HotButton, "b", at).Replace("\"physics\":false", "\"physics\":false,\"links\":[\"sw-l" + i + "\"]"));
                RundLine(records, "sw-l" + i, Shapes.LampDome, at + new Vector3(1.5f, 2f, 0f), 0f, 1f, 0.5f, 1f);
                ids.Add("sw-b" + i);
                ids.Add("sw-l" + i);
            }
            Check($"{what}: the 400 are planted", UseFile(WithRecords(RundEmpty(), records)));
            // One a frame, and the game's things take longer: until no more arrive for 10 s.
            int standing = 0;
            float last = Time.realtimeSinceStartup, from = last;
            while (standing < ids.Count && Time.realtimeSinceStartup - last < 10f && Time.realtimeSinceStartup - from < 180f)
            {
                yield return Wait(2f);
                int now = ids.Count(i => RundLive(i) != null);
                if (now > standing) (standing, last) = (now, Time.realtimeSinceStartup);
            }
            yield return Wait(10f);
            // Lamps of ours get no entry: only the 200 buttons.
            Check($"{what}: they stand", standing >= 390 && Linked.Count == 200, $"{standing} of {ids.Count} standing, {Linked.Count} entries");
            var full = new List<double>();
            yield return SwLinksFrames(full);
            Check($"{what}: under 0.1 ms a frame with 400 things, 200 of them entries", full[150] < 0.1 && standing >= 390,
                $"median {none[150]:F4} ms with none, {full[150]:F4} ms with {Linked.Count}, the 95th of 100 {full[285]:F4}");
            Check($"{what}: the file is emptied again", UseFile(RundEmpty()));
            _swDone = true;
        }
    }
}
