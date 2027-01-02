using System.Collections.Generic;
using System.Linq;
using BuildModeSelfTest;
using Xunit;

namespace BuildModeTests
{
    /// <summary>s:gamelooks' verdicts: none of them passes when nothing was seen.</summary>
    public class GameLooksRulesTests
    {
        // A car from 120 m before the marker to 15 m past it, a sample every metre.
        private static List<GameLooksRules.Step> Steps(float end = -15f, float from = 120f, System.Func<float, float> speed = null,
            System.Func<float, float> yaw = null)
        {
            var steps = new List<GameLooksRules.Step>();
            for (float along = from; along >= end; along -= 1f)
                steps.Add(new GameLooksRules.Step { Along = along, Speed = speed?.Invoke(along) ?? 40f, Yaw = yaw?.Invoke(along) ?? 0f });
            return steps;
        }

        private static List<GameLooksRules.Pass> Three(List<GameLooksRules.Step> steps) =>
            Enumerable.Range(0, 3).Select(_ => GameLooksRules.Judge(steps)).ToList();

        [Fact]
        public void A_pass_counts_only_past_the_marker()
        {
            Assert.True(GameLooksRules.Judge(Steps()).Reached);
            Assert.False(GameLooksRules.Judge(Steps(end: 70f)).Reached);
            Assert.False(GameLooksRules.Judge(Steps(end: -2f)).Reached);
            Assert.False(GameLooksRules.Judge(Steps(from: 3f)).Reached);   // it started at the marker
            Assert.False(GameLooksRules.Judge(new List<GameLooksRules.Step>()).Reached);
        }

        [Fact]
        public void Stopped_cars_are_no_pass()
        {
            var good = Three(Steps());
            Assert.Null(GameLooksRules.Drive(good, good));
            var stopped = Three(Steps(end: 70f));
            Assert.NotNull(GameLooksRules.Drive(good, stopped));
            Assert.NotNull(GameLooksRules.Drive(stopped, good));
            Assert.NotNull(GameLooksRules.Drive(good, good.Take(2).ToList()));
            Assert.NotNull(GameLooksRules.Drive(new List<GameLooksRules.Pass>(), new List<GameLooksRules.Pass>()));
        }

        [Fact]
        public void A_slowed_or_pushed_car_is_caught()
        {
            var good = Three(Steps());
            Assert.NotNull(GameLooksRules.Drive(good, Three(Steps(speed: a => a <= 2f ? 37f : 40f))));
            // Slow all along, no step: the speed at the marker tells.
            Assert.NotNull(GameLooksRules.Drive(good, Three(Steps(speed: a => 38f))));
            // A dip and back before the marker: only the step tells.
            Assert.NotNull(GameLooksRules.Drive(good, Three(Steps(speed: a => a == 5f ? 38f : 40f))));
            Assert.NotNull(GameLooksRules.Drive(good, Three(Steps(yaw: a => a < 0f ? 8f : 0f))));
            Assert.Null(GameLooksRules.Drive(good, Three(Steps(yaw: a => a < 0f ? 2f : 0f))));
            // Far from the marker nothing counts.
            Assert.Null(GameLooksRules.Drive(good, Three(Steps(speed: a => a > 60f ? 40f + (a % 2f) * 3f : 40f))));
            // 359 to 1 degree is 2 degrees.
            Assert.Null(GameLooksRules.Drive(good, Three(Steps(yaw: a => a < 0f ? 1f : 359f))));
        }

        [Fact]
        public void Every_wants_all_of_them()
        {
            Assert.Null(GameLooksRules.Every(2, new string[] { null, null }));
            Assert.NotNull(GameLooksRules.Every(2, new string[] { null, "no" }));
            Assert.NotNull(GameLooksRules.Every(2, new string[] { null }));
            Assert.NotNull(GameLooksRules.Every(0, new string[0]));
        }

        [Fact]
        public void A_walk_goes_through()
        {
            Assert.Null(GameLooksRules.Walked(20f, -8f));
            Assert.NotNull(GameLooksRules.Walked(20f, 20f));
            Assert.NotNull(GameLooksRules.Walked(20f, 1f));
            Assert.NotNull(GameLooksRules.Walked(-8f, -8f));
        }

        [Fact]
        public void Answers_are_counted_and_read()
        {
            const string yes = "true|nil", full = "false|too many at once";
            Assert.Null(GameLooksRules.Answers(new[] { yes, yes, full }, 3, 2));
            Assert.NotNull(GameLooksRules.Answers(new[] { yes, yes, yes }, 3, 2));
            Assert.NotNull(GameLooksRules.Answers(new[] { yes, full, full }, 3, 2));
            Assert.NotNull(GameLooksRules.Answers(new[] { yes, "false|no world is loaded" }, 2, 2));
            Assert.NotNull(GameLooksRules.Answers(new[] { yes }, 2, 2));
            Assert.NotNull(GameLooksRules.Answers(new string[0], 0, 0));
        }

        [Fact]
        public void The_rings_boosts_are_gone_and_the_games_own_stay()
        {
            var ramps = Enumerable.Range(0, 16).Select(i => $"WobblyIsland_Extra/BoatRace/Ramps/BoatRamp ({i})/RaceTrigger").ToList();
            Assert.Null(GameLooksRules.Boosts(3, 3, ramps));
            Assert.NotNull(GameLooksRules.Boosts(0, 0, ramps));
            Assert.NotNull(GameLooksRules.Boosts(2, 3, ramps));
            Assert.NotNull(GameLooksRules.Boosts(3, 2, ramps));
            Assert.NotNull(GameLooksRules.Boosts(3, 3, ramps.Concat(new[] { "Speed_Boost_Ring(Clone)" }).ToList()));
        }

        [Fact]
        public void Gone_needs_something_to_go()
        {
            Assert.Null(GameLooksRules.Left(4, 2, 2));
            Assert.Null(GameLooksRules.Left(7, 0, 0));
            Assert.NotNull(GameLooksRules.Left(4, 4, 2));
            Assert.NotNull(GameLooksRules.Left(4, 1, 2));
            Assert.NotNull(GameLooksRules.Left(0, 0, 0));
            Assert.NotNull(GameLooksRules.Left(2, 2, 2));
        }
    }
}
