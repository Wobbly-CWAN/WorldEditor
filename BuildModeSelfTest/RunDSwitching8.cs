// Run D, s:buttonsfix4: only what's still unproven.
// What the mod asks is logged where it found nobody, a hinged door is picked up while pushed open. Each check counts only
// if the dangerous thing happened.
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
        private IEnumerator SwFix4()
        {
            yield return SwPart("shutting: sw-swing", SwShutting("sw-swing", PoshGate, -15f), 280f);
            yield return SwPart("picked up open: sw-iron", SwPickedUp("sw-iron", IronDoors, 12f, 2f), 100f);
            yield return SwPart("run through as it opens: sw-iron", SwIronThrough(), 100f);
            yield return SwPart("two quick presses: sw-gate", SwTwice(), 100f);
            yield return SwPart("put down leaning", SwLeaning(), 180f);
            yield return SwPart("why some things don't work", SwWhyNot(), 250f);
            yield return SwPart("somebody in a car: sw-shutter", SwCarWaits(), 150f);
            yield return SwPart("a hinged door picked up open", SwHingedHeld(), 150f);
            yield return SwPart("saved and loaded, and picked up while open", SwKeptAndHeld(), 300f);
            // Last: they stay.
            yield return SwPart("a second player", SwSecondPlayer(false), 180f);
            _swDone = true;
        }

        // What the mod asks and what it finds: the record's pose, the doorway's boxes and the leaves' own, and every collider
        // in each, with whether its body is kinematic (the mod takes only one that isn't for somebody).
        private static void SwAsks(string what, string id, PlayerController pc)
        {
            var o = SwLive(id);
            var kind = Overlay.KindOf(id);
            if (o == null || kind == null || !Overlay.RecordPose(id, out var pos, out var rot)) { Info($"[rund] {what}: asks: the door isn't there"); return; }
            var boxes = GameFields.Doorway(kind.Key);
            if (boxes == null) { Info($"[rund] {what}: asks: no doorway is known"); return; }
            Info($"[rund] {what}: asks: record at {pos:F2} turned {rot.eulerAngles:F1}, body {pc.GetPlayerTransform().position:F2}, "
                + $"who {GameFields.Who(boxes, pos, rot)}, in the way {GameFields.InTheWay(boxes, GameFields.Moving(kind, o.GameObject), pos, rot)}, "
                + $"{SwGhosts(id)} colliders off");
            string Finds(Vector3 centre, Vector3 half, Quaternion turn)
            {
                var found = Physics.OverlapBox(centre, half, turn, ~0, QueryTriggerInteraction.Ignore).Where(c => c != null)
                    .Select(c => $"{c.transform.root.name}/{c.name} "
                        + (c.attachedRigidbody == null ? "no body" : c.attachedRigidbody.isKinematic ? "kinematic" : "loose")).ToList();
                return $"centre {centre:F2} half {half:F2} turned {turn.eulerAngles:F1}: {found.Count} [{string.Join("; ", found.Take(14).ToArray())}]";
            }
            for (int i = 0; i < boxes.Length; i++)
                Info($"[rund] {what}: asks: box {i} of part {boxes[i].Part}, {Finds(pos + rot * boxes[i].Centre, boxes[i].Half, rot * boxes[i].Turn)}");
            foreach (var box in GameFields.Movers(kind, o.GameObject).Where(m => m != null)
                .SelectMany(m => m.GetComponentsInChildren<BoxCollider>(true)).Where(c => !c.isTrigger).Distinct().Take(8))
            {
                var t = box.transform;
                var half = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
                half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
                Info($"[rund] {what}: asks: leaf {box.name}, on {box.enabled}, {Finds(t.TransformPoint(box.center), half, t.rotation)}");
            }
        }

        // The Iron Doors: one run through while they open.
        private IEnumerator SwIronThrough()
        {
            const string what = "rund buttons, sw-iron";
            const string id = "sw-iron";
            var ready = new Outcome();
            yield return SwYard(new[] { (id, IronDoors, 12f, -28f), ("sw-remote", TvRemote, 0f, -8f) }, false, ready, 6f);
            if (!ready.Ok) yield break;
            Check($"{what}, run through while it opens: the line is made", Overlay.SetLinks("sw-remote", new[] { id }, Player(0)));
            yield return Wait(2f);
            var one = new SwOne();
            yield return SwLearn(what, id, one);
            if (!one.Ok) yield break;
            yield return SwThroughOpening(what, id, one.Thing, one.Middle, one.Through, one.Shut);
            _swDone = true;
        }

        // Door 2 hangs on a hinge: pushed open and picked up with Build Mode in the same frame, so that it hasn't swung back.
        private IEnumerator SwHingedHeld()
        {
            const string what = "rund buttons, Door 2 picked up pushed open";
            var p = Player(0);
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwYard(new[] { ("sw-free", TvRemote, -24f, -8f) }, false, ok, 6f);
            if (!ok.Ok) yield break;
            yield return RunaField(ok);
            if (!ok.Ok) yield break;
            var item = RunaItems().FirstOrDefault(i => i.Key == HingeDoors[1]);
            if (item == null) { Check($"{what}: tried (the Build menu has it)", false, "not tried"); yield break; }
            bool again = BuildMode.NoAgain;
            BuildMode.NoAgain = true;
            var had = RunaIds();
            try
            {
                yield return RunaPick(p, item);
                if (BuildMode.HeldBy(p) == null) { Check($"{what}: tried (it is carried)", false, $"not tried: {RundWhy(p)}"); yield break; }
                yield return PutNew(p, OnGround(_field + new Vector3(0f, 0f, -7f)));
                yield return Wait(1f);
            }
            finally { BuildMode.NoAgain = again; }
            var added = RunaIds().Where(i => !had.Contains(i)).ToList();
            if (added.Count != 1) { Check($"{what}: tried (it is put down)", false, $"not tried: {added.Count} new"); yield break; }
            string id = added[0];
            yield return Wait(3f);
            var door = RundLive(id);
            if (door == null) { Check($"{what}: tried (it stands)", false, "not tried"); yield break; }
            var shut = DoorTurned(RunaItem(id).Rot);
            var at = RundPoint(RunaItem(id).Pos);
            yield return RundFly(p, what, ok);
            if (!ok.Ok) yield break;
            var middle = Box(door.GameObject).center;
            yield return RundCamera(p, middle + new Vector3(0f, 4f, -6f), middle, what);
            var session = BuildMode.SessionOf(p);
            if (session == null) { Check($"{what}: tried (in Build Mode)", false, "not tried"); yield break; }
            var leaf = door.GameObject.transform;
            leaf.rotation = shut * Quaternion.Euler(0f, 40f, 0f);
            float open = Quaternion.Angle(leaf.rotation, shut);
            BuildMode.PickUp(session, door);
            bool tried = BuildMode.HeldBy(p) == door && open > 30f;
            Check($"{what}: tried, taken while open", tried, $"{open:F1} degrees open, held {BuildMode.HeldBy(p) == door}");
            if (!tried) yield break;
            yield return Wait(1f);
            Info($"[rund] {what}: in the hand turned {BuildMode.HeldBy(p).GameObject.transform.rotation.eulerAngles:F1}, its record was {shut.eulerAngles:F1}");
            // Onto free ground beside where it stood.
            yield return PutNew(p, OnGround(at + new Vector3(4f, 0f, 0f)));
            yield return Wait(3f);
            if (BuildMode.HeldBy(p) != null)
            {
                Check($"{what}: it is put down", false, NotifyText(LocalPc(), "Upper center") ?? "");
                yield return Tap(p, ModFlyButton.Back);
                yield break;
            }
            var put = DoorTurned(RunaItem(id).Rot);
            Check($"{what}: put down, its record turned as before", Quaternion.Angle(shut, put) < 1f,
                $"{Quaternion.Angle(shut, put):F1} degrees, turned {put.eulerAngles:F1}, was {shut.eulerAngles:F1}");
            _swDone = true;
        }
    }
}
