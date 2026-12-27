// Run D, section 3: choosing a place. RB and LB go through the free edges of two planted
// tiles, the one they share included; a slow sweep of the view must not flicker between slots; and the reasons a place is refused are read off the
// hint bar: a wall with no tile, a wall where one is, and a mission's place.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private IEnumerator RundChoosing()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 3", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var top = OnGround(_field + new Vector3(0f, 0f, 14f)) + Vector3.up * 0.5f;
            var tiles = new System.Text.StringBuilder();
            RundFloorLine(tiles, "st-rund3-a", top);
            RundFloorLine(tiles, "st-rund3-b", top + Vector3.right * 4f);
            yield return RundPlant("rund 3", tiles, at);
            if (!at.Ok) yield break;
            // Seven edges: the two ends, the long sides, and the one between the tiles.
            var edges = new[]
            {
                top + new Vector3(-2f, 0f, 0f), top + new Vector3(6f, 0f, 0f), top + new Vector3(0f, 0f, -2f),
                top + new Vector3(4f, 0f, -2f), top + new Vector3(0f, 0f, 2f), top + new Vector3(4f, 0f, 2f),
                top + new Vector3(2f, 0f, 0f),
            };
            var ready = new Outcome();
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;

            // ---- RB through all of them and back: looking along the house, all seven are within reach of the view ----
            var eye = top + new Vector3(-9f, 1f, 0f);
            yield return FlyTo(p, eye + Vector3.up * 9f);
            yield return FlyTo(p, eye);
            yield return LookAt(p, top + new Vector3(2f, 1f, 0f));
            yield return Wait(2f);
            var seen = new List<int> { RundEdgeHeld(p, edges, 0.01f) };
            for (int i = 0; i < edges.Length; i++)
            {
                yield return Tap(p, ModFlyButton.TurnRight);
                yield return Wait(1.5f);
                seen.Add(RundEdgeHeld(p, edges, 0.01f));
            }
            var all = seen.Take(edges.Length).ToList();
            Check("rund 3: seven presses of RB show each of the seven free edges once and come back",
                all.All(i => i >= 0) && all.Distinct().Count() == edges.Length && seen[edges.Length] == seen[0],
                "edges " + string.Join(" ", seen.Select(i => i.ToString()).ToArray()));
            var back = new List<int>();
            for (int i = 0; i < edges.Length; i++)
            {
                yield return Tap(p, ModFlyButton.TurnLeft);
                yield return Wait(1.5f);
                back.Add(RundEdgeHeld(p, edges, 0.01f));
            }
            var wanted = seen.Take(edges.Length).Reverse().ToList();
            Check("rund 3: seven presses of LB go the same way back", all.All(i => i >= 0) && back.SequenceEqual(wanted),
                "edges " + string.Join(" ", back.Select(i => i.ToString()).ToArray()) + ", wanted " + string.Join(" ", wanted.Select(i => i.ToString()).ToArray()));

            // ---- 20 s of slow aiming, one way: a slot that was left doesn't come back within a second ----
            var from = top + new Vector3(2f, 5f, -10f);
            yield return FlyTo(p, from + Vector3.up * 6f);
            yield return FlyTo(p, from);
            var start = top + new Vector3(-5f, 1f, 0f);
            var end = top + new Vector3(9f, 1f, 0f);
            yield return LookAt(p, start);
            yield return Wait(1.5f);
            var eyes = CameraAt(p);
            float turn = Mathf.DeltaAngle(Yaw(start - eyes), Yaw(end - eyes));
            var left = new Dictionary<int, float>();
            var flicker = new List<string>();
            int shown = -1, changes = 0;
            float t0 = Time.realtimeSinceStartup, last = t0;
            while (Time.realtimeSinceStartup - t0 < 20f)
            {
                float now = Time.realtimeSinceStartup;
                KitProbe.FlyMove(p, Vector3.zero, new Vector2(turn * (now - last) / 20f / 5f, 0f));
                last = now;
                yield return null;
                int chosen = RundEdgeHeld(p, edges, 0.5f);   // the part eases over: between two places it counts for neither
                if (chosen < 0 || chosen == shown) continue;
                if (shown >= 0)
                {
                    changes++;
                    left[shown] = now;
                    if (left.TryGetValue(chosen, out float went) && now - went < 1f) flicker.Add($"edge {chosen} after {now - went:F2} s");
                }
                shown = chosen;
            }
            var looking = BuildMode.CameraOf(p).Aim.direction;
            Info($"[rund 3] slow aiming: the slot changed {changes} times while the view turned {turn:F0} degrees");
            Check("rund 3: over 20 s of slow aiming no slot that was left comes back within 1 s",
                changes >= 2 && flicker.Count == 0 && Mathf.Abs(Mathf.DeltaAngle(Yaw(looking), Yaw(end - eyes))) < 5f,
                $"{changes} changes, {flicker.Count} came back ({string.Join("; ", flicker.Take(5).ToArray())}), view ended {Mathf.DeltaAngle(Yaw(looking), Yaw(end - eyes)):F1} degrees off");

            // ---- a wall with no tile anywhere near ----
            var open = OnGround(_field + new Vector3(0f, 0f, -35f));
            yield return FlyTo(p, new Vector3(open.x, top.y + 10f, open.z + 8f));
            yield return FlyTo(p, open + new Vector3(0f, 4f, 7f));
            yield return LookAt(p, open);
            var alone = RunaIds();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var made = RunaIds().Where(i => !alone.Contains(i)).ToList();
            Check("rund 3, a wall without a tile is put down on the ground", made.Count == 1 && RunaItem(made[0])?.Key == "wall",
                $"{made.Count} new records; '{RundWhy(p)}'");

            // ---- a wall where a wall is ----
            tiles = new System.Text.StringBuilder();
            RundFloorLine(tiles, "st-rund3-a", top);
            RundLine(tiles, "st-rund3-w", "wall", top + Vector3.back * 2f, 0f, 4f, 4f, 0.25f);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return RundPlant("rund 3, taken", tiles, at);
            if (!at.Ok) yield break;
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return RundView(p, top + new Vector3(0f, 1f, -2f), top, top.y + 10f);
            yield return RundRefused(p, "There's one here already.", "rund 3, a wall where one is");
            yield return Shot("rund-outline-red");

            // ---- a mission's place: a tile with its front edge on it ----
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            BuildMode.CameraOf(p)?.Stop();
            UseFile(RundEmpty());
            var reached = new Outcome();
            yield return Travel(SpotAt.x, SpotAt.z - 14f, () => Ground(SpotAt.x, SpotAt.z - 14f), reached);
            if (!reached.Ok) { Check("rund 3: the mission's place is reached", false, reached.Detail); yield break; }
            yield return OverField(OnGround(SpotAt + new Vector3(0f, 0f, -14f)), at);
            if (!at.Ok) yield break;
            tiles = new System.Text.StringBuilder();
            RundFloorLine(tiles, "st-rund3-m", SpotAt + Vector3.back * 2f);
            yield return RundPlant("rund 3, the mission place", tiles, at);
            if (!at.Ok) yield break;
            yield return RundHold(p, "wall", ready);
            if (!ready.Ok) yield break;
            yield return RundView(p, SpotAt + Vector3.up, SpotAt + Vector3.back * 2f, SpotAt.y + 12f);
            yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, SpotAt) < 0.01f, 5f, at);
            Check("rund 3: the wall goes to the edge on the mission's place", at.Ok,
                BuildMode.HeldBy(p) is ModWorldObject w ? $"{Vector3.Distance(w.GameObject.transform.position, SpotAt):F3} m off" : "nothing held");
            yield return RundRefused(p, "A mission happens here. Put it somewhere else.", "rund 3, a mission's place");
            _rundDone = true;
        }

        /// <summary>Which of these places the part in the hand stands at, -1 for none.</summary>
        private static int RundEdgeHeld(ModPlayer p, Vector3[] edges, float within)
        {
            var held = BuildMode.HeldBy(p);
            if (held == null) return -1;
            var at = held.GameObject.transform.position;
            for (int i = 0; i < edges.Length; i++)
                if (Vector3.Distance(at, edges[i]) <= within) return i;
            return -1;
        }
    }
}
