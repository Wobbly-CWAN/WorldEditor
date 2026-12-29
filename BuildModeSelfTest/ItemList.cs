// The map file's text with records added. No game and no Unity here: tests/BuildModeTests compiles this file too.
using System;
using System.Text;

namespace BuildModeSelfTest
{
    internal static class ItemList
    {
        /// <summary>The records go to the start of the item list: what comes after it has lists of its own, as "off".</summary>
        internal static string WithRecords(string text, StringBuilder records)
        {
            int start = text.IndexOf('[', text.IndexOf("\"items\"", StringComparison.Ordinal)) + 1;
            bool empty = text.Substring(start).TrimStart().StartsWith("]", StringComparison.Ordinal);
            return text.Substring(0, start) + records + (empty || records.Length == 0 ? "" : ",") + text.Substring(start);
        }
    }
}
