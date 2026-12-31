// What the buttons mean for a part that goes into slots: no game or Unity types, the offline tests compile it.
using System;
using System.Collections.Generic;
using MapOverlay;

namespace BuildModeMod
{
    /// <summary>What a part does when no slot is in reach.</summary>
    internal enum LooseWay
    {
        /// <summary>It isn't a part that goes into slots at all.</summary>
        NotAPart,
        /// <summary>Carried and put down as everything else is.</summary>
        AsToday,
        /// <summary>A floor: it stands on the ground as the small house does.</summary>
        Stands,
        /// <summary>A wall: carried as anything else is, at the height the ground under it says.</summary>
        Upright,
        /// <summary>A roof: it hangs at the aim and can't be put down.</summary>
        Hangs,
    }

    internal enum SlotLook { Free, TakesPlace, Refused }

    /// <summary>What a frame does for one player who builds, with the pause menu or the options of the game over everything.</summary>
    internal enum UnderWindows
    {
        /// <summary>Neither shows.</summary>
        Step,
        /// <summary>This player opened the pause menu: what's in the hand or being tuned goes back.</summary>
        PutBack,
        /// <summary>Somebody else's: everything stays as it is, and no button is read.</summary>
        Wait,
    }

    internal enum HoldEvent
    {
        None,
        /// <summary>Let go before the press's limit.</summary>
        Tap,
        /// <summary>Held for the press's limit; said once.</summary>
        Long,
        LongRelease,
        /// <summary>Neither held nor let go: a window took the input.</summary>
        Lost,
    }

    /// <summary>One press of A that may be a tap or a hold, by what the camera says of the button each frame after it.</summary>
    internal sealed class HoldA
    {
        /// <summary>For a row of floors.</summary>
        internal const float Limit = 0.35f;
        /// <summary>For the fine tuning window after a put-down: longer, so a firm press doesn't open it.</summary>
        internal const float WindowLimit = 0.6f;

        private float _limit;
        private bool _long;

        internal bool On { get; private set; }

        internal void Start(float limit = Limit)
        {
            _limit = limit;
            On = true;
            _long = false;
        }

        internal void Stop() => On = false;

        /// <summary>Not in the frame of the press. <paramref name="released"/> is how long it was held, in the frame it's let go.</summary>
        internal HoldEvent Step(float heldFor, float released)
        {
            if (!On) return HoldEvent.None;
            if (released > 0f)
            {
                On = false;
                return _long || released >= _limit ? HoldEvent.LongRelease : HoldEvent.Tap;
            }
            if (heldFor <= 0f)
            {
                On = false;
                return HoldEvent.Lost;
            }
            if (_long || heldFor < _limit) return HoldEvent.None;
            _long = true;
            return HoldEvent.Long;
        }
    }

    internal static class HandRules
    {
        internal const string RoofLine = "A roof goes on walls. Build some first.";
        internal const string TileLine = "A roof goes on walls or beside another roof tile.";
        internal const int RowMost = 8;
        /// <summary>How many places get guide lines, and how far from the point looked at with none chosen.</summary>
        internal const int LinesMost = 4;
        internal const float LineFar = 12f;
        internal const float MapRadius = 25f, MapMoved = 5f;

        /// <summary>
        /// What the banner says of an answer to A: nothing when the line above the hints says it in the same frame already.
        /// </summary>
        internal static string Banner(string line, string answer) => answer == line ? null : answer;

        /// <summary>
        /// What a kept answer about a place depends on besides the place: the held part's width and depth, to 5 cm. Zeroes
        /// when the answer doesn't depend on what's held.
        /// </summary>
        internal static (int, int) BoxKey(float[] size) =>
            size == null ? (0, 0) : ((int)Math.Round(size[0] * 20f), (int)Math.Round(size[2] * 20f));

        /// <summary>
        /// By MapOverlay's key for the shape; <paramref name="piece"/>: it's one of the game's walls, fences or gates, which may
        /// stand anywhere as it always could.
        /// </summary>
        internal static LooseWay WayOf(string key, bool piece = false)
        {
            if (piece) return LooseWay.AsToday;
            switch (key)
            {
                case "floor": return LooseWay.Stands;
                case "wall":
                case "wall.door":
                case "wall.window": return LooseWay.Upright;
                case "roof":
                case "roof.tile": return LooseWay.Hangs;
                case "stairs":
                case "steps":
                case "ramp":
                case "rail": return LooseWay.AsToday;
                default: return LooseWay.NotAPart;
            }
        }

        /// <summary>The options alone, or a pause menu nobody can be named for, hold everyone up and take nothing back.</summary>
        internal static UnderWindows Under(bool pause, bool options, bool openerKnown, bool isOpener)
        {
            if (!pause && !options) return UnderWindows.Step;
            return pause && openerKnown && isOpener ? UnderWindows.PutBack : UnderWindows.Wait;
        }

        /// <summary>A floor's step one higher or lower than it shows now, not under its slot.</summary>
        internal static int Stepped(int shown, int by, int most) => Math.Max(0, Math.Min(most, shown + by));

        /// <summary>
        /// The step to store after a press: a Lower that the ground stopped (<paramref name="shows"/> no lower than
        /// <paramref name="showed"/>) leaves what was there, so it doesn't count on.
        /// </summary>
        internal static int Kept(int was, int asked, int showed, int shows) => asked < showed && shows >= showed ? was : asked;

        /// <summary>
        /// A loose floor's raise, not past <paramref name="stop"/>, where the ground stopped it, so that one Raise is seen
        /// at once. It stays under 0: at 0 the floor would go up by itself.
        /// </summary>
        internal static float Stopped(float raise, float stop) => raise < stop ? Math.Min(stop, -0.002f) : raise;

        /// <summary>
        /// Whether the menu says that missions don't count one: a loose object that a mission asks for. Vehicles stay free for
        /// everything, and standing things aren't found and brought. Nothing is said of tools and building pieces: they're
        /// there to be used and built with.
        /// </summary>
        internal static bool SaysNoMission(char kind, bool asked, string group, string name) =>
            asked && kind == 'L' && !ToolAndBuildingGroups.Contains(group) && !ToolsAndBuildingPieces.Contains(name);

        private static readonly HashSet<string> ToolAndBuildingGroups = new HashSet<string> { "Tools", "House walls", "House roofs", "House ceilings" };

        private static readonly HashSet<string> ToolsAndBuildingPieces = new HashSet<string>
        {
            "Paint Brush 1", "Paint Brush 2", "Paint Brush 3", "Flashlight", "Knight Sword",
            "Basket, Handle Up", "Basket, Handle Up 2", "Green Shopping Basket", "Shopping Trolley 2", "Shopping Trolley 3",
            "Bricks 1", "Bricks 2", "Plank",
        };

        /// <summary>The previous place, the next one, or neither.</summary>
        internal static int PlaceStep(bool left, bool right) => left == right ? 0 : right ? 1 : -1;

        /// <summary>Floors and roof tiles are laid like tiles: holding A on one lays a row.</summary>
        internal static bool LaysRows(string key) => key == "floor" || key == "roof.tile";

        /// <summary>One that lays rows is put down, in a slot, when A is let go; everything else at the press.</summary>
        internal static bool PutsAtPress(string key, bool inSlot) => !(inSlot && LaysRows(key));

        /// <summary>
        /// Whether Raise and Lower take it off the place it's in: our own parts but floors and roofs, where nothing would be
        /// swapped. The game's own turn round there.
        /// </summary>
        internal static bool Lifts(string key, bool piece, bool swaps) =>
            !piece && !swaps && key != "floor" && key != "roof" && key != "roof.tile";

        /// <summary>
        /// How far over its place it is after <paramref name="by"/> presses, as far down and up as anything carried. Another
        /// place, and one that doesn't lift, starts at 0.
        /// </summary>
        internal static float Lifted(float was, bool samePlace, bool lifts, int by)
        {
            if (!lifts) return 0f;
            float from = samePlace ? was : 0f;
            // Rounded, so that back in its place is exactly 0.
            return by == 0 ? from : (float)Math.Round(Aim.Raised(from, by, Aim.MinRaise), 2);
        }

        /// <summary>The first reason there is.</summary>
        internal static string FirstReason(string slot, string ground, string spot, string sea) => slot ?? ground ?? spot ?? sea;

        /// <summary>
        /// The hints to show: while the outline is red nothing can be put down, so those of <paramref name="puts"/> are left
        /// out. Made once for each set and kept in <paramref name="made"/>.
        /// </summary>
        internal static T[] Offered<T>(T[] hints, Func<T, bool> puts, bool refused, Dictionary<T[], T[]> made)
        {
            if (!refused) return hints;
            if (!made.TryGetValue(hints, out var without)) made[hints] = without = Array.FindAll(hints, h => !puts(h));
            return without;
        }

        /// <summary>
        /// The parts that would go if what's in the hand were put into a slot now, which aren't shown while it hangs there.
        /// None while the slot refuses it. <paramref name="wall"/>: a door's wall, which the drawn doorway stands for, also
        /// when what is taken is the door in it.
        /// </summary>
        internal static List<string> Replaced(string taken, string[] replaces, string wall, string reason)
        {
            var ids = new List<string>();
            if (reason != null) return ids;
            if (taken != null) ids.Add(taken);
            if (replaces != null) ids.AddRange(replaces);
            if (wall != null && !ids.Contains(wall)) ids.Add(wall);
            return ids;
        }

        /// <summary>
        /// Whether something goes when it is put there. A door into a plain wall or an empty doorway only adds: the wall stays,
        /// with an opening. A window in its place goes, and so does another door or a hung thing.
        /// </summary>
        internal static bool TakesPlace(bool door, string taken, string[] replaces, string wall, string wallKey) =>
            replaces != null || taken != null && !(door && taken == wall && wallKey != Shapes.Window);

        internal static SlotLook LookOf(string reason, bool takesPlace) =>
            reason != null ? SlotLook.Refused : takesPlace ? SlotLook.TakesPlace : SlotLook.Free;

        /// <summary>
        /// Whether the slots are to be worked out again: there are none yet, the world or a hand has changed, or the aim has
        /// gone far. Never while a press or a row holds on to a slot of the old map.
        /// </summary>
        internal static bool Stale(bool has, bool pressing, int made, int now, float movedSquared) =>
            !has || !pressing && (made != now || movedSquared > MapMoved * MapMoved);

        /// <summary>Puts the <paramref name="most"/> nearest into <paramref name="into"/>, nearest first; equals keep their order.</summary>
        /// <summary>
        /// Which places keep their lines, so that they don't flicker between two that cost about the same. `candidates`:
        /// all that may be shown, the `most` wanted ones first. Those shown that are still there stay, the free room goes
        /// to wanted ones, and a wanted one takes the dearest unwanted one's place only when it's cheaper by `better`.
        /// </summary>
        internal static List<T> Keep<T>(IReadOnlyList<T> shown, IReadOnlyList<T> candidates, Func<T, double> cost, int most,
            double better)
        {
            var wanted = new List<T>();
            for (int i = 0; i < candidates.Count && i < most; i++) wanted.Add(candidates[i]);
            var kept = new List<T>();
            foreach (var one in shown)
                if (kept.Count < most && Has(candidates, one)) kept.Add(one);
            foreach (var one in wanted)
            {
                if (kept.Contains(one)) continue;
                if (kept.Count < most)
                {
                    kept.Add(one);
                    continue;
                }
                int dearest = -1;
                for (int i = 0; i < kept.Count; i++)
                    if (!wanted.Contains(kept[i]) && (dearest < 0 || cost(kept[i]) > cost(kept[dearest]))) dearest = i;
                if (dearest >= 0 && cost(one) < cost(kept[dearest]) - better) kept[dearest] = one;
            }
            return kept;
        }

        private static bool Has<T>(IReadOnlyList<T> all, T one)
        {
            for (int i = 0; i < all.Count; i++)
                if (EqualityComparer<T>.Default.Equals(all[i], one)) return true;
            return false;
        }

        internal static void Nearest<T>(IReadOnlyList<T> all, Func<T, float> distance, int most, List<T> into)
        {
            var found = new List<KeyValuePair<float, int>>(all.Count);
            for (int i = 0; i < all.Count; i++) found.Add(new KeyValuePair<float, int>(distance(all[i]), i));
            found.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
            for (int i = 0; i < found.Count && i < most; i++) into.Add(all[found[i].Value]);
        }
    }
}
