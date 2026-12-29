// What's written for seeing and changing what a button is linked to. No game types.
namespace BuildModeMod
{
    internal static class LinkText
    {
        internal const string Row = "Link", Unlink = "Unlink", Done = "Done";
        internal const string Ask = "Pick a door or a lamp.";
        internal const string No = "That doesn't work with buttons.";
        internal const string Full = "That's enough for one button.";

        internal static string Things(int n) => n <= 0 ? "" : n == 1 ? "1 thing" : n + " things";

        /// <summary>
        /// The bottom line for what's pointed at, and what a click does there: true links, false unlinks, null nothing.
        /// <paramref name="name"/> null: nothing is pointed at, or the button itself.
        /// </summary>
        internal static string Title(string name, bool linked, bool can, string why, out bool? link)
        {
            link = null;
            if (name == null) return Ask;
            if (linked)
            {
                link = false;
                return why ?? name;
            }
            if (!can) return why ?? No;
            link = true;
            return name;
        }
    }
}
