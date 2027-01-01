using BuildModeSelfTest;
using Xunit;

public class RunWordsTests
{
    [Theory]
    [InlineData("runa")]
    [InlineData("runa2")]
    [InlineData("runb")]
    [InlineData("runb loop")]
    [InlineData("runb2")]
    [InlineData("runc")]
    [InlineData("runb2 full")]
    [InlineData("runb2,full")]
    [InlineData("full runb2")]
    [InlineData("runz")]
    [InlineData("RunB2")]
    public void A_run_list_gets_a_new_world_and_the_gate(string only)
    {
        Assert.True(RunWords.NewWorld(only));
        Assert.True(RunWords.Gated(only));
    }

    [Fact]
    public void The_catalogue_probe_gets_a_new_world_and_no_gate()
    {
        Assert.True(RunWords.NewWorld("catalogue"));
        Assert.False(RunWords.Gated("catalogue"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("probes")]
    [InlineData("shapes")]
    [InlineData("sea")]
    [InlineData("sea:2 sea:7")]
    [InlineData("spawn")]
    [InlineData("spawn:14 sea:2 missions")]
    [InlineData("platform")]
    [InlineData("new")]
    [InlineData("missions")]
    [InlineData("loop")]
    [InlineData("full")]
    public void The_other_words_play_the_world_in_the_slot(string only)
    {
        Assert.False(RunWords.NewWorld(only));
        Assert.False(RunWords.Gated(only));
    }
}
