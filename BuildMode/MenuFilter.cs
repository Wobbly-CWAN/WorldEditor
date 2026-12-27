// The funnel of the Build window: which tags there are under which heading, what fits, and the number on each chip (no
// game or Unity types: the offline tests compile it). Within a heading any fits, between headings all must.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;

namespace BuildModeMod
{
    /// <summary>The tags and sizes a player has on.</summary>
    internal struct Wanted : IEquatable<Wanted>
    {
        /// <summary>Bits of <see cref="Catalogue.TagBit"/>.</summary>
        internal ulong Tags;
        /// <summary>A bit for each size band.</summary>
        internal int Bands;

        internal bool Any => Tags != 0 || Bands != 0;

        /// <summary>This one the other way round.</summary>
        internal Wanted With(MenuFilter.Choice choice) =>
            new Wanted { Tags = Tags ^ choice.Tag, Bands = Bands ^ (choice.Band < 0 ? 0 : 1 << choice.Band) };

        internal bool Has(MenuFilter.Choice choice) => choice.Band < 0 ? (Tags & choice.Tag) != 0 : (Bands & 1 << choice.Band) != 0;

        public bool Equals(Wanted other) => Tags == other.Tags && Bands == other.Bands;
    }

    internal static class MenuFilter
    {
        internal sealed class Choice
        {
            internal string Id, Text;
            internal int Heading;
            internal ulong Tag;
            internal int Band = -1;
        }

        /// <summary>The headings in the window's order. Size is the first.</summary>
        internal static readonly string[] Headings = { "Size", "Themes", "Places", "What it does", "Good to know" };

        private static readonly string[] Sizes =
        {
            "fits in your arms, to 1.2 m", "your size, to 2.2 m", "door or sofa, to 4.5 m", "car, to 9 m", "house, to 25 m", "giant, over 25 m",
        };

        /// <summary>Every chip, heading by heading.</summary>
        internal static readonly IReadOnlyList<Choice> Choices = MakeChoices();

        private static readonly ulong[] Masks = Enumerable.Range(0, Headings.Length)
            .Select(h => Choices.Where(c => c.Heading == h).Aggregate(0UL, (mask, c) => mask | c.Tag)).ToArray();

        private static List<Choice> MakeChoices()
        {
            var choices = new List<Choice>();
            for (int band = 0; band < Sizes.Length; band++)
                choices.Add(new Choice { Id = "size:" + band, Text = Sizes[band], Heading = 0, Band = band });
            var words = new[] { "theme", "place", "does", "know" };   // HomeData's, in the order of Headings
            for (int h = 0; h < words.Length; h++)
                foreach (var line in HomeData.Tags.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var f = line.Split('|');
                    if (f[0] == words[h]) choices.Add(new Choice { Id = "tag:" + f[1], Text = f[1], Heading = h + 1, Tag = Catalogue.TagBit(f[1]) });
                }
            return choices;
        }

        // A bit for each heading the item doesn't fit.
        private static int Fails(CatalogueItem item, Wanted wanted)
        {
            int fails = 0;
            if (wanted.Bands != 0 && (item.Band < 0 || (wanted.Bands & 1 << item.Band) == 0)) fails = 1;
            for (int h = 1; h < Masks.Length; h++)
            {
                ulong on = wanted.Tags & Masks[h];
                if (on != 0 && (item.Tags & on) == 0) fails |= 1 << h;
            }
            return fails;
        }

        internal static bool Fits(CatalogueItem item, Wanted wanted) => !wanted.Any || Fails(item, wanted) == 0;

        internal sealed class Counts
        {
            /// <summary>By choice: the things that have it and fit all other headings.</summary>
            internal readonly int[] Chip = new int[Choices.Count];
            /// <summary>The things that fit.</summary>
            internal int Total;
            private readonly Dictionary<string, int> _tabs = new Dictionary<string, int>(StringComparer.Ordinal);

            /// <summary>The things of a category that fit.</summary>
            internal int In(string tab) => _tabs.TryGetValue(tab, out int n) ? n : 0;

            internal void Fit(string tab)
            {
                Total++;
                _tabs[tab] = In(tab) + 1;
            }
        }

        /// <summary>One pass. The items are those the search finds; all of the menu's without one.</summary>
        internal static Counts Count(IEnumerable<CatalogueItem> items, Wanted wanted)
        {
            var counts = new Counts();
            foreach (var item in items)
            {
                int fails = Fails(item, wanted);
                if (fails == 0) counts.Fit(item.Tab);
                else if ((fails & (fails - 1)) != 0) continue;   // two headings: no chip of one would bring it
                for (int i = 0; i < Choices.Count; i++)
                {
                    var c = Choices[i];
                    if (fails != 0 && fails != 1 << c.Heading) continue;
                    if (c.Band >= 0 ? item.Band == c.Band : (item.Tags & c.Tag) != 0) counts.Chip[i]++;
                }
            }
            return counts;
        }
    }
}
