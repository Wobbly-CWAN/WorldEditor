// Run D, the extra checks of sections 7 and 8: the world ending, a death and a player leaving split
// screen while a building is in the hand, and the same while a wall is fine tuned. Each time the file keeps its bytes,
// everything stands where it was and nothing is left in the hand.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RundWorldEnds = 0, RundDies = 1, RundLeaves = 2;

        private IEnumerator RundLifeBuilding() => RundLife(7, false);

        private IEnumerator RundLifeTuning() => RundLife(8, true);

        private IEnumerator RundLife(int n, bool tuning)
        {
            bool all = true;
            foreach (int end in new[] { RundWorldEnds, RundDies, RundLeaves })
            {
                var done = new Outcome();
                string how = end == RundWorldEnds ? "the world is left" : end == RundDies ? "a death" : "a player leaving split screen";
                string what = $"rund {n}, {how} with {(tuning ? "a wall being fine tuned" : "a building in the hand")}";
                yield return Guard(what, RundOneEnd(end, tuning, what, done), 200f);
                all &= done.Ok;
                yield return DropJoinedPlayers();
                yield return Wait(2f);
            }
            _rundDone = all;
        }

        private IEnumerator RundOneEnd(int end, bool tuning, string what, Outcome result)
        {
            result.Ok = false;
            var at = new Outcome();
            yield return RundOpenGround(what, at);
            if (!at.Ok) yield break;
            var origin = _field + new Vector3(-8f, 0f, 24f);
            if (!RundLevel(what, ref origin, -4f, 8f, -6f, 6f, out float lowest, out float highest)) yield break;
            var first = new Vector3(origin.x, highest + 0.5f, origin.z);
            var middle = first + new Vector3(2f, 0f, 0f);
            float high = first.y + 16f;
            var lines = new StringBuilder();
            RundRoom(lines, "st-rundl", first, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) }, RundDeep(first.y, lowest));
            yield return RundPlant(what, lines, at);
            if (!at.Ok) yield break;
            var ids = RunaRecords().Select(r => r.Id).ToList();

            var p = Player(0);
            if (end == RundLeaves)
            {
                var players = new List<ModPlayer>();
                yield return RunbPlayers(2, OnGround(first + new Vector3(12f, 0f, -4f)), players);
                if (players.Count < 2) { Check($"{what}: two players fly", false, ViewportRects()); yield break; }
                p = players[1];
            }
            var was = RundPoses(ids);
            var bytes = RundBytes();
            int steps = Overlay.UndoCount(p);

            // ---- taken, and away from how it stood ----
            var ready = new Outcome();
            if (tuning)
            {
                var wall = RundLive("st-rundl-w2");
                if (wall == null) { Check($"{what}: the wall is there", false); yield break; }
                yield return RundChange(p, Box(wall.GameObject).center, middle, high, what, ready);
                if (!ready.Ok) yield break;
                yield return RundTune(p, FineTune.PositionLabel, what, ready);
                if (!ready.Ok) yield break;
                yield return RundArrows(p, new Vector2Int(0, 1), 10);
            }
            else
            {
                yield return RundTakeBuilding(p, "st-rundl-w1", middle, high, 8, what, ready);
                Check($"{what}: the building is in the hand", ready.Ok, ready.Detail);
                if (!ready.Ok) yield break;
                yield return RundAimBuilding(p, middle + new Vector3(8f, 0f, 0f));
            }

            // ---- the end ----
            if (end == RundWorldEnds)
            {
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check($"{what}: the world loads again", false, again.Detail); yield break; }
                yield return RunaField(at);
                if (!at.Ok) yield break;
            }
            else if (end == RundDies)
            {
                var pc = LocalPc();
                var old = pc.GetPlayerCharacter();
                int ends = BuildMode.Ends;
                old.Kill();
                var ended = new Outcome();
                yield return Until(() => BuildMode.Ends != ends, 5f, ended);
                Check($"{what}: Build Mode ends", ended.Ok, $"{BuildMode.LastEnd}");
                var back = new Outcome();
                Func<bool> alive = () => pc.GetPlayerCharacter() && pc.GetPlayerCharacter() != old && p.IsDead != true;
                yield return Until(alive, 15f, back);
                if (!back.Ok)
                {
                    pc.ClientRequestRespawn();
                    yield return Until(alive, 20f, back);
                }
                Check($"{what}: the character respawns", back.Ok);
                if (!back.Ok) yield break;
                yield return Wait(3f);
                yield return RunaField(at);
                if (!at.Ok) yield break;
            }
            else
            {
                var left = new Outcome();
                yield return DropLocalPlayer(left);
                Check($"{what}: the player is gone", left.Ok && LocalPcs().Count == 1, $"{LocalPcs().Count} players");
            }
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 40f, what + ": the parts");
            yield return Wait(3f);

            var now = BuildMode.SessionOf(Player(0));
            bool empty = now == null || now.Building.Move == null && now.Fine.Tune == null && BuildMode.HeldBy(Player(0)) == null;
            Check($"{what}: nothing is left in the hand", empty, Named(BuildMode.HeldBy(Player(0))));
            bool same = RundBytes().SequenceEqual(bytes);
            Check($"{what}: the file has the same bytes", same, $"{RundBytes().Length} against {bytes.Length}");
            if (end != RundWorldEnds && end != RundLeaves)
                Check($"{what}: the undo list is as long", Overlay.UndoCount(Player(0)) == steps, $"{Overlay.UndoCount(Player(0))} steps after {steps}");
            bool stands = RundStands(was, out var said);
            Check($"{what}: everything stands where it was", stands, said);
            result.Ok = empty && same && stands;
        }
    }
}
