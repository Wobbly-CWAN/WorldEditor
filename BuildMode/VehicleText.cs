// What the vehicle window, the list and the menu say (no game types: the offline tests compile it).
namespace BuildModeMod
{
    internal static class VehicleText
    {
        internal const string DriveLine = "You can drive it. Next time you play, it's back here.";
        internal const string LoadNote = "It's back at its spot when you load the world again.";
        internal const string ManyLine = "Many vehicles close together can slow the game down.";
        internal const int Many = 40;   // more than this near the player, and the tab says so
        internal const string ParkLabel = "Park here", BackLabel = "Back to its spot";
        internal const string AwayState = "Not at its spot";

        internal static string BackDone(string name) => name + " is back at its spot.";
    }
}
