using System;
using System.Collections.Generic;
using UnityEngine;
using BuildModeMod;
using Xunit;

namespace BuildModeTests
{
    public class AimTests
    {
        [Fact]
        public void LowestOfARamp()
        {
            Assert.Equal(-1.6f, Aim.LowestFlight(1.8f), 3);
            Assert.Equal(-2.1f, Aim.LowestFlight(2.3f), 3);
        }

        private static readonly Quaternion Straight = new Quaternion(0f, 0f, 0f, 1f);
        private static readonly Quaternion QuarterTurn = new Quaternion(0f, (float)Math.Sin(Math.PI / 4), 0f, (float)Math.Cos(Math.PI / 4));

        // 2 m wide, 1 m high, 0.8 m deep, its middle 0.5 m above and 0.2 m ahead of the pivot.
        private static readonly Bounds Box = new Bounds(new Vector3(0f, 0.5f, 0.2f), new Vector3(2f, 1f, 0.8f));

        private static readonly Ray View = new Ray(new Vector3(0f, 2f, 0f), new Vector3(0f, -0.2f, 1f));

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static void Near(Vector3 want, Vector3 got)
        {
            Assert.Equal(want.x, got.x, 3);
            Assert.Equal(want.y, got.y, 3);
            Assert.Equal(want.z, got.z, 3);
        }

        /// <summary>A surface for each cast in turn; null is a miss. Records what was asked.</summary>
        private sealed class Surface
        {
            private readonly Queue<(Vector3 point, Vector3 normal)?> answers;
            internal readonly List<(Ray ray, float range)> Asked = new List<(Ray, float)>();
            internal Surface(params (Vector3, Vector3)?[] hits) => answers = new Queue<(Vector3 point, Vector3 normal)?>(hits);

            internal bool Cast(Ray ray, float range, out Vector3 point, out Vector3 normal)
            {
                Asked.Add((ray, range));
                var hit = answers.Count > 0 ? answers.Dequeue() : null;
                point = hit?.point ?? default;
                normal = hit?.normal ?? default;
                return hit != null;
            }
        }

        [Fact]
        public void OverTheSeaItGoesWhereTheViewCrossesItsHeight()
        {
            // 10 m above the level, 1 down for 2 along: 20 m off.
            Near(V(1f, 8f, 22f), Aim.Sea(new Ray(V(1f, 18f, 2f), V(0f, -1f, 2f)), 8f));
            Near(V(21f, 8f, 2f), Aim.Sea(new Ray(V(1f, 18f, 2f), V(2f, -1f, 0f)), 8f));
        }

        [Theory]
        [InlineData(0f, 18f)]      // level
        [InlineData(0.5f, 18f)]    // up
        [InlineData(-0.1f, 18f)]   // crosses 100 m off
        [InlineData(-0.5f, 5f)]    // down from under the height
        public void OverTheSeaElseItGoes25MetresAhead(float down, float from) =>
            Near(V(1f, 8f, 27f), Aim.Sea(new Ray(V(1f, from, 2f), V(0f, down, 1f)), 8f));

        [Fact]
        public void OverTheSeaItIsAtMost40MetresOffAlongTheGround()
        {
            Near(V(0f, 8f, 39f), Aim.Sea(new Ray(V(0f, 18f, 0f), V(0f, -10f, 39f)), 8f));
            Near(V(0f, 8f, 25f), Aim.Sea(new Ray(V(0f, 18f, 0f), V(0f, -10f, 41f)), 8f));
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(-1f)]
        public void OverTheSeaStraightUpOrDownItIsRightThere(float way) =>
            Near(V(3f, 8f, 4f), Aim.Sea(new Ray(V(3f, 18f, 4f), V(0f, way, 0f)), 8f));

        [Fact]
        public void OnAFloorTheBoxStandsOnThePoint()
        {
            var s = new Surface((V(3f, 1f, 4f), V(0f, 1f, 0f)));
            Near(V(3f, 1f, 3.8f), Aim.Place(View, Box, Straight, 0f, false, s.Cast, out _));
            Assert.Equal(8f, s.Asked[0].range);
        }

        [Fact]
        public void TurnedItsMiddleAndSizeTurnWithIt()
        {
            Assert.Equal(0.4f, Aim.Half(Box, QuarterTurn, V(1f, 0f, 0f)), 3);
            Assert.Equal(0.5f, Aim.Half(Box, QuarterTurn, V(0f, 1f, 0f)), 3);
            Assert.Equal(1f, Aim.Half(Box, QuarterTurn, V(0f, 0f, 1f)), 3);
            var s = new Surface((V(3f, 1f, 4f), V(0f, 1f, 0f)));
            Near(V(2.8f, 1f, 4f), Aim.Place(View, Box, QuarterTurn, 0f, false, s.Cast, out _));
        }

        [Fact]
        public void AtAWallItIsPushedOutAndSetOnWhatIsBelow()
        {
            var s = new Surface((V(0f, 1.6f, 5f), V(0f, 0f, -1f)), (V(0f, 0f, 4.6f), V(0f, 1f, 0f)));
            Near(V(0f, 0f, 4.4f), Aim.Place(View, Box, Straight, 0f, false, s.Cast, out _));
            // Down from the pushed-out middle, to 20 m under the box.
            Near(V(0f, 1.6f, 4.6f), s.Asked[1].ray.origin);
            Near(V(0f, -1f, 0f), s.Asked[1].ray.direction);
            Assert.Equal(20.5f, s.Asked[1].range, 3);
        }

        [Fact]
        public void AtAWallWithNothingBelowItStaysAtThatHeight()
        {
            var s = new Surface((V(0f, 8f, 5f), V(0f, 0f, -1f)), null);
            Near(V(0f, 7.5f, 4.4f), Aim.Place(View, Box, Straight, 0f, false, s.Cast, out _));
        }

        [Fact]
        public void HittingNothingItIsEightMetresAheadOnWhatIsBelow()
        {
            var ray = new Ray(V(1f, 2f, 3f), V(0f, 0f, 1f));
            Near(V(1f, 1.5f, 10.8f), Aim.Place(ray, Box, Straight, 0f, false, new Surface((ValueTuple<Vector3, Vector3>?)null).Cast, out _));
            var s = new Surface(null, (V(1f, 0f, 11f), V(0f, 1f, 0f)));
            Near(V(1f, 0f, 10.8f), Aim.Place(ray, Box, Straight, 0f, false, s.Cast, out _));
        }

        // Ground of this height under each place, whatever the ray; the view (not straight down) hits where it's told.
        private static AimSurface Ground(Vector3? view, Func<float, float, float?> height) =>
            (Ray ray, float range, out Vector3 point, out Vector3 normal) =>
            {
                normal = V(0f, 1f, 0f);
                point = default;
                if (ray.direction.y > -0.99f)
                {
                    point = view ?? default;
                    return view != null;
                }
                var y = height(ray.origin.x, ray.origin.z);
                if (y == null || ray.origin.y < y || ray.origin.y - range > y) return false;
                point = V(ray.origin.x, y.Value, ray.origin.z);
                return true;
            };

        private static readonly Vector2 Half = new Vector2(4.4f, 4.4f);

        [Fact]
        public void AHouseStandsAQuarterMetreOverFlatGround() =>
            Near(V(0f, 0.25f, 10f), Aim.Stand(View, Aim.KitReach, Half, 0f, Aim.FloorLift, Ground(V(0f, 0f, 10f), (x, z) => 0f)).Value);

        [Fact]
        public void OnASlopeTheHighestOfTheFootprintWins()
        {
            var at = Aim.Stand(View, Aim.KitReach, Half, 0f, Aim.FloorLift, Ground(V(0f, 1f, 10f), (x, z) => x * 0.1f + 1f)).Value;
            Near(V(0f, 1.44f + 0.25f, 10f), at);
        }

        [Fact]
        public void TheFootprintTurnsWithTheHouse()
        {
            // Only a corner of the turned square reaches as far as 6 m to the side.
            var at = Aim.Stand(View, Aim.KitReach, Half, 45f, Aim.FloorLift, Ground(V(0f, 0f, 10f), (x, z) => x > 6f ? 2f : 0f)).Value;
            Assert.Equal(2.25f, at.y, 3);
        }

        [Fact]
        public void IntoTheSkyItStandsUnderTheEndOfTheView()
        {
            var ray = new Ray(V(1f, 2f, 3f), V(0f, 0f, 1f));
            Near(V(1f, 0.25f, 23f), Aim.Stand(ray, Aim.KitReach, Half, 0f, Aim.FloorLift, Ground(null, (x, z) => 0f)).Value);
            Assert.Null(Aim.Stand(ray, Aim.KitReach, Half, 0f, Aim.FloorLift, Ground(null, (x, z) => null)));
        }

        [Fact]
        public void ACornerOverNothingDoesNotCount() =>
            Near(V(0f, 0.25f, 10f), Aim.Stand(View, Aim.KitReach, Half, 0f, Aim.FloorLift,
                Ground(V(0f, 0f, 10f), (x, z) => x > 4f && z > 14f ? (float?)null : 0f)).Value);

        [Fact]
        public void RaiseIsAddedAndStaysInItsLimits()
        {
            var s = new Surface((V(3f, 1f, 4f), V(0f, 1f, 0f)));
            Near(V(3f, 1.75f, 3.8f), Aim.Place(View, Box, Straight, 0.75f, false, s.Cast, out _));
            float up = 0f, down = 0f;
            Assert.Equal(0.1f, Aim.Raised(0f, 1, Aim.MinRaise));
            for (int i = 0; i < 60; i++) { up = Aim.Raised(up, 1, Aim.MinRaise); down = Aim.Raised(down, -1, Aim.MinRaise); }
            Assert.Equal(5f, up);
            Assert.Equal(-1f, down);
        }

        // 40 m wide, 10 m high, 6 m deep; its pivot is 20 m left of its middle, 2 m above its floor and 1 m behind it.
        private static readonly Bounds Long = new Bounds(new Vector3(20f, 3f, 1f), new Vector3(40f, 10f, 6f));

        [Fact]
        public void ABigThingStandsOnItsBottomWithItsMiddleOnThePoint() =>
            Near(V(-20f, 2f, 29f), Aim.StandBox(View, 30f, Long, Straight, 0f, Ground(V(0f, 0f, 30f), (x, z) => 0f)).Value);

        [Fact]
        public void TurnedItsFootprintTurnsWithIt() =>
            // A quarter turn: its middle is 1 m along x and 20 m back along z from the pivot.
            Near(V(-1f, 2f, 50f), Aim.StandBox(View, 30f, Long, QuarterTurn, 0f, Ground(V(0f, 0f, 30f), (x, z) => 0f)).Value);

        [Fact]
        public void OnASlopeABigThingStandsOnTheHighestGroundAndCanBeLowered()
        {
            var slope = Ground(V(0f, 0f, 30f), (x, z) => x * 0.1f);   // 2 m at its higher end
            Near(V(-20f, 4f, 29f), Aim.StandBox(View, 30f, Long, Straight, 0f, slope).Value);
            Near(V(-20f, 1.5f, 29f), Aim.StandBox(View, 30f, Long, Straight, -2.5f, slope).Value);
        }

        [Fact]
        public void ABigThingIsNeverRoundTheCamera()
        {
            // The view hits the ground 4 m ahead: 3 m deep each way, it goes on until it's 1 m beyond the camera.
            var at = Aim.StandBox(View, 30f, Long, Straight, 0f, Ground(V(0f, 0f, 2f), (x, z) => 0f)).Value;
            Near(V(-20f, 2f, 3f), at);
            Assert.Equal(1f, at.z + Long.center.z - Long.extents.z, 3);   // its near side, the camera at 0
            // From high above it can stand under the camera.
            var high = new Ray(V(0f, 40f, 0f), V(0f, -1f, 0.2f));
            Near(V(-20f, 2f, 1f), Aim.StandBox(high, 60f, Long, Straight, 0f, Ground(V(0f, 0f, 2f), (x, z) => 0f)).Value);
        }

        [Fact]
        public void WithNothingUnderItABigThingHasNoPlace() =>
            Assert.Null(Aim.StandBox(View, 30f, Long, Straight, 0f, Ground(null, (x, z) => null)));

        [Fact]
        public void WhatIsBigAndHowFarItIsCarried()
        {
            Assert.False(Aim.IsBig(new Bounds(V(0f, 0f, 0f), V(8f, 6f, 2f))));
            Assert.True(Aim.IsBig(new Bounds(V(0f, 0f, 0f), V(2f, 8.5f, 2f))));
            Assert.Equal(20f, Aim.BigReach(new Bounds(V(0f, 0f, 0f), V(9f, 1f, 1f))));
            Assert.Equal(30f, Aim.BigReach(Long), 3);
            Assert.Equal(60f, Aim.BigReach(new Bounds(V(0f, 0f, 0f), V(140f, 1f, 1f))));
        }

        [Theory]
        [InlineData(1f, -1f)]
        [InlineData(10f, -2.5f)]
        [InlineData(40f, -5f)]
        public void AStandingThingIsLoweredByAQuarterOfItsHeight(float height, float lowest)
        {
            Assert.Equal(lowest, Aim.LowestRaise(height), 3);
            float down = 0f;
            for (int i = 0; i < 80; i++) down = Aim.Raised(down, -1, Aim.LowestRaise(height));
            Assert.Equal(lowest, down, 3);
        }
    }
}
