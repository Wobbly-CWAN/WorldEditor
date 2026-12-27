// Run D, walls and fences off the floors: a yard of our walls on bare
// ground put up by hand, a floor against one of them, the house from it, and a row down a slope. Pictures are
// rund-walls-*, to be judged by eye; what a number can say is checked here.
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
        private const int RundWallsNumber = 15;

        private IEnumerator RundWallsSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund walls", at);
            if (!at.Ok) yield break;
            // Our walls' yard, slope and deck, the fences' corner and edge and the other rows were seen in run walls2 and are
            // left out; call them here again after a change to their paths.
            yield return Guard("rund walls: the toothed walls and the frame in rows", PieceRows(), 300f);
            yield return Guard("rund walls: mixed rows and a corner piece", TeethRows(), 420f);
            yield return Guard("rund walls: a row saved before the teeth fitted", TeethOldRow(), 150f);
            yield return Guard("rund walls: the guide lines", GuideLines(), 600f);
            yield return Guard("rund walls: the guide lines of two and four players", GuidePlayers(), 300f);
            yield return Guard("rund walls: not onto a car", ReviewNotOnCar(), 200f);
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator WallView(ModPlayer p, Vector3 aim, Vector3 from,
            [System.Runtime.CompilerServices.CallerMemberName] string who = null, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            yield return RundCamera(p, from, aim, $"rund view ({who}:{line})");
        }

        // A press, and the one record it made; null when it made none or more.
        private IEnumerator WallPress(ModPlayer p, List<string> made, string what)
        {
            var before = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            Check($"{what}: one new record", added.Count == 1, $"{added.Count}; '{RundTitle(p)}', '{NotifyText(LocalPc(), "Upper center")}'");
            if (added.Count == 1) made.Add(added[0]);
        }

        private IEnumerator WallAlone()
        {
            var p = Player(0);
            var spot = RundBare(_field + new Vector3(0f, 0f, -25f));
            var ready = new Outcome();
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return WallView(p, spot, spot + new Vector3(0f, 5f, 8f));
            Check("rund walls: a wall on bare ground is green", RundOutline(p) == "green", $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            yield return Shot("rund-walls-alone");
            var made = new List<string>();
            yield return WallPress(p, made, "rund walls, a wall on bare ground");
            if (made.Count == 0) yield break;
            var record = RunaItem(made[0]);
            var under = RundBare(RundPoint(record.Pos));
            Check("rund walls: it stands on the ground", Mathf.Abs(record.Pos[1] - under.y) < 0.6f, $"base {record.Pos[1]:F2}, ground {under.y:F2}");
        }

        // The line place nearest to a spot along the ground, as the hand's own map has it.
        private Slot WallSlot(string key, Vector3 spot) => RundMap().For(key).Where(s => s.Kind == SlotKind.Line)
            .FirstOrDefault(s => Flat2(RundPoint(s.Pos), spot) < 0.1f);

        private IEnumerator WallInto(ModPlayer p, string key, Slot slot, Vector3 middle, List<string> made, string what)
        {
            var ready = new Outcome();
            yield return RundHold(p, key, ready);
            if (!ready.Ok) yield break;
            var spot = RundPoint(slot.Pos);
            var aim = new Vector3((float)slot.Aims[0][0], (float)slot.Aims[0][1], (float)slot.Aims[0][2]);
            var away = Flat(aim - middle);
            if (away == Vector3.zero) away = Vector3.back;
            yield return WallView(p, aim, aim + away * 5f + Vector3.up * 5f);
            var held = BuildMode.HeldBy(p);
            Check($"{what}: the {key} in the hand is at the place, not red", held != null && Flat2(held.GameObject.transform.position, spot) < 0.05f
                && RundOutline(p) != "red", $"{(held == null ? -1f : Flat2(held.GameObject.transform.position, spot)):F2} m off, outline {RundOutline(p)}, '{RundTitle(p)}'");
            int before = made.Count;
            yield return WallPress(p, made, what);
            if (made.Count == before) yield break;
            var record = RunaItem(made[before]);
            Check($"{what}: it went to the place", Flat2(RundPoint(record.Pos), spot) < 0.05f, $"{Flat2(RundPoint(record.Pos), spot):F2} m off");
            Info($"[rund] walls: {what} base {record.Pos[1]:F2}");
        }

        private IEnumerator WallYard()
        {
            var p = Player(0);
            // Two by two tiles' worth of yard, walls on its eight sides: the first planted, the others by hand.
            var c = RundBare(_field + new Vector3(0f, 0f, -40f));
            var records = new StringBuilder();
            var first = c + new Vector3(-2f, -0.05f, -4f);
            RundLine(records, "walls-first", "wall", first, 180f, 4f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("rund walls, the yard", records, ready);
            if (!ready.Ok) yield break;
            var made = new List<string> { "walls-first" };
            var steps = new (float X, float Z, string Key)[]
            {
                (2f, -4f, "wall"), (4f, -2f, "wall"), (4f, 2f, "wall"), (2f, 4f, "wall"),
                (-2f, 4f, "wall.door"), (-4f, 2f, "wall"), (-4f, -2f, "wall"),
            };
            foreach (var step in steps)
            {
                var spot = c + new Vector3(step.X, 0f, step.Z);
                var slot = WallSlot(step.Key, spot);
                Check($"rund walls: there's a place for the {step.Key} at {step.X}, {step.Z}", slot != null);
                if (slot == null) yield break;
                int had = made.Count;
                yield return WallInto(p, step.Key, slot, c, made, $"rund walls, the yard {step.X}, {step.Z}");
                if (made.Count == had) yield break;
            }
            yield return WallView(p, c, c + new Vector3(0f, 14f, -16f));
            yield return Shot("rund-walls-yard");

            // A floor against one of the walls, inside; then the other three, and the roof.
            var against = RundMap().For("floor").FirstOrDefault(s => s.Kind == SlotKind.Foundation && s.Plate < 0
                && Flat2(RundPoint(s.Pos), c + new Vector3(-2f, 0f, -2f)) < 0.3f);
            Check("rund walls: a floor is offered against the first wall, inside", against != null);
            if (against == null) yield break;
            yield return WallFloor(p, against, c, made, "rund walls, the first floor");
            foreach (var spot in new[] { new Vector3(2f, 0f, -2f), new Vector3(2f, 0f, 2f), new Vector3(-2f, 0f, 2f) })
            {
                var slot = RundMap().For("floor").FirstOrDefault(s => s.Kind == SlotKind.Foundation && s.Plate >= 0 && s.Taken == null
                    && Flat2(RundPoint(s.Pos), c + spot) < 0.3f);
                Check($"rund walls: a floor is offered at {spot.x}, {spot.z}", slot != null);
                if (slot == null) yield break;
                yield return WallFloor(p, slot, c, made, $"rund walls, the floor {spot.x}, {spot.z}");
            }
            var roofs = RundMap().For("roof");
            Check("rund walls: one roof place over the yard", roofs.Count == 1, $"{roofs.Count}");
            if (roofs.Count > 0) yield return RundPut(p, "roof", roofs[0], c, made, "rund walls, the roof");
            var house = RundMap().Building("walls-first");
            Check("rund walls: the house has all of them", made.All(house.Contains), $"{made.Count(house.Contains)} of {made.Count}");
            yield return WallView(p, c + Vector3.up * 2f, c + new Vector3(10f, 9f, -14f));
            yield return Shot("rund-walls-house");
        }

        private IEnumerator WallFloor(ModPlayer p, Slot slot, Vector3 middle, List<string> made, string what)
        {
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (!ready.Ok) yield break;
            var aim = new Vector3((float)slot.Aims[0][0], (float)slot.Aims[0][1], (float)slot.Aims[0][2]);
            yield return WallView(p, aim, aim + new Vector3(0f, 9f, -5f));
            Check($"{what}: not red", RundOutline(p) != "red", $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            yield return WallPress(p, made, what);
        }

        // A loose wall stands on what's pointed at: a deck 3 m up, not the ground under it.
        private IEnumerator WallOnDeck()
        {
            var p = Player(0);
            var ready = new Outcome();
            yield return RundFly(p, "rund walls, the deck", ready);
            if (!ready.Ok) yield break;
            var top = RundBare(_field + new Vector3(0f, 0f, -25f)) + Vector3.up * 3f;
            var records = new StringBuilder();
            RundLine(records, "walls-deck", "deck", top, 0f, 8f, 0.5f, 8f);
            yield return RundPlant("rund walls, the deck", records, ready);
            if (!ready.Ok) yield break;
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return WallView(p, top, top + new Vector3(0f, 6f, -9f));
            var made = new List<string>();
            yield return WallPress(p, made, "rund walls, a wall on a deck");
            if (made.Count == 0) yield break;
            var record = RunaItem(made[0]);
            Check("rund walls: it stands on the deck", Mathf.Abs(record.Pos[1] - top.y) < 0.1f, $"base {record.Pos[1]:F2}, deck {top.y:F2}");
            yield return Shot("rund-walls-deck");
        }

        // Where the ground falls the most within 30 m, a row down it: of our walls, then of the 6.4 m fences, whose ends part
        // on less of a slope. The place just filled mustn't be offered again.
        private IEnumerator WallSlope()
        {
            var p = Player(0);
            Vector3 top = _field, way = Vector3.forward;
            float most = 0f;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    for (int d = 0; d < 4; d++)
                    {
                        var from = RundBare(_field + new Vector3(x * 8f, 0f, z * 8f));
                        var along = Quaternion.Euler(0f, d * 90f, 0f) * Vector3.forward;
                        float fall = from.y - RundBare(from + along * 16f).y;
                        if (fall > most && fall < 10f) (most, top, way) = (fall, from, along);
                    }
            Info($"[rund] walls: the slope falls {most:F1} m over 16 m");
            var records = new StringBuilder();
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - 90f;
            RundLine(records, "walls-slope", "wall", top + Vector3.down * 0.05f, yaw, 4f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("rund walls, the slope", records, ready);
            if (!ready.Ok) yield break;
            var made = new List<string> { "walls-slope" };
            var side = new Vector3(way.z, 0f, -way.x);
            for (int i = 1; i <= 3; i++)
            {
                var spot = top + way * (4f * i);
                var slot = WallSlot("wall", spot);
                Check($"rund walls: the slope's row goes on, wall {i}", slot != null);
                if (slot == null) break;
                int before = made.Count;
                yield return WallInto(p, "wall", slot, top + side * -10f, made, $"rund walls, down the slope {i}");
                if (made.Count == before) break;
                Check($"rund walls, down the slope {i}: the place just filled isn't offered again", WallSlot("wall", spot) == null);
            }
            yield return WallView(p, top + way * 8f, top + way * 8f + side * 14f + Vector3.up * 5f);
            yield return Shot("rund-walls-slope");

            var fence = RowPieces().FirstOrDefault(s => s.Role == 'F' && s.W > 6.3 && s.W < 6.5);
            if (fence == null) yield break;
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            records = new StringBuilder();
            PieceLine(records, "walls-slope-fence", fence, top + Vector3.down * 0.05f, yaw);
            Check("rund walls: the slope's first fence is written", UseFile(WithRecords(RundBaseText(), records)));
            var got = new Outcome();
            yield return RunaWait(() => RundLive("walls-slope-fence") != null, 30f, "the slope's first fence", got);
            if (!got.Ok) { Check("rund walls: the slope's first fence stands", false); yield break; }
            yield return Wait(1f);
            made = new List<string> { "walls-slope-fence" };
            for (int i = 1; i <= 2; i++)
            {
                var spot = top + way * (float)(fence.Pitch * i);
                var slot = WallSlot(fence.Key, spot);
                Check($"rund walls: the fences go on down the slope, number {i + 1}", slot != null);
                if (slot == null) break;
                int before = made.Count;
                yield return PieceInto(p, fence.Key, slot, made, $"rund walls, the fence down the slope {i + 1}");
                if (made.Count == before) break;
                Check($"rund walls, the fence down the slope {i + 1}: the place just filled isn't offered again", WallSlot(fence.Key, spot) == null);
            }
            yield return WallView(p, top + way * 8f, top + way * 8f + side * 16f + Vector3.up * 6f);
            yield return Shot("rund-walls-slope-fence");
        }
    }
}
