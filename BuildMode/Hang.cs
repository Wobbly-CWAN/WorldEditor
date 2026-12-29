// Things on walls and under ceilings in the hand: where the
// view meets a wall, a wall thing turns its back to it; a lamp or a hanging thing goes under the ceiling. Where exactly
// is MapOverlay's Hanging; this asks the game what's there.
using System.Collections.Generic;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class Hang
    {
        private static readonly List<Slot> Line = new List<Slot>(1);

        /// <summary>
        /// The pose of the held thing on the wall looked at, or under the ceiling there. False when it's to be carried as
        /// anything else is: nothing that hangs, or a wall thing with no wall there.
        /// </summary>
        internal static bool At(BuildMode.Session s, ModWorldObject held, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            var st = s.Slots;
            string key = held.IsPlain ? st.Key : held.Origin.PrefabId;   // a lamp is a shape
            if (Hanging.FromCeiling(key)) return Ceiling(s, held, key, ref position, ref rotation);
            var spec = held.IsPlain ? null : Hanging.Find(held.Origin.PrefabId);
            if (spec == null) return false;
            if (!ModWorldObjects.Surface(s.Camera.Aim, Aim.Reach, out var hit, out var normal) || Mathf.Abs(normal.y) > (float)Hanging.MostTilt
                // A car drives off and a crate is pushed away: nothing is hung on them.
                || ModWorldObjects.At(s.Camera.Aim, Aim.Reach) is ModWorldObject on && !Overlay.StaysThere(on)
                || !(Snapping.MapFor(s, hit) is HouseMap map))
            {
                st.Hung = false;
                return false;
            }
            // Only the turns made on the wall roll it: what it was turned to on the floor doesn't.
            if (st.Hung) st.Roll += s.Turn - st.TurnSeen;
            st.Hung = true;
            st.TurnSeen = s.Turn;
            s.Snap = 0f;
            var at = map.Hang(spec, From(hit), From(normal), st.Roll, s.Raise, !s.Free, Cast);
            if (at == null) return false;
            st.Note = st.Why = at.Note;
            st.Band = Snapping.Colour(HandRules.LookOf(null, at.Note != null));
            if (at.PulledAlong || at.PulledHeight)
            {
                Line.Clear();
                Line.Add(new Slot { Kind = SlotKind.Line, Pos = at.LinePos, Rot = at.LineRot, Size = at.LineSize });
                SlotLines.Draw(s.Player, Line);
            }
            position = new Vector3(at.Pos[0], at.Pos[1], at.Pos[2]);
            rotation = new Quaternion(at.Rot[0], at.Rot[1], at.Rot[2], at.Rot[3]);
            return true;
        }

        private static bool Ceiling(BuildMode.Session s, ModWorldObject held, string key, ref Vector3 position, ref Quaternion rotation)
        {
            var st = s.Slots;
            var box = held.LocalBox;
            var top = Hanging.TopOf(key, new[] { box.center.x, box.center.y, box.center.z, box.size.x, box.size.y, box.size.z });
            var aim = s.Camera.Aim;
            float reach = s.Big ? Aim.BigReach(box) : Aim.Reach;
            bool found = ModWorldObjects.Surface(aim, reach, out var hit, out var normal);
            if (!found) hit = aim.origin + aim.direction * reach;
            if (top == null || !(Snapping.MapFor(s, hit) is HouseMap map))
            {
                st.Hung = false;
                return false;
            }
            // Only the turns made under a ceiling count, on top of the way the room has it.
            if (st.Hung) st.Roll += s.Turn - st.TurnSeen;
            st.Hung = true;
            st.TurnSeen = s.Turn;
            s.Snap = 0f;
            var at = Hanging.UnderCeiling(map, top.Value, found, From(hit), found ? From(normal) : Vec.Up, st.Roll, s.Raise, s.Free, st.Shown, Surface, Below);
            st.Shown = at.Point;
            st.Note = st.Why = at.Note;
            st.Band = Snapping.Colour(HandRules.LookOf(null, at.Note != null));
            if (!at.Air)
            {
                // There's nothing to raise or lower under a ceiling.
                s.Raise = 0f;
                st.Hints = BuildMode.FlatHints(s);
            }
            position = new Vector3(at.Pos[0], at.Pos[1], at.Pos[2]);
            rotation = new Quaternion(at.Rot[0], at.Rot[1], at.Rot[2], at.Rot[3]);
            return true;
        }

        /// <summary>A on a wall or under a ceiling: it goes there and stays up.</summary>
        internal static void Put(BuildMode.Session s, ModWorldObject held, Vector3 position, Quaternion rotation)
        {
            if (held.IsPlain)   // a lamp
            {
                Snapping.PutFree(s, position, rotation);
                return;
            }
            var next = BuildMode.NextOf(s, held);
            s.Press.Start(HoldA.WindowLimit);
            var leaving = Again.Leaving(s, held, rotation, true);
            string no = Overlay.PutHung(held, position, rotation, BuildMode.Idle, s.Player);
            if (no != null) BuildMode.Say(s.Player, no);
            else
            {
                Again.Keep(s.Player, leaving);
                BuildMode.HasPut(s, next, held);
            }
        }

        private static Vec From(Vector3 v) => new Vec(v.x, v.y, v.z);

        private static bool Surface(Vec from, Vec way, double length, out Vec hit, out Vec normal)
        {
            var ray = new Ray(new Vector3((float)from.X, (float)from.Y, (float)from.Z), new Vector3((float)way.X, (float)way.Y, (float)way.Z));
            bool found = ModWorldObjects.Surface(ray, (float)length, out var point, out var up);
            hit = From(point);
            normal = From(up);
            return found;
        }

        // Under a lamp only a floor, the ground or a roof says it's too long: furniture and the like may stand there.
        private static bool Below(Vec from, double length, out Vec hit, out bool counts)
        {
            var ray = new Ray(new Vector3((float)from.X, (float)from.Y, (float)from.Z), Vector3.down);
            bool found = ModWorldObjects.Surface(ray, (float)length, out var point, out _);
            hit = From(point);
            var thing = found ? ModWorldObjects.At(ray, (float)length) : null;
            string key = thing != null && thing.IsPlain ? Overlay.CopyKey(thing) : null;
            counts = thing == null || key == Shapes.Floor || Shapes.IsRoof(key) || key == Shapes.Deck;
            return found;
        }

        private static bool Cast(Vec from, Vec way, double length, out Vec hit)
        {
            var ray = new Ray(new Vector3((float)from.X, (float)from.Y, (float)from.Z), new Vector3((float)way.X, (float)way.Y, (float)way.Z));
            bool found = ModWorldObjects.Surface(ray, (float)length, out var point, out _);
            hit = From(point);
            return found;
        }
    }
}
