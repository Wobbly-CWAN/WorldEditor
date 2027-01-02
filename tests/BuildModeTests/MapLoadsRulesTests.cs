using BuildModeSelfTest;
using Xunit;

namespace BuildModeTests
{
    public class MapLoadsRulesTests
    {
        [Fact]
        public void Words_pick_their_parts()
        {
            Assert.True(MapLoadsRules.Markers(new[] { "s:maploads" }) && MapLoadsRules.Loads(new[] { "s:maploads" }));
            Assert.True(MapLoadsRules.Markers(new[] { "s:maploads-markers" }));
            Assert.False(MapLoadsRules.Loads(new[] { "s:maploads-markers" }));
            Assert.True(MapLoadsRules.Loads(new[] { "s:maploads-loads" }));
            Assert.False(MapLoadsRules.Markers(new[] { "s:maploads-loads" }));
            Assert.False(MapLoadsRules.Markers(new[] { "rund" }));
        }

        [Fact]
        public void The_loads_need_an_empty_stage_and_the_friend_with_one_player()
        {
            Assert.Null(MapLoadsRules.Between(0, 0, 1));
            Assert.NotNull(MapLoadsRules.Between(1, 0, 1));
            Assert.NotNull(MapLoadsRules.Between(0, 1, 1));
            Assert.NotNull(MapLoadsRules.Between(0, 0, 0));
            Assert.NotNull(MapLoadsRules.Between(0, 0, 2));
        }

        [Fact]
        public void A_held_thing_does_not_stand()
        {
            Assert.True(MapLoadsRules.Stands(true, false));
            Assert.False(MapLoadsRules.Stands(true, true));
            Assert.False(MapLoadsRules.Stands(false, false));
        }

        [Fact]
        public void A_turned_piece_has_moved()
        {
            Assert.Equal(0.01f, MapLoadsRules.Moved(0.01f, 0.5f));
            Assert.NotNull(MapLoadsRules.Still(new[] { MapLoadsRules.Moved(0f, 5f) }, 1));
        }

        [Fact]
        public void Nothing_comes_where_players_stand()
        {
            var keep = new[] { (-6f, -8f), (8f, -8f) };
            foreach (var (far, clear, places) in new[] { (false, false, keep), (false, true, keep), (true, false, new[] { (0f, 0f) }) })
                foreach (var s in MapLoadsRules.Spots(far, clear, places))
                    foreach (var k in places)
                        Assert.True((s.X - k.Item1) * (s.X - k.Item1) + (s.Z - k.Item2) * (s.Z - k.Item2) >= 4.5f * 4.5f, $"{s} at {k}");
        }

        [Fact]
        public void The_spots_stay_on_the_flat_field_and_are_enough()
        {
            var near = MapLoadsRules.Spots(false, false, (-6f, -8f), (8f, -8f));
            Assert.True(near.Length >= 500);
            Assert.All(near, s => Assert.True(s.X >= -20f && s.X <= 20f && s.Z >= -60f && s.Z <= 75f, s.ToString()));
            var join = MapLoadsRules.Spots(false, true, (-6f, -8f), (8f, -8f));
            Assert.True(join.Length >= MapLoadsRules.JoinMany, join.Length.ToString());
            Assert.All(join, s => Assert.True(s.Z < -25f || s.Z > 35f, s.ToString()));
            var far = MapLoadsRules.Spots(true, false, (0f, 0f));
            Assert.True(far.Length >= 500);
            Assert.All(far, s => Assert.True(System.Math.Abs(s.X) <= 30f && System.Math.Abs(s.Z) <= 30f, s.ToString()));
        }

        [Fact]
        public void Joining_stays_under_the_most_that_exist() =>
            Assert.True(MapLoadsRules.Pieces + MapLoadsRules.JoinMany <= MapLoadsRules.AroundHost);

        [Fact]
        public void The_far_sites_are_far_and_not_the_roof_or_the_sea()
        {
            double From((float X, float Z) s, float x, float z) => System.Math.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z));
            Assert.All(MapLoadsRules.FarSites, s => Assert.True(From(s, 625f, -1172f) >= 850, s.ToString()));
            Assert.All(MapLoadsRules.FarSites, s => Assert.True(From(s, -1115f, 563f) >= 1000, s.ToString()));
            Assert.DoesNotContain((-296f, -552f), MapLoadsRules.FarSites);
            Assert.DoesNotContain((205f, -1172f), MapLoadsRules.FarSites);
            Assert.True(MapLoadsRules.FarSites.Length >= 3);
        }

        [Fact]
        public void A_car_counts_only_at_speed_and_through_is_per_wall()
        {
            Assert.True(MapLoadsRules.CarCounts(40f));
            Assert.False(MapLoadsRules.CarCounts(29f));
            // Run 0258: into garage and fences the middle stopped 4.30 and 4.16 m short.
            Assert.True(MapLoadsRules.SpeedAt > 4.3f);
            Assert.True(MapLoadsRules.RunsRest(new[] { "rund", MapLoadsRules.Rest }));
            Assert.False(MapLoadsRules.Markers(new[] { MapLoadsRules.Rest }) || MapLoadsRules.Loads(new[] { MapLoadsRules.Rest }));
            Assert.False(MapLoadsRules.RunsRest(new[] { MapLoadsRules.Word }));
            Assert.Equal(22.7f, MapLoadsRules.ThroughAt("tower", 17.7f), 2);
            Assert.Equal(22f, MapLoadsRules.ThroughAt("garage", 20f), 2);
            Assert.Equal(22.8f, MapLoadsRules.ThroughAt("fences", 19.8f), 2);
        }

        private static MapLoadsRules.SpeedLoss Braked(float seconds, float shortBy = 4.3f)
        {
            var loss = new MapLoadsRules.SpeedLoss();
            loss.See(45f, 1f, 20f);
            loss.See(20f, 1f + seconds / 2f, shortBy);
            loss.See(1f, 1f + seconds, shortBy);
            return loss;
        }

        [Fact]
        public void A_car_that_stops_farther_out_never_arrived()
        {
            // Run 0258: stopped at 3.57, 4.30 and 4.16 m.
            Assert.Null(MapLoadsRules.Arrived(4.3f, Braked(0.1f)));
            Assert.StartsWith("never arrived", MapLoadsRules.Arrived(5.2f, Braked(0.1f)));
            Assert.StartsWith("never arrived", MapLoadsRules.Arrived(4.3f, Braked(0.1f, 12f)));
        }

        [Fact]
        public void A_car_that_brakes_slowly_never_arrived()
        {
            Assert.Null(MapLoadsRules.Arrived(4f, Braked(0.9f)));
            Assert.StartsWith("never arrived", MapLoadsRules.Arrived(4f, Braked(1.5f)));
            Assert.StartsWith("never arrived", MapLoadsRules.Arrived(4f, new MapLoadsRules.SpeedLoss()));
        }

        [Fact]
        public void Climbing_needs_grips()
        {
            Assert.Null(MapLoadsRules.Gripped(3));
            Assert.StartsWith("not measured", MapLoadsRules.Gripped(2));
        }

        [Fact]
        public void All_there_needs_something()
        {
            Assert.Null(MapLoadsRules.AllThere(5, 5));
            Assert.NotNull(MapLoadsRules.AllThere(4, 5));
            Assert.NotNull(MapLoadsRules.AllThere(0, 0));
        }

        [Fact]
        public void Still_needs_every_piece()
        {
            Assert.Null(MapLoadsRules.Still(new[] { 0f, 0.04f }, 2));
            Assert.NotNull(MapLoadsRules.Still(new[] { 0f, 0.06f }, 2));
            Assert.NotNull(MapLoadsRules.Still(new[] { 0f, -1f }, 2));
            Assert.NotNull(MapLoadsRules.Still(new[] { 0f }, 2));
            Assert.NotNull(MapLoadsRules.Still(new float[0], 0));
        }

        [Fact]
        public void Reached_means_near_enough()
        {
            Assert.Null(MapLoadsRules.Reached(1f, 1.5f));
            Assert.Null(MapLoadsRules.Reached(-2f, 1.5f));
            Assert.NotNull(MapLoadsRules.Reached(8f, 1.5f));
        }

        [Fact]
        public void The_garage_counts_only_when_somebody_got_in()
        {
            Assert.Null(MapLoadsRules.Garage(3f, -6.4f, 6.4f));
            Assert.StartsWith("not measured", MapLoadsRules.Garage(-7f, -6.4f, 6.4f));
            Assert.StartsWith("out of the back", MapLoadsRules.Garage(9f, -6.4f, 6.4f));
        }
    }
}
