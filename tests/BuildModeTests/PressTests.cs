using BuildModeMod;
using Xunit;

public class PressTests
{
    [Fact]
    public void AQuickSecondPressIsIgnoredAndALaterOneCounts()
    {
        const float letGo = 100f;
        Assert.True(Presses.TooSoon(letGo, letGo));
        Assert.True(Presses.TooSoon(letGo, letGo + 0.39f));
        Assert.False(Presses.TooSoon(letGo, letGo + 0.41f));
        Assert.False(Presses.TooSoon(0f, 30f));   // nothing let go yet
    }

    [Fact]
    public void TheTurnButtonOfAnotherOneDoesNothingUntilLetGo()
    {
        bool waiting = true;
        Assert.True(Presses.TurnBlocked(ref waiting, 0.1f, false));
        Assert.True(Presses.TurnBlocked(ref waiting, 0.5f, false));
        Assert.True(Presses.TurnBlocked(ref waiting, 0f, true));   // the release's tap
        Assert.False(Presses.TurnBlocked(ref waiting, 0f, false));
        Assert.False(Presses.TurnBlocked(ref waiting, 0.3f, false));   // the next press turns
    }
}
