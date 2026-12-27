// Run D, the game's walls, fences and gates in slots, part of s:walls:
// a row of three by hand of the toothed walls and the frame, and a fence on a floor's edge closed with one of ours. The
// pictures decide whether a row has gaps or doubled posts (Pieces' Pitch); what a number can say is checked here.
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
        // One of each size among the fences and the house walls; the others are the same box.
        private static List<PieceSpec> RowPieces() => Pieces.All
            .Where(s => (s.Role == 'F' || s.Role == 'W') && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key))
            .GroupBy(s => (s.Role, s.W, s.H, s.AlongZ, s.Along))
            .Select(g => g.OrderBy(s => s.Key, System.StringComparer.Ordinal).First())
            .OrderBy(s => s.Role).ThenBy(s => s.W).ThenBy(s => s.Key, System.StringComparer.Ordinal).ToList();

        // A record for one of the game's with its canonical middle of the bottom at a place, its width along +x.
        private static void PieceLine(StringBuilder to, string id, PieceSpec piece, Vector3 at, float turn = 0f)
        {
            Pieces.ToObject(piece, new[] { at.x, at.y, at.z }, turn, out var pos, out double yaw);
            var rot = Quaternion.Euler(0f, (float)yaw, 0f);
            to.Append(to.Length > 0 ? "," : "").Append(RunaLine(id, piece.Key, piece.Key, new Vector3(pos[0], pos[1], pos[2]))
                .Replace("[0,0,0,1]", "[" + Numbers(rot.x, rot.y, rot.z, rot.w) + "]"));
        }

        // The canonical place and yaw of what a record has.
        private static (Vector3 At, float Yaw) PieceAt(MapItem record)
        {
            float yaw = new Quaternion(record.Rot[0], record.Rot[1], record.Rot[2], record.Rot[3]).eulerAngles.y;
            Pieces.FromObject(Pieces.Find(record.Key), record.Pos, yaw, out var at, out double was);
            return (RundPoint(at), (float)was);
        }

        // By hand into the slot: looks at its aim point from 6 m in front and presses.
        private IEnumerator PieceInto(ModPlayer p, string key, Slot slot, List<string> made, string what, bool turned = false)
        {
            var ready = new Outcome();
            yield return RundHold(p, key, ready);
            if (!ready.Ok) yield break;
            var aim = new Vector3((float)slot.Aims[0][0], (float)slot.Aims[0][1], (float)slot.Aims[0][2]);
            yield return WallView(p, aim, aim + new Vector3(0f, 5f, -7f));
            if (turned)
            {
                yield return Tap(p, ModFlyButton.Raise);
                yield return Wait(1f);
            }
            Check($"{what}: not red", RundOutline(p) != "red", $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            int before = made.Count;
            yield return WallPress(p, made, what);
            if (made.Count == before) yield break;
            var (at, yaw) = PieceAt(RunaItem(made[before]));
            float off = Flat2(at, RundPoint(slot.Pos)), round = Mathf.Abs(Mathf.DeltaAngle(yaw, (float)slot.Yaw + (turned ? 180f : 0f)));
            Check($"{what}: it went to the place" + (turned ? ", turned round" : ""), off < 0.05f && round < 1f, $"{off:F2} m off, {round:F0} degrees");
        }

        private IEnumerator PieceRows()
        {
            var p = Player(0);
            var rows = new[] { BrickWindow, YellowDoor, YellowFrame }.Select(Pieces.Find).ToList();
            Info($"[rund] walls: {rows.Count} rows: {string.Join(", ", rows.Select(s => Catalogue.Find(s.Key).Name))}");
            int number = 0;
            foreach (var piece in rows)
            {
                number++;
                string name = Catalogue.Find(piece.Key).Name;
                var flying = new Outcome();
                yield return RundFly(p, "rund pieces, " + name, flying);
                if (!flying.Ok) yield break;
                var records = new StringBuilder();
                var first = RundBare(_field + new Vector3(-(float)piece.Pitch, 0f, -10f));
                PieceLine(records, "walls-piece", piece, first);
                Check($"rund pieces, {name}: the first one is written", UseFile(WithRecords(RundBaseText(), records)));
                var got = new Outcome();
                yield return RunaWait(() => RundLive("walls-piece") != null, 30f, "the first " + name, got);
                if (!got.Ok) { Check($"rund pieces, {name}: the first one stands", false); continue; }
                yield return Wait(1f);
                var made = new List<string> { "walls-piece" };
                for (int i = 1; i <= 2; i++)
                {
                    var spot = first + Vector3.right * (float)(piece.Pitch * i);
                    var slot = WallSlot(piece.Key, spot);
                    Check($"rund pieces, {name}: there's a place for number {i + 1}", slot != null);
                    if (slot == null) break;
                    int had = made.Count;
                    yield return PieceInto(p, piece.Key, slot, made, $"rund pieces, {name} {i + 1}");
                    if (made.Count == had) break;
                }
                if (made.Count > 1)
                    Info($"[rund] walls: {name} bases " + string.Join(", ", made.Select(id => PieceAt(RunaItem(id)).At.y.ToString("F2"))));
                // The pictures are taken with an empty hand.
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.7f);
                var middle = first + Vector3.right * (float)piece.Pitch + Vector3.up * (float)(piece.H / 2);
                yield return WallView(p, middle, middle + new Vector3(3f, 3f, -(float)(piece.Pitch * 1.8)));
                yield return Shot("rund-walls-row-" + number);
                // Each joint from close up: a gap or a doubled post shows here.
                for (int j = 0; j + 1 < made.Count; j++)
                {
                    var joint = first + Vector3.right * (float)(piece.Pitch * (j + 0.5)) + Vector3.up * (float)(piece.H / 2);
                    float back = Mathf.Clamp((float)piece.H, 2.2f, 4.5f);
                    yield return WallView(p, joint, joint + new Vector3(back * 0.35f, back * 0.3f, -back));
                    yield return Shot($"rund-walls-joint-{number:00}-{j + 1}");
                    var a = RundLive(made[j]);
                    var b = RundLive(made[j + 1]);
                    if (a != null && b != null)
                        Info($"[rund] walls: {name} joint {j + 1}, box to box {Box(b.GameObject).min.x - Box(a.GameObject).max.x:F3} m");
                }
            }
        }

        // A fence on a 2 x 2 floor's edge starts at the corner, and one of ours closes what's left.
        private IEnumerator PieceEdge()
        {
            var p = Player(0);
            var fence = RowPieces().FirstOrDefault(s => s.Role == 'F' && s.W > 6.3 && s.W < 6.5);
            Check("rund pieces, the edge: the Build menu has a 6.4 m fence", fence != null);
            if (fence == null) yield break;
            var flying = new Outcome();
            yield return RundFly(p, "rund pieces, the edge", flying);
            if (!flying.Ok) yield break;
            var c = RundBare(_field + new Vector3(0f, 0f, -10f)) + Vector3.up * 0.3f;
            var records = new StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(records, "walls-edge-" + i, c + new Vector3(i % 2 * 4f - 2f, 0f, i / 2 * 4f - 2f));
            var ready = new Outcome();
            yield return RundPlant("rund pieces, the edge", records, ready);
            if (!ready.Ok) yield break;
            var made = new List<string>();
            var corner = c + new Vector3(-4f + (float)fence.Pitch / 2, 0f, -4f);
            var slot = WallSlot(fence.Key, corner);
            Check("rund pieces, the edge: a place starts at the corner", slot != null);
            if (slot == null) yield break;
            yield return PieceInto(p, fence.Key, slot, made, "rund pieces, the fence on the edge");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            float left = 8f - (float)fence.Pitch;
            var gap = WallSlot("rail", c + new Vector3(4f - left / 2, 0f, -4f));
            Check("rund pieces, the edge: our fence closes the gap", gap != null && Mathf.Abs(gap.Size[0] - left) < 0.05f,
                gap == null ? "no place" : $"{gap.Size[0]:F2} m, {left:F2} left");
            if (gap != null) yield return WallInto(p, "rail", gap, c, made, "rund pieces, our fence in the gap");
            yield return WallView(p, c + new Vector3(0f, 1f, -4f), c + new Vector3(3f, 6f, -14f));
            yield return Shot("rund-walls-edge");
        }
    }
}
