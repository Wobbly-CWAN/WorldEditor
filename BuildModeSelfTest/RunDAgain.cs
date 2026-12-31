// s:again, version 0.2.0: Copy (R, the middle mouse button) and the last thing again (Z, LB). Buttons are fed, and the mouse's
// and keys' own readings stand in for a real press: all that decides whether one counts runs as for a player.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private IEnumerator RundAgainSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("again", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            bool noAgain = BuildMode.NoAgain;
            BuildMode.NoAgain = false;   // as a player has it: the next one comes by itself
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            try
            {
                yield return Guard("again 1: the game's own middle button", AgainBindings(p), 30f);
                yield return Guard("again 2: a turned chair", AgainChair(p), 200f);
                yield return Guard("again 3: Copy", AgainCopy(p), 200f);
                yield return Guard("again 4: the spawn point", AgainSpawn(p), 90f);
                yield return Guard("again 5: a tree", AgainTree(p), 200f);
            }
            finally
            {
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                BuildMode.NoAgain = noAgain;
                KitProbe.Window(p)?.Close();
            }
            _rundDone = true;
        }

        // Down in one frame, as GetKeyDown and GetMouseButtonDown say it.
        private static Func<bool> AgainOnce()
        {
            int frame = Time.frameCount + 2;
            return () => Time.frameCount == frame;
        }

        private IEnumerator AgainZ()
        {
            yield return Frames(3);
            Again.ZDown = AgainOnce();
            yield return Frames(6);
            Again.ZDown = () => false;
        }

        private IEnumerator AgainClick()
        {
            yield return Frames(3);
            Again.MiddleClick = AgainOnce();
            yield return Frames(6);
            Again.MiddleClick = () => false;
        }

        private IEnumerator AgainArrives(ModPlayer p, string what)
        {
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 22f, what);
            yield return Wait(1f);
        }

        // Every entry the game has on the mouse's middle button (element 5), asked action by action: the maps that are on.
        private IEnumerator AgainBindings(ModPlayer p)
        {
            var rp = LocalPc().GetPlayerControllerInputManager()?.GetRewiredPlayer();
            if (rp == null) { Check("again 1: the player's mouse maps are read", false, "no Rewired player"); yield break; }
#if IL2CPP
            var found = new Il2CppSystem.Collections.Generic.List<Rewired.ActionElementMap>();
#else
            var found = new List<Rewired.ActionElementMap>();
#endif
            var on = new List<string>();
            int entries = 0;
            for (int action = 0; action < 500; action++)
            {
                found.Clear();
                rp.controllers.maps.GetButtonMapsWithAction(Rewired.ControllerType.Mouse, action, true, found);
                for (int i = 0; i < found.Count; i++)
                {
                    var e = found[i];
                    entries++;
                    Info($"[rund] again: mouse, element {e.elementIdentifierId} '{e.elementIdentifierName}', action {action}, on {e.enabled}");
                    if (e.elementIdentifierId == 5 && e.enabled) on.Add("action " + action);
                }
            }
            Check("again 1: the game uses the middle mouse button for nothing while flying", entries > 0 && on.Count == 0,
                $"{entries} mouse entries that are on, on the middle button: {(on.Count == 0 ? "none" : string.Join("; ", on.ToArray()))}");
            yield break;
        }

        private static IEnumerable<ModHint> AgainHints(ModPlayer p)
        {
            var assembly = typeof(ModWorldObjects).Assembly;
            var key = assembly.GetType("ModdingToolkit.GameRef")
                .GetMethod("Key", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { p.GameController });
            var bars = (IDictionary)assembly.GetType("ModdingToolkit.HintsFeature")
                .GetField("Bars", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var bar = bars.Contains(key) ? bars[key] : null;
            return bar == null ? new ModHint[0]
                : (ModHint[])bar.GetType().GetField("Given", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bar);
        }

        private static float AgainYaw(ModWorldObject o) => o == null ? float.NaN : o.GameObject.transform.eulerAngles.y;

        private static bool AgainSame(ModWorldObject o, string key, string colour, float yaw) =>
            o != null && Overlay.CopyKey(o) == key && Overlay.LookOf(o).Colour == colour && Mathf.Abs(Mathf.DeltaAngle(AgainYaw(o), yaw)) < 2f;

        private static string AgainSays(ModWorldObject o) => o == null ? "nothing in the hand" : $"{Named(o)}, {Overlay.LookOf(o).Colour}, yaw {AgainYaw(o):F1}";

        private IEnumerator AgainChair(ModPlayer p)
        {
            var item = RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Name.IndexOf("chair", StringComparison.OrdinalIgnoreCase) >= 0
                && Colours.Parts(i.Key) > 0 && ModWorldObjects.IsKnown(i.Key));
            if (item == null) { Check("again 2: the Build menu has a chair that can be coloured", false); yield break; }
            var spot = RundBare(_field + new Vector3(0f, 0f, 12f));
            yield return RundCamera(p, spot + new Vector3(0f, 4f, -6f), spot, "again 2");
            yield return RunaPick(p, item);
            var chair = BuildMode.HeldBy(p);
            if (chair == null) { Check("again 2: a chair is in the hand", false); yield break; }
            yield return Tap(p, ModFlyButton.TurnRight);
            Overlay.DressNew(chair, "red", null);
            yield return Wait(1f);
            var before = RunaIds();
            yield return Tap(p, ModFlyButton.Use);
            yield return AgainArrives(p, "the next chair");
            var made = RunaIds();
            made.ExceptWith(before);
            var placed = made.Count == 1 ? RundLive(made.First()) : null;
            if (placed == null) { Check("again 2: the chair is put down", false, $"{made.Count} new records"); yield break; }
            float yaw = AgainYaw(placed);
            yield return Tap(p, ModFlyButton.Back);   // the one that came by itself
            yield return Wait(1f);
            yield return LookAt(p, Box(placed.GameObject).center);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(1.5f);
            Check("again 2: the misplaced chair is deleted, the hand empty", RunaIds().SetEquals(before) && BuildMode.HeldBy(p) == null,
                $"{RunaIds().Count} records for {before.Count}, {Named(BuildMode.HeldBy(p))}");
            var line = AgainHints(p).Select(h => h.Text).ToArray();
            Check("again 2: the bottom line offers the last thing", line.Contains(AgainRules.KeysText), string.Join(" | ", line));
            yield return Shot("rund-again-line");

            yield return AgainZ();
            yield return AgainArrives(p, "the chair again");
            var back = BuildMode.HeldBy(p);
            Check("again 2: Z gives the same chair, colour and turn", AgainSame(back, item.Key, "red", yaw), $"{AgainSays(back)}, was {yaw:F1}");
            yield return AgainZ();
            Check("again 2: Z with a thing in the hand does nothing", BuildMode.HeldBy(p) == back, AgainSays(BuildMode.HeldBy(p)));

            // Ctrl+Z: the fed undo, with Ctrl held and Z going down in it.
            Again.CtrlDown = () => true;
            yield return Frames(3);
            KitProbe.FlyPress(p, ModFlyButton.Undo);
            Again.ZDown = AgainOnce();
            yield return Frames(8);
            Check("again 2: Ctrl+Z puts the chair away and gives nothing", BuildMode.HeldBy(p) == null && RunaIds().SetEquals(before),
                $"{AgainSays(BuildMode.HeldBy(p))}, {RunaIds().Count} records for {before.Count}");
            yield return AgainZ();
            Check("again 2: Z with Ctrl held gives nothing", BuildMode.HeldBy(p) == null, AgainSays(BuildMode.HeldBy(p)));
            int up = Time.frameCount + 3;
            Again.CtrlDown = () => Time.frameCount < up;
            Again.ZDown = () => Time.frameCount == up;
            yield return Frames(10);
            Check("again 2: Z in the frame Ctrl goes up gives nothing", BuildMode.HeldBy(p) == null, AgainSays(BuildMode.HeldBy(p)));
            Again.CtrlDown = () => false;
            Again.ZDown = () => false;

            yield return AgainZ();
            yield return AgainArrives(p, "the chair after Ctrl+Z");
            Check("again 2: Z straight after Ctrl+Z gives it again", AgainSame(BuildMode.HeldBy(p), item.Key, "red", yaw), AgainSays(BuildMode.HeldBy(p)));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("again 2: with an empty hand Ctrl+Z brings the deleted chair back",
                RunaIds().Count == before.Count + 1 && BuildMode.HeldBy(p) == null, $"{RunaIds().Count} records for {before.Count + 1}");

            yield return Tap(p, MenuKeys.Open);
            yield return Wait(1f);
            yield return AgainZ();
            Check("again 2: Z under the Build window does nothing", KitProbe.Window(p) != null && BuildMode.HeldBy(p) == null, AgainSays(BuildMode.HeldBy(p)));
            KitProbe.Window(p)?.Close();
            yield return Wait(1f);

            KitProbe.FlyWheel(p, 1f, false, false);
            yield return Wait(1f);
            Check("again 2: the wheel doesn't give the last thing", BuildMode.HeldBy(p) == null, AgainSays(BuildMode.HeldBy(p)));
            yield return Tap(p, ModFlyButton.TurnLeft);
            yield return AgainArrives(p, "the chair by LB");
            Check("again 2: LB gives it, and doesn't turn it", AgainSame(BuildMode.HeldBy(p), item.Key, "red", yaw)
                && Mathf.Abs(BuildMode.HandTurnOf(p)) < 0.1f, $"{AgainSays(BuildMode.HeldBy(p))}, turned by hand {BuildMode.HandTurnOf(p):F1}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        private IEnumerator AgainCopy(ModPlayer p)
        {
            var spot = RundBare(_field + new Vector3(10f, 0f, 12f));
            var records = new StringBuilder();
            RundLine(records, "again-window", "wall.window", spot, 30f, 4f, 4f, 0.25f);
            records.Replace("\"yellow\"", "\"red\"");
            var ready = new Outcome();
            yield return RundPlant("again 3, a red window turned 30 degrees", records, ready);
            if (!ready.Ok) yield break;
            var window = RundLive("again-window");
            var front = Quaternion.Euler(0f, 30f, 0f) * Vector3.back;
            yield return RundCamera(p, spot + front * 8f + Vector3.up * 3f, spot + Vector3.up, "again 3");

            KitProbe.FlyWheel(p, 1f, false, false);
            yield return Wait(1f);
            Check("again 3: the wheel doesn't copy", BuildMode.HeldBy(p) == null, AgainSays(BuildMode.HeldBy(p)));
            foreach (var (name, middle) in new[] { ("R", false), ("the middle button", true) })
            {
                if (middle) yield return AgainClick();
                else yield return Tap(p, ModFlyButton.TurnRight);
                yield return AgainArrives(p, "the copy by " + name);
                var copy = BuildMode.HeldBy(p);
                var picked = BuildMode.SessionOf(p)?.Picked.eulerAngles.y ?? float.NaN;
                Check($"again 3: {name} takes a copy: the window, red, turned as it is",
                    copy != null && copy != window && Overlay.CopyKey(copy) == "wall.window" && Overlay.LookOf(copy).Colour == "red"
                    && Mathf.Abs(Mathf.DeltaAngle(picked, 30f)) < 1f, $"{AgainSays(copy)}, starts at {picked:F1}");
                if (middle)
                {
                    yield return AgainClick();
                    Check("again 3: with the copy in the hand another click does nothing", BuildMode.HeldBy(p) == copy, AgainSays(BuildMode.HeldBy(p)));
                }
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            yield return AgainLamp(p);
        }

        // A ceiling lamp has two colours, shade and frame: the copy and the one by Z have both.
        private IEnumerator AgainLamp(ModPlayer p)
        {
            var at = RundBare(_field + new Vector3(18f, 0f, 12f)) + Vector3.up * 3f;
            var records = new StringBuilder();
            LampLine(records, "again-lamp", Shapes.LampDome, at);
            records.Length--;
            records.Append(",\"colour\":\"red\",\"colour2\":\"blue\"}");
            var ready = new Outcome();
            yield return RundPlant("again 3, a ceiling lamp, red with a blue frame", records, ready);
            if (!ready.Ok) yield break;
            var lamp = RundLive("again-lamp");
            var look = at - Vector3.up * (Shapes.Find(Shapes.LampDome).Sizes[0][1] / 2f);
            yield return RundCamera(p, at + new Vector3(0f, -1f, -4f), look, "again 3, the lamp");
            void Kept(string by)
            {
                var copy = BuildMode.HeldBy(p);
                var colours = copy == null ? null : Overlay.LookOf(copy);
                Check($"again 3: a copied lamp keeps its shade and its frame, by {by}",
                    copy != null && copy != lamp && Overlay.CopyKey(copy) == Shapes.LampDome && colours.Colour == "red" && colours.Colour2 == "blue",
                    copy == null ? "nothing in the hand" : $"{Named(copy)}, shade {colours.Colour}, frame {colours.Colour2}");
            }
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return AgainArrives(p, "the lamp's copy");
            Kept("R");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return AgainZ();
            yield return AgainArrives(p, "the lamp again");
            Kept("Z");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        private static bool AgainSaid(ModPlayer p, string line) =>
            ((IDictionary)typeof(BuildMode).GetField("Said", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Contains(p.LocalIndex + line);

        private static void AgainForgetSaid() =>
            ((IDictionary)typeof(BuildMode).GetField("Said", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Clear();

        // What's pointed at can't be copied: both say so and the hand stays empty.
        private IEnumerator AgainRefused(ModPlayer p, string what)
        {
            foreach (var (name, middle) in new[] { ("R", false), ("the middle button", true) })
            {
                AgainForgetSaid();
                if (middle) yield return AgainClick();
                else yield return Tap(p, ModFlyButton.TurnRight);
                yield return Wait(0.5f);
                Check($"again: {name} on {what} says it can't be copied", AgainSaid(p, AgainRules.CopyLine) && BuildMode.HeldBy(p) == null,
                    $"pointing at {Named(BuildMode.SessionOf(p)?.Pointed)}, {AgainSays(BuildMode.HeldBy(p))}");
            }
        }

        private IEnumerator AgainSpawn(ModPlayer p)
        {
            var spot = RundBare(_field + new Vector3(-10f, 0f, 12f));
            yield return RundCamera(p, spot + new Vector3(0f, 4f, -6f), spot, "again 4");
            var ready = new Outcome();
            yield return RundHold(p, BuildMode.SpawnKey, ready);
            if (!ready.Ok) yield break;
            var before = RunaIds();
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1.5f);
            var made = RunaIds();
            made.ExceptWith(before);
            var spawn = made.Count == 1 ? RundLive(made.First()) : null;
            if (spawn == null) { Check("again 4: a spawn point is put down", false, $"{made.Count} new records"); yield break; }
            yield return AgainZ();
            yield return AgainArrives(p, "the spawn point by Z");
            var again = BuildMode.HeldBy(p);
            Check("again 4: Z after the put-down gives a spawn point", Overlay.MenuKey(again) == BuildMode.SpawnKey, AgainSays(again));
            if (again != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return LookAt(p, Box(spawn.GameObject).center);
            yield return Wait(0.5f);
            yield return AgainRefused(p, "a spawn point");
        }

        private IEnumerator AgainTree(ModPlayer p)
        {
            BuildMode.CameraOf(p)?.Stop();
            yield return Home();
            var over = new Outcome();
            yield return OverTree(over);
            var tree = Tree();
            if (!over.Ok || tree == null) { Info($"[rund] again 5: no tree to point at (building {over.Ok}), not tried"); yield break; }
            yield return LookAt(p, TreeAt + Vector3.up * 1.5f);
            yield return Wait(1f);
            yield return AgainRefused(p, "a tree");
        }
    }
}
