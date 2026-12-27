// Run C, section 11: what Run B2 failed on or didn't reach. By hand through build mode: a present, a bed at night, the
// windmill (and that it stands on the ground), a golf hole with undo and redo, Sewer Museum 2; and a balloon with a player
// standing in its basket.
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
        private const string RuncMuseum = "a58f6c0d0c434ef4e8fc905119be4d6e";   // Sewer Museum 2
        private int _runcLeft;

        private IEnumerator RuncLeftovers()
        {
            _runcLeft = 0;
            foreach (var part in new Func<IEnumerator>[]
                { () => RuncByHand(SbPresent), RuncBedAtNight, RuncWindmill, () => RuncByHand(SbGolf), RuncBigMuseum, RuncBasket })
            {
                var at = new Outcome();
                yield return RuncField(at);
                if (!at.Ok) yield break;
                yield return part();
                var p = Player(0);
                KitProbe.Window(p)?.Close();
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                RuncSafe("a leftover of B2");
                if (_catStop != null) yield break;
                yield return DropJoinedPlayers();
            }
            _runcDone = _runcLeft == 6;
        }

        /// <summary>Put down, picked up, cancelled, moved, "Another one", deleted from its window, undone and redone.</summary>
        private IEnumerator RuncByHand(string id)
        {
            var item = SbItem(id);
            if (item == null) yield break;
            yield return SbOne(item);
            _runcLeft++;
        }

        private IEnumerator RuncBedAtNight()
        {
            var bed = SbItem(SbBed);
            if (bed == null) yield break;
            var p = Player(0);
            yield return SbTake(p, bed);
            var o = BuildMode.HeldBy(p);
            if (o == null) yield break;
            yield return SbPut(p, OnGround(_field + new Vector3(0f, 0f, 6f)), bed.Name);
            yield return Wait(1.5f);
            if (!o.IsValid || o.IsHeld) { Check("runc left: the bed stands", false, $"valid {o.IsValid}"); yield break; }
            yield return SbUse(o, bed);
            _runcLeft++;
        }

        private IEnumerator RuncWindmill()
        {
            var mill = SbItem(SbWindmill);
            if (mill == null) yield break;
            var p = Player(0);
            var spot = OnGround(_field + new Vector3(0f, 0f, 27f));
            yield return SbTake(p, mill);
            var o = BuildMode.HeldBy(p);
            if (o == null) yield break;
            yield return SbPut(p, spot, mill.Name);
            yield return Wait(1.5f);
            if (!o.IsValid || o.IsHeld) { Check("runc left: the windmill stands", false, $"valid {o.IsValid}"); yield break; }

            var shown = o.GameObject.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && r.bounds.size != Vector3.zero && (ModInterop.As<MeshRenderer>(r) != null || ModInterop.As<SkinnedMeshRenderer>(r) != null))
                .ToList();
            // The tower only: the turning blades' box reaches far under the ground.
            var tower = shown.FirstOrDefault(r => r.gameObject.name == "WindMill");
            Check("runc left: the windmill's tower is found", tower != null, string.Join(", ", shown.Select(r => r.gameObject.name).ToArray()));
            float low = tower != null ? tower.bounds.min.y : float.MaxValue;
            var box = Box(o.GameObject);
            float ground = SbHighest(new Vector3(box.center.x, spot.y, box.center.z), Mathf.Min(8f, box.extents.x), Mathf.Min(8f, box.extents.z));
            Check("runc left: what's shown of the windmill touches the ground within 0.3 m", Mathf.Abs(low - ground) <= 0.3f,
                $"shown from {low:F2}, the ground {ground:F2}, its colliders from {box.min.y:F2}, {shown.Count} renderers");
            yield return FlyTo(p, new Vector3(spot.x + 22f, spot.y + 6f, spot.z - 22f), 20f);
            yield return LookAt(p, spot + Vector3.up * 8f);
            yield return Shot("runc-left-windmill");

            yield return FlyTo(p, _field + Vector3.up * 3f, 20f);
            yield return SbPress(p, o, ModFlyButton.Use);
            Check("runc left: the windmill is picked up", BuildMode.HeldBy(p) == o, $"held {Named(BuildMode.HeldBy(p))}");
            if (BuildMode.HeldBy(p) == o)
            {
                yield return Tap(p, ModFlyButton.Back);
                yield return RunaWait(() => !o.IsHeld, 10f, "the windmill to be back after cancel");
            }
            _runcLeft++;
        }

        private IEnumerator RuncBigMuseum()
        {
            var item = SbItem(RuncMuseum);
            if (item == null) yield break;
            var p = Player(0);
            var e = new LoopEntry { Item = item };
            var spot = OnGround(_field + new Vector3(0f, 0f, Mathf.Min(90f, 10f + item.Size / 2f)));
            yield return LoopSpawn(e, spot);
            Check("runc left: Sewer Museum 2 is put down, at another place when the first is taken", e.Status == "ok", $"{e.Status}: {e.Detail}");
            if (e.Status != "ok" || e.Object == null) yield break;
            var box = Box(e.Object.GameObject);
            yield return FlyTo(p, box.center + new Vector3(0f, box.extents.y + 20f, -box.extents.z - 40f), 30f);
            yield return LookAt(p, box.center);
            yield return Shot("runc-left-museum");
            Check("runc left: and it's deleted", Overlay.Delete(e.Object));
            yield return Wait(1f);
            _runcLeft++;
        }

        /// <summary>A player standing in a balloon's basket: nothing may take it from under them; stepped out, all of it works.</summary>
        private IEnumerator RuncBasket()
        {
            var got = new List<RuncCar>();
            yield return RuncPut("Hot Air Balloon 1", OnGround(_field + new Vector3(0f, 0f, 12f)), 0f, false, got);
            var car = got[0];
            if (car == null) yield break;
            var players = new List<ModPlayer>();
            yield return RunbPlayers(2, _field, players);
            if (players.Count < 2) yield break;
            var p = players[0];
            var pc2 = LocalPcs()[1];
            string line = RunaRecord(car.Id);
            Func<bool> same = () => RunaRecord(car.Id) == line;
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            Check("runc basket: with nobody in it, it isn't in use", car.Object.IsValid && !car.Object.IsInUse);
            yield return FlyTo(p, car.Object.GameObject.transform.position + new Vector3(0f, 2.5f, -7f));

            BuildMode.CameraOf(players[1])?.Stop();
            var t = car.Object.GameObject.transform;
            yield return StandUp(pc2, t.TransformPoint(new Vector3(0f, 0.2f, 0f)), t.position + t.forward * 6f);
            var inside = new Outcome();
            yield return RunaWait(() => car.Object.IsValid && car.Object.IsInUse, 4f, "the balloon to be in use", inside);
            var stands = car.Object.IsValid ? car.Object.GameObject.transform.InverseTransformPoint(pc2.GetPlayerCharacter().GetPlayerPosition()) : Vector3.zero;
            Check("runc basket: with a player standing in it, it's in use", inside.Ok, $"the player at {stands:F2} of the balloon");
            if (!car.Object.IsValid) yield break;
            yield return LookAt(p, car.Object.GameObject.transform.position + Vector3.up);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(0.3f);
            string said = NotifyText(LocalPc(), "Upper center");
            Check("runc basket: it can't be picked up", BuildMode.HeldBy(p) == null && car.Object.IsValid && !car.Object.IsHeld && said == BuildMode.InUseLine,
                $"held {Named(BuildMode.HeldBy(p))}, shows '{said}'");
            yield return Shot("runc-basket-stood-in");
            Check("runc basket: it isn't deleted", !Overlay.Delete(car.Object) && car.Object.IsValid && same());
            Check("runc basket: it isn't sent back to its spot", !Overlay.BackToSpot(car.Id) && same());
            string why = Overlay.ParkHere(car.Object, p);
            Check("runc basket: it can't be parked", why == BuildMode.InUseLine && same(), why ?? "parked");
            int steps = Overlay.UndoCount(p);
            string undone = Overlay.Undo(p);
            yield return Wait(1f);
            Check("runc basket: undoing its put-down is refused", undone == BuildMode.InUseLine && Overlay.UndoCount(p) == steps && car.Object.IsValid && same(),
                $"said '{undone ?? "nothing"}', {Overlay.UndoCount(p)} steps for {steps}");
            RuncCount("basket stood in", car, 1);
            RuncSafe("standing in a basket");
            if (_catStop != null || car.Object == null) yield break;

            yield return StandUp(pc2, OnGround(_field + new Vector3(-7f, 0f, 4f)), _field);
            yield return RunaWait(() => car.Object.IsValid && !car.Object.IsInUse, 4f, "the balloon to be free");
            yield return Wait(1f);
            Check("runc basket: stepped out, it isn't in use", car.Object.IsValid && !car.Object.IsInUse);
            if (!car.Object.IsValid) yield break;
            yield return LookAt(p, car.Object.GameObject.transform.position + Vector3.up);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(0.3f);
            bool picked = BuildMode.HeldBy(p) == car.Object;
            Check("runc basket: stepped out, it's picked up", picked, $"held {Named(BuildMode.HeldBy(p))}, shows '{NotifyText(LocalPc(), "Upper center")}'");
            if (picked) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(2f);
            why = car.Object.IsValid ? Overlay.ParkHere(car.Object, p) : "gone";
            Check("runc basket: stepped out, it's parked here", why == null, why ?? "");
            Check("runc basket: stepped out, it's sent back to its spot", Overlay.BackToSpot(car.Id));
            yield return RuncAwait(car, 1, 30f, "back at its spot");
            yield return Wait(3f);
            RuncCount("basket, sent back", car, 1);
            bool gone;
            using (Overlay.Step(p, car.Name + " deleted")) gone = car.Object != null && Overlay.Delete(car.Object);
            Check("runc basket: stepped out, it's deleted", gone);
            yield return RuncAwait(car, 0, 20f, "after the delete");
            var back = new Outcome();
            yield return RunaStep(p, true, back);
            yield return RuncAwait(car, 1, 30f, "after the undo");
            yield return Wait(2f);
            Check("runc basket: and undo brings it back", back.Ok, back.Detail);
            RuncCount("basket, delete undone", car, 1);
            _runcLeft++;
        }
    }
}
