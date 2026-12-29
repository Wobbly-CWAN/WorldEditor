// Run D's helpers: aiming the hand at a slot, holding a button, and the file as it is on disk (FileText is in Checks.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private static Vector3 RundPoint(float[] v) => new Vector3(v[0], v[1], v[2]);

        private byte[] RundBytes()
        {
            _store.Flush();
            return File.Exists(_file) ? File.ReadAllBytes(_file) : new byte[0];
        }

        /// <summary>Holds the button down for so long, then lets it go.</summary>
        private static IEnumerator PressHold(ModPlayer p, ModFlyButton button, float seconds)
        {
            yield return Frames(3);   // counts only once it has been seen up
            float t0 = Time.realtimeSinceStartup;
            do
            {
                KitProbe.FlyPress(p, button);
                yield return null;
            }
            while (Time.realtimeSinceStartup - t0 < seconds);
            yield return Frames(4);
        }

        /// <summary>
        /// Where to look for a place: the middle of what the view is measured against. Of an upright one the middle of its
        /// lowest metre, which is all that counts of a bare one from above; of steps and ramps the ground before the edge.
        /// </summary>
        private static Vector3 RundFace(Slot s)
        {
            var faces = SlotPick.Faces(s);
            var f = faces[faces.Length - 1];
            return new Vector3((float)f.X, (float)(f.Flat ? f.Y : f.Y - f.Hv + 0.5), (float)f.Z);
        }

        /// <summary>Says so when the mod's own rule gives another place than the wanted one from the view that is now.</summary>
        private void RundMeant(ModPlayer p, Slot wanted)
        {
            var session = BuildMode.SessionOf(p);
            var camera = BuildMode.CameraOf(p);
            if (session == null || camera == null || session.Slots.Key == null) return;
            var ray = camera.Aim;
            var seen = ModWorldObjects.Surface(ray, HandRules.MapRadius, out var hit, out var normal) ? BuildModeMod.Snapping.SightOf(ray.origin, hit, normal) : Sight.None;
            var got = new SlotPick().Pick(RundMap().For(session.Slots.Key, session.Slots.OwnSize),
                new[] { ray.origin.x, ray.origin.y, ray.origin.z }, new[] { ray.direction.x, ray.direction.y, ray.direction.z }, 0, seen);
            if (!Slot.Same(got, wanted)) Info($"[rund] looking for {RundPlace(wanted)}: from here the rule gives {RundPlace(got)}");
        }

        /// <summary>
        /// Flies to where the slot is seen from the side away from <paramref name="middle"/> and above, and looks at its
        /// face. Ok only when the part in the hand then stands in the slot.
        /// </summary>
        private IEnumerator AimAt(ModPlayer p, Slot slot, Vector3 middle, Outcome result)
        {
            result.Ok = false;
            var aim = RundFace(slot);
            var away = Flat(aim - middle);
            if (away == Vector3.zero) away = Vector3.back;
            yield return FlyTo(p, aim + away * 5f + Vector3.up * 5f);
            yield return LookAt(p, aim);
            RundMeant(p, slot);
            var at = RundPoint(slot.Pos);
            yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, at) < 0.02f, 5f, result);
            var held = BuildMode.HeldBy(p);
            result.Detail = held == null ? "nothing in the hand" : $"{Vector3.Distance(held.GameObject.transform.position, at):F3} m from the slot";
        }

        /// <summary>
        /// Takes a shape, aims it at the slot and presses Use. <paramref name="id"/> gets the one new record's id, or nothing
        /// when the hand never reached the slot or there's no one new record in it.
        /// </summary>
        private IEnumerator RundPut(ModPlayer p, string key, Slot slot, Vector3 middle, List<string> id, string what)
        {
            var before = RunaIds();
            BuildMode.TakeShape(p, key);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 10f, "a " + key + " in the hand");
            var aimed = new Outcome();
            yield return AimAt(p, slot, middle, aimed);
            Check($"{what}: the {key} in the hand stands in the slot", aimed.Ok, aimed.Detail);
            if (!aimed.Ok) yield break;
            // Shorter than the hold that starts a row or fine tuning.
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var record = added.Count == 1 ? RunaItem(added[0]) : null;
            float off = record == null ? -1f : Vector3.Distance(RundPoint(record.Pos), RundPoint(slot.Pos));
            Check($"{what}: one new {key}, within 1 mm of its slot", record != null && record.Key == key && off <= 0.001f,
                $"{added.Count} new records, {off:F4} m off; '{NotifyText(LocalPc(), "Upper center")}'");
            if (record != null) id.Add(record.Id);
        }

        // ------------------------------------------------------------------ sections 2 and on

        /// <summary>A part as the plan says it must stand, worked out from the first tile's record.</summary>
        private sealed class RundPart
        {
            internal string Key;
            internal Vector3 Pos, Aim;   // the record's place; where a player looks to get it
            internal float SizeX, SizeY, SizeZ;   // SizeY 0: the ground decides
            internal float Yaw, Period;
            internal bool Either;   // another slot has the same aim point: next goes to it
        }

        private static Quaternion RundRot(float[] r) => new Quaternion(r[0], r[1], r[2], r[3]);

        /// <summary>A map file with no records, as the mod itself writes it.</summary>
        private static string RundEmpty()
        {
            var type = typeof(Overlay).Assembly.GetType("MapOverlay.MapFile");
            return (string)type.GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(Activator.CreateInstance(type, true), null);
        }

        /// <summary>The open ground, the fly camera over the character and nothing in the file.</summary>
        private IEnumerator RundOpenGround(string tag, Outcome result)
        {
            if (_rundSea) { yield return RundSeaGround(tag, result); yield break; }
            yield return RunaField(result);
            if (!result.Ok) { Info($"[rund] {tag} can't start: {RundWhy(Player(0))}"); yield break; }
            result.Ok = UseFile(RundEmpty()) && RunaRecords().Count == 0;
            Check($"{tag}: it starts with nothing in the file", result.Ok, $"{RunaRecords().Count} records");
            if (!result.Ok) yield break;
            yield return Wait(3f);
            var p = Player(0);
            var pc = LocalPc();
            float far = pc.GetPlayerCharacter() ? Vector3.Distance(pc.GetPlayerTransform().position - Vector3.up * HipsUp, _field) : -1f;
            result.Ok = Flying(p) && p.IsDead != true && far >= 0f && far <= 20f;
            Check($"{tag}: it starts in Build Mode, the character alive beside the open ground", result.Ok, RundWhy(p));
        }

        private string RundWhy(ModPlayer p)
        {
            var pc = LocalPc();
            return $"flying {Flying(p)}, last end {BuildMode.LastEnd}, dead {p.IsDead}, "
                + (pc.GetPlayerCharacter() ? $"character at {pc.GetPlayerTransform().position:F1}" : "no character")
                + $", the field {_field:F1}, WhyNot {Overlay.WhyNot ?? "-"}";
        }

        /// <summary>After a section, however it ended: the hand empty, nothing in the file and nothing of it standing.</summary>
        private IEnumerator RundClear(int n)
        {
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            yield return Frames(3);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            var made = RunaRecords().Where(r => r.Kind == MapItem.Shape).Select(r => r.Id).ToList();
            bool saved = UseFile(RundEmpty());
            yield return Wait(2f);
            var built = RunaBuilt();
            int standing = made.Count(built.Has);
            Check($"rund {n}: what the section made is gone, and the hand is empty",
                saved && RunaRecords().Count == 0 && standing == 0 && BuildMode.HeldBy(p) == null,
                $"saved {saved}, {RunaRecords().Count} records, {standing} shapes standing, held {Named(BuildMode.HeldBy(p))}");
        }

        /// <summary>The line at the top of the hint bar, as the player reads it.</summary>
        private static string RundTitle(ModPlayer p)
        {
            var assembly = typeof(ModWorldObjects).Assembly;
            var key = assembly.GetType("ModdingToolkit.GameRef")
                .GetMethod("Key", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { p.GameController });
            var bars = (System.Collections.IDictionary)assembly.GetType("ModdingToolkit.HintsFeature")
                .GetField("Bars", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var bar = bars.Contains(key) ? bars[key] : null;
            return bar == null ? "" : (string)bar.GetType()
                .GetField("Title", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(bar);
        }

        /// <summary>"green", "yellow" or "red" by the hue of the outline this player sees; "none" or "other" else.</summary>
        private static string RundOutline(ModPlayer p)
        {
            var assembly = typeof(ModWorldObjects).Assembly;
            var key = assembly.GetType("ModdingToolkit.GameRef")
                .GetMethod("Key", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { p.GameController });
            var world = (System.Collections.IDictionary)assembly.GetType("ModdingToolkit.InteractOutline")
                .GetField("World", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var shown = world.Contains(key) ? world[key] : null;
            if (shown == null) return "none";
            var colour = (Color)shown.GetType()
                .GetField("Color", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(shown);
            Color.RGBToHSV(colour, out float hue, out _, out _);
            hue *= 360f;
            return hue < 20f || hue > 340f ? "red" : hue > 35f && hue < 65f ? "yellow" : hue > 80f && hue < 160f ? "green" : "other";
        }

        /// <summary>How many things this player's outline is round.</summary>
        private static int RundOutlined(ModPlayer p)
        {
            var assembly = typeof(ModWorldObjects).Assembly;
            var key = assembly.GetType("ModdingToolkit.GameRef")
                .GetMethod("Key", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { p.GameController });
            var world = (System.Collections.IDictionary)assembly.GetType("ModdingToolkit.InteractOutline")
                .GetField("World", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            var shown = world.Contains(key) ? world[key] : null;
            return shown == null ? 0 : ((System.Collections.ICollection)shown.GetType()
                .GetField("Objects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(shown)).Count;
        }

        /// <summary>
        /// This shape in the hand: the one that came by itself when it's the right one, else B for what's there and a pick
        /// in the Build menu.
        /// </summary>
        // Back into Build Mode when a part before has left it (the pictures' camera and DoorOnFoot stop it). One FAIL when
        // it won't start; the caller then leaves its part.
        private IEnumerator RundFly(ModPlayer p, string tag, Outcome result)
        {
            result.Ok = Flying(p);
            if (result.Ok) yield break;
            Info($"[rund] {tag}: into Build Mode again, last end {BuildMode.LastEnd}");
            BuildMode.Start(p);
            yield return Wait(0.8f);
            result.Ok = Flying(p);
            if (!result.Ok) Check($"{tag}: Build Mode starts again", false, RundWhy(p));
        }

        // The ground under what the file has standing: OnGround would stand the next piece on top of it.
        private Vector3 RundBare(Vector3 at)
        {
            var ours = RunaRecords().Select(r => RundLive(r.Id)).Where(o => o != null).Select(o => o.GameObject.transform).ToList();
            return Ground(at.x, at.z, c => ours.Any(c.transform.IsChildOf)) ?? at;
        }

        private IEnumerator RundHold(ModPlayer p, string key, Outcome result)
        {
            // A spawn point has no key to copy it by: it has the menu's.
            string KeyOf(ModWorldObject o) => Overlay.MenuKey(o) ?? Overlay.CopyKey(o);
            result.Ok = false;
            var flying = new Outcome();
            yield return RundFly(p, "rund, a " + key, flying);
            if (!flying.Ok) yield break;
            var held = BuildMode.HeldBy(p);
            if (held == null || KeyOf(held) != key)
            {
                if (held != null)
                {
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(0.5f);
                }
                var item = RunaItems().FirstOrDefault(i => i.Key == key);
                if (item == null) { Check($"rund: the Build menu has a {key}", false); yield break; }
                yield return RunaPick(p, item);
            }
            held = BuildMode.HeldBy(p);
            result.Ok = held != null && KeyOf(held) == key;
            if (!result.Ok) Check($"rund: a {key} is in the hand", false, Named(held));
        }

        /// <summary>
        /// Flies high over everything, then down to the side of <paramref name="aim"/> away from <paramref name="middle"/>, and
        /// looks at it. Walls don't stop it on the way.
        /// </summary>
        private IEnumerator RundView(ModPlayer p, Vector3 aim, Vector3 middle, float high)
        {
            var away = Flat(aim - middle);
            if (away == Vector3.zero) away = Vector3.back;
            var to = aim + away * 5f + Vector3.up * 5f;
            var now = CameraAt(p);
            yield return FlyTo(p, new Vector3(now.x, high, now.z));
            yield return FlyTo(p, new Vector3(to.x, high, to.z));
            yield return FlyTo(p, to);
            yield return LookAt(p, aim);
            yield return Wait(0.5f);
        }

        /// <summary>
        /// The Build Mode camera put exactly here, looking at <paramref name="aim"/>, without flying: a flight stops at what's in
        /// the way and gives up after some seconds. The mod holds the camera within 80 m of the character.
        /// </summary>
        private IEnumerator RundCamera(ModPlayer p, Vector3 from, Vector3 aim, string what)
        {
            string check = $"{what}: the camera is in its place";
            var camera = BuildMode.CameraOf(p);
            var pc = LocalPcs()[p.LocalIndex];
            if (camera == null) { Check(check, false, RundWhy(p)); yield break; }
            float far = pc.GetPlayerCharacter() ? Vector3.Distance(from, pc.GetPlayerTransform().position) : 0f;
            if (far > 80f) { Check(check, false, $"{far:F0} m from the character, the camera is held within 80"); yield break; }
            var motion = typeof(ModFlyCamera).GetField("Motion", Inner).GetValue(camera);
            motion.GetType().GetField("Position", Inner).SetValue(motion, from);
            motion.GetType().GetField("Velocity", Inner).SetValue(motion, Vector3.zero);
            yield return Frames(2);
            yield return LookAt(p, aim);
            yield return Wait(1f);
            camera = BuildMode.CameraOf(p);
            float off = camera == null ? float.MaxValue : Vector3.Distance(camera.Aim.origin, from);
            float turned = camera == null ? 180f : Vector3.Angle(camera.Aim.direction, aim - camera.Aim.origin);
            Check(check, off < 0.3f && turned < 3f, $"{off:F2} m and {turned:F1} degrees off");
        }

        /// <summary>Whether the part in the hand stands where the plan says.</summary>
        private IEnumerator RundSnaps(ModPlayer p, RundPart part, Outcome result)
        {
            yield return Until(() => BuildMode.HeldBy(p) is ModWorldObject h && Vector3.Distance(h.GameObject.transform.position, part.Pos) < 0.01f, 5f, result);
            var held = BuildMode.HeldBy(p);
            result.Detail = held == null ? "nothing in the hand"
                : $"{Vector3.Distance(held.GameObject.transform.position, part.Pos):F4} m from {part.Pos:F3}, shows '{RundTitle(p)}'";
        }

        private static float RundTurned(float yaw, float wanted, float period) =>
            Mathf.Abs(Mathf.Repeat(yaw - wanted + period / 2f, period) - period / 2f);

        /// <summary>The record against the plan's numbers: kind, place within 1 mm, size and turn.</summary>
        private static bool RundIs(MapItem r, RundPart part) =>
            r != null && r.Key == part.Key && r.Pos != null && r.Rot != null && r.Size != null
            && Vector3.Distance(RundPoint(r.Pos), part.Pos) <= 0.001f
            && Mathf.Abs(r.Size[0] - part.SizeX) <= 0.001f && Mathf.Abs(r.Size[2] - part.SizeZ) <= 0.001f
            && (part.SizeY == 0f || Mathf.Abs(r.Size[1] - part.SizeY) <= 0.001f)
            && RundTurned(RundRot(r.Rot).eulerAngles.y, part.Yaw, part.Period) <= 0.1f;

        private static string RundSays(MapItem r) => r == null ? "no record"
            : $"{r.Key} at {(r.Pos == null ? "-" : RundPoint(r.Pos).ToString("F3"))}, size {(r.Size == null ? "-" : RundPoint(r.Size).ToString("F3"))}, turned {(r.Rot == null ? 0f : RundRot(r.Rot).eulerAngles.y):F1}";

        /// <summary>
        /// The part is taken, looked at and put down with A, as a player would: a green outline, one new record that is what
        /// the plan says, one undo step. <paramref name="id"/> gets its id, or nothing when it failed.
        /// </summary>
        private IEnumerator RundBuild(ModPlayer p, RundPart part, Vector3 middle, float high, List<string> id, string what)
        {
            var ready = new Outcome();
            yield return RundHold(p, part.Key, ready);
            if (!ready.Ok) yield break;
            yield return RundView(p, part.Aim, middle, high);
            yield return RundSnaps(p, part, ready);
            // Stairs can rise either way over the cell looked at: which comes first is the list's order.
            if (!ready.Ok && part.Either)
            {
                yield return Tap(p, ModFlyButton.TurnRight);
                yield return RundSnaps(p, part, ready);
            }
            Check($"{what}: the {part.Key} in the hand stands where the plan says, outlined green", ready.Ok && RundOutline(p) == "green",
                $"{ready.Detail}, outline {RundOutline(p)}");
            if (!ready.Ok) yield break;
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            // Shorter than the hold that starts a row or fine tuning.
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return RunaWait(() => RunaIds().Count > before.Count, 10f, "a record of the " + part.Key);
            yield return Wait(1f);
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var record = added.Count == 1 ? RunaItem(added[0]) : null;
            bool right = RundIs(record, part) && Overlay.UndoCount(p) == steps + 1;
            Check($"{what}: one new {part.Key} as the plan says, one undo step", right,
                $"{added.Count} new, {RundSays(record)}; {Overlay.UndoCount(p)} steps after {steps}; line '{RundTitle(p)}'");
            if (record != null) id.Add(record.Id);
        }

        /// <summary>A record to plant: a part at a place, turned about the upright.</summary>
        private static void RundLine(System.Text.StringBuilder to, string id, string key, Vector3 pos, float yaw, float x, float y, float z, string colour = "yellow")
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            if (to.Length > 0) to.Append(',');
            to.Append("{\"id\":\"").Append(id).Append("\",\"kind\":\"shape\",\"key\":\"").Append(key).Append("\",\"name\":\"").Append(key)
                .Append("\",\"pos\":[").Append(Numbers(pos.x, pos.y, pos.z)).Append("],\"rot\":[").Append(Numbers(rot.x, rot.y, rot.z, rot.w))
                .Append("],\"size\":[").Append(Numbers(x, y, z)).Append("],\"colour\":\"").Append(colour).Append("\"}");
        }

        private static void RundFloorLine(System.Text.StringBuilder to, string id, Vector3 top, float yaw = 0f, float depth = 2.25f) =>
            RundLine(to, id, "floor", top, yaw, 4f, depth, 4f);

        /// <summary>The planted records become the file, and their shapes are waited for.</summary>
        private IEnumerator RundPlant(string tag, System.Text.StringBuilder records, Outcome result)
        {
            result.Ok = UseFile(WithRecords(RundBaseText(), records));
            var ids = RunaRecords().Select(r => r.Id).ToList();
            var built = RunaBuilt();
            // Not only shapes: a planted thing of the game's is in the mod's other list.
            bool Stands(string id) => RundLive(id) != null;
            yield return RunaWait(() => ids.All(Stands), 30f, "the planted records");
            yield return Wait(1f);
            result.Ok = result.Ok && ids.Count > 0 && ids.All(Stands);
            if (!result.Ok) Check($"{tag}: the planted parts stand", false, $"{ids.Count(Stands)} of {ids.Count}");
        }

        /// <summary>
        /// The part in the hand is refused: outlined red, the hint bar's line word for word, and A puts nothing down.
        /// </summary>
        private IEnumerator RundRefused(ModPlayer p, string reason, string what)
        {
            yield return Wait(1f);
            var held = BuildMode.HeldBy(p);
            string line = RundTitle(p), outline = RundOutline(p);
            Check($"{what}: red, and the hint bar says '{reason}'", held != null && outline == "red" && line == reason,
                $"outline {outline}, line '{line}', held {Named(held)}");
            var before = RunaIds();
            int steps = Overlay.UndoCount(p);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(1.5f);
            // The hint bar has the sentence: the banner must not say it a second time (G3).
            string banner = NotifyText(LocalPc(), "Upper center") ?? "";
            Check($"{what}: no banner repeats it after A", banner != reason, $"banner '{banner}'");
            var after = RunaIds();
            Check($"{what}: A puts nothing down", after.SetEquals(before) && Overlay.UndoCount(p) == steps && BuildMode.HeldBy(p) != null,
                $"{before.Count} records before, {after.Count} after, {Overlay.UndoCount(p)} steps after {steps}");
        }
    }
}
