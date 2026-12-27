// The toolkit's list item as MenuView.cs uses it. The package's own names a Unity type, which has nothing to load offline;
// a type here goes before the package's (warning CS0436).
namespace ModdingToolkit
{
    public sealed class MenuListItem
    {
        public MenuListItem(string label) { Label = label; }
        public string Label { get; set; }
        public string Key { get; set; }
        public object Tag { get; set; }
        public bool Locked { get; set; }
    }
}
