// Run D, the rest of the review's checks: a house with a spawn
// point on a slope moved, undone and redone (M1); a house on a deck over deep water made bigger and moved (M3); building
// onto a house in another player's hand (S2); one player's pause menu with four full hands (S3); and BuildingMove.Problem()
// per frame, how far its answer lags and its garbage, for 60, 250 and 500 parts .
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        // ------------------------------------------------------------------ M1

        private IEnumerator RundSpawnSlope()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 7, spawn point", at);
            if (!at.Ok) yield break;
            var p = Player(0);

            // A slope, looked for as section 4 does.
            Vector3 top = default, down = default;
            bool found = false;
            foreach (var centre in new[] { new Vector2(625f, -1171.9f), new Vector2(315f, 197f), new Vector2(500f, -800f), new Vector2(200f, -300f), new Vector2(-300f, 200f) })
            {
                if (found) break;
                BuildMode.CameraOf(p)?.Stop();
                var there = new Outcome();
                yield return Travel(centre.x, centre.y, () => Ground(centre.x, centre.y), there);
                if (!there.Ok) continue;
                int tried = 0;
                for (float x = -96f; x <= 96f && !found; x += 6f)
                    for (float z = -96f; z <= 96f && !found; z += 6f)
                    {
                        for (int i = 0; i < 4 && !found; i++)
                        {
                            var d = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }[i];
                            if (!RundSlope(centre + new Vector2(x, z), d, out top)) continue;
                            down = d;
                            found = true;
                        }
                        if (++tried % 40 == 0) yield return null;
                    }
            }
            Check("rund 7, spawn point: there is a slope to build on", found, found ? $"{top:F1} down {down}" : "none found");
            if (!found) yield break;
            var side = Vector3.Cross(Vector3.up, down);
            var lower = top + down * 4f;
            if (!RundUnder(top, down, 9, out float low, out _) || !RundUnder(lower, down, 9, out float lowest, out _))
            {
                Check("rund 7, spawn point: the ground under both tiles is found", false);
                yield break;
            }
            var middle = top + down * 2f;
            var stand = OnGround(middle - side * 14f);
            BuildMode.CameraOf(p)?.Stop();
            var reached = new Outcome();
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), reached);
            if (reached.Ok) yield return OverField(stand, reached);
            if (!reached.Ok) { Check("rund 7, spawn point: the builder is beside the slope", false, reached.Detail); yield break; }

            var lines = new StringBuilder();
            RundFloorLine(lines, "st-rundm1-f0", top, 0f, RundDepth(top.y, low));
            RundFloorLine(lines, "st-rundm1-f1", lower, 0f, RundDepth(lower.y, lowest));
            RundLine(lines, "st-rundm1-w", "wall", top - down * 2f, Mathf.Abs(down.x) > 0.5f ? 90f : 0f, 4f, 4f, 0.25f);
            lines.Append(',').Append(SpawnRecord("st-rundm1-pad", lower, 0f));
            yield return RundPlant("rund 7, spawn point", lines, at);
            if (!at.Ok) yield break;
            var ids = RunaRecords().Select(r => r.Id).ToList();
            var info = Overlay.BuildingOf(RundLive("st-rundm1-w"));
            Check("rund 7, spawn point: a building of 4 parts, the spawn point one of them", info != null && info.Parts.Count == 4 && info.Things.Count == 0,
                $"{info?.Parts.Count} parts, {info?.Things.Count} things");
            var was = RundPoses(ids);
            var before = RunaSnapshot();
            int steps = Overlay.UndoCount(p);
            float high = top.y + 16f;

            var held = new Outcome();
            yield return RundTakeBuilding(p, "st-rundm1-w", middle, high, 4, "rund 7, spawn point", held);
            Check("rund 7, spawn point: the building is in the hand", held.Ok, held.Detail);
            if (!held.Ok) yield break;
            yield return RundAimBuilding(p, middle + side * 8f);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            bool put = BuildMode.SessionOf(p)?.Building.Move == null;
            Check("rund 7, spawn point: it moves on the slope", put && Overlay.UndoCount(p) == steps + 1,
                $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
            if (!put) { yield return Tap(p, ModFlyButton.Back); yield break; }
            var after = RunaSnapshot();
            var stood = RundPoses(new[] { "st-rundm1-w" }).First();
            var anchor = was.First(x => x.Id == "st-rundm1-w");
            var expected = RundCarried(was, anchor.Pos, stood.Pos, 0f);
            RundCompare("rund 7, spawn point: the floors and the spawn point went along", expected);
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(before, RunaSnapshot()), 20f, "the undo");
            yield return Wait(3f);
            bool undone = RundRecordedAs(before, out var said);
            Check("rund 7, spawn point: undo works there", undone, $"{said}; {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
            RundCompare("rund 7, spawn point: after the undo all stands where it was", was);
            yield return Tap(p, ModFlyButton.Redo);
            yield return RunaWait(() => RunaSame(after, RunaSnapshot()), 20f, "the redo");
            yield return Wait(3f);
            bool redone = RundRecordedAs(after, out said);
            Check("rund 7, spawn point: and redo", redone, said);
            _rundDone = undone && redone;
        }

        // ------------------------------------------------------------------ M3

        private IEnumerator RundDeckHouse()
        {
            yield return RundDeckScene();
            // Onto land before the section's end takes the platform away from under the character.
            yield return RunaField(new Outcome());
        }

        private IEnumerator RundDeckScene()
        {
            var p = Player(0);
            _seaClean = RundEmpty();
            try
            {
                var records = PlatformRecords().Concat(HouseOnDeck()).ToList();
                var arrived = new Outcome();
                yield return SeaArrive(records, Deck(-6f, -6f), arrived);
                if (!arrived.Ok) { Check("rund 7, deck: the platform with a house is there", false, arrived.Detail); yield break; }
                var begun = new Outcome();
                yield return Begin(p, begun);
                if (!begun.Ok) yield break;

                var floors = RunaRecords().Where(r => r.Key == "floor" && r.Pos != null).OrderByDescending(r => r.Pos[0]).ThenBy(r => r.Pos[2]).ToList();
                var walls = RunaRecords().Where(r => r.Key.StartsWith("wall", StringComparison.Ordinal)).ToList();
                Check("rund 7, deck: the house has floors and walls", floors.Count > 0 && walls.Count > 0, $"{floors.Count} floors, {walls.Count} walls");
                if (floors.Count == 0 || walls.Count == 0) yield break;
                var floor = RundPoint(floors[0].Pos);
                // The next cell over the edge, whatever the floor's own size.
                var size = floors[0].Size;
                var beside = floor + new Vector3((size?[0] ?? 4f) / 2f + 2f, 0f, 2f - (size?[2] ?? 4f) / 2f);
                var middle = Deck(0f, 4f, floor.y);
                float high = floor.y + 16f;

                // ---- a tile beside it, on the deck ----
                var ready = new Outcome();
                yield return RundHold(p, "floor", ready);
                if (!ready.Ok) yield break;
                yield return RundView(p, beside, middle, high);
                yield return RundSnaps(p, new RundPart { Key = "floor", Pos = beside, Aim = beside }, ready);
                Check("rund 7, deck: a floor held beside the house's is green", ready.Ok && RundOutline(p) == "green",
                    $"{ready.Detail}, outline {RundOutline(p)}");
                var before = RunaIds();
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(2f);
                var added = RunaIds().Where(i => !before.Contains(i)).ToList();
                var record = added.Count == 1 ? RunaItem(added[0]) : null;
                bool bigger = record != null && record.Key == "floor" && Vector3.Distance(RundPoint(record.Pos), beside) <= 0.001f;
                Check("rund 7, deck: the house is made bigger", bigger, $"{added.Count} new, {RundSays(record)}");
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);

                // ---- moved 4 m along the deck ----
                var wallId = walls[0].Id;
                var info = Overlay.BuildingOf(RundLive(wallId));
                if (info == null) { Check("rund 7, deck: the house is a building", false); yield break; }
                var held = new Outcome();
                yield return RundTakeBuilding(p, wallId, middle, high, info.Parts.Count, "rund 7, deck", held);
                Check("rund 7, deck: the building is in the hand", held.Ok, held.Detail);
                if (!held.Ok) yield break;
                var was = RundPoses(new[] { wallId }).First();
                var point = middle + new Vector3(0f, 0f, 4f);
                var now = CameraAt(p);
                yield return FlyTo(p, new Vector3(now.x, high, now.z));
                yield return FlyTo(p, point + new Vector3(0f, 9f, -8f));
                yield return LookAt(p, point);
                yield return Wait(1f);
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(3f);
                bool down = BuildMode.SessionOf(p)?.Building.Move == null;
                var stands = down ? RundPoses(new[] { wallId }).First() : null;
                float far = stands == null ? 0f : Vector3.Distance(stands.Pos, was.Pos);
                bool moved = down && far > 1f && Mathf.Abs(stands.Pos.y - was.Pos.y) <= 0.001f;
                Check("rund 7, deck: the house is put down on the deck again", moved,
                    $"down {down}, {far:F2} m, '{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
                if (!down) yield return Tap(p, ModFlyButton.Back);
                _rundDone = bigger && moved;
            }
            finally
            {
                foreach (var perch in _perches)
                    if (perch != null) UnityEngine.Object.Destroy(perch);
                _perches.Clear();
                _seaClean = null;
            }
        }

        // ------------------------------------------------------------------ S2

        private IEnumerator RundOtherBuilds()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 10, another's house", at);
            if (!at.Ok) yield break;
            var h = RundRowFrame(8, 0);
            if (h == null) yield break;
            var first = h.At(0f, 0f);
            float high = first.y + 16f;
            var lines = new StringBuilder();
            RundFloorLine(lines, "st-runds2-f0", first);
            RundFloorLine(lines, "st-runds2-f1", h.At(4f, 0f));
            RundLine(lines, "st-runds2-w", "wall", h.At(0f, 2f), 0f, 4f, 4f, 0.25f);
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, OnGround(_field + new Vector3(14f, 0f, 3f)), players);
            if (players.Count < 2) { Check("rund 10, another's house: two players fly", false, ViewportRects()); yield break; }
            var ready = new Outcome();
            yield return RundPlant("rund 10, another's house", lines, ready);
            if (!ready.Ok) yield break;

            // Player 2's wall on the free edge of the first floor: green while nobody has the house.
            var edge = h.Edge("wall", 0f, -2f, false);
            yield return RundHold(players[1], "wall", ready);
            if (!ready.Ok) yield break;
            yield return RundView(players[1], edge.Aim, first, high);
            yield return RundSnaps(players[1], edge, ready);
            Check("rund 10, another's house: player 2's wall is green on the free edge", ready.Ok && RundOutline(players[1]) == "green",
                $"{ready.Detail}, outline {RundOutline(players[1])}");

            var held = new Outcome();
            yield return RundTakeBuilding(players[0], "st-runds2-w", h.At(2f, 0f), high, 3, "rund 10, another's house", held);
            Check("rund 10, another's house: player 1 has the building in the hand", held.Ok, held.Detail);
            if (!held.Ok) yield break;
            yield return RundAimBuilding(players[0], h.At(2f, 12f));
            yield return Wait(1f);
            var p = players[1];
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            string outline = RundOutline(p), title = RundTitle(p);
            bool red = BuildMode.HeldBy(p) != null && outline == "red";
            Check("rund 10, another's house: player 2's wall on the carried floor turns red", red, $"outline {outline}, line '{title}'");
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(1.5f);
            bool nothing = RunaIds().SetEquals(before) && Overlay.UndoCount(p) == steps;
            Check("rund 10, another's house: player 2's A puts nothing down", nothing, $"{before.Count} records before, {RunaIds().Count} after");
            yield return Tap(players[0], ModFlyButton.Back);
            yield return Wait(2f);
            yield return RundSnaps(p, edge, ready);
            Check("rund 10, another's house: green again once player 1 puts it back", ready.Ok && RundOutline(p) == "green",
                $"{ready.Detail}, outline {RundOutline(p)}");
            _rundDone = red && nothing;
        }

        // ------------------------------------------------------------------ S3

        private IEnumerator RundPauseFour()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 10, pause", at);
            if (!at.Ok) yield break;
            var players = new List<ModPlayer>();
            yield return RunbPlayers(4, OnGround(_field + new Vector3(8f, 0f, 3f)), players);
            if (players.Count < 4) { Check("rund 10, pause: four players fly", false, ViewportRects()); yield break; }
            var had = new ModWorldObject[4];
            var ready = new Outcome();
            for (int i = 0; i < 4; i++)
            {
                yield return RundHold(players[i], "floor", ready);
                had[i] = BuildMode.HeldBy(players[i]);
                if (!ready.Ok) yield break;
            }
            var menu = UnitySingleton<UIPauseMenuCanvas>.Instance;
            var toggle = AccessTools.Method(typeof(UIPauseMenuCanvas), "TogglePauseMenu", new[] { typeof(PlayerController) });
            if (menu == null || toggle == null) { Check("rund 10, pause: the game has a pause menu that can be closed", false); yield break; }
            var bytes = RundBytes();
            menu.ShowPauseMenu(LocalPc());
            yield return Wait(2f);
            // The kind of part, not the object: a held floor that changes size in a slot is a new one.
            var kinds = had.Select(h => h?.Origin.PrefabId).ToArray();
            Func<bool> others = () => Enumerable.Range(1, 3).All(i => kinds[i] != null && BuildMode.HeldBy(players[i])?.Origin.PrefabId == kinds[i]);
            bool mine = BuildMode.HeldBy(players[0]) == null, theirs = others();
            Check("rund 10, pause: player 1's own part goes back", mine, Named(BuildMode.HeldBy(players[0])));
            Check("rund 10, pause: the other three hands keep their parts", theirs,
                string.Join(", ", Enumerable.Range(1, 3).Select(i => Named(BuildMode.HeldBy(players[i]))).ToArray()));
            Check("rund 10, pause: the file has the same bytes", RundBytes().SequenceEqual(bytes));
            toggle.Invoke(menu, new object[] { LocalPc() });
            yield return Wait(2f);
            Check("rund 10, pause: after the menu closes the three still have theirs", others());
            yield return RundHold(players[0], "floor", ready);
            Check("rund 10, pause: and player 1 can build again", ready.Ok, Named(BuildMode.HeldBy(players[0])));
            _rundDone = mine && theirs && ready.Ok;
        }

        // ------------------------------------------------------------------ S6

        private static readonly Dictionary<object, Stopwatch> RundLooking = new Dictionary<object, Stopwatch>();
        private static readonly List<double> RundLookMs = new List<double>();

        private static void RundLookStep(object __instance)
        {
            if (!RundLooking.ContainsKey(__instance)) RundLooking[__instance] = Stopwatch.StartNew();
        }

        // A look ends at its last step, or at the step that gives a reason.
        private static void RundLookStepped(object __instance, bool __result)
        {
            if (__result && ((IEnumerator)__instance).Current == null) return;
            if (!RundLooking.TryGetValue(__instance, out var watch) || !watch.IsRunning) return;
            watch.Stop();
            RundLookMs.Add(watch.Elapsed.TotalMilliseconds);
        }

        /// <summary>The iterator behind Problem() (G2), found by its name; false when there's none to time.</summary>
        private static bool RundTimeLooks(Harmony harmony)
        {
            var type = new[] { typeof(Overlay), typeof(BuildingMove) }
                .SelectMany(t => t.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                .FirstOrDefault(t => t.Name.StartsWith("<Look>", StringComparison.Ordinal));
            var step = type?.GetMethod("MoveNext", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (step == null) return false;
            harmony.Patch(step, new HarmonyMethod(typeof(SelfTest), nameof(RundLookStep)), new HarmonyMethod(typeof(SelfTest), nameof(RundLookStepped)));
            return true;
        }

        /// <summary>The whole check in one call, as it was before G2: CheckMove, or all of Look.</summary>
        private static Func<string> RundWholeCheck(BuildingMove move)
        {
            var moving = AccessTools.Field(typeof(BuildingMove), "_moving")?.GetValue(move);
            if (moving == null) return null;
            var all = typeof(Overlay).GetMethod("CheckMove", BindingFlags.NonPublic | BindingFlags.Static);
            if (all != null) return () => (string)all.Invoke(null, new[] { moving });
            var look = typeof(Overlay).GetMethod("Look", BindingFlags.NonPublic | BindingFlags.Static);
            if (look == null || look.GetParameters().Length != 2) return null;
            return () =>
            {
                var made = look.Invoke(null, new[] { moving, null });
                var steps = made as IEnumerator ?? (made as IEnumerable)?.GetEnumerator();
                while (steps != null && steps.MoveNext())
                    if (steps.Current is string no) return no;
                return null;
            };
        }

        /// <summary>Calls Problem() once a frame until its answer is, or isn't, null; the milliseconds it took.</summary>
        private IEnumerator RundUntilAnswer(BuildingMove move, bool refused, List<double> into)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < 10)
            {
                double sum = RundSumSeen();
                yield return null;
                if ((move.Problem() != null) != refused) continue;
                into.Add(watch.Elapsed.TotalMilliseconds * _rundBestSum / sum);
                yield break;
            }
            Check($"rund 11: Problem() turns {(refused ? "to a reason" : "to nothing")} within 10 s", false, move.Problem() ?? "no reason");
        }

        private const string RundMissionNo = "That's a mission place. Nothing was changed.";

        /// <summary>A house moved onto a mission's place has a reason (red) and can't be put down; beside it, neither.</summary>
        private IEnumerator RundMoveRefused()
        {
            const string tag = "rund 11, a mission's place";
            var p = Player(0);
            var at = new Outcome();
            BuildMode.CameraOf(p)?.Stop();
            UseFile(RundEmpty());
            yield return Travel(SpotAt.x, SpotAt.z - 14f, () => Ground(SpotAt.x, SpotAt.z - 14f), at);
            if (!at.Ok) { Check($"{tag}: it is reached", false, at.Detail); yield break; }
            yield return OverField(OnGround(SpotAt + new Vector3(0f, 0f, -14f)), at);
            if (!at.Ok) { Check($"{tag}: it starts in Build Mode", false, RundWhy(p)); yield break; }
            // A house of one cell, 10 m short of the spot, its floor just over the higher ground of the two places.
            var first = OnGround(SpotAt + new Vector3(0f, 0f, -10f));
            first.y = Mathf.Max(first.y, OnGround(SpotAt).y) + 0.5f;
            var records = new StringBuilder();
            RundStorey(records, "rund11-m0", first, 1, 0f, 2.25f, 5);
            yield return RundPlant(tag, records, at);
            if (!at.Ok) yield break;
            var anchor = RunaBuilt().Get("rund11-m0-f0");
            var info = anchor == null || !anchor.IsValid ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why, justAsked: true);
            Check($"{tag}: the house of 5 parts is taken", move != null && move.Members.Count == 5,
                move == null ? why : $"{move.Members.Count} in the hand");
            if (move == null) yield break;
            try
            {
                var start = move.From;
                // The records, not the file: the toolkit's store writes it some 2 s after a change.
                var before = _store.Text;
                move.MoveTo(new Vector3(SpotAt.x, start.y, SpotAt.z), 0f);
                string said = null;
                var watch = Stopwatch.StartNew();
                while (said != RundMissionNo && watch.Elapsed.TotalSeconds < 10) { yield return null; said = move.Problem(); }
                Check($"{tag}: the moved building turns red there", said == RundMissionNo,
                    $"{said ?? "no reason"}; protected {Overlay.Protected}; the floor at {start.y:F2}, its foundation "
                    + $"{move.Members.FirstOrDefault(m => m.Size != null)?.Size[1] ?? 0f:F2} deep, the spot's top "
                    + $"{MissionData.Spots.OrderBy(s => Vector2.Distance(new Vector2((s.MinX + s.MaxX) / 2f, (s.MinZ + s.MaxZ) / 2f), new Vector2(SpotAt.x, SpotAt.z))).First().MaxY:F2}");
                string no = move.PutDown(BuildMode.Idle);
                Check($"{tag}: it can't be put down there", no == RundMissionNo && _store.Text == before, no ?? "it was put down");
                if (no == null) yield break;
                // The control: beside the spot the same house has no reason and goes down.
                move.MoveTo(start + new Vector3(2f, 0f, 0f), 0f);
                watch.Restart();
                while (said != null && watch.Elapsed.TotalSeconds < 10) { yield return null; said = move.Problem(); }
                Check($"{tag}: beside it the red goes", said == null, said ?? "");
                no = move.PutDown(BuildMode.Idle);
                Check($"{tag}: beside it, it is put down", no == null && _store.Text != before, no ?? "");
                _rundDone = true;
            }
            finally { move.Cancel(); }   // nothing to do once it was put down
        }

        private IEnumerator RundProblemCost()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 11, moving", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var first = OnGround(_field + new Vector3(-22f, 0f, -14f));
            if (!RundLevel("rund 11, moving", ref first, -2f, 30f, -2f, 30f, out _, out float top)) yield break;
            first.y = top + 0.5f;
            for (int i = 0; i < 10; i++) RundSumSeen();
            var harmony = new Harmony("cwan.buildmodeselftest.rundlook");
            bool timed = RundTimeLooks(harmony);
            Check("rund 11: Problem()'s looks can be timed", timed, "no Look iterator found");
            bool all = true;
            try
            {
                foreach (int size in new[] { 60, 250, 500 })
                {
                    var records = new StringBuilder();
                    int parts;
                    if (size == 60)
                    {
                        parts = RundStorey(records, "rund11-p0", first, 4, 0f, 2.25f, 56);
                        for (int i = 0; i < 4; i++) RundLine(records, "rund11-p1-" + i, "floor", first + new Vector3(4f * i, 4.25f, 0f), 0f, 4f, 0.25f, 4f);
                        parts += 4;
                    }
                    else
                    {
                        parts = RundStorey(records, "rund11-p0", first, 8, 0f, 2.25f, 208);
                        parts += RundStorey(records, "rund11-p1", first, 8, 4.25f, 0.25f, Math.Min(208, size - parts));
                        if (parts < size) parts += RundStorey(records, "rund11-p2", first, 8, 8.5f, 0.25f, size - parts);
                    }
                    UseFile(RundBaseText());
                    yield return Wait(2f);
                    UseFile(WithRecords(RundBaseText(), records));
                    var ids = RundOwnIds();
                    var built = RunaBuilt();
                    yield return RunaWait(() => ids.All(built.Has), 150f, "the planted building");
                    yield return Wait(3f);
                    Check($"rund 11: a building of {size} stands", parts == size && ids.Count == size && ids.All(built.Has),
                        $"{parts} planted, {ids.Count(built.Has)} standing");
                    Info($"[rund] cost: a building of {size}: the slot map with it standing (35 decks in it)");
                    RundCostSplit(p, first + new Vector3(8f, 0f, -4f), size == 60 ? 2f : size == 250 ? 4f : 7f);
                    var picked = new RundPicked();
                    yield return RundPick($"{size}", built.Get("rund11-p0-f0"), p, picked);
                    var move = picked.Move;
                    Check($"rund 11: the building of {size} is taken", move != null && move.Members.Count == size,
                        move == null ? picked.Why : $"{move.Members.Count} in the hand");
                    if (move != null && size == 500)
                    {
                        double corrected = picked.Total * _rundBestSum / picked.Sum;
                        Check("rund 11: picking up 500 takes at most 40 ms in all, corrected for the clock", corrected <= 40,
                            $"{corrected:F1} ms, {picked.Total:F1} as timed");
                    }
                    if (move == null) { all = false; continue; }
                    var problem = new List<(double ms, double sum)>();
                    var moving = new List<(double ms, double sum)>();
                    var garbage = new List<long>();
                    var watch = new Stopwatch();
                    try
                    {
                        // ---- MoveTo and Problem() every frame for 5 s ----
                        RundFramesStart("moving, a look every frame");
                        RundLooking.Clear();
                        RundLookMs.Clear();
                        double sum = RundSumSeen();
                        int frame = 0, refusals = 0;
                        string last = null;
                        float t0 = UnityEngine.Time.realtimeSinceStartup;
                        while (UnityEngine.Time.realtimeSinceStartup - t0 < 5f)
                        {
                            if (++frame % 10 == 0) sum = RundSumSeen();
                            var pos = move.From + new Vector3(8f * (UnityEngine.Time.realtimeSinceStartup - t0) / 5f, 0.5f, 0f);
                            long had = GC.GetTotalMemory(false);
                            watch.Restart();
                            move.MoveTo(pos, 0f);
                            watch.Stop();
                            moving.Add((watch.Elapsed.TotalMilliseconds, sum));
                            watch.Restart();
                            last = move.Problem();
                            watch.Stop();
                            problem.Add((watch.Elapsed.TotalMilliseconds, sum));
                            long used = GC.GetTotalMemory(false) - had;
                            if (used >= 0) garbage.Add(used);   // below 0: the collector ran in between
                            if (last != null) refusals++;
                            yield return null;
                        }
                        var looks = RundLookMs.Select(v => v * _rundBestSum / sum).ToList();
                        var each = RundCorrected(problem);
                        var moves = RundCorrected(moving);
                        Info($"[rund] cost: moving {size}, {problem.Count} frames, corrected ms (median/95th/max): MoveTo {RundAt50(moves):F2}/{RundAt95(moves):F2}/{moves.Max():F2}, "
                            + $"Problem() {RundAt50(each):F2}/{RundAt95(each):F2}/{each.Max():F2} (as timed max {problem.Max(t => t.ms):F2}); "
                            + $"{refusals} frames with a reason, the last '{last ?? "none"}'");
                        if (garbage.Count > 0)
                        {
                            var sorted = garbage.OrderBy(v => v).ToList();
                            Info($"[rund] cost: moving {size}: garbage a frame: median {sorted[sorted.Count / 2]} bytes, max {sorted[sorted.Count - 1]}");
                        }
                        RundTimeCheck($"rund 11: Problem() of {size} takes at most 2 ms a call at the 95th percentile, corrected for the clock",
                            RundAt95(each) <= 2f, $"{RundAt95(each):F2} ms of {each.Count}");
                        if (timed)
                        {
                            Check($"rund 11: looks of {size} came to an end", looks.Count > 0, $"{looks.Count}");
                            if (looks.Count > 0)
                            {
                                Info($"[rund] cost: moving {size}: a look takes (corrected ms, median/95th/max) {RundAt50(looks):F0}/{RundAt95(looks):F0}/{looks.Max():F0}, {looks.Count} looks");
                                if (size == 250)
                                    RundTimeCheck("rund 11: a look at 250 takes at most 0.35 s at the median, corrected for the clock", RundAt50(looks) <= 350f,
                                        $"median {RundAt50(looks):F0}, longest {looks.Max():F0} ms; as timed median {RundAt50(RundLookMs.Select(v => (double)v).ToList()):F0}");
                            }
                        }

                        // ---- how far the answer, and so the outline, lags: out over open sea and back ----
                        var red = new List<double>();
                        var green = new List<double>();
                        for (int i = 0; i < 3; i++)
                        {
                            move.MoveTo(move.From + new Vector3(0f, 0.5f, -60f), 0f);
                            yield return RundUntilAnswer(move, true, red);
                            move.MoveTo(move.From + new Vector3(2f, 0.5f, 0f), 0f);
                            yield return RundUntilAnswer(move, false, green);
                        }
                        Check($"rund 11: the outline's lag at {size} was measured", red.Count == 3 && green.Count == 3, $"{red.Count} to red, {green.Count} to green");
                        if (red.Count > 0 && green.Count > 0)
                            Info($"[rund] cost: moving {size}: the outline lags (corrected ms, median/max) to red {RundAt50(red):F0}/{red.Max():F0}, "
                                + $"to green {RundAt50(green):F0}/{green.Max():F0} (the 0.1 s pause in it)");
                        var longest = _rundFrames.Where(x => x.step.StartsWith("moving", StringComparison.Ordinal)).Select(x => x.ms).DefaultIfEmpty(0f).Max();
                        Check($"rund 11: no frame of moving {size} takes over 100 ms", longest > 0f && longest <= 100f, $"longest {longest:F0} ms");
                        RundFramesStop($"rund 11, moving {size}");

                        // ---- the whole check in one call, at the old place ----
                        move.MoveTo(move.From, 0f);
                        yield return null;
                        var whole = RundWholeCheck(move);
                        Check($"rund 11: the whole check of {size} can be called in one", whole != null, "neither CheckMove nor Look found");
                        if (whole != null)
                        {
                            var one = new List<(double ms, double sum)>();
                            string said = null;
                            for (int i = 0; i < 3; i++)
                            {
                                double beside = RundSumSeen();
                                watch.Restart();
                                said = whole();
                                watch.Stop();
                                one.Add((watch.Elapsed.TotalMilliseconds, beside));
                                yield return null;
                            }
                            Info($"[rund] cost: moving {size}: the whole check in one, corrected ms {string.Join(", ", RundCorrected(one).Select(v => v.ToString("F1")).ToArray())}; says '{said ?? "nothing"}'");
                        }

                        // ---- putting down ----
                        if (size > 60)
                        {
                            move.MoveTo(move.From + new Vector3(8f, 0f, 0f), 0f);
                            yield return null;
                            string no = RundPutApart(move, size, out _, out double fixedUp);
                            Check($"rund 11: the building of {size} is put down", no == null, no ?? "");
                            if (no == null && size == 500)
                                RundTimeCheck("rund 11: putting 500 down takes at most 150 ms, corrected for the clock", fixedUp <= 150, $"{fixedUp:F1} ms");
                        }
                    }
                    finally
                    {
                        ModWorldObjects.Highlight(p, (ModWorldObject)null);
                        move.Cancel();   // nothing to do once it was put down
                    }
                    yield return Wait(3f);
                    if (size == 500) yield return RundLooseWalls(p, first, records);
                }

                // ---- the two costly calls apart, once ----
                var lane = new List<(double ms, double sum)>();
                var clock = new Stopwatch();
                for (int round = 0; round < 10; round++)
                {
                    double sum = RundSumSeen();
                    clock.Restart();
                    for (int i = 0; i < 1000; i++)
                        SeaRules.InLane(SeaRules.Corners(first.x + i % 30, first.z, 0f, -2f, 2f, -0.125f, 0.125f));
                    clock.Stop();
                    lane.Add((clock.Elapsed.TotalMilliseconds / 1000.0, sum));
                }
                Info($"[rund] cost: SeaRules.InLane for one wall at the site: {RundAt50(RundCorrected(lane)) * 1000f:F1} us corrected");
                var rays = new List<(double ms, double sum)>();
                yield return RundRays("under a foundation, apart", i => first + new Vector3(4f * (i % 8), 0f, 4f * (i / 8)), rays);
                var under = RundCorrected(rays);
                Info($"[rund] cost: Overlay.GroundUnder for one foundation, corrected ms (median/95th): {RundAt50(under):F3}/{RundAt95(under):F3}");
                yield return RundGamesHouse(p, first);
            }
            finally
            {
                harmony.UnpatchSelf();
                RundLooking.Clear();
                RundFramesStop("rund 11, moving");
            }
            UseFile(RundBaseText());
            yield return Wait(5f);
            _rundDone = all;
        }
    }
}
