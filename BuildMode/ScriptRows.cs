// "For scripts" in the Change window: a row, and the page behind it with a thing's tags and values. Each change is one undo step.
using System;
using System.Linq;
using MapOverlay;
using ModdingToolkit;

namespace BuildModeMod
{
    internal static class ScriptRows
    {
        /// <summary>The row, above Delete. Not on the Spawn point, which has no Name row either.</summary>
        internal static void Row(MenuPage page, ModWorldObject o)
        {
            if (o.IsPlain && Overlay.NameOf(o) == Overlay.ShapeName(BuildMode.SpawnKey)) return;
            var row = page.AddSubMenu(ScriptText.RowLabel, BuildMenu.TabIcon("for_scripts"), sub => Page(sub, o));
            row.Enabled = Overlay.CanName(o);
            bool newer = Overlay.TagsUnreadable(o);
            row.Value = newer ? ScriptText.NewerShown : ScriptText.Summary(Overlay.TagsOf(o), Overlay.ValuesOf(o).Values.Count);
            if (newer) row.Help = ScriptText.NewerLine;
            if (!row.Enabled) row.Help = FurnitureWindow.WhyNoName(o);
        }

        private static void Page(MenuPage page, ModWorldObject o)
        {
            if (!o.IsValid) return;
            page.AddNote(ScriptText.Note);
            Tags(page, o);
            Values(page, o);
        }

        private static bool Full(ModWorldObject o)
        {
            var (values, unreadable) = Overlay.ValuesOf(o);
            return values.Count + unreadable >= ThingValues.MostEach;
        }

        private static void Set(ModWorldObject o, ModWindow window, ModPlayer player, string name, object value)
        {
            if (!o.IsValid) return;
            Overlay.SetValue(o, name, value, player);
            window.Refresh();
        }

        private static object Value(ModWorldObject o, string name) =>
            o.IsValid ? Overlay.ValuesOf(o).Values.FirstOrDefault(v => v.Name == name).Value : null;

        private static void Values(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            page.AddHeader(ScriptText.ValuesHeader);
            if (Overlay.ValuesUnreadable(o))
            {
                page.AddNote(ScriptText.NewerLine);
                return;
            }
            var draft = FurnitureWindow.Draft(player);
            var marker = Overlay.MarkerOf(o);
            var map = Overlay.ValuesNow().Select(u => (u.Name, u.Kind)).ToList();
            foreach (var (name, kind, value) in ScriptText.ValueRows(marker != null, map, Overlay.ValuesOf(o).Values, draft.Added))
            {
                if (Overlay.ValueFromNewer(o, name))
                {
                    var newer = page.AddButton(name, BuildMenu.TabIcon("value_text"), () => { });
                    newer.Value = ScriptText.NewerShown;
                    newer.Help = ScriptText.NewerLine;
                    newer.Enabled = false;
                    continue;
                }
                bool vehicle = name == ThingValues.Vehicle && kind == ValueKind.Text;
                MenuRow row;
                if (kind == ValueKind.YesNo)
                    row = page.AddChoice(name, BuildMenu.TabIcon("value_yes_no"), ScriptText.YesNo,
                        () => Value(o, name) is bool b ? b ? 1 : 2 : 0,
                        i => Set(o, window, player, name, i == 0 ? (object)null : i == 1));
                else if (kind == ValueKind.Number)
                {
                    row = page.AddInput(name, () => Value(o, name) is double d ? ThingValues.Text(d) : "", text =>
                    {
                        if (string.IsNullOrWhiteSpace(text)) Set(o, window, player, name, null);
                        else if (ThingValues.Number(text, out double n)) Set(o, window, player, name, n);
                    }, new MenuInputOptions { MaxLength = 12, Placeholder = ScriptText.NotSetShown, Validate = ScriptText.WhyNotNumber });
                    row.Icon = BuildMenu.TabIcon("value_number");
                }
                else
                {
                    row = page.AddSubMenu(name, BuildMenu.TabIcon(vehicle ? "vehicles" : "value_text"), sub =>
                    {
                        if (vehicle) Vehicles(sub, o);
                        else Texts(sub, o, name);
                    });
                    row.Value = !(value is string text) ? ScriptText.NotSetShown
                        : RowText.Cut(vehicle ? VehicleName(text) : text, RowText.ValueSize, RowText.ValueRoom(name));
                }
                row.Enabled = Overlay.CanSetValues(o);
                if (marker?.Key == Shapes.MarkerStart && ThingValues.ForMarkers.Any(v => v.Name == name)) row.Help = ScriptText.StartHelp;
                else if (value == null && map.Any(v => v.Name == name)) row.Help = ScriptText.UsedElsewhere;
                if (value == null && Full(o))
                {
                    row.Enabled = false;
                    row.Help = ScriptText.TooManyValues;
                }
            }
            NewValue(page, o, draft);
        }

        private static void NewValue(MenuPage page, ModWorldObject o, ScriptDraft draft)
        {
            var window = page.Window;
            bool can = Overlay.CanSetValues(o);
            page.AddHeader(ScriptText.NewValueHeader);
            var name = page.AddInput(ScriptText.NameLabel, () => draft.Name ?? "", text =>
            {
                draft.Name = ThingValues.Name(text, out _);
                window.Refresh();
            }, new MenuInputOptions
            {
                MaxLength = ThingValues.MostName,
                Placeholder = ScriptText.Placeholder,
                Validate = text => ScriptText.WhyNotName(text, o.IsValid && Full(o)),
            });
            name.Icon = BuildMenu.TabIcon("value_new");
            name.Enabled = can;
            page.AddChoice(ScriptText.KindLabel, BuildMenu.TabIcon("value_new"), ScriptText.Kinds, () => (int)draft.Kind,
                i => draft.Kind = (ValueKind)i, !can);
            var add = page.AddButton(ScriptText.AddLabel, BuildMenu.TabIcon("value_new"), () =>
            {
                draft.Add();
                window.Refresh();
            });
            add.Enabled = can && !Full(o);
            if (can && !add.Enabled) add.Help = ScriptText.TooManyValues;
        }

        // Every text the map has for this name, so that one typed once is picked after that.
        private static void Texts(MenuPage page, ModWorldObject o, string name)
        {
            if (!o.IsValid) return;
            var player = page.Player;
            var window = page.Window;
            bool can = Overlay.CanSetValues(o);
            void Box(string label, string text)
            {
                page.AddCheckbox(label, BuildMenu.TabIcon("value_text"), () => Value(o, name) as string == text,
                    on => Set(o, window, player, name, ScriptText.Ticked(text, on)), !can);
            }
            Box(ScriptText.NotSet, null);
            foreach (var text in Overlay.ValuesNow().FirstOrDefault(u => u.Name == name)?.Texts ?? new string[0]) Box(text, text);
            var another = page.AddInput(ScriptText.AnotherLabel, () => "", typed =>
            {
                if (!string.IsNullOrWhiteSpace(typed)) Set(o, window, player, name, typed.Trim());
            }, new MenuInputOptions { MaxLength = ThingValues.MostText, Validate = ScriptText.WhyNotText });
            another.Icon = BuildMenu.TabIcon("value_new");
            another.Enabled = can;
        }

        private static string VehicleName(string id) => Catalogue.Find(MapOverlay.Kinds.KeyOf(id))?.Name ?? id;

        // A list with the kit's own search, by name; what's kept is the kind's id, which player:drive takes.
        private static void Vehicles(MenuPage page, ModWorldObject o)
        {
            if (!o.IsValid) return;
            var player = page.Player;
            var window = page.Window;
            string now = Value(o, ThingValues.Vehicle) as string;
            var items = Catalogue.All.SelectMany(p => p.Items)
                .Where(i => i.Kind == 'V' && !i.Looks && i.InMenu && !ThingValues.NotDriven.Contains(i.Key))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .Select(i => (Id: MapOverlay.Kinds.IdOf(i.Key), i.Name))
                .Prepend((Id: (string)null, Name: ScriptText.NotSet))
                .Select(v => new MenuListItem(v.Name)
                {
                    Key = v.Id ?? "none", Tag = v.Id, Selected = v.Id == now, Icon = BuildMenu.TabIcon("vehicles"),
                }).ToList();
            var list = page.AddList(items, item => Set(o, window, player, ThingValues.Vehicle, (string)item.Tag),
                new MenuListOptions { Search = true, Empty = ScriptText.NoVehicle });
            list.Enabled = Overlay.CanSetValues(o);
        }

        private static void Tags(MenuPage page, ModWorldObject o)
        {
            var player = page.Player;
            var window = page.Window;
            page.AddHeader(ScriptText.TagsHeader);
            if (Overlay.TagsUnreadable(o))
            {
                page.AddNote(ScriptText.NewerLine);
                return;
            }
            bool can = Overlay.CanTag(o);
            var always = Overlay.MarkerOf(o) != null ? ThingTags.ForMarkers : new string[0];
            foreach (var (tag, count) in ScriptText.Offered(Overlay.TagsNow(), always))
            {
                var box = page.AddCheckbox(tag, BuildMenu.TabIcon("tag"), () => o.IsValid && ThingTags.Has(Overlay.TagsOf(o), tag), on =>
                {
                    if (!o.IsValid) return;
                    Overlay.SetTag(o, tag, on, player);
                    window.Refresh();
                }, !can);
                box.Help = ScriptText.Have(count);
            }
            var input = page.AddInput(ScriptText.NewTagLabel, () => "", text =>
            {
                if (!o.IsValid) return;
                Overlay.SetTag(o, text, true, player);
                window.Refresh();
            }, new MenuInputOptions
            {
                MaxLength = ThingTags.Most,
                Placeholder = ScriptText.Placeholder,
                Validate = text => ThingTags.WhyNot(text) ?? (Full(o, text) ? ScriptText.TooManyTags : null),
            });
            input.Icon = BuildMenu.TabIcon("tag_new");
            input.Enabled = can;
        }

        private static bool Full(ModWorldObject o, string typed)
        {
            if (!o.IsValid || Names.Clean(typed) == null) return false;
            var now = Overlay.TagsOf(o);
            return now.Length >= ThingTags.MostEach && !ThingTags.Has(now, typed);
        }
    }
}
