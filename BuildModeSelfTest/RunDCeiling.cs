// Run D, ceilings, part of s:lamps and so by night: a lamp put by hand from a
// view of the floor, of the ceiling and of the open sky, its house moved and its roof deleted; then the six things of the
// game that hang, under a floor 14 m up, and a picture of the Jumping Duck. Pictures rund-lamp-ceiling-* are judged by eye:
// whether each rope starts at the ceiling.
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
        private const float CeilingHigh = 14f, CeilingApart = 8f;
        private const string JumpingDuck = "84a17a7ba8244b540bc75a99794a121e";

        // Takes the thing, looks at the point from the camera's place and presses; the new record joins the list.
        private IEnumerator CeilingPut(ModPlayer p, string key, Vector3 aim, Vector3 from, List<string> made, string what, string says)
        {
            var ready = new Outcome();
            yield return RundHold(p, key, ready);
            if (!ready.Ok) yield break;
            yield return RundCamera(p, from, aim, what);
            string title = RundTitle(p);
            Check($"{what}: not red", RundOutline(p) != "red", $"outline {RundOutline(p)}, '{title}'");
            if (says != null) Check($"{what}: it says so", title == says, $"'{title}'");
            yield return Shot("rund-lamp-ceiling-held-" + what.Substring(what.LastIndexOf(' ') + 1));
            yield return WallPress(p, made, what);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // Where the middle of its top is, by its record and the box of what stands there.
        private float CeilingTop(string id)
        {
            var record = RunaItem(id);
            if (record == null) return float.NaN;
            float[] box = null;
            if (!Shapes.IsLamp(record.Key))
            {
                var live = RundLive(id);
                if (live == null) return float.NaN;
                var b = live.LocalBox;
                box = new[] { b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z };
            }
            return Hanging.TopOf(record.Key, box) is HangTop top ? (float)top.At(record.Pos, record.Rot).Y : float.NaN;
        }

        private IEnumerator LampCeilings(RundFrame h)
        {
            var records = new StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(records, "ceil-floor" + i, h.At(4f * (i % 2), -4f * (i / 2)));
            for (int i = 0; i < 2; i++)
            {
                RundLine(records, "ceil-back" + i, "wall", h.At(4f * i, -6f), 180f, 4f, 4f, 0.25f);
                RundLine(records, "ceil-left" + i, "wall", h.At(-2f, -4f * i), 270f, 4f, 4f, 0.25f);
                RundLine(records, "ceil-right" + i, "wall", h.At(6f, -4f * i), 90f, 4f, 4f, 0.25f);
            }
            RundLine(records, "ceil-roof", "roof", h.At(2f, -2f, 4f), 0f, 8f, 3f, 8f);
            var ready = new Outcome();
            yield return RundPlant("rund lamps, ceilings", records, ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            // The pictures' camera of the parts before would keep Build Mode from flying.
            yield return EndCamera();
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;

            float ceiling = h.P.y + 4f;
            var made = new List<string>();
            // The open front: the camera stands before it.
            var from = h.At(2f, 4f, 2.6f);
            yield return CeilingPut(p, Shapes.LampDome, h.At(2.3f, -2.2f, 0f), from, made, "rund ceiling, from the floor", null);
            string first = made.Count > 0 ? made[0] : null;
            if (first != null)
            {
                var at = RunaItem(first).Pos;
                var middle = h.At(2f, -2f, 4f);
                Check("rund ceiling: looking at the floor, it hangs in the middle of the house",
                    Mathf.Abs(at[0] - middle.x) < 0.05f && Mathf.Abs(at[2] - middle.z) < 0.05f && Mathf.Abs(at[1] - ceiling) < 0.1f,
                    $"off by {at[0] - middle.x:F2}, {at[1] - ceiling:F2}, {at[2] - middle.z:F2}");
            }
            yield return CeilingPut(p, Shapes.LampRound, h.At(0f, -3f, 4f), h.At(1f, 3f, 1.2f), made, "rund ceiling, at the ceiling", null);
            if (made.Count == 2) Check("rund ceiling: looking at the ceiling, it hangs on it", Mathf.Abs(CeilingTop(made[1]) - ceiling) < 0.1f,
                $"{CeilingTop(made[1]) - ceiling:F2} m off");
            yield return RundCamera(p, h.At(2f, 7f, 3f), h.At(2f, -3f, 2.5f), "rund ceiling, the house");
            yield return Shot("rund-lamp-ceiling-house");

            var open = OnGround(h.At(-10f, 2f));
            var before = made.Count;
            yield return CeilingPut(p, Shapes.LampDome, open, open + new Vector3(0f, 4f, 5f), made, "rund ceiling, in the open", Hanging.NoCeiling);
            if (made.Count == before + 1)
            {
                float lowest = RunaItem(made[before]).Pos[1] - Shapes.Find(Shapes.LampDome).Sizes[0][1];
                Check("rund ceiling: in the open its lowest point is 2.6 m over the ground", Mathf.Abs(lowest - open.y - (float)Hanging.AirClear) < 0.2f,
                    $"{lowest - open.y:F2} m");
            }

            // The house goes 8 m on, and its lamps with it.
            var anchor = RundLive("ceil-floor0");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            Check("rund ceiling: the house is taken, its lamps with it", move != null && made.Take(2).All(info.Parts.Contains), why ?? "");
            if (move != null && first != null)
            {
                var was = RundPoint(RunaItem(first).Pos);
                move.MoveTo(move.From + new Vector3(0f, 0f, -8f), 0f);
                yield return Wait(1f);
                string refused = move.PutDown(x => true);
                yield return Wait(3f);
                float off = Vector3.Distance(RundPoint(RunaItem(first).Pos), was + new Vector3(0f, 0f, -8f));
                Check("rund ceiling: the lamp moved with the house", refused == null && off < 0.02f, refused ?? $"{off:F3} m from there");
            }

            var roof = RundLive("ceil-roof");
            if (roof != null && first != null)
            {
                bool gone;
                using (Overlay.Step(p, "Roof deleted")) gone = Overlay.Delete(roof);
                yield return Wait(2f);
                var ids = RunaIds();
                Check("rund ceiling: a deleted roof takes its lamps", gone && made.Take(2).All(id => !ids.Contains(id)),
                    $"deleted {gone}, {made.Take(2).Count(ids.Contains)} lamps left");
                string said = Overlay.Undo(p);
                yield return Wait(4f);
                ids = RunaIds();
                Check("rund ceiling: one undo brings roof and lamps back", ids.Contains("ceil-roof") && made.Take(2).All(ids.Contains), said ?? "nothing to undo");
            }

            yield return CeilingGames(h, p);
        }

        private IEnumerator CeilingGames(RundFrame h, ModPlayer p)
        {
            var things = new[] { "83ddce372ae002243babbd7414c8fb6e", "aa0091430356e8e41ba397b0ce5ebb6b", "a4b5246437b0985499876db78016aefa",
                "8e997eb4b426e57459f9ab4cb63f0a04", "11d68a2f43444324899a4ea1544cb980", "572878bc71fad3d42941abe84fb09efb" }.Where(ModWorldObjects.IsKnown).ToList();
            Info($"[rund] ceiling: {things.Count} of 6 of the game's are there");
            var records = new StringBuilder();
            var spots = new List<Vector3>();
            for (int i = 0; i < things.Count; i++)
            {
                var spot = h.At(-12f - CeilingApart * (i % 3), 12f + CeilingApart * (i / 3), CeilingHigh);
                spots.Add(spot);
                RundLine(records, "ceil-high" + i, "floor", spot + Vector3.up * 0.25f, 0f, 4f, 0.25f, 4f);
            }
            var ready = new Outcome();
            yield return RundPlant("rund ceiling, floors up high", records, ready);
            if (!ready.Ok) yield break;
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;
            for (int i = 0; i < things.Count; i++)
            {
                string name = Catalogue.Find(things[i])?.Name ?? things[i];
                var made = new List<string>();
                yield return CeilingPut(p, things[i], spots[i], spots[i] + new Vector3(0f, -5f, 5f), made, $"rund ceiling, {name}", null);
                if (made.Count != 1) continue;
                float top = CeilingTop(made[0]);
                Check($"rund ceiling, {name}: its top is at the ceiling", Mathf.Abs(top - spots[i].y) < 0.1f, $"{top - spots[i].y:F2} m off");
                var live = RundLive(made[0]);
                float tall = live == null ? 4f : live.LocalBox.size.y;
                var middle = spots[i] - Vector3.up * (tall / 2f);
                yield return RundCamera(p, middle + new Vector3(0f, 0f, Mathf.Max(tall, 5f) + 3f), middle, $"rund ceiling, {name}, its picture");
                yield return Shot("rund-lamp-ceiling-game-" + i);
            }

            // The duck doesn't hang: a cardboard figure on a long arm that jumps out at whoever comes near.
            if (!ModWorldObjects.IsKnown(JumpingDuck)) yield break;
            var duck = OnGround(h.At(-20f, 0f)) + Vector3.up;
            var one = new StringBuilder(RunaLine("ceil-duck", JumpingDuck, JumpingDuck, duck));
            yield return RundPlant("rund ceiling, the duck", one, ready);
            yield return Wait(3f);
            // It reaches 15 m from its pivot.
            yield return RundCamera(p, duck + new Vector3(0f, 6f, 16f), duck, "rund ceiling, the duck");
            yield return Shot("rund-lamp-ceiling-duck");
        }
    }
}
