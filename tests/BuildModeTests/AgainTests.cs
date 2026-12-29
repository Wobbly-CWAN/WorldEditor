using System;
using BuildModeMod;
using Xunit;

// Copy, and the last thing again (AgainRules.cs): the words, which presses count, and how the new one is turned.
public class AgainTests
{
    // Turned by `yaw` about the upright, then tipped forward by `tip` about its own side.
    private static float YawOf(double yaw, double tip)
    {
        double y = yaw * Math.PI / 360, x = tip * Math.PI / 360;
        return AgainRules.Yaw((float)(Math.Cos(y) * Math.Sin(x)), (float)(Math.Sin(y) * Math.Cos(x)),
            (float)(-Math.Sin(y) * Math.Sin(x)), (float)(Math.Cos(y) * Math.Cos(x)));
    }

    [Fact]
    public void CopyIsSaid()
    {
        Assert.Equal("Copy", AgainRules.CopyText);
        Assert.Equal("That can't be copied.", AgainRules.CopyLine);
        Assert.Equal("Z  Last thing again", AgainRules.KeysText);
        Assert.Equal("Last thing again", AgainRules.PadText);
    }

    [Fact]
    public void AMiddleClickCopiesOnce()
    {
        // The frame it goes down, then the frames it's held, then the copy is in the hand.
        Assert.True(AgainRules.Counts(true, true, false, false, false));
        Assert.False(AgainRules.Counts(false, true, false, false, false));
        Assert.False(AgainRules.Counts(true, true, false, false, true));
    }

    [Theory]
    [InlineData(false, false, false, false)]   // a pad player
    [InlineData(true, true, false, false)]   // typing
    [InlineData(true, false, true, false)]   // a window
    [InlineData(true, false, false, true)]   // something in the hand
    public void NothingElseCounts(bool keyboard, bool typing, bool window, bool handFull) =>
        Assert.False(AgainRules.Counts(true, keyboard, typing, window, handFull));

    [Fact]
    public void CtrlZIsOnlyUndo()
    {
        Assert.True(AgainRules.Alone(false, false));
        Assert.False(AgainRules.Alone(true, false));
        Assert.False(AgainRules.Alone(true, true));
        Assert.False(AgainRules.Alone(false, true));   // the frame Ctrl goes up
    }

    [Fact]
    public void TheWheelIsNoShoulderButton()
    {
        Assert.True(AgainRules.Button(true, false));
        Assert.False(AgainRules.Button(true, true));
        Assert.False(AgainRules.Button(false, false));
    }

    [Fact]
    public void ZIsTheKeyThatSaysZ()
    {
        Assert.Equal('Z', AgainRules.ZPlace(0x2C, true));
        Assert.Equal('Y', AgainRules.ZPlace(0x15, true));   // QWERTZ
        Assert.Null(AgainRules.ZPlace(0x11, true));   // AZERTY: it flies forward
        Assert.Equal('Z', AgainRules.ZPlace(0, true));
        Assert.Equal('Z', AgainRules.ZPlace(0x15, false));
    }

    [Theory]
    [InlineData(37, 20)]
    [InlineData(37, 0)]
    [InlineData(215, -35)]
    [InlineData(37, 90)]
    public void CopyKeepsOnlyTheYaw(double yaw, double tip) => Assert.Equal((float)yaw, YawOf(yaw, tip), 2);

    [Fact]
    public void HangingThingsKeepTheirOwnTurn()
    {
        Assert.Null(AgainRules.Turn(true, 37f));
        Assert.Equal(37f, AgainRules.Turn(false, 37f));
    }

    // A chair put down turned 45, the next one comes by itself facing the camera and is cancelled.
    [Fact]
    public void TheNextOneThatCameByItselfLeavesTheTurnAlone()
    {
        Assert.Equal(45f, AgainRules.Kept(true, "chair", 0f, "chair", 45f));
        Assert.Equal(90f, AgainRules.Kept(false, "chair", 90f, "chair", 45f));   // turned by the player
        Assert.Equal(10f, AgainRules.Kept(true, "table", 10f, "chair", 45f));
        Assert.Equal(10f, AgainRules.Kept(true, "chair", 10f, null, 0f));
    }
}
