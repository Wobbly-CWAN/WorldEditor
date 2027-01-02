using System.Linq;
using BepInEx;
using BepInEx.Logging;
using MapOverlay;
using ModdingToolkit;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("BuildModeSelfTest")]

namespace BuildModeMod
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency(ModdingToolkitPlugin.PluginGuid, MyPluginInfo.TOOLKIT_MIN)]
#if IL2CPP
    [BepInDependency("cwan.mapoverlay", ">=0.6.0")]   // BepInEx 6 reads a plain version as exactly that one
#else
    [BepInDependency("cwan.mapoverlay", "0.6.0")]
#endif
    [TestedGameVersions("1.2.0.0")]
    public class Plugin : ToolkitMod
    {
        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource L { get; private set; }

        private void Awake()
        {
            Instance = this;
            L = Log;
            BuildMenu.Init(Config);
            ColourWindow.Init(Config);
            PaintMode.Init(Config);
            ModMenu.AddAction(this, "Build mode", BuildMenu.TabIcon("build"), p => BuildMode.Request(p));
            ModMenu.AddAction(this, "Paint mode", BuildMenu.TabIcon("paint"), p => BuildMode.Request(p, true));
            BuildMenu.PaintStart = PaintMode.FromBuilding;
            BuildMode.HeldLong = FineTune.AfterHold;
            Icons.Busy = BuildMode.AnyoneBusy;
            Icons.SettingsOpen = FurniturePage.PicturesShown;
            ModWorld.Loaded += _ => Icons.StartAhead(BuildMenu.RecentKeys());
                ModWorld.Loaded += _ => BuildMenu.WorldLoaded();
            Overlay.Changed += OnOverlayChanged;
            ModGameMode.Changed += BuildMode.CloseForMode;
            Catalogue.Obstacles = true;   // this one places them by their boxes without the pipe
            Overlay.Register(new OverlayEditor
            {
                Cameras = BuildMode.Cameras,
                // The list of changes under Settings, and the small window on a piece.
                ListShown = () => FurnitureWindow.AnyOpen || BuildMenu.AnyOpen || PaintWindow.AnyOpen || Net.LocalPlayers.Any(ModMenu.IsOpen),
                Carrier = BuildMode.CarrierOf,
                Building = () => BuildMode.AnyBuilding,
            });
            ModWorld.Unloading += _ =>
            {
                ColourWindow.CloseAll();   // first: nothing keeps a colour that was only being looked at
                PaintWindow.CloseAll();
                BuildMode.Clear();
                BuildMenu.ForgetWorld();
            };
        }

        // Game Pass unloads the plugin.
        private void OnDestroy() => ModGameMode.Changed -= BuildMode.CloseForMode;

        private void Update()
        {
            ColourWindow.Tick();   // first: a window coming back is there before the builder's buttons are read
            BuildMode.Tick();
            FurnitureWindow.Tick();
            BuildMenu.Tick();
            PaintWindow.Tick();
            DeleteQuestion.Tick();
        }

        private static void OnOverlayChanged()
        {
            Snapping.Changed();
            PaintMode.Changed();
            ModMenu.Refresh();
            FurnitureWindow.RefreshAll();
            BuildMenu.RefreshAll();
        }
    }
}
