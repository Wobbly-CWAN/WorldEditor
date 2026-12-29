// Copy, and the last thing again (Z, LB): when a press counts and how the new one is turned. No game types: the offline
// tests compile it.
using System;

namespace BuildModeMod
{
    internal static class AgainRules
    {
        internal const string CopyText = "Copy", CopyLine = "That can't be copied.";
        // A keyboard has no picture for Z alone, so the key is in the words; a pad's hint has LB before it.
        internal const string KeysText = "Z  Last thing again", PadText = "Last thing again";

        /// <summary>
        /// The middle mouse button or Z counts: went down, on the keyboard player's side, nobody typing, no window open and
        /// nothing in the hand or on its way.
        /// </summary>
        internal static bool Counts(bool down, bool keyboard, bool typing, bool window, bool handFull) =>
            down && keyboard && !typing && !window && !handFull;

        /// <summary>Z alone: with Ctrl it's undo, also in the frame Ctrl goes up.</summary>
        internal static bool Alone(bool ctrl, bool ctrlBefore) => !ctrl && !ctrlBefore;

        /// <summary>A shoulder button's press that isn't the wheel, which counts as one too.</summary>
        internal static bool Button(bool pressed, bool wheeled) => pressed && !wheeled;

        /// <summary>
        /// The key labelled Z, by the scan code the layout has for it, as the place a US keyboard names: 'Z', 'Y' (QWERTZ),
        /// or none when it's where W is (AZERTY): there it flies forward. Without physical keys a KeyCode names the label.
        /// </summary>
        internal static char? ZPlace(uint scanCode, bool physical) =>
            !physical ? 'Z' : scanCode == 0x15 ? 'Y' : scanCode == 0x11 ? (char?)null : 'Z';

        /// <summary>The heading of a rotation, in degrees from 0 to 360, however far it's tipped or rolled.</summary>
        internal static float Yaw(float x, float y, float z, float w)
        {
            double ahead = 1 - 2 * (x * x + y * y), side = 2 * (x * z + w * y);
            // Pointing straight up or down, the right hand side still says where it faces.
            if (ahead * ahead + side * side < 1e-4)
            {
                double rx = 1 - 2 * (y * y + z * z), rz = 2 * (x * z - w * y);
                ahead = rx;
                side = -rz;
            }
            double yaw = Math.Atan2(side, ahead) * 180 / Math.PI;
            return (float)(yaw < 0 ? yaw + 360 : yaw);
        }

        /// <summary>
        /// The turn a new one starts with, or null to face the camera: what hangs on a wall or under a ceiling keeps its own
        /// turn, which would else count twice.
        /// </summary>
        internal static float? Turn(bool hangs, float yaw) => hangs ? (float?)null : yaw;

        /// <summary>
        /// The next one that came by itself and was never turned faces the camera: cancelled or deleted from the hand, it doesn't
        /// replace the turn of the one that was put down.
        /// </summary>
        internal static float Kept(bool cameByItself, string key, float yaw, string lastKey, float lastYaw) =>
            cameByItself && key == lastKey ? lastYaw : yaw;
    }
}
