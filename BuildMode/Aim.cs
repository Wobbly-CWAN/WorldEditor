// Where a carried piece goes for a given view, and how it turns: geometry only, no game types (the offline tests compile it).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildModeMod
{
    /// <summary>The first solid thing a ray hits, as ModWorldObjects.Surface answers it.</summary>
    internal delegate bool AimSurface(Ray ray, float range, out Vector3 point, out Vector3 normal);

    internal static class Aim
    {
        internal const float Range = 12f;      // how far away a piece can be picked up
        internal const float Reach = 8f;       // how far away it's carried
        internal const float Drop = 20f;       // how far down it looks for something to stand on
        internal const float FloorNormal = 0.5f, WallNormal = 0.3f;
        internal const float Gap = 0.15f;      // nearer than this to a wall or another piece, it goes against it
        internal const float AlignWithin = 20f;
        internal const float KitReach = 20f;   // the house is too big to be carried at Reach
        internal const float FootHeight = 10f, FloorLift = 0.25f;
        internal const float SeaReach = 40f, SeaAhead = 25f;   // along the ground
        internal const float WheelStep = 15f, FineStep = 5f, RaiseStep = 0.1f, MinRaise = -1f, MaxRaise = 5f;
        internal const float BigSide = 8f;   // a standing thing with a longer side is carried like the house
        internal const float FarthestReach = 60f;
        private const float Under = 0.2f;   // below the water's height, so it's in the water and not on it
        private const float Room = 1f;   // kept between the camera and a big thing

        /// <summary>The raise after one step up (1) or down (-1), not under <paramref name="lowest"/>.</summary>
        internal static float Raised(float raise, int step, float lowest) => Math.Max(lowest, Math.Min(MaxRaise, raise + step * RaiseStep));

        internal const float MostObstacleRaise = 50f;

        /// <summary>
        /// A moving obstacle's raise after one step: half a metre within 10 m of the ground, else 2 m, since some are 38 m high
        /// and wide; going back, the same steps. Not under <paramref name="lowest"/> or over <see cref="MostObstacleRaise"/>.
        /// </summary>
        internal static float RaisedObstacle(float raise, int step, float lowest)
        {
            bool near = step > 0 ? raise >= -10f && raise < 10f : raise > -10f && raise <= 10f;
            return Math.Max(lowest, Math.Min(MostObstacleRaise, raise + step * (near ? 0.5f : 2f)));
        }

        internal const float MostRaise = 300f;   // a marker's or start place's

        /// <summary>
        /// A marker's raise after one step up (1) or down (-1): half a metre a step up to 10 m, 2 m up to 50, then 10 m up to
        /// <see cref="MostRaise"/>; going down, the step of the part below. Not under <see cref="MinRaise"/>.
        /// </summary>
        internal static float RaisedMarker(float raise, int step)
        {
            float notch = step > 0 ? raise < 10f ? 0.5f : raise < 50f ? 2f : 10f : raise <= 10f ? 0.5f : raise <= 50f ? 2f : 10f;
            return Math.Max(MinRaise, Math.Min(MostRaise, raise + step * notch));
        }

        /// <summary>How far down a standing thing of this height can be lowered, into a hill: a quarter of it, 1 to 5 m.</summary>
        internal static float LowestRaise(float height) => -Math.Max(1f, Math.Min(5f, height / 4f));

        /// <summary>
        /// Steps or a ramp go into the ground until their top is 0.2 m over where it was: it keeps its slope, so a sunk one
        /// is a shorter one, and meets a floor that is hardly up.
        /// </summary>
        internal static float LowestFlight(float height) => -(height - 0.2f);

        private static float Longest(Bounds local) => 2f * Math.Max(local.extents.x, Math.Max(local.extents.y, local.extents.z));

        internal static bool IsBig(Bounds local) => Longest(local) > BigSide;

        /// <summary>How far the view is followed for a big thing: half its length and 10 m, 20 to 60.</summary>
        internal static float BigReach(Bounds local) => Math.Min(FarthestReach, Math.Max(KitReach, Longest(local) / 2f + 10f));

        /// <summary>Half the length of a turned box along a direction.</summary>
        internal static float Half(Bounds local, Quaternion rotation, Vector3 along)
        {
            Vector3 e = local.extents;
            return Math.Abs(Dot(rotation * new Vector3(1f, 0f, 0f), along)) * e.x
                + Math.Abs(Dot(rotation * new Vector3(0f, 1f, 0f), along)) * e.y
                + Math.Abs(Dot(rotation * new Vector3(0f, 0f, 1f), along)) * e.z;
        }

        /// <summary>A turn about the world's up axis, clockwise seen from above.</summary>
        internal static Quaternion Yaw(float degrees)
        {
            double half = degrees * Math.PI / 360.0;
            return new Quaternion(0f, (float)Math.Sin(half), 0f, (float)Math.Cos(half));
        }

        /// <summary>
        /// Where a whole house stands for this view: at the point the view hits within <paramref name="reach"/>, else at
        /// what's below the end of it; as high as the highest ground under its footprint (corners, edge middles and centre)
        /// and <paramref name="lift"/> above that. <paramref name="off"/> moves the footprint along the ground from the point
        /// the view gives. Null: there's nothing under it.
        /// </summary>
        internal static Vector3? Stand(Ray ray, float reach, Vector2 half, float yaw, float lift, AimSurface surface,
            Vector3 off = default(Vector3))
        {
            var down = new Vector3(0f, -1f, 0f);
            if (!surface(ray, reach, out var point, out _))
            {
                point = ray.origin + ray.direction * reach;
                if (surface(new Ray(point, down), Drop, out var below, out _)) point = below;
            }
            point += off;
            var turn = Yaw(yaw);
            float top = float.MinValue;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var from = point + turn * new Vector3(x * half.x, 0f, z * half.y) + new Vector3(0f, FootHeight, 0f);
                    if (surface(new Ray(from, down), FootHeight + Drop, out var ground, out _)) top = Math.Max(top, ground.y);
                }
            return top == float.MinValue ? (Vector3?)null : new Vector3(point.x, top + lift, point.z);
        }

        /// <summary>
        /// Where a big standing thing goes: the middle of its box where <see cref="Stand"/> puts it, its bottom on the highest
        /// ground under it and <paramref name="raise"/> above that. Its pivot may be anywhere in or beside the box. It's never
        /// round the camera: then it goes on along the view until it's clear. Null: there's nothing under it.
        /// </summary>
        internal static Vector3? StandBox(Ray ray, float reach, Bounds local, Quaternion rotation, float raise, AimSurface surface)
        {
            var up = new Vector3(0f, 1f, 0f);
            var ahead = rotation * new Vector3(0f, 0f, 1f);
            float yaw = Degrees(ahead);
            var turn = Yaw(yaw);
            Vector3 side = turn * new Vector3(1f, 0f, 0f), front = turn * new Vector3(0f, 0f, 1f);
            var half = new Vector2(Half(local, rotation, side), Half(local, rotation, front));
            var middle = rotation * local.center;
            float high = Half(local, rotation, up);
            var ground = Stand(ray, reach, half, yaw, 0f, surface);
            if (!(ground is Vector3 at)) return null;

            var from = ray.origin - at;
            float a = Dot(from, side), b = Dot(from, front);
            if (Math.Abs(a) < half.x + Room && Math.Abs(b) < half.y + Room && from.y < raise + 2f * high + Room)
            {
                var way = new Vector3(ray.direction.x, 0f, ray.direction.z);
                float flat = (float)Math.Sqrt(way.x * way.x + way.z * way.z);
                way = flat < 0.001f ? front : way * (1f / flat);
                float wa = Dot(way, side), wb = Dot(way, front), by = float.MaxValue;
                if (Math.Abs(wa) > 0.001f) by = (a + Math.Sign(wa) * (half.x + Room)) / wa;
                if (Math.Abs(wb) > 0.001f) by = Math.Min(by, (b + Math.Sign(wb) * (half.y + Room)) / wb);
                ground = Stand(ray, reach, half, yaw, 0f, surface, way * by);
                if (!(ground is Vector3 moved)) return null;
                at = moved;
            }
            return new Vector3(at.x - middle.x, at.y + high - middle.y + raise, at.z - middle.z);
        }

        /// <summary>
        /// Where a piece that stays at <paramref name="level"/> goes for this view: where the view crosses that height, up to
        /// <see cref="SeaReach"/> off along the ground; else <see cref="SeaAhead"/> ahead. No surfaces: the view goes through
        /// the water.
        /// </summary>
        internal static Vector3 Sea(Ray ray, float level)
        {
            Vector3 from = ray.origin, way = ray.direction;
            float flat = (float)Math.Sqrt(way.x * way.x + way.z * way.z);
            if (flat < 0.001f) return new Vector3(from.x, level, from.z);
            float along = SeaAhead;
            if (way.y < 0f)
            {
                float to = (level - from.y) / way.y;
                if (to >= 0f && flat * to <= SeaReach) along = flat * to;
            }
            return new Vector3(from.x + way.x / flat * along, level, from.z + way.z / flat * along);
        }

        /// <summary>
        /// The height of the water that something that floats is carried on: that of the water the view meets; null when
        /// the view meets land, and it's carried the ordinary way. <paramref name="level"/> says how high the water is at a
        /// place, null over land. The view goes through water to the bottom, so a hit under that height is water too.
        /// </summary>
        internal static float? Water(Ray ray, Func<Vector3, float?> level, AimSurface surface)
        {
            bool hit = surface(ray, FarthestReach, out var point, out _);
            if (!hit) point = ray.origin + ray.direction * SeaAhead;
            if (!(level(point) is float height) || hit && point.y >= height) return null;
            var there = Sea(ray, height);
            if (level(new Vector3(there.x, height - Under, there.z)) == null) return null;
            // Too far off to cross the water there: it goes ahead, and there may be a hill under the view.
            float flat = ray.direction.x * ray.direction.x + ray.direction.z * ray.direction.z;
            if (flat < 0.000001f) return height;
            float along = ((there.x - ray.origin.x) * ray.direction.x + (there.z - ray.origin.z) * ray.direction.z) / flat;
            var seen = ray.origin + ray.direction * along;
            if (seen.y - height > 0.01f && surface(new Ray(seen, new Vector3(0f, -1f, 0f)), seen.y - height, out _, out _)) return null;
            return height;
        }

        /// <summary>Only the turn about the up axis: the way its front points, or where that would be if it stood level.</summary>
        internal static Quaternion Level(Quaternion rotation)
        {
            var way = rotation * new Vector3(0f, 0f, 1f);
            // Nose up, its roof points back; nose down, ahead.
            if (way.x * way.x + way.z * way.z < 0.01f) way = rotation * new Vector3(0f, way.y > 0f ? -1f : 1f, 0f);
            return Yaw(Degrees(way));
        }

        /// <summary>
        /// The piece's position for this view. It stands on what the view's centre hits; beside it when that's a wall; with
        /// nothing within <see cref="Reach"/>, on what's below the point there. It's kept out of walls and other pieces
        /// round it. With <paramref name="magnet"/> it also goes flush against one that's nearer than <see cref="Gap"/>, and
        /// is straightened to it when it's less than <see cref="AlignWithin"/> degrees off: <paramref name="snap"/> is that
        /// extra turn, to be added to <paramref name="rotation"/>.
        /// </summary>
        internal static Vector3 Place(Ray ray, Bounds localBox, Quaternion rotation, float raise, bool magnet, AimSurface surface, out float snap)
        {
            snap = 0f;
            bool hit = surface(ray, Reach, out var point, out var normal);
            if (!hit) point = ray.origin + ray.direction * Reach;
            bool floor = hit && normal.y > FloorNormal;
            if (hit && !floor && magnet) snap = Straighten(rotation, point, normal, surface);
            var turned = Yaw(snap) * rotation;
            float up = Half(localBox, turned, new Vector3(0f, 1f, 0f));

            Vector3 centre = point;
            if (floor) centre.y += up;
            else
            {
                if (hit) centre = point + normal * Half(localBox, turned, normal);
                if (surface(new Ray(centre, new Vector3(0f, -1f, 0f)), up + Drop, out var below, out _)) centre.y = below.y + up;
            }
            centre.y += raise;

            bool straight = snap != 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                float yaw = Heading(turned);
                for (int side = 0; side < 4; side++)
                {
                    var way = Yaw(yaw + side * 90f) * new Vector3(0f, 0f, 1f);
                    if (!surface(new Ray(centre, way), Half(localBox, turned, way) + (magnet ? Gap : 0f), out var at, out var n)
                        || Math.Abs(n.y) > WallNormal) continue;
                    if (magnet && !straight)
                    {
                        float more = Straighten(turned, at, n, surface);
                        if (more != 0f)
                        {
                            straight = true;
                            snap += more;
                            turned = Yaw(more) * turned;
                        }
                    }
                    float move = Half(localBox, turned, n) - Dot(centre - at, n);
                    if (move > 0f || magnet && move > -Gap) centre += new Vector3(n.x, 0f, n.z) * move;
                }
            }
            return centre - turned * localBox.center;
        }

        // The turn that makes a side of the piece parallel to a wall: 0 when it's too far off, or the thing hit isn't flat.
        private static float Straighten(Quaternion rotation, Vector3 at, Vector3 normal, AimSurface surface)
        {
            if (Math.Abs(normal.y) > WallNormal) return 0f;
            var side = new Vector3(normal.z, 0f, -normal.x);
            var back = new Ray(at + side * 0.1f + normal * 0.1f, normal * -1f);
            if (!surface(back, 0.2f, out _, out var beside) || Dot(beside, normal) < 0.999f) return 0f;
            float off = (Degrees(normal) - Heading(rotation)) % 90f;
            if (off > 45f) off -= 90f;
            if (off < -45f) off += 90f;
            return Math.Abs(off) <= AlignWithin ? off : 0f;
        }

        // The compass direction of the piece's most level side: models lie on different axes.
        private static float Heading(Quaternion rotation)
        {
            Vector3 x = rotation * new Vector3(1f, 0f, 0f), y = rotation * new Vector3(0f, 1f, 0f), z = rotation * new Vector3(0f, 0f, 1f);
            var best = z;
            if (Math.Abs(x.y) < Math.Abs(best.y) - 0.01f) best = x;
            if (Math.Abs(y.y) < Math.Abs(best.y) - 0.01f) best = y;
            return Degrees(best);
        }

        private static float Degrees(Vector3 v) => (float)(Math.Atan2(v.x, v.z) * 180.0 / Math.PI);

        private static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

        /// <summary>
        /// Rays close round the view's centre, nearest first, for picking up something small that the dot just misses.
        /// </summary>
        internal static IEnumerable<Ray> Around(Ray ray)
        {
            Vector3 f = ray.direction;
            float flat = (float)Math.Sqrt(f.x * f.x + f.z * f.z);
            var right = flat < 0.001f ? new Vector3(1f, 0f, 0f) : new Vector3(f.z / flat, 0f, -f.x / flat);
            var up = new Vector3(f.y * right.z - f.z * right.y, f.z * right.x - f.x * right.z, f.x * right.y - f.y * right.x);
            foreach (float off in new[] { 0.018f, 0.04f })   // about 1 and 2.3 degrees
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    yield return new Ray(ray.origin, f + right * (float)(Math.Cos(a) * off) + up * (float)(Math.Sin(a) * off));
                }
        }
    }
}
