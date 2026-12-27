using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using BuildModeMod;
using Xunit;

namespace BuildModeTests
{
    public class VehicleTests
    {
        private const float Sea = 8f;

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Water from z = 10 on, its bed at 2; land before that, at 9.
        private static float? Level(Vector3 p) => p.z >= 10f ? Sea : (float?)null;

        private static bool Ground(Ray ray, float range, out Vector3 point, out Vector3 normal)
        {
            normal = V(0f, 1f, 0f);
            point = default(Vector3);
            Vector3 from = ray.origin, way = ray.direction;
            for (float t = 0f; t <= range; t += 0.05f)
            {
                var p = V(from.x + way.x * t, from.y + way.y * t, from.z + way.z * t);
                if (p.y <= (p.z >= 10f ? 2f : 9f)) { point = p; return true; }
            }
            return false;
        }

        private static float? Water(Vector3 from, Vector3 way) => Aim.Water(new Ray(from, way), Level, Ground);

        [Fact]
        public void OverWaterItsTheWatersHeight()
        {
            // The bed is what's hit, well under the surface.
            Assert.Equal(Sea, Water(V(0f, 18f, 0f), V(0f, -0.6f, 0.8f)));
        }

        [Fact]
        public void OverLandItsCarriedAsAnythingElse()
        {
            Assert.Null(Water(V(0f, 18f, 0f), V(0f, -0.98f, 0.2f)));
        }

        [Fact]
        public void LookingAheadOverOpenWaterItStaysOnIt()
        {
            Assert.Equal(Sea, Water(V(0f, 12f, 20f), V(0f, 0f, 1f)));
            Assert.Null(Water(V(0f, 12f, -40f), V(0f, 0f, 1f)));
        }

        [Fact]
        public void ADryPlaceUnderTheViewIsNoWater()
        {
            // A view from far off: it goes 25 m ahead, where there's a hill under the view.
            bool Hill(Ray ray, float range, out Vector3 point, out Vector3 normal)
            {
                normal = V(0f, 1f, 0f);
                point = V(ray.origin.x, 9f, ray.origin.z);
                if (ray.direction.y == -1f) return true;
                point = V(0f, 2f, 55f);
                return true;
            }
            Assert.Null(Aim.Water(new Ray(V(0f, 20f, 0f), V(0f, -0.2f, 0.98f)), p => Sea, Hill));
        }

        [Theory]
        [InlineData(30f, 0f, 0f)]
        [InlineData(90f, 40f, 0f)]    // on its side
        [InlineData(200f, 0f, 180f)]  // on its roof
        [InlineData(50f, -90f, 0f)]   // nose up
        [InlineData(50f, 90f, 0f)]    // nose down
        public void APickedUpVehicleKeepsOnlyItsHeading(float yaw, float pitch, float roll)
        {
            Quaternion About(Vector3 axis, float degrees)
            {
                double half = degrees * Math.PI / 360.0;
                float s = (float)Math.Sin(half);
                return new Quaternion(axis.x * s, axis.y * s, axis.z * s, (float)Math.Cos(half));
            }
            // Nose up or down there's no roll to speak of; on its side the pitch is the roll.
            var tilt = yaw == 90f ? About(V(0f, 0f, 1f), pitch) : About(V(1f, 0f, 0f), pitch) * About(V(0f, 0f, 1f), roll);
            var level = Aim.Level(Aim.Yaw(yaw) * tilt);
            var want = Aim.Yaw(yaw) * V(0f, 0f, 1f);
            var got = level * V(0f, 0f, 1f);
            Assert.Equal(want.x, got.x, 3);
            Assert.Equal(0f, got.y, 3);
            Assert.Equal(want.z, got.z, 3);
        }

        [Fact]
        public void TextsAreShortAndPlain()
        {
            var texts = typeof(VehicleText).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(f => f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue())
                .Append(VehicleText.BackDone("Monster Truck Statue")).ToList();
            Assert.True(texts.Count >= 7);
            Assert.All(texts, t =>
            {
                Assert.InRange(t.Length, 1, 59);
                Assert.DoesNotContain("—", t);
                Assert.DoesNotContain(" - ", t);
            });
        }
    }
}
