// Run C, section 9: everything that floats, settled on the sea, with
// its height and depth; one carried from land to water and back with build mode; and a boat on the island's own inland
// water, the pond beside the field.
using System;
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
        private int _runcBoatParts;

        private IEnumerator RuncBoats()
        {
            _runcBoatParts = 0;
            yield return RuncOnTheSea();
            if (_catStop != null) yield break;
            yield return RuncCarried();
            if (_catStop != null) yield break;
            yield return RuncOnPond();
            _runcDone = _runcBoatParts == 3 && _catStop == null;
        }

        /// <summary>After it has settled: how high it floats, and how far from its spot. Its pictures are from the side.</summary>
        private IEnumerator RuncRestsAt(RuncCar car, float surface, string where, bool mustStay)
        {
            float t0 = Time.realtimeSinceStartup;
            yield return RuncRested(car.Object, 10f);
            yield return Wait(3f);
            while (Time.realtimeSinceStartup - t0 < RuncAtSpot) yield return null;
            if (!car.Object.IsValid) { Check($"runc boats: the {car.Name} is still there {where}", false); yield break; }
            var go = car.Object.GameObject;
            var at = go.transform.position;
            var box = Box(go);
            float off = Vector3.Distance(at, car.Spot), speed = go.GetComponent<Rigidbody>()?.velocity.magnitude ?? 0f;
            Info($"[runc] boat {car.Name} {where}: water {surface:F2}, pivot {at.y - surface:F2} above it, bottom {surface - box.min.y:F2} under it,"
                + $" top {box.max.y - surface:F2} over it; {off:F2} m from its spot ({at.y - car.Spot.y:F2} in height), up {go.transform.up.y:F2},"
                + $" {speed:F2} m/s, away {Overlay.AwayFromSpot(car.Id)}");
            if (mustStay) Check($"runc boats: the {car.Name} settles at its spot {where}", !Overlay.AwayFromSpot(car.Id) && go.transform.up.y > 0.7f, $"{off:F2} m, up {go.transform.up.y:F2}");
            else if (Overlay.AwayFromSpot(car.Id)) _runcNotes.Add($"{car.Name} {where} reads as away after settling, {off:F2} m from its spot");
            RuncCount("boats " + where, car, 1);
            yield return RuncSide($"runc-boat-{where.Replace(' ', '-')}-{car.Name.Replace(' ', '-')}", go, go.transform.right);
            RuncSafe(car.Name + " " + where);
        }

        private IEnumerator RuncOnTheSea()
        {
            var floating = Catalogue.All.Where(c => c.Id == Catalogue.Game).SelectMany(c => c.Items)
                .Where(i => i.Kind == 'V' && !i.Looks && i.Floats && Catalogue.MayBeMade(i.Key)).Select(i => i.Name).ToList();
            Check("runc boats: 15 vehicles float", floating.Count == 15, $"{floating.Count}: {string.Join(", ", floating.ToArray())}");
            var at = new Outcome();
            var water = new List<Vector3>();
            yield return RuncShore(at, water);
            if (!at.Ok) yield break;
            // Farther out than where the water gets deep, so the big ones are clear of the shore.
            var spot = water[0] - Forward(Shores[0].z) * 30f;   // the yachts are long
            int tried = 0;
            foreach (var name in floating)
            {
                if (_catStop != null) yield break;
                yield return RunbEmpty();
                var got = new List<RuncCar>();
                yield return RuncPut(name, spot, Shores[0].z + 180f, true, got);
                if (got[0] == null) continue;
                yield return RuncRestsAt(got[0], SeaRules.Sea, "on the sea", name == "Speedboat" || name == "Sea Plane");
                tried++;
            }
            Check("runc boats: every one that floats was put on the sea", tried == floating.Count, $"{tried} of {floating.Count}");
            _runcBoatParts++;
        }

        private IEnumerator RuncCarried()
        {
            var at = new Outcome();
            var water = new List<Vector3>();
            yield return RuncShore(at, water);
            if (!at.Ok) yield break;
            var shore = Shores[0];
            var edge = new Vector3(shore.x, SeaRules.Sea, shore.y);
            var land = OnGround(new Vector3(shore.x, 30f, shore.y) + Forward(shore.z) * 10f);
            var wet = Vector3.Distance(edge, water[0]) < 35f ? water[0] : edge - Forward(shore.z) * 20f;
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            yield return FlyTo(p, (land + wet) / 2f + Vector3.up * 10f, 12f);
            yield return LookAt(p, land);
            var ids = RunaIds();
            BuildMode.Take(p, Item("Speedboat").Key);
            yield return RunaWait(() => BuildMode.HeldBy(p) is ModWorldObject h && h.IsHeld, 25f, "a Speedboat in the hand");
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("runc boats: a Speedboat is carried", false, NotifyText(LocalPc(), "Upper center")); yield break; }
            int step = 0;
            foreach (var (where, target) in new[] { ("land", land), ("water", wet), ("land", land), ("water", wet) })
            {
                yield return LookAt(p, target);
                yield return Wait(1f);
                if (!held.IsValid || BuildMode.HeldBy(p) != held) { Check("runc boats: it stays in the hand", false); yield break; }
                var pos = held.GameObject.transform.position;
                float bottom = pos.y + held.LocalBox.min.y;
                bool right = where == "water" ? Mathf.Abs(pos.y - SeaRules.Sea) < 0.1f && Overlay.FloatLevel(held, pos) != null
                    : Overlay.FloatLevel(held, pos) == null && Mathf.Abs(bottom - (Ground(pos.x, pos.z)?.y ?? float.MaxValue)) < 1.5f;
                Check($"runc boats, carried to {where} ({++step} of 4): it's {(where == "water" ? "at the water's height" : "on the ground")}", right,
                    $"at {pos:F2}, bottom {bottom:F2}, water {Overlay.FloatLevel(held, pos)?.ToString("F2") ?? "none"}, ground {Ground(pos.x, pos.z)?.y ?? 0f:F2}");
                if (step <= 2) yield return Shot($"runc-carry-{where}");
            }
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1f);
            var added = RunaIds().Where(i => !ids.Contains(i)).ToList();
            var o = added.Count == 1 ? RuncLive(added[0]) : null;
            Check("runc boats: put down from the hand on the water, with one record", o != null, $"{added.Count} new; '{NotifyText(LocalPc(), "Upper center")}'");
            if (o == null) yield break;
            var car = new RuncCar { Object = o, Id = added[0], Key = o.Origin.PrefabId, Name = "Speedboat", GoName = o.GameObject.name, Spot = RuncPos(RunaItem(added[0])), Last = o.GameObject.transform.position };
            yield return RuncRestsAt(car, SeaRules.Sea, "from the hand", true);
            _runcBoatParts++;
        }

        /// <summary>The box round the colliders of one of the game's waters; null without any.</summary>
        private static Bounds? RuncWaterBox(Water water)
        {
            var colliders = water.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return null;
            var box = colliders[0].bounds;
            foreach (var c in colliders.Skip(1)) box.Encapsulate(c.bounds);
            return box;
        }

        private IEnumerator RuncOnPond()
        {
            const string what = "pond";
            var at = new Outcome();
            yield return RuncField(at);
            if (!at.Ok) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            var all = UnityEngine.Object.FindObjectsOfType<Water>()
                .Select(w => (water: w, box: RuncWaterBox(w))).Where(w => w.box != null)
                .Select(w => (w.water, box: w.box.Value)).OrderBy(w => Flat2(w.box.center, _field)).ToList();
            var (water, bounds) = all.FirstOrDefault(w => Flat2(w.box.center, _field) <= 80f && w.box.size.x >= 8f && w.box.size.z >= 8f);
            if (water == null)
                foreach (var w in all.Where(w => Flat2(w.box.center, _field) <= 150f))
                    Info($"[runc] water '{w.water.name}': middle {w.box.center:F1}, {w.box.size.x:F0} x {w.box.size.z:F0} m, deep {w.water.IsDeep()}");
            var anchor = water == null ? null : water.GetWaterAnchorTransform();
            Check($"runc boats: the {what} has water", anchor != null, $"a water of 8 x 8 m within 80 m of {_field:F0}");
            if (anchor == null) yield break;
            float surface = anchor.position.y;
            Info($"[runc] {what}: '{water.name}', deep {water.IsDeep()}, surface {surface:F2}, {bounds.size.x:F0} x {bounds.size.z:F0} m, middle {bounds.center:F1}");

            // The first place on it with room for a boat over the surface.
            var spot = bounds.center;
            foreach (var shift in new[] { Vector3.zero, new Vector3(0.25f, 0f, 0f), new Vector3(-0.25f, 0f, 0f), new Vector3(0f, 0f, 0.25f), new Vector3(0f, 0f, -0.25f) })
            {
                var candidate = bounds.center + Vector3.Scale(shift, bounds.size);
                if (Physics.CheckBox(new Vector3(candidate.x, surface + 1.2f, candidate.z), new Vector3(2f, 0.9f, 3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                spot = candidate;
                break;
            }
            spot.y = surface - 0.5f;
            var got = new List<RuncCar>();
            yield return RuncPut("Speedboat", spot, 0f, true, got);
            var car = got[0];
            if (car == null) yield break;
            float? level = car.Object.IsValid ? Overlay.FloatLevel(car.Object, spot) : null;
            Check($"runc boats: on the {what} the water's height is known", level is float l && Mathf.Abs(l - surface) < 0.1f,
                $"{level?.ToString("F2") ?? "none"} for {surface:F2}, deep {water.IsDeep()}");
            yield return RuncRestsAt(car, surface, "on the " + what, true);
            _runcBoatParts++;
        }
    }
}
