// How wide a text is in the Change window's rows, and the room a row has for it: a row cuts a text that is longer, and a
// button row draws a long value over its label. No game, Unity or toolkit types.
using System;

namespace BuildModeMod
{
    internal static class RowText
    {
        // The toolkit's row sizes (0.7.2, KitLayout), in its own units, which are the same at every screen size.
        internal const float LabelSize = 36f, ValueSize = 32f, ArrowSize = 28f, HelpSize = 26f;
        internal const float ArrowValue = 140f;   // an arrow row's widest value
        internal const float HelpRoom = 490f;     // the help line of the small window
        // A button row of 520 with an icon, less what's left and right of the label and the value and between them; and the
        // widest and narrowest value it makes room for (260 and 120, of which 2 are to spare).
        private const float LabelAndValue = 386f, WidestValue = 258f, NarrowestValue = 118f;

        // The advances of the game's font, Lavi SDF, for ' ' to '~', in tenths at size 50.
        private static readonly short[] Advance =
        {
            176, 144, 198, 347, 310, 405, 338, 112, 219, 213, 218, 403, 112, 227, 136, 230, 333, 247, 321,
            319, 255, 337, 294, 318, 259, 294, 118, 125, 284, 290, 284, 236, 475, 297, 343, 349, 345, 302,
            291, 325, 323, 209, 230, 315, 267, 421, 374, 367, 312, 366, 322, 310, 307, 308, 328, 422, 363,
            304, 359, 212, 235, 208, 318, 276, 318, 260, 276, 250, 269, 246, 178, 299, 235, 101, 115, 228,
            119, 403, 260, 260, 297, 279, 245, 210, 201, 247, 247, 323, 264, 254, 263, 317, 227, 317, 409,
        };
        private const short Widest = 475;   // for any other character

        internal static float Width(string text, float size)
        {
            int sum = 0;
            foreach (char c in text) sum += c >= ' ' && c <= '~' ? Advance[c - ' '] : Widest;
            return sum * size / 500f;
        }

        /// <summary>The text as it is when it fits, else its start and "...".</summary>
        internal static string Cut(string text, float size, float room)
        {
            if (Width(text, size) <= room) return text;
            int keep = text.Length;
            while (keep > 0 && Width(text.Substring(0, keep).TrimEnd() + "...", size) > room) keep--;
            return text.Substring(0, keep).TrimEnd() + "...";
        }

        /// <summary>The room for the value of a row that opens a page, beside this label; the "&gt;" is the toolkit's.</summary>
        internal static float ValueRoom(string label) =>
            Math.Max(NarrowestValue, Math.Min(WidestValue, LabelAndValue - Width(label, LabelSize))) - Width("  >", ValueSize);
    }
}
