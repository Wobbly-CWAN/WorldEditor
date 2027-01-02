// s:marker, version 0.4.0: markers and start places, placed by hand from the menu: on the ground, in the air, about 80 m up
// and on water. Their group in the menu, rows, numbers, names and lines; what a view picks among them; hidden and not solid
// in play; a house edited with markers all around it, which must go as without them; and the inside of a building. Pictures
// "rund-marker-1" to "-8" at 1280 x 720.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string MkCourse = "Island race", MkChair = "cdd7dee5e9a7a8f4e94e511f30ce5058", MkNamesObject = "BuildMode marker names";

        // The course's open ground, and its three rings.
        private Vector3 _mkAt;
        private readonly List<string> _mkRings = new List<string>();

        private IEnumerator RundMarkerSection()
        {
            var sky = SaveSky();
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            bool noAgain = BuildMode.NoAgain;
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            try { yield return MarkerRun(); }
            finally
            {
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                BuildMode.NoAgain = noAgain;
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
                RestoreSky(sky);
            }
        }

        private IEnumerator MarkerRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("marker", at);
            if (!at.Ok) yield break;
            _mkAt = OnGround(_field + new Vector3(12f, 0f, -16f));
            _mkRings.Clear();
            Screen.SetResolution(1280, 720, Screen.fullScreenMode);
            yield return SetHour(LampDay);
            SetWeather(FindWeathers("marker").Clear);
            yield return Wait(8f);
            var p = Player(0);

            yield return Guard("marker 1: the menu has them in Special", MkMenu(p), 60f);
            // As a player has it: after a put-down the next one comes by itself.
            BuildMode.NoAgain = false;
            yield return Guard("marker 2: a course of three rings", MkRings(p), 180f);
            yield return Guard("marker 3: rows, numbers and making room", MkRowsAndRoom(p), 120f);
            yield return Guard("marker 4: a box, a round one and a start place", MkKinds(p), 150f);
            yield return Guard("marker 5: what a view picks", MkPicking(p), 120f);
            yield return Guard("marker 6: in play", MkPlay(p), 90f);
            yield return Guard("marker 7: a start place about 80 m up", MkHigh(p), 120f);
            BuildMode.NoAgain = true;
            yield return Guard("marker 8: a house edited with markers around it", MkEditing(p), 420f);
            yield return Guard("marker 9: the inside of a building", MkIndoors(p), 120f);
            yield return Guard("marker 10: on water", MkWater(p), 240f);
            yield return Guard("marker 11: undo, rings, sizes, picking and vehicles", MkFaults(p), 300f);
            BuildMode.NoAgain = true;
            yield return Guard("marker 12: in and out on foot, by car and by plane, and a held gate", MkTravel(p), 300f);
            yield return EndCamera();
            _rundDone = true;
        }

        // ------------------------------------------------------------------ the helpers

        private static ModWorldObject MkPointed(ModPlayer p) => BuildMode.SessionOf(p)?.Pointed;

        private IEnumerator MkHandEmpty(ModPlayer p)
        {
            // The next one may still be on its way.
            yield return Wait(1f);
            for (int i = 0; i < 3 && BuildMode.HeldBy(p) != null; i++)
            {
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.8f);
            }
        }

        // The camera there, then A: the one new record's id goes into `made`.
        private IEnumerator MkPut(ModPlayer p, string key, Vector3 from, Vector3 aim, string what, List<string> made)
        {
            yield return RundCamera(p, from, aim, what);
            yield return Wait(1f);
            string line = RundTitle(p);
            var before = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            _store.Flush();
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var rec = added.Count == 1 ? RunaItem(added[0]) : null;
            SkSays($"{what}: one is put down", rec?.Key == key ? null : $"{added.Count} new, {RundSays(rec)}",
                $"'{line}', {RundSays(rec)}");
            made.Add(rec?.Key == key ? added[0] : null);
        }

        private float MkOver(string id) => RunaItem(id) is MapItem r ? r.Pos[1] - (Ground(r.Pos[0], r.Pos[2])?.y ?? r.Pos[1]) : float.NaN;

        private IEnumerator MkWindow(ModPlayer p, string id, Vector3 from, Vector3 aim, string what)
        {
            KitProbe.Window(p)?.Close();
            yield return Frames(3);
            yield return RundCamera(p, from, aim, what);
            yield return Wait(0.6f);
            var pointed = MkPointed(p);
            var live = RundLive(id);
            SkSays($"{what}: the marker is what's pointed at", live != null && pointed == live ? null : $"pointed at {Named(pointed)}; {MkRays(p)}");
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            Check($"{what}: X opens its window", KitProbe.Window(p) != null, RundTitle(p));
        }

        // How far each of the hand's rays gets along the camera's aim.
        private static string MkRays(ModPlayer p)
        {
            if (!(BuildMode.CameraOf(p) is ModFlyCamera camera)) return "no camera";
            var ray = camera.Aim;
            string bar = Overlay.MarkerBar(ray, MarkerHand.PickReach, out float barAt) != null ? $"{barAt:F2} m" : "none";
            string box = Overlay.MarkerBox(ray, MarkerHand.PickReach, out float boxAt) != null ? $"{boxAt:F2} m" : "none";
            string ground = ModWorldObjects.Surface(ray, MarkerHand.PickReach, out var point, out _) ? $"{Vector3.Distance(ray.origin, point):F2} m" : "none";
            return $"bar {bar}, box {box}, surface {ground}";
        }

        private IEnumerator MkClose(ModPlayer p)
        {
            KitProbe.Window(p)?.Close();
            yield return Wait(0.6f);
        }

        private void MkRows(ModPlayer p, string what, string[] there, string[] never)
        {
            var labels = KitProbe.Rows(p).Select(r => r.Label).ToList();
            var missing = there.Where(l => !labels.Contains(l)).ToList();
            var extra = never.Where(labels.Contains).ToList();
            SkSays(what, missing.Count == 0 && extra.Count == 0 ? null : $"without [{string.Join(", ", missing.ToArray())}], with [{string.Join(", ", extra.ToArray())}]", Rows(p));
        }

        private static string[] MkNames() => Resources.FindObjectsOfTypeAll<TextMeshProUGUI>()
            .Where(t => t != null && t.name == MkNamesObject && t.gameObject.activeInHierarchy).Select(t => t.text).OrderBy(t => t, StringComparer.Ordinal).ToArray();

        // Every standing marker drawn and solid to nothing, or seen with trigger frames.
        private void MkSeen(string what, bool seen)
        {
            var wrong = new List<string>();
            int count = 0;
            foreach (var rec in RunaRecords().Where(r => Shapes.IsMarker(r.Key)))
            {
                var live = RundLive(rec.Id);
                if (live == null) { wrong.Add(rec.Key + " isn't there"); continue; }
                count++;
                int drawn = live.GameObject.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled);
                var colliders = live.GameObject.GetComponentsInChildren<Collider>(true).Where(c => c.enabled).ToArray();
                if ((drawn > 0) != seen) wrong.Add($"{rec.Key} draws {drawn}");
                if (colliders.Any(c => !c.isTrigger)) wrong.Add(rec.Key + " is solid");
                if (!seen && colliders.Length > 0) wrong.Add($"{rec.Key} has {colliders.Length} colliders on");
            }
            SkSays(what, count > 0 && wrong.Count == 0 ? null : count == 0 ? "no marker in the file" : string.Join(", ", wrong.ToArray()), $"{count} markers");
        }

        // ------------------------------------------------------------------ 1: the menu

        private IEnumerator MkMenu(ModPlayer p)
        {
            var special = Catalogue.Tab("house").Where(i => i.Group == "Special").Select(i => i.Name).ToArray();
            SkSays("marker 1: Special has the spawn point, the start place and the three markers",
                special.SequenceEqual(new[] { "Spawn point", "Start place", "Box marker", "Round marker", "Ring marker" }) ? null : string.Join(", ", special));
            var flying = new Outcome();
            yield return RundFly(p, "marker 1", flying);
            if (!flying.Ok) yield break;
            yield return Tap(p, MenuKeys.Open);
            yield return RunaWait(() => KitProbe.Window(p)?.Title == BuildMenu.Title, 5f, "the Build menu");
            if (KitProbe.Window(p)?.Title != BuildMenu.Title) { Check("marker 1: the Build menu opens", false, RundWhy(p)); yield break; }
            KitProbe.Window(p).TabId = "house";
            yield return Wait(2f);
            yield return Shot("rund-marker-1");
            yield return MkClose(p);
        }

        // ------------------------------------------------------------------ 2: three rings by hand, numbered

        private IEnumerator MkRings(ModPlayer p)
        {
            var ready = new Outcome();
            yield return RundHold(p, Shapes.MarkerRing, ready);
            if (!ready.Ok) yield break;
            yield return MkPut(p, Shapes.MarkerRing, _mkAt + new Vector3(0f, 5f, -10f), _mkAt, "marker 2, a ring on the ground", _mkRings);
            string first = _mkRings[0];
            if (first == null) yield break;
            SkSays("marker 2: a quarter of it is in the ground", StackRules.At(MkOver(first), -Shapes.Find(Shapes.MarkerRing).Sizes[0][1] / 4f, 0.15));
            yield return MkHandEmpty(p);

            float middle = Shapes.Find(Shapes.MarkerRing).Sizes[0][1] / 2f;
            var pivot = RundPoint(RunaItem(first).Pos);
            var through = pivot + Vector3.up * middle;
            yield return MkWindow(p, first, through + new Vector3(0f, 0f, -10f), through, "marker 2, through the ring's middle");
            Check("marker 2: a name is taken", KitProbe.Type(p, "Name", MkCourse) == null, KitProbe.Help(p));
            yield return Wait(0.5f);
            Check("marker 2: a number is taken", KitProbe.Type(p, MarkerRows.NumberLabel, "1") == null, KitProbe.Help(p));
            yield return Wait(0.5f);
            // For the picture sheet: the button of the ring's blocks (topic arena-walls).
            Check("marker 2: the window has \"Foam blocks for vanilla\"", KitProbe.Focus(p, MarkerRows.SidesLabel), Rows(p));
            yield return Wait(0.5f);
            yield return Shot("round-arena-walls-foam-blocks-button");
            yield return MkClose(p);
            _store.Flush();
            var rec = RunaItem(first);
            SkSays("marker 2: the record has both", rec?.Label == MkCourse && MarkerSpec.Number(rec) == 1 ? null : $"'{rec?.Label}' {(rec == null ? null : MarkerSpec.Number(rec))}");

            // The last thing again: the same name and the next number.
            yield return AgainZ();
            yield return AgainArrives(p, "marker 2, the ring again");
            var held = BuildMode.HeldBy(p);
            var named = held == null ? (null, (int?)null) : Overlay.MarkerNamed(held);
            SkSays("marker 2: the next one is number 2", named.Item1 == MkCourse && named.Item2 == 2 ? null : $"held {Named(held)}, '{named.Item1}' {named.Item2}");
            if (held == null) yield break;
            var from = _mkAt + new Vector3(0f, 4f, -10f);
            yield return RundCamera(p, from, _mkAt + new Vector3(0f, 8f, 10f), "marker 2, ring 2 in the air");
            yield return Wait(1f);
            string line = RundTitle(p);
            SkSays("marker 2: the hand's line says how high and how far", line != null && line.Contains(" m up") && line.Contains("m from number 1") ? null : $"'{line}'", line);
            yield return MkPut(p, Shapes.MarkerRing, from, _mkAt + new Vector3(0f, 8f, 10f), "marker 2, ring 2 in the air", _mkRings);
            yield return Wait(2f);
            yield return MkPut(p, Shapes.MarkerRing, _mkAt + new Vector3(6f, 6f, -10f), _mkAt + new Vector3(8f, 14f, 10f), "marker 2, ring 3 by clicking on", _mkRings);
            yield return MkHandEmpty(p);
            if (_mkRings.Any(i => i == null)) yield break;
            var numbers = _mkRings.Select(i => RunaItem(i)).Select(r => $"{r?.Label} {(r == null ? null : MarkerSpec.Number(r))}").ToArray();
            SkSays("marker 2: three of one name, numbers 1 to 3", numbers.SequenceEqual(new[] { MkCourse + " 1", MkCourse + " 2", MkCourse + " 3" }) ? null : string.Join(", ", numbers));
            SkSays("marker 2: the second and third float", MkOver(_mkRings[1]) > 2f && MkOver(_mkRings[2]) > 2f ? null : $"{MkOver(_mkRings[1]):F1} and {MkOver(_mkRings[2]):F1} m up");

            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("marker 2: undo takes ring 3 away", step.Ok && !RunaIds().Contains(_mkRings[2]) ? null : step.Detail);
            yield return RunaStep(p, false, step);
            yield return Wait(2f);
            SkSays("marker 2: redo brings it back, number 3", step.Ok && RunaItem(_mkRings[2]) is MapItem b && MarkerSpec.Number(b) == 3 ? null : step.Detail);

            yield return RundCamera(p, _mkAt + new Vector3(-6f, 8f, -34f), _mkAt + new Vector3(4f, 7f, 8f), "marker 2, the course");
            yield return Wait(2f);
            var shown = MkNames();
            SkSays("marker 2: each ring's name and number are over it", new[] { " 1", " 2", " 3" }.All(n => shown.Contains(MkCourse + n)) ? null : $"shown: {string.Join(", ", shown)}");
            var lines = MarkerHand.Lines(MarkerShow.Points(null));
            SkSays("marker 2: two lines, 1 to 2 and 2 to 3", lines.Count == 2 ? null : $"{lines.Count} lines");
            MkSeen("marker 2: in Build Mode they are drawn, and nothing of them is solid", true);
            yield return Shot("rund-marker-2");
        }

        // ------------------------------------------------------------------ 3: rows and numbers

        private IEnumerator MkRowsAndRoom(ModPlayer p)
        {
            if (_mkRings.Count != 3 || _mkRings.Any(i => i == null)) { Check("marker 3: the three rings are there to start from", false); yield break; }
            string second = _mkRings[1];
            var aim = RundPoint(RunaItem(second).Pos) + Vector3.up * (Shapes.Find(Shapes.MarkerRing).Sizes[0][1] / 2f);
            // From beyond it: from the near side ring 1 is in the way.
            var from = aim + new Vector3(0f, 0f, 10f);
            yield return MkWindow(p, second, from, aim, "marker 3, ring 2");
            MkRows(p, "marker 3: the ring's rows",
                new[] { "Name", MarkerRows.NumberLabel, "Size", "On foot", "Cars", "Planes", "Boats", "Things", MarkerRows.DoesLabel, MarkerRows.RoomLabel, "Delete" },
                new[] { MarkerRows.HoldLabel, MarkerRows.WhichLabel, MarkerRows.CarriedLabel });
            yield return Shot("rund-marker-3");
            var was = SkLines();
            Check("marker 3: 'Planes' is pressed", KitProbe.Press(p, "Planes"), Rows(p));
            yield return Wait(0.5f);
            _store.Flush();
            SkSays("marker 3: the ring no longer counts planes", MarkerSpec.Who(RunaItem(second))?.Contains(MarkerSpec.Planes) == false ? null : RunaRecord(second));
            Check("marker 3: the number 1 is typed", KitProbe.Type(p, MarkerRows.NumberLabel, "1") == null, KitProbe.Help(p));
            yield return Wait(0.5f);
            Check("marker 3: the window says two are number 1", KitProbe.Rows(p).Any(r => r.Label == "Two are number 1."), Rows(p));
            yield return MkClose(p);
            var step = new Outcome();
            for (int i = 0; i < 2; i++)
            {
                yield return RunaStep(p, true, step);
                yield return Wait(1f);
            }
            SkSays("marker 3: two undos take both changes back", step.Ok ? StackRules.Same(was, SkLines()) : step.Detail);

            yield return MkWindow(p, second, from, aim, "marker 3, making room");
            Check("marker 3: 'Make room here' is pressed", KitProbe.Press(p, MarkerRows.RoomLabel), Rows(p));
            yield return Wait(1f);
            yield return MkClose(p);
            _store.Flush();
            string Numbered() => string.Join(",", _mkRings.Select(i => MarkerSpec.Number(RunaItem(i))?.ToString() ?? "-").ToArray());
            SkSays("marker 3: from number 2 on they moved up", Numbered() == "1,3,4" ? null : Numbered());
            yield return RunaStep(p, true, step);
            yield return Wait(1f);
            SkSays("marker 3: as one step", step.Ok && Numbered() == "1,2,3" ? null : Numbered());
        }

        // ------------------------------------------------------------------ 4: the other three kinds

        private IEnumerator MkKinds(ModPlayer p)
        {
            var made = new List<string>();
            var ready = new Outcome();
            Vector3 box = OnGround(_mkAt + new Vector3(-12f, 0f, 0f)), start = OnGround(_mkAt + new Vector3(-12f, 0f, -9f));
            var round = _mkAt + new Vector3(-12f, 6f, 12f);
            yield return RundHold(p, Shapes.MarkerBox, ready);
            if (ready.Ok) yield return MkPut(p, Shapes.MarkerBox, box + new Vector3(0f, 6f, -9f), box, "marker 4, a box on the ground", made);
            yield return MkHandEmpty(p);
            yield return RundHold(p, Shapes.MarkerRound, ready);
            // Looking a little up, at nothing within reach: it floats 20 m ahead.
            if (ready.Ok) yield return MkPut(p, Shapes.MarkerRound, round + new Vector3(0f, -1f, -20f), round, "marker 4, a round one floating", made);
            yield return MkHandEmpty(p);
            yield return RundHold(p, Shapes.MarkerStart, ready);
            if (ready.Ok) yield return MkPut(p, Shapes.MarkerStart, start + new Vector3(0f, 5f, -7f), start, "marker 4, a start place on the ground", made);
            SkSays("marker 4: on the ground nothing warns about a drop",
                (NotifyText(LocalPc(), "Upper center") ?? "").Contains("drops") ? NotifyText(LocalPc(), "Upper center") : null);
            yield return MkHandEmpty(p);
            if (made.Count != 3 || made.Any(i => i == null)) yield break;
            SkSays("marker 4: the box and the start place are on the ground", Mathf.Abs(MkOver(made[0])) < 0.15f && Mathf.Abs(MkOver(made[2])) < 0.15f
                ? null : $"{MkOver(made[0]):F2} and {MkOver(made[2]):F2} m over it");
            SkSays("marker 4: the round one floats", MkOver(made[1]) > 2f ? null : $"{MkOver(made[1]):F2} m over it");

            var at = RundPoint(RunaItem(made[2]).Pos) + Vector3.up * 0.05f;
            yield return MkWindow(p, made[2], at + new Vector3(0f, 4f, -5f), at, "marker 4, the start place");
            MkRows(p, "marker 4: a start place has a name, a number and Delete", new[] { "Name", MarkerRows.NumberLabel, "Delete" },
                new[] { "On foot", "Cars", "Size", "Width", "Height", MarkerRows.DoesLabel });
            yield return MkClose(p);

            var live = RundLive(made[0]);
            Check("marker 4: the box is set to switch what it's connected to",
                live != null && Overlay.EditMarker(live, p, "changed", r => MarkerSpec.SetDoes(r, MarkerSpec.Switch)), "refused");
            yield return RundCamera(p, _mkAt + new Vector3(-22f, 9f, -20f), _mkAt + new Vector3(-10f, 3f, 3f), "marker 4, the three");
            yield return Wait(2f);
            yield return Shot("rund-marker-4");
        }

        // ------------------------------------------------------------------ 5: picking

        private IEnumerator MkPicking(ModPlayer p)
        {
            var at = OnGround(_mkAt + new Vector3(8f, 0f, -26f));
            var records = new StringBuilder();
            foreach (var r in RunaRecords()) records.Append(records.Length > 0 ? "," : "").Append(r.Line.Trim().TrimEnd(','));
            var kept = RunaIds().Count();
            RundLine(records, "mk-pick", Shapes.MarkerBox, at, 0f, 4f, 3f, 4f);
            records.Append(',').Append(RunaLine("mk-chair", MkChair, "Chair", at));
            var ready = new Outcome();
            yield return RundPlant("marker 5", records, ready);
            if (!ready.Ok) yield break;
            yield return Wait(3f);
            SkSays("marker 5: what stood there still does", RunaIds().Count() == kept + 2 ? null : $"{RunaIds().Count()} records, {kept} before");
            var chair = Box(RundLive("mk-chair").GameObject).center;
            yield return RundCamera(p, chair + new Vector3(0f, 1.5f, -6f), chair, "marker 5, a chair in a box");
            yield return Wait(0.8f);
            SkSays("marker 5: the chair is picked through the box", MkPointed(p) == RundLive("mk-chair") ? null : $"pointed at {Named(MkPointed(p))}");
            var high = at + new Vector3(1f, 2.4f, 0f);
            yield return RundCamera(p, high + new Vector3(0f, 0f, -8f), high, "marker 5, the box over the chair");
            yield return Wait(0.8f);
            SkSays("marker 5: its empty middle picks the box", MkPointed(p) == RundLive("mk-pick") ? null : $"pointed at {Named(MkPointed(p))}");
            // Past 60 m the box isn't picked through any more, but a marker in the middle of the view is found up to 350 m.
            foreach (var (far, off, picked) in new[] { (50f, 0f, true), (68f, 0f, true), (68f, 8f, false) })
            {
                // From the north: to the south the camera would be too far from the character.
                yield return RundCamera(p, high + new Vector3(0f, 6f, far), high + new Vector3(off, 0f, 0f), $"marker 5, from {far} m");
                yield return Wait(0.8f);
                SkSays($"marker 5: from {far} m{(off > 0f ? ", looking beside it," : "")} it is {(picked ? "" : "not ")}picked", (MkPointed(p) == RundLive("mk-pick")) == picked ? null : $"pointed at {Named(MkPointed(p))}");
            }
        }

        // ------------------------------------------------------------------ 6: play

        private IEnumerator MkPlay(ModPlayer p)
        {
            yield return MkHandEmpty(p);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(3f);
            MkSeen("marker 6: out of Build Mode nothing is drawn or solid", false);
            var names = MkNames();
            SkSays("marker 6: and no names", names.Length == 0 ? null : string.Join(", ", names));
            yield return Look("marker", _mkAt + new Vector3(-6f, 8f, -34f), _mkAt + new Vector3(4f, 7f, 8f), 1.5f);
            yield return Shot("rund-marker-5");
            yield return EndCamera();
            var inBox = RunaRecords().FirstOrDefault(r => r.Id == "mk-pick");
            if (inBox != null)
            {
                // Inside a box, at its wall: a solid one would push the character out.
                var spot = RundPoint(inBox.Pos) + new Vector3(2f, 1f, 1f);
                yield return StandUp(LocalPc(), spot, spot + Vector3.forward);
                yield return Wait(1.5f);
                var off = Hips() - spot;
                off.y = 0f;
                SkSays("marker 6: the character stands in a marker's wall", off.magnitude < 0.6f ? null : $"{off.magnitude:F2} m aside");
                yield return StandUp(LocalPc(), _field + Vector3.up, _field + Vector3.forward);
            }
            BuildMode.Start(p);
            yield return Wait(2f);
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            MkSeen("marker 6: back in Build Mode they are there", true);
        }

        // ------------------------------------------------------------------ 7: high up

        private IEnumerator MkHigh(ModPlayer p)
        {
            var ready = new Outcome();
            yield return RundHold(p, Shapes.MarkerStart, ready);
            if (!ready.Ok) yield break;
            var me = LocalPc().GetPlayerTransform().position;
            // By flying, as a player does: how high does the camera get?
            yield return FlyTo(p, me + Vector3.up * 80f, 25f);   // the camera's limit
            float high = CameraAt(p).y - me.y;
            SkSays("marker 7: flying gets 70 m or more over the character", high >= 70f ? null : $"{high:F1} m", $"{high:F1} m");
            var from = me + Vector3.up * Mathf.Min(high, 76f);
            var made = new List<string>();
            yield return MkPut(p, Shapes.MarkerStart, from, from + new Vector3(0f, 0f, 20f), "marker 7, a start place up there", made);
            string said = NotifyText(LocalPc(), "Upper center") ?? "";
            SkSays("marker 7: it warns that whoever starts there drops", said.Contains("drops") ? null : $"'{said}'");
            yield return MkHandEmpty(p);
            if (made[0] == null) yield break;
            SkSays("marker 7: it stands 70 m or more over the ground", MkOver(made[0]) >= 70f ? null : $"{MkOver(made[0]):F1} m", $"{MkOver(made[0]):F1} m");
            var at = RundPoint(RunaItem(made[0]).Pos);
            yield return RundCamera(p, at + new Vector3(0f, 2f, -8f), at, "marker 7, the picture");
            yield return Wait(1.5f);
            yield return Shot("rund-marker-6");
        }

        // ------------------------------------------------------------------ 8: map editing with markers around

        private List<(string Id, string Key, Vector3 At, float W, float H, float D)> MkAround() => new List<(string, string, Vector3, float, float, float)>
        {
            ("mk-around", Shapes.MarkerBox, new Vector3(0f, -0.5f, 0f), 12f, 6f, 12f),
            ("mk-inside", Shapes.MarkerRound, new Vector3(1f, 0f, 1f), 4f, 3f, 4f),
            ("mk-wallring", Shapes.MarkerRing, new Vector3(-4f, -1f, 0f), 6f, 6f, 0.5f),
            ("mk-begin", Shapes.MarkerStart, new Vector3(2f, 0.02f, -2f), 1.5f, 0.1f, 1.5f),
        };

        private IEnumerator MkEditing(ModPlayer p)
        {
            _skAt = RundBare(_field + new Vector3(-6f, 0f, 16f)) + Vector3.up * 0.25f;
            var ready = new Outcome();
            var made = new List<string>();
            // The same view without markers and with them: the same place.
            Vector3 from = new Vector3(-2f, 8f, -11f), aim = new Vector3(-2f, 3.7f, -4.1f);
            var places = new List<string>();
            foreach (bool around in new[] { false, true })
            {
                yield return MkHandEmpty(p);
                var records = new StringBuilder();
                foreach (var x in StackRules.Low()) RundLine(records, x.Id, x.Key, _skAt + new Vector3(x.X, x.Y, x.Z), x.Yaw, x.W, x.H, x.D, x.Colour);
                if (around)
                    foreach (var m in MkAround()) RundLine(records, m.Id, m.Key, _skAt + m.At, m.Key == Shapes.MarkerRing ? 90f : 0f, m.W, m.H, m.D, "blue");
                if (around) RundLine(records, "mk-out", Shapes.MarkerBox, _skAt + new Vector3(12f, 0f, 0f), 0f, 1f, 1f, 1f, "blue");
                yield return RundPlant(around ? "marker 8, with markers" : "marker 8, the house", records, ready);
                if (ready.Ok) yield return RundHold(p, "wall", ready);
                if (!ready.Ok) yield break;
                yield return SkView(p, _skAt, from, aim, "marker 8, a wall on top");
                yield return Wait(0.5f);
                var s = NearChosen(p);
                places.Add(s == null ? "no place" : $"{RundPlace(s)}, {RundOutline(p)}");
            }
            SkSays("marker 8: a wall snaps to the same place with markers around as without", places[0] == places[1] && places[0] != "no place" ? null : $"'{places[0]}' and '{places[1]}'", places[1]);
            SkPlace(p, "marker 8: on top, green", _skAt, true, StackRules.Row, "green");

            var marks = MkAround().ToDictionary(m => m.Id, m => RunaRecord(m.Id));
            // Beside the house: it stays when the house goes elsewhere.
            marks["mk-out"] = RunaRecord("mk-out");
            void Unchanged(string what) => SkSays(what + ": the markers are as they were", marks.All(m => RunaRecord(m.Key) == m.Value) ? null
                : string.Join(", ", marks.Keys.Where(k => RunaRecord(k) != marks[k]).ToArray()));
            var was = SkLines();
            yield return SkPress(p, made);
            var rec = made.Count == 1 ? RunaItem(made[0]) : null;
            SkSays("marker 8: the wall goes down on top", rec?.Key != "wall" ? $"{made.Count} new, {RundSays(rec)}" : StackRules.At(rec.Pos[1] - _skAt.y, StackRules.Row));
            Unchanged("marker 8, a wall put down");
            yield return MkHandEmpty(p);
            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("marker 8: undo takes it away and nothing else", step.Ok ? StackRules.Same(was, SkLines()) : step.Detail);

            // Copy of a wall: a new one of it in the hand, with the house's markers around the view.
            var wall = RundLive("sk-low-s1");
            if (wall == null) { Check("marker 8: the south wall stands", false); yield break; }
            var t = wall.GameObject.transform;
            var face = t.position + Vector3.up * 2f;
            yield return SkView(p, _skAt, face + t.forward * 8f + Vector3.up - _skAt, face - _skAt, "marker 8, copy");
            yield return Wait(0.5f);
            SkSays("marker 8: the wall is pointed at, through the box", MkPointed(p) == wall ? null : $"pointed at {Named(MkPointed(p))}");
            yield return AgainClick();
            yield return AgainArrives(p, "marker 8, the copy");
            var held = BuildMode.HeldBy(p);
            SkSays("marker 8: Copy gives a wall", held != null && Overlay.MenuKey(held) == "wall" ? null : Named(held));
            yield return MkHandEmpty(p);

            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return RundCamera(p, face + t.forward * 7f + Vector3.up, face, "marker 8, paint");
            yield return PtStep(p, 0);
            yield return PtColour(p, PtGreen);
            was = SkLines();
            yield return PtClick(p);
            SkSays("marker 8: paint goes on the wall", PtFront("sk-low-s1") == PtGreen ? null : PtSides("sk-low-s1"));
            SkSays("marker 8: and on nothing else", StackRules.Same(was, SkLines(), "sk-low-s1"));
            Unchanged("marker 8, painted");
            yield return PtBuildMode(p);
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            SkSays("marker 8: one undo takes the paint off", step.Ok ? StackRules.Same(was, SkLines()) : step.Detail);

            var doors = new List<string>();
            var flying = new Outcome();
            yield return RundFly(p, "marker 8, a door", flying);
            if (!flying.Ok) yield break;
            was = SkLines();
            string whole = SkWall(RunaItem("sk-low-s2"));
            yield return DoorBackPut(p, "sk-low-s2", doors, "marker 8");
            _store.Flush();
            SkSays("marker 8: a door goes into a wall", doors.Count == 1 && RunaItem("sk-low-s2")?.Key == "wall.door" ? null : $"{doors.Count} doors, {RundSays(RunaItem("sk-low-s2"))}");
            Unchanged("marker 8, a door put in");
            yield return SkView(p, _skAt, new Vector3(2f, 3f, -11f), new Vector3(0f, 2f, 0f), "marker 8, the picture");
            yield return Wait(1.5f);
            yield return Shot("rund-marker-7");
            if (doors.Count == 1)
            {
                var doorway = RundLive("sk-low-s2").GameObject.transform;
                yield return DoorBackDelete(p, doors[0], doorway.position + Vector3.up * 2.5f, doorway.forward, "marker 8",
                    doorway.position + Vector3.up * 3.5f + doorway.forward * 5f);
                yield return Wait(2f);
                _store.Flush();
                SkSays("marker 8: the door deleted, the wall is as before", SkWall(RunaItem("sk-low-s2")) == whole ? null : $"{SkWall(RunaItem("sk-low-s2"))} for {whole}");
                SkSays("marker 8: and nothing else is gone or changed", StackRules.Same(was, SkLines(), "sk-low-s2"));
            }

            yield return RundFly(p, "marker 8, moving the house", flying);
            if (!flying.Ok) yield break;
            var anchor = RundLive("sk-floorws");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            Check("marker 8: the house is taken", move != null, why ?? "");
            if (move == null) yield break;
            _store.Flush();
            // The markers whose middle is inside the walls go along; the ring at the west wall may count as either.
            SkSays("marker 8: the markers inside are the house's", new[] { "mk-around", "mk-inside", "mk-begin" }.All(info.Markers.Contains) && !info.Markers.Contains("mk-out")
                ? null : string.Join(", ", info.Markers.ToArray()));
            var stood = RunaRecords().Where(r => r.Id.StartsWith("sk-", StringComparison.Ordinal) || info.Markers.Contains(r.Id))
                .ToDictionary(r => r.Id, r => (float[])r.Pos.Clone());
            was = SkLines();
            var start = move.From;
            var to = start + new Vector3(0f, 0f, -10f);
            move.MoveTo(to, 90f);
            yield return Wait(1f);
            string refused = move.PutDown(x => true);
            yield return Wait(4f);
            if (refused != null) move.Cancel();
            _store.Flush();
            var wrong = stood.Where(w => !(RunaItem(w.Key) is MapItem r) || StackRules.Off(w.Value, r.Pos, new[] { start.x, start.y, start.z }, new[] { to.x, to.y, to.z }, 90) > 0.05)
                .Select(w => w.Key).ToArray();
            SkSays("marker 8: the house moves whole", refused ?? (wrong.Length == 0 ? null : "left behind: " + string.Join(", ", wrong)), $"{stood.Count} parts");
            foreach (var gone in info.Markers) marks.Remove(gone);
            Unchanged("marker 8, the house moved");
            if (refused != null) yield break;
            yield return RunaStep(p, true, step);
            yield return Wait(4f);
            SkSays("marker 8: one undo puts the house back", step.Ok ? StackRules.Same(was, SkLines()) : step.Detail);
        }

        // ------------------------------------------------------------------ 9: inside a building

        // A floor in a scene named like an interior's, which is what a new piece is over there.
        private IEnumerator MkIndoors(ModPlayer p)
        {
            yield return MkHandEmpty(p);
            UseFile(RundEmpty());
            yield return Wait(2f);
            var spot = OnGround(_field + new Vector3(8f, 0f, 6f));
            // The ground's layer, so the mod's rays see the floor as they do the ground.
            bool under = Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out var ground, 5f, _mask, QueryTriggerInteraction.Ignore);
            var scene = SceneManager.CreateScene("WobblyIsland_Special_MarkerTest");
            var floor = new GameObject("ST interior floor");
            if (under) floor.layer = ground.collider.gameObject.layer;
            floor.AddComponent<BoxCollider>().size = new Vector3(3f, 0.2f, 3f);
            floor.transform.position = spot + Vector3.up * 0.15f;
            SceneManager.MoveGameObjectToScene(floor, scene);
            try
            {
                var ready = new Outcome();
                var made = new List<string>();
                yield return RundHold(p, Shapes.MarkerStart, ready);
                if (ready.Ok) yield return MkPut(p, Shapes.MarkerStart, spot + new Vector3(0f, 4f, -4f), spot + Vector3.up * 0.25f, "marker 9, a start place indoors", made);
                if (made.Count == 1 && made[0] != null)
                    SkSays("marker 9: it stands on that floor", StackRules.At(RunaItem(made[0]).Pos[1] - spot.y, 0.25, 0.1),
                        $"below '{ModWorld.SceneBelow(RundPoint(RunaItem(made[0]).Pos) + Vector3.up)}'");
                yield return MkHandEmpty(p);
                yield return RundHold(p, "wall", ready);
                if (!ready.Ok) yield break;
                yield return RundCamera(p, spot + new Vector3(0f, 4f, -4f), spot + Vector3.up * 0.25f, "marker 9, a wall indoors");
                yield return Wait(1f);
                var before = RunaIds();
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(1f);
                // No banner: the line above the hints says why already.
                string said = BuildMode.SessionOf(p)?.Slots?.Why ?? "";
                SkSays("marker 9: a wall is still refused there", RunaIds().Count() == before.Count() && said == BuildMode.InteriorLine ? null : $"'{said}', {RunaIds().Count() - before.Count()} new");
                yield return MkHandEmpty(p);
            }
            finally
            {
                Object.Destroy(floor);
                SceneManager.UnloadSceneAsync(scene);
            }
        }

        // ------------------------------------------------------------------ 10: on water

        private IEnumerator MkWater(ModPlayer p)
        {
            yield return MkHandEmpty(p);
            UseFile(RundEmpty());
            yield return Wait(2f);
            yield return DoorOnFoot();
            var shore = Shores[0];
            var way = Forward(shore.z);
            var stand = new Vector3(shore.x, 0f, shore.y) + way * 3f;
            var reached = new Outcome();
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), reached);
            if (!reached.Ok) { Check("marker 10: the shore is reached", false, reached.Detail); yield break; }
            var wet = new List<Vector3>();
            for (float d = 15f; d <= 60f && wet.Count == 0; d += 5f)
            {
                var at = new Vector3(shore.x, SeaRules.Sea, shore.y) - way * d;
                if (MapOverlay.Sea.Over(at.x, at.z) && MapOverlay.Sea.Floor(at.x, at.z, out float bed) && bed < SeaRules.Sea - 3f) wet.Add(at);
            }
            if (wet.Count == 0) { Check("marker 10: deep water is found within reach", false); yield break; }
            yield return RunaWait(() => ModWorld.AreaAt(wet[0]) != null, 20f, "the square out at sea");
            BuildMode.Start(p);
            yield return Wait(3f);
            KitProbe.Window(p)?.Close();
            var along = Vector3.Cross(Vector3.up, way).normalized;
            var ids = new List<string>();
            var keys = new[] { Shapes.MarkerRing, Shapes.MarkerStart, Shapes.MarkerBox };
            for (int i = 0; i < keys.Length; i++)
            {
                var ready = new Outcome();
                yield return RundHold(p, keys[i], ready);
                if (!ready.Ok) yield break;
                var spot = wet[0] + along * ((i - 1) * 9f);
                yield return MkPut(p, keys[i], spot + way * 10f + Vector3.up * 7f, spot, $"marker 10, {keys[i]} on water", ids);
                if (keys[i] == Shapes.MarkerStart)
                    SkSays("marker 10: a start place on water has no warning", (NotifyText(LocalPc(), "Upper center") ?? "").Contains("drops") ? NotifyText(LocalPc(), "Upper center") : null);
                yield return MkHandEmpty(p);
            }
            if (ids.Count != 3 || ids.Any(i => i == null)) yield break;
            float quarter = Shapes.Find(Shapes.MarkerRing).Sizes[0][1] / 4f;
            SkSays("marker 10: the ring has a quarter under water", StackRules.At(RunaItem(ids[0]).Pos[1], SeaRules.Sea - quarter, 0.15));
            SkSays("marker 10: the start place lies on the water", StackRules.At(RunaItem(ids[1]).Pos[1], SeaRules.Sea, 0.15));
            SkSays("marker 10: the box stands on the water", StackRules.At(RunaItem(ids[2]).Pos[1], SeaRules.Sea, 0.15));
            yield return RundCamera(p, wet[0] + way * 18f + Vector3.up * 9f, wet[0] + Vector3.up, "marker 10, the picture");
            yield return Wait(1.5f);
            yield return Shot("rund-marker-8");
        }
    }
}
