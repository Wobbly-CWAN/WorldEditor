// "guide g:<slot>... [del:<slot>]": opens the named worlds one after another and logs what a player would compare after
// copying saves about (records, money, houses, achievements), for the guide on backing up and moving worlds. Changes no
// world content; del: deletes that world the way the menu's second "yes" does.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private void GuideBefore()
        {
            CatBlockAchievements();
            CatSlotDir(SaveSlot.Value, out var copy);   // throws unless the saves are a modded copy's own
            Info($"[guide] test copy saves: {copy}, saves at {SaveGameManager.InstanceRaw.GetFullSavePath()}");
        }

        private IEnumerator Guide()
        {
            CatSlotDir(SaveSlot.Value, out _);
            var open = Words.Where(w => w.StartsWith("g:", StringComparison.Ordinal)).Select(w => int.Parse(w.Substring(2))).ToArray();
            bool first = true;
            foreach (int slot in open)
            {
                if (!first || slot != SaveSlot.Value)
                {
                    LeaveToMainMenu();
                    yield return Until(() => OnMainMenu, 120f);
                    yield return Wait(3f);
                    var into = new Outcome();
                    yield return EnterWorld(slot, into);
                    if (!into.Ok) continue;
                }
                first = false;
                yield return GuideWorld(slot);
            }
            LeaveToMainMenu();
            yield return Until(() => OnMainMenu, 120f);
            yield return Wait(5f);
            yield return GuidePicker("menu");
            foreach (var w in Words.Where(w => w.StartsWith("del:", StringComparison.Ordinal)))
            {
                int slot = int.Parse(w.Substring(4));
                var dir = CatSlotDir(slot, out _);
                bool had = Directory.Exists(dir), done = false;
                Action finished = () => done = true;
                SaveGameManager.Instance.DeleteSlot(slot, finished);
                yield return Until(() => done, 60f);
                yield return Wait(3f);
                Check($"guide: world {slot} deleted as the menu does it", had && done && !Directory.Exists(dir), $"had {had}, done {done}, folder left {Directory.Exists(dir)}");
                var aside = Path.Combine(SaveGameManager.InstanceRaw.GetFullSavePath().TrimEnd('/', '\\'), "CWAN-backups");
                if (Directory.Exists(Path.GetDirectoryName(aside)) && Directory.Exists(aside))
                    foreach (var f in Directory.GetFiles(aside, "*.wobblymap", SearchOption.AllDirectories))
                        Info($"[guide] in CWAN-backups: {f.Substring(aside.Length + 1)}");
                else Info($"[guide] no folder {aside}");
                yield return GuidePicker("menu-after-delete");
            }
        }

        private IEnumerator GuideWorld(int slot)
        {
            yield return Wait(8f);
            var data = SaveGameManager.Instance.GetActiveSlotData();
            int active = data == null ? -1 : data.GetSaveSlot();
            var store = (ModWorldStore)OverlayStore.GetValue(null);
            var text = store?.Text ?? "";
            var items = text.Length == 0 ? new List<MapItem>() : MapFile.Parse(text).Items.ToList();
            var kinds = string.Join(" ", items.GroupBy(i => i.Kind.ToString()).Select(g => $"{g.Key}={g.Count()}"));
            Info($"[guide] world {slot} (active slot {active}): records {items.Count} ({kinds}), deleted {items.Count(i => i.Deleted)}");
            Info($"[guide] world {slot}: 'Your changes' {Overlay.ChangeCount}, protected {Overlay.Protected}, mission changes counted {(Overlay.Protected ? Overlay.RefusedChanges : 0)}");
            Info($"[guide] world {slot}: achievements off {Achievements.OffInThisWorld} '{Achievements.OffReason}', map file state {(store == null ? "no store" : store.State.ToString())}, why not '{Overlay.WhyNot}'");
            for (int i = 0; i < 4; i++)
            {
                string money = "?", houses = "?";
                try { money = data.GetPlayerPersistentData(i)?.MiscData?.money.ToString() ?? "-"; }
                catch (Exception e) { money = e.GetType().Name; }
                try { houses = GuideHouses(data.GetPlayerPersistentData(i)); }
                catch (Exception e) { houses = e.GetType().Name; }
                Info($"[guide] world {slot} player {i + 1}: money {money}, houses {houses}");
            }
            Check($"guide: world {slot} is the one loaded", active == slot, $"active {active}");
            yield return Shot("guide-world" + slot);
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            yield return Wait(5f);
            Check($"guide: world {slot} saved", saved, "");
        }

        private static object GuideGet(object o, string name)
        {
            if (o == null) return null;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var p = o.GetType().GetProperty(name, all);
            if (p != null) return p.GetValue(o, null);
            var f = o.GetType().GetField(name, all);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            return f.GetValue(o);
        }

        // "<number> (<ids, first 8>)": the houses a character has bought, over all scenes.
        private static string GuideHouses(object player)
        {
            var scenes = GuideGet(GuideGet(player, "HousesData"), "worldHouses");
            if (scenes == null) return "0";
            var ids = new List<string>();
            for (int i = 0; i < (int)GuideGet(scenes, "Count"); i++)
            {
                var scene = scenes.GetType().GetProperty("Item").GetValue(scenes, new object[] { i });
                var list = GuideGet(scene, "housesGUID");
                for (int j = 0; j < (int)GuideGet(list, "Count"); j++)
                    ids.Add(list.GetType().GetProperty("Item").GetValue(list, new object[] { j }).ToString().Substring(0, 8));
            }
            return $"{ids.Count} ({string.Join(" ", ids.OrderBy(x => x).ToArray())})";
        }

        // The game's own list of worlds, shown on the main menu, so the names it gives them can be read and seen.
        private IEnumerator GuidePicker(string name)
        {
            var picker = Resources.FindObjectsOfTypeAll<UISaveSlotSelector>().FirstOrDefault(s => s.gameObject.scene.IsValid());
            if (picker == null) { Info("[guide] no world list on this menu"); yield break; }
            Action<SaveSlotInfoData> nothing = x => { };
            picker.Show(nothing, "Load", false, null);
            yield return Wait(6f);
            foreach (var b in picker.GetComponentsInChildren<UISaveSlotButton>(true))
            {
                try { Info($"[guide] world list: slot {GuideGet(b, "saveSlot")} is shown as '{GuideGet(GuideGet(b, "worldText"), "text")}'"); }
                catch (Exception e) { Info("[guide] a world button can't be read: " + e.Message); }
            }
            yield return Shot("guide-" + name);
            picker.Hide();
            yield return Wait(1f);
        }
    }
}
