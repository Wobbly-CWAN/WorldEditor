// The words of the "For scripts" row and page, and which value rows it has. No game, Unity or toolkit types.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;

namespace BuildModeMod
{
    internal static class ScriptText
    {
        internal const string RowLabel = "For scripts", TagsHeader = "Tags", NewTagLabel = "New tag", Placeholder = "none",
            NewerLine = "From a newer version", NewerShown = "Too new", TooManyTags = "At most 16 tags.";
        internal const string Note = "Script packs find things by their tags and read their values. On their own they do nothing.";

        internal const string ValuesHeader = "Values", NewValueHeader = "New value", NameLabel = "Name", KindLabel = "Kind",
            AddLabel = "Add it", NotSet = "Not set", NotSetShown = "not set", AnotherLabel = "Another", NoVehicle = "No vehicle found.";
        internal const string NotANumber = "A number, such as 3 or 2.5.", NoAngles = "Leave out < and >.",
            TooManyValues = "At most 16 values.", UsedElsewhere = "Used on another thing in this map.",
            StartHelp = "Number 1 sets circuit, laps and vehicle.";
        internal static readonly string[] Kinds = { "Yes or no", "Number", "Text" };   // in ValueKind's order
        internal static readonly string[] YesNo = { NotSet, "Yes", "No" };

        /// <summary>
        /// The row's value, short enough to stand beside its label: none; with tags only, up to two by name where they fit,
        /// else how many; with values only, how many; with both, how many are set in all.
        /// </summary>
        internal static string Summary(IReadOnlyList<string> tags, int values)
        {
            if (values > 0)
                return tags.Count > 0 ? tags.Count + values + " set" : values == 1 ? "1 value" : values + " values";
            if (tags.Count == 0) return "none";
            string names = tags.Count > 2 ? null : string.Join(", ", tags);
            if (names != null && RowText.Width(names, RowText.ValueSize) <= RowText.ValueRoom(RowLabel)) return names;
            return tags.Count == 1 ? "1 tag" : tags.Count + " tags";
        }

        internal static string Have(int things) =>
            things == 0 ? "Nothing has it yet." : things == 1 ? "1 thing has it." : things + " things have it.";

        /// <summary>Why this text can't be typed as a number; null when it can, or nothing is typed (the value goes).</summary>
        internal static string WhyNotNumber(string typed) =>
            string.IsNullOrWhiteSpace(typed) || ThingValues.Number(typed, out _) ? null : NotANumber;

        internal static string WhyNotText(string typed) => typed != null && typed.IndexOfAny(new[] { '<', '>' }) >= 0 ? NoAngles : null;

        /// <summary>A text choice's check box pressed: ticked it becomes the value; the ticked one unticked takes the value off.</summary>
        internal static string Ticked(string text, bool on) => on ? text : null;

        /// <summary>Why the new value's name can't be taken; null when it can, or nothing is typed.</summary>
        internal static string WhyNotName(string typed, bool full)
        {
            if (ThingValues.Name(typed, out var why) == null) return why;
            return full ? TooManyValues : null;
        }

        /// <summary>
        /// One row per value name: on a marker or a start place the ready-made ones first, then the map's, then those added
        /// in this window and not set yet. The kind is that of the thing's own value; without one, the kind most things of the
        /// map have, then the ready-made or chosen one. A null value is "not set".
        /// </summary>
        internal static List<(string Name, ValueKind Kind, object Value)> ValueRows(bool marker,
            IReadOnlyList<(string Name, ValueKind Kind)> map, IReadOnlyList<(string Name, object Value)> own,
            IReadOnlyList<(string Name, ValueKind Kind)> added)
        {
            var offered = marker ? ThingValues.ForMarkers : new (string, ValueKind)[0];
            var names = offered.Select(v => v.Name).Concat(map.Select(v => v.Name)).Concat(own.Select(v => v.Name))
                .Concat(added.Select(v => v.Name)).Distinct(StringComparer.Ordinal);
            return names.Select(name =>
            {
                object value = own.FirstOrDefault(v => v.Name == name).Value;
                ValueKind kind = value != null ? ThingValues.KindOf(value)
                    : map.Any(v => v.Name == name) ? map.First(v => v.Name == name).Kind
                    : offered.Any(v => v.Name == name) ? offered.First(v => v.Name == name).Kind
                    : added.First(v => v.Name == name).Kind;
                return (name, kind, value);
            }).ToList();
        }

        /// <summary>
        /// The check boxes: on a marker or a start place <paramref name="always"/> first, in the map's spelling where it has
        /// them; then every other tag of the map, in the order given.
        /// </summary>
        internal static List<(string Tag, int Count)> Offered(IReadOnlyList<(string Tag, int Count)> used, IReadOnlyList<string> always)
        {
            var offered = new List<(string, int)>();
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tag in always)
            {
                var found = (Tag: tag, Count: 0);
                foreach (var one in used)
                    if (string.Equals(one.Tag, tag, StringComparison.OrdinalIgnoreCase)) { found = one; break; }
                offered.Add(found);
                taken.Add(tag);
            }
            foreach (var one in used)
                if (!taken.Contains(one.Tag)) offered.Add(one);
            return offered;
        }
    }

    /// <summary>What a Change window remembers of "New value": nothing of it is in the map until a value is set.</summary>
    internal sealed class ScriptDraft
    {
        internal string Name;
        internal ValueKind Kind;
        internal readonly List<(string Name, ValueKind Kind)> Added = new List<(string, ValueKind)>();

        /// <summary>A row for the typed name, and the name field empty again.</summary>
        internal void Add()
        {
            if (Name == null) return;
            if (!Added.Any(a => a.Name == Name)) Added.Add((Name, Kind));
            Name = null;
        }
    }
}
