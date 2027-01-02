// Copy's middle mouse button, and the last thing again: what each player last had in the hand, and Z or LB for a new one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using MapOverlay;
using ModdingToolkit;
using Rewired;
using UnityEngine;

namespace BuildModeMod
{
    internal static class Again
    {
        /// <summary>What a new one is made from.</summary>
        internal sealed class Thing
        {
            internal string Key, Colour, Colour2;
            internal Paint Back;   // a two-sided wall's other side
            internal string Light;   // a lamp's own light colour and brightness
            internal float? Brightness;
            internal float[] Size, Hole;
            internal float Yaw;
            internal MapItem Marker;   // a marker's or start place's settings, for the copy
        }

        private static readonly Dictionary<ModPlayer, Thing> Last = new Dictionary<ModPlayer, Thing>();
        private static readonly Dictionary<(ModHint[], bool), ModHint[]> Hinted = new Dictionary<(ModHint[], bool), ModHint[]>();

        // The mouse and keys as read; the self-test puts its own here.
        internal static Func<bool> MiddleClick = () => Input.GetMouseButtonDown(2);
        internal static Func<bool> ZDown = () => ZKey() is KeyCode key && Input.GetKeyDown(key);
        internal static Func<bool> CtrlDown = () => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        private static bool ctrl, ctrlBefore;

        [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint type);
        // Unity 2022 builds have Use Physical Keys on: a KeyCode names a place on a US keyboard, not the letter on the key.
        private static readonly bool Physical = !(Application.unityVersion.StartsWith("2019") || Application.unityVersion.StartsWith("2020")
            || Application.unityVersion.StartsWith("2021"));

        // The key labelled Z, as for Ctrl+Z; null where that key flies forward.
        private static KeyCode? ZKey()
        {
            uint scan = 0;
            if (Physical)
                try { scan = MapVirtualKeyW('Z', 0); }
                catch (Exception) { }   // not Windows: the US place
            switch (AgainRules.ZPlace(scan, Physical))
            {
                case 'Z': return KeyCode.Z;
                case 'Y': return KeyCode.Y;
                default: return null;
            }
        }

        /// <summary>Once a frame, before anybody's presses are read.</summary>
        internal static void Tick()
        {
            ctrlBefore = ctrl;
            ctrl = CtrlDown();
        }

        internal static void Forget() => Last.Clear();

        internal static Thing Of(ModPlayer player) => player != null && Last.TryGetValue(player, out var thing) ? thing : null;

        private static Player InputOf(ModPlayer player) =>
            (player.GameController as PlayerController)?.GetPlayerControllerInputManager()?.GetRewiredPlayer();

        private static bool Window(ModPlayer player) => BuildMenu.IsOpen(player) || ColourWindow.IsOpen(player)
            || FurnitureWindow.IsOpen(player) || DeleteQuestion.IsOpen(player) || ModMenu.IsOpen(player) || PaintWindow.IsOpen(player);

        private static bool HandFull(BuildMode.Session s) => s.Held != null || s.Taking || s.Next != null;

        private static bool Counts(BuildMode.Session s, bool down) => down
            && AgainRules.Counts(down, InputOf(s.Player)?.controllers.hasKeyboard == true, ModNotify.IsTyping, Window(s.Player), HandFull(s));

        /// <summary>The middle mouse button, which copies as R does.</summary>
        internal static bool Clicked(BuildMode.Session s) => Counts(s, MiddleClick());

        /// <summary>Z on the keyboard, or LB on a pad, with something to give; <paramref name="button"/>: it was LB.</summary>
        internal static bool Asked(BuildMode.Session s, out bool button)
        {
            button = false;
            if (Of(s.Player) == null) return false;
            var camera = s.Camera;
            if (AgainRules.Button(camera.Pressed(ModFlyButton.TurnLeft), camera.Wheeled(ModFlyButton.TurnLeft))
                && !Window(s.Player) && !HandFull(s))
                return button = true;
            return AgainRules.Alone(ctrl, ctrlBefore) && Counts(s, ZDown());
        }

        internal static float YawOf(ModWorldObject o)
        {
            var r = o.GameObject.transform.rotation * Quaternion.Inverse(Own(o));
            return AgainRules.Yaw(r.x, r.y, r.z, r.w);
        }

        // An obstacle's prefab has a turn of its own, which Take puts on again: without this, a new one would turn twice.
        private static Quaternion Own(ModWorldObject o) => o.IsPlain ? Quaternion.identity : Overlay.OwnTurn(o.Origin.PrefabId);

        /// <summary>The turn a new one of <paramref name="key"/> starts with; null: as one from the menu.</summary>
        internal static Quaternion? Turn(string key, float yaw) =>
            AgainRules.Turn(Hanging.Find(key) != null || Hanging.FromCeiling(key), yaw) is float turn
                ? Quaternion.Euler(0f, turn, 0f) : (Quaternion?)null;

        /// <summary>
        /// What's in the hand as it is about to leave it, turned as <paramref name="rotation"/> says; null when there's no other
        /// one to be had. <paramref name="size"/>: its own, when what it shows now is a place's. <paramref name="putDown"/>: it
        /// stays in the world as it is turned now.
        /// </summary>
        internal static Thing Leaving(BuildMode.Session s, ModWorldObject held, Quaternion rotation, bool putDown, float[] size = null)
        {
            if (held == null || !held.IsValid) return null;
            string copy = Overlay.CopyKey(held), key = copy ?? (s.New ? Overlay.MenuKey(held) : null);
            if (key == null) return null;
            // A set and a spawn point come as the menu gives them, in their own look and size.
            var look = copy == null ? null : Overlay.HandLook(s.Player, held);
            var last = Of(s.Player);
            var plain = rotation * Quaternion.Inverse(Own(held));
            return new Thing
            {
                Key = key, Marker = Overlay.MarkerTemplate(held), Colour = look?.Colour, Colour2 = look?.Colour2, Back = look?.Back, Light = look?.LightColour, Brightness = look?.Brightness,
                Size = copy == null ? null : size ?? Overlay.ShapeSize(held), Hole = copy == null ? null : Overlay.ShapeHole(held),
                Yaw = AgainRules.Kept(!putDown && s.CameByItself, key, AgainRules.Yaw(plain.x, plain.y, plain.z, plain.w), last?.Key, last?.Yaw ?? 0f),
            };
        }

        internal static void Keep(ModPlayer player, Thing thing)
        {
            if (thing != null && player != null) Last[player] = thing;
        }

        private static readonly ControllerType[] Types = { ControllerType.Keyboard, ControllerType.Mouse, ControllerType.Joystick, ControllerType.Custom };
        private static bool hintsFailed;

        /// <summary>
        /// The controller this player used last, or null. GetLastActiveController() without a type has no compiled code in the
        /// Game Pass build and throws there, so this takes the last one of each type and keeps the one active most recently.
        /// </summary>
        internal static Controller LastActive(Player p)
        {
            if (p == null) return null;
            Controller best = null;
            double bestTime = double.MinValue;
            foreach (var type in Types)
            {
                var controller = p.controllers.GetLastActiveController(type);
                if (controller == null) continue;
                double at = controller.GetLastTimeActive();
                if (best == null || at > bestTime) { best = controller; bestTime = at; }
            }
            return best;
        }

        /// <summary>Whether the words for this player name keys rather than a pad's buttons.</summary>
        internal static bool UsesKeys(ModPlayer player)
        {
            try
            {
                var input = InputOf(player);
                return input?.controllers.hasKeyboard == true && LastActive(input)?.type != ControllerType.Joystick;
            }
            catch { return true; }
        }

        /// <summary>The bottom line of an empty hand, with the last thing in it when there is one.</summary>
        internal static ModHint[] Hints(ModPlayer player, ModHint[] hints)
        {
            // Drawn every frame: a fault here mustn't end building.
            try { return WithLast(player, hints); }
            catch (Exception e)
            {
                if (!hintsFailed) Plugin.L.LogError("The hint for the last thing again failed: " + e);
                hintsFailed = true;
                return hints;
            }
        }

        private static ModHint[] WithLast(ModPlayer player, ModHint[] hints)
        {
            if (Of(player) == null) return hints;
            var input = InputOf(player);
            bool keys = input?.controllers.hasKeyboard == true && LastActive(input)?.type != ControllerType.Joystick;
            if (keys && ZKey() == null) return hints;
            if (!Hinted.TryGetValue((hints, keys), out var with))
            {
                var list = hints.ToList();
                list.Insert(list.FindIndex(h => h.Button == ModFlyButton.FlyDown),
                    new ModHint(ModFlyButton.TurnLeft, keys ? AgainRules.KeysText : AgainRules.PadText));
                Hinted[(hints, keys)] = with = list.ToArray();
            }
            return with;
        }
    }
}
