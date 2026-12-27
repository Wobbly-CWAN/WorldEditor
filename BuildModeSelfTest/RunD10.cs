// Run D, section 10: four players, each with a part in hand. Each has their own slot, their own
// line in the hint bar and their own white lines, drawn for their own camera. Two press A at one slot in the same frame.
// Two leave with a part in hand, and then the third. Pictures with four, two and one on the screen.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        private sealed class RundDrawn
        {
            internal int Calls;
            internal List<Slot> Slots = new List<Slot>();   // in full outline
            internal List<SlotLines.Hint> Hints = new List<SlotLines.Hint>();   // on the ground
            internal Camera Camera;
        }

        private static readonly Dictionary<int, RundDrawn> RundLines = new Dictionary<int, RundDrawn>();

        private static RundDrawn RundLinesOf(int player) =>
            RundLines.TryGetValue(player, out var d) ? d : RundLines[player] = new RundDrawn();

        private static void RundSawLines(ModPlayer __0, IReadOnlyList<Slot> __1)
        {
            var d = RundLinesOf(__0.LocalIndex);
            d.Calls++;
            d.Slots = __1 == null ? new List<Slot>() : __1.ToList();
        }

        private static void RundSawHints(ModPlayer __0, IReadOnlyList<SlotLines.Hint> __1) =>
            RundLinesOf(__0.LocalIndex).Hints = __1 == null ? new List<SlotLines.Hint>() : __1.ToList();

        private static void RundSawCamera(ModPlayer __0, Camera __result) => RundLinesOf(__0.LocalIndex).Camera = __result;

        private IEnumerator RundFourPlayers()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 10", at);
            if (!at.Ok) yield break;
            var h = RundRowFrame(32, -6);
            if (h == null) yield break;
            var players = new List<ModPlayer>();
            var row = _rundBase != null ? new Vector3(0f, 0f, -7f) : new Vector3(15f, 0f, 3f);
            yield return RunbPlayers(4, OnGround(_field + row), players);
            Check("rund 10: four players, all flying", players.Count == 4 && players.All(Flying), $"{players.Count}; {ViewportRects()}");
            if (players.Count < 4) yield break;

            var records = new System.Text.StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(records, "rund10-tile" + i, h.At(10f * i, 0f));
            var ready = new Outcome();
            yield return RundPlant("rund 10", records, ready);
            if (!ready.Ok) yield break;
            float high = h.P.y + 10f;

            var harmony = new Harmony("cwan.buildmodeselftest.rundlines");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(SlotLines), "Draw"), new HarmonyMethod(typeof(SelfTest), nameof(RundSawLines)));
                harmony.Patch(AccessTools.Method(typeof(SlotLines), "DrawHints"), new HarmonyMethod(typeof(SelfTest), nameof(RundSawHints)));
                harmony.Patch(AccessTools.Method(typeof(SlotLines), "CameraOf"), postfix: new HarmonyMethod(typeof(SelfTest), nameof(RundSawCamera)));

                // A floor beside the first tile, a wall, a doorway and a window on the others.
                var parts = new[]
                {
                    new RundPart { Key = "floor", Pos = h.At(0f, -4f), Aim = h.At(0f, -4f) },
                    h.Edge("wall", 10f, 2f, false), h.Edge("wall.door", 20f, 2f, false), h.Edge("wall.window", 30f, 2f, false),
                };
                var middles = Enumerable.Range(0, 4).Select(i => h.At(10f * i, 0f)).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    yield return RundHold(players[i], parts[i].Key, ready);
                    if (!ready.Ok) yield break;
                    yield return RundView(players[i], parts[i].Aim, middles[i], high);
                }
                yield return Wait(1.5f);
                RundLines.Clear();
                yield return Frames(30);
                var titles = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    var p = players[i];
                    yield return RundSnaps(p, parts[i], ready);
                    var held = BuildMode.HeldBy(p);
                    string title = RundTitle(p), name = held == null ? "-" : Overlay.NameOf(held);
                    titles.Add(title);
                    Check($"rund 10, player {i + 1}: the {parts[i].Key} is in their own slot, green, under their own title",
                        ready.Ok && RundOutline(p) == "green" && title == name, $"{ready.Detail}, outline {RundOutline(p)}, title '{title}', part '{name}'");

                    var lines = RundLinesOf(p.LocalIndex);
                    var kind = i == 0 ? SlotKind.Foundation : SlotKind.Edge;
                    var own = ModCameras.All.FirstOrDefault(c => c.LocalPlayerId == p.LocalPlayerId)?.Camera;
                    // A floor's places are outlines, a wall's are strokes on the ground; neither lies where the part is.
                    int drawn = lines.Slots.Count + lines.Hints.Count;
                    Check($"rund 10, player {i + 1}: their own guide lines, at most 4, none at the chosen place, for their own camera alone",
                        lines.Calls >= 15 && drawn > 0 && drawn <= 4 && (i == 0 ? lines.Hints.Count == 0 : lines.Slots.Count == 0)
                        && lines.Slots.All(x => x.Kind == kind && Vector3.Distance(RundPoint(x.Pos), parts[i].Pos) > 0.5f)
                        && lines.Hints.All(x => Vector3.Distance((x.A + x.B) / 2f, parts[i].Pos) > 0.5f) && own != null && lines.Camera == own,
                        $"{lines.Calls} draws in 30 frames, {lines.Slots.Count} outlines of {string.Join("+", lines.Slots.Select(x => x.Kind.ToString()).Distinct().ToArray())}, "
                        + $"{lines.Hints.Count} strokes, camera '{(lines.Camera == null ? "none" : lines.Camera.name)}', own {(own != null && lines.Camera == own)}");
                }
                Check("rund 10: four titles, four cameras", titles.Distinct().Count() == 4
                    && players.Select(p => RundLinesOf(p.LocalIndex).Camera).Where(c => c != null).Distinct().Count() == 4, string.Join(", ", titles.ToArray()));
                yield return Shot("rund-four-4");
                // Players 2 to 4 hold walls, so their bars carry "Hold: fine tune": at most two rows, clear of the minimap.
                for (int i = 0; i < 4; i++) CheckHints($"four players, player {i + 1}", players[i], true);

                // ---- players 2 and 3 at one edge, A in the same frame ----
                var edge = h.Edge("wall", 10f, 2f, false);
                yield return RundHold(players[2], "wall", ready);
                if (!ready.Ok) yield break;
                yield return RundView(players[2], edge.Aim, middles[1], high);
                var both = new[] { players[1], players[2] };
                var had = new ModWorldObject[2];
                bool there = true;
                for (int i = 0; i < 2; i++)
                {
                    yield return RundSnaps(both[i], edge, ready);
                    there &= ready.Ok;
                    had[i] = BuildMode.HeldBy(both[i]);
                }
                Check("rund 10: two players' walls stand at the one edge", there, ready.Detail);
                if (!there) yield break;
                var before = RunaIds();
                yield return Frames(3);
                float t0 = Time.realtimeSinceStartup;
                do
                {
                    KitProbe.FlyPress(both[0], ModFlyButton.Use);
                    KitProbe.FlyPress(both[1], ModFlyButton.Use);
                    yield return null;
                }
                while (Time.realtimeSinceStartup - t0 < 0.1f);
                yield return Frames(4);
                yield return Wait(1f);
                var added = RunaIds().Where(i => !before.Contains(i)).ToList();
                var kept = Enumerable.Range(0, 2).Where(i => had[i] != null && had[i].IsValid && BuildMode.HeldBy(both[i]) == had[i]).ToList();
                var said = kept.Count == 1 ? NotifyText(LocalPcs()[kept[0] + 1], "Upper center") : "";
                // The hint bar's line has it when the slot is already red for them; then no banner repeats it (G3).
                string line = kept.Count == 1 ? RundTitle(both[kept[0]]) : "";
                Info($"[rund] the two at one edge: player 2's line '{RundTitle(players[1])}', player 3's '{RundTitle(players[2])}', banner '{said}'");
                Check("rund 10: one wall is put down; the other player keeps theirs and is told 'There's one here already.'",
                    added.Count == 1 && RundIs(RunaItem(added[0]), edge) && kept.Count == 1 && (said == "There's one here already." || line == "There's one here already."),
                    $"{added.Count} new records; {kept.Count} kept their wall ({string.Join(",", kept.Select(i => "player " + (i + 2)).ToArray())}); banner '{said}', line '{line}'");
                if (added.Count != 1) yield break;
                string wall = added[0];

                // ---- player 4 leaves with the put wall picked up ----
                var four = players[3];
                // The others' hands are emptied: no part of theirs is in the way of the pick.
                foreach (var i in new[] { 3, 1, 2 })
                    if (BuildMode.HeldBy(players[i]) != null) { yield return Tap(players[i], ModFlyButton.Back); yield return Wait(0.7f); }
                var put = RunaBuilt().Get(wall);
                if (put == null || !put.IsValid) { Check("rund 10: the put wall stands", false); yield break; }
                var place = put.GameObject.transform.position;
                var bytes = RundBytes();
                yield return RundView(four, edge.Aim, middles[1], high);
                var up = new Outcome();
                yield return PickUp(LocalPcs()[3], four, put, up);
                Check("rund 10: player 4 picks the wall up", up.Ok, Named(BuildMode.HeldBy(four)));
                yield return LookAt(four, h.At(10f, 8f));
                yield return Wait(1f);
                var left = new Outcome();
                yield return DropLocalPlayer(left);
                yield return Wait(2f);
                var back = RunaBuilt().Get(wall);
                Check("rund 10: player 4 leaves with the wall in hand: it is back, the file as it was, three on the screen",
                    up.Ok && left.Ok && LocalPcs().Count == 3 && RundBytes().SequenceEqual(bytes) && back != null && back.IsValid
                    && Vector3.Distance(back.GameObject.transform.position, place) <= 0.001f && !back.IsHeld,
                    $"left {left.Ok}, {LocalPcs().Count} players, {RundBytes().Length} bytes against {bytes.Length}, "
                    + (back == null || !back.IsValid ? "wall gone" : $"{Vector3.Distance(back.GameObject.transform.position, place):F4} m off, held {back.IsHeld}"));

                // ---- player 3 leaves with a new part in hand ----
                yield return RundHold(players[2], "wall.door", ready);
                if (!ready.Ok) yield break;
                yield return RundView(players[2], parts[2].Aim, middles[2], high);
                yield return RundHold(players[1], "wall", ready);
                if (!ready.Ok) yield break;
                yield return RundView(players[1], parts[3].Aim, middles[3], high);
                var door = BuildMode.HeldBy(players[2]);
                bytes = RundBytes();
                yield return DropLocalPlayer(left);
                yield return Wait(2f);
                Check("rund 10: player 3 leaves with a new doorway in hand: it is gone, the file as it was, the others keep theirs",
                    door != null && !door.IsValid && left.Ok && LocalPcs().Count == 2 && RundBytes().SequenceEqual(bytes)
                    && BuildMode.HeldBy(players[0]) != null && BuildMode.HeldBy(players[1]) != null,
                    $"left {left.Ok}, {LocalPcs().Count} players, doorway {(door == null || !door.IsValid ? "gone" : "still there")}, "
                    + $"{RundBytes().Length} bytes against {bytes.Length}, held {Named(BuildMode.HeldBy(players[0]))}, {Named(BuildMode.HeldBy(players[1]))}");
                yield return Wait(1f);
                yield return Shot("rund-four-2");
                for (int i = 0; i < 2; i++) CheckHints($"two players, player {i + 1}", players[i], true);

                yield return DropLocalPlayer(left);
                yield return Wait(2f);
                Check("rund 10: player 2 leaves too, and player 1 still holds theirs on the whole screen",
                    left.Ok && LocalPcs().Count == 1 && BuildMode.HeldBy(players[0]) != null && RundBytes().SequenceEqual(bytes),
                    $"{LocalPcs().Count} players, held {Named(BuildMode.HeldBy(players[0]))}");
                yield return Shot("rund-four-1");
                yield return Tap(players[0], ModFlyButton.Back);
                yield return Wait(0.7f);
                yield return RundHold(players[0], "wall", ready);
                yield return Wait(1f);
                if (ready.Ok) CheckHints("one player with a wall", players[0], false);
                _rundDone = true;
            }
            finally
            {
                harmony.UnpatchSelf();
                RundLines.Clear();
            }
        }
    }
}
