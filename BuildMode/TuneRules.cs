// What fine tuning's buttons and numbers mean: no game or Unity types, the offline tests compile it.
using System;
using System.Globalization;

namespace BuildModeMod
{
    internal static class TuneRules
    {
        /// <summary>Held longer than this, a button goes on; let go sooner, it's one step.</summary>
        internal const float HoldAfter = 0.25f;

        /// <summary>
        /// How much one button asks for in this frame: a step for a tap, a little each frame while held, a notch of the
        /// wheel; 0 for nothing.
        /// </summary>
        internal static float Amount(bool tapped, float heldFor, bool wheeled, float step, float aSecond, float notch, float seconds)
        {
            if (tapped) return step;
            if (heldFor > HoldAfter) return aSecond * seconds;
            return wheeled ? notch : 0f;
        }

        /// <summary>A notch of the wheel in degrees: with Shift a tenth.</summary>
        internal static float Notch(bool fine) => fine ? 0.1f : 1f;

        /// <summary>
        /// What Q or E, LT or RT asks for in this frame: a step when let go soon, a little each frame while held.
        /// <paramref name="held"/> is for how long it has been down; below zero it has to be seen up first. <paramref name="real"/> is
        /// the frame in real seconds: on a slow PC the game's clock lags, and a hold would pass for a tap.
        /// </summary>
        internal static float Key(bool down, ref float held, float step, float aSecond, float seconds, float real)
        {
            if (held < 0f)
            {
                if (!down) held = 0f;
                return 0f;
            }
            if (down)
            {
                held += real;
                return held > HoldAfter ? aSecond * seconds : 0f;
            }
            float tap = held > 0f && held <= HoldAfter ? step : 0f;
            held = 0f;
            return tap;
        }

        /// <summary>The rings: about the line to the side (leaning forward or back), about up, about the line ahead.</summary>
        internal const int AboutSide = 1, AboutUp = 2, AboutAhead = 3;

        /// <summary>The ring a lean goes round: to the side is about the line ahead.</summary>
        internal static int Ring(float side, float forward) => Math.Abs(side) > Math.Abs(forward) ? AboutAhead : AboutSide;

        /// <summary>
        /// The way most of a move went: 1 to the side, 2 up, 3 ahead, below zero the other way; 0 for no move.
        /// </summary>
        internal static int Strongest(float side, float up, float ahead)
        {
            float a = Math.Abs(side), b = Math.Abs(up), c = Math.Abs(ahead);
            float most = Math.Max(a, Math.Max(b, c));
            if (most < 1e-6f) return 0;
            return a == most ? Math.Sign(side) : b == most ? 2 * Math.Sign(up) : 3 * Math.Sign(ahead);
        }

        /// <summary>How far an arrow or a ring goes from the middle of a thing that reaches this far.</summary>
        internal static float Reach(float half) => Math.Max(0.6f, Math.Min(6f, half + 0.45f));

        /// <summary>"45 cm", "1.2 m"; empty under half a centimetre.</summary>
        internal static string Distance(float metres)
        {
            if (metres < 0.005f) return "";
            int cm = (int)Math.Round(metres * 100f);
            return cm < 100 ? cm.ToString(CultureInfo.InvariantCulture) + " cm" : metres.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        }

        /// <summary>
        /// The largest of the three turns from where it started, in degrees: the top to the side, ahead (back when below
        /// zero), or round; to a tenth under ten degrees, empty under a twentieth.
        /// </summary>
        internal static string Angle(float side, float ahead, float turn)
        {
            float a = Math.Abs(side), b = Math.Abs(ahead), c = Math.Abs(turn);
            float most = Math.Max(a, Math.Max(b, c));
            if (most < 0.05f) return "";
            string degrees = (most < 9.95f ? most.ToString("0.0", CultureInfo.InvariantCulture)
                : ((int)Math.Round(most)).ToString(CultureInfo.InvariantCulture)) + "\u00B0 ";
            return degrees + (a == most ? "to the side" : b == most ? ahead > 0f ? "forward" : "back" : "turned");
        }

        internal static string Title(bool rotating, string amount)
        {
            string name = rotating ? "Fine tune rotation" : "Fine tune position";
            return amount.Length == 0 ? name : name + ": " + amount;
        }

        /// <summary>
        /// Whether a press that began something else is over: nothing of A, B or X is down or just pressed. Until then they
        /// mustn't be read, or the press that chose a row would keep or put back at once.
        /// </summary>
        internal static bool ButtonsUp(float use, float back, float extra, bool usePressed, bool backPressed, bool extraPressed) =>
            use <= 0f && back <= 0f && extra <= 0f && !usePressed && !backPressed && !extraPressed;
    }
}
