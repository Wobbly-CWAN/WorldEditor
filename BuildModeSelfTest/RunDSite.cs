// Run D's site at sea: 35 decks of our own, seven by five, the same place every time, for sections
// 7, 9, 10 and 11. They are records in the file (ids st-site-N), so RundClear takes them away at the section's end. Also what
// the sections on it share: who is alive, what is inside what, and the longest frames (T6).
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
        private static readonly Vector3 RundSite0 = new Vector3(1320f, 8f, -460f);
        private const string RundSiteIds = "st-site-";

        private string _rundBase;   // the file with the decks, while a section is on the site
        private bool _rundSea;      // the section that runs goes to the site
        private Vector3 _rundStand = new Vector3(0f, 0f, -16f);   // where the character stands on it

        /// <summary>The records that aren't the site's decks.</summary>
        private List<string> RundOwnIds() => RunaRecords().Select(r => r.Id).Where(i => !i.StartsWith(RundSiteIds, StringComparison.Ordinal)).ToList();

        private string RundBaseText() => _rundBase ?? RundEmpty();

        /// <summary>The character there and alive: a death at sea must not stop what follows.</summary>
        private IEnumerator RundAlive(string tag)
        {
            var got = new Outcome();
            yield return Until(() => HasCharacter(LocalPc()) && Player(0)?.IsDead != true && !LocalPc().GetPlayerCharacter().IsDead(), 60f, got);
            if (!got.Ok) Check($"{tag}: the character is alive again", false, "not after 60 s");
        }

        private static StringBuilder RundSiteRecords()
        {
            var colour = (string)Inside(ShapesMember("Find", "deck"), "Colour");
            var lines = new StringBuilder();
            int n = 0;
            for (int i = -3; i <= 3; i++)
                for (int j = -2; j <= 2; j++)
                {
                    var at = RundSite0 + new Vector3(8f * i, 0f, 8f * j);
                    if (lines.Length > 0) lines.Append(',');
                    lines.Append("{\"id\":\"").Append(RundSiteIds).Append(n++).Append("\",\"kind\":\"shape\",\"key\":\"deck\",\"name\":\"")
                        .Append(Overlay.ShapeName("deck")).Append("\",\"pos\":[").Append(Numbers(at.x, at.y, at.z))
                        .Append("],\"rot\":[0,0,0,1],\"size\":[").Append(Numbers(8f, 0.5f, 8f)).Append("],\"colour\":\"").Append(colour).Append("\"}");
                }
            return lines;
        }

        /// <summary>The decks built, the character on them at <see cref="_rundStand"/> from the middle, in Build Mode.</summary>
        private IEnumerator RundSeaGround(string tag, Outcome result)
        {
            result.Ok = false;
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            _rundBase = null;
            yield return RundAlive(tag);
            var reached = new Outcome();
            // A box of our own beside the site, to stand on while the decks are made.
            yield return SeaGo(RundSite0 + new Vector3(-32f, 0f, 0f), true, reached);
            if (!reached.Ok) { Check($"{tag}: the site at sea is reached", false, reached.Detail); yield break; }
            UseFile(RundEmpty());
            yield return Wait(2f);
            bool free = SeaFree(RundSite0, 0f, -28f, 28f, -20f, 20f);
            if (!free) { Check($"{tag}: the site at sea is open water with nothing on it", false, $"{RundSite0:F0}"); yield break; }
            UseFile(WithRecords(RundEmpty(), RundSiteRecords()));
            var ids = RunaRecords().Select(r => r.Id).ToList();
            var built = RunaBuilt();
            yield return RunaWait(() => ids.All(built.Has), 40f, "the site's decks");
            yield return Wait(1f);
            if (ids.Count != 35 || !ids.All(built.Has)) { Check($"{tag}: the 35 decks stand", false, $"{ids.Count(built.Has)} of {ids.Count}"); yield break; }
            var top = Ground(RundSite0.x, RundSite0.z);
            if (top == null || Mathf.Abs(top.Value.y - RundSite0.y) > 0.5f)
            {
                Check($"{tag}: the test sees the decks as ground", false, $"{top?.y:F2} against {RundSite0.y:F2}, mask 0x{_mask:x}");
                yield break;
            }
            _rundBase = FileText();
            _field = RundSite0;
            var stand = RundSite0 + _rundStand;
            yield return StandUp(LocalPc(), stand, stand + Vector3.forward);
            var begun = new Outcome();
            yield return Begin(p, begun);
            result.Ok = begun.Ok && p.IsDead != true;
            Check($"{tag}: it starts on the decks at sea, in Build Mode, the character alive", result.Ok, RundWhy(p));
        }

        /// <summary>After a section: nobody seated, the raw cars gone, everybody onto land before the decks go.</summary>
        private IEnumerator RundLeaveSite(int n)
        {
            foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            yield return DropJoinedPlayers();
            RundDestroyQuiet("sea");
            yield return RundAlive($"rund {n}");
            if (_rundBase != null)
            {
                BuildMode.CameraOf(Player(0))?.Stop();
                KitProbe.Window(Player(0))?.Close();
                yield return Guard($"rund {n}: onto land", RunaField(new Outcome()), 120f);
                _rundBase = null;
            }
            foreach (var perch in _perches)
                if (perch != null) UnityEngine.Object.Destroy(perch);
            _perches.Clear();
        }

        /// <summary>
        /// The raw things of this run gone without a bang: a car's own destroy plays its explosion, which takes health off
        /// every car near it (it blew up the house's car in an earlier run).
        /// </summary>
        private void RundDestroyQuiet(string tag)
        {
            _rawRound++;
            foreach (var nb in _spawnedRaw)
                Safely(tag, () =>
                {
                    if (nb == null) return;
                    var vehicle = nb.GetComponent<PlayerVehicle>();
                    if (vehicle != null) vehicle.EvacuateAll();
                    nb.gameObject.SetActive(false);
                    if (nb.networkObject != null) nb.networkObject.Destroy();
                });
            _spawnedRaw.Clear();
        }

        // ------------------------------------------------------------------ what is inside what

        /// <summary>
        /// How deep the thing's colliders are in any of the parts, in metres. <paramref name="blind"/> counts pairs that can't
        /// be asked (two hollow meshes).
        /// </summary>
        private static float RundSunk(GameObject who, IEnumerable<string> parts, out int blind)
        {
            blind = 0;
            float most = 0f;
            var mine = who.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled).ToList();
            foreach (var id in parts)
            {
                var part = RundLive(id);
                if (part == null) continue;
                foreach (var b in part.GameObject.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled))
                    foreach (var a in mine)
                    {
                        if (!a.bounds.Intersects(b.bounds)) continue;
                        if (a is MeshCollider am && !am.convex && b is MeshCollider bm && !bm.convex) { blind++; continue; }
                        if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation,
                                out _, out float d))
                            most = Mathf.Max(most, d);
                    }
            }
            return most;
        }

        // ------------------------------------------------------------------ T6: the longest frames

        // Each frame with the collections that ran in it and the seconds since the watch began.
        private readonly List<(float ms, string step, int gc, float at, ModCost.Sums mod)> _rundFrames =
            new List<(float, string, int, float, ModCost.Sums)>();
        private Coroutine _rundFraming;
        private string _rundStep = "";

        private void RundFramesStart(string step)
        {
            if (_rundFraming != null) StopCoroutine(_rundFraming);
            _rundFrames.Clear();
            _rundStep = step;
            _rundFraming = StartCoroutine(RundFrameWatch());
        }

        private IEnumerator RundFrameWatch()
        {
            float began = Time.realtimeSinceStartup;
            while (true)
            {
                var step = _rundStep;
                int had = GC.CollectionCount(0);
                yield return null;
                // A frame's length is told in the one after it.
                _rundFrames.Add((Time.unscaledDeltaTime * 1000f, step, GC.CollectionCount(0) - had, Time.realtimeSinceStartup - began, ModCost.Take()));
            }
        }

        /// <summary>One line a step, in the order they came: how long its frames were and the mod's most in any one of them.</summary>
        private void RundFrameSteps(string tag)
        {
            foreach (var step in _rundFrames.GroupBy(f => f.step))
            {
                var ms = step.Select(f => f.ms).OrderBy(x => x).ToList();
                Info($"[rund] frames by step, {tag}, {step.Key}: {ms.Count} frames, middle {ms[ms.Count / 2]:F1} ms, longest {ms[ms.Count - 1]:F1} ms; "
                    + $"the mod's largest in one frame: build {step.Max(f => f.mod.BuildMs):F1} ms, move {step.Max(f => f.mod.MoveMs):F1} ms (move is inside build)");
            }
        }

        private void RundFramesStop(string tag)
        {
            if (_rundFraming == null) return;
            StopCoroutine(_rundFraming);
            _rundFraming = null;
            Info($"[rund] long frames, {tag}: {_rundFrames.Count} frames, the five longest: "
                + string.Join(", ", _rundFrames.OrderByDescending(f => f.ms).Take(5).Select(f => $"{f.ms:F0} ms ({f.step}, at {f.at:F1} s, {f.gc} collections"
                    + (ModCost.Active ? "; the mod's ms, parts overlap: " + ModCost.Text(f.mod) : "") + ")").ToArray()));
        }
    }
}
