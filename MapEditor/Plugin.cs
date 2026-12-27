using BepInEx;
using ModdingToolkit;

namespace MapEditorMod
{
    /// <summary>Nothing to use yet: it loads, and says so.</summary>
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency(ModdingToolkitPlugin.PluginGuid, MyPluginInfo.TOOLKIT_MIN)]
    [BepInDependency("cwan.mapoverlay")]
    [TestedGameVersions("1.2.0.0")]
    public class Plugin : ToolkitMod
    {
        private void Awake() => Log.LogInfo("Map Editor is loaded. It has nothing to use yet.");
    }
}
