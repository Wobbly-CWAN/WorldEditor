// The friend's side of the shared round's rows with a made-up friend that answers, answers wrongly and stays silent.
using System;
using System.Collections;
using System.Collections.Generic;
using BuildModeSelfTest;
using Round;
using Xunit;

namespace RoundTests
{
    public class FriendTests
    {
        private sealed class Outcome
        {
            internal bool Ok;
            internal string Detail;
        }

        private float now;
        private readonly List<string> log = new List<string>();

        /// <summary>The shape of the other test's friend.</summary>
        private sealed class Made
        {
            internal string Mood = "answers", Lines = "n=1\nBench_1 pos=1.0,2.0,3.0 up=1.00 drawn=1/1";
            private string Answer { get; set; } = "";
            private bool Here => Mood != "gone";

            private IEnumerator Do(string order, Outcome o)
            {
                yield return null;
                while (Mood == "silent") yield return null;
                if (Mood == "throws") throw new InvalidOperationException("boom");
                o.Ok = Mood != "refuses";
                o.Detail = o.Ok ? "done" : "failed: unknown word";
                Answer = Lines;
            }
        }

        private static void Drive(IEnumerator run)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            for (int steps = 0; stack.Count > 0; steps++)
            {
                Assert.True(steps < 100000, "never ends");
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) stack.Push(nested);
            }
        }

        private FriendReply Ask(object friend)
        {
            var reply = new FriendReply();
            Drive(new FriendOver(friend, () => now++).Do("mlist:1:3:2", reply));
            return reply;
        }

        [Fact]
        public void AnAnswerIsReadAndJudged()
        {
            var reply = Ask(new Made());
            Assert.True(reply.Ok, reply.Why);
            var list = FriendRules.List(reply.Lines);
            Assert.Equal(1, FriendRules.At(list, 1f, 2f, 3f, 0.5f));
            Assert.Null(FriendRules.Differ(list, list, 0.5f));
            Assert.Contains("1 only on the host", FriendRules.Differ(list, new List<Seen>(), 0.5f));
            Assert.Equal(1, FriendRules.NotThere(new[] { new[] { 1f, 2f, 3f }, new[] { 1f, 2f, 3f } }, list, 0.5f));
        }

        [Theory]
        [InlineData("silent", "did not answer")]
        [InlineData("refuses", "unknown word")]
        [InlineData("gone", "isn't in the game")]
        [InlineData("throws", "boom")]
        public void NoUsableAnswerSaysWhy(string mood, string why)
        {
            var reply = Ask(new Made { Mood = mood });
            Assert.False(reply.Ok);
            Assert.Contains(why, reply.Why);
        }

        [Fact]
        public void NoFriendSaysSo() => Assert.Contains("no friend", Ask(null).Why);

        [Theory]
        [InlineData("n=2\nBench pos=1,2,3 drawn=1/1")]
        [InlineData("hello")]
        [InlineData("n=1\nBench somewhere")]
        public void AWrongAnswerIsNoList(string lines) => Assert.Null(FriendRules.List(Ask(new Made { Lines = lines }).Lines));

        [Fact]
        public void FeetAndFramesAreReadOrRefused()
        {
            Assert.Equal(20f, FriendRules.Feet(new[] { "feet pos=1.0,20.0,3.0 floor=none" }).Value.Y);
            Assert.Null(FriendRules.Feet(new[] { "feet pos=1.0 floor=2" }));
            Assert.Equal(41.5f, FriendRules.Frames(new[] { "frames n=30 worst_ms=41.5" }).Value.Worst);
            Assert.Null(FriendRules.Frames(new string[0]));
        }

        private sealed class Host
        {
            internal FriendTests T;
            internal object Friend;

            private IEnumerator Row_ask(Outcome o)
            {
                var reply = new FriendReply();
                yield return new FriendOver(Friend, () => T.now++).Do("feet", reply);
                T.log.Add((reply.Ok ? "PASS " : "FAIL ") + "ask: " + reply.Why);
            }

            private IEnumerator Row_next(Outcome o) { T.log.Add("ran next"); yield break; }
        }

        [Fact]
        public void ASilentFriendFailsTheRowWithThatReasonAndTheNextRowRuns()
        {
            var driver = new RoundDriver(new object[] { new Host { T = this, Friend = new Made { Mood = "silent" } } })
            {
                Clock = () => now++,
                Info = log.Add,
                Check = (what, ok, detail) => log.Add((ok ? "PASS " : "FAIL ") + what),
                Skip = (what, why) => log.Add("SKIP " + what),
                Limit = row => 500f,
            };
            Drive(driver.Run(new List<RoundRow> { new RoundRow("ask", 10, "island", "V"), new RoundRow("next", 10, "island", "V") }, "maps"));
            Assert.Contains("FAIL ask: the friend did not answer 'feet' within 30 s", log);
            Assert.Contains("ran next", log);
        }

        [Fact]
        public void ALawnMapIsMovedToTheIsland()
        {
            var moved = FriendRules.Moved("{\"world\": \"empty\", \"details\": {\"title\": \"T\"}, \"items\": [{\"pos\": [1.0, 20.0, -3.5]}]}",
                "island", 600f, -6.5f, -1200f, "Tower island");
            Assert.Contains("\"world\": \"island\"", moved);
            Assert.Contains("\"title\": \"Tower island\"", moved);
            Assert.Contains("\"pos\": [601, 13.5, -1203.5]", moved);
        }
    }
}
