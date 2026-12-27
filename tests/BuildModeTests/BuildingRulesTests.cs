using System.Collections.Generic;
using BuildModeMod;
using Xunit;

public class BuildingRulesTests
{
    private static BuildingRules.Tile Tile(float x, float z, float yaw = 0f, float width = 4f, float depth = 4f) =>
        new BuildingRules.Tile { X = x, Z = z, Yaw = yaw, Width = width, Depth = depth };

    [Fact]
    public void FootprintGoesRoundAllTheTiles()
    {
        BuildingRules.Footprint(new[] { Tile(0, 0), Tile(4, 0), Tile(4, 4) }, out float x, out float z, out float halfX, out float halfZ);
        Assert.Equal(new[] { 2f, 2f, 4f, 4f }, new[] { x, z, halfX, halfZ });
    }

    [Fact]
    public void ATurnedTileHasItsSidesTurned()
    {
        BuildingRules.Footprint(new[] { Tile(0, 0, 90f, 2f, 6f) }, out _, out _, out float halfX, out float halfZ);
        Assert.Equal(3f, halfX, 3);
        Assert.Equal(1f, halfZ, 3);
    }

    [Fact]
    public void APartAloneHasNoBuilding()
    {
        Assert.False(BuildingRules.HasSection(1, 1));
        Assert.True(BuildingRules.HasSection(1, 2));
        Assert.True(BuildingRules.HasSection(24, 32));
        Assert.Equal("Move whole building (24 parts)", BuildingRules.MoveLabel(24));
        Assert.Equal("Move whole building (1 part)", BuildingRules.MoveLabel(1));
    }

    [Fact]
        public void AWallSaysWhatWentWithIt()
        {
            Assert.Equal("Deleted Wall.", BuildingRules.Deleted("Wall", 0));
            Assert.Equal("Deleted Wall and 1 thing on it.", BuildingRules.Deleted("Wall", 1));
            Assert.Equal("Deleted Wall and 2 things on it.", BuildingRules.Deleted("Wall", 2));
        }

        [Fact]
    public void KeepingComesFirstAndFurnitureIsOnlyAskedAboutWhenThereIsSome()
    {
        Assert.Equal(new[] { "Keep it", "Building and furniture", "Only the building" }, BuildingRules.DeleteChoices(3));
        Assert.Equal(new[] { "Keep it", "Delete" }, BuildingRules.DeleteChoices(0));
    }

    [Fact]
    public void TheQuestionSaysHowManyPartsGoAndWhatCantComeBack()
    {
        Assert.Equal("All 8 parts go.", BuildingRules.DeleteText(8, null));
        Assert.Equal("1 part goes. No.", BuildingRules.DeleteText(1, "No."));
    }
}
