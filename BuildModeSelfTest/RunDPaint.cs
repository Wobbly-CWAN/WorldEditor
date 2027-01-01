// s:paint, version 0.3.0: Paint Mode. The parts are each in a file of their own (RunDPaint*.cs). Buttons are fed with the
// toolkit's test calls, so all that decides whether a press counts runs as for a player. What goes past a player's own
// input is named with a "[paint] bypass" line.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string PtRed = "#e85656", PtBlue = "#569ae8", PtGreen = "#82d65a";

        // The top of the ground floor of the house the parts plant.
        private Vector3 _ptAt;
        private static int _ptSaves;

        private IEnumerator RundPaintSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("paint", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var sky = SaveSky();
            bool noAgain = BuildMode.NoAgain, noMenu = BuildMode.NoMenuAtStart;
            BuildMode.NoAgain = true;
            BuildMode.NoMenuAtStart = true;
            Info("[paint] bypass: the camera is put in place by writing its position; turns are fed movement");
            Info("[paint] bypass: houses are planted as records in the file, not built by hand");
            var harmony = new Harmony("cwan.buildmodeselftest.paint");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Overlay), "Store"), prefix: new HarmonyMethod(typeof(SelfTest), nameof(PtCountSave)));
                yield return SetHour(LampDay);
                SetWeather(FindWeathers("paint").Clear);
                // The short words combine: each one given runs, the outside check before the cost part. s:paint has both.
                bool outside = RunDWords.OnlyPaintOutside(Words), cost = RunDWords.OnlyPaintCost(Words);
                if (outside || cost)
                {
                    if (outside)
                    {
                        yield return Guard("paint 1: room and building", PtScopes(p), 180f);
                        yield return Guard("paint 1: the outside by the room step", PtOutsideByRoom(p), 180f);
                    }
                    if (cost) yield return PaintCost(p);
                    _rundDone = true;
                    yield break;
                }
                yield return PaintBasics(p);
                yield return PaintStays(p);
                p = Player(0);   // part 2 leaves the world and loads it
                yield return PaintBarPart(p);
                yield return PaintExits(p);
                p = Player(0);   // part 4 leaves the world and loads it
                yield return PaintCost(p);
                yield return PaintFeedback(p);
                yield return PaintPictures(p);
            }
            finally
            {
                harmony.UnpatchSelf();
                BuildMode.NoAgain = noAgain;
                BuildMode.NoMenuAtStart = noMenu;
                KitProbe.Window(p)?.Close();
                RestoreSky(sky);
            }
            _rundDone = true;
        }

        private static void PtCountSave() => _ptSaves++;

        // ------------------------------------------------------------------ helpers

        private static BuildMode.Session PtSession(ModPlayer p) => BuildMode.SessionOf(p);
        private static bool PtPainting(ModPlayer p) => PtSession(p)?.Painting == true;

        private MapItem PtRec(string id)
        {
            _store.Flush();
            return RunaItem(id);
        }

        private string PtFront(string id) => PtRec(id)?.Paint.Colour;

        private string PtBack(string id) => PtRec(id) is MapItem r ? (r.Back ?? r.Paint).Colour : null;

        private string PtSides(params string[] ids) => string.Join("; ", ids.Select(i => $"{i} {PtFront(i) ?? "-"}/{PtBack(i) ?? "-"}").ToArray());

        /// <summary>Into Paint Mode by the mod menu's entry. The menu is opened by a call, not by Tab.</summary>
        private IEnumerator PtEnter(ModPlayer p, Outcome result)
        {
            if (!PtPainting(p))
            {
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(0.8f);
                ModMenu.Open(p);
                yield return Wait(0.8f);
                if (!KitProbe.OpenEntry(p, "Paint mode")) Info("[paint] no 'Paint mode' entry to open");
                yield return Wait(1.5f);
                for (float until = Time.unscaledTime + 8f; !PtPainting(p) && Time.unscaledTime < until;) yield return null;
            }
            result.Ok = PtPainting(p);
            if (!result.Ok) Check("paint: Paint Mode starts", false, RundWhy(p));
        }

        /// <summary>Back in plain Build Mode with empty hands, for reads and for building.</summary>
        private IEnumerator PtBuildMode(ModPlayer p)
        {
            if (PtPainting(p))
            {
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(0.8f);
            }
            if (!Flying(p))
            {
                BuildMode.Start(p);
                yield return Wait(0.8f);
            }
            KitProbe.Window(p)?.Close();
            yield return Frames(3);
        }

        /// <summary>The bar's cell: 0 the dropper, 1 and up the colours. Turned to as a player turns.</summary>
        private IEnumerator PtCell(ModPlayer p, int at)
        {
            for (int i = 0; i < 14 && PaintMode.BrushOf(p).At != at; i++)
                yield return Tap(p, PaintMode.BrushOf(p).At < at ? ModFlyButton.TurnRight : ModFlyButton.TurnLeft);
            if (PaintMode.BrushOf(p).At != at) Check("paint: the bar turns to the cell asked for", false, $"{PaintMode.BrushOf(p).At} for {at}");
        }

        /// <summary>The bar's cell with this colour.</summary>
        private IEnumerator PtColour(ModPlayer p, string colour)
        {
            int cell = PaintMode.BrushOf(p).Bar.IndexOf(MapOverlay.Paint.Plain(colour));
            if (cell < 0) { Check($"paint: {colour} is in the bar", false, PaintMode.BrushOf(p).Bar.Text); yield break; }
            yield return PtCell(p, 1 + cell);
        }

        /// <summary>"How much", by Ctrl and the wheel: 0 this one, 1 more, 2 the most.</summary>
        private IEnumerator PtStep(ModPlayer p, int step)
        {
            for (int i = 0; i < 4; i++)
            {
                int now = Math.Min(PaintMode.BrushOf(p).Step, 2);
                if (now == step) break;
                KitProbe.FlyWheel(p, now < step ? 1f : -1f, false, true);
                yield return Frames(6);
            }
            int got = Math.Min(PaintMode.BrushOf(p).Step, 2);
            if (got != step) Check("paint: the step asked for is set", false, $"{got} for {step}, aimed '{PtSession(p)?.Paint.Name ?? "-"}'");
            yield return Wait(0.6f);   // the set is worked out once the aim has rested
        }

        private IEnumerator PtClick(ModPlayer p)
        {
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(0.6f);
        }

        private static void PtPlace(ModPlayer p, Vector3 from)
        {
            var camera = BuildMode.CameraOf(p);
            var motion = typeof(ModFlyCamera).GetField("Motion", Inner).GetValue(camera);
            motion.GetType().GetField("Position", Inner).SetValue(motion, from);
            motion.GetType().GetField("Velocity", Inner).SetValue(motion, Vector3.zero);
        }

        private IEnumerator PtLook(ModPlayer p, Vector3 from, Vector3 aim, string what) =>
            RundCamera(p, _ptAt + from, _ptAt + aim, "paint, " + what);

        /// <summary>A 4 m wall seen square on from one side; <paramref name="side"/> +1 its front.</summary>
        private IEnumerator PtWall(ModPlayer p, string id, int side, float far = 3f)
        {
            var o = RundLive(id);
            if (o == null) { Check($"paint: {id} stands", false); yield break; }
            var t = o.GameObject.transform;
            var middle = Box(o.GameObject).center;
            yield return RundCamera(p, middle + t.rotation * Vector3.forward * (side * far), middle, "paint, " + id);
        }

        /// <summary>Holds Use and jumps the view from aim to aim without ever letting go.</summary>
        private IEnumerator PtSweep(ModPlayer p, Vector3 from, params Vector3[] aims)
        {
            yield return RundCamera(p, _ptAt + from, _ptAt + aims[0], "paint, the sweep");
            yield return Frames(3);
            foreach (var aim in aims)
                for (int f = 0; f < 45; f++)
                {
                    var camera = BuildMode.CameraOf(p);
                    if (camera == null) yield break;
                    KitProbe.FlyPress(p, ModFlyButton.Use);
                    if (f == 0)
                    {
                        var d = camera.Aim.direction;
                        var want = _ptAt + aim - camera.Aim.origin;
                        KitProbe.FlyMove(p, Vector3.zero, new Vector2(Mathf.DeltaAngle(Yaw(d), Yaw(want)) / 5f, -(Pitch(want) - Pitch(d)) / 5f));
                    }
                    yield return null;
                }
            yield return Wait(0.8f);
        }

        private IEnumerator PtRead(ModPlayer p, List<Color32?> got)
        {
            Color32? seen = null;
            bool answered = false;
            yield return Wait(0.3f);
            ScreenColour.Read(p, c => { seen = c; answered = true; });
            yield return RunaWait(() => answered, 5f, "a read of the screen");
            got.Add(seen);
        }

        /// <summary>The screen left of the view's middle: the middle has the aim's dot and the brush.</summary>
        private IEnumerator PtReadBeside(ModPlayer p, List<Color32?> got)
        {
            var seen = new List<Color32?>();
            yield return Wait(0.3f);
            StartCoroutine(PtPixel(p, seen));
            yield return RunaWait(() => seen.Count > 0, 5f, "a read of the screen");
            got.Add(seen.Count > 0 ? seen[0] : null);
        }

        private static IEnumerator PtPixel(ModPlayer p, List<Color32?> seen)
        {
            yield return new WaitForEndOfFrame();
            var camera = ModCameras.All.FirstOrDefault(c => c.LocalPlayerId == p.LocalPlayerId)?.Camera;
            if (camera == null) { seen.Add(null); yield break; }
            var view = camera.pixelRect;
            var picture = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = null;
            try { picture.ReadPixels(new Rect(Mathf.Floor(view.center.x - view.width * 0.08f), Mathf.Floor(view.center.y), 1, 1), 0, 0); }
            finally { RenderTexture.active = active; }
            seen.Add(picture.GetPixels32()[0]);
            UnityEngine.Object.Destroy(picture);
        }

        private static bool PtReddish(Color32? c) => c is Color32 v && v.r > v.g + 35 && v.r > v.b + 35;
        private static bool PtBlueish(Color32? c) => c is Color32 v && v.b > v.r + 35;
        private static string PtRgb(Color32? c) => c is Color32 v ? $"{v.r},{v.g},{v.b}" : "nothing read";

        // ------------------------------------------------------------------ the house

        // Four cells by two, 16 by 8 m: a partition in the middle makes two rooms. A wall's front is outward, the
        // partition's front faces the east room. Roofs: four joined over the west half, one apart at the east end.
        private static readonly (string Id, float X, float Z, float Yaw)[] PtWalls =
        {
            ("pt-n1", -6f, 4f, 0f), ("pt-n2", -2f, 4f, 0f), ("pt-n3", 2f, 4f, 0f), ("pt-n4", 6f, 4f, 0f),
            ("pt-s1", -6f, -4f, 180f), ("pt-s2", -2f, -4f, 180f), ("pt-s3", 2f, -4f, 180f), ("pt-s4", 6f, -4f, 180f),
            ("pt-w1", -8f, -2f, 270f), ("pt-w2", -8f, 2f, 270f), ("pt-e1", 8f, -2f, 90f), ("pt-e2", 8f, 2f, 90f),
            ("pt-m1", 0f, -2f, 90f), ("pt-m2", 0f, 2f, 90f),
        };

        private static readonly string[] PtWestRoom = { "pt-n1", "pt-n2", "pt-s1", "pt-s2", "pt-w1", "pt-w2" };
        private static readonly string[] PtOutside = PtWalls.Where(w => !w.Id.StartsWith("pt-m", StringComparison.Ordinal)).Select(w => w.Id).ToArray();
        private static readonly string[] PtJoined = { "pt-r1", "pt-r2", "pt-r3", "pt-r4" };

        // A terrace cell east of the house and a walled cell after it: a second wall run of the same building.
        private static readonly (string Id, float X, float Z, float Yaw)[] PtShed =
        {
            ("pt-x1", 14f, -4f, 180f), ("pt-x2", 14f, 0f, 0f), ("pt-x3", 16f, -2f, 90f), ("pt-x4", 12f, -2f, 270f),
        };

        private IEnumerator PtHouse(string tag, Outcome result, bool roofs = true, bool shed = false)
        {
            result.Ok = UseFile(RundEmpty());
            yield return Wait(1f);
            _ptAt = RundBare(_field + new Vector3(0f, 0f, 16f)) + Vector3.up * 0.3f;
            var records = new StringBuilder();
            foreach (var x in new[] { -6f, -2f, 2f, 6f })
                foreach (var z in new[] { -2f, 2f })
                    RundFloorLine(records, $"pt-f{x}{z}", _ptAt + new Vector3(x, 0f, z));
            foreach (var w in PtWalls) RundLine(records, w.Id, "wall", _ptAt + new Vector3(w.X, 0f, w.Z), w.Yaw, 4f, 4f, 0.25f);
            if (shed)
            {
                RundFloorLine(records, "pt-g1", _ptAt + new Vector3(10f, 0f, -2f));
                RundFloorLine(records, "pt-g2", _ptAt + new Vector3(14f, 0f, -2f));
                foreach (var w in PtShed) RundLine(records, w.Id, "wall", _ptAt + new Vector3(w.X, 0f, w.Z), w.Yaw, 4f, 4f, 0.25f);
            }
            if (roofs)
            {
                int n = 0;
                foreach (var (x, z) in new[] { (-6f, -2f), (-6f, 2f), (-2f, -2f), (-2f, 2f) })
                    RundLine(records, PtJoined[n++], "roof.tile", _ptAt + new Vector3(x, 4f, z), 0f, 4f, 1.75f, 4f);
                RundLine(records, "pt-r5", "roof.tile", _ptAt + new Vector3(6f, 4f, 2f), 0f, 4f, 1.75f, 4f);
            }
            yield return RundPlant(tag, records, result);
        }

        /// <summary>A thing from the Build menu, put at this place in the house; its record's id, or null.</summary>
        private IEnumerator PtThing(ModPlayer p, CatalogueItem item, Vector3 at, List<string> id)
        {
            yield return PtBuildMode(p);
            yield return PtLook(p, at + new Vector3(0f, 3f, -3f), at, "where the " + item.Name + " goes");
            var before = RunaIds();
            yield return RunaPick(p, item);
            var s = PtSession(p);
            if (s?.Held != null)
            {
                BuildMode.Put(s, s.Held, _ptAt + at, Quaternion.identity);
                yield return Wait(3f);
            }
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            if (added.Count == 1) id.Add(added[0]);
            else Check($"paint: {item.Name} is put down", false, $"{added.Count} new records");
        }

        // ------------------------------------------------------------------ part 1: the brush

        private IEnumerator PaintBasics(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 1", ready);
            if (!ready.Ok) yield break;
            var sofas = RunaItems().FirstOrDefault(i => i.Key == RundBenchSofa);
            var keeps = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 2f && Colours.Parts(i.Key) == 0 && ModWorldObjects.IsKnown(i.Key));
            var couch = new List<string>();
            var plain = new List<string>();
            Info("[paint] bypass: the couch and the thing that keeps its colour are put down by BuildMode.Put");
            if (sofas != null) yield return PtThing(p, sofas, new Vector3(-6f, 0f, -2f), couch);
            if (keeps != null) yield return PtThing(p, keeps, new Vector3(-2f, 0f, 2f), plain);
            Check("paint 1: the menu has a couch with two colours and a thing that keeps its colour", couch.Count == 1 && plain.Count == 1,
                $"couch {sofas?.Name ?? "-"}, keeps {keeps?.Name ?? "-"}");

            yield return Guard("paint 1: in and out", PtInOut(p), 90f);
            yield return Guard("paint 1: this tile", PtTile(p), 180f);
            if (couch.Count == 1)
            {
                yield return Guard("paint 1: sweeps", PtSweeps(p, couch[0]), 180f);
                yield return Guard("paint 1: dropper and take off", PtDropper(p, couch[0]), 150f);
            }
            if (plain.Count == 1) yield return Guard("paint 1: a thing that keeps its colour", PtKeeps(p, plain[0]), 60f);
            yield return Guard("paint 1: room and building", PtScopes(p), 180f);
            yield return Guard("paint 1: the outside by the room step", PtOutsideByRoom(p), 180f);
            yield return Guard("paint 1: floors and roofs", PtFloorsRoofs(p), 180f);
            yield return Guard("paint 1: the game's own couch", PtGameCouch(p), 150f);
        }

        private IEnumerator PtInOut(ModPlayer p)
        {
            var ready = new Outcome();
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
            ModMenu.Open(p);
            yield return Wait(0.8f);
            bool pressed = KitProbe.OpenEntry(p, "Paint mode");
            // The menu closes first, which takes a second or more on a slow PC.
            float asked = Time.realtimeSinceStartup;
            int askedFrame = Time.frameCount;
            var started = new Outcome();
            yield return Until(() => PtPainting(p), 5f, started);
            Info($"[paint] the mod menu's entry: {Time.realtimeSinceStartup - asked:F2} s, {Time.frameCount - askedFrame} frames");
            var lit = PtSession(p)?.Paint.Lit;
            Check("paint 1: the mod menu's entry starts Paint Mode, the menu closed", pressed && PtPainting(p) && !ModMenu.IsOpen(p),
                $"pressed {pressed}, {RundWhy(p)}");
            Check("paint 1: entering beside the house lights 1 to 40 things", lit != null && lit.Count >= 1 && lit.Count <= 40, $"{lit?.Count ?? -1} lit");
            yield return Wait(1f);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("paint 1: Back leaves, camera and all", !Flying(p) && !PtPainting(p) && RundOutlined(p) == 0, RundWhy(p));

            // By the Build menu's chip.
            yield return PtBuildMode(p);
            yield return PtLook(p, new Vector3(-4f, 8f, -12f), new Vector3(-4f, 2f, -4f), "the chip");
            var from = CameraAt(p);
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            bool chip = PressChip("paint");
            yield return Wait(1.5f);
            Check("paint 1: the Build menu's Paint chip starts Paint Mode", chip && PtPainting(p) && PtSession(p).PaintFromBuild, $"pressed {chip}, {RundWhy(p)}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("paint 1: Back returns to building with the camera where it was", Flying(p) && !PtPainting(p) && Vector3.Distance(CameraAt(p), from) <= 0.01f,
                $"flying {Flying(p)}, painting {PtPainting(p)}, {(Flying(p) ? Vector3.Distance(CameraAt(p), from) : -1f):F3} m off");

            var chair = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 2f && ModWorldObjects.IsKnown(i.Key));
            if (chair == null) yield break;
            yield return RunaPick(p, chair);
            AgainForgetSaid();
            yield return Tap(p, MenuKeys.Open);
            yield return Wait(0.8f);
            chip = PressChip("paint");
            yield return Wait(1f);
            Check("paint 1: the chip with a thing in the hand says to put it down, still building",
                chip && !PtPainting(p) && AgainSaid(p, PaintMode.PutDownFirst) && BuildMode.HeldBy(p) != null,
                $"pressed {chip}, painting {PtPainting(p)}, said {AgainSaid(p, PaintMode.PutDownFirst)}, held {Named(BuildMode.HeldBy(p))}");
            KitProbe.Window(p)?.Close();
            yield return Frames(3);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // One side of a wall, then the other: the records and the screen.
        private IEnumerator PtTile(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtWall(p, "pt-s1", 1);
            yield return PtStep(p, 0);
            yield return PtColour(p, PtRed);
            yield return PtClick(p);
            Check("paint 1: this tile from outside paints the outer side only", PtFront("pt-s1") == PtRed && PtBack("pt-s1") == "yellow"
                && PtFront("pt-s2") == "yellow", PtSides("pt-s1", "pt-s2"));
            yield return PtWall(p, "pt-s1", -1);
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            Check("paint 1: this tile from inside paints the inner side only", PtFront("pt-s1") == PtRed && PtBack("pt-s1") == PtBlue, PtSides("pt-s1"));

            // Read in Build Mode, where nothing previews.
            yield return PtBuildMode(p);
            var seen = new List<Color32?>();
            foreach (int side in new[] { 1, -1 })
            {
                yield return PtWall(p, "pt-s1", side);
                yield return PtReadBeside(p, seen);
            }
            Check("paint 1: the wall is drawn red outside and blue inside", PtReddish(seen[0]) && PtBlueish(seen[1]),
                $"outside {PtRgb(seen[0])}, inside {PtRgb(seen[1])}");

            // Red behind, blue in front, on the north wall.
            yield return PtEnter(p, ready);
            yield return PtWall(p, "pt-n1", -1);
            yield return PtColour(p, PtRed);
            yield return PtClick(p);
            yield return PtWall(p, "pt-n1", 1);
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            yield return PtBuildMode(p);
            seen.Clear();
            foreach (int side in new[] { 1, -1 })
            {
                yield return PtWall(p, "pt-n1", side);
                yield return PtReadBeside(p, seen);
            }
            Check("paint 1: the other way round, blue outside and red inside, in record and picture",
                PtFront("pt-n1") == PtBlue && PtBack("pt-n1") == PtRed && PtBlueish(seen[0]) && PtReddish(seen[1]),
                $"{PtSides("pt-n1")}; outside {PtRgb(seen[0])}, inside {PtRgb(seen[1])}");
        }

        private IEnumerator PtScopes(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 1, room", ready);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            var floors = RunaRecords().Where(r => r.Key == "floor").Select(r => r.Id).ToArray();

            yield return PtLook(p, new Vector3(-4f, 2f, 0f), new Vector3(-8f, 2f, -2f), "the west room");
            yield return PtStep(p, 1);
            yield return PtColour(p, PtRed);
            yield return PtClick(p);
            var room = PtWestRoom.Concat(new[] { "pt-m1", "pt-m2" }).ToArray();
            Check("paint 1: one click paints every wall's inner side in the room, the partition's side of it too",
                room.All(i => PtBack(i) == PtRed), PtSides(room));
            Check("paint 1: and no outer side, no partition side of the other room, no floor",
                PtWestRoom.All(i => PtFront(i) == "yellow") && new[] { "pt-m1", "pt-m2" }.All(i => PtFront(i) == "yellow")
                && new[] { "pt-n3", "pt-e1" }.All(i => PtBack(i) == "yellow") && floors.All(i => PtFront(i) != PtRed),
                PtSides(room.Concat(new[] { "pt-n3", "pt-e1" }).ToArray()));

            yield return PtLook(p, new Vector3(-6f, 2f, -10f), new Vector3(-6f, 2f, -4f), "the building from outside");
            yield return PtStep(p, 2);
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            Check("paint 1: the building from outside: every outer side blue, the inner sides as they were",
                PtOutside.All(i => PtFront(i) == PtBlue) && PtWestRoom.All(i => PtBack(i) == PtRed) && PtBack("pt-e1") == "yellow", PtSides(PtOutside));

            yield return PtLook(p, new Vector3(4f, 2f, 0f), new Vector3(8f, 2f, -2f), "the building from inside");
            yield return PtColour(p, PtGreen);
            yield return PtClick(p);
            Check("paint 1: the building from inside: every inner side green, the outer sides still blue",
                PtOutside.All(i => PtBack(i) == PtGreen && PtFront(i) == PtBlue), PtSides(PtOutside));
            Info($"[paint] the partition after the building from inside: {PtSides("pt-m1", "pt-m2")}");
        }

        private IEnumerator PtOutsideByRoom(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 1, outside", ready, true, true);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;

            // The inside red first, so that "untouched" can be seen.
            yield return PtLook(p, new Vector3(-4f, 2f, 0f), new Vector3(-8f, 2f, -2f), "the west room");
            yield return PtStep(p, 1);
            yield return PtColour(p, PtRed);
            yield return PtClick(p);

            yield return PtLook(p, new Vector3(-6f, 2f, -10f), new Vector3(-6f, 2f, -4f), "the outside by the room step");
            yield return PtColour(p, PtBlue);
            yield return PtStep(p, 0);
            yield return PtStep(p, 1);
            var st = PtSession(p).Paint;
            Check("paint 1: from outside the room step is not greyed and says no line", !st.NoRoom && st.Line == null && st.Outside,
                $"no room {st.NoRoom}, line '{st.Line ?? "-"}', outside {st.Outside}");
            var targets = st.Set?.Targets;
            Check("paint 1: its set is the outer sides of the joined walls, not the shed's",
                targets != null && targets.Count == PtOutside.Length && targets.All(t => t.Side == 1)
                && new HashSet<string>(targets.Select(t => t.Id)).SetEquals(PtOutside),
                targets == null ? "no set" : string.Join(" ", targets.Select(t => t.Id + ":" + t.Side).ToArray()));
            Check("paint 1: the outside is outlined before the click", RundOutlined(p) >= PtOutside.Length, $"{RundOutlined(p)} outlined");
            yield return PpShot("paint-pic-outside-by-room-before", p);

            int steps = Overlay.UndoCount(p);
            yield return PtClick(p);
            Check("paint 1: the room step from outside paints every outer side", PtOutside.All(i => PtFront(i) == PtBlue), PtSides(PtOutside));
            var partition = new[] { "pt-m1", "pt-m2" };
            var others = new[] { "pt-n3", "pt-n4", "pt-s3", "pt-s4", "pt-e1", "pt-e2" };
            var floors = RunaRecords().Where(r => r.Key == "floor").Select(r => r.Id).ToArray();
            Check("paint 1: the second wall run of the building is untouched", PtShed.All(w => PtFront(w.Id) == "yellow" && PtBack(w.Id) == "yellow"),
                PtSides(PtShed.Select(w => w.Id).ToArray()));
            Check("paint 1: and no inner side, no partition side, no floor",
                PtWestRoom.All(i => PtBack(i) == PtRed) && partition.All(i => PtBack(i) == PtRed && PtFront(i) == "yellow")
                && others.All(i => PtBack(i) == "yellow") && floors.All(i => PtFront(i) != PtBlue),
                PtSides(PtWestRoom.Concat(partition).Concat(others).ToArray()));
            Check("paint 1: it is one undo step", Overlay.UndoCount(p) == steps + 1, $"{Overlay.UndoCount(p)} after {steps}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("paint 1: undo takes the outside off and leaves the room", PtOutside.All(i => PtFront(i) == "yellow") && PtWestRoom.All(i => PtBack(i) == PtRed),
                PtSides(PtOutside));
            yield return Tap(p, ModFlyButton.Redo);
            yield return Wait(2f);
            Check("paint 1: redo paints the outside again", PtOutside.All(i => PtFront(i) == PtBlue), PtSides(PtOutside));

            yield return PtLook(p, new Vector3(14f, 2f, -10f), new Vector3(14f, 2f, -4f), "the shed from outside");
            yield return PtStep(p, 0);
            yield return PtStep(p, 1);
            var shed = PtSession(p).Paint.Set?.Targets;
            Check("paint 1: the shed's walls are a set of their own",
                shed != null && shed.Count == PtShed.Length && shed.All(t => t.Side == 1) && new HashSet<string>(shed.Select(t => t.Id)).SetEquals(PtShed.Select(w => w.Id)),
                shed == null ? "no set" : string.Join(" ", shed.Select(t => t.Id + ":" + t.Side).ToArray()));

            yield return PtBuildMode(p);
            yield return PtLook(p, new Vector3(4f, 8f, -22f), new Vector3(4f, 2f, -2f), "the house painted by the room step, outside");
            yield return PpShot("paint-pic-outside-by-room-outside");
            yield return PtLook(p, new Vector3(-2f, 2.6f, 2.5f), new Vector3(-8f, 1.5f, -2f), "the house painted by the room step, inside");
            yield return PpShot("paint-pic-outside-by-room-inside");
        }

        private IEnumerator PtFloorsRoofs(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtHouse("paint 1, floors", ready, false);
            if (ready.Ok) yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            string[] Floors() => RunaRecords().Where(r => r.Key == "floor").Select(r => r.Id).ToArray();
            int Painted(string colour) => Floors().Count(i => PtFront(i) == colour);

            yield return PtLook(p, new Vector3(-4f, 3.5f, 0f), new Vector3(-6f, 0f, 2f), "a floor tile");
            yield return PtColour(p, PtRed);
            yield return PtStep(p, 0);
            yield return PtClick(p);
            Check("paint 1: this floor tile", Painted(PtRed) == 1, $"{Painted(PtRed)} red");
            yield return PtStep(p, 1);
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            Check("paint 1: the floors in the room", Painted(PtBlue) == 4, $"{Painted(PtBlue)} blue");
            yield return PtStep(p, 2);
            yield return PtColour(p, PtGreen);
            yield return PtClick(p);
            Check("paint 1: the floors in the building", Painted(PtGreen) == 8, $"{Painted(PtGreen)} green of {Floors().Length}");

            yield return PtHouse("paint 1, roofs", ready);
            if (!ready.Ok) yield break;
            yield return PtEnter(p, ready);
            var roofs = PtJoined.Concat(new[] { "pt-r5" }).ToArray();
            int Roofs(string colour) => roofs.Count(i => PtFront(i) == colour);
            var roof = RundLive("pt-r1");
            if (roof == null) yield break;
            var aim = Box(roof.GameObject).center - _ptAt;
            yield return PtLook(p, aim + new Vector3(-4f, 7f, -4f), aim, "a roof tile");
            yield return PtColour(p, PtRed);
            yield return PtStep(p, 0);
            yield return PtClick(p);
            Check("paint 1: this roof tile", Roofs(PtRed) == 1, PtSides(roofs));
            yield return PtStep(p, 1);
            yield return PtColour(p, PtBlue);
            yield return PtClick(p);
            Check("paint 1: the joined roof pieces: four, not the one apart", Roofs(PtBlue) == 4 && PtFront("pt-r5") == "yellow", PtSides(roofs));
            yield return PtStep(p, 2);
            yield return PtColour(p, PtGreen);
            yield return PtClick(p);
            Check("paint 1: all roofs of the building: five", Roofs(PtGreen) == 5, PtSides(roofs));
        }

        private IEnumerator PtSweeps(ModPlayer p, string couch)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            // The couch stands in the west room: the walls are planted again round it.
            yield return PtStep(p, 0);
            var walls = new[] { "pt-n1", "pt-w1" };
            var things = new[] { "pt-w1", "pt-n1", "pt-f-22", couch, "pt-m2" };
            var live = RundLive(couch);
            if (live == null) { Check("paint 1: the couch stands", false); yield break; }
            var from = new Vector3(-4f, 2.6f, 0.5f);
            var aims = new[]
            {
                new Vector3(-8f, 2f, -2f), new Vector3(-6f, 2f, 4f), new Vector3(-3.4f, 0f, 0.8f),
                Box(live.GameObject).center - _ptAt, new Vector3(0f, 2f, 2f),
            };
            // A clean start for what is read below.
            var before = things.Select(i => i == "pt-m2" || i.StartsWith("pt-w", StringComparison.Ordinal) || i.StartsWith("pt-n", StringComparison.Ordinal) ? PtBack(i) : PtFront(i)).ToArray();
            string Seen(string i) => i == "pt-m2" || i.StartsWith("pt-w", StringComparison.Ordinal) || i.StartsWith("pt-n", StringComparison.Ordinal) ? PtBack(i) : PtFront(i);
            const string purple = "#ac68e8";
            yield return PtColour(p, purple);
            int steps = Overlay.UndoCount(p);
            _ptSaves = 0;
            int first = Time.frameCount;
            yield return PtSweep(p, from, aims);
            int saves = _ptSaves;
            var now = things.Select(Seen).ToArray();
            Check("paint 1: one sweep paints two walls, a floor, a couch and a partition", now.All(c => c == purple),
                string.Join("; ", things.Select((t, i) => $"{t} {now[i] ?? "-"}").ToArray()));
            Check("paint 1: it is one undo step", Overlay.UndoCount(p) == steps + 1, $"{Overlay.UndoCount(p)} after {steps}");
            Check("paint 1: the file is written once per painting frame, at most once per thing", saves >= 1 && saves <= 5, $"{saves} saves in {Time.frameCount - first} frames");
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(1f);
            string said = NotifyText(LocalPc(), "Feed");
            var undone = things.Select(Seen).ToArray();
            Check("paint 1: one undo takes all five back", undone.SequenceEqual(before) && Overlay.UndoCount(p) == steps,
                string.Join("; ", things.Select((t, i) => $"{t} {undone[i] ?? "-"} (was {before[i] ?? "-"})").ToArray()));
            Info($"[paint] the feed after the undo: '{said}'");
            yield return Tap(p, ModFlyButton.Redo);
            yield return Wait(1f);
            Check("paint 1: redo paints them again", things.All(i => Seen(i) == purple) && Overlay.UndoCount(p) == steps + 1,
                string.Join("; ", things.Select(i => $"{i} {Seen(i) ?? "-"}").ToArray()));

            Info($"[paint] sweeps done; walls {PtSides(walls)}");
        }

        private IEnumerator PtDropper(ModPlayer p, string couch)
        {
            var ready = new Outcome();
            yield return PtBuildMode(p);
            var live = RundLive(couch);
            if (live == null) { Check("paint 1: the couch stands", false); yield break; }
            Info("[paint] bypass: the couch gets its two colours by Overlay.SetColour");
            Check("paint 1: the couch takes two colours", Overlay.SetColour(live, 1, PtBlue) & Overlay.SetColour(live, 2, PtGreen), PtRec(couch)?.Paint.Text ?? "-");
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            var brush = PaintMode.BrushOf(p);
            var at = Box(live.GameObject).center - _ptAt;
            yield return PtLook(p, at + new Vector3(0f, 2f, 2.5f), at, "the dropper on the couch");
            yield return PtCell(p, 0);
            yield return Wait(0.5f);
            yield return PtClick(p);
            var took = brush.Tool == PaintTool.Brush ? brush.Bar.Paints[brush.Cell] : null;
            Check("paint 1: the dropper takes a couch's two colours into one cell", took != null && took.Colour == PtBlue && took.Colour2 == PtGreen,
                $"{took?.Text ?? "-"}, the bar {brush.Bar.Text}");

            // The ground beside the house, by the screen.
            yield return PtLook(p, new Vector3(-4f, 6f, -14f), new Vector3(-4f, -2f, -8f), "the dropper on the ground");
            yield return PtCell(p, 0);
            yield return Wait(1f);
            var seen = new List<Color32?>();
            yield return PtRead(p, seen);
            yield return PtClick(p);
            yield return Wait(1f);
            took = brush.Tool == PaintTool.Brush ? brush.Bar.Paints[brush.Cell] : null;
            int rgb = took?.Colour == null ? -1 : Colours.Rgb(took.Colour);
            Check("paint 1: the dropper on the ground takes what the screen shows, within 12",
                rgb >= 0 && seen[0] is Color32 c && Math.Abs((rgb >> 16 & 255) - c.r) <= 12 && Math.Abs((rgb >> 8 & 255) - c.g) <= 12 && Math.Abs((rgb & 255) - c.b) <= 12,
                $"{took?.Text ?? "-"}, the screen {PtRgb(seen[0])}");

            // Take off: the couch.
            yield return PtCell(p, 1);
            yield return PtStep(p, 0);
            yield return PtLook(p, at + new Vector3(0f, 2f, 2.5f), at, "taking off");
            int steps = Overlay.UndoCount(p);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(1f);
            var rec = PtRec(couch);
            Check("paint 1: Delete takes the paint off, one step", (rec == null || rec.Paint.IsNone) && Overlay.UndoCount(p) == steps + 1,
                $"{rec?.Paint.Text ?? "no record"}, {Overlay.UndoCount(p)} steps after {steps}");
        }

        private IEnumerator PtKeeps(ModPlayer p, string id)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            var live = RundLive(id);
            if (live == null) yield break;
            var at = Box(live.GameObject).center - _ptAt;
            yield return PtCell(p, 1);
            yield return PtLook(p, at + new Vector3(0f, 2f, -2.5f), at, "a thing that keeps its colour");
            yield return Wait(0.5f);
            var st = PtSession(p).Paint;
            var bytes = RundBytes();
            yield return PtClick(p);
            string line = st.Line ?? st.Why;
            Check("paint 1: a thing that keeps its colour says so, is not outlined and a click changes nothing",
                st.Aimed == live && line != null && line.EndsWith("keeps its colour.", StringComparison.Ordinal) && RundOutlined(p) == 0 && RundBytes().SequenceEqual(bytes),
                $"aimed {Named(st.Aimed)}, line '{line ?? "-"}', {RundOutlined(p)} outlined, file {(RundBytes().SequenceEqual(bytes) ? "same" : "changed")}");
        }

        // A thing of the game's own has no record: painting makes one, undo takes it away again.
        private IEnumerator PtGameCouch(ModPlayer p)
        {
            BuildMode.CameraOf(p)?.Stop();
            UseFile(RundEmpty());
            var at = new Outcome();
            yield return GoHome(at);
            if (!at.Ok) { Check("paint 1: home is reached", false, at.Detail); yield break; }
            yield return RunaWait(() => Couch() != null && Couch().IsReady, 20f, "the game's couch");
            var couch = Couch();
            var stand = couch != null ? PointingStand(couch.GameObject) : null;
            if (stand == null) { Check("paint 1: the game's couch can be seen", false); yield break; }
            yield return StandUp(LocalPc(), stand.Value, Box(couch.GameObject).center);
            yield return PtEnter(p, at);
            if (!at.Ok) yield break;
            yield return PtCell(p, 1);
            yield return PtStep(p, 0);
            yield return RundCamera(p, stand.Value + Vector3.up * 1.6f, Box(couch.GameObject).center, "paint, the game's couch");
            int records = RunaIds().Count, steps = Overlay.UndoCount(p);
            string colour = PaintMode.BrushOf(p).Now().Colour;
            yield return PtClick(p);
            Check("paint 1: the game's own couch takes the brush's colour", Overlay.LookOf(couch).Colour == colour && RunaIds().Count == records + 1,
                $"{Overlay.LookOf(couch).Colour ?? "-"} for {colour}, {RunaIds().Count} records after {records}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(1f);
            Check("paint 1: undo leaves it with no record again", Overlay.LookOf(couch).Colour == null && RunaIds().Count == records && Overlay.UndoCount(p) == steps,
                $"{Overlay.LookOf(couch).Colour ?? "-"}, {RunaIds().Count} records");
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.8f);
            yield return RundOpenGround("paint, back on the open ground", at);
        }

        // ------------------------------------------------------------------ the world for a later launch

        // After the section's clearing up, and the last thing Run D does: nothing empties the file after it. A copy of the
        // map file goes beside the screenshots too.
        private IEnumerator RundPaintKeep()
        {
            var ready = new Outcome();
            yield return PtHouse("paint, the kept world", ready);
            if (!ready.Ok) yield break;
            Info("[paint] bypass: the kept world's walls are painted by Overlay.PaintAll");
            var targets = new List<Overlay.PaintTarget>();
            foreach (var w in PtWalls)
                foreach (int side in new[] { 1, -1 })
                    targets.Add(new Overlay.PaintTarget { Id = w.Id, Side = side });
            Overlay.PaintAll(targets, i => MapOverlay.Paint.Plain(targets[i].Side > 0 ? PtRed : PtBlue), Player(0));
            yield return Wait(1f);
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            _store.Flush();
            int twoSided = PtWalls.Count(w => PtFront(w.Id) == PtRed && PtBack(w.Id) == PtBlue);
            Directory.CreateDirectory(CatDir);
            string copy = Path.Combine(CatDir, "paint-kept-world.wobblymap");
            File.Copy(_file, copy, true);
            int parts = RunaRecords().Count;
            Check("paint: a world with two-sided walls is saved for a later launch", saved && twoSided == PtWalls.Length,
                $"saved {saved}, {twoSided} of {PtWalls.Length} walls red outside and blue inside");
            Info($"[paint] kept world: slot {SaveSlot.Value}, {parts} parts, {twoSided} two-sided walls, map file {_file}, copy {copy}");
        }
    }
}
