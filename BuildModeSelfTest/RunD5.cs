// Run D, section 5: an upper floor and stairs. A house by the Build menu and A (four tiles in a
// row, a wall under the last, the real stairs over the middle two, the upper floor, a wall and a roof on it), the character
// walking up by the game's own movement input, and every step undone. Then the same walk up planted flights of 28 and 37
// degrees, and the three refusals on planted scenes.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        private Harmony _rundWalking;

        /// <summary>After any section: the walking input is nobody's again. RunD calls it too, for a section that was cut off.</summary>
        private void RundRestoreWalk()
        {
            _walker = null;
            _rundWalking?.UnpatchSelf();
            _rundWalking = null;
        }

        private IEnumerator RundUpstairs()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 5", at);
            if (!at.Ok) yield break;
            try
            {
                _rundWalking = new Harmony("cwan.buildmodeselftest.rundwalk");
                _rundWalking.Patch(AccessTools.Method(AccessTools.TypeByName("Rewired.Player"), "GetAxis", new[] { typeof(int) }),
                    postfix: new HarmonyMethod(typeof(SelfTest), nameof(Walk)));
                yield return RundStairsBuilt();
                yield return RundStairsPlanted(28f, 8f);
                yield return RundStairsPlanted(37f, 5.64f);
                yield return RundStairsRefused();
                _rundDone = true;
            }
            finally { RundRestoreWalk(); }
        }

        /// <summary>The planted scenes' own frame: along the world's axes, the floor tops clear of the highest ground of the row.</summary>
        private RundFrame RundRowFrame(int right = 14, int back = -2)
        {
            var p = OnGround(_field + (_rundBase != null ? new Vector3(-15f, 0f, 4f) : new Vector3(0f, 0f, 14f)));
            if (!RundLevel("rund: the planted row", ref p, -2f, right, back, 2f, out _, out float top)) return null;
            p.y = top + 0.5f;
            return new RundFrame { P = p, R = Vector3.right, F = Vector3.forward, Yaw = 0f };
        }

        private IEnumerator RundStairsBuilt()
        {
            var p = Player(0);
            var made = new RundFrame[1];
            var states = new List<byte[]> { RundBytes() };
            yield return RundFirstTile(p, "rund 5, the first tile", made);
            var h = made[0];
            if (h == null) yield break;
            states.Add(RundBytes());
            float high = h.P.y + 16f;
            var ids = new List<string>();

            // Cells 0 to 3 along R: one to start on, two for the stairs, one with a floor above.
            var parts = new List<(RundPart, string)>
            {
                (h.Tile(1, 0), "a tile more"), (h.Tile(2, 0), "a tile more"), (h.Tile(3, 0), "a tile more"),
                (h.Edge("wall", 14f, 0f, true), "the wall that carries the upper floor"),
                (new RundPart
                {
                    Key = "stairs", Pos = h.At(2f, 0f), Aim = h.At(4f, 0f, 4.25f / 4f), SizeX = 4f, SizeY = 4.25f, SizeZ = 8f,
                    Yaw = h.Yaw + 90f, Period = 360f, Either = true,
                }, "the stairs"),
                (new RundPart { Key = "floor", Pos = h.At(12f, 0f, 4.25f), Aim = h.At(12f, 0f, 4.25f), SizeX = 4f, SizeY = 0.25f, SizeZ = 4f, Yaw = h.Yaw, Period = 90f }, "the upper floor"),
                (h.Edge("wall", 14f, 0f, true), "the wall upstairs"),
                (new RundPart { Key = "roof", Pos = h.At(12f, 0f, 8.25f), Aim = h.At(12f, 0f, 9.75f), SizeX = 4f, SizeY = 3f, SizeZ = 4f, Yaw = h.Yaw, Period = 90f }, "the roof on top"),
            };
            var up = parts[6].Item1;
            up.Pos.y += 4.25f;
            up.Aim.y += 4.25f;
            foreach (var (part, name) in parts)
            {
                int had = ids.Count;
                // Seen from the side of the row, so that no other slot lies on the way.
                yield return RundBuild(p, part, part.Aim + h.F, high, ids, "rund 5, " + name);
                if (ids.Count == had) yield break;
                states.Add(RundBytes());
            }

            // ---- no floor over the stairs ----
            var ready = new Outcome();
            yield return RundHold(p, "floor", ready);
            if (ready.Ok)
            {
                var over = h.At(8f, 0f, 4.25f);
                yield return RundView(p, over, over + h.F, high);
                yield return RundRefused(p, "The stairs come up here.", "rund 5, a floor over the stairs");
            }
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return RundView(p, h.At(6f, 0f, 2f), h.At(6f, 4f, 2f), high);
            yield return Shot("rund-stairs-built");
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1.5f);

            // ---- the opening above is free: nothing between 7.5 m up and the stairs' own surface ----
            var wrong = new List<string>();
            foreach (float x in new[] { 2.6f, 4f, 5.5f, 7f, 8.3f, 9.5f })
                foreach (float z in new[] { -1.4f, 0f, 1.4f })
                {
                    float surface = Mathf.Min((x - 2f) / 6.5f, 1f) * 4.25f;
                    bool hit = Physics.Raycast(h.At(x, z, 7.5f), Vector3.down, out var found, 12f, ~0, QueryTriggerInteraction.Ignore);
                    float got = hit ? found.point.y - h.P.y : float.NaN;
                    if (!hit || got > surface + 0.35f || got < surface - 0.5f)
                        wrong.Add($"at {x},{z}: {(hit ? got.ToString("F2") + " (" + found.collider.name + ")" : "nothing")}, stairs there {surface:F2}");
                }
            var above = RunaRecords().Count(r => r.Key == "floor" && r.Pos != null && r.Pos[1] > h.P.y + 1f
                && Vector3.Dot(RundPoint(r.Pos) - h.P, h.R) < 10f);
            Check("rund 5: the opening above the stairs is free (18 rays from 7.5 m up meet the stairs first, and no floor record is over them)",
                wrong.Count == 0 && above == 0, $"{above} floor records above; {string.Join(" | ", wrong.Take(5).ToArray())}");
            RundSlopeIs(h.At(3f, 0f), h.At(7f, 0f), 33f, "rund 5, the stairs");

            yield return RundWalkUp(h, "rund 5, the stairs (33 degrees)", "33");

            // ---- back to building: every step undone, newest first ----
            var flying = new Outcome();
            yield return Begin(p, flying);
            if (!flying.Ok) yield break;
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(1f); }
            yield return RundView(p, h.At(6f, 0f, 2f), h.At(6f, 4f, 2f), high);
            for (int i = states.Count - 2; i >= 0; i--)
            {
                var want = states[i];
                yield return Tap(p, ModFlyButton.Undo);
                var same = new Outcome();
                yield return Until(() => RundBytes().SequenceEqual(want), 10f, same);
                Check($"rund 5: undo {states.Count - 1 - i} of {states.Count - 1} leaves the file as it was before that step", same.Ok,
                    $"{RunaRecords().Count} records, {RundBytes().Length} bytes against {want.Length}; '{RundTitle(p)}'");
                if (!same.Ok) yield break;
                yield return Wait(0.5f);
            }
            var built = RunaBuilt();
            yield return Wait(1f);
            Check("rund 5: after all the undoing nothing of the house stands", ids.All(id => !built.Has(id)),
                $"{ids.Count(id => built.Has(id))} shapes left");
        }

        /// <summary>How far apart over the ground (<see cref="Flat"/> gives a direction, of length 1).</summary>
        private static float RundAcross(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>The slope of what one would walk on between two places of the floor's height, by two rays from above.</summary>
        private void RundSlopeIs(Vector3 low, Vector3 high, float wanted, string what)
        {
            bool one = Physics.Raycast(low + Vector3.up * 7f, Vector3.down, out var a, 12f, ~0, QueryTriggerInteraction.Ignore);
            bool two = Physics.Raycast(high + Vector3.up * 7f, Vector3.down, out var b, 12f, ~0, QueryTriggerInteraction.Ignore);
            float angle = one && two ? Mathf.Atan2(Mathf.Abs(b.point.y - a.point.y), RundAcross(b.point - a.point)) * Mathf.Rad2Deg : -1f;
            Check($"{what}: what is walked on rises at {wanted:F0} degrees", one && two && Mathf.Abs(angle - wanted) <= 1.5f, $"{angle:F1} degrees by two rays");
        }

        /// <summary>
        /// A flight of another slope: ground floors, an upper floor with a wall at its far side, and garden steps from the upper
        /// floor's edge down to the lower floor.
        /// </summary>
        private IEnumerator RundStairsPlanted(float degrees, float run)
        {
            var p = Player(0);
            var h = RundRowFrame();
            if (h == null) yield break;
            var records = new StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(records, "rund5-ground" + i, h.At(4f * i, 0f));
            RundLine(records, "rund5-upper", "floor", h.At(12f, 0f, 4.25f), h.Yaw, 4f, 0.25f, 4f);
            RundLine(records, "rund5-end", "wall", h.At(14f, 0f, 4.25f), h.Yaw + 90f, 4f, 4f, 0.25f);
            // Steps go down from their pivot along their front: the pivot is the upper floor's edge, the front looks back.
            RundLine(records, "rund5-flight", "steps", h.At(10f, 0f, 4.25f), h.Yaw + 270f, 4f, 4.25f, run);
            var ready = new Outcome();
            yield return RundPlant($"rund 5, {degrees:F0} degrees", records, ready);
            if (!ready.Ok) yield break;
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1.5f);
            RundSlopeIs(h.At(10f - run * 0.8f, 0f), h.At(10f - run * 0.2f, 0f), degrees, $"rund 5, the planted {degrees:F0} degrees");
            yield return RundWalkUp(h, $"rund 5, {degrees:F0} degrees", degrees.ToString("F0"));
        }

        /// <summary>
        /// Three tries: stood up on the first cell, walked towards the upper floor's middle by the movement axis alone, and then
        /// left to stand there.
        /// </summary>
        private IEnumerator RundWalkUp(RundFrame h, string what, string label)
        {
            var pc = LocalPc();
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            var goal = h.At(12f, 0f, 4.25f);
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                yield return StandUp(pc, h.At(-1.2f, 0f), goal);
                var input = pc.GetPlayerControllerInputManager();
                var mapping = AccessTools.Property(AccessTools.TypeByName("Rewired.ReInput"), "mapping").GetValue(null, null);
                _vertical = (int)AccessTools.Method(mapping.GetType(), "GetActionId", new[] { typeof(string) }).Invoke(mapping, new object[] { "Vertical" });
                var start = pc.GetPlayerTransform().position;
                float highest = start.y, t0 = Time.realtimeSinceStartup;
                bool there = false;
                Face(0, goal);
                yield return Wait(0.5f);
                _walk = 1f;
                _walker = AccessTools.Method(input.GetType(), "GetRewiredPlayer").Invoke(input, null);
                while (!there && Time.realtimeSinceStartup - t0 < 15f)
                {
                    Face(0, goal);
                    yield return null;
                    var hips = pc.GetPlayerTransform().position;
                    highest = Mathf.Max(highest, hips.y);
                    there = RundAcross(goal - hips) < 1.2f && hips.y > goal.y + 0.4f;
                }
                _walker = null;
                yield return Wait(2f);
                var end = pc.GetPlayerTransform().position;
                bool under = Physics.RaycastAll(end, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(x => Mathf.Abs(x.point.y - goal.y) <= 0.1f);
                var off = end - goal;
                Check($"{what}, try {attempt}: walked up by the movement axis alone and stands on the upper floor",
                    there && start.y - h.P.y < 1.6f && end.y - goal.y > 0.3f && end.y - goal.y < 1.5f && under
                    && Mathf.Abs(Vector3.Dot(off, h.R)) <= 2.1f && Mathf.Abs(Vector3.Dot(off, h.F)) <= 2.1f,
                    $"hips started {start.y - h.P.y:F2} over the floor, highest {highest - h.P.y:F2}, ends {end.y - goal.y:F2} over the upper floor, "
                    + $"{Vector3.Dot(off, h.R):F2} along and {Vector3.Dot(off, h.F):F2} across from its middle, floor under {under}, {Time.realtimeSinceStartup - t0:F0} s");
                if (attempt == 1) yield return Shot("rund-stairs-walked-" + label);
            }
        }

        /// <summary>A floor of two cells over the place of the stairs, and a floor over a roof.</summary>
        private IEnumerator RundStairsRefused()
        {
            var p = Player(0);
            var h = RundRowFrame();
            if (h == null) yield break;
            float high = h.P.y + 16f;
            var flying = new Outcome();
            yield return Begin(p, flying);
            if (!flying.Ok) yield break;

            var records = new StringBuilder();
            RundFloorLine(records, "rund5-a", h.At(0f, 0f));
            RundFloorLine(records, "rund5-b", h.At(4f, 0f));
            RundLine(records, "rund5-over", "floor", h.At(2f, 0f, 4.25f), h.Yaw, 8f, 0.25f, 4f);
            var ready = new Outcome();
            yield return RundPlant("rund 5, a floor of two cells above", records, ready);
            if (ready.Ok)
            {
                yield return RundHold(p, "stairs", ready);
                if (ready.Ok)
                {
                    var aim = h.At(0f, 0f, 4.25f / 4f);
                    yield return RundView(p, aim, aim + h.F, high);
                    yield return RundRefused(p, "A floor is in the way up there.", "rund 5, stairs under a floor of two cells");
                }
            }

            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(1f); }
            records = new StringBuilder();
            RundFloorLine(records, "rund5-c", h.At(0f, 0f));
            RundLine(records, "rund5-wall", "wall", h.At(0f, 2f), h.Yaw, 4f, 4f, 0.25f);
            RundLine(records, "rund5-roof", "roof", h.At(0f, 0f, 4f), h.Yaw, 4f, 3f, 4f);
            yield return RundPlant("rund 5, a roof", records, ready);
            if (ready.Ok)
            {
                yield return RundHold(p, "floor", ready);
                if (ready.Ok)
                {
                    var aim = h.At(0f, 0f, 4.25f);
                    yield return RundView(p, aim, aim - h.F, high);
                    yield return RundRefused(p, "A roof is in the way. Take it off first.", "rund 5, a floor over a roof");
                }
            }
        }
    }
}
