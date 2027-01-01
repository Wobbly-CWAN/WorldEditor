using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

namespace BuildModeTests
{
    /// <summary>A two-sided wall's way round and its back, in the code that needs the game to run.</summary>
    public class SideWiringTests
    {
        private static string Source(string name, [CallerFilePath] string here = null) =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode", name));

        [Fact]
        public void The_slot_shows_and_puts_a_two_sided_wall_the_same_way_round()
        {
            string source = Source("Snapping.cs");
            Assert.Contains("if (st.Round) rot = rot * Quaternion.Euler(0f, 180f, 0f);", source);
            Assert.Contains("s.Slots.Piece ? s.Slots.Flip : s.Slots.Round", source);
            Assert.Matches(@"st\.Round = WayRound\(s, slot\);", source);
            Assert.Matches(@"s\.Slots\.Round = WayRound\(s, slot\);\s+Pose\(", source);
        }

        [Theory]
        [InlineData("Again.cs", "Back = look?.Back")]
        [InlineData("BuildMode.cs", "Overlay.DressNew(o, colour, colour2, otherSide)")]
        [InlineData("BuildMode.cs", "NoneLine, hole, turn, back, colour2, ")]   // and a lamp its frame
        [InlineData("BuildMode.cs", "Again.Turn(last.Key, last.Yaw), last.Back, ")]
        [InlineData("BuildMode.cs", "Again.Turn(key, Again.YawOf(pointed)), look.Back, ")]
        [InlineData("BuildMode.cs", "Back = look.Back, Size")]
        [InlineData("BuildMode.cs", "next.Hole, null, next.Back, ")]
        public void Another_one_like_it_takes_the_back(string file, string code) => Assert.Contains(code, Source(file));
    }
}
