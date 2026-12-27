using Xunit;

namespace BuildModeMod.Tests
{
    public class TuneRulesTests
    {
        private static float Amount(bool tapped, float held, bool wheeled) => TuneRules.Amount(tapped, held, wheeled, 1f, 45f, 5f, 0.1f);

        [Fact]
        public void ATapIsOneStepAHoldGoesOnAndTheWheelHasItsNotch()
        {
            Assert.Equal(1f, Amount(true, 0f, false));
            Assert.Equal(0f, Amount(false, 0.1f, false));   // still perhaps a tap
            Assert.Equal(4.5f, Amount(false, 0.3f, false), 3);
            Assert.Equal(5f, Amount(false, 0f, true));
            Assert.Equal(0f, Amount(false, 0f, false));
        }

        [Fact]
        public void TheDistanceShown()
        {
            Assert.Equal("", TuneRules.Distance(0.004f));
            Assert.Equal("2 cm", TuneRules.Distance(0.02f));
            Assert.Equal("45 cm", TuneRules.Distance(0.45f));
            Assert.Equal("1.2 m", TuneRules.Distance(1.2f));
        }

        [Fact]
        public void TheAngleShownIsTheLargestTurn()
        {
            Assert.Equal("", TuneRules.Angle(0.2f, -0.3f, 0f));
            Assert.Equal("14\u00B0 to the side", TuneRules.Angle(-14f, 3f, 10f));
            Assert.Equal("8\u00B0 forward", TuneRules.Angle(0f, 8f, 1f));
            Assert.Equal("8\u00B0 back", TuneRules.Angle(0f, -8f, 1f));
            Assert.Equal("20\u00B0 turned", TuneRules.Angle(1f, 1f, -20f));
        }

        [Fact]
        public void TheTitleSaysWhichAndHowMuch()
        {
            Assert.Equal("Fine tune position", TuneRules.Title(false, ""));
            Assert.Equal("Fine tune rotation: 14\u00B0 to the side", TuneRules.Title(true, "14\u00B0 to the side"));
        }

        [Fact]
        public void ButtonsAreUpOnlyWhenNothingOfThePressIsLeft()
        {
            Assert.True(TuneRules.ButtonsUp(0f, 0f, 0f, false, false, false));
            Assert.False(TuneRules.ButtonsUp(0.1f, 0f, 0f, false, false, false));
            Assert.False(TuneRules.ButtonsUp(0f, 0f, 0.1f, false, false, false));
            Assert.False(TuneRules.ButtonsUp(0f, 0f, 0f, false, true, false));
        }

        [Fact]
        public void TheWayMostOfAMoveWentLights()
        {
            Assert.Equal(1, TuneRules.Strongest(0.5f, 0.1f, 0.2f));
            Assert.Equal(-2, TuneRules.Strongest(0f, -0.1f, 0.05f));
            Assert.Equal(-3, TuneRules.Strongest(0.1f, 0f, -0.2f));
            Assert.Equal(0, TuneRules.Strongest(0f, 0f, 0f));
        }

        [Fact]
        public void ALeanToTheSideGoesRoundTheLineAhead()
        {
            Assert.Equal(TuneRules.AboutAhead, TuneRules.Ring(1f, 0.2f));
            Assert.Equal(TuneRules.AboutSide, TuneRules.Ring(0f, -1f));
            Assert.Equal(0.6f, TuneRules.Reach(0.05f));
            Assert.Equal(6f, TuneRules.Reach(40f));
        }
    }
}
