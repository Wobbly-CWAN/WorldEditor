// The keys of the Build window, in one place: nothing else in it names one. No game types.
using ModdingToolkit;

namespace BuildModeMod
{
    internal static class MenuKeys
    {
        /// <summary>Opens the Build menu: Tab on a keyboard, and C as before; Y on a pad.</summary>
        internal const ModFlyButton Open = ModFlyButton.Menu;
        internal const ModFlyButton OldOpen = ModFlyButton.Extra2;

        internal static bool Pressed(ModFlyCamera camera) => camera.Pressed(Open) || camera.Pressed(OldOpen);
        internal const string OpenText = "Build menu";
        /// <summary>What the window's hints call a press on a picture, its second button, and Q/E or LB/RB.</summary>
        internal const string PickText = "Take it", ColoursText = "Its colours", TabsText = "Kind";

        /// <summary>The line under the pictures while neither the mouse nor the cursor is on one: "Furniture: 110 things".</summary>
        internal static string RestText(string title, int count) => title + ": " + (count == 1 ? "1 thing" : count + " things");
    }
}
